using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    public enum HeroDownedAttackClockPolicy { PauseRemaining, RestartOnRevive, AttackImmediatelyOnRevive }

    public interface ICombatStatsProvider
    {
        DerivedStats Resolve(ActorState actor);
    }

    public interface ICombatStateStatsProvider
    {
        DerivedStats Resolve(ActorState actor, CombatState combat);
    }

    public interface ICombatTargetPolicy
    {
        ulong ChooseTarget(ActorState attacker, IReadOnlyList<ActorState> actors);
    }

    public readonly struct CombatAttackRecord
    {
        public SimTime Time { get; }
        public ulong AttackerId { get; }
        public ulong TargetId { get; }
        public bool HeroRemovedHalfMaxHp { get; }
        public BasicAttackResult Result { get; }
        public ulong PetInstanceId { get; }
        public CombatEventOrigin Origin => PetInstanceId == 0 ? CombatEventOrigin.DirectAttack : CombatEventOrigin.PetExtraAttack;
        public CombatAttackRecord(SimTime time, ulong attackerId, ulong targetId, BasicAttackResult result,
            bool heroRemovedHalfMaxHp = false, ulong petInstanceId = 0)
        { Time = time; AttackerId = attackerId; TargetId = targetId; Result = result; HeroRemovedHalfMaxHp = heroRemovedHalfMaxHp; PetInstanceId = petInstanceId; }
    }

    // Committed observer facts, never replayed as gameplay commands or serialized into saves.
    public readonly struct CombatVitalFact
    {
        public readonly ulong ActorId;public readonly GameNumber Amount;public readonly bool Healing,Hero;
        public readonly CombatEventOrigin Origin;
        public readonly string PhaseId;
        public readonly ulong PetInstanceId;
        public readonly int CriticalLevel;
        public CombatVitalFact(ulong id,GameNumber amount,bool healing,bool hero,CombatEventOrigin origin=CombatEventOrigin.DirectAttack,string phaseId=null,ulong petInstanceId=0,int criticalLevel=0)
        {ActorId=id;Amount=amount;Healing=healing;Hero=hero;Origin=origin;PhaseId=phaseId;PetInstanceId=petInstanceId;CriticalLevel=criticalLevel;}
    }
    public sealed class CombatTimelineResult
    {
        // Observer-only identity; never persisted and never consumed by combat rules.
        public string PresentationRunId { get; internal set; }
        public long PresentationSequence { get; internal set; }
        public object EncounterToken => Combat.InspectionIdentity;
        public CombatState Combat { get; }
        public SessionRandomState Random { get; }
        public AdvanceResult Advance { get; }
        public IReadOnlyList<CombatAttackRecord> Attacks { get; }
        public IReadOnlyList<ReactiveDamageRecord> Reactions { get; }
        public IReadOnlyList<HitTakenAction> HitTakenActions { get; }
        public IReadOnlyList<CombatVitalFact> Vitals { get; }
        public IReadOnlyList<ulong> PetAbilityActivations { get; internal set; } = Array.Empty<ulong>();
        public GameNumber OverkillPacket { get; internal set; }
        public bool HeroWasDowned { get; internal set; }
        public ScheduledEvent? DeferredAttackDuringRecovery { get; internal set; }
        public IReadOnlyList<CombatLifeFact> LifeFacts {get;internal set;}=Array.Empty<CombatLifeFact>();
        public IReadOnlyList<string> SeenPhases {get;internal set;}=Array.Empty<string>();
        public long PeakP013 {get;internal set;}public long PeakP020 {get;internal set;}
        public long EncounterEndedAt {get;internal set;}=-1;
        public GameNumber MinimumEnemyMaxHp {get;internal set;}
        public CombatTimelineResult(CombatState combat, SessionRandomState random, AdvanceResult advance,
            IReadOnlyList<CombatAttackRecord> attacks, IReadOnlyList<ReactiveDamageRecord> reactions,
            IReadOnlyList<HitTakenAction> hitTakenActions,IReadOnlyList<CombatVitalFact> vitals=null)
        {
            Combat = combat; Random = random; Advance = advance; Attacks = attacks;
            Reactions = reactions; HitTakenActions = hitTakenActions;
            Vitals=vitals??Array.Empty<CombatVitalFact>();
        }
    }

    // Exact ordinary-attack slice. It commits only complete attacks to a copied state.
    // Effects, phase changes and the downed lifecycle are separate scheduled policies.
    public static partial class CombatTimeline
    {
        public static CombatState StartOrdinaryAttacks(CombatState source, ICombatStatsProvider stats, int attackPriority)
        {
            if (source == null || stats == null) throw new ArgumentNullException(source == null ? nameof(source) : nameof(stats));
            if (!source.Active) throw new InvalidOperationException("Encounter is not ready to initialize attacks.");
            foreach (var entry in source.PendingEvents)
                if (entry.Kind != ScheduledEventKind.EffectExpire)
                    throw new InvalidOperationException("Only carried effect expiries may precede attack initialization.");
            var draft = source.Copy();
            var scheduler = SimulationScheduler.Restore(draft.Time, draft.NextScheduleSequence,
                draft.PendingEvents);
            var ordered = new List<ActorState>(draft.Actors);
            ordered.Sort((left, right) => left.InstanceId.CompareTo(right.InstanceId));
            foreach (var actor in ordered)
            {
                actor.RegenAnchorAt = draft.Time;
                actor.RegenAnchorHp = actor.Hp;
                if (actor.Life != ActorLifeState.Alive) continue;
                var derived = ResolveStats(stats, actor, draft);
                if (derived.AttacksPerSecond <= 0d) continue;
                actor.AttackClockRevision = checked(actor.AttackClockRevision + 1);
                actor.NextAttackAt = draft.Time.Add(CombatMath.AttackInterval(derived));
                scheduler.Schedule(actor.NextAttackAt, attackPriority, ScheduledEventKind.Attack,
                    new InstanceId(actor.InstanceId), actor.AttackClockRevision, actor.DefinitionId);
            }
            draft.NextScheduleSequence = scheduler.NextSequence;
            draft.PendingEvents.Clear();
            draft.PendingEvents.AddRange(scheduler.CapturePending());
            return draft;
        }

        public static CombatTimelineResult Advance(CombatState source, SessionRandomState randomState,
            SimTime targetTime, int maxEvents, ICombatStatsProvider stats, ICombatTargetPolicy targets,
            BalanceCatalog balance, int attackPriority, int revivePriority,
            HeroDownedAttackClockPolicy heroAttackPolicy, BossCycleController bossCycle = null,
            EffectLifetimeController effects = null, ICombatAttackModifierPolicy attackModifiers = null,
            ICombatReactionPolicy reactions = null, ITimedHitEffectPolicy timedHitEffects = null,
            IHitTakenActionPolicy hitTakenActions = null, IOnHitControlPolicy onHitControl = null,
            AccountState account = null, bool ordinaryEncounter = false,
            Action<CombatState, GameNumber> observeCommitted = null)
        {
            if (source == null || randomState == null || stats == null || targets == null || balance == null)
                throw new ArgumentNullException("A combat state, RNG, stats, target policy and balance are required.");
            bool downedHero = false;
            foreach (var actor in source.Actors)
                if (actor.IsHero && actor.Life == ActorLifeState.Downed) downedHero = true;
            if (!source.Active && !downedHero)
                throw new InvalidOperationException("No active encounter or downed hero to advance.");
            if ((source.Effects.Count != 0 && effects == null) ||
                (!string.IsNullOrEmpty(source.Boss.PhaseId.Value) && bossCycle == null))
                throw new NotSupportedException("Effect and Boss handlers must be installed before this encounter can advance.");
            if (timedHitEffects != null && (effects == null || !(stats is ICombatStateStatsProvider)))
                throw new NotSupportedException("Triggered timed effects need effect lifetime and live combat stats.");
            if (timedHitEffects != null && reactions != null)
                throw new NotSupportedException("Combined hit reactions await a shared action-order dispatcher.");
            if (hitTakenActions != null && (reactions != null || timedHitEffects != null ||
                effects == null || !(stats is ICombatStateStatsProvider)))
                throw new NotSupportedException("The hit-taken dispatcher needs live stats and effect lifetime, without legacy hit policies.");
            if (!Enum.IsDefined(typeof(HeroDownedAttackClockPolicy), heroAttackPolicy))
                throw new ArgumentOutOfRangeException(nameof(heroAttackPolicy));
            foreach (var actor in source.Actors)
                if (actor.IsHero && actor.Life == ActorLifeState.Downed && source.DownedAttackPolicy != heroAttackPolicy)
                    throw new InvalidOperationException("Downed attack-clock policy changed during a saved recovery.");
            var draft = source.Copy();
            var randomDraft = randomState.Copy();
            var random = Pcg32.Restore(randomDraft.Combat.State, randomDraft.Combat.Increment);
            var scheduler = SimulationScheduler.Restore(draft.Time, draft.NextScheduleSequence, draft.PendingEvents);
            var handler = new OrdinaryAttackHandler(draft, scheduler, random, stats, targets, balance,
                attackPriority, revivePriority, heroAttackPolicy, bossCycle, effects, attackModifiers,
                reactions, timedHitEffects, hitTakenActions, onHitControl,account,ordinaryEncounter,observeCommitted);
            draft.IsResolving = true;
            if (HasDownedHero(draft) && draft.PendingEvents.Exists(entry => entry.Kind == ScheduledEventKind.Attack))
                handler.PauseLiveAttacks(scheduler);
            handler.EnsurePeriodicTicks();
            handler.StartPetClock();
            var advance = scheduler.AdvanceTo(targetTime, maxEvents, handler);
            draft.IsResolving = false;
            draft.Time = scheduler.Now;
            draft.NextScheduleSequence = scheduler.NextSequence;
            draft.PendingEvents.Clear();
            if (draft.Active || HasDownedHero(draft)) draft.PendingEvents.AddRange(scheduler.CapturePending());
            else draft.DebtTicks.Clear();
            randomDraft.Combat.State = random.State;
            return new CombatTimelineResult(draft, randomDraft, advance,
                handler.Attacks.ToArray(), handler.Reactions.ToArray(), handler.HitTakenActions.ToArray(),handler.Vitals.ToArray())
                {OverkillPacket=handler.OverkillPacket,HeroWasDowned=handler.HeroWasDowned,LifeFacts=handler.LifeFacts.ToArray(),SeenPhases=handler.SeenPhases.ToArray(),PeakP013=handler.PeakP013,PeakP020=handler.PeakP020,EncounterEndedAt=handler.EncounterEndedAt,MinimumEnemyMaxHp=handler.MinimumEnemyMaxHp,
                    DeferredAttackDuringRecovery=handler.DeferredAttackDuringRecovery};
        }

        // Normalize the hero's mitigation rating to the existing block curve. Enemy
        // mitigation and all raw ratings continue to use their existing rules.
        internal static GameNumber HeroBlockRatingScale(ContentCatalog catalog, CombatState combat, BalanceCatalog balance)
        {
            if (catalog == null) return GameNumber.One;

            int level = 0;
            var endlessEnemy = combat.Actors.Find(actor => actor.EndlessLevel > 0);
            if (endlessEnemy != null)
                level = EndlessContent.EconomyLevel(endlessEnemy.EndlessLevel, balance);
            else if (catalog.RewardProfiles.TryGetValue(combat.EncounterId, out var profile))
            {
                foreach (var roll in profile.Rolls)
                {
                    if (roll.Chance <= 0) continue;
                    level = roll.ItemLevel;
                    break;
                }
            }

            if (level == 0) return GameNumber.One;
            var threshold = GameNumber.FromInt64(400).Add(GameNumber.Create(425, -1).Multiply(GameNumber.FromInt64(level)));
            return balance.Require(new ContentId("combat.block.reference"), BalanceValueKind.Number).Number.Divide(threshold);
        }

        private static bool HasDownedHero(CombatState combat)
        {
            foreach (var actor in combat.Actors)
                if (actor.IsHero && actor.Life == ActorLifeState.Downed) return true;
            return false;
        }

        private static DerivedStats ResolveStats(ICombatStatsProvider provider, ActorState actor,
            CombatState combat) => provider is ICombatStateStatsProvider live
                ? live.Resolve(actor, combat) : provider.Resolve(actor);

        private sealed partial class OrdinaryAttackHandler : IScheduledEventHandler, IScheduledBoundary
        {
            private readonly CombatState _combat;
            private readonly SimulationScheduler _scheduler;
            private readonly Pcg32 _random;
            private readonly ICombatStatsProvider _stats;
            private readonly ICombatTargetPolicy _targets;
            private readonly BalanceCatalog _balance;
            private readonly GameNumber _heroBlockRatingScale;
            private readonly int _attackPriority;
            private readonly int _revivePriority;
            private readonly HeroDownedAttackClockPolicy _heroAttackPolicy;
            private readonly BossCycleController _bossCycle;
            private readonly EffectLifetimeController _effects;
            private readonly ICombatAttackModifierPolicy _attackModifiers;
            private readonly ICombatReactionPolicy _reactions;
            private readonly ITimedHitEffectPolicy _timedHitEffects;
            private readonly IHitTakenActionPolicy _hitTakenActions;
            private readonly IOnHitControlPolicy _onHitControl;
            private readonly AccountState _account;
            private readonly bool _ordinary;
            private readonly Action<CombatState, GameNumber> _observeCommitted;
            private GameNumber _incoming;
            private ulong _executingAttacker;
            public GameNumber OverkillPacket;
            public bool HeroWasDowned;
            public bool StopRequested=>ResetRules.Level(_account,"overkill")>0&&!_combat.Active&&!HasDownedHero(_combat);
            public readonly List<CombatAttackRecord> Attacks = new List<CombatAttackRecord>();
            public readonly List<ReactiveDamageRecord> Reactions = new List<ReactiveDamageRecord>();
            public readonly List<HitTakenAction> HitTakenActions = new List<HitTakenAction>();
            public readonly List<CombatVitalFact> Vitals = new List<CombatVitalFact>();
            public readonly List<CombatLifeFact> LifeFacts=new List<CombatLifeFact>();
            public ScheduledEvent? DeferredAttackDuringRecovery { get; private set; }
            public readonly List<string> SeenPhases=new List<string>();
            public long PeakP013,PeakP020;
            public long EncounterEndedAt=-1;
            public GameNumber MinimumEnemyMaxHp;
            void ObserveEnemyMaxHp()
            {
                var total=GameNumber.Zero;foreach(var actor in _combat.Actors)if(!actor.IsHero)total=total.Add(actor.ScarCap.IsZero?actor.MaxHp:GameNumber.Min(actor.MaxHp,actor.ScarCap));
                if(MinimumEnemyMaxHp.IsZero||total.CompareTo(MinimumEnemyMaxHp)<0)MinimumEnemyMaxHp=total;
            }
            void ObserveTelemetryStackPeaks()
            {
                long p013=0,p020=0;
                foreach(var effect in _combat.Effects)
                {
                    if(effect.ExpiresAt.CompareTo(_combat.Time)<=0)continue;
                    if(effect.DefinitionId.Value=="P013.str")p013+=effect.Stacks;
                    if(effect.DefinitionId.Value=="P020.debuff")p020+=effect.Stacks;
                }
                PeakP013=Math.Max(PeakP013,p013);PeakP020=Math.Max(PeakP020,p020);
            }
            void RecordVital(CombatVitalFact v)=>Vitals.Add(new CombatVitalFact(v.ActorId,v.Amount,v.Healing,v.Hero,v.Origin,_combat.Boss.PhaseId.Value??"none",v.PetInstanceId,v.CriticalLevel));

            public OrdinaryAttackHandler(CombatState combat, SimulationScheduler scheduler, Pcg32 random,
                ICombatStatsProvider stats, ICombatTargetPolicy targets, BalanceCatalog balance,
                int attackPriority, int revivePriority, HeroDownedAttackClockPolicy heroAttackPolicy,
                BossCycleController bossCycle, EffectLifetimeController effects,
                ICombatAttackModifierPolicy attackModifiers, ICombatReactionPolicy reactions,
                ITimedHitEffectPolicy timedHitEffects, IHitTakenActionPolicy hitTakenActions,
                IOnHitControlPolicy onHitControl,AccountState account,bool ordinary,
                Action<CombatState, GameNumber> observeCommitted)
            {
                _combat = combat; _scheduler = scheduler; _random = random; _stats = stats;
                _targets = targets; _balance = balance; _attackPriority = attackPriority;
                _revivePriority = revivePriority; _heroAttackPolicy = heroAttackPolicy;
                _bossCycle = bossCycle;
                _effects = effects;
                _attackModifiers = attackModifiers;
                _heroBlockRatingScale = HeroBlockRatingScale(Abilities, combat, balance);
                _reactions = reactions;
                _timedHitEffects = timedHitEffects;
                _hitTakenActions = hitTakenActions;
                _onHitControl = onHitControl;
                _account=account;_ordinary=ordinary;
                _observeCommitted=observeCommitted;
                ObserveTelemetryStackPeaks();
                ObserveEnemyMaxHp();
            }

            public void AdvanceContinuous(SimTime from, SimTime to)
            {
                if (!_combat.Active && !HasDownedHero(_combat)) return;
                bool wasActive=_combat.Active;
                bool heroDowned = false;
                foreach (var actor in _combat.Actors)
                    if (actor.IsHero && actor.Life == ActorLifeState.Downed) heroDowned = true;
                foreach (var actor in _combat.Actors)
                {
                    if (actor.Life != ActorLifeState.Alive && actor.Life != ActorLifeState.Downed) continue;
                    if (heroDowned && !actor.IsHero) continue;
                    if (actor.RegenAnchorAt.CompareTo(to) > 0) throw new InvalidOperationException("Regeneration anchor is in the future.");
                    long elapsed = checked(to.Microseconds - actor.RegenAnchorAt.Microseconds);
                    var duration = GameNumber.FromInt64(elapsed).Divide(GameNumber.FromInt64(1000000));
                    var rate = actor.Life == ActorLifeState.Downed
                        ? ResetRules.DeathRecoveryRate(ResolveStats(_stats, actor, _combat),_balance,_account)
                        : ResolveStats(_stats, actor, _combat).RegenPerSecond;
                    if (!actor.IsHero) rate = ScaleEnemyHealing(actor, rate);
                    var gain = rate.Multiply(duration);
                    var priorHp=actor.Hp;
                    actor.Hp = GameNumber.Min(actor.MaxHp, actor.RegenAnchorHp.Add(gain));
                    if (!actor.IsHero && !actor.ScarCap.IsZero) actor.Hp = GameNumber.Min(actor.Hp,actor.ScarCap);
                    if (actor.Life == ActorLifeState.Alive && actor.IsHero)
                    {
                        var requested = rate.Multiply(GameNumber.Create(to.Microseconds - from.Microseconds,-6));
                        if (_combat.Active) RecordQuietCombat(actor, to.Microseconds - from.Microseconds);
                        ObserveHealing(actor,requested,GameNumber.Max(GameNumber.Zero,actor.Hp.Subtract(priorHp)));
                        ObserveLowHealth(actor,priorHp,rate,from,to);
                    }
                    else if (!actor.IsHero) EnemyHealing(actor,rate.Multiply(GameNumber.Create(to.Microseconds-from.Microseconds,-6)),GameNumber.Max(GameNumber.Zero,actor.Hp.Subtract(priorHp)));
                    if(actor.Hp.CompareTo(priorHp)>0)RecordVital(new CombatVitalFact(actor.InstanceId,actor.Hp.Subtract(priorHp),true,actor.IsHero));
                    else if(!actor.IsHero&&actor.Hp.CompareTo(priorHp)<0)RecordVital(new CombatVitalFact(actor.InstanceId,priorHp.Subtract(actor.Hp),false,false,CombatEventOrigin.StateTransition));
                }
                if(wasActive&&!_combat.Active&&EncounterEndedAt<0)EncounterEndedAt=to.Microseconds;
                _combat.Time=to;
                _observeCommitted?.Invoke(_combat,GameNumber.Zero);
            }

            public void Handle(ScheduledEvent scheduled, SimulationScheduler scheduler)
            {
                _combat.Time=scheduler.Now;
                _incoming=GameNumber.Zero;
                var build = _attackModifiers as CatalogAttackModifierPolicy;
                var scalingHero = build != null && (build.Owns("N32") || build.Owns("N47")) ? _combat.Actors.Find(a => a.IsHero) : null;
                var before = scalingHero == null ? default : ResolveStats(_stats, scalingHero, _combat);
                long oldRevision = scalingHero?.AttackClockRevision ?? 0;
                var scalingEnemies=new List<(ActorState actor,DerivedStats stats,long revision)>();
                foreach(var actor in _combat.Actors)if(!actor.IsHero&&(OwnerHas(actor,"N32")||OwnerHas(actor,"N47")))scalingEnemies.Add((actor,ResolveStats(_stats,actor,_combat),actor.AttackClockRevision));
                var review = CaptureReviewedEvent();
                var phaseBefore=_combat.Boss.PhaseId;
                bool wasActive=_combat.Active;
                HandleCore(scheduled,scheduler);
                PetPostEvent();
                FinishReviewedEvent(review);
                if (wasActive && !_combat.Active && Has("N82")) ReviewPowers.MarkVictory(_combat, scheduler.Now);
                if(wasActive&&!_combat.Active&&EncounterEndedAt<0)EncounterEndedAt=scheduler.Now.Microseconds;
                if(phaseBefore!=_combat.Boss.PhaseId&&!SeenPhases.Contains(_combat.Boss.PhaseId.Value))SeenPhases.Add(_combat.Boss.PhaseId.Value);
                if (scalingHero != null && scalingHero.Life == ActorLifeState.Alive && scalingHero.AttackClockRevision == oldRevision &&
                    scheduled.Owner.Value != scalingHero.InstanceId && _combat.Active)
                    RelativeCombatClockAdjustment.RescaleAttack(scalingHero,scheduler,before,ResolveStats(_stats,scalingHero,_combat),_attackPriority);
                if (_combat.Active && !HasDownedHero(_combat))
                    foreach (var item in scalingEnemies)
                        if (item.actor.Life == ActorLifeState.Alive && item.actor.AttackClockRevision == item.revision &&
                            scheduled.Owner.Value != item.actor.InstanceId)
                            RelativeCombatClockAdjustment.RescaleAttack(item.actor, scheduler, item.stats,
                                ResolveStats(_stats, item.actor, _combat), _attackPriority);
                // Part of the enclosing draft transaction, never an external observer.
                _observeCommitted?.Invoke(_combat,_incoming);
            }

            private void HandleCore(ScheduledEvent scheduled, SimulationScheduler scheduler)
            {
                if (scheduled.Kind == ScheduledEventKind.PetBoundary) { PetBoundary(scheduled); return; }
                if (scheduled.Kind == ScheduledEventKind.PeriodicTick) { HandlePowerTick(scheduled); return; }
                if (scheduled.Kind == ScheduledEventKind.Revive)
                {
                    Revive(scheduled, scheduler);
                    StartPetClock();
                    return;
                }
                if (scheduled.Kind == ScheduledEventKind.BossTransition)
                {
                    if (!_combat.Active) return;
                    if (_bossCycle == null) throw new NotSupportedException("Boss transition has no handler.");
                    _bossCycle.HandleTransition(_combat, scheduler, scheduled);
                    return;
                }
                if (scheduled.Kind == ScheduledEventKind.EffectExpire)
                {
                    if (_effects == null) throw new NotSupportedException("Effect expiry has no handler.");
                    ulong owner = 0;
                    foreach (var effect in _combat.Effects)
                        if (effect.InstanceId == scheduled.Owner.Value) { owner = effect.OwnerActorId; break; }
                    DerivedStats before = default;
                    ActorState effectOwner = null;
                    if (owner != 0)
                    {
                        effectOwner = Find(owner);
                        before = ResolveStats(_stats, effectOwner, _combat);
                    }
                    if (Abilities != null && scheduled.DefinitionId.Value.StartsWith("enemy.cast.",StringComparison.Ordinal) && effectOwner != null && effectOwner.IsHero)
                        _combat.EnemyDebuffExpired = true;
                    _effects.HandleExpire(_combat, scheduled);
                    if (effectOwner != null)
                    {
                        var after = ResolveStats(_stats, effectOwner, _combat);
                        Transition(effectOwner, before, after);
                    }
                    return;
                }
                if (!_combat.Active) return;
                if (scheduled.Kind != ScheduledEventKind.Attack)
                    throw new NotSupportedException("The ordinary-attack slice does not handle " + scheduled.Kind + ".");
                var attacker = Find(scheduled.Owner.Value);
                if (attacker.Life != ActorLifeState.Alive || attacker.AttackClockRevision != scheduled.OwnerRevision) return;
                if (HasDownedHero(_combat))
                {
                    PauseAttack(scheduled);
                    return;
                }
                _executingAttacker = attacker.InstanceId;
                bool reserveBreath = ConsumeBreath(attacker);
                ulong targetId = _targets.ChooseTarget(attacker, _combat.Actors);
                if (_attackModifiers != null)
                    targetId = _attackModifiers is CatalogAttackModifierPolicy catalog
                        ? catalog.ReplaceTarget(attacker,targetId,_random,scheduler.Now)
                        : _attackModifiers.ReplaceTarget(attacker,targetId,_random);
                var target = Find(targetId);
                if (attacker.IsHero) PetSelectTarget(target);
                bool selfRedirect = !attacker.IsHero && target.InstanceId == attacker.InstanceId;
                if (target.Life != ActorLifeState.Alive ||
                    (target.IsHero == attacker.IsHero && !selfRedirect))
                    throw new InvalidOperationException("Target policy returned a dead or friendly actor.");
                bool pureRedirect = selfRedirect;
                bool traitDeflect = false;
                if (attacker.IsHero && !Has("N58") && target.SilencedUntil.CompareTo(scheduler.Now) <= 0 &&
                    ((traitDeflect = EnemyTrait(target,"deflect") && _random.NextUnitDouble() < .1) || EnemyRedirect(target)))
                {
                    var self = ResolveStats(_stats,attacker,_combat);
                    var breathBonus = reserveBreath ? self.MinDamage.Multiply(GameNumber.Create(5,-1)) : GameNumber.Zero;
                    var deflected = traitDeflect ? BasicAttackResolver.Resolve(self,self,attacker.Hp,
                        CatalogAttackModifierPolicy.TimedBlock(Abilities,_combat,attacker,BlockForMitigation(attacker, self.Block),_balance),_random,_balance,
                        adjustRoll: (roll, block) => (Amplify(attacker,roll.Add(breathBonus)), block)) :
                        BasicAttackResolver.ResolveHit(1,self,self,attacker.Hp,GameNumber.Zero,_random,_balance,false,
                        adjustRoll: (roll, block) => (Amplify(attacker,roll.Add(breathBonus)), block));
                    Attacks.Add(new CombatAttackRecord(scheduler.Now,attacker.InstanceId,attacker.InstanceId,deflected,petInstanceId:extraAttackOwner));
                    if (deflected.Hit)
                    {
                        var prior = attacker.Hp;
                        attacker.Hp = traitDeflect ? PreventDeath(attacker,GameNumber.Max(GameNumber.Zero,
                            attacker.Hp.Subtract(ReviewPowers.AbsorbCover(attacker,scheduler.Now,deflected.Damage.ResolvedDamage)))) :
                            ProtectHero(attacker,deflected,fromEnemy:false).Damage.FinalHp;
                        attacker.RegenAnchorHp = attacker.Hp; attacker.RegenAnchorAt = scheduler.Now;
                        if (prior.CompareTo(attacker.Hp) > 0) RecordVital(new CombatVitalFact(attacker.InstanceId,prior.Subtract(attacker.Hp),false,true));
                    }
                    if (attacker.Hp.IsZero) { attacker.Life = ActorLifeState.Downed; ResolveDowning(attacker,scheduler); }
                    else if (extraAttackOwner == 0)
                    {
                        attacker.NextAttackAt = scheduler.Now.Add(CombatMath.AttackInterval(self));
                        scheduler.Schedule(attacker.NextAttackAt,_attackPriority,ScheduledEventKind.Attack,new InstanceId(attacker.InstanceId),attacker.AttackClockRevision,attacker.DefinitionId);
                    }
                    UpdateCleanTrail(attacker, false);
                    FinishOrdinaryAttack(attacker);
                    _executingAttacker = 0;
                    return;
                }
                if (attacker.IsHero && _combat.AimTarget != target.InstanceId)
                {
                    _combat.ConsecutiveHits = _combat.HunterCharges = 0;
                    _combat.AimTarget = target.InstanceId;
                    _combat.AimMisses = _combat.AimCharges = 0;
                }
                var powers = _attackModifiers as CatalogAttackModifierPolicy;
                if (attacker.IsHero && powers?.Owns("N63") == true && !_combat.DuelStarted)
                {
                    _combat.DuelStarted = true;
                    RefreshStat("N63.hero", attacker, attacker);
                    RefreshStat("N63.enemy", attacker, target);
                }
                if (!attacker.IsHero && target.IsHero && OwnerHas(attacker, "N63") && EC(attacker, "duel") == 0)
                {
                    attacker.PowerCounters["duel"] = 1;
                    RefreshStat("N63.hero", attacker, attacker);
                    RefreshStat("N63.enemy", attacker, target);
                }
                var attackerStats = ResolveStats(_stats, attacker, _combat);
                var targetStats = ResolveStats(_stats, target, _combat);
                var block = BlockForMitigation(target, targetStats.Block);
                if (_attackModifiers != null)
                    block = ModifyAttackBlock(attacker,target,block);
                block = CatalogAttackModifierPolicy.TimedBlock(Abilities,_combat,target,block,_balance);
                bool heavyWeapon = attacker.IsHero && Has("N15") && _combat.HeavyPhase;
                if (heavyWeapon && _combat.HeavyTarget == target.InstanceId)
                    block = CombatMath.PierceBlock(block,CatalogAttackModifierPolicy.HeavyPierce,_balance);
                bool heavySwing = false;
                if (attacker.IsHero && powers != null && powers.HasHeavySwing)
                {
                    _combat.SwingAttempts = (_combat.SwingAttempts + 1) % 3;
                    heavySwing = _combat.SwingAttempts == 0;
                }
                double chance = CombatMath.HitChance(attackerStats, targetStats, _balance);
                if(!attacker.IsHero)EnemyAttackPreparation(attacker,attackerStats,targetStats,ref chance,ref block,ref heavySwing);
                if (attacker.IsHero)
                {
                    var cap = _balance.Require(new ContentId("combat.hit.max"), BalanceValueKind.Number).Number;
                    int excess = attackerStats.Accuracy.CompareRatioTo(targetStats.Evasion, cap);
                    if (excess >= 0) target.CappedAccuracy = true;
                    if (powers?.HasPrecision == true)
                    {
                        _combat.PrecisionAttempts = (_combat.PrecisionAttempts + 1) % 2;
                        if (_combat.PrecisionAttempts == 0 && excess > 0)
                            chance = attackerStats.Accuracy.CompareRatioTo(targetStats.Evasion, GameNumber.Create(99, -2)) >= 0 ? .99 :
                                attackerStats.Accuracy.Divide(targetStats.Evasion).ToBoundedDouble();
                    }
                    if (powers?.HasExcessPierce == true && excess > 0)
                    {
                        block = CombatMath.PierceBlock(block,
                            CatalogAttackModifierPolicy.ExcessPierce(attackerStats.Accuracy,targetStats.Evasion,_balance),_balance);
                    }
                }
                var attack = new BasicAttackResult(false, chance, default);
                if (pureRedirect || _random.NextUnitDouble() < chance)
                {
                    if (!attacker.IsHero && target.IsHero && powers != null && powers.MirrorHitThreshold > 0)
                    {
                        if (_combat.MirrorHits == powers.MirrorHitThreshold)
                        {
                            target = attacker;
                            foreach (var other in _combat.Actors)
                                if (!other.IsHero && other.Life == ActorLifeState.Alive && other.InstanceId != attacker.InstanceId &&
                                    (target == attacker || other.InstanceId < target.InstanceId)) target = other;
                            targetStats = ResolveStats(_stats, target, _combat);
                            pureRedirect = true;
                            _combat.MirrorHits = 0;
                        }
                        else _combat.MirrorHits++;
                    }
                    if (attacker.IsHero && !target.IsHero && !Has("N58") && OwnerHas(target, "P024") && EC(target, "mirror") >= 3)
                    {
                        UpdateCleanTrail(attacker, false);
                        EnemyChargedMirror(attacker,target,attackerStats,heavySwing||heavyWeapon,reserveBreath);
                        return;
                    }
                    bool keenEdge = attacker.IsHero && Has("N70");
                    bool shadowHunt = attacker.IsHero && Has("N75") && targetStats.Evasion.CompareTo(attackerStats.Accuracy) > 0;
                    var harvest = HarvestBonus(attacker);
                    if (reserveBreath) harvest = harvest.Add(attackerStats.MinDamage.Multiply(GameNumber.Create(5,-1)));
                    attack = BasicAttackResolver.ResolveHit(pureRedirect ? 1 : chance, attackerStats, targetStats, target.Hp, pureRedirect ? GameNumber.Zero : block,
                        _random, _balance, attacker.IsHero ? powers?.RollDamageTwice == true : OwnerHas(attacker,"P008"), maximumRoll: heavySwing || heavyWeapon,
                        bonus: harvest, adjustRoll: AdjustReviewedRoll, allowCritical: attacker.IsHero && !pureRedirect && !target.IsHero,
                        unlimitedCritical: PetBattle?.IsActive("divine_critical", PetNow) == true);

                    (GameNumber damage, GameNumber block) AdjustReviewedRoll(GameNumber roll, GameNumber effectiveBlock)
                    {
                        var range = attackerStats.MaxDamage.Subtract(attackerStats.MinDamage);
                        if (keenEdge && !range.IsZero && roll.Subtract(attackerStats.MinDamage).Multiply(GameNumber.FromInt64(4)).CompareTo(range) < 0)
                            effectiveBlock = CombatMath.PierceBlock(effectiveBlock, CatalogAttackModifierPolicy.KeenEdgePierce, _balance);
                        var damage = roll.Add(harvest);
                        if (attacker.IsHero) damage = ModifyNormalPetDamage(target, damage);
                        return (Amplify(target,shadowHunt ? damage.Multiply(GameNumber.FromInt64(2)) : damage), effectiveBlock);
                    }
                }
                bool hunterProc = false;
                if (attacker.IsHero && attack.Hit && _ordinary)
                    _combat.LargestHeroHitShare = GameNumber.Max(_combat.LargestHeroHitShare,attack.Damage.ActualHpLost.Divide(target.MaxHp));
                if (attacker.IsHero)
                {
                    _combat.ConsecutiveHits = attack.Hit ? Math.Min(12, _combat.ConsecutiveHits + 1) : 0;
                    _combat.BestHitStreak = Math.Max(_combat.BestHitStreak, _combat.ConsecutiveHits);
                    if (powers != null && !powers.HunterFraction.IsZero)
                    {
                        _combat.HunterCharges = attack.Hit ? _combat.HunterCharges + 1 : Math.Max(0, _combat.HunterCharges - checked((int)Tune("N07.miss_loss").ToBoundedDouble()));
                        hunterProc = _combat.HunterCharges == 4;
                        if (hunterProc) _combat.HunterCharges = 0;
                    }
                    if (attack.Hit && Has("N15"))
                    {
                        _combat.HeavyPhase = !heavyWeapon;
                        _combat.HeavyTarget = heavyWeapon ? 0 : target.InstanceId;
                    }
                    if (attack.Hit && !attack.RolledDamage.IsZero)
                    {
                        var scale = attack.Damage.ResolvedDamage.Multiply(GameNumber.FromInt64(100));
                        if (scale.CompareTo(attack.RolledDamage.Multiply(GameNumber.FromInt64(10))) <= 0) _combat.BlockedHits = Math.Min(10, _combat.BlockedHits + 1);
                        if (Has("N40") && !attack.Damage.FinalHp.IsZero && scale.CompareTo(attack.RolledDamage.Multiply(GameNumber.FromInt64(10))) <= 0)
                            ApplyBleed(attacker,target,attack.RolledDamage.Multiply(GameNumber.Create(1,-1)).Divide(GameNumber.FromInt64(3)));
                    }
                    if (attack.Hit && target.ConnectedHits > 0) target.RepliesSinceHit = Math.Min(2, target.RepliesSinceHit + 1);
                    if (!_combat.TookOpeningHit) _combat.OpeningAttacks = Math.Min(6, _combat.OpeningAttacks + 1);
                    if (powers?.HasMomentum == true) _combat.Momentum = Math.Min(3, _combat.Momentum + 1);
                    _combat.AimMisses = attack.Hit ? 0 : Math.Min(3, _combat.AimMisses + 1);
                    if (powers?.HasAim == true) _combat.AimCharges = attack.Hit ? 0 : Math.Min(3, _combat.AimCharges + 1);
                    if (_combat.AimMisses == 3) target.MissedThreeTimes = true;
                }
                else if (target.IsHero && attack.Hit)
                {
                    attack = ProtectHero(target,attack,source:attacker);
                    if (!attack.Damage.FinalHp.IsZero) _combat.LargestSurvivedHitShare = GameNumber.Max(_combat.LargestSurvivedHitShare, attack.Damage.ActualHpLost.Divide(target.MaxHp));
                    if (!attack.Damage.FinalHp.IsZero && attack.Damage.ActualHpLost.Multiply(GameNumber.FromInt64(2)).CompareTo(target.MaxHp) >= 0)
                        _combat.SurvivedHeavyHit = true;
                    attacker.ConnectedHits = Math.Min(10, attacker.ConnectedHits + 1);
                    if (attacker.RepliesSinceHit != 2) attacker.RepliesSinceHit = 0;
                    _combat.TookOpeningHit = true;
                    if (_combat.Momentum > 0)
                    {
                        _combat.Momentum = 0;
                        RelativeCombatClockAdjustment.RescaleAttack(target, scheduler, targetStats,
                            ResolveStats(_stats, target, _combat), _attackPriority);
                    }
                }
                _combat.Collections.Attack(attacker,target,attack,_ordinary);
                if(attacker.IsHero&&attack.Hit&&!target.IsHero)attack=ProtectEnemy(target,attack);
                var hpBefore=target.Hp;
                Attacks.Add(new CombatAttackRecord(scheduler.Now, attacker.InstanceId, target.InstanceId, attack, attacker.IsHero && attack.Hit &&
                    attack.Damage.ActualHpLost.Multiply(GameNumber.FromInt64(2)).CompareTo(target.MaxHp) >= 0, extraAttackOwner));
                bool heroBecameDowned = false;
                if (!attacker.IsHero && target.IsHero)
                {
                    RecordAgileDefense(target, attack.Hit);
                    attacker.DodgesByHero = attack.Hit ? 0 : Math.Min(3, attacker.DodgesByHero + 1);
                    attacker.HitsAgainstHero = attack.Hit && !attack.Damage.FinalHp.IsZero ? Math.Min(3, attacker.HitsAgainstHero + 1) : 0;
                    if (attacker.DodgesByHero == 3) attacker.DodgedThree = true;
                    if (attacker.HitsAgainstHero == 3) attacker.HitThree = true;
                    if (!attack.Hit) attacker.WasDodged = true;
                    if (powers?.HasStance == true)
                    {
                        if (!attack.Hit) _combat.Stance = 1;
                        else if (!block.IsZero && !attack.Damage.ResolvedDamage.IsZero) _combat.Stance = 2;
                    }
                    if (!attack.Hit && powers?.HasDodgeStrike == true && _combat.DodgeStrikeReady.CompareTo(scheduler.Now) <= 0)
                    {
                        _combat.DodgeStrikeReady = scheduler.Now.Add(Abilities.Effects[new ContentId("N56.dodge")].Cooldown);
                        ApplyPacket(new ContentId("N56.dodge"), target, attacker, targetStats.MinDamage.Multiply(GameNumber.Create(15,-1)));
                    }
                }
                if (attack.Hit)
                {
                    if (attacker.IsHero != target.IsHero) RecordBreathHit(target);
                    if(target.IsHero)_incoming=_incoming.Add(attack.Damage.ResolvedDamage);
                    if(attack.Damage.ActualHpLost.CompareTo(GameNumber.Zero)>0)RecordVital(new CombatVitalFact(target.InstanceId,attack.Damage.ActualHpLost,false,target.IsHero,
                        extraAttackOwner == 0 ? CombatEventOrigin.DirectAttack : CombatEventOrigin.PetExtraAttack, petInstanceId: extraAttackOwner, criticalLevel: attack.CriticalLevel));
                    target.Hp = attack.Damage.FinalHp;
                    target.RegenAnchorAt = scheduler.Now;
                    target.RegenAnchorHp = target.Hp;
                    if (target.Hp.IsZero)
                    {
                        if (target.IsHero)
                        {
                            target.Life = ActorLifeState.Downed;
                            heroBecameDowned = true;
                        }
                        else
                        {
                            target.Life = ActorLifeState.Dead;
                            EnemyDeath(target,attacker);
                            if (attacker.IsHero)
                            {
                                if (attacker.Hp.Multiply(GameNumber.FromInt64(10)).CompareTo(attacker.MaxHp) < 0) _combat.LowHealthWindow = true;
                                CreditHeroKill(attacker, target);
                            }
                            bool enemyAlive = false;
                            foreach (var actor in _combat.Actors)
                                if (!actor.IsHero && actor.Life == ActorLifeState.Alive) enemyAlive = true;
                            if (!enemyAlive) _combat.Active = false;
                        }
                    }
                    if (!attacker.IsHero && target.IsHero && target.Life == ActorLifeState.Alive)
                    {
                        if (powers?.Owns("N49") == true) RefreshStat("N49.tempo", target, target);
                        if (powers?.Owns("N51") == true && !_combat.FlashUsed && !attack.Damage.ActualHpLost.IsZero)
                        {
                            _combat.FlashUsed = true;
                            foreach (var enemy in _combat.Actors)
                                if (!enemy.IsHero && enemy.Life == ActorLifeState.Alive) RefreshStat("N51.blind", target, enemy);
                        }
                    }
                    if (!attacker.IsHero && target.IsHero && powers?.HasAcid == true &&
                        !_combat.Effects.Exists(e => e.OwnerActorId == attacker.InstanceId && e.DefinitionId.Value == EffectDefinition.AcidShellDebuff &&
                            e.ExpiresAt.CompareTo(scheduler.Now) > 0))
                    {
                        if (++attacker.AcidHits == 3)
                        {
                            attacker.AcidHits = 0;
                            ApplyStat(new ContentId(EffectDefinition.AcidShellDebuff), target, attacker);
                        }
                    }
                    if (attacker.IsHero && powers?.HasSilence == true && !target.SilenceApplied)
                    {
                        target.SilenceApplied = true;
                        ApplySilence(attacker,target);
                    }
                    if (!attacker.IsHero && target.IsHero && target.Life == ActorLifeState.Alive &&
                        powers != null && attacker.SilencedUntil.CompareTo(scheduler.Now) <= 0)
                    {
                        TryEnemyStun(attacker,target);
                        EnemyOnConnectedHit(attacker,target,attack);
                    }
                    if (attacker.IsHero && powers?.HasSeal == true && target.Life == ActorLifeState.Alive)
                    {
                        int previousHits = target.SealHits;
                        powers.ObserveSealHit(target);
                        if (previousHits == 4 && target.SealHits == 5 && !string.IsNullOrEmpty(target.SealedPassive.Value))
                            Transition(target, targetStats, ResolveStats(_stats, target, _combat));
                    }
                    if (attacker.IsHero && powers?.Breach != null && !target.Breached)
                    {
                        target.Breached = true;
                        ApplyStat(powers.Breach.Id, attacker, target);
                    }
                    if (attacker.IsHero && target.Life == ActorLifeState.Alive)
                    {
                        target.MarkedByHero = true;
                        if (Has("N55") && ++_combat.BuffCuts == 3) { _combat.BuffCuts = 0; CutEnemyBuff(target); }
                        ApplyEnemyMirror(attacker,target,attack.Damage);
                        ApplySealedWound(target);
                    }
                    if (attacker.IsHero && _bossCycle != null)
                        _bossCycle.OnSuccessfulDirectHeroHit(_combat, scheduler, target.InstanceId);
                    if (attacker.IsHero && _onHitControl != null && target.Life == ActorLifeState.Alive)
                        ObserveStun(attacker,target,targetStats);
                    if (attacker.IsHero && _hitTakenActions is ICommittedCombatEffectPolicy committed)
                        ApplyCommittedHit(committed, attacker, target, attack.Damage);
                    if (_reactions != null && !attacker.IsHero && target.IsHero)
                        foreach (var reaction in _reactions.ResolveHitTaken(attacker, target, attack.Damage, _random))
                            ApplyReactiveDamage(reaction, attacker, target, scheduler);
                    if (_timedHitEffects != null && !attacker.IsHero && target.IsHero)
                    {
                        var selected = _timedHitEffects.SelectHitTaken(attacker, target, _random);
                        if (selected.Count != 0)
                        {
                            var before = ResolveStats(_stats, target, _combat);
                            foreach (var effectId in selected)
                                _effects.ApplyInPlace(_combat, scheduler, effectId,
                                    target.InstanceId, target.InstanceId);
                            ObserveTelemetryStackPeaks();
                            var after = ResolveStats(_stats, target, _combat);
                            RequireStableClocksAndHp(before, after);
                        }
                    }
                    if (_hitTakenActions != null && attacker.IsHero != target.IsHero &&
                        (target.IsHero || target.SilencedUntil.CompareTo(scheduler.Now) <= 0))
                    {
                        var actions = _hitTakenActions is CatalogHitTakenActionPolicy catalogReactions
                            ? catalogReactions.Resolve(attacker,target,attack.Damage,_random,scheduler.Now)
                            : _hitTakenActions.Resolve(attacker,target,attack.Damage,_random);
                        var previousTier = CombatEventPriority.Replacement;
                        foreach (var action in actions)
                        {
                            if (action.Priority < previousTier)
                                throw new InvalidOperationException("Hit-taken actions are out of priority order.");
                            previousTier = action.Priority;
                            switch (action.Operation)
                            {
                                case EffectOperation.DealDamage:
                                    if (action.Priority != CombatEventPriority.DamageOrHealing ||
                                        action.Origin != CombatEventOrigin.Reactive)
                                        throw new InvalidOperationException("Reactive damage has an invalid event tier or origin.");
                                    var packet = action.Damage;
                                    if (_hitTakenActions is ICommittedCombatEffectPolicy packets && packets.Mitigates(action.EffectId))
                                        packet = Mitigate(target, attacker, packet, false, amplify:false);
                                    ApplyReactiveDamage(new ReactiveDamageRecord(action.EffectId,
                                        action.SourceActorId, action.TargetActorId, packet),
                                        attacker, target, scheduler);
                                    break;
                                case EffectOperation.ModifyStat:
                                    if (action.Priority != CombatEventPriority.Reaction ||
                                        action.Origin != CombatEventOrigin.StateTransition ||
                                        action.SourceActorId != target.InstanceId ||
                                        (action.TargetActorId != target.InstanceId && action.TargetActorId != attacker.InstanceId) ||
                                        !action.Damage.IsZero)
                                        throw new InvalidOperationException("Timed stat reaction has an invalid action context.");
                                    ApplyStat(action.EffectId, target, Find(action.TargetActorId));
                                    break;
                                case EffectOperation.RepeatAttack:
                                    if (action.Priority != CombatEventPriority.Reaction ||
                                        action.Origin != CombatEventOrigin.Reactive ||
                                        action.SourceActorId != target.InstanceId ||
                                        action.TargetActorId != attacker.InstanceId || !action.Damage.IsZero)
                                        throw new InvalidOperationException("Counterattack has an invalid action context.");
                                    ApplyCounterAttack(target, attacker, scheduler);
                                    break;
                                default:
                                    throw new NotSupportedException("Unsupported hit-taken action operation.");
                            }
                            HitTakenActions.Add(action);
                        }
                    }
                    if (!attacker.IsHero && attacker.Hp.IsZero && attacker.Life == ActorLifeState.Alive)
                    {
                        attacker.Life = ActorLifeState.Dead;
                        if (target.IsHero) CreditHeroKill(target, attacker);
                        bool enemyAlive = false;
                        foreach (var actor in _combat.Actors)
                            if (!actor.IsHero && actor.Life == ActorLifeState.Alive) enemyAlive = true;
                        if (!enemyAlive) _combat.Active = false;
                    }
                }
                if (hunterProc && target.Life == ActorLifeState.Alive)
                    ApplyPacket(new ContentId("N07.mark"), attacker, target, target.MaxHp.Multiply(powers.HunterFraction), true);
                PetAfterAttack(attacker, target, attack);
                if(attacker.IsHero&&_ordinary&&target.Life==ActorLifeState.Dead&&attack.Hit&&!attack.Damage.FatalPreventionApplied)
                {
                    _combat.Time=scheduler.Now;
                    var packet=GameNumber.Max(GameNumber.Zero,attack.Damage.ResolvedDamage.Subtract(hpBefore))
                        .Multiply(ResetRules.FromDouble(ResetRules.OverkillFraction(_account)));
                    OverkillPacket=OverkillDamage.Apply(_combat,packet,_stats,_targets,_balance,ResetRules.OverkillFraction(_account),Vitals,Abilities);
                }
                if (extraAttackOwner == 0 && _combat.Active && attacker.Life == ActorLifeState.Alive &&
                    attacker.StunnedUntil.CompareTo(scheduler.Now) <= 0 &&
                    ResolveStats(_stats, attacker, _combat).AttacksPerSecond > 0d)
                {
                    attackerStats = ResolveStats(_stats, attacker, _combat);
                    var interval = CombatMath.AttackInterval(attackerStats);
                    if (!attacker.IsHero && powers?.HasRhythm == true)
                    {
                        attacker.RhythmAttempts = (attacker.RhythmAttempts + 1) % 2;
                        if (attacker.RhythmAttempts == 1) interval = new SimDuration(checked(2 * interval.Microseconds));
                    }
                    if (attacker.IsHero && Has("N15") && !_combat.HeavyPhase) interval = new SimDuration(Math.Max(1,checked((long)Math.Round(interval.Microseconds * (1 - Tune("N15.light_reduction").ToBoundedDouble())))));
                    if(attacker.IsHero&&OwnerHas(target,"N12")){attacker.RhythmAttempts=(attacker.RhythmAttempts+1)%2;if(attacker.RhythmAttempts==1)interval=new SimDuration(checked(2*interval.Microseconds));}
                    if(!attacker.IsHero)interval=EnemyAttackInterval(attacker,interval);
                    attacker.NextAttackAt = scheduler.Now.Add(interval);
                    _scheduler.Schedule(attacker.NextAttackAt, _attackPriority, ScheduledEventKind.Attack,
                        new InstanceId(attacker.InstanceId), attacker.AttackClockRevision, attacker.DefinitionId);
                }
                _executingAttacker = 0;
                if (heroBecameDowned){ResolveDowning(target, scheduler);if(!attacker.IsHero)EnemyKill(attacker,target);}
                EnemyAfterAttack(attacker,target,attack);
                if (!selfRedirect) UpdateDeftHand(attacker, attack.Hit);
                if (attacker.IsHero) UpdateCleanTrail(attacker, attack.Hit);
                FinishOrdinaryAttack(attacker);
            }

            public void PauseLiveAttacks(SimulationScheduler scheduler)
            {
                foreach (var entry in scheduler.SuspendPending(entry => entry.Kind == ScheduledEventKind.Attack))
                {
                    var actor = Find(entry.Owner.Value);
                    if (actor.Life == ActorLifeState.Alive && actor.AttackClockRevision == entry.OwnerRevision)
                        PauseAttack(entry);
                }
            }

            private void PauseAttack(ScheduledEvent entry)
            {
                // A rescheduled clock supersedes the older paused attack for the same actor.
                _combat.PausedEvents.RemoveAll(paused => paused.Kind == ScheduledEventKind.Attack && paused.Owner.Equals(entry.Owner));
                _combat.PausedEvents.Add(entry);
                DeferredAttackDuringRecovery ??= entry;
            }

            private void ResolveDowning(ActorState target, SimulationScheduler scheduler)
            {
                if (_hitTakenActions is ICommittedCombatEffectPolicy death)
                    foreach (var effect in death.Select(EffectTrigger.OnDeath, _random))
                    {
                        // The resolved build is captured before EnterDowned removes temporary buffs.
                        var captured = ResolveStats(_stats, target, _combat).MaxDamage.Multiply(effect.Magnitude);
                        ActorState primary = null;
                        foreach (var actor in _combat.Actors)
                            if (!actor.IsHero && actor.Life == ActorLifeState.Alive && !actor.Hp.IsZero &&
                                (primary == null || actor.DistanceFromHero < primary.DistanceFromHero ||
                                actor.DistanceFromHero == primary.DistanceFromHero && actor.InstanceId < primary.InstanceId)) primary = actor;
                        if (primary != null) ApplyPacket(effect.Id, target, primary, captured);
                    }
                _observeCommitted?.Invoke(_combat,GameNumber.Zero);
                EnterDowned(target, scheduler);
            }

            private GameNumber Amplify(ActorState target, GameNumber damage) =>
                CatalogAttackModifierPolicy.AmplifyIncoming(Abilities,_combat,target,damage);

            private GameNumber BlockForMitigation(ActorState target, GameNumber rating)
            {
                if (_bossCycle != null) rating = _bossCycle.EffectiveBlock(_combat, target, rating);
                return target.IsHero ? rating.Multiply(_heroBlockRatingScale) : rating;
            }

            private GameNumber Mitigate(ActorState source, ActorState recipient, GameNumber damage, bool bypass, bool amplify = true)
            {
                var stats = ResolveStats(_stats, recipient, _combat);
                var block = BlockForMitigation(recipient, stats.Block);
                if (bypass && _attackModifiers != null) block = ModifyAttackBlock(source,recipient,block);
                block = CatalogAttackModifierPolicy.TimedBlock(Abilities,_combat,recipient,block,_balance);
                return CombatMath.ApplyBlock(amplify ? Amplify(recipient,damage) : damage, block, _balance);
            }

            private void CreditHeroKill(ActorState hero, ActorState enemy)
            {
                _combat.RecentKills.RemoveAll(t => _scheduler.Now.Microseconds - t > 30000000);
                if (_combat.RecentKills.Count == 10) _combat.RecentKills.RemoveAt(0);
                _combat.RecentKills.Add(_scheduler.Now.Microseconds);
                if (Has("N64"))
                {
                    var before = ResolveStats(_stats,hero,_combat);
                    if (_combat.FeastExpiries.Count == 5) _combat.FeastExpiries.RemoveAt(0);
                    var expiry = _scheduler.Now.Add(SimDuration.FromSeconds(30));
                    _combat.FeastExpiries.Add(expiry.Microseconds);
                    ObserveBuffStack(hero);
                    ScheduleTick("N64",hero,expiry);
                    Transition(hero,before,ResolveStats(_stats,hero,_combat));
                }
                ObserveEnemyDeath(hero,enemy);
                if (hero.Hp.Multiply(GameNumber.FromInt64(2)).CompareTo(hero.MaxHp) < 0)
                    _combat.LowHealthKills = Math.Min(5, _combat.LowHealthKills + 1);
                if (_combat.DeferralUsed && _combat.DeferralUntil.CompareTo(_scheduler.Now) > 0 && hero.Life == ActorLifeState.Alive)
                {
                    ApplyHealing(hero,hero.MaxHp);
                    _combat.DeferredFatal = false;
                }
                RefreshHarvest(hero, enemy);
            }

            private void ApplyPacket(ContentId effectId, ActorState source, ActorState recipient, GameNumber damage, bool ignoreBlock = false,CombatEventOrigin origin=CombatEventOrigin.Reactive)
            {
                var resolved = ignoreBlock ? Amplify(recipient,damage) : Mitigate(source, recipient, damage, true);
                var lost = GameNumber.Min(recipient.Hp, ReviewPowers.AbsorbCover(recipient,_scheduler.Now,resolved));
                recipient.Hp = recipient.Hp.Subtract(lost);
                recipient.RegenAnchorAt = _scheduler.Now;
                recipient.RegenAnchorHp = recipient.Hp;
                Reactions.Add(new ReactiveDamageRecord(effectId, source.InstanceId, recipient.InstanceId, resolved));
                if (!lost.IsZero) RecordVital(new CombatVitalFact(recipient.InstanceId, lost, false, false, origin));
                if (recipient.Hp.IsZero)
                {
                    recipient.Life = ActorLifeState.Dead;
                    if (source.IsHero) CreditHeroKill(source, recipient);
                }
                bool living = false;
                foreach (var actor in _combat.Actors) if (!actor.IsHero && actor.Life == ActorLifeState.Alive) living = true;
                if (!living) _combat.Active = false;
            }

            private void ApplyCommittedHit(ICommittedCombatEffectPolicy policy, ActorState hero, ActorState target, DamageResolution damage)
            {
                // Eligibility is the connected committed hit; each roll happens even if its recipient died.
                foreach (var effect in policy.Select(EffectTrigger.OnHit, _random))
                {
                    if (effect.Operation == EffectOperation.ModifyStat) ApplyStat(effect.Id, hero, target);
                    else if (effect.Operation == EffectOperation.Heal && hero.Life == ActorLifeState.Alive)
                    {
                        ApplyHealing(hero,damage.ResolvedDamage.Multiply(effect.Magnitude));
                    }
                }
            }

            private void RefreshStat(string id, ActorState source, ActorState owner)
            {
                var definition = new ContentId(id);
                var previous = _combat.Effects.Find(e => e.DefinitionId == definition && e.OwnerActorId == owner.InstanceId);
                if (previous == null) { ApplyStat(definition, source, owner); return; }
                if (WardBlocks(source,owner,definition)) return;
                var before = ResolveStats(_stats, owner, _combat);
                _scheduler.SuspendPending(e => e.Kind == ScheduledEventKind.EffectExpire && e.Owner.Value == previous.InstanceId);
                _combat.Effects.Remove(previous);
                var applied = ApplyTimed(definition,source,owner);
                ObserveTimed(source,owner,applied);
                Transition(owner, before, ResolveStats(_stats, owner, _combat));
            }

            private bool ApplyStat(ContentId effectId, ActorState source, ActorState owner)
            {
                if (owner.Life == ActorLifeState.Dead || owner.Hp.IsZero && !owner.IsHero || source.SilencedUntil.CompareTo(_scheduler.Now)>0) return false;
                if (WardBlocks(source,owner,effectId)) return false;
                var before = ResolveStats(_stats, owner, _combat);
                var applied = ApplyTimed(effectId,source,owner);
                ObserveTimed(source,owner,applied);
                Transition(owner, before, ResolveStats(_stats, owner, _combat));
                _observeCommitted?.Invoke(_combat,GameNumber.Zero);
                return true;
            }

            private void Transition(ActorState actor, DerivedStats before, DerivedStats after, bool preserveAbsoluteHp = false)
            {
                if (actor.MaxHp != after.MaxHp)
                    actor.Hp = actor.IsHero && !preserveAbsoluteHp
                        ? CombatMath.RebaseCurrentHp(actor.Hp, actor.MaxHp, after.MaxHp)
                        : GameNumber.Min(actor.Hp, after.MaxHp);
                actor.MaxHp = after.MaxHp;
                if (actor.IsHero && before.MaxHp != after.MaxHp) HeroBarrierPool.Clamp(_combat, actor, _scheduler.Now);
                if(!actor.IsHero&&before.MaxHp!=after.MaxHp)ObserveEnemyMaxHp();
                actor.RegenAnchorAt = _scheduler.Now;
                actor.RegenAnchorHp = actor.Hp;
                if (actor.IsHero && actor.Life == ActorLifeState.Downed && (before.MaxHp != after.MaxHp || before.RegenPerSecond != after.RegenPerSecond))
                {
                    _scheduler.SuspendPending(e => e.Kind == ScheduledEventKind.Revive && e.Owner.Value == actor.InstanceId);
                    var rate = ResetRules.DeathRecoveryRate(after,_balance,_account);
                    var missing = actor.MaxHp.Subtract(actor.Hp);
                    long delay = missing.IsZero ? 0 : rate.Multiply(GameNumber.Create(1,-6)).CompareTo(missing)>=0 ? 1 : RecoveryTimeMicroseconds(missing,rate,_scheduler.Now);
                    _scheduler.Schedule(_scheduler.Now.Add(new SimDuration(delay)),_revivePriority,ScheduledEventKind.Revive,new InstanceId(actor.InstanceId),actor.AttackClockRevision,actor.DefinitionId);
                }
                if (actor.InstanceId != _executingAttacker && !(HasDownedHero(_combat) && !actor.IsHero))
                    RelativeCombatClockAdjustment.RescaleAttack(actor, _scheduler, before, after, _attackPriority);
            }

            private void ApplyReactiveDamage(ReactiveDamageRecord reaction, ActorState attacker,
                ActorState defender, SimulationScheduler scheduler)
            {
                if (reaction.SourceActorId != defender.InstanceId ||
                    reaction.TargetActorId != attacker.InstanceId ||
                    reaction.Damage.CompareTo(GameNumber.Zero) < 0)
                    throw new InvalidOperationException("Reactive damage policy returned an invalid action.");
                Reactions.Add(reaction);
                var damage = Amplify(attacker,reaction.Damage);
                if (OwnerHas(attacker,"N58")) damage = damage.Multiply(GameNumber.Create(25,-2));
                var priorHp=attacker.Hp;
                var proposed = GameNumber.Max(GameNumber.Zero, attacker.Hp.Subtract(damage));
                if (attacker.IsHero)
                {
                    var protectedHit = ProtectHero(attacker, new BasicAttackResult(true, 1, new DamageResolution(damage, proposed, proposed, GameNumber.Min(attacker.Hp,damage), false), damage),source:defender);
                    attacker.Hp = protectedHit.Damage.FinalHp;
                }
                else attacker.Hp = EnemyPreventDeath(attacker,GameNumber.Max(GameNumber.Zero,
                    attacker.Hp.Subtract(ReviewPowers.AbsorbCover(attacker,scheduler.Now,damage))));
                if (attacker.IsHero && !damage.IsZero && !attacker.Hp.IsZero) _combat.ReflectedSurvived = true;
                if(priorHp.CompareTo(attacker.Hp)>0)RecordVital(new CombatVitalFact(attacker.InstanceId,priorHp.Subtract(attacker.Hp),false,attacker.IsHero,CombatEventOrigin.Reactive));
                attacker.RegenAnchorAt = scheduler.Now;
                attacker.RegenAnchorHp = attacker.Hp;
                if (!attacker.IsHero && attacker.Hp.IsZero && attacker.Life==ActorLifeState.Alive)FinishEnemy(attacker);
                if (attacker.IsHero && attacker.Hp.IsZero && attacker.Life == ActorLifeState.Alive)
                { attacker.Life = ActorLifeState.Downed; ResolveDowning(attacker,scheduler); }
            }

            private GameNumber ModifyAttackBlock(ActorState source, ActorState recipient, GameNumber block) =>
                _attackModifiers is CatalogAttackModifierPolicy catalog
                    ? catalog.ModifyBlock(source,recipient,block,_random,_scheduler.Now)
                    : _attackModifiers.ModifyBlock(source,recipient,block,_random);

            private void ApplyCounterAttack(ActorState source,ActorState recipient,SimulationScheduler scheduler)
            {
                if(source.Life!=ActorLifeState.Alive||recipient.Life!=ActorLifeState.Alive||recipient.Hp.IsZero)return;
                var sourceStats=ResolveStats(_stats,source,_combat);var targetStats=ResolveStats(_stats,recipient,_combat);
                var block = BlockForMitigation(recipient, targetStats.Block);
                if(_attackModifiers!=null)block=ModifyAttackBlock(source,recipient,block);
                block=CatalogAttackModifierPolicy.TimedBlock(Abilities,_combat,recipient,block,_balance);
                var result=BasicAttackResolver.Resolve(sourceStats,targetStats,recipient.Hp,block,_random,_balance,
                    adjustRoll:(roll, rating)=>(Amplify(recipient,roll),rating));
                if (recipient.IsHero) RecordAgileDefense(recipient, result.Hit);
                if(result.Hit)result=recipient.IsHero?ProtectHero(recipient,result,source:source):ProtectEnemy(recipient,result);
                Attacks.Add(new CombatAttackRecord(scheduler.Now,source.InstanceId,recipient.InstanceId,result));
                if (!result.Hit)
                {
                    StackKineticStrike(source);
                    return;
                }
                RecordBreathHit(recipient);
                if(!result.Damage.ActualHpLost.IsZero)RecordVital(new CombatVitalFact(recipient.InstanceId,result.Damage.ActualHpLost,false,recipient.IsHero,CombatEventOrigin.Reactive));
                recipient.Hp=result.Damage.FinalHp;recipient.RegenAnchorAt=scheduler.Now;recipient.RegenAnchorHp=recipient.Hp;
                if(source.IsHero&&_bossCycle!=null)_bossCycle.OnSuccessfulDirectHeroHit(_combat,scheduler,recipient.InstanceId);
                if(recipient.Hp.IsZero){if(recipient.IsHero){recipient.Life=ActorLifeState.Downed;ResolveDowning(recipient,scheduler);EnemyKill(source,recipient);}else FinishEnemy(recipient);}
                else if(source.IsHero && _onHitControl != null)ObserveStun(source,recipient,targetStats);
                else EnemyTriggered(source,recipient,EffectTrigger.OnHit,result.Damage.ResolvedDamage);
                StackKineticStrike(source);
            }

            private void EnterDowned(ActorState hero, SimulationScheduler scheduler)
            {
                HeroWasDowned=true;OverkillPacket=GameNumber.Zero;
                _combat.Collections.Died=true;_combat.Collections.Streak=0;
                _combat.FuryLifeBroken = true;
                if (_combat.FuryEligibleAttacks < 20) _combat.FuryEligibleAttacks = 0;
                _combat.GuardBarrier = _combat.HealBarrier = _combat.BloodBarrier = GameNumber.Zero;
                if (PetBattle?.Abilities.Count > 0)
                {
                    foreach (var ability in PetBattle.Abilities) ability.ClearWindow();
                    PetBattle.Changed();
                    scheduler.SuspendPending(entry => entry.Kind == ScheduledEventKind.PetBoundary);
                }
                ClearReviewedOnDeath(hero);
                hero.PowerCounters.Remove("harvest.until");
                hero.PowerAmounts.Remove("harvest");
                hero.PowerCounters.Remove(MoltWard.Counter);
                scheduler.SuspendPending(entry => entry.Kind == ScheduledEventKind.PeriodicTick &&
                    entry.Owner.Value == hero.InstanceId && entry.DefinitionId.Value == "N17");
                _combat.BelowHalfTime = 0;
                if (Has("N13"))
                {
                    var target = _combat.Actors.Find(a => !a.IsHero && a.Life == ActorLifeState.Alive && a.InstanceId == _targets.ChooseTarget(hero,_combat.Actors));
                    if (target != null)
                    {
                        var cap = target.MaxHp.Subtract(target.MaxHp.Subtract(target.Hp).Multiply(Tune("N13.scar")));
                        target.ScarCap = target.ScarCap.IsZero ? cap : GameNumber.Min(cap,target.ScarCap);
                        ObserveEnemyMaxHp();
                    }
                }
                _combat.DownedStartedAt = scheduler.Now;
                _combat.DownedAttackPolicy = _heroAttackPolicy;
                var paused = scheduler.SuspendPending(entry =>
                {
                    if(entry.Kind==ScheduledEventKind.PeriodicTick&&entry.DefinitionId.Value.StartsWith("enemy.",StringComparison.Ordinal)&&entry.DefinitionId.Value!="enemy.N64"&&entry.DefinitionId.Value!="enemy.N21"&&entry.DefinitionId.Value!="enemy.N19"&&!entry.DefinitionId.Value.StartsWith("enemy.N19.",StringComparison.Ordinal))return true;
                    if (entry.Kind == ScheduledEventKind.BossTransition) return true;
                    return entry.Kind == ScheduledEventKind.Attack;
                });
                _combat.PausedEvents.AddRange(paused);
                var cleared = new HashSet<ulong>();
                foreach (var effect in _combat.Effects)
                    if (effect.OwnerActorId == hero.InstanceId && effect.SourceActorId == hero.InstanceId &&
                        effect.DefinitionId.Value != "N64.charge" && effect.DefinitionId.Value != EffectDefinition.ReturningFuryBuff)
                        cleared.Add(effect.InstanceId);
                if (cleared.Count != 0)
                {
                    scheduler.SuspendPending(entry =>
                        entry.Kind == ScheduledEventKind.EffectExpire && cleared.Contains(entry.Owner.Value));
                    _combat.Effects.RemoveAll(effect => cleared.Contains(effect.InstanceId));
                }
                var recoveryStats = ResolveStats(_stats, hero, _combat);
                hero.MaxHp = recoveryStats.MaxHp;
                hero.Hp = GameNumber.Min(hero.Hp, hero.MaxHp);
                hero.RegenAnchorHp = hero.Hp;
                hero.RegenAnchorAt = scheduler.Now;
                var rate = ResetRules.DeathRecoveryRate(recoveryStats,_balance,_account);
                long recoveryMicroseconds = RecoveryTimeMicroseconds(hero.MaxHp, rate, scheduler.Now);
                LifeFacts.Add(new CombatLifeFact(true,scheduler.Now.Microseconds,hero.Hp,hero.MaxHp,recoveryMicroseconds/1000000d));
                scheduler.Schedule(new SimTime(checked(scheduler.Now.Microseconds + recoveryMicroseconds)),
                    _revivePriority, ScheduledEventKind.Revive, new InstanceId(hero.InstanceId),
                    hero.AttackClockRevision, hero.DefinitionId);
            }

            private void Revive(ScheduledEvent scheduled, SimulationScheduler scheduler)
            {
                var hero = Find(scheduled.Owner.Value);
                if (!hero.IsHero || hero.Life != ActorLifeState.Downed || hero.Hp.CompareTo(hero.MaxHp) < 0)
                    throw new InvalidOperationException("Revive event is not at the full-HP threshold.");
                if (!_combat.Active)
                {
                    _combat.PausedEvents.Clear();
                    _combat.DownedStartedAt = new SimTime(0);
                    hero.Life = ActorLifeState.Alive;
                    hero.RegenAnchorAt = scheduler.Now;
                    hero.RegenAnchorHp = hero.Hp;
                    LifeFacts.Add(new CombatLifeFact(false,scheduler.Now.Microseconds,hero.Hp,hero.MaxHp));
                    return;
                }
                PauseLiveAttacks(scheduler);
                var delay = new SimDuration(checked(scheduler.Now.Microseconds - _combat.DownedStartedAt.Microseconds));
                _combat.Collections.DownedMicros=checked(_combat.Collections.DownedMicros+delay.Microseconds);
                var resume = new List<ScheduledEvent>();
                foreach (var entry in _combat.PausedEvents)
                    if (_heroAttackPolicy == HeroDownedAttackClockPolicy.PauseRemaining ||
                        entry.Kind != ScheduledEventKind.Attack || entry.Owner.Value != hero.InstanceId)
                        resume.Add(entry);
                scheduler.ResumePending(resume, delay);
                foreach (var actor in _combat.Actors)
                {
                    if (actor.IsHero)
                    {
                        if (_heroAttackPolicy == HeroDownedAttackClockPolicy.PauseRemaining &&
                            actor.NextAttackAt.CompareTo(_combat.DownedStartedAt) >= 0)
                            actor.NextAttackAt = actor.NextAttackAt.Add(delay);
                    }
                    else
                    {
                        foreach(var key in new List<string>(actor.PowerAmounts.Keys))if(key.StartsWith("debt.",StringComparison.Ordinal)){var amount=actor.PowerAmounts[key];actor.PowerAmounts.Remove(key);actor.PowerAmounts["debt."+checked(long.Parse(key.Substring(5),System.Globalization.CultureInfo.InvariantCulture)+delay.Microseconds)]=amount;}
                        // An effect can rebase enemy HP while regeneration is paused.
                        actor.RegenAnchorAt = actor.RegenAnchorAt.CompareTo(_combat.DownedStartedAt) > 0
                            ? scheduler.Now
                            : actor.RegenAnchorAt.Add(delay);
                        if (actor.Life == ActorLifeState.Alive && actor.NextAttackAt.CompareTo(_combat.DownedStartedAt) >= 0)
                            actor.NextAttackAt = actor.NextAttackAt.Add(delay);
                    }
                }
                _combat.Boss.EnteredAt = _combat.Boss.EnteredAt.Add(delay);
                _combat.PausedEvents.Clear();
                _combat.DownedStartedAt = new SimTime(0);
                hero.Life = ActorLifeState.Alive;
                hero.RegenAnchorAt = scheduler.Now;
                hero.RegenAnchorHp = hero.Hp;
                if (_heroAttackPolicy != HeroDownedAttackClockPolicy.PauseRemaining)
                {
                    var stats = ResolveStats(_stats, hero, _combat);
                    if (stats.AttacksPerSecond > 0d)
                    {
                        hero.AttackClockRevision = checked(hero.AttackClockRevision + 1);
                        hero.NextAttackAt = _heroAttackPolicy == HeroDownedAttackClockPolicy.AttackImmediatelyOnRevive
                            ? scheduler.Now : scheduler.Now.Add(CombatMath.AttackInterval(stats));
                        scheduler.Schedule(hero.NextAttackAt, _attackPriority, ScheduledEventKind.Attack,
                            new InstanceId(hero.InstanceId), hero.AttackClockRevision, hero.DefinitionId);
                    }
                }
                if (Has("N87")) ReplaceTick("N87", hero, scheduler.Now.Add(SimDuration.FromSeconds(3)));
                if (Has("N71")) ReplaceTick("N71", hero, scheduler.Now.Add(SimDuration.FromSeconds(1)));
                _combat.Revived = true;
                LifeFacts.Add(new CombatLifeFact(false,scheduler.Now.Microseconds,hero.Hp,hero.MaxHp));
                _combat.LastRevive = scheduler.Now;
                OnRealRevival(hero);
                if ((_attackModifiers as CatalogAttackModifierPolicy)?.Owns("N61") == true) RefreshStat(EffectDefinition.ReturningFuryBuff, hero, hero);
            }

            private static void RequireStableClocksAndHp(DerivedStats before, DerivedStats after)
            {
                if (before.MaxHp.CompareTo(after.MaxHp) != 0 ||
                    before.AttacksPerSecond != after.AttacksPerSecond)
                    throw new NotSupportedException("Timed MaxHP or Attack Speed changes require an explicit live transition policy.");
            }

            private static long RecoveryTimeMicroseconds(GameNumber maxHp, GameNumber rate, SimTime now)
            {
                if (rate.CompareTo(GameNumber.Zero) <= 0 || maxHp.CompareTo(GameNumber.Zero) <= 0 || now.Microseconds < 0)
                    throw new InvalidOperationException("Downed recovery requires positive HP, regeneration and simulation time.");
                if(rate.Divide(GameNumber.FromInt64(1000000)).CompareTo(maxHp)>0)
                    throw new NotSupportedException("Sub-microsecond recovery requires an exact sub-unit timeline.");
                long limit = long.MaxValue - now.Microseconds;
                long upper = 1;
                while (!Recovered(upper, maxHp, rate))
                {
                    if (upper == limit) throw new OverflowException("Revive time exceeds the simulation time range.");
                    upper = upper > limit / 2 ? limit : upper * 2;
                }
                long lower = 0;
                while (lower + 1 < upper)
                {
                    long midpoint = lower + (upper - lower) / 2;
                    if (Recovered(midpoint, maxHp, rate)) upper = midpoint;
                    else lower = midpoint;
                }
                return upper;
            }

            private static bool Recovered(long microseconds, GameNumber maxHp, GameNumber rate) =>
                rate.Multiply(GameNumber.FromInt64(microseconds).Divide(GameNumber.FromInt64(1000000)))
                    .CompareTo(maxHp) >= 0;

            private ActorState Find(ulong id)
            {
                foreach (var actor in _combat.Actors) if (actor.InstanceId == id) return actor;
                throw new InvalidOperationException("Scheduled actor or selected target is absent: " + id);
            }
        }
    }
}
