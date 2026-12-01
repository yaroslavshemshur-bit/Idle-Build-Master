using System;
using IBM.Domain;

namespace IBM.Application
{
    // Each application gets its own instance and expiry. Stale expiry revisions cannot remove a new stack.
    public sealed class EffectLifetimeController
    {
        private readonly ContentCatalog _catalog;
        private readonly int _expiryPriority;
        public EffectLifetimeController(ContentCatalog catalog, int expiryPriority)
        { _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog)); _expiryPriority = expiryPriority; }

        public CombatState Apply(CombatState source, ContentId effectId, ulong sourceActorId, ulong ownerActorId)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var draft = source.Copy();
            var scheduler = SimulationScheduler.Restore(draft.Time, draft.NextScheduleSequence, draft.PendingEvents);
            ApplyInPlace(draft, scheduler, effectId, sourceActorId, ownerActorId);
            draft.NextScheduleSequence = scheduler.NextSequence;
            draft.PendingEvents.Clear();
            draft.PendingEvents.AddRange(scheduler.CapturePending());
            return draft;
        }

        public EffectInstanceState ApplyInPlace(CombatState draft, SimulationScheduler scheduler,
            ContentId effectId, ulong sourceActorId, ulong ownerActorId, SimDuration? duration = null)
        {
            if (draft == null || scheduler == null || (!draft.Active && !draft.IsResolving) ||
                !_catalog.Effects.TryGetValue(effectId, out var definition) ||
                definition.Duration.Microseconds <= 0)
                throw new InvalidOperationException("Timed effect has no authored positive duration.");
            bool sourcePresent = false, ownerPresent = false;
            foreach (var actor in draft.Actors)
            {
                if (actor.InstanceId == sourceActorId) sourcePresent = true;
                if (actor.InstanceId == ownerActorId) ownerPresent = true;
            }
            if (!sourcePresent || !ownerPresent || draft.NextEffectSequence == ulong.MaxValue)
                throw new InvalidOperationException("Timed effect actors or sequence are invalid.");
            var expiresAt = scheduler.Now.Add(duration ?? definition.Duration);
            if (effectId.Value == EffectDefinition.AcidShellDebuff)
                for (int i = draft.Effects.Count - 1; i >= 0; i--)
                {
                    var active = draft.Effects[i];
                    if (active.OwnerActorId != ownerActorId || active.DefinitionId != effectId) continue;
                    scheduler.SuspendPending(e => e.Kind == ScheduledEventKind.EffectExpire && e.Owner.Value == active.InstanceId);
                    draft.Effects.RemoveAt(i);
                }
            var effect = new EffectInstanceState { InstanceId = draft.NextEffectSequence++,
                DefinitionId = effectId, SourceActorId = sourceActorId, OwnerActorId = ownerActorId,
                CreatedAt = scheduler.Now, ExpiresAt = expiresAt, Stacks = 1,
                Revision = 1 };
            draft.Effects.Add(effect);
            scheduler.Schedule(effect.ExpiresAt, _expiryPriority, ScheduledEventKind.EffectExpire,
                new InstanceId(effect.InstanceId), effect.Revision, effect.DefinitionId);
            return effect;
        }

        internal static bool HasPersistentHeroState(CombatState combat) =>
            !combat.BloodBarrier.IsZero || combat.PendingEvents.Exists(IsPersistentHeroTick) ||
            combat.Actors.Exists(actor => actor.IsHero &&
                (actor.PowerCounters.ContainsKey("harvest.until") || actor.PowerCounters.ContainsKey("molt.wards") ||
                 actor.PowerCounters.ContainsKey(ReviewPowers.AgileStreak) || actor.PowerCounters.ContainsKey(ReviewPowers.QuietMicros) ||
                 !HeroBarrierPool.AgileAmount(actor).IsZero)) ||
            combat.Effects.Exists(effect => IsPersistentHeroBuff(effect.DefinitionId) &&
                effect.ExpiresAt.CompareTo(combat.Time) > 0);

        private static bool IsPersistentHeroBuff(ContentId id) =>
            id.Value == EffectDefinition.ReturningFuryBuff || id.Value == EffectDefinition.BattleFuryBuff || id.Value == "N77.regen";

        private static bool IsPersistentHeroTick(ScheduledEvent entry) =>
            entry.Kind == ScheduledEventKind.PeriodicTick && (entry.DefinitionId.Value == "N06" || entry.DefinitionId.Value == "N17");

        public CombatState CarryHeroEffects(CombatState previous, CombatState prepared, RunState run,
            AccountState account, bool onlyPersistent = false)
        {
            if (previous == null || prepared == null || (!onlyPersistent && (previous.Active || !prepared.Active)) ||
                prepared.Time.CompareTo(previous.Time) < 0 || prepared.Effects.Count != 0)
                throw new InvalidOperationException("Effect transfer needs a completed encounter and a fresh combat draft.");
            ActorState oldHero = null, newHero = null;
            foreach (var actor in previous.Actors)
                if (actor.IsHero)
                {
                    if (oldHero != null) throw new InvalidOperationException("Previous encounter has multiple heroes.");
                    oldHero = actor;
                }
            foreach (var actor in prepared.Actors)
                if (actor.IsHero)
                {
                    if (newHero != null) throw new InvalidOperationException("Prepared encounter has multiple heroes.");
                    newHero = actor;
                }
            if (oldHero == null || newHero == null || (!onlyPersistent && oldHero.Life != ActorLifeState.Alive))
                throw new InvalidOperationException("Timed effect transfer requires a hero in both encounters.");
            var draft = prepared.Copy();
            var scheduler = SimulationScheduler.Restore(draft.Time, draft.NextScheduleSequence,
                draft.PendingEvents);
            var hero = draft.Actors.Find(actor => actor.IsHero);
            if (hero.Life == ActorLifeState.Alive)
            {
                draft.BloodBarrier = GameNumber.Min(previous.BloodBarrier, hero.MaxHp.Multiply(GameNumber.Create(5, -1)));
                if (oldHero.PowerCounters.TryGetValue("harvest.until", out var harvestUntil) &&
                    harvestUntil > draft.Time.Microseconds && oldHero.PowerAmounts.TryGetValue("harvest", out var harvest))
                {
                    hero.PowerCounters["harvest.until"] = harvestUntil;
                    hero.PowerAmounts["harvest"] = harvest;
                }
                if (oldHero.PowerCounters.TryGetValue("molt.wards", out var wards) && wards > 0)
                    hero.PowerCounters["molt.wards"] = wards;
                foreach (var key in new[] { ReviewPowers.AgileStreak, ReviewPowers.QuietMicros, ReviewPowers.RhythmActive })
                    if (oldHero.PowerCounters.TryGetValue(key, out long count) && count > 0) hero.PowerCounters[key] = count;
                var agile = HeroBarrierPool.AgileAmount(oldHero);
                if (!agile.IsZero) hero.PowerAmounts[HeroBarrierPool.Agile] = agile;
                HeroBarrierPool.Clamp(draft, hero, draft.Time);
                foreach (var entry in previous.PendingEvents)
                    if (IsPersistentHeroTick(entry) && entry.Owner.Value == oldHero.InstanceId)
                        scheduler.Schedule(new SimTime(Math.Max(entry.Due.Microseconds, draft.Time.Microseconds)),
                            entry.PhasePriority, entry.Kind, new InstanceId(hero.InstanceId), entry.OwnerRevision, entry.DefinitionId);
            }
            bool carriedReturningFury = false;
            foreach (var effect in previous.Effects)
            {
                if (effect.OwnerActorId != oldHero.InstanceId ||
                    effect.ExpiresAt.CompareTo(draft.Time) <= 0) continue;
                if (effect.SourceActorId != oldHero.InstanceId) continue;
                bool returningFury = effect.DefinitionId.Value == EffectDefinition.ReturningFuryBuff;
                if (!IsPersistentHeroBuff(effect.DefinitionId) &&
                    (onlyPersistent || _catalog.Effects[effect.DefinitionId].Trigger == EffectTrigger.CombatCondition)) continue;
                if (!_catalog.Effects.TryGetValue(effect.DefinitionId, out var definition) ||
                    definition.Duration.Microseconds <= 0 || draft.NextEffectSequence == ulong.MaxValue)
                    throw new NotSupportedException("Hero effect cannot be carried into the next encounter: " + effect.DefinitionId);
                var carried = effect.Copy();
                carried.InstanceId = draft.NextEffectSequence++;
                carried.SourceActorId = newHero.InstanceId;
                carried.OwnerActorId = newHero.InstanceId;
                draft.Effects.Add(carried);
                carriedReturningFury |= returningFury;
                scheduler.Schedule(carried.ExpiresAt, _expiryPriority, ScheduledEventKind.EffectExpire,
                    new InstanceId(carried.InstanceId), carried.Revision, carried.DefinitionId);
            }
            if (draft.Active && _catalog.Balance != null)
            {
                var balance = _catalog.Balance;
                var stats = new CatalogHeroStatSnapshotProvider(_catalog, balance);
                var current = stats.Resolve(run, draft, account);
                if (hero.MaxHp != current.MaxHp)
                {
                    hero.MaxHp = draft.StartHp = current.MaxHp;
                    hero.Hp = GameNumber.Min(oldHero.Hp, hero.MaxHp);
                    hero.RegenAnchorHp = hero.Hp;
                    HeroBarrierPool.Clamp(draft, hero, draft.Time);
                }
                if (carriedReturningFury || ReviewPowers.HasRhythm(draft, hero))
                {
                    int priority = checked((int)balance.Require(new ContentId("gameplay.priority.attack"),
                        BalanceValueKind.Integer).Number.ToBoundedDouble());
                    RelativeCombatClockAdjustment.RescaleAttack(hero, scheduler,
                        stats.Resolve(run, prepared, account), current, priority);
                }
            }
            draft.NextScheduleSequence = scheduler.NextSequence;
            draft.PendingEvents.Clear();
            draft.PendingEvents.AddRange(scheduler.CapturePending());
            return draft;
        }

        public int ExpiryPriority => _expiryPriority;

        public void HandleExpire(CombatState combat, ScheduledEvent entry)
        {
            if (entry.Kind != ScheduledEventKind.EffectExpire)
                throw new ArgumentException("Not an effect-expiry event.", nameof(entry));
            for (int i = 0; i < combat.Effects.Count; i++)
            {
                var effect = combat.Effects[i];
                if (effect.InstanceId != entry.Owner.Value) continue;
                if (effect.Revision != entry.OwnerRevision || effect.DefinitionId != entry.DefinitionId)
                    return;
                if (effect.ExpiresAt.CompareTo(entry.Due) != 0)
                    throw new InvalidOperationException("Effect expiry clock disagrees with scheduled event.");
                combat.Effects.RemoveAt(i);
                return;
            }
        }
    }
}
