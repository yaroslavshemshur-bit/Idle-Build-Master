using System;
using IBM.Domain;

namespace IBM.Application
{
    // A scene-independent driver. Production rules with unresolved design choices are required
    // constructor inputs, so the Unity shell cannot quietly select test policies.
    public sealed class CatalogGameplayLoop
    {
        private readonly GameSession _session;
        private readonly ContentCatalog _content;
        private readonly BalanceCatalog _balance;
        private readonly CatalogEncounterFactory _encounters;
        private readonly ICombatTargetPolicy _targets;
        private readonly IPowerOfferPolicy _offers;
        private readonly IEncounterRewardPolicy _rewards;
        private readonly HeroDownedAttackClockPolicy _downedClock;
        private readonly EffectLifetimeController _effects;
        private readonly int _attackPriority;
        private readonly int _revivePriority;
        private readonly int _bossPriority;
        private readonly int _maxEvents;
        private readonly CombatBuildTransition _powerTransition;
        public EncounterClearResult LastClearResult { get; private set; }

        public CatalogGameplayLoop(GameSession session, ContentCatalog content, BalanceCatalog balance,
            ICombatTargetPolicy targets, IPowerOfferPolicy offers, IEncounterRewardPolicy rewards,
            HeroDownedAttackClockPolicy downedClock, int attackPriority, int revivePriority,
            int bossPriority, int effectExpiryPriority, int maxEvents)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _balance = balance ?? throw new ArgumentNullException(nameof(balance));
            _targets = targets ?? throw new ArgumentNullException(nameof(targets));
            _offers = offers ?? throw new ArgumentNullException(nameof(offers));
            _rewards = rewards ?? throw new ArgumentNullException(nameof(rewards));
            if (maxEvents <= 0 || !Enum.IsDefined(typeof(HeroDownedAttackClockPolicy), downedClock))
                throw new ArgumentOutOfRangeException(nameof(maxEvents));
            _downedClock = downedClock;
            _attackPriority = attackPriority;
            _revivePriority = revivePriority;
            _bossPriority = bossPriority;
            _maxEvents = maxEvents;
            _powerTransition = new CombatBuildTransition(new CatalogHeroStatSnapshotProvider(content,balance),new RelativeCombatClockAdjustment(balance,attackPriority,revivePriority));
            _effects = new EffectLifetimeController(content, effectExpiryPriority);
            _encounters = new CatalogEncounterFactory(content, balance, attackPriority, bossPriority);
        }

        public CombatTimelineResult Advance(SimDuration elapsed)
            => _session.AtomicStep(() => AdvanceCore(elapsed));

        private CombatTimelineResult AdvanceCore(SimDuration elapsed)
        {
            var state = _session.CaptureAtSafePoint();
            if (!state.Combat.Active && !IsDowned(state.Combat) &&
                !string.IsNullOrEmpty(state.Combat.EncounterId.Value) &&
                !state.Combat.EncounterRewardClaimed)
            {
                LastClearResult = _session.ResolveEncounterClear(_rewards);
                state = _session.CaptureAtSafePoint();
            }
            if (state.Run.PendingPowerChoiceMilestones.Count != 0)
            {
                GeneratePowerOffer();
                state=_session.CaptureAtSafePoint();
            }
            if (!state.Combat.Active && !IsDowned(state.Combat))
            {
                var stage = _content.Stages[state.Run.SelectedStageId];
                if (stage.IsBossStage && state.Run.CompletedStages.Contains(stage.Id)) return null;
                var prepared = _encounters.Prepare(state);
                _session.BeginEncounter(prepared.Combat, _effects, prepared.GenerationRandom);
                state = _session.CaptureAtSafePoint();
            }
            if (!state.Combat.Active && !IsDowned(state.Combat)) return null;
            AssertImplementedEffects(state);
            var enemies = new CatalogEnemyStatsProvider(_content, _balance);
            var stats = new CatalogCombatStatsProvider(state.Run, _content, _balance, enemies,state.Account);
            var attackModifiers = new CatalogAttackModifierPolicy(_content, state.Run);
            var hitActions = new CatalogHitTakenActionPolicy(_content, state.Run);
            var onHitControl = new CatalogOnHitStunPolicy(_content, state.Run);
            var boss = FindBoss(state.Combat);
            var result = _session.AdvanceCombat(state.Combat.Time.Add(elapsed), _maxEvents, stats,
                _targets, _balance, _attackPriority, _revivePriority, _downedClock,
                boss, _effects, attackModifiers, null, null, hitActions, onHitControl);
            var packet=EndlessContent.IsStage(state.Run.SelectedStageId)?GameNumber.Zero:result.OverkillPacket;
            if(packet.IsZero)return result;
            var previousPets = state.Combat.PetBattle;
            var vitals=new System.Collections.Generic.List<CombatVitalFact>(result.Vitals);
            int remaining=ResetRules.OverkillLimit(state.Account);
            while(true)
            {
                state=_session.CaptureAtSafePoint();
                if(state.Combat.Active)break;
                LastClearResult=_session.ResolveEncounterClear(_rewards);
                GeneratePowerOffer();
                state=_session.CaptureAtSafePoint();
                if(packet.IsZero||remaining==0||!state.Run.AutoPush||state.Run.PendingPowerOffer.Count>0||
                    _content.Stages[state.Run.SelectedStageId].IsBossStage || EndlessContent.IsStage(state.Run.SelectedStageId))break;
                var next=_encounters.Prepare(state);
                _session.BeginEncounter(next.Combat,_effects,next.GenerationRandom);remaining--;
                packet=_session.ApplyOverkill(packet,_balance,_targets,vitals);
            }
            state=_session.CaptureAtSafePoint();
            return new CombatTimelineResult(state.Combat,state.Random,result.Advance,result.Attacks,result.Reactions,result.HitTakenActions,vitals.AsReadOnly())
            {
                HeroWasDowned = result.HeroWasDowned,
                DeferredAttackDuringRecovery = result.DeferredAttackDuringRecovery,
                PetAbilityActivations = state.Combat.PetBattle?.ActivationsSince(previousPets) ?? result.PetAbilityActivations
            };
        }

        private BossCycleController FindBoss(CombatState combat)
        {
            foreach (var actor in combat.Actors)
            {
                if (actor.IsHero || !_content.Enemies.TryGetValue(actor.DefinitionId, out var enemy) ||
                    string.IsNullOrEmpty(enemy.BehaviorId.Value)) continue;
                return new BossCycleController(_content.BossCycles[enemy.BehaviorId], actor.InstanceId, _bossPriority);
            }
            return null;
        }

        private void GeneratePowerOffer()
        {
            var offer=_session.GenerateNextPowerOffer(_offers);
            if(!offer.Generated || _session.ReadTutorial().Power)return;
            var shop=_session.ReadShop();
            if(!shop.RecallEnabled || string.IsNullOrEmpty(shop.LastPower))return;
            foreach(var option in offer.Options)
            {
                if(option.Value!=shop.LastPower)continue;
                _session.Execute(new ChoosePowerCommand("recall."+offer.Revision.ToString(System.Globalization.CultureInfo.InvariantCulture),offer.Revision,option),_powerTransition);
                break;
            }
        }

        private void AssertImplementedEffects(GameState state)
        {
            foreach (var powerId in state.Run.OwnedPowers)
                foreach (var effectId in _content.Powers[powerId].EffectIds)
                {
                    var effect = _content.Effects[effectId];
                    if (effect.Operation == EffectOperation.ApplyStatus &&
                        effect.Trigger != EffectTrigger.OnHit)
                        throw new NotSupportedException("Owned status Power needs a combat handler: " + effectId);
                    if (effect.Operation == EffectOperation.RepeatAttack &&
                        effect.Trigger != EffectTrigger.OnHitTaken &&
                        effect.Trigger != EffectTrigger.OnEncounterStart)
                        throw new NotSupportedException("Owned Power needs a combat handler: " + effectId);
                }
        }

        private static bool IsDowned(CombatState combat)
        {
            foreach (var actor in combat.Actors)
                if (actor.IsHero && actor.Life == ActorLifeState.Downed) return true;
            return false;
        }

    }
}
