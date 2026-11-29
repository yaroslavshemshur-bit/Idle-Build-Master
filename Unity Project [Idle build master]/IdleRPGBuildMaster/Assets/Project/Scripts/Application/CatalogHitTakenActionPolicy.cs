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

    public interface ICommittedCombatEffectPolicy
    {
        IReadOnlyList<EffectDefinition> Select(EffectTrigger trigger, IRandomStream random);
        bool Mitigates(ContentId effectId);
    }

    // Resolves the supported OnHitTaken operations in the documented priority tiers.
    // Power ID and authored effect order provide FIFO within each tier.
    public sealed class CatalogHitTakenActionPolicy : IHitTakenActionPolicy, ICommittedCombatEffectPolicy
    {
        private readonly ContentCatalog _catalog;
        private readonly Dictionary<ContentId, CatalogHitTakenActionPolicy> _enemyPolicies = new Dictionary<ContentId, CatalogHitTakenActionPolicy>();
        private readonly List<EffectDefinition> _committed = new List<EffectDefinition>();
        private readonly HashSet<ContentId> _mitigated = new HashSet<ContentId>();
        private readonly List<EffectDefinition> _damage = new List<EffectDefinition>();
        private readonly List<EffectDefinition> _stat = new List<EffectDefinition>();
        private readonly List<EffectDefinition> _counter = new List<EffectDefinition>();

        public CatalogHitTakenActionPolicy(ContentCatalog catalog, RunState run)
        {
            if (catalog == null || run == null) throw new ArgumentNullException();
            _catalog = catalog;
            var powers = new List<ContentId>(run.OwnedPowers);
            powers.Sort();
            foreach (var powerId in powers)
            {
                if (!catalog.Powers.TryGetValue(powerId, out var power))
                    throw new InvalidOperationException("Unknown owned Power: " + powerId);
                foreach (var effectId in power.EffectIds)
                {
                    var effect = catalog.Effects[effectId];
                    if (effect.Trigger == EffectTrigger.OnHit || effect.Trigger == EffectTrigger.OnDeath)
                    {
                        EffectCapabilities.Validate(effect);
                        if (effect.Operation != EffectOperation.ApplyStatus && effect.Id.Value != "N02.breach" && effect.Id.Value != "N57.acid") _committed.Add(effect);
                    }
                    if (effect.Basis == EffectBasis.RecipientMitigatedDamage) _mitigated.Add(effect.Id);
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
            DamageResolution directDamage, IRandomStream random) => Resolve(attacker,defender,directDamage,random,default);

        internal IReadOnlyList<HitTakenAction> Resolve(ActorState attacker, ActorState defender,
            DamageResolution directDamage, IRandomStream random, SimTime now)
        {
            if (attacker == null || defender == null || random == null) throw new ArgumentNullException();
            if (attacker.InstanceId == defender.InstanceId || attacker.IsHero == defender.IsHero) return Array.Empty<HitTakenAction>();
            if (!defender.IsHero)
            {
                bool contextual = defender.ExtraPowers.Length > 0 || !string.IsNullOrEmpty(defender.SealedPassive.Value) ||
                    ReviewPowers.HasPowerLocks(defender, now);
                if (!_enemyPolicies.TryGetValue(defender.DefinitionId, out var policy) || contextual)
                {
                    var run = new RunState("enemy-policy", EndlessContent.StageId);
                    run.OwnedPowers.UnionWith(EnemyPowerRules.TriggerPowers(_catalog,defender,now));
                    policy = new CatalogHitTakenActionPolicy(_catalog, run);
                    if (!contextual)
                        _enemyPolicies[defender.DefinitionId] = policy;
                }
                return policy.ResolveOwned(attacker, defender, directDamage, random);
            }
            return ResolveOwned(attacker, defender, directDamage, random);
        }
        private IReadOnlyList<HitTakenAction> ResolveOwned(ActorState attacker, ActorState defender, DamageResolution directDamage, IRandomStream random)
        {
            var result = new List<HitTakenAction>();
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
                        defender.InstanceId, effect.Recipient == EffectRecipient.IncomingSource ? attacker.InstanceId : defender.InstanceId, GameNumber.Zero));
            foreach (var effect in _counter)
                if (Proc(effect, random))
                    result.Add(new HitTakenAction(effect.Id, EffectOperation.RepeatAttack,
                        CombatEventPriority.Reaction, CombatEventOrigin.Reactive,
                        defender.InstanceId, attacker.InstanceId, GameNumber.Zero));
            return result;
        }

        public bool Mitigates(ContentId effectId) => _mitigated.Contains(effectId);

        public IReadOnlyList<EffectDefinition> Select(EffectTrigger trigger, IRandomStream random)
        {
            var result = new List<EffectDefinition>();
            foreach (var effect in _committed)
                if (effect.Trigger == trigger && Proc(effect, random)) result.Add(effect);
            return result;
        }

        private static bool Proc(EffectDefinition effect, IRandomStream random) =>
            effect.Probability >= 1d || effect.Probability > 0d &&
            random.NextUnitDouble() < effect.Probability;
    }
}
