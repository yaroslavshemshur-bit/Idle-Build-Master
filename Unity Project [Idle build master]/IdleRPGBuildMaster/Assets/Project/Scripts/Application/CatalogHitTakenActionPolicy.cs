using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    public readonly struct HitTakenAction
    {
        public ContentId EffectId { get; }
        public EffectOperation Operation { get; }
        public CombatEventPriority Priority { get; }
        public CombatEventOrigin Origin { get; }
        public ulong SourceActorId { get; }
        public ulong TargetActorId { get; }
        public GameNumber Damage { get; }

        public HitTakenAction(ContentId effectId, EffectOperation operation,
            CombatEventPriority priority, CombatEventOrigin origin, ulong sourceActorId,
            ulong targetActorId, GameNumber damage)
        {
            EffectId = effectId; Operation = operation; Priority = priority; Origin = origin;
            SourceActorId = sourceActorId; TargetActorId = targetActorId; Damage = damage;
        }
    }

    public interface IHitTakenActionPolicy
    {
        IReadOnlyList<HitTakenAction> Resolve(ActorState attacker, ActorState defender,
            DamageResolution directDamage, IRandomStream random);
    }

    // Resolves the supported OnHitTaken operations in the documented priority tiers.
    // Power ID and authored effect order provide FIFO within each tier.
    public sealed class CatalogHitTakenActionPolicy : IHitTakenActionPolicy
    {
        private readonly List<EffectDefinition> _damage = new List<EffectDefinition>();
        private readonly List<EffectDefinition> _stat = new List<EffectDefinition>();
        private readonly List<EffectDefinition> _counter = new List<EffectDefinition>();

        public CatalogHitTakenActionPolicy(ContentCatalog catalog, RunState run)
        {
            if (catalog == null || run == null) throw new ArgumentNullException();
            var powers = new List<ContentId>(run.OwnedPowers);
            powers.Sort();
            foreach (var powerId in powers)
            {
                if (!catalog.Powers.TryGetValue(powerId, out var power))
                    throw new InvalidOperationException("Unknown owned Power: " + powerId);
                foreach (var effectId in power.EffectIds)
                {
                    var effect = catalog.Effects[effectId];
                    if (effect.Trigger != EffectTrigger.OnHitTaken) continue;
                    switch (effect.Operation)
                    {
                        case EffectOperation.DealDamage:
                            if (effect.Magnitude.CompareTo(GameNumber.Zero) < 0 ||
                                effect.Duration.Microseconds != 0 || effect.ChildEffectIds.Count != 0)
                                throw new NotSupportedException("Invalid instant reactive damage: " + effectId);
                            _damage.Add(effect);
                            break;
                        case EffectOperation.ModifyStat:
                            if (effect.Duration.Microseconds <= 0 || effect.ChildEffectIds.Count != 0)
                                throw new NotSupportedException("Invalid timed stat reaction: " + effectId);
                            _stat.Add(effect);
                            break;
                        case EffectOperation.RepeatAttack:
                            if (effect.Duration.Microseconds != 0 || effect.ChildEffectIds.Count != 0)
                                throw new NotSupportedException("Counterattack must be an instant action: " + effectId);
                            _counter.Add(effect);
                            break;
                        default:
                            throw new NotSupportedException("OnHitTaken operation needs an action handler: " + effectId);
                    }
                }
            }
        }

        public IReadOnlyList<HitTakenAction> Resolve(ActorState attacker, ActorState defender,
            DamageResolution directDamage, IRandomStream random)
        {
            if (attacker == null || defender == null || random == null) throw new ArgumentNullException();
            var result = new List<HitTakenAction>();
            if (attacker.IsHero || !defender.IsHero || attacker.InstanceId == defender.InstanceId)
                return result;
            foreach (var effect in _damage)
            {
                if (!Proc(effect, random)) continue;
                var damage = directDamage.ResolvedDamage.Multiply(effect.Magnitude);
                if (damage.CompareTo(GameNumber.Zero) > 0)
                    result.Add(new HitTakenAction(effect.Id, EffectOperation.DealDamage,
                        CombatEventPriority.DamageOrHealing, CombatEventOrigin.Reactive,
                        defender.InstanceId, attacker.InstanceId, damage));
            }
            foreach (var effect in _stat)
                if (Proc(effect, random))
                    result.Add(new HitTakenAction(effect.Id, EffectOperation.ModifyStat,
                        CombatEventPriority.Reaction, CombatEventOrigin.StateTransition,
                        defender.InstanceId, defender.InstanceId, GameNumber.Zero));
            foreach (var effect in _counter)
                if (Proc(effect, random))
                    result.Add(new HitTakenAction(effect.Id, EffectOperation.RepeatAttack,
                        CombatEventPriority.Reaction, CombatEventOrigin.Reactive,
                        defender.InstanceId, attacker.InstanceId, GameNumber.Zero));
            return result;
        }

        private static bool Proc(EffectDefinition effect, IRandomStream random) =>
            effect.Probability >= 1d || effect.Probability > 0d &&
            random.NextUnitDouble() < effect.Probability;
    }
}
