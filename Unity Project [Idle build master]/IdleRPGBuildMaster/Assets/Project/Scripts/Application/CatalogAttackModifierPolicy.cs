using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    public interface ICombatAttackModifierPolicy
    {
        ulong ReplaceTarget(ActorState attacker, ulong selectedTargetId, IRandomStream random);
        GameNumber ModifyBlock(ActorState attacker, ActorState target,
            GameNumber effectiveBlock, IRandomStream random);
    }

    // Power ID, then effect order. Independent bypass successes multiply remaining Block;
    // the first successful redirect wins. RNG draws stop after a successful redirect.
    public sealed class CatalogAttackModifierPolicy : ICombatAttackModifierPolicy
    {
        private readonly List<EffectDefinition> _redirect = new List<EffectDefinition>();
        private readonly List<EffectDefinition> _ignoreBlock = new List<EffectDefinition>();

        public CatalogAttackModifierPolicy(ContentCatalog catalog, RunState run)
        {
            if (catalog == null || run == null) throw new ArgumentNullException("Catalog and run are required.");
            var ids = new List<ContentId>(run.OwnedPowers);
            ids.Sort();
            foreach (var id in ids)
            {
                if (!catalog.Powers.TryGetValue(id, out var power))
                    throw new InvalidOperationException("Unknown owned Power: " + id);
                foreach (var effectId in power.EffectIds)
                {
                    var effect = catalog.Effects[effectId];
                    if (effect.Operation == EffectOperation.RedirectAttack)
                    {
                        if (effect.Trigger != EffectTrigger.OnIncomingAttack)
                            throw new NotSupportedException("Incoming-attack replacement has the wrong trigger.");
                        _redirect.Add(effect);
                    }
                    if (effect.Operation == EffectOperation.IgnoreBlock)
                    {
                        if (effect.Trigger != EffectTrigger.OnAttack ||
                            effect.Magnitude.CompareTo(GameNumber.Zero) < 0 ||
                            effect.Magnitude.CompareTo(GameNumber.One) > 0)
                            throw new NotSupportedException("Block bypass needs an authored OnAttack ratio effect.");
                        _ignoreBlock.Add(effect);
                    }
                }
            }
        }

        public ulong ReplaceTarget(ActorState attacker, ulong selectedTargetId, IRandomStream random)
        {
            if (attacker == null || random == null) throw new ArgumentNullException();
            if (!attacker.IsHero)
                foreach (var effect in _redirect)
                    if (Proc(effect, random)) return attacker.InstanceId;
            return selectedTargetId;
        }

        public GameNumber ModifyBlock(ActorState attacker, ActorState target,
            GameNumber effectiveBlock, IRandomStream random)
        {
            if (attacker == null || target == null || random == null) throw new ArgumentNullException();
            if (!attacker.IsHero || target.IsHero) return effectiveBlock;
            foreach (var effect in _ignoreBlock)
                if (Proc(effect, random))
                    effectiveBlock = effectiveBlock.Multiply(GameNumber.One.Subtract(effect.Magnitude));
            return effectiveBlock;
        }

        private static bool Proc(EffectDefinition effect, IRandomStream random) =>
            effect.Probability >= 1d || effect.Probability > 0d &&
            random.NextUnitDouble() < effect.Probability;
    }
}
