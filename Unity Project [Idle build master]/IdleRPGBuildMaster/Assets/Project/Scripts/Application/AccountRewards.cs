using System;
using System.Globalization;
using IBM.Domain;

namespace IBM.Application
{
    // Account-owned, compact monotonic receipts. No tick or operation-id journal.
    [Serializable]
    public sealed class AccountRewards
    {
        public long Balance;
        public long CrystalsSpent;
        public long PositiveResets, BossRuns, ActiveDays, CollectionTiers;
        public long PaidResets, PaidBosses, PaidDays, PaidCollections;
        public string BossRunId;
        public string Period;
        public long ActiveTicks, LastHttpsTicks, ActivityThroughUtcTicks;
        public bool LoginEligible, LoginClaimed, ActiveClaimed, ActiveCompleted, ActivityRewardClaimed;
        public bool Initialized = true;
        public bool DeveloperGiftClaimed;
        public bool TreasuryNotification=>!string.IsNullOrEmpty(Period)&&(!LoginClaimed||!ActiveClaimed);
        public AccountRewards Copy() => (AccountRewards)MemberwiseClone();
        public static readonly long[] StandardThresholds = {1,5,20,50,100};
        public static readonly long[] StandardAmounts = {10,20,30,40,50};
        public static readonly long[] DayThresholds = {3,7,14,30,60,90};
        public static readonly long[] DayAmounts = {10,15,20,25,35,45};
        public static readonly long[] CollectionThresholds = {1,3,6,10,15};
        public const long RequiredTicks = 900 * TimeSpan.TicksPerSecond;
        public static long Credit(long balance,long amount)
        {if(balance<0||amount<0)throw new ArgumentOutOfRangeException();return checked(balance+amount);}
        public static long Debit(long balance,long amount)
        {if(balance<0||amount<0||amount>balance)throw new ArgumentOutOfRangeException();return checked(balance-amount);}
        static long Pay(long count,ref long paid,long[] thresholds,long[] amounts)
        {
            long total=0;
            for(int i=0;i<thresholds.Length;i++)if(count>=thresholds[i]&&paid<thresholds[i])
            {total=checked(total+amounts[i]);paid=thresholds[i];}
            return total;
        }
        internal void AwardThresholds()
        {
            long r=PaidResets,b=PaidBosses,d=PaidDays,c=PaidCollections;
            long amount=checked(Pay(PositiveResets,ref r,StandardThresholds,StandardAmounts)+
                Pay(BossRuns,ref b,StandardThresholds,StandardAmounts)+Pay(ActiveDays,ref d,DayThresholds,DayAmounts)+
                Pay(CollectionTiers,ref c,CollectionThresholds,StandardAmounts));
            long balance=Credit(Balance,amount);
            Balance=balance;PaidResets=r;PaidBosses=b;PaidDays=d;PaidCollections=c;
        }
        internal void Collections(AccountState account)
        {
            long count=0;foreach(var claim in account.CollectionClaims)count=checked(count+(claim.Key.Value=="END"?Math.Min(10,claim.Value):claim.Value));
            if(count<CollectionTiers)throw new InvalidOperationException("Collection receipt regressed.");
            CollectionTiers=count;AwardThresholds();
        }
        internal void Boss(string run)
        {if(BossRunId==run)return;BossRunId=run;BossRuns=checked(BossRuns+1);AwardThresholds();}
        internal void Reset(GameNumber payout)
        {if(payout.CompareTo(GameNumber.Zero)<=0)return;PositiveResets=checked(PositiveResets+1);AwardThresholds();}
        public static string Day(long utcTicks)=>new DateTime(utcTicks,DateTimeKind.Utc).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        internal void OpenDay(long utcTicks,bool active)
        {
            string day=Day(utcTicks);
            if(!string.IsNullOrEmpty(Period)&&StringComparer.Ordinal.Compare(day,Period)<0)throw new InvalidOperationException("TimeContradiction");
            if(day!=Period){Period=day;ActiveTicks=0;LoginEligible=LoginClaimed=ActiveClaimed=ActiveCompleted=ActivityRewardClaimed=false;}
            LoginEligible|=active;
        }
        internal void Interval(long start,long end,bool active)
        {
            if(end<start)throw new InvalidOperationException("TimeContradiction");
            if(end<ActivityThroughUtcTicks)throw new InvalidOperationException("TimeContradiction");
            start=Math.Max(start,ActivityThroughUtcTicks);
            while(start<end)
            {
                OpenDay(start,active);
                long boundary=new DateTime(start,DateTimeKind.Utc).Date.AddDays(1).Ticks;
                long stop=Math.Min(end,boundary);
                if(active)
                {
                    ActiveTicks=Math.Min(RequiredTicks,checked(ActiveTicks+Math.Min(RequiredTicks,stop-start)));
                    if(ActiveTicks>=RequiredTicks&&!ActiveCompleted)
                    {ActiveCompleted=true;ActiveDays=checked(ActiveDays+1);AwardThresholds();}
                }
                start=stop;
            }
            OpenDay(end,active);
            ActivityThroughUtcTicks=end;
        }
        public void Validate()
        {
            if(!Initialized||CrystalsSpent<0||Balance<0||PositiveResets<0||BossRuns<0||ActiveDays<0||CollectionTiers<0||
                ActiveTicks<0||ActiveTicks>RequiredTicks||LastHttpsTicks<0||LastHttpsTicks>DateTime.MaxValue.Ticks||
                ActivityThroughUtcTicks<0||ActivityThroughUtcTicks>DateTime.MaxValue.Ticks||
                ActiveCompleted!=(ActiveTicks==RequiredTicks)||LoginClaimed&&!LoginEligible||ActivityRewardClaimed&&!ActiveCompleted)
                throw new InvalidOperationException("Invalid rewards state.");
            if(!string.IsNullOrEmpty(Period)&&(!DateTime.TryParseExact(Period,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _)))
                throw new InvalidOperationException("Invalid rewards period.");
            if(string.IsNullOrEmpty(Period)&&(ActiveTicks!=0||LoginEligible||LoginClaimed||ActiveClaimed||ActivityRewardClaimed||ActivityThroughUtcTicks!=0||LastHttpsTicks!=0))
                throw new InvalidOperationException("Rewards period is missing.");
            if(ActivityThroughUtcTicks!=0&&Day(ActivityThroughUtcTicks)!=Period)
                throw new InvalidOperationException("Rewards interval boundary mismatch.");
            var copy=Copy();copy.AwardThresholds();
            if(copy.Balance!=Balance||copy.PaidResets!=PaidResets||copy.PaidBosses!=PaidBosses||copy.PaidDays!=PaidDays||copy.PaidCollections!=PaidCollections)
                throw new InvalidOperationException("Unpaid rewards threshold.");
            ValidatePaid(PositiveResets,PaidResets,StandardThresholds);ValidatePaid(BossRuns,PaidBosses,StandardThresholds);
            ValidatePaid(ActiveDays,PaidDays,DayThresholds);ValidatePaid(CollectionTiers,PaidCollections,CollectionThresholds);
        }
        static void ValidatePaid(long count,long paid,long[] thresholds)
        {long expected=0;foreach(long t in thresholds)if(count>=t)expected=t;if(paid!=expected)throw new InvalidOperationException("Invalid threshold receipt.");}
    }
}
