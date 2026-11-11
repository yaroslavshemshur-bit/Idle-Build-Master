using System;
using System.Diagnostics;
using IBM.Application;
namespace IBM.Presentation
{
    public sealed partial class GameRoot
    {
        public bool OwnsNoAds=>Session?.OwnsNoAds==true;
        public NoAdsBilling Billing {get;private set;}
        public void InitializeNoAdsBilling(INoAdsBillingProvider provider)
        {
            Billing=provider==null?null:new NoAdsBilling(provider,()=>Session?.CurrentProfileId,
                ()=>OwnsNoAds,()=>CommandRevision,c => ExecuteCommand(c, true));
        }
        public AdvertisementRuntime Advertisements {get;private set;}
        AdMobAdvertisementProvider adMob;
        static bool IsAdMobTestPlacement(string placement)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return AdMobAdvertisementProvider.PublishedUnitFor(placement) != null;
#else
            return false;
#endif
        }
        public bool AdPrivacyOptionsRequired => adMob?.PrivacyOptionsRequired == true;
        public bool AdPrivacyOptionsBusy => adMob?.PrivacyOptionsBusy == true;
        public void ShowAdPrivacyOptions() => adMob?.ShowPrivacyOptions();
        public ShopQuote ReadConfirmedShopQuote(string product)=>Session?.QuoteShop(product);
        public AdvertisementRewards ReadConfirmedAdvertisements()=>Session?.ReadAdvertisements()??new AdvertisementRewards();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        sealed class DevelopmentAdvertisementProvider : IAdvertisementProvider
        {
            public bool Available => true;
            public System.Threading.Tasks.Task<AdvertisementOutcome> Show(AdvertisementAttempt attempt) =>
                System.Threading.Tasks.Task.FromResult(AdvertisementOutcome.VerifiedSuccess);
            public System.Threading.Tasks.Task<AdvertisementOutcome> Reconcile(AdvertisementAttempt attempt) =>
                System.Threading.Tasks.Task.FromResult(AdvertisementOutcome.VerifiedSuccess);
        }
#endif
        public void InitializeAdvertisements(IAdvertisementProvider provider=null)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (provider == null)
                provider = adMob = new AdMobAdvertisementProvider();
#elif UNITY_EDITOR || DEVELOPMENT_BUILD
            provider ??= new DevelopmentAdvertisementProvider();
#endif
            Advertisements=new AdvertisementRuntime(ReadConfirmedAdvertisements,Execute,()=>CommandRevision,
                ()=>Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency,active=>Rewards?.SetAdvertisementActive(active),provider,()=>OwnsNoAds,()=>DateTime.UtcNow.Ticks);
            if(ReadConfirmedAdvertisements().Pending)_=Advertisements.Reconcile();
        }
        public CommandResult SetAutoSellLevel(int level)=>Execute(new SetAutoSellLevelCommand(Guid.NewGuid().ToString("N"),CommandRevision,level));
        public CommandResult BuyShop(ShopQuote quote)
        {
            if(quote==null)return new CommandResult(CommandStatus.Rejected,CommandRevision,"StaleShopQuote");
            return Execute(new PurchaseShopCommand(Guid.NewGuid().ToString("N"),CommandRevision,quote));
        }
        public void StartCarryAdvertisement()
        {
            if (Session != null && Advertisements != null)
                _ = Advertisements.Start(Session.CurrentProfileId, Session.CurrentRunId, "reset.carry");
        }
        public void StartResetRefundAdvertisement()
        {
            if(Session!=null&&Advertisements!=null)
                _=Advertisements.Start(Session.CurrentProfileId,Session.CurrentRunId,RefundResetUpgradesCommand.AdPlacement);
        }
        public void StartReviveAdvertisement()
        {
            string target=Session?.ReviveOfferTarget;
            if(target!=null && Advertisements!=null)
                _=Advertisements.Start(Session.CurrentProfileId,Session.CurrentRunId,"combat.revive",target);
        }
        public void StartCombatBoostAdvertisement()
        {
            ExpireCombatBoostIfNeeded();
            if(Session!=null&&Advertisements!=null)
                _=Advertisements.Start(Session.CurrentProfileId,Session.CurrentRunId,CombatBoostRules.Placement);
        }
        void ExpireCombatBoostIfNeeded()
        {
            long end=Session?.CombatBoostExpiresUtcTicks??0,now=DateTime.UtcNow.Ticks;
            if(end>0&&now>=end)
                Execute(new ExpireCombatBoostCommand(Guid.NewGuid().ToString("N"),CommandRevision,now));
        }
        public void StartDailyAdvertisement(string period,long confirmedUtcTicks)
        {
            if(Session!=null&&Advertisements!=null)
                _=Advertisements.Start(Session.CurrentProfileId,Session.CurrentRunId,"daily.crystals",period,confirmedUtcTicks);
        }
        public void StartOfflineAdvertisement()
        {
            if (Session != null && Advertisements != null)
                _ = Advertisements.Start(Session.CurrentProfileId, Session.CurrentRunId);
        }
        public CommandResult ClaimOfflineReward(long sequence)=>Execute(new ClaimOfflineRewardCommand(Guid.NewGuid().ToString("N"),CommandRevision,sequence));
    }
}
