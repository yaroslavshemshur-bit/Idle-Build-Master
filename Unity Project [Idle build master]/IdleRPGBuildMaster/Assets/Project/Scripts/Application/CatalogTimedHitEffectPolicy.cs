using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    public interface ITimedHitEffectPolicy
    {
        IReadOnlyList<ContentId> SelectHitTaken(ActorState attacker, ActorState defender, IRandomStream random);
    }

    // Initial OnHitTaken timed-stat handler. Proc order follows stable owned-Power IDs.
    // Other trigger families and combined reaction ordering belong to the action dispatcher.
    public sealed class CatalogTimedHitEffectPolicy : ITimedHitEffectPolicy
    {
        private readonly List<EffectDefinition> _effects = new List<EffectDefinition>();

        public CatalogTimedHitEffectPolicy(ContentCatalog catalog, RunState run)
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
                    if (effect.Trigger != EffectTrigger.OnHitTaken ||
                        effect.Operation != EffectOperation.ModifyStat) continue;
                    if (effect.Duration.Microseconds <= 0 || effect.ChildEffectIds.Count != 0)
                        throw new NotSupportedException("Triggered stat effect needs a positive duration and no child effects: " + effectId);
                    _effects.Add(effect);
                }
            }
        }

        public IReadOnlyList<ContentId> SelectHitTaken(ActorState attacker, ActorState defender,
            IRandomStream random)
        {
            if (attacker == null || defender == null || random == null) throw new ArgumentNullException();
            var selected = new List<ContentId>();
            if (attacker.IsHero || !defender.IsHero || attacker.InstanceId == defender.InstanceId)
                return selected;
            foreach (var effect in _effects)
                if (effect.Probability >= 1d || effect.Probability > 0d &&
                    random.NextUnitDouble() < effect.Probability)
                    selected.Add(effect.Id);
            return selected;
        }
    }
}
