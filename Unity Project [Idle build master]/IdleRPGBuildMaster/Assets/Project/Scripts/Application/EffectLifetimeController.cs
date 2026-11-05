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
            var effect = new EffectInstanceState { InstanceId = draft.NextEffectSequence++,
                DefinitionId = effectId, SourceActorId = sourceActorId, OwnerActorId = ownerActorId,
                CreatedAt = scheduler.Now, ExpiresAt = scheduler.Now.Add(duration ?? definition.Duration), Stacks = 1,
                Revision = 1 };
            draft.Effects.Add(effect);
            scheduler.Schedule(effect.ExpiresAt, _expiryPriority, ScheduledEventKind.EffectExpire,
                new InstanceId(effect.InstanceId), effect.Revision, effect.DefinitionId);
            return effect;
        }

        public CombatState CarryHeroEffects(CombatState previous, CombatState prepared)
        {
            if (previous == null || prepared == null || previous.Active || !prepared.Active ||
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
            if (oldHero == null || newHero == null || oldHero.Life != ActorLifeState.Alive)
                throw new InvalidOperationException("Hero must be alive before carrying timed effects.");
            var draft = prepared.Copy();
            var scheduler = SimulationScheduler.Restore(draft.Time, draft.NextScheduleSequence,
                draft.PendingEvents);
            foreach (var effect in previous.Effects)
            {
                if (effect.OwnerActorId != oldHero.InstanceId ||
                    effect.ExpiresAt.CompareTo(draft.Time) <= 0) continue;
                if (effect.SourceActorId != oldHero.InstanceId || _catalog.Effects[effect.DefinitionId].Trigger == EffectTrigger.CombatCondition) continue;
                if (!_catalog.Effects.TryGetValue(effect.DefinitionId, out var definition) ||
                    definition.Duration.Microseconds <= 0 || draft.NextEffectSequence == ulong.MaxValue)
                    throw new NotSupportedException("Hero effect cannot be carried into the next encounter: " + effect.DefinitionId);
                var carried = effect.Copy();
                carried.InstanceId = draft.NextEffectSequence++;
                carried.SourceActorId = newHero.InstanceId;
                carried.OwnerActorId = newHero.InstanceId;
                draft.Effects.Add(carried);
                scheduler.Schedule(carried.ExpiresAt, _expiryPriority, ScheduledEventKind.EffectExpire,
                    new InstanceId(carried.InstanceId), carried.Revision, carried.DefinitionId);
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
