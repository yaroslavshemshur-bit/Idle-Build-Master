using System;
using System.IO;
using System.Threading.Tasks;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    public sealed class CombatBoostTests
    {
        ContentCatalog content;BalanceCatalog balance;GameSession session;
        readonly long utc=new DateTime(2026,11,4,12,0,0,DateTimeKind.Utc).Ticks;
        string Op()=>Guid.NewGuid().ToString("N");
        [SetUp] public void Setup()
        {
            balance=R10Fixture.Balance();content=R10Fixture.Content(balance);
            session=new GameSession(R10Fixture.State(content,GameNumber.FromInt64(100)),content);
        }
        CommandResult Start(long time,bool noVideo=false)
        {
            var s=session.CaptureAtSafePoint();
            return session.Execute(new StartAdvertisementCommand(Op(),s.Revision,s.Account.ProfileId,s.Run.RunId,s.Run.RunId,
                s.Account.Advertisements.AttemptSequence,CombatBoostRules.Placement,noVideo,time));
        }
        CommandResult Resolve(AdvertisementOutcome outcome,long time)=>session.Execute(new AdvertisementCommand(Op(),session.ReadView().Revision,
            session.ReadAdvertisements().Attempt.Id,AdvertisementAction.Resolve,outcome,time));
        void Grant()
        {
            Assert.That(Start(utc).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.CombatBoostExpiresUtcTicks,Is.Zero);
            Assert.That(Resolve(AdvertisementOutcome.VerifiedSuccess,utc).Status,Is.EqualTo(CommandStatus.Applied));
        }
        GameSession Reload()
        {
            var codec=new UnityJsonSaveCodec();
            return new GameSession(codec.Decode(codec.Encode(session.CaptureAtSafePoint(),content),content,R10Fixture.Versions),content);
        }
        [Test] public void ConfirmedVideoChangesOnlyFinalMaximumDamageAndCombatExperience()
        {
            var state=session.CaptureAtSafePoint();state.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Strength)]=7;
            state.Run.OwnedPowers.Add(new ContentId("P001"));session=new GameSession(state,content);
            var stats=new CatalogHeroStatSnapshotProvider(content,balance);var before=stats.Resolve(state);
            var encounter=content.Encounters[content.Stages[content.StartingStageId].EncounterIds[0]];
            var rewards=new CatalogEncounterRewardPolicy(content,new ProceduralGearGenerator(content,balance));
            var baseline=rewards.Resolve(encounter,state,new Pcg32(1,2));
            Grant();state=session.CaptureAtSafePoint();var after=stats.Resolve(state);
            Assert.That(after.MaxDamage,Is.EqualTo(before.MaxDamage.Multiply(CombatBoostRules.Multiplier)));
            Assert.That(after.MinDamage,Is.EqualTo(before.MinDamage));Assert.That(after.MaxHp,Is.EqualTo(before.MaxHp));
            var boosted=rewards.Resolve(encounter,state,new Pcg32(1,2));
            Assert.That(boosted.ExpGranted,Is.EqualTo(baseline.ExpGranted.Multiply(CombatBoostRules.Multiplier)));
            state.Offline.Suspended=true;
            Assert.That(rewards.Resolve(encounter,state,new Pcg32(1,2)).ExpGranted,Is.EqualTo(baseline.ExpGranted));
            Assert.That(boosted.Items.Count,Is.EqualTo(baseline.Items.Count));
        }
        [TestCase(AdvertisementOutcome.Unknown)] [TestCase(AdvertisementOutcome.Cancelled)] [TestCase(AdvertisementOutcome.Failed)]
        public void UnconfirmedVideoDoesNotGrant(AdvertisementOutcome result)
        {
            Start(utc);Resolve(result,utc);
            Assert.That(session.CombatBoostExpiresUtcTicks,Is.Zero);
            Assert.That(session.ReadAdvertisements().Pending,Is.EqualTo(result==AdvertisementOutcome.Unknown));
        }
        [Test] public void DoubleTapDuplicateCallbackAndReloadCannotStackOrExtend()
        {
            Start(utc);Assert.That(Start(utc).Reason,Is.EqualTo("AdPending"));
            Resolve(AdvertisementOutcome.VerifiedSuccess,utc);long end=session.CombatBoostExpiresUtcTicks;
            Assert.That(end,Is.EqualTo(utc+15*TimeSpan.TicksPerMinute));
            Assert.That(Resolve(AdvertisementOutcome.VerifiedSuccess,utc+TimeSpan.TicksPerMinute).Reason,Is.EqualTo("AdAlreadyResolved"));
            session=Reload();Assert.That(session.CombatBoostExpiresUtcTicks,Is.EqualTo(end));
            Assert.That(Start(utc+5*TimeSpan.TicksPerMinute).Reason,Is.EqualTo("CombatBoostActive"));
            Assert.That(session.CombatBoostExpiresUtcTicks,Is.EqualTo(end));
        }
        [Test] public void AccountDeadlineSurvivesResetAndExpiresAfterTimeAway()
        {
            Grant();long end=session.CombatBoostExpiresUtcTicks;var s=session.CaptureAtSafePoint();
            R10Fixture.Set(s.Account,"ResetUnlocked",true);R10Fixture.Set(s.Run,"HighestResetDepth",50);session=new GameSession(s,content);
            var prep=session.ReadResetPreparation(balance);
            Assert.That(session.Execute(new ConfirmResetCommand(Op(),session.ReadView().Revision,prep.RunId,prep.ContextId,
                Array.Empty<ContentId>(),"boost-new-run",123,new DateTime(utc,DateTimeKind.Utc)),purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.Applied));
            session=Reload();Assert.That(session.CombatBoostExpiresUtcTicks,Is.EqualTo(end));
            Assert.That(session.Execute(new ExpireCombatBoostCommand(Op(),session.ReadView().Revision,end-1)).Reason,Is.EqualTo("CombatBoostNotExpired"));
            Assert.That(session.Execute(new ExpireCombatBoostCommand(Op(),session.ReadView().Revision,end)).Status,Is.EqualTo(CommandStatus.Applied));
            session=Reload();Assert.That(session.CombatBoostExpiresUtcTicks,Is.Zero);
            Assert.That(Start(end+TimeSpan.TicksPerHour).Status,Is.EqualTo(CommandStatus.Applied));
        }
        [Test] public void NoAdsStillRequiresEntitlementAndPersistsSameDuration()
        {
            Assert.That(Start(utc,true).Reason,Is.EqualTo("NoAdsRequired"));
            var s=session.CaptureAtSafePoint();R10Fixture.Set(s.Account.Shop,"NoAdsOwned",true);session=new GameSession(s,content);
            Assert.That(Start(utc,true).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(Reload().CombatBoostExpiresUtcTicks,Is.EqualTo(utc+CombatBoostRules.DurationTicks));
            Assert.That(session.ReadAdvertisements().Attempt,Is.Null);
        }
        sealed class Provider:IAdvertisementProvider
        {
            public bool Available=>true;
            public Task<AdvertisementOutcome> Show(AdvertisementAttempt attempt)=>Task.FromResult(AdvertisementOutcome.VerifiedSuccess);
            public Task<AdvertisementOutcome> Reconcile(AdvertisementAttempt attempt)=>Task.FromResult(AdvertisementOutcome.VerifiedSuccess);
        }
        [Test] public async Task SaveRetryKeepsOriginalVerificationTimeAndRestoredPendingCanReconcile()
        {
            long clock=utc;bool fail=true;
            var runtime=new AdvertisementRuntime(()=>session.ReadAdvertisements(),c=>session.ExecutePersisted(c,_=>{
                if(fail&&c is AdvertisementCommand ad&&ad.Outcome==AdvertisementOutcome.VerifiedSuccess)throw new IOException();
            },balance),()=>session.ReadView().Revision,()=>0,_=>{},new Provider(),utcTicks:()=>clock);
            await runtime.Start(session.CurrentProfileId,session.CurrentRunId,CombatBoostRules.Placement);
            Assert.That(session.CombatBoostExpiresUtcTicks,Is.Zero);Assert.That(session.ReadAdvertisements().Pending,Is.True);
            clock+=TimeSpan.TicksPerMinute;fail=false;runtime.Tick();
            Assert.That(session.CombatBoostExpiresUtcTicks,Is.EqualTo(utc+CombatBoostRules.DurationTicks));
            Setup();Start(utc);session=Reload();
            runtime=new AdvertisementRuntime(()=>session.ReadAdvertisements(),c=>session.ExecutePersisted(c,_=>{},balance),
                ()=>session.ReadView().Revision,()=>0,_=>{},new Provider(),utcTicks:()=>clock);
            await runtime.Reconcile();Assert.That(session.CombatBoostExpiresUtcTicks,Is.EqualTo(clock+CombatBoostRules.DurationTicks));
        }
    }
}
