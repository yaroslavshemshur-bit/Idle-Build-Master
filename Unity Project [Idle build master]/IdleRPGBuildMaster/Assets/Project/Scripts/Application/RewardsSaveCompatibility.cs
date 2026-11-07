using System;
using System.Globalization;
using IBM.Domain;
namespace IBM.Application
{
    [Serializable] public sealed class RewardsDto
    {
        public string crystalsSpent;
        public bool developerGiftClaimed;
        public string balance, resets, bosses, days, collections, paidResets, paidBosses, paidDays, paidCollections;
        public string bossRunId, period, activeTicks, lastHttpsTicks, activityThrough;
        public bool initialized, loginEligible, loginClaimed, activeClaimed, activeCompleted, activityRewardClaimed;
        static string S(long n)=>n.ToString(CultureInfo.InvariantCulture);
        static long L(string s)=>long.Parse(s,NumberStyles.None,CultureInfo.InvariantCulture);
        public static RewardsDto From(AccountRewards r)=>new RewardsDto {
            developerGiftClaimed=r.DeveloperGiftClaimed,
            crystalsSpent=S(r.CrystalsSpent),balance=S(r.Balance),resets=S(r.PositiveResets),bosses=S(r.BossRuns),days=S(r.ActiveDays),collections=S(r.CollectionTiers),
            paidResets=S(r.PaidResets),paidBosses=S(r.PaidBosses),paidDays=S(r.PaidDays),paidCollections=S(r.PaidCollections),
            bossRunId=r.BossRunId,period=r.Period,activeTicks=S(r.ActiveTicks),lastHttpsTicks=S(r.LastHttpsTicks),activityThrough=S(r.ActivityThroughUtcTicks),
            initialized=r.Initialized,loginEligible=r.LoginEligible,loginClaimed=r.LoginClaimed,activeClaimed=r.ActiveClaimed,activeCompleted=r.ActiveCompleted,activityRewardClaimed=r.ActivityRewardClaimed};
        public AccountRewards ToState()
        {
            var r=new AccountRewards{DeveloperGiftClaimed=developerGiftClaimed,CrystalsSpent=string.IsNullOrEmpty(crystalsSpent)?0:L(crystalsSpent),Balance=L(balance),PositiveResets=L(resets),BossRuns=L(bosses),ActiveDays=L(days),CollectionTiers=L(collections),
                PaidResets=L(paidResets),PaidBosses=L(paidBosses),PaidDays=L(paidDays),PaidCollections=L(paidCollections),BossRunId=bossRunId,
                Period=period,ActiveTicks=L(activeTicks),LastHttpsTicks=L(lastHttpsTicks),ActivityThroughUtcTicks=L(activityThrough),Initialized=initialized,LoginEligible=loginEligible,
                LoginClaimed=loginClaimed,ActiveClaimed=activeClaimed,ActiveCompleted=activeCompleted,ActivityRewardClaimed=activityRewardClaimed};
            r.Validate();return r;
        }
    }
    public sealed class RewardsSaveCompatibility : ISaveCompatibilityHandler
    {
        readonly ContentCatalog catalog;
        public RewardsSaveCompatibility(ContentCatalog catalog)=>this.catalog=catalog;
        public bool CanTransform(GameSnapshotDto s,VersionStamp target,string hash)=>s.schemaVersion==3&&target.Schema==4&&
            s.rulesVersion==2&&target.Rules==2&&s.numericVersion==2&&target.Numeric==2&&s.rngVersion==1&&target.Rng==1&&
            s.contentVersion==target.Content&&s.mechanicalHash==hash;
        public GameSnapshotDto Transform(GameSnapshotDto s,VersionStamp target,string hash)
        {
            if(!CanTransform(s,target,hash))throw new IncompatibleSaveException("Unsupported R12 migration.");
            // Validate the entire original profile before deriving any retrospective entitlement.
            var original=s.ToState(catalog,new VersionStamp(3,2,2,1,target.Content));
            var rewards=new AccountRewards();rewards.Collections(original.Account);
            foreach(var id in original.Run.CompletedStages)
                if(catalog.Stages[id].IsBossStage){rewards.BossRunId=original.Run.RunId;break;}
            // CompletedRunCount also includes zero payouts; defeatedBosses is a set of stage IDs.
            // Neither proves the new historical counters. Current completed boss is only a boundary.
            s.rewards=RewardsDto.From(rewards);s.schemaVersion=4;return s;
        }
    }
}
