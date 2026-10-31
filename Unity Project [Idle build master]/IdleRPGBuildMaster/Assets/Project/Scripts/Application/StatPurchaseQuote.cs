using System;
using System.Numerics;
using IBM.Domain;

namespace IBM.Application
{
    public sealed class StatMaxCalculation
    {
        readonly PrimaryStatKind stat; readonly long owned; readonly GameNumber budget; readonly BalanceCatalog balance;
        long low, high, probe, stride=1, limit;
        bool? upward;
        bool bracketed;
        public bool IsComplete { get; private set; }
        public long Count => IsComplete?low:throw new InvalidOperationException("Stat Max is still calculating.");
        public StatMaxCalculation(PrimaryStatKind kind,long purchased,GameNumber exp,BalanceCatalog catalog)
        {
            if(purchased<0||exp.Coefficient.Sign<0)throw new ArgumentOutOfRangeException(nameof(purchased));
            stat=kind;owned=purchased;budget=exp;balance=catalog;high=limit=long.MaxValue-owned;
            IsComplete=high==0;
            if(!IsComplete)probe=StatPurchaseQuote.PreviewCount(stat,owned,budget,balance);
        }
        public void Advance(int comparisons)
        {
            if(comparisons<0)throw new ArgumentOutOfRangeException(nameof(comparisons));
            for(int i=0;i<comparisons&&!IsComplete;i++)
            {
                long middle=bracketed?low+(high-low)/2+1:probe;
                bool fits=StatPurchaseQuote.TotalCost(stat,owned,middle,balance).CompareTo(budget)<=0;
                if(fits)low=middle;else high=middle-1;
                IsComplete=low==high;
                if(IsComplete||bracketed)continue;
                if(!upward.HasValue)upward=fits;
                else if(upward.Value!=fits){bracketed=true;continue;}
                // The estimate only chooses probes. Every bound is established by an
                // exact comparison, with exponential expansion if the estimate is poor.
                probe=upward.Value?low+Math.Min(stride,limit-low):Math.Max(0,high+1-Math.Min(stride,high+1));
                stride=stride>long.MaxValue/2?long.MaxValue:stride*2;
            }
        }
    }
    // Exact integer power sums avoid a per-purchase loop even for late-game Max buys.
    public static class StatPurchaseQuote
    {
        public static GameNumber TotalCost(PrimaryStatKind stat, long owned, long count, BalanceCatalog balance)
        {
            if (owned < 0 || count < 0 || count > long.MaxValue - owned) throw new ArgumentOutOfRangeException();
            if (count == 0) return GameNumber.Zero;
            PrimaryStatProgression.CostParameters(stat,balance,out var scale,out int power);
            // Keep the integer polynomial exact through multiplication by the authored
            // coefficient; canonical price gets one final rounding, including count=1.
            return GameNumber.Create(scale.Coefficient*(Sum(owned + count, power) - Sum(owned, power)),scale.Exponent);
        }

        public static long Affordable(PrimaryStatKind stat, long owned, GameNumber exp, BalanceCatalog balance)
        {
            if(owned<0||exp.Coefficient.Sign<0)throw new ArgumentOutOfRangeException(nameof(owned));
            long low = 0, high = long.MaxValue - owned;
            while (low < high)
            {
                long middle = low + (high - low) / 2 + 1;
                if (TotalCost(stat, owned, middle, balance).CompareTo(exp) <= 0) low = middle;
                else high = middle - 1;
            }
            return low;
        }

        // Read-only estimate, never a command price. Exact Max stays on the click path.
        public static long PreviewCount(PrimaryStatKind stat,long owned,GameNumber exp,BalanceCatalog balance)
        {
            long limit=long.MaxValue-owned;
            if(limit==0||exp.IsZero)return 0;
            var first=PrimaryStatProgression.Cost(stat,owned+1,balance);
            if(first.CompareTo(exp)>0)return 0;
            int power=(int)balance.Require(new ContentId("primary.upgrade.cost.power"),BalanceValueKind.Integer).Number.ToBoundedDouble();
            var scale=PrimaryStatProgression.Cost(stat,1,balance);
            double b=exp.Log2()-scale.Log2()+Math.Log(power+1,2);
            double a=owned==0?double.NegativeInfinity:(power+1)*Math.Log(owned,2);
            double biggest=Math.Max(a,b);
            double root=(biggest+Math.Log(1+Math.Pow(2,Math.Min(a,b)-biggest),2))/(power+1);
            double estimate;
            if(owned>0&&b-a < -8)
                estimate=Math.Pow(2,exp.Log2()-scale.Log2()-power*Math.Log(owned,2));
            else estimate=Math.Pow(2,root)-owned;
            if(estimate>=limit)return limit;
            return Math.Max(1,(long)Math.Floor(Math.Max(0,estimate)));
        }
        public static GameNumber PreviewCost(PrimaryStatKind stat,long owned,long count,BalanceCatalog balance)
        {
            if(count==0)return GameNumber.Zero;
            if(count==1)return PrimaryStatProgression.Cost(stat,checked(owned+1),balance);
            int power=(int)balance.Require(new ContentId("primary.upgrade.cost.power"),BalanceValueKind.Integer).Number.ToBoundedDouble();
            var scale=PrimaryStatProgression.Cost(stat,1,balance);
            var lower=ResetRules.Pow(GameNumber.FromInt64(owned),power+1);
            var upper=ResetRules.Pow(GameNumber.FromInt64(checked(owned+count)),power+1);
            return scale.Multiply(upper.Subtract(lower)).Divide(GameNumber.FromInt64(power+1));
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
