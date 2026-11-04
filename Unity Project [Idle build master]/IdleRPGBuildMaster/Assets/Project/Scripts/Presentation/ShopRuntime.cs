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
        public ShopQuote ReadConfirmedShopQuote(string product)=>Session?.QuoteShop(product);
        public AdvertisementRewards ReadConfirmedAdvertisements()=>Session?.ReadAdvertisements()??new AdvertisementRewards();
        public void InitializeAdvertisements(IAdvertisementProvider provider=null)
        {
            Advertisements=new AdvertisementRuntime(ReadConfirmedAdvertisements,ExecuteAdvertisement,()=>CommandRevision,
                ()=>Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency,active=>Rewards?.SetAdvertisementActive(active),provider,()=>OwnsNoAds);
            if(ReadConfirmedAdvertisements().Pending)_=Advertisements.Reconcile();
        }
        private CommandResult ExecuteAdvertisement(GameCommand command)
        {
            bool external = command is StartAdvertisementCommand start && !start.WithoutVideo ||
                command is AdvertisementCommand ad && ad.Action == AdvertisementAction.Resolve &&
                ad.Outcome == AdvertisementOutcome.VerifiedSuccess;
            return ExecuteCommand(command, external);
        }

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
        public void StartOfflineAdvertisement()
        {
            if (Session != null && Advertisements != null)
                _ = Advertisements.Start(Session.CurrentProfileId, Session.CurrentRunId);
        }
        public CommandResult ClaimOfflineReward(long sequence)=>Execute(new ClaimOfflineRewardCommand(Guid.NewGuid().ToString("N"),CommandRevision,sequence));
    }
}
