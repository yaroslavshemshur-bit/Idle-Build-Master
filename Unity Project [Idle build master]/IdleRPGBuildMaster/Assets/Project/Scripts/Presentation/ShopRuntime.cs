using System;
using System.Diagnostics;
using IBM.Application;
namespace IBM.Presentation
{
    public sealed partial class GameRoot
    {
        GameState confirmedShopSnapshot;
        public AdvertisementRuntime Advertisements {get;private set;}
        void ConfirmShopSnapshot(GameState snapshot)=>confirmedShopSnapshot=snapshot;
        public ShopQuote ReadConfirmedShopQuote(string product)=>confirmedShopSnapshot==null?null:new ShopQuote(confirmedShopSnapshot,confirmedShopSnapshot.Account.ShopCatalog,product);
        public AdvertisementRewards ReadConfirmedAdvertisements()=>confirmedShopSnapshot?.Account.Advertisements.Copy()??new AdvertisementRewards();
        public void InitializeAdvertisements(IAdvertisementProvider provider=null)
        {
            Advertisements=new AdvertisementRuntime(ReadConfirmedAdvertisements,Execute,()=>Session.ReadView().Revision,
                ()=>Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency,active=>Rewards?.SetAdvertisementActive(active),provider);
            if(ReadConfirmedAdvertisements().Pending)_=Advertisements.Reconcile();
        }
        public CommandResult BuyShop(ShopQuote quote)
        {
            if(quote==null)return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"StaleShopQuote");
            return Execute(new PurchaseShopCommand(Guid.NewGuid().ToString("N"),Session.ReadView().Revision,quote));
        }
        public void StartCarryAdvertisement(){var state=confirmedShopSnapshot;if(state!=null&&Advertisements!=null)_=Advertisements.Start(state.Account.ProfileId,state.Run.RunId,"reset.carry");}public void StartOfflineAdvertisement()
        {
            var view=Session.ReadView();
            var state=confirmedShopSnapshot;
            if(state!=null&&Advertisements!=null)_=Advertisements.Start(state.Account.ProfileId,state.Run.RunId);
        }
    }
}
