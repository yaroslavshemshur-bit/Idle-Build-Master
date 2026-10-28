using System;
using System.Numerics;
using IBM.Domain;

namespace IBM.Application
{
    // Exact integer power sums avoid a per-purchase loop even for late-game Max buys.
    public static class StatPurchaseQuote
    {
        public static GameNumber TotalCost(PrimaryStatKind stat, long owned, long count, BalanceCatalog balance)
        {
            if (owned < 0 || count < 0 || count > long.MaxValue - owned) throw new ArgumentOutOfRangeException();
            if (count == 0) return GameNumber.Zero;
            var scale = PrimaryStatProgression.Cost(stat, 1, balance);
            int power = checked((int)balance.Require(new ContentId("primary.upgrade.cost.power"), BalanceValueKind.Integer).Number.ToBoundedDouble());
            return scale.Multiply(GameNumber.Create(Sum(owned + count, power) - Sum(owned, power), 0));
        }

        public static long Affordable(PrimaryStatKind stat, long owned, GameNumber exp, BalanceCatalog balance)
        {
            long low = 0, high = long.MaxValue - owned;
            while (low < high)
            {
                long middle = low + (high - low) / 2 + 1;
                if (TotalCost(stat, owned, middle, balance).CompareTo(exp) <= 0) low = middle;
                else high = middle - 1;
            }
            return low;
        }

        private static BigInteger Sum(long n, int power)
        {
            var sums = new BigInteger[power + 1];
            sums[0] = n;
            for (int p = 1; p <= power; p++)
            {
                BigInteger value = BigInteger.Pow(new BigInteger(n) + 1, p + 1) - 1;
                BigInteger binomial = 1;
                for (int j = 0; j < p; j++)
                {
                    value -= binomial * sums[j];
                    binomial = binomial * (p + 1 - j) / (j + 1);
                }
                sums[p] = value / (p + 1);
            }
            return sums[power];
        }
    }
}
