using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    public readonly struct ReactiveDamageRecord
    {
        public ContentId EffectId { get; }
        public ulong SourceActorId { get; }
        public ulong TargetActorId { get; }
        public GameNumber Damage { get; }
        public ReactiveDamageRecord(ContentId effectId, ulong sourceActorId, ulong targetActorId,
            GameNumber damage)
        { EffectId = effectId; SourceActorId = sourceActorId; TargetActorId = targetActorId; Damage = damage; }
    }

    public interface ICombatReactionPolicy
    {
        IReadOnlyList<ReactiveDamageRecord> ResolveHitTaken(ActorState attacker, ActorState defender,
            DamageResolution directDamage, IRandomStream random);
    }

    // OnHitTaken DealDamage uses D05's post-mitigation, pre-HP-clamp damage as its basis.
    // Each owned Power's effect is rolled in stable ID order and emits a non-recursive reactive action.
    public sealed class CatalogReactiveDamagePolicy : ICombatReactionPolicy
    {
        private readonly List<EffectDefinition> _effects = new List<EffectDefinition>();

        public CatalogReactiveDamagePolicy(ContentCatalog catalog, RunState run)
        {
            if (catalog == null || run == null) throw new ArgumentNullException("Catalog and run are required.");
            var powers = new List<ContentId>(run.OwnedPowers);
            powers.Sort();
            foreach (var powerId in powers)
            {
                if (!catalog.Powers.TryGetValue(powerId, out var power))
                    throw new InvalidOperationException("Unknown owned Power: " + powerId);
                foreach (var effectId in power.EffectIds)
                {
                    var effect = catalog.Effects[effectId];
                    if (effect.Trigger != EffectTrigger.OnHitTaken || effect.Operation != EffectOperation.DealDamage)
                        continue;
                    if (effect.Magnitude.CompareTo(GameNumber.Zero) < 0 || effect.Duration.Microseconds != 0 ||
                        effect.ChildEffectIds.Count != 0)
                        throw new NotSupportedException("Reactive damage requires a nonnegative instant ratio without child effects: " + effectId);
                    _effects.Add(effect);
                }
            }
        }

        public IReadOnlyList<ReactiveDamageRecord> ResolveHitTaken(ActorState attacker, ActorState defender,
            DamageResolution directDamage, IRandomStream random)
        {
            if (attacker == null || defender == null || random == null) throw new ArgumentNullException();
            var result = new List<ReactiveDamageRecord>();
            if (!defender.IsHero || attacker.IsHero || attacker.InstanceId == defender.InstanceId)
                return result;
            foreach (var effect in _effects)
            {
                if (effect.Probability <= 0d ||
                    effect.Probability < 1d && random.NextUnitDouble() >= effect.Probability)
                    continue;
                var damage = directDamage.ResolvedDamage.Multiply(effect.Magnitude);
                if (damage.CompareTo(GameNumber.Zero) > 0)
                    result.Add(new ReactiveDamageRecord(effect.Id, defender.InstanceId, attacker.InstanceId, damage));
            }
            return result;
        }
    }
}
