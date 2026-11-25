using System;
using System.Threading.Tasks;

namespace IBM.Application
{
    // Billing adapters return an entitlement only after validating the non-consumable
    // against the store for this profile. A closed or cancelled checkout returns null.
    public interface INoAdsBillingProvider
    {
        bool Available { get; }
        Task<VerifiedStoreEntitlement> Purchase(string profileId,string productId);
        Task<VerifiedStoreEntitlement> Restore(string profileId,string productId);
    }

    public sealed class VerifiedStoreEntitlement
    {
        public string ProfileId { get; }
        public string ProductId { get; }
        public VerifiedStoreEntitlement(string profileId,string productId)
        { ProfileId=profileId; ProductId=productId; }
    }

    internal sealed class ActivateNoAdsCommand : GameCommand
    {
        internal readonly VerifiedStoreEntitlement Entitlement;
        internal ActivateNoAdsCommand(long revision,VerifiedStoreEntitlement entitlement)
            : base(Guid.NewGuid().ToString("N"),revision){ Entitlement=entitlement; }
    }

    public sealed class NoAdsBilling
    {
        public const string ProductId="no_ads_lifetime";
        readonly INoAdsBillingProvider provider;
        readonly Func<string> profile;
        readonly Func<bool> owned;
        readonly Func<long> revision;
        readonly Func<GameCommand,CommandResult> execute;
        VerifiedStoreEntitlement unsaved;
        bool busy;
        public bool CanPurchase=>!owned() && !busy && provider.Available && unsaved?.ProfileId!=profile();
        public bool CanRestore=>!owned() && !busy && (provider.Available || unsaved!=null && unsaved.ProfileId==profile());
        public string Error { get; private set; }
        public NoAdsBilling(INoAdsBillingProvider provider,Func<string> profile,Func<bool> owned,
            Func<long> revision,Func<GameCommand,CommandResult> execute)
        {
            this.provider=provider??throw new ArgumentNullException(nameof(provider));
            this.profile=profile;this.owned=owned;this.revision=revision;this.execute=execute;
        }
        public async Task Request(bool restore)
        {
            if(restore?!CanRestore:!CanPurchase)return;
            var requestedProfile=profile();
            if(string.IsNullOrEmpty(requestedProfile))return;
            busy=true;Error=null;
            try
            {
                var result=unsaved?.ProfileId==requestedProfile?unsaved:null;
                if(result==null)
                    result=restore?await provider.Restore(requestedProfile,ProductId):await provider.Purchase(requestedProfile,ProductId);
                if(result==null)return;
                CreditVerified(result);
            }
            catch(Exception){Error=unsaved==null?"PurchaseRetry":"SaveUnavailable";}
            finally{busy=false;}
        }

        // The store can deliver an order after checkout was closed or on the next launch.
        // The entitlement is persisted before the store adapter acknowledges that order.
        public bool CreditVerified(VerifiedStoreEntitlement result)
        {
            if(result==null || result.ProductId!=ProductId || result.ProfileId!=profile())
            {Error="PurchaseMismatch";return false;}
            if(owned())return true;
            unsaved=result;
            try
            {
                var command=execute(new ActivateNoAdsCommand(revision(),result));
                if(command.Status==CommandStatus.Applied || owned())
                {unsaved=null;Error=null;return true;}
                Error=command.Reason;
            }
            catch(Exception){Error="SaveUnavailable";}
            return false;
        }
    }
}
