using System;
namespace IBM.Application
{
    // UTC bounds include round-trip uncertainty. No wall-clock fallback.
    public sealed class RewardTime
    {
        public const long MaximumRequestTicks=10*TimeSpan.TicksPerSecond;
        long anchorMono,anchorUtc,uncertainty,lastMono;
        string pending;
        long sent;
        public bool Trusted {get;private set;}
        public string Error {get;private set;}="NetworkRequired";
        public string Begin(long monotonicTicks)
        {pending=Guid.NewGuid().ToString("N");sent=monotonicTicks;return pending;}
        public bool Accept(string request,long utcTicks,long received,long lastHttps,string period)
        {
            if(request!=pending)return false;
            pending=null;
            long elapsed=received-sent;
            if(elapsed<0||elapsed>MaximumRequestTicks){Error="TimeRequestExpired";return false;}
            if(utcTicks<=0||utcTicks>DateTime.MaxValue.Ticks-elapsed||utcTicks<lastHttps||
                !string.IsNullOrEmpty(period)&&StringComparer.Ordinal.Compare(AccountRewards.Day(utcTicks),period)<0)
            {Invalidate("TimeContradiction");return false;}
            if(AccountRewards.Day(utcTicks)!=AccountRewards.Day(utcTicks+elapsed))
            {Error="MidnightUncertain";return false;}
            long lower=utcTicks;
            if(Trusted)
            {
                if(received<lastMono){Invalidate("TimeContinuityLost");return false;}
                long projected=checked(anchorUtc+received-anchorMono);
                if(projected>utcTicks+elapsed){Invalidate("TimeContradiction");return false;}
                lower=Math.Max(lower,projected);
            }
            anchorMono=lastMono=received;anchorUtc=lower;uncertainty=utcTicks+elapsed-lower;Trusted=true;Error=null;return true;
        }
        public bool TryUtc(long mono,out long utc)
        {
            utc=0;if(!Trusted)return false;
            if(mono<lastMono){Invalidate("TimeContinuityLost");return false;}
            lastMono=mono;
            try{utc=checked(anchorUtc+mono-anchorMono);return utc<=DateTime.MaxValue.Ticks;}
            catch(OverflowException){Invalidate("TimeContinuityLost");return false;}
        }
        public bool Unambiguous(long mono)
        {return TryUtc(mono,out long utc)&&AccountRewards.Day(utc)==AccountRewards.Day(checked(utc+uncertainty));}
        public bool CanClaimDay(long httpsTicks,long mono)
        {return Unambiguous(mono)&&TryUtc(mono,out long utc)&&AccountRewards.Day(utc)==AccountRewards.Day(httpsTicks);}
        public void Fail(string request,string error)
        {if(request==pending){pending=null;Error=error;}}
        public void Invalidate(string error){Trusted=false;pending=null;Error=error;}
    }
    // Constructed only by the time/lifecycle adapter; daily proofs are single-use there.
    public sealed class RewardTimeCommand:GameCommand
    {
        public long StartUtcTicks {get;} public long EndUtcTicks {get;} public long HttpsTicks {get;}
        public bool Active {get;} public int Claim {get;}
        public RewardTimeCommand(string operation,long revision,long start,long end,bool active,long https=0,int claim=0)
            :base(operation,revision){StartUtcTicks=start;EndUtcTicks=end;Active=active;HttpsTicks=https;Claim=claim;}
    }
    public sealed partial class GameSession
    {
        public AccountRewards ReadRewards()=>_state.Account.Rewards.Copy();
        string ApplyRewardTime(GameState draft,RewardTimeCommand c)
        {
            var r=draft.Account.Rewards;
            if(c.StartUtcTicks<=0||c.EndUtcTicks<c.StartUtcTicks||c.EndUtcTicks>DateTime.MaxValue.Ticks||c.Claim<0||c.Claim>3)return "InvalidTimeInterval";
            if(c.HttpsTicks!=0&&c.HttpsTicks<r.LastHttpsTicks)return "TimeContradiction";
            if(c.Claim!=0&&(c.HttpsTicks==0||AccountRewards.Day(c.HttpsTicks)!=AccountRewards.Day(c.EndUtcTicks)))return "FreshTimeRequired";
            r.Interval(c.StartUtcTicks,c.EndUtcTicks,c.Active);
            if(c.HttpsTicks!=0)r.LastHttpsTicks=c.HttpsTicks;
            if(c.Claim==1)
            {if(!r.LoginEligible||r.LoginClaimed)return "DailyUnavailable";r.Balance=AccountRewards.Credit(r.Balance,10);r.LoginClaimed=true;}
            if(c.Claim==2)return "DailyRequiresAdvertisement";
            if(c.Claim==3)
            {if(!c.Active||!r.ActiveCompleted||r.ActivityRewardClaimed)return "DailyUnavailable";r.Balance=AccountRewards.Credit(r.Balance,15);r.ActivityRewardClaimed=true;}
            return null;
        }
    }
}
