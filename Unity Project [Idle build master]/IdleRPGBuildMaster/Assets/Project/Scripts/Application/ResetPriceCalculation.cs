using System;
using System.Globalization;
using System.Numerics;
using IBM.Domain;

namespace IBM.Application
{
    // A calculation owns no game state. Work is counted in individual price evaluations.
    // The caller may pause/cancel it at any step without granting or spending anything.
    internal sealed class ResetPriceSeries
    {
        internal readonly ResetUpgradeDefinition Definition;
        readonly GameNumber[] powers = new GameNumber[31];
        int powerCount = 1;
        internal ResetPriceSeries(ResetUpgradeDefinition definition)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            if (definition.BasePrice.Coefficient.Sign <= 0 || definition.Ratio.CompareTo(GameNumber.One) <= 0)
                throw new ArgumentException("Reset prices require positive base and growth above one.");
            powers[0] = definition.Ratio;
        }
        internal GameNumber Price(int level)
        {
            var result = GameNumber.One;
            for (int bit = 0; level > 0; bit++, level >>= 1)
            {
                while (powerCount <= bit)
                { powers[powerCount] = powers[powerCount - 1].Multiply(powers[powerCount - 1]); powerCount++; }
                if ((level & 1) != 0) result = result.Multiply(powers[bit]);
            }
            return ResetRules.RoundInteger(Definition.BasePrice.Multiply(result), true);
        }
    }

    // Positive directed decimal bounds. Precision is fixed; extended exponents prevent
    // an intentionally loose upper bound from overflowing a representable real answer.
    internal readonly struct ResetSumBound
    {
        const int Precision = 96;
        readonly BigInteger coefficient;
        readonly decimal exponent;
        internal ResetSumBound(GameNumber n) { coefficient = n.Coefficient; exponent = n.Exponent; }
        ResetSumBound(BigInteger c, decimal e, bool up)
        {
            int remove = Math.Max(0, Digits(c) - Precision);
            coefficient = Shift(c, remove, up); exponent = e + remove;
        }
        internal static int Digits(BigInteger n) => n.IsZero ? 1 : n.ToString(CultureInfo.InvariantCulture).Length;
        static BigInteger Shift(BigInteger c, decimal shift, bool up)
        {
            if (c.IsZero) return c;
            if (shift > Digits(c)) return up ? BigInteger.One : BigInteger.Zero;
            if (shift <= 0) return c * BigInteger.Pow(10, checked((int)-shift));
            var q = BigInteger.DivRem(c, BigInteger.Pow(10, (int)shift), out var r);
            return up && !r.IsZero ? q + 1 : q;
        }
        internal ResetSumBound Add(ResetSumBound other, bool up)
        {
            if (coefficient.IsZero) return other;
            if (other.coefficient.IsZero) return this;
            decimal target = Math.Max(exponent + Digits(coefficient), other.exponent + Digits(other.coefficient)) - Precision;
            return new ResetSumBound(Shift(coefficient, target-exponent, up) + Shift(other.coefficient, target-other.exponent, up), target, up);
        }
        internal ResetSumBound Multiply(long n, bool up) => new ResetSumBound(coefficient*n, exponent, up);
        internal GameNumber Round34() => GameNumber.Create(coefficient, checked((long)exponent));
        internal bool AtMost(GameNumber number)
        {
            if (coefficient.IsZero) return number.Coefficient.Sign >= 0;
            if (number.Coefficient.Sign <= 0) return false;
            decimal order = exponent + Digits(coefficient)-1;
            if (order != number.Order) return order < number.Order;
            decimal shift = exponent-number.Exponent;
            return shift >= 0 ? coefficient*BigInteger.Pow(10,(int)shift) <= number.Coefficient
                : coefficient <= number.Coefficient*BigInteger.Pow(10,(int)-shift);
        }
    }

    public sealed class ResetTotalCalculation
    {
        readonly ResetPriceSeries series;
        readonly int level, count;
        int visited;
        ResetSumBound low, high;
        ExactColumns exact;
        GameNumber cost;
        public bool IsComplete { get; private set; }
        public GameNumber Cost => IsComplete?cost:throw new InvalidOperationException("Reset total is still calculating.");
        public long PriceEvaluations { get; private set; }
        public bool UsesExactColumns => exact != null;
        internal ResetTotalCalculation(ResetPriceSeries prices, int start, int amount)
        {
            if (start < 0 || amount < 0 || start > prices.Definition.Cap || amount > prices.Definition.Cap-start)
                throw new ArgumentOutOfRangeException(nameof(amount));
            series=prices; level=start; count=amount;
            low=high=new ResetSumBound(GameNumber.Zero);
            IsComplete=amount==0; cost=GameNumber.Zero;
        }
        public void Advance(int priceBudget)
        {
            if (priceBudget < 0) throw new ArgumentOutOfRangeException(nameof(priceBudget));
            for (int work=0;work<priceBudget&&!IsComplete;work++)
            {
                if (exact != null)
                {
                    exact.AdvanceOne(); PriceEvaluations++;
                    if (exact.Complete) { cost=exact.Result; IsComplete=true; }
                    continue;
                }
                var price=series.Price(checked(level+count-visited-1)); visited++; PriceEvaluations++;
                low=low.Add(new ResetSumBound(price),false); high=high.Add(new ResetSumBound(price),true);
                int remaining=count-visited;
                if (visited%8!=0 && remaining!=0) continue;
                // Relative rounding error per multiply <=5e-34. For Int32 levels,
                // propagated factors stay within [1/2,2] of exact raw powers.
                // Since exact powers increase and ceil adds <1, each omitted price
                // is <=8*the current price. No rounded-geometric identity is assumed.
                var upper=remaining==0?high:high.Add(new ResetSumBound(price).Multiply(8L*remaining,true),true);
                var lower=low.Round34();
                try
                {
                    if (lower==upper.Round34()) { cost=lower; IsComplete=true; continue; }
                }
                catch (OverflowException) { /* Only the loose upper bound may overflow. */ }
                if (remaining==0) exact=new ExactColumns(series,level,count);
            }
        }

        // Rare exact fallback: stream base-10^9 columns, never store the whole sum
        // or all prices. Each scan discovers the next occupied column; huge empty
        // exponent gaps are skipped. Retain six leading blocks and a sticky bit.
        // Time can be long, but memory and work per Advance unit remain bounded.
        sealed class ExactColumns
        {
            const long Radix=1000000000;
            readonly ResetPriceSeries prices;
            readonly int start, count;
            int scan;
            long column, next=long.MaxValue, windowExponent;
            BigInteger columnSum, carry, window;
            bool sticky;
            internal bool Complete;
            internal GameNumber Result;
            internal ExactColumns(ResetPriceSeries source,int level,int n) { prices=source; start=level; count=n; }
            internal void AdvanceOne()
            {
                var price=prices.Price(checked(start+scan));
                long first=price.Exponent/9;
                var c=price.Coefficient*BigInteger.Pow(10,(int)(price.Exponent%9));
                for(long index=first;!c.IsZero;index++)
                {
                    c=BigInteger.DivRem(c,Radix,out var digit);
                    if(digit.IsZero)continue;
                    if(index==column)columnSum+=digit;
                    else if(index>column&&index<next)next=index;
                }
                scan++;
                if(scan<count)return;
                carry=BigInteger.DivRem(columnSum+carry,Radix,out var block);
                Store(block,column);
                // Carry has at most two base-10^9 blocks for an Int32 term count.
                while(!carry.IsZero && (next==long.MaxValue || column+1<next))
                { column++; carry=BigInteger.DivRem(carry,Radix,out block); Store(block,column); }
                if(next==long.MaxValue)
                { Result=RoundWindow(); Complete=true; return; }
                column=next; next=long.MaxValue; scan=0; columnSum=BigInteger.Zero;
            }
            void Store(BigInteger block,long index)
            {
                if(block.IsZero)return;
                long e=checked(index*9);
                long target=Math.Max(windowExponent,e-45);
                long shift=target-windowExponent;
                if(!window.IsZero && shift>0)
                {
                    if(shift>ResetSumBound.Digits(window)){sticky=true;window=BigInteger.Zero;}
                    else {window=BigInteger.DivRem(window,BigInteger.Pow(10,(int)shift),out var remainder);sticky|=!remainder.IsZero;}
                }
                window+=block*BigInteger.Pow(10,checked((int)(e-target)));windowExponent=target;
            }
            GameNumber RoundWindow()
            {
                int remove=Math.Max(0,ResetSumBound.Digits(window)-GameNumber.Precision);
                var divisor=BigInteger.Pow(10,remove);
                var q=BigInteger.DivRem(window,divisor,out var r);
                if(r*2>divisor || (r*2==divisor && (sticky||!q.IsEven)))q++;
                return GameNumber.Create(q,checked(windowExponent+remove));
            }
        }
    }

    public sealed class ResetQuoteCalculation
    {
        readonly ResetPriceSeries series;
        readonly int level;
        readonly GameNumber budget;
        int low, high, candidate;
        bool final;
        ResetTotalCalculation total;
        ResetPurchaseQuote result;
        public bool IsComplete { get; private set; }
        public ResetPurchaseQuote Result => IsComplete?result:throw new InvalidOperationException("Reset quote is still calculating.");
        public GameNumber Budget => budget;
        public GameNumber BudgetAfterPurchase => budget.Subtract(Result.Cost);
        public ResetQuoteCalculation(ResetUpgradeDefinition definition,int currentLevel,int batch,GameNumber balance)
        {
            if(batch!=0&&batch!=1&&batch!=10)throw new ArgumentOutOfRangeException(nameof(batch));
            if(currentLevel<0||currentLevel>definition.Cap||balance.Coefficient.Sign<0)throw new ArgumentOutOfRangeException(nameof(currentLevel));
            series=new ResetPriceSeries(definition);level=currentLevel;budget=balance;
            high=definition.Cap-level;if(batch!=0)high=Math.Min(high,batch);
        }
        public void Advance(int priceBudget)
        {
            if(priceBudget<0)throw new ArgumentOutOfRangeException(nameof(priceBudget));
            for(int work=0;work<priceBudget&&!IsComplete;work++)
            {
                if(total!=null)
                {
                    total.Advance(1);
                    if(!total.IsComplete)continue;
                    if(final){result=new ResetPurchaseQuote(low,total.Cost);IsComplete=true;continue;}
                    if(total.Cost.CompareTo(budget)<=0)low=candidate;else high=candidate-1;
                    total=null;continue;
                }
                if(low==high)
                {
                    if(low==0){result=new ResetPurchaseQuote(0,GameNumber.Zero);IsComplete=true;continue;}
                    total=new ResetTotalCalculation(series,level,low);final=true;continue;
                }
                candidate=low+(int)(((long)high-low+1)/2);
                var last=series.Price(checked(level+candidate-1));
                if(last.CompareTo(budget)>0){high=candidate-1;continue;}
                var upper=series.Definition.Ratio.CompareTo(GameNumber.Create(15,-1))>=0
                    ? new ResetSumBound(last).Multiply(16,true).Add(new ResetSumBound(GameNumber.FromInt64(candidate)),true)
                    : new ResetSumBound(last).Multiply(8L*candidate,true);
                if(upper.AtMost(budget)){low=candidate;continue;}
                total=new ResetTotalCalculation(series,level,candidate);
            }
        }
    }
}
