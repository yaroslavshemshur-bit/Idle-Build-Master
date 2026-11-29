using System;
using System.Collections;
using System.Diagnostics;
using IBM.Application;
using IBM.Infrastructure;
using UnityEngine;
namespace IBM.Presentation
{
    public sealed class RewardsRuntime:MonoBehaviour
    {
        [SerializeField] public string endpoint=PublicHttpsTime.DefaultEndpoint;
        GameRoot root;
        readonly RewardTime clock=new RewardTime();
        long startUtc,lastUtc,lastMono,lastSampleMono,nextSync,lastHttpsMono;
        bool focused=true,paused,advertisement,busy,storageFailed,segmentActive;
        public string Error {get;private set;}="NetworkRequired";
        public bool Busy=>busy;
        public bool Active=>focused&&!paused&&!advertisement;
        // New seasonal entry requires a recently persisted HTTPS anchor.
        public DateTime? ConfirmedUtcNow
        {
            get
            {
                if(root==null||root.PersistenceRecoveryRequired||storageFailed||lastHttpsMono==0)return null;
                long now=Mono();
                if(now-lastHttpsMono>30*TimeSpan.TicksPerMinute||!clock.Unambiguous(now)||!clock.TryUtc(now,out long utc))return null;
                return new DateTime(utc,DateTimeKind.Utc);
            }
        }
        static long Mono()=>checked((long)((decimal)Stopwatch.GetTimestamp()*TimeSpan.TicksPerSecond/Stopwatch.Frequency));
        public AccountRewards Read()=>root.ReadConfirmedRewards();
        // Visual interpolation only. Claim readiness still comes from the confirmed snapshot.
        public long DisplayActiveTicks
        {
            get
            {
                var r=Read();long mono=Mono();
                if(root.PersistenceRecoveryRequired||storageFailed||!Active||!segmentActive||startUtc==0||mono-lastMono>5*TimeSpan.TicksPerSecond||!clock.TryUtc(mono,out long utc))return r.ActiveTicks;
                return DisplayTicks(r.ActiveTicks,r.Period,startUtc,utc);
            }
        }
        public long? SecondsUntilDailyReset
        {
            get
            {
                if(root==null||root.PersistenceRecoveryRequired||storageFailed)return null;
                long mono=Mono();
                if(mono-lastMono>5*TimeSpan.TicksPerSecond||!clock.TryUtc(mono,out long utc))return null;
                return AccountRewards.Day(utc)==Read().Period?DailyResetSeconds(utc):0;
            }
        }
        public static long DailyResetSeconds(long utcTicks) =>
            (TimeSpan.TicksPerDay-utcTicks%TimeSpan.TicksPerDay+TimeSpan.TicksPerSecond-1)/TimeSpan.TicksPerSecond;

        public static long DisplayTicks(long saved,string period,long from,long to)
        {
            if(to<from||AccountRewards.Day(from)!=period||AccountRewards.Day(to)!=period)return saved;
            return Math.Min(AccountRewards.RequiredTicks,saved+to-from);
        }
        public void Initialize(GameRoot owner){root=owner;lastMono=Mono();RefreshTime();}
        public void RefreshTime(){if(!busy&&root!=null)StartCoroutine(Synchronize(0));}
        public void Claim(int kind){if(!busy&&Active&&(kind==1||kind==2||kind==3))StartCoroutine(Synchronize(kind));}
        void Update()
        {
            if(root==null||root.PersistenceRecoveryRequired)return;
            long mono=Mono();
            // An unexplained foreground stall may be machine sleep. Never recover that interval from wall time.
            if(Active&&mono-lastMono>5*TimeSpan.TicksPerSecond){Flush();clock.Invalidate("TimeContinuityLost");Error=clock.Error;nextSync=0;}
            lastMono=mono;Pump();
            if(mono>=nextSync&&!busy){nextSync=mono+30*TimeSpan.TicksPerMinute;RefreshTime();}
        }
        void Pump()
        {
            long sample=Mono();
            if(storageFailed||!clock.TryUtc(sample,out long utc))return;
            if(startUtc==0){startUtc=lastUtc=utc;segmentActive=Active;}
            if(utc<startUtc)return;
            lastUtc=utc;lastSampleMono=sample;
            var r=Read();
            bool threshold=Active&&r.ActiveTicks<AccountRewards.RequiredTicks&&r.ActiveTicks+lastUtc-startUtc>=AccountRewards.RequiredTicks;
            if(lastUtc-startUtc>=30*TimeSpan.TicksPerSecond||AccountRewards.Day(startUtc)!=AccountRewards.Day(lastUtc)||threshold)Flush();
        }
        bool Flush(long https=0,int claim=0)
        {
            if(startUtc==0)return true;
            bool retry=storageFailed;
            try
            {
                var c=new RewardTimeCommand(Guid.NewGuid().ToString("N"),root.CommandRevision,startUtc,lastUtc,segmentActive,https,claim);
                var result=root.Execute(c);
                if(result.Status!=CommandStatus.Applied){Error=result.Reason;storageFailed=result.Reason=="SaveUnavailable";return false;}
                startUtc=lastUtc;
                if(retry)
                {
                    // The failed segment is frozen. Persist only its original bounds, then
                    // resume at NOW, never at the end of that segment: the intervening
                    // time may contain any number of focus/ad/pause transitions.
                    long sample=Mono();lastSampleMono=sample;
                    if(clock.TryUtc(sample,out long utc)&&utc>=lastUtc)startUtc=lastUtc=utc;
                    else startUtc=lastUtc=0; // A new HTTPS anchor must start a new interval.
                }
                segmentActive=Active;storageFailed=false;Error=null;return true;
            }
            catch(Exception e) when(e is System.IO.IOException||e is UnauthorizedAccessException||e is InvalidOperationException||e is OverflowException)
            {Error="SaveUnavailable";storageFailed=true;return false;}
        }
        IEnumerator Synchronize(int claim)
        {
            busy=true;
            try
            {
                Pump();if(storageFailed&&!Flush())yield break;
                for(int attempt=0;attempt<2;attempt++)
                {
                    string request=clock.Begin(Mono());long server=0;string failure=null;
                    yield return PublicHttpsTime.Fetch(endpoint,request,(time,error)=>{server=time;failure=error;});
                    if(failure!=null){clock.Fail(request,failure);Error=failure;yield break;}
                    var prior=Read();
                    if(server<prior.LastHttpsTicks||!string.IsNullOrEmpty(prior.Period)&&StringComparer.Ordinal.Compare(AccountRewards.Day(server),prior.Period)<0)
                    {clock.Invalidate("TimeContradiction");Error=clock.Error;yield break;}
                    Pump();if(!Flush())yield break;
                    var r=Read();
                    long received=Mono();bool continuous=clock.Trusted;
                    if(!clock.Accept(request,server,received,r.LastHttpsTicks,r.Period))
                    {Error=clock.Error;if(Error=="MidnightUncertain")continue;yield break;}
                    clock.TryUtc(received,out lastUtc);
                    if(lastUtc<r.ActivityThroughUtcTicks){clock.Invalidate("TimeContradiction");Error=clock.Error;yield break;}
                    // Rebase calendar position without counting the UTC correction as activity,
                    // while preserving actual monotonic time spent committing the prior interval.
                    startUtc=continuous?lastUtc-(received-lastSampleMono):lastUtc;
                    startUtc=Math.Max(startUtc,r.ActivityThroughUtcTicks);lastSampleMono=received;segmentActive=Active;
                    if(!Active&&claim!=0){Error="DailyUnavailable";yield break;}
                    if(!clock.Unambiguous(Mono())){Error="MidnightUncertain";continue;}
                    // A stale/unavailable claim must not undo the accepted day or HTTPS high-water mark.
                    if(!Flush(server))yield break;
                    lastHttpsMono=Mono();
                    if(claim!=0)
                    {
                        Pump();if(storageFailed)yield break;
                        // Storage work can cross midnight after the response was received.
                        if(!clock.CanClaimDay(server,Mono())){Error="MidnightUncertain";continue;}
                        if(claim==2){if(Flush(server))root.StartDailyAdvertisement(Read().Period,lastUtc);}
                        else Flush(server,claim);
                    }
                    yield break;
                }
            }
            finally{busy=false;nextSync=Mono()+30*TimeSpan.TicksPerMinute;}
        }
        void ChangeActivity(Action change,bool continuityUnknown=false)
        {
            if(root==null){change();return;}
            if(Mono()-lastMono>5*TimeSpan.TicksPerSecond)
            {clock.Invalidate("TimeContinuityLost");Error=clock.Error;continuityUnknown=true;}
            Pump();bool saved=Flush();change();
            if(saved)segmentActive=Active;
            if(continuityUnknown){clock.Invalidate("TimeContinuityLost");if(saved)startUtc=lastUtc=0;}
            lastMono=Mono();if(Active&&!clock.Trusted)RefreshTime();
        }
        public void SetAdvertisementActive(bool value)=>ChangeActivity(()=>advertisement=value);
        void OnApplicationFocus(bool value)=>ChangeActivity(()=>focused=value);
        internal void SetApplicationPaused(bool value)
        {
            if (paused != value) ChangeActivity(() => paused = value, true);
        }
        internal void FinishActiveTime(){Pump();Flush();}
    }
}
