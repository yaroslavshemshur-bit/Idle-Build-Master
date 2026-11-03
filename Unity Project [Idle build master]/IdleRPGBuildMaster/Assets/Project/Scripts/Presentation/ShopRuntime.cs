using System;
using System.Diagnostics;
using IBM.Application;
namespace IBM.Presentation
{
    public sealed partial class GameRoot
    {
        GameState confirmedShopSnapshot;
        public bool OwnsNoAds=>confirmedShopSnapshot?.Account.Shop.NoAdsOwned==true;
        public NoAdsBilling Billing {get;private set;}
        public void InitializeNoAdsBilling(INoAdsBillingProvider provider)
        {
            Billing=provider==null?null:new NoAdsBilling(provider,()=>confirmedShopSnapshot?.Account.ProfileId,
                ()=>OwnsNoAds,()=>CommandRevision,Execute);
        }
        public AdvertisementRuntime Advertisements {get;private set;}
        void ConfirmShopSnapshot(GameState snapshot)=>confirmedShopSnapshot=snapshot;
        public ShopQuote ReadConfirmedShopQuote(string product)=>confirmedShopSnapshot==null?null:new ShopQuote(confirmedShopSnapshot,confirmedShopSnapshot.Account.ShopCatalog,product);
        public AdvertisementRewards ReadConfirmedAdvertisements()=>confirmedShopSnapshot?.Account.Advertisements.Copy()??new AdvertisementRewards();
        public void InitializeAdvertisements(IAdvertisementProvider provider=null)
        {
            Advertisements=new AdvertisementRuntime(ReadConfirmedAdvertisements,Execute,()=>CommandRevision,
                ()=>Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency,active=>Rewards?.SetAdvertisementActive(active),provider,()=>OwnsNoAds);
            if(ReadConfirmedAdvertisements().Pending)_=Advertisements.Reconcile();
        }
        public CommandResult BuyShop(ShopQuote quote)
        {
            if(quote==null)return new CommandResult(CommandStatus.Rejected,CommandRevision,"StaleShopQuote");
            return Execute(new PurchaseShopCommand(Guid.NewGuid().ToString("N"),CommandRevision,quote));
        }
        public void StartCarryAdvertisement(){var state=confirmedShopSnapshot;if(state!=null&&Advertisements!=null)_=Advertisements.Start(state.Account.ProfileId,state.Run.RunId,"reset.carry");}public void StartOfflineAdvertisement()
        {
            var view=Session.ReadView();
            var state=confirmedShopSnapshot;
            if(state!=null&&Advertisements!=null)_=Advertisements.Start(state.Account.ProfileId,state.Run.RunId);
        }
        public CommandResult ClaimOfflineReward(long sequence)=>Execute(new ClaimOfflineRewardCommand(Guid.NewGuid().ToString("N"),CommandRevision,sequence));
    }
}
