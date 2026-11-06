using System;
using System.IO;
using System.Linq;
using System.Reflection;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
namespace IBM.Tests.EditMode
{
    public sealed class R12RewardsTests
    {
        BalanceCatalog balance;ContentCatalog content;GameSession session;
        readonly UnityJsonSaveCodec codec=new UnityJsonSaveCodec();
        static readonly long Day=new DateTime(2026,10,31,12,0,0,DateTimeKind.Utc).Ticks;
        const long Second=TimeSpan.TicksPerSecond;
        [SetUp]public void Setup(){balance=R10Fixture.Balance();content=R10Fixture.Content(balance);session=new GameSession(R10Fixture.State(content,GameNumber.Zero),content);}
        CommandResult Time(long start,long end,bool active=true,long https=0,int claim=0,Action<GameState> save=null)
            =>session.ExecutePersisted(new RewardTimeCommand(Guid.NewGuid().ToString("N"),session.ReadView().Revision,start,end,active,https,claim),save??(_=>{}),balance);
        void Reload()=>session=new GameSession(codec.Decode(codec.Encode(session.CaptureAtSafePoint(),content),content,R10Fixture.Versions),content);
        static void Invoke(AccountRewards r,string method,params object[] args)
        {try{typeof(AccountRewards).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(r,args);}catch(TargetInvocationException e){throw e.InnerException;}}
        [TestCase(0L,1L,1L)][TestCase(9007199254740992L,1L,9007199254740993L)][TestCase(long.MaxValue-1,1L,long.MaxValue)]
        public void ExactCredit(long start,long amount,long result)=>Assert.That(AccountRewards.Credit(start,amount),Is.EqualTo(result));
        [TestCase(-1L,0L)][TestCase(0L,-1L)][TestCase(long.MaxValue,1L)]
        public void InvalidCredit(long start,long amount)=>Assert.Catch(()=>AccountRewards.Credit(start,amount));
        [TestCase(0L,1L)][TestCase(1L,-1L)][TestCase(-1L,0L)]
        public void InvalidDebit(long start,long amount)=>Assert.Catch(()=>AccountRewards.Debit(start,amount));
        [Test] public void ExactDebit()=>Assert.That(AccountRewards.Debit(long.MaxValue,1),Is.EqualTo(long.MaxValue-1));
        [Test]public void ExactDtoRoundtrip(){var r=new AccountRewards{Balance=long.MaxValue};Assert.That(RewardsDto.From(r).balance,Is.EqualTo("9223372036854775807"));Assert.That(RewardsDto.From(r).ToState().Balance,Is.EqualTo(long.MaxValue));}
        [Test]public void BothDailyClaimsAreSeparateAndPersisted()
        {
            Assert.That(Time(Day,Day,https:Day,claim:1).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.ReadRewards().Balance,Is.EqualTo(10));Reload();
            Assert.That(Time(Day,Day,https:Day,claim:1).Status,Is.EqualTo(CommandStatus.Rejected));
            Assert.That(Time(Day,Day,https:Day,claim:2).Status,Is.EqualTo(CommandStatus.Rejected));
            Time(Day,Day+900*Second);Assert.That(session.ReadRewards().ActiveDays,Is.EqualTo(1));
            Assert.That(Time(Day+900*Second,Day+900*Second,claim:2).Status,Is.EqualTo(CommandStatus.Rejected));
            Time(Day+900*Second,Day+900*Second,https:Day+900*Second);
            var state=session.CaptureAtSafePoint();
            Assert.That(session.ExecutePersisted(new StartAdvertisementCommand("daily-ad",session.ReadView().Revision,state.Account.ProfileId,state.Run.RunId,session.ReadRewards().Period,0,"daily.crystals",utcTicks:Day+900*Second),_=>{},balance).Status,Is.EqualTo(CommandStatus.Applied));
            string attempt=session.ReadAdvertisements().Attempt.Id;
            Assert.That(session.ExecutePersisted(new AdvertisementCommand("daily-success",session.ReadView().Revision,attempt,AdvertisementAction.Resolve,AdvertisementOutcome.VerifiedSuccess),_=>{},balance).Status,Is.EqualTo(CommandStatus.Applied));
            Reload();
            Assert.That(session.ReadRewards().Balance,Is.EqualTo(20));
            Assert.That(Time(Day+900*Second,Day+900*Second,https:Day+900*Second,claim:2).Status,Is.EqualTo(CommandStatus.Rejected));
        }
        [Test]public void SixFourFiveMinutesAcrossReloads()
        {long t=Day;foreach(int minutes in new[]{6,4,5}){Time(t,t+minutes*60*Second);t+=minutes*60*Second;Reload();}Assert.That(session.ReadRewards().ActiveTicks,Is.EqualTo(900*Second));Assert.That(session.ReadRewards().ActiveDays,Is.EqualTo(1));Assert.That(session.ReadRewards().Balance,Is.Zero);}
        [Test]public void MidnightSplitsAndExpiresWithoutRestart()
        {long start=new DateTime(2026,10,31,23,50,0,DateTimeKind.Utc).Ticks;Time(start,start+900*Second);var r=session.ReadRewards();Assert.That(r.Period,Is.EqualTo("2026-11-01"));Assert.That(r.ActiveTicks,Is.EqualTo(300*Second));Assert.That(r.ActiveDays,Is.Zero);Assert.That(r.LoginEligible,Is.True);}
        [Test]public void ActiveDayWithoutClaimSurvivesExpiration()
        {for(int i=0;i<3;i++){long t=Day+i*TimeSpan.TicksPerDay;Time(t,t+900*Second);}var r=session.ReadRewards();Assert.That(r.ActiveDays,Is.EqualTo(3));Assert.That(r.Balance,Is.EqualTo(10));Time(Day+4*TimeSpan.TicksPerDay,Day+4*TimeSpan.TicksPerDay,false);Assert.That(session.ReadRewards().Balance,Is.EqualTo(10));Assert.That(session.ReadRewards().ActiveClaimed,Is.False);}
        [TestCase("background")][TestCase("focus")][TestCase("advertisement")]
        public void ExcludedIntervalsDoNotAccrue(string reason)
        {Time(Day,Day+600*Second);Time(Day+600*Second,Day+3600*Second,false);Time(Day+3600*Second,Day+3900*Second);Assert.That(session.ReadRewards().ActiveTicks,Is.EqualTo(900*Second),reason);}
        [Test]public void ReplayIntervalAfter1025OperationsAndReload()
        {Time(Day,Day+300*Second);for(int i=0;i<1025;i++)session.Execute(new SetAutoPushCommand("other"+i,session.ReadView().Revision,false));Reload();Time(Day,Day+300*Second);Assert.That(session.ReadRewards().ActiveTicks,Is.EqualTo(300*Second));}
        [TestCase(false)][TestCase(true)]public void SaveFailureCannotPublishClaim(bool overflow)
        {
            if(overflow){var s=session.CaptureAtSafePoint();s.Account.Rewards.Balance=long.MaxValue;session=new GameSession(s,content);}
            var before=codec.Encode(session.CaptureAtSafePoint(),content);
            Assert.Catch(()=>Time(Day,Day,https:Day,claim:1,save:_=>throw new IOException("fault")));
            CollectionAssert.AreEqual(before,codec.Encode(session.CaptureAtSafePoint(),content));
            if(!overflow){Assert.That(Time(Day,Day,https:Day,claim:1).Status,Is.EqualTo(CommandStatus.Applied));Assert.That(session.ReadRewards().Balance,Is.EqualTo(10));}
        }
        [Test]public void TinyPositiveResetAndZeroPayout()
        {var r=new AccountRewards();Invoke(r,"Reset",GameNumber.Create(1,-100));Assert.That(r.PositiveResets,Is.EqualTo(1));Assert.That(r.Balance,Is.EqualTo(10));Invoke(r,"Reset",GameNumber.Zero);Assert.That(r.PositiveResets,Is.EqualTo(1));}
        [Test]public void BossOnlyOncePerRun()
        {var r=new AccountRewards();Invoke(r,"Boss","run-a");Invoke(r,"Boss","run-a");Assert.That(r.BossRuns,Is.EqualTo(1));Assert.That(r.Balance,Is.EqualTo(10));}
        [Test]public void AllCollectionThresholdsArePaidTogether()
        {var a=new AccountState("test");a.CollectionClaims[new ContentId("C001")]=2;Invoke(a.Rewards,"Collections",a);Assert.That(a.Rewards.Balance,Is.EqualTo(10));a.CollectionClaims[new ContentId("C001")]=6;Invoke(a.Rewards,"Collections",a);Assert.That(a.Rewards.Balance,Is.EqualTo(60));Invoke(a.Rewards,"Collections",a);Assert.That(a.Rewards.Balance,Is.EqualTo(60));}
        [TestCase(0,0)][TestCase(1,10)][TestCase(5,30)][TestCase(20,60)][TestCase(50,100)][TestCase(100,150)]
        public void ResetThresholdTable(int count,int payout)
        {var r=new AccountRewards{PositiveResets=count};Invoke(r,"AwardThresholds");Assert.That(r.Balance,Is.EqualTo(payout));r.Validate();}
        [TestCase(3,10)][TestCase(7,25)][TestCase(14,45)][TestCase(30,70)][TestCase(60,105)][TestCase(90,150)]
        public void ActiveDayThresholdTable(int count,int payout)
        {var r=new AccountRewards{ActiveDays=count};Invoke(r,"AwardThresholds");Assert.That(r.Balance,Is.EqualTo(payout));r.Validate();}
        [Test]public void ThresholdOverflowLeavesPaidMarksUnchanged()
        {var r=new AccountRewards{Balance=long.MaxValue,PositiveResets=100};Assert.Throws<OverflowException>(()=>Invoke(r,"AwardThresholds"));Assert.That(r.PaidResets,Is.Zero);Assert.That(r.Balance,Is.EqualTo(long.MaxValue));}
        [Test]public void StartWithoutNetworkCannotEstablishClock()
        {var clock=new RewardTime();Assert.That(clock.TryUtc(100,out _),Is.False);Assert.That(clock.Error,Is.EqualTo("NetworkRequired"));}
        [Test]public void NetworkLossAfterSyncKeepsContinuousClock()
        {var c=new RewardTime();string n=c.Begin(0);Assert.That(c.Accept(n,Day,Second,0,null),Is.True);n=c.Begin(Second);c.Fail(n,"NetworkRequired");Assert.That(c.TryUtc(901*Second,out long utc),Is.True);Assert.That(utc,Is.EqualTo(Day+900*Second));}
        [TestCase("late")][TestCase("old-request")][TestCase("backward")][TestCase("old-day")][TestCase("midnight")]
        public void RejectUntrustedResponses(string kind)
        {
            var c=new RewardTime();string n=c.Begin(0);long time=Day,received=Second,last=0;string period=null;
            if(kind=="late")received=11*Second;if(kind=="old-request")c.Begin(0);if(kind=="backward")last=Day+1;
            if(kind=="old-day")period="2026-11-01";if(kind=="midnight")time=new DateTime(2026,10,31,23,59,59,DateTimeKind.Utc).Ticks;
            Assert.That(c.Accept(n,time,received,last,period),Is.False);Assert.That(c.Trusted,Is.False);
        }
        [Test]public void ContradictionSuspendsUntilConsistentResponse()
        {var c=new RewardTime();Assert.That(c.Accept(c.Begin(0),Day,Second,0,null),Is.True);Assert.That(c.Accept(c.Begin(Second),Day-1,2*Second,Day,null),Is.False);Assert.That(c.TryUtc(3*Second,out _),Is.False);Assert.That(c.Accept(c.Begin(3*Second),Day+4*Second,4*Second,Day,null),Is.True);}
        [Test]public void MonotonicDiscontinuityNeedsHttps()
        {var c=new RewardTime();c.Accept(c.Begin(10*Second),Day,11*Second,0,null);Assert.That(c.TryUtc(10*Second,out _),Is.False);Assert.That(c.Trusted,Is.False);}
        [Test]public void ConsistentResyncDoesNotMoveMonotonicAnchorBackward()
        {var c=new RewardTime();Assert.That(c.Accept(c.Begin(0),Day,Second,0,null),Is.True);Assert.That(c.Accept(c.Begin(101*Second),Day+100*Second+Second/2,102*Second,Day,null),Is.True);Assert.That(c.TryUtc(103*Second,out long utc),Is.True);Assert.That(utc,Is.EqualTo(Day+102*Second));}
        [Test]public void StorageDelayCrossingMidnightRequiresAnotherFreshResponse()
        {long server=new DateTime(2026,10,31,23,59,50,DateTimeKind.Utc).Ticks;var c=new RewardTime();Assert.That(c.Accept(c.Begin(0),server,Second,0,null),Is.True);Assert.That(c.CanClaimDay(server,2*Second),Is.True);Assert.That(c.CanClaimDay(server,12*Second),Is.False);}
        [TestCase("60",null)][TestCase(null,"HIT")][TestCase("garbage",null)]
        public void CachedPublicResponseRejected(string age,string cache)
        {Assert.Throws<FormatException>(()=>PublicHttpsTime.ValidateResponse("{\"dateTime\":\"2026-10-31T12:00:00\",\"timeZone\":\"UTC\"}",200,age,cache,"Sat, 31 Oct 2026 12:00:00 GMT"));}
        [TestCase(UnityEngine.Networking.UnityWebRequest.Result.ProtocolError,503,UnityEngine.NetworkReachability.ReachableViaLocalAreaNetwork,"TimeServiceUnavailable")]
        [TestCase(UnityEngine.Networking.UnityWebRequest.Result.ProtocolError,429,UnityEngine.NetworkReachability.NotReachable,"TimeServiceUnavailable")]
        [TestCase(UnityEngine.Networking.UnityWebRequest.Result.ConnectionError,0,UnityEngine.NetworkReachability.NotReachable,"NetworkRequired")]
        [TestCase(UnityEngine.Networking.UnityWebRequest.Result.ConnectionError,0,UnityEngine.NetworkReachability.ReachableViaLocalAreaNetwork,"TimeServiceUnavailable")]
        [TestCase(UnityEngine.Networking.UnityWebRequest.Result.DataProcessingError,200,UnityEngine.NetworkReachability.ReachableViaCarrierDataNetwork,"TimeServiceUnavailable")]
        public void TransportFailureClassification(UnityEngine.Networking.UnityWebRequest.Result result,long status,UnityEngine.NetworkReachability network,string expected)
        {Assert.That(PublicHttpsTime.ClassifyFailure(result,status,network),Is.EqualTo(expected));}
        [Test]public void RealApiShapeAndHttpDate()
        {string json="{\"dateTime\":\"2026-10-31T12:00:00\",\"timeZone\":\"UTC\"}";Assert.That(PublicHttpsTime.ValidateResponse(json,200,null,null,"Sat, 31 Oct 2026 12:00:00 GMT"),Is.EqualTo(Day));Assert.Throws<FormatException>(()=>PublicHttpsTime.ValidateResponse(json,200,null,null,"Sat, 31 Oct 2026 11:00:00 GMT"));}
    }
}
