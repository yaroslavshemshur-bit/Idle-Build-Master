using System;
using System.Threading.Tasks;
namespace IBM.Application
{
    // One controller per session. Calls resume on the caller's synchronization context.
    public sealed class AdvertisementRuntime
    {
        readonly Func<AdvertisementRewards> read;
        readonly Func<GameCommand,CommandResult> execute;
        readonly Func<long> revision;
        readonly Func<double> seconds;
        readonly Action<bool> showing;
        readonly IAdvertisementProvider provider;
        readonly Func<bool> ownsNoAds;
        readonly Func<long> utcTicks;
        readonly Func<string> reviveTarget;
        // Unverified checking is dropped by itself so a lost provider answer cannot block resets and other ads.
        const double AutoAbandonSeconds=60;
        long queuedUtcTicks;
        string timerAttempt,queuedAttempt;double checkStarted;
        AdvertisementOutcome? queuedResult;
        bool video,request;
        public string Error {get;private set;}
        public bool Available=>ownsNoAds() || provider.Available;
        public bool AvailableFor(string placement)=>ownsNoAds() ||
            (provider is IPlacementAdvertisementAvailability ready ? ready.AvailableFor(placement) :
                provider.Available && (!(provider is IPlacementAdvertisementProvider scoped) || scoped.SupportsPlacement(placement)));
        public bool Busy=>video||request;
        public bool ShowingReviveVideo=>video&&read().Attempt?.Placement=="combat.revive";
        public AdvertisementRuntime(Func<AdvertisementRewards> read,Func<GameCommand,CommandResult> execute,Func<long> revision,
            Func<double> seconds,Action<bool> showing,IAdvertisementProvider provider=null,Func<bool> ownsNoAds=null,Func<long> utcTicks=null,Func<string> reviveTarget=null)
        {this.reviveTarget=reviveTarget;this.read=read;this.execute=execute;this.revision=revision;this.seconds=seconds;this.showing=showing;this.provider=provider??new UnavailableAdvertisementProvider();this.ownsNoAds=ownsNoAds??(()=>false);this.utcTicks=utcTicks??(()=>0);}
        string Op()=>Guid.NewGuid().ToString("N");
        bool Send(string id,AdvertisementAction action,AdvertisementOutcome result=AdvertisementOutcome.Unknown)
        {
            try{var r=execute(new AdvertisementCommand(Op(),revision(),id,action,result,queuedUtcTicks));
                Error=r.Status==CommandStatus.Rejected?r.Reason:null;
                return r.Status==CommandStatus.Applied||r.Status==CommandStatus.AlreadyApplied||r.Reason=="AdAlreadyResolved"||r.Reason=="AdAttemptClosed";
            }
            catch(Exception e)when(e is System.IO.IOException||e is UnauthorizedAccessException||e is SaveRecoveryRequiredException)
            {Error=e is SaveRecoveryRequiredException?"RecoveryRequired":"SaveUnavailable";return false;}
        }
        void Queue(string id,AdvertisementOutcome outcome)
        {
            var current=read().Attempt;
            if(current==null||current.Id!=id||!current.Pending)return;
            if(queuedAttempt==id&&queuedResult==AdvertisementOutcome.VerifiedSuccess)return;
            queuedAttempt=id;queuedResult=outcome;queuedUtcTicks=utcTicks();Tick();
        }
        public async Task Start(string profile,string run,string placement="offline.exp",string target=null,long confirmedUtcTicks=0)
        {
            if(!AvailableFor(placement)){Error="AdUnavailable";return;}
            var a=read();if(a.Pending||Busy){Error="AdPending";return;}
            if(placement=="offline.exp"&&a.Offer==null){Error="OfflineOfferExpired";return;}
            bool withoutVideo=ownsNoAds();
            CommandResult r;
            try{r=execute(new StartAdvertisementCommand(Op(),revision(),profile,run,placement=="offline.exp"?a.Offer?.SettlementId:target??run,a.AttemptSequence,placement,withoutVideo,confirmedUtcTicks>0?confirmedUtcTicks:utcTicks()));}
            catch(Exception e)when(e is System.IO.IOException||e is UnauthorizedAccessException||e is SaveRecoveryRequiredException){Error="SaveUnavailable";return;}
            if(r.Status!=CommandStatus.Applied){Error=r.Reason;return;}
            if(withoutVideo){Error=null;return;}
            var attempt=read().Attempt;
            video=true;showing(true);
            AdvertisementOutcome outcome=AdvertisementOutcome.Unknown;
            try{outcome=await provider.Show(attempt.Copy());}
            catch(Exception){outcome=AdvertisementOutcome.Unknown;}
            finally{video=false;showing(false);}
            Queue(attempt.Id,outcome);
        }
        public async Task Reconcile()
        {
            if(request||video)return;
            Tick();var a=read().Attempt;if(a==null||!a.Pending)return;
            // A restored Showing state is not proof that a video is still on screen.
            if(a.State==AdvertisementState.Showing&&!Send(a.Id,AdvertisementAction.BeginChecking))return;
            Tick();request=true;
            try
            {
                var task=provider.Reconcile(a.Copy());
                if(await Task.WhenAny(task,Task.Delay(10000))==task)Queue(a.Id,await task);
                else{Error="AdChecking";ObserveLate(task,a.Id);}
            }
            catch(Exception){Error="AdChecking";}
            finally{request=false;}
        }
        async void ObserveLate(Task<AdvertisementOutcome> task,string id)
        {try{Queue(id,await task);}catch(Exception){/* unknown remains pending */}}
        public void Tick()
        {
            if(video)return;
            if(queuedResult.HasValue)
            {
                if(!Send(queuedAttempt,AdvertisementAction.Resolve,queuedResult.Value))return;
                queuedResult=null;queuedAttempt=null;
            }
            var a=read().Attempt;
            if(a==null||!a.Pending){timerAttempt=null;return;}
            if(a.Placement=="combat.revive"&&reviveTarget!=null&&a.TargetId!=reviveTarget()&&
                Send(a.Id,AdvertisementAction.AbandonStale)){timerAttempt=null;return;}
            if(a.State!=AdvertisementState.Checking)return;
            if(timerAttempt!=a.Id){timerAttempt=a.Id;checkStarted=seconds();}
            double elapsed=seconds()-checkStarted;
            if(elapsed>=AutoAbandonSeconds)
            {
                if(!a.CanAbandon&&!Send(a.Id,AdvertisementAction.EnableAbandon))return;
                if(Send(a.Id,AdvertisementAction.Abandon))timerAttempt=null;
            }
            else if(!a.CanAbandon&&elapsed>=30)Send(a.Id,AdvertisementAction.EnableAbandon);
        }
        public void Abandon()
        {
            Tick();if(queuedResult.HasValue)return; // A known success must be persisted before abandonment.
            var a=read().Attempt;if(a==null||!a.Pending)return;
            Send(a.Id,AdvertisementAction.Abandon);
        }
    }
}
