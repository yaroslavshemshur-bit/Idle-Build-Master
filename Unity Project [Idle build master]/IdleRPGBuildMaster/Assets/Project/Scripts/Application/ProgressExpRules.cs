using System;
using IBM.Domain;

namespace IBM.Application
{
    // World progress: finite authored D10..560 automatic account awards.
    public static class ProgressExpRules
    {
        public const int TierCount=56;
        private const int MaximumMultiplier=160;
        private static readonly GameNumber[] cumulativeFactors = BuildCumulativeFactors();

        private static GameNumber[] BuildCumulativeFactors()
        {
            var factors = new GameNumber[TierCount + 1];
            factors[0] = GameNumber.One;
            for (int tier = 1; tier < factors.Length; tier++)
                factors[tier] = tier==TierCount?GameNumber.FromInt64(MaximumMultiplier):factors[tier - 1].Multiply(TierFactor(tier));
            return factors;
        }

        public static GameNumber TierFactor(int tier)
        {
            if(tier<1||tier>TierCount)throw new ArgumentOutOfRangeException(nameof(tier));
            // Later depth awards keep rewarding progress without raising the growth rate.
            double previousFinal=1;for(int i=1;i<=TierCount;i++)previousFinal*=1+Math.Min(i,14)/100d;
            return ResetRules.FromDouble(Math.Pow(1+Math.Min(tier,14)/100d,Math.Log(MaximumMultiplier)/Math.Log(previousFinal)));
        }
        public static void Validate(AccountState account)
        {
            if(account.ProgressExpTier<0||account.ProgressExpTier>TierCount)
                throw new InvalidOperationException("Invalid Progress EXP award tier.");
        }
        public static GameNumber Factor(AccountState account)
        {
            if(account==null)return GameNumber.One;
            Validate(account);
            return cumulativeFactors[account.ProgressExpTier];
        }
        internal static void Credit(AccountState account,int creditedDepth)
        {
            Validate(account);
            int reached=Math.Min(TierCount,creditedDepth/10);
            while(account.ProgressExpTier<reached)account.ProgressExpTier++;
        }
    }
}
