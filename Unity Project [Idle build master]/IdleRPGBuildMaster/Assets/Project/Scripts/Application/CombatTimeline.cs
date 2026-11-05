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
        public CombatAttackRecord(SimTime time, ulong attackerId, ulong targetId, BasicAttackResult result, bool heroRemovedHalfMaxHp = false)
        { Time = time; AttackerId = attackerId; TargetId = targetId; Result = result; HeroRemovedHalfMaxHp = heroRemovedHalfMaxHp; }
    }

    // Committed observer facts, never replayed as gameplay commands or serialized into saves.
    public readonly struct CombatVitalFact
    {
        public readonly ulong ActorId;public readonly GameNumber Amount;public readonly bool Healing,Hero;
        public readonly CombatEventOrigin Origin;
        public CombatVitalFact(ulong id,GameNumber amount,bool healing,bool hero,CombatEventOrigin origin=CombatEventOrigin.DirectAttack)
        {ActorId=id;Amount=amount;Healing=healing;Hero=hero;Origin=origin;}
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
        public GameNumber OverkillPacket { get; internal set; }
        public bool HeroWasDowned { get; internal set; }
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
    public static class CombatTimeline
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
            var advance = scheduler.AdvanceTo(targetTime, maxEvents, handler);
            draft.IsResolving = false;
            draft.Time = scheduler.Now;
            draft.NextScheduleSequence = scheduler.NextSequence;
            draft.PendingEvents.Clear();
            if (draft.Active || HasDownedHero(draft)) draft.PendingEvents.AddRange(scheduler.CapturePending());
            randomDraft.Combat.State = random.State;
            return new CombatTimelineResult(draft, randomDraft, advance,
                handler.Attacks.ToArray(), handler.Reactions.ToArray(), handler.HitTakenActions.ToArray(),handler.Vitals.ToArray())
                {OverkillPacket=handler.OverkillPacket,HeroWasDowned=handler.HeroWasDowned};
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

        private sealed class OrdinaryAttackHandler : IScheduledEventHandler, IScheduledBoundary
        {
            private readonly CombatState _combat;
            private readonly SimulationScheduler _scheduler;
            private readonly Pcg32 _random;
            private readonly ICombatStatsProvider _stats;
            private readonly ICombatTargetPolicy _targets;
            private readonly BalanceCatalog _balance;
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
                _reactions = reactions;
                _timedHitEffects = timedHitEffects;
                _hitTakenActions = hitTakenActions;
                _onHitControl = onHitControl;
                _account=account;_ordinary=ordinary;
                _observeCommitted=observeCommitted;
            }

            public void AdvanceContinuous(SimTime from, SimTime to)
            {
                if (!_combat.Active && !HasDownedHero(_combat)) return;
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
                        ? CombatMath.DeathRegenerationPerSecond(ResolveStats(_stats, actor, _combat), _balance).Multiply(ResetRules.DeathFactor(_account))
                        : ResolveStats(_stats, actor, _combat).RegenPerSecond;
                    var gain = rate.Multiply(duration);
                    var priorHp=actor.Hp;
                    actor.Hp = GameNumber.Min(actor.MaxHp, actor.RegenAnchorHp.Add(gain));
                    if(actor.Hp.CompareTo(priorHp)>0)Vitals.Add(new CombatVitalFact(actor.InstanceId,actor.Hp.Subtract(priorHp),true,actor.IsHero));
                }
                _combat.Time=to;
                _observeCommitted?.Invoke(_combat,GameNumber.Zero);
            }

            public void Handle(ScheduledEvent scheduled, SimulationScheduler scheduler)
            {
                _combat.Time=scheduler.Now;
                _incoming=GameNumber.Zero;
                HandleCore(scheduled,scheduler);
                // Part of the enclosing draft transaction, never an external observer.
                _observeCommitted?.Invoke(_combat,_incoming);
            }

            private void HandleCore(ScheduledEvent scheduled, SimulationScheduler scheduler)
            {
                if (scheduled.Kind == ScheduledEventKind.Revive)
                {
                    Revive(scheduled, scheduler);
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
                _executingAttacker = attacker.InstanceId;
                ulong targetId = _targets.ChooseTarget(attacker, _combat.Actors);
                if (_attackModifiers != null)
                    targetId = _attackModifiers.ReplaceTarget(attacker, targetId, _random);
                var target = Find(targetId);
                bool selfRedirect = !attacker.IsHero && target.InstanceId == attacker.InstanceId;
                if (target.Life != ActorLifeState.Alive ||
                    (target.IsHero == attacker.IsHero && !selfRedirect))
                    throw new InvalidOperationException("Target policy returned a dead or friendly actor.");
                if (attacker.IsHero && _combat.AimTarget != target.InstanceId)
                {
                    _combat.ConsecutiveHits = _combat.HunterCharges = 0;
                    _combat.AimTarget = target.InstanceId;
                    _combat.AimMisses = _combat.AimCharges = 0;
                }
                var attackerStats = ResolveStats(_stats, attacker, _combat);
                var targetStats = ResolveStats(_stats, target, _combat);
                var block = _bossCycle == null ? targetStats.Block :
                    _bossCycle.EffectiveBlock(_combat, target, targetStats.Block);
                if (_attackModifiers != null)
                    block = _attackModifiers.ModifyBlock(attacker, target, block, _random);
                var powers = _attackModifiers as CatalogAttackModifierPolicy;
                bool heavySwing = false;
                if (attacker.IsHero && powers != null && powers.HeavySwingDelay > 0)
                {
                    _combat.SwingAttempts = (_combat.SwingAttempts + 1) % 3;
                    heavySwing = _combat.SwingAttempts == 0;
                }
                double chance = CombatMath.HitChance(attackerStats, targetStats, _balance);
                var attack = new BasicAttackResult(false, chance, default);
                if (_random.NextUnitDouble() < chance)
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
                            block = _bossCycle == null ? targetStats.Block : _bossCycle.EffectiveBlock(_combat, target, targetStats.Block);
                            _combat.MirrorHits = 0;
                        }
                        else _combat.MirrorHits++;
                    }
                    attack = BasicAttackResolver.ResolveHit(chance, attackerStats, targetStats, target.Hp, block,
                        _random, _balance, attacker.IsHero && powers?.RollDamageTwice == true, maximumRoll: heavySwing);
                }
                bool hunterProc = false;
                if (attacker.IsHero)
                {
                    _combat.ConsecutiveHits = attack.Hit ? Math.Min(12, _combat.ConsecutiveHits + 1) : 0;
                    _combat.BestHitStreak = Math.Max(_combat.BestHitStreak, _combat.ConsecutiveHits);
                    if (powers != null && !powers.HunterFraction.IsZero)
                    {
                        _combat.HunterCharges = attack.Hit ? _combat.HunterCharges + 1 : Math.Max(0, _combat.HunterCharges - 1);
                        hunterProc = _combat.HunterCharges == 4;
                        if (hunterProc) _combat.HunterCharges = 0;
                    }
                    if (!_combat.TookOpeningHit) _combat.OpeningAttacks = Math.Min(6, _combat.OpeningAttacks + 1);
                    if (powers?.HasMomentum == true) _combat.Momentum = Math.Min(3, _combat.Momentum + 1);
                    _combat.AimMisses = attack.Hit ? 0 : Math.Min(3, _combat.AimMisses + 1);
                    if (powers?.HasAim == true) _combat.AimCharges = attack.Hit ? 0 : Math.Min(3, _combat.AimCharges + 1);
                    if (_combat.AimMisses == 3) target.MissedThreeTimes = true;
                }
                else if (target.IsHero && attack.Hit)
                {
                    if (_combat.CoverReady && powers != null && !powers.CoverLimit.IsZero)
                    {
                        _combat.CoverReady = false;
                        var loss = GameNumber.Min(attack.Damage.ActualHpLost, target.MaxHp.Multiply(powers.CoverLimit));
                        var remaining = target.Hp.Subtract(loss);
                        attack = new BasicAttackResult(true, chance, new DamageResolution(attack.Damage.ResolvedDamage,
                            attack.Damage.ProposedHp, remaining, loss, false));
                    }
                    if (!attack.Damage.FinalHp.IsZero && attack.Damage.ActualHpLost.Multiply(GameNumber.FromInt64(2)).CompareTo(target.MaxHp) >= 0)
                        _combat.SurvivedHeavyHit = true;
                    _combat.TookOpeningHit = true;
                    if (_combat.Momentum > 0)
                    {
                        _combat.Momentum = 0;
                        RelativeCombatClockAdjustment.RescaleAttack(target, scheduler, targetStats,
                            ResolveStats(_stats, target, _combat), _attackPriority);
                    }
                }
                var hpBefore=target.Hp;
                Attacks.Add(new CombatAttackRecord(scheduler.Now, attacker.InstanceId, target.InstanceId, attack, attacker.IsHero && attack.Hit &&
                    attack.Damage.ActualHpLost.Multiply(GameNumber.FromInt64(2)).CompareTo(target.MaxHp) >= 0));
                bool heroBecameDowned = false;
                if (attack.Hit)
                {
                    if(target.IsHero)_incoming=_incoming.Add(attack.Damage.ResolvedDamage);
                    if(attack.Damage.ActualHpLost.CompareTo(GameNumber.Zero)>0)Vitals.Add(new CombatVitalFact(target.InstanceId,attack.Damage.ActualHpLost,false,target.IsHero));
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
                            bool enemyAlive = false;
                            foreach (var actor in _combat.Actors)
                                if (!actor.IsHero && actor.Life == ActorLifeState.Alive) enemyAlive = true;
                            if (!enemyAlive) _combat.Active = false;
                        }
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
                    if (attacker.IsHero && _bossCycle != null)
                        _bossCycle.OnSuccessfulDirectHeroHit(_combat, scheduler, target.InstanceId);
                    if (attacker.IsHero && _onHitControl != null && target.Life == ActorLifeState.Alive)
                        _onHitControl.OnHeroHit(_combat, scheduler, target, targetStats, _random, _attackPriority);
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
                            var after = ResolveStats(_stats, target, _combat);
                            RequireStableClocksAndHp(before, after);
                        }
                    }
                    if (_hitTakenActions != null && !attacker.IsHero && target.IsHero)
                    {
                        var actions = _hitTakenActions.Resolve(attacker, target, attack.Damage, _random);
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
                                        packet = Mitigate(target, attacker, packet, false);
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
                        bool enemyAlive = false;
                        foreach (var actor in _combat.Actors)
                            if (!actor.IsHero && actor.Life == ActorLifeState.Alive) enemyAlive = true;
                        if (!enemyAlive) _combat.Active = false;
                    }
                }
                if (hunterProc && target.Life == ActorLifeState.Alive)
                    ApplyPacket(new ContentId("N07.mark"), attacker, target, target.MaxHp.Multiply(powers.HunterFraction), true);
                if(attacker.IsHero&&_ordinary&&target.Life==ActorLifeState.Dead&&attack.Hit&&!attack.Damage.FatalPreventionApplied)
                {
                    _combat.Time=scheduler.Now;
                    var packet=GameNumber.Max(GameNumber.Zero,attack.Damage.ResolvedDamage.Subtract(hpBefore))
                        .Multiply(ResetRules.FromDouble(ResetRules.OverkillFraction(_account)));
                    OverkillPacket=OverkillDamage.Apply(_combat,packet,_stats,_targets,_balance,ResetRules.OverkillFraction(_account),Vitals);
                }
                if (_combat.Active && attacker.Life == ActorLifeState.Alive &&
                    attacker.StunnedUntil.CompareTo(scheduler.Now) <= 0 &&
                    ResolveStats(_stats, attacker, _combat).AttacksPerSecond > 0d)
                {
                    attackerStats = ResolveStats(_stats, attacker, _combat);
                    var interval = CombatMath.AttackInterval(attackerStats);
                    if (heavySwing) interval = new SimDuration(checked((long)Math.Ceiling(interval.Microseconds * (1 + powers.HeavySwingDelay))));
                    attacker.NextAttackAt = scheduler.Now.Add(interval);
                    _scheduler.Schedule(attacker.NextAttackAt, _attackPriority, ScheduledEventKind.Attack,
                        new InstanceId(attacker.InstanceId), attacker.AttackClockRevision, attacker.DefinitionId);
                }
                _executingAttacker = 0;
                if (heroBecameDowned)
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
            }

            private GameNumber Mitigate(ActorState source, ActorState recipient, GameNumber damage, bool bypass)
            {
                var stats = ResolveStats(_stats, recipient, _combat);
                var block = _bossCycle == null ? stats.Block : _bossCycle.EffectiveBlock(_combat, recipient, stats.Block);
                if (bypass && _attackModifiers != null) block = _attackModifiers.ModifyBlock(source, recipient, block, _random);
                return CombatMath.ApplyBlock(damage, block, _balance);
            }

            private void ApplyPacket(ContentId effectId, ActorState source, ActorState recipient, GameNumber damage, bool ignoreBlock = false)
            {
                var resolved = ignoreBlock ? damage : Mitigate(source, recipient, damage, true);
                var lost = GameNumber.Min(recipient.Hp, resolved);
                recipient.Hp = recipient.Hp.Subtract(lost);
                recipient.RegenAnchorAt = _scheduler.Now;
                recipient.RegenAnchorHp = recipient.Hp;
                Reactions.Add(new ReactiveDamageRecord(effectId, source.InstanceId, recipient.InstanceId, resolved));
                if (!lost.IsZero) Vitals.Add(new CombatVitalFact(recipient.InstanceId, lost, false, false, CombatEventOrigin.Reactive));
                if (recipient.Hp.IsZero) recipient.Life = ActorLifeState.Dead;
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
                        var amount = GameNumber.Min(hero.MaxHp.Subtract(hero.Hp), damage.ResolvedDamage.Multiply(effect.Magnitude));
                        hero.Hp = hero.Hp.Add(amount);
                        hero.RegenAnchorAt = _scheduler.Now;
                        hero.RegenAnchorHp = hero.Hp;
                        if (!amount.IsZero) Vitals.Add(new CombatVitalFact(hero.InstanceId, amount, true, true, CombatEventOrigin.StateTransition));
                    }
                }
            }

            private void ApplyStat(ContentId effectId, ActorState source, ActorState owner)
            {
                if (owner.Life == ActorLifeState.Dead || owner.Hp.IsZero && !owner.IsHero) return;
                var before = ResolveStats(_stats, owner, _combat);
                _effects.ApplyInPlace(_combat, _scheduler, effectId, source.InstanceId, owner.InstanceId);
                Transition(owner, before, ResolveStats(_stats, owner, _combat));
                _observeCommitted?.Invoke(_combat,GameNumber.Zero);
            }

            private void Transition(ActorState actor, DerivedStats before, DerivedStats after)
            {
                if (actor.MaxHp != after.MaxHp)
                    actor.Hp = CombatMath.RebaseCurrentHp(actor.Hp, actor.MaxHp, after.MaxHp);
                actor.MaxHp = after.MaxHp;
                actor.RegenAnchorAt = _scheduler.Now;
                actor.RegenAnchorHp = actor.Hp;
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
                var priorHp=attacker.Hp;
                attacker.Hp = GameNumber.Max(GameNumber.Zero, attacker.Hp.Subtract(reaction.Damage));
                if(priorHp.CompareTo(attacker.Hp)>0)Vitals.Add(new CombatVitalFact(attacker.InstanceId,priorHp.Subtract(attacker.Hp),false,attacker.IsHero,CombatEventOrigin.Reactive));
                attacker.RegenAnchorAt = scheduler.Now;
                attacker.RegenAnchorHp = attacker.Hp;
            }

            private void ApplyCounterAttack(ActorState hero, ActorState enemy, SimulationScheduler scheduler)
            {
                if (hero.Life != ActorLifeState.Alive || enemy.Life != ActorLifeState.Alive || enemy.Hp.IsZero)
                    return;
                var heroStats = ResolveStats(_stats, hero, _combat);
                var enemyStats = ResolveStats(_stats, enemy, _combat);
                var block = _bossCycle == null ? enemyStats.Block :
                    _bossCycle.EffectiveBlock(_combat, enemy, enemyStats.Block);
                if (_attackModifiers != null)
                    block = _attackModifiers.ModifyBlock(hero, enemy, block, _random);
                var result = BasicAttackResolver.Resolve(heroStats, enemyStats, enemy.Hp,
                    block, _random, _balance);
                Attacks.Add(new CombatAttackRecord(scheduler.Now, hero.InstanceId, enemy.InstanceId, result));
                if(result.Hit&&result.Damage.ActualHpLost.CompareTo(GameNumber.Zero)>0)Vitals.Add(new CombatVitalFact(enemy.InstanceId,result.Damage.ActualHpLost,false,enemy.IsHero));
                if (!result.Hit) return;
                enemy.Hp = result.Damage.FinalHp;
                enemy.RegenAnchorAt = scheduler.Now;
                enemy.RegenAnchorHp = enemy.Hp;
                if (_bossCycle != null) _bossCycle.OnSuccessfulDirectHeroHit(_combat, scheduler, enemy.InstanceId);
                if (enemy.Hp.IsZero)
                {
                    enemy.Life = ActorLifeState.Dead;
                    bool alive = false;
                    foreach (var actor in _combat.Actors)
                        if (!actor.IsHero && actor.Life == ActorLifeState.Alive) alive = true;
                    if (!alive) _combat.Active = false;
                }
                else if (_onHitControl != null)
                    _onHitControl.OnHeroHit(_combat, scheduler, enemy, enemyStats, _random, _attackPriority);
            }

            private void EnterDowned(ActorState hero, SimulationScheduler scheduler)
            {
                HeroWasDowned=true;OverkillPacket=GameNumber.Zero;
                _combat.DownedStartedAt = scheduler.Now;
                _combat.DownedAttackPolicy = _heroAttackPolicy;
                var paused = scheduler.SuspendPending(entry =>
                {
                    if (entry.Kind == ScheduledEventKind.BossTransition) return true;
                    return entry.Kind == ScheduledEventKind.Attack;
                });
                _combat.PausedEvents.AddRange(paused);
                var cleared = new HashSet<ulong>();
                foreach (var effect in _combat.Effects)
                    if (effect.OwnerActorId == hero.InstanceId) cleared.Add(effect.InstanceId);
                if (cleared.Count != 0)
                {
                    scheduler.SuspendPending(entry =>
                        (entry.Kind == ScheduledEventKind.EffectExpire ||
                         entry.Kind == ScheduledEventKind.PeriodicTick) && cleared.Contains(entry.Owner.Value));
                    _combat.Effects.RemoveAll(effect => cleared.Contains(effect.InstanceId));
                }
                var rate = CombatMath.DeathRegenerationPerSecond(ResolveStats(_stats, hero, _combat), _balance).Multiply(ResetRules.DeathFactor(_account));
                long recoveryMicroseconds = RecoveryTimeMicroseconds(hero.MaxHp, rate, scheduler.Now);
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
                    return;
                }
                var delay = new SimDuration(checked(scheduler.Now.Microseconds - _combat.DownedStartedAt.Microseconds));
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
