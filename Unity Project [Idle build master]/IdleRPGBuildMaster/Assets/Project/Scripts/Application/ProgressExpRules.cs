using System;
using IBM.Domain;

namespace IBM.Application
{
    // World §Progress EXP: finite authored D10..280 automatic account awards.
    public static class ProgressExpRules
    {
        public const int TierCount=28;
        public static GameNumber TierFactor(int tier)
        {
            if(tier<1||tier>TierCount)throw new ArgumentOutOfRangeException(nameof(tier));
            return GameNumber.FromInt64(100+tier).Divide(GameNumber.FromInt64(100));
        }
        public static void Validate(AccountState account)
        {
            if(account.ProgressExpTier<0||account.ProgressExpTier>TierCount)
                throw new InvalidOperationException("Invalid Progress EXP award tier.");
        }
        public static GameNumber Factor(AccountState account)
        {
            if(account==null)return GameNumber.One;
            Validate(account);var factor=GameNumber.One;
            for(int t=1;t<=account.ProgressExpTier;t++)factor=factor.Multiply(TierFactor(t));
            return factor;
        }
        internal static void Credit(AccountState account,int creditedDepth)
        {
            Validate(account);
            int reached=Math.Min(TierCount,creditedDepth/10);
            while(account.ProgressExpTier<reached)account.ProgressExpTier++;
        }
    }
}
