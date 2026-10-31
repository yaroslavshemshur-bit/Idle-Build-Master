using System;
using IBM.Domain;

namespace IBM.Application
{
    public enum AdvertisementState { Showing, Checking, Succeeded, Cancelled, Failed, Abandoned }
    public enum AdvertisementOutcome { Unknown, VerifiedSuccess, Cancelled, Failed }
    public sealed class OfflineRewardOffer
    {
        public long Sequence; public string SettlementId, RunId;
        public int AppliedCapSeconds; public GameNumber Exp;
        public OfflineRewardOffer Copy()=>(OfflineRewardOffer)MemberwiseClone();
    }
    public sealed class AdvertisementAttempt
    {
        public long Sequence; public string Id, ProfileId, Placement, RunId;
        public AdvertisementState State; public bool CanAbandon;
        public OfflineRewardOffer Reward;
        public bool Pending=>State==AdvertisementState.Showing||State==AdvertisementState.Checking;
        public AdvertisementAttempt Copy(){var c=(AdvertisementAttempt)MemberwiseClone();c.Reward=Reward?.Copy();return c;}
    }
    public sealed class AdvertisementRewards
    {
        public long SettlementSequence, AttemptSequence, PaidSettlementSequence;
        public OfflineRewardOffer Offer;
        public AdvertisementAttempt Attempt;
        public bool Pending=>Attempt!=null&&Attempt.Pending;
        public AdvertisementRewards Copy()=>new AdvertisementRewards{SettlementSequence=SettlementSequence,AttemptSequence=AttemptSequence,
            PaidSettlementSequence=PaidSettlementSequence,Offer=Offer?.Copy(),Attempt=Attempt?.Copy()};
        public void Validate(string profile,string run)
        {
            if(SettlementSequence<0||AttemptSequence<0||PaidSettlementSequence<0||PaidSettlementSequence>SettlementSequence)throw new InvalidOperationException("Invalid ad sequence.");
            ValidateOffer(Offer,run);
            if(Attempt!=null)
            {
                if(Attempt.Sequence!=AttemptSequence||Attempt.Sequence<=0||Attempt.Id!=AttemptId(profile,AttemptSequence)||Attempt.ProfileId!=profile||
                    Attempt.Placement!="offline.exp"||!Enum.IsDefined(typeof(AdvertisementState),Attempt.State)||Attempt.Reward==null||Attempt.RunId!=Attempt.Reward.RunId)
                    throw new InvalidOperationException("Invalid advertisement attempt.");
                ValidateOffer(Attempt.Reward,Attempt.Pending?run:Attempt.RunId);
                if(Attempt.State==AdvertisementState.Succeeded&&PaidSettlementSequence<Attempt.Reward.Sequence)throw new InvalidOperationException("Missing ad receipt.");
            }
        }
        void ValidateOffer(OfflineRewardOffer offer,string run)
        {if(offer!=null&&(offer.Sequence<=0||offer.Sequence>SettlementSequence||string.IsNullOrEmpty(offer.SettlementId)||offer.RunId!=run||offer.Exp.CompareTo(GameNumber.Zero)<=0||offer.AppliedCapSeconds<=0))throw new InvalidOperationException("Invalid offline offer.");}
        public static string AttemptId(string profile,long sequence)=>profile+"/ad/"+sequence.ToString(System.Globalization.CultureInfo.InvariantCulture);
        internal void Settle(string id,string run,int cap,GameNumber exp)
        {
            SettlementSequence=checked(SettlementSequence+1);
            if(exp.CompareTo(GameNumber.Zero)>0)Offer=new OfflineRewardOffer{Sequence=SettlementSequence,SettlementId=id,RunId=run,AppliedCapSeconds=cap,Exp=exp};
        }
    }
    public sealed class StartAdvertisementCommand:GameCommand
    {
        public string ProfileId,RunId,SettlementId;public long ExpectedAttemptSequence;
        public StartAdvertisementCommand(string op,long revision,string profile,string run,string settlement,long sequence):base(op,revision)
        {ProfileId=profile;RunId=run;SettlementId=settlement;ExpectedAttemptSequence=sequence;}
    }
    public enum AdvertisementAction { BeginChecking, EnableAbandon, Resolve, Abandon }
    public sealed class AdvertisementCommand:GameCommand
    {
        public string AttemptId;public AdvertisementAction Action;public AdvertisementOutcome Outcome;
        public AdvertisementCommand(string op,long revision,string attempt,AdvertisementAction action,AdvertisementOutcome outcome=AdvertisementOutcome.Unknown):base(op,revision)
        {AttemptId=attempt;Action=action;Outcome=outcome;}
    }
    // SDK adapters must report a verified reward, not infer success from close/timeout.
    // Adapters are called by the serialized runtime; production defaults to Unavailable.
    public interface IAdvertisementProvider
    {
        bool Available {get;}
        System.Threading.Tasks.Task<AdvertisementOutcome> Show(AdvertisementAttempt attempt);
        System.Threading.Tasks.Task<AdvertisementOutcome> Reconcile(AdvertisementAttempt attempt);
    }
    public sealed class UnavailableAdvertisementProvider:IAdvertisementProvider
    {
        public bool Available=>false;
        public System.Threading.Tasks.Task<AdvertisementOutcome> Show(AdvertisementAttempt attempt)=>System.Threading.Tasks.Task.FromResult(AdvertisementOutcome.Unknown);
        public System.Threading.Tasks.Task<AdvertisementOutcome> Reconcile(AdvertisementAttempt attempt)=>System.Threading.Tasks.Task.FromResult(AdvertisementOutcome.Unknown);
    }
    public sealed partial class GameSession
    {
        public AdvertisementRewards ReadAdvertisements()=>_state.Account.Advertisements.Copy();
        string StartAdvertisement(GameState draft,StartAdvertisementCommand c)
        {
            var ads=draft.Account.Advertisements;var offer=ads.Offer;
            if(c.ProfileId!=draft.Account.ProfileId||c.RunId!=draft.Run.RunId)return "AdContextChanged";
            if(ads.Pending)return "AdPending";
            if(c.ExpectedAttemptSequence!=ads.AttemptSequence)return "AdAttemptClosed";
            if(draft.Offline.Suspended)return "OfflineSettlementRequired";
            if(offer==null||offer.SettlementId!=c.SettlementId||offer.RunId!=c.RunId||offer.Sequence<=ads.PaidSettlementSequence)return "OfflineOfferExpired";
            ads.AttemptSequence=checked(ads.AttemptSequence+1);
            ads.Attempt=new AdvertisementAttempt{Sequence=ads.AttemptSequence,Id=AdvertisementRewards.AttemptId(c.ProfileId,ads.AttemptSequence),
                ProfileId=c.ProfileId,RunId=c.RunId,Placement="offline.exp",State=AdvertisementState.Showing,Reward=offer.Copy()};
            return null;
        }
        string ApplyAdvertisement(GameState draft,AdvertisementCommand c)
        {
            var ads=draft.Account.Advertisements;var a=ads.Attempt;
            if(a==null||a.Id!=c.AttemptId)return "AdAttemptClosed";
            if(!a.Pending)return "AdAlreadyResolved";
            if(a.ProfileId!=draft.Account.ProfileId||a.RunId!=draft.Run.RunId)return "AdContextChanged";
            switch(c.Action)
            {
                case AdvertisementAction.BeginChecking:a.State=AdvertisementState.Checking;return null;
                case AdvertisementAction.EnableAbandon:
                    if(a.State!=AdvertisementState.Checking)return "AdStillShowing";
                    a.CanAbandon=true;return null;
                case AdvertisementAction.Abandon:
                    if(!a.CanAbandon)return "AdChecking";
                    a.State=AdvertisementState.Abandoned;break;
                case AdvertisementAction.Resolve:
                    if(c.Outcome==AdvertisementOutcome.Unknown){a.State=AdvertisementState.Checking;return null;}
                    if(c.Outcome==AdvertisementOutcome.Cancelled){a.State=AdvertisementState.Cancelled;return null;}
                    if(c.Outcome==AdvertisementOutcome.Failed){a.State=AdvertisementState.Failed;return null;}
                    if(c.Outcome!=AdvertisementOutcome.VerifiedSuccess)return "InvalidAdOutcome";
                    if(a.Reward.Sequence<=ads.PaidSettlementSequence)return "AdAlreadyPaid";
                    draft.Run.Exp=draft.Run.Exp.Add(a.Reward.Exp);
                    ads.PaidSettlementSequence=a.Reward.Sequence;a.State=AdvertisementState.Succeeded;break;
                default:return "InvalidAdAction";
            }
            if(ads.Offer?.SettlementId==a.Reward.SettlementId)ads.Offer=null;
            return null;
        }
    }
}
