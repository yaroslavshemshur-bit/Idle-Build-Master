using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    // Samples distinct eligible Powers by authored weights. A zero weight removes one
    // Power from normal offers; fixed milestone offers remain explicit content.
    public sealed class WeightedPowerOfferPolicy : IPowerOfferPolicy
    {
        private readonly int _optionCount;
        private readonly Dictionary<ContentId, double> _weights = new Dictionary<ContentId, double>();

        public WeightedPowerOfferPolicy(ContentCatalog content, BalanceCatalog balance)
        {
            if (content == null || balance == null) throw new ArgumentNullException();
            double count = balance.Require(new ContentId("power.offer.option_count"),
                BalanceValueKind.Integer).Number.ToBoundedDouble();
            if (count < 1 || count > int.MaxValue || Math.Truncate(count) != count)
                throw new InvalidOperationException("Power offer option count is invalid.");
            _optionCount = checked((int)count);
            foreach (var id in content.Powers.Keys)
            {
                double weight = balance.Require(new ContentId("power.offer.weight." + id.Value),
                    BalanceValueKind.Number).Number.ToBoundedDouble();
                if (double.IsNaN(weight) || double.IsInfinity(weight) || weight < 0d)
                    throw new InvalidOperationException("Power offer weight must be finite and nonnegative: " + id);
                _weights.Add(id, weight);
            }
        }

        public bool HasPositiveWeight(ContentId id)=>_weights.TryGetValue(id,out double weight)&&weight>0;

        public IReadOnlyList<ContentId> CreateOffer(ProgressMilestone milestone,
            IReadOnlyList<ContentId> eligiblePowers, IRandomStream random)
            =>CreateOffer(milestone,eligiblePowers,random,0);

        public IReadOnlyList<ContentId> CreateOffer(ProgressMilestone milestone,
            IReadOnlyList<ContentId> eligiblePowers, IRandomStream random,int additional)
        {
            if (eligiblePowers == null || random == null) throw new ArgumentNullException();
            var pool = new List<ContentId>();
            foreach (var id in eligiblePowers)
            {
                if (!_weights.TryGetValue(id, out double weight))
                    throw new InvalidOperationException("Eligible Power has no authored weight: " + id);
                if (weight > 0d) pool.Add(id);
            }
            pool.Sort();
            if (pool.Count == 0)
                throw new InvalidOperationException("Normal Power offer has no candidate with positive authored weight.");
            var offer = new ContentId[Math.Min(_optionCount+additional, pool.Count)];
            for (int i = 0; i < offer.Length; i++)
            {
                double total = 0d;
                foreach (var id in pool) total += _weights[id];
                if (double.IsInfinity(total) || total <= 0d)
                    throw new InvalidOperationException("Power offer weights have an invalid total.");
                double draw = random.NextUnitDouble() * total;
                int selected = pool.Count - 1;
                for (int candidate = 0; candidate < pool.Count; candidate++)
                {
                    draw -= _weights[pool[candidate]];
                    if (draw < 0d) { selected = candidate; break; }
                }
                offer[i] = pool[selected];
                pool.RemoveAt(selected);
            }
            return offer;
        }
    }
}
