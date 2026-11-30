using System;
using System.IO;
using System.Threading.Tasks;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
namespace IBM.Tests.EditMode
{
    public sealed class R13AdvertisementTests
    {
        ContentCatalog content;BalanceCatalog balance;GameSession session;double now;bool fail;int writes;Provider provider;
        [SetUp]public void Setup()
        {
            balance=R10Fixture.Balance();content=R10Fixture.Content(balance);var s=R10Fixture.State(content,GameNumber.FromInt64(100));
            s.Account.Advertisements.SettlementSequence=1;s.Account.Advertisements.Offer=new OfflineRewardOffer{Sequence=1,SettlementId="settlement1",RunId=s.Run.RunId,AppliedCapSeconds=10800,Exp=GameNumber.FromInt64(40)};
            session=new GameSession(s,content);now=0;fail=false;writes=0;provider=new Provider();
        }
        AdvertisementRuntime Runtime(IAdvertisementProvider p)=>new AdvertisementRuntime(()=>session.ReadAdvertisements(),c=>session.ExecutePersisted(c,_=>{writes++;if(fail)throw new IOException();},balance),()=>session.ReadView().Revision,()=>now,_=>{},p);
        Task Start(AdvertisementRuntime r)=>r.Start(session.CaptureAtSafePoint().Account.ProfileId,session.CaptureAtSafePoint().Run.RunId);
        CommandResult Resolve(string id,AdvertisementOutcome outcome)=>session.Execute(new AdvertisementCommand(Guid.NewGuid().ToString(),session.ReadView().Revision,id,AdvertisementAction.Resolve,outcome));
        sealed class Provider:IAdvertisementProvider
        {public bool Available=>true;public int Shows;public AdvertisementOutcome Result=AdvertisementOutcome.Unknown;public TaskCompletionSource<AdvertisementOutcome> Pending;public Task<AdvertisementOutcome> Show(AdvertisementAttempt a){Shows++;return Pending?.Task??Task.FromResult(Result);}public Task<AdvertisementOutcome> Reconcile(AdvertisementAttempt a)=>Task.FromResult(Result);}
        [TestCase("daily.crystals", "1099146942")]
        [TestCase("combat.revive", "4945078521")]
        [TestCase(RefundResetUpgradesCommand.AdPlacement, "2985129591")]
        [TestCase("offline.exp", "6978159584")]
        [TestCase(CombatBoostRules.Placement, "3213194451")]
        [TestCase("reset.carry", "6978159584")]
        public void AndroidPlacementUsesItsAssignedPublishedUnit(string placement, string unitSuffix)
        {
            var provider = typeof(IBM.Presentation.GameRoot).Assembly.GetType("IBM.Presentation.AdMobAdvertisementProvider", true);
            var unitFor = provider.GetMethod("PublishedUnitFor",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.That(unitFor.Invoke(null, new object[] { placement }),
                Is.EqualTo(unitSuffix == null ? null : "ca-app-pub-4359333827926299/" + unitSuffix));
        }

        sealed class ScopedProvider : IPlacementAdvertisementProvider
        {
            public bool Available => true;
            public int Shows;
            public bool SupportsPlacement(string placement) => placement == "offline.exp" || placement == "daily.crystals";
            public Task<AdvertisementOutcome> Show(AdvertisementAttempt attempt)
            {
                Shows++;
                return Task.FromResult(AdvertisementOutcome.Cancelled);
            }
            public Task<AdvertisementOutcome> Reconcile(AdvertisementAttempt attempt) => Task.FromResult(AdvertisementOutcome.Unknown);
        }

        [Test] public async Task ScopedProviderRejectsOtherPlacementsBeforeSavingAnAttempt()
        {
            var scoped = new ScopedProvider();
            var runtime = Runtime(scoped);
            Assert.That(runtime.AvailableFor("daily.crystals"), Is.True);
            await runtime.Start(Profile, session.CaptureAtSafePoint().Run.RunId, "reset.carry");
            Assert.That(runtime.Error, Is.EqualTo("AdUnavailable"));
            Assert.That(writes, Is.Zero);
            Assert.That(scoped.Shows, Is.Zero);
            await Start(runtime);
            Assert.That(scoped.Shows, Is.EqualTo(1));
            Assert.That(session.ReadAdvertisements().PaidSettlementSequence, Is.Zero);
            Assert.That(session.ReadAdvertisements().Offer, Is.Not.Null);
        }

        sealed class BillingProvider:INoAdsBillingProvider
        {
            public bool Available=>true;
            public int Purchases,Restores;
            public VerifiedStoreEntitlement Result;
            public TaskCompletionSource<VerifiedStoreEntitlement> Pending;
            public Task<VerifiedStoreEntitlement> Purchase(string profileId,string productId)
            { Purchases++;return Pending?.Task??Task.FromResult(Result); }
            public Task<VerifiedStoreEntitlement> Restore(string profileId,string productId)
            { Restores++;return Task.FromResult(Result); }
        }
        string Profile=>session.CaptureAtSafePoint().Account.ProfileId;
        NoAdsBilling Billing(BillingProvider store)=>new NoAdsBilling(store,()=>Profile,()=>session.ReadShop().NoAdsOwned,
            ()=>session.ReadView().Revision,c=>session.ExecutePersisted(c,_=>{if(fail)throw new IOException();},balance));
        AdvertisementRuntime Perks()=>new AdvertisementRuntime(session.ReadAdvertisements,
            c=>session.ExecutePersisted(c,_=>{if(fail)throw new IOException();},balance),()=>session.ReadView().Revision,
            ()=>now,_=>{},provider,()=>session.ReadShop().NoAdsOwned);
        [Test] public async Task ExternalRewardsAreDurableBeforeTheNextAutosave()
        {
            var host = new UnityEngine.GameObject("Isolated external transaction");
            host.SetActive(false);
            var directory = Path.Combine(Path.GetTempPath(), "ibm-external-" + Guid.NewGuid().ToString("N"));
            try
            {
                var root = host.AddComponent<IBM.Presentation.GameRoot>();
                R10Fixture.Set(root, "Session", session);
                R10Fixture.Set(root, "Balance", balance);
                var store = new FileSaveStore(directory, (step, path) =>
                {
                    if (fail && step == SaveWriteStage.BeforePublish) throw new IOException("Interrupted write");
                });
                var saves = new SaveCoordinator(new UnityJsonSaveCodec(), store, content, R10Fixture.Versions);
                typeof(IBM.Presentation.GameRoot).GetField("_saves", System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic).SetValue(root, saves);
                root.InitializeAdvertisements(provider);
                fail = true;
                await Start(root.Advertisements);
                Assert.That(provider.Shows, Is.Zero);
                fail = false;
                provider.Result = AdvertisementOutcome.VerifiedSuccess;
                await Start(root.Advertisements);
                Assert.That(provider.Shows, Is.EqualTo(1));
                GameState Restore() => new SaveCoordinator(new UnityJsonSaveCodec(), store, content, R10Fixture.Versions).RestoreOrThrow();
                Assert.That(Restore().Account.Advertisements.PaidSettlementSequence, Is.EqualTo(1));
                var billing = new BillingProvider { Result = new VerifiedStoreEntitlement(Profile, NoAdsBilling.ProductId) };
                root.InitializeNoAdsBilling(billing);
                fail = true;
                await root.Billing.Request(false);
                Assert.That(root.OwnsNoAds, Is.False);
                Assert.That(Restore().Account.Shop.NoAdsOwned, Is.False);
                fail = false;
                await root.Billing.Request(true);
                Assert.That(Restore().Account.Shop.NoAdsOwned, Is.True);
                Assert.That(billing.Purchases, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                if (Directory.Exists(directory))
                {
                    foreach (var path in Directory.GetFiles(directory)) File.Delete(path);
                    Directory.Delete(directory);
                }
            }
        }

        [Test] public async Task LifetimePurchaseWaitsForVerificationAndPersistsAcrossReload()
        {
            var store=new BillingProvider{Pending=new TaskCompletionSource<VerifiedStoreEntitlement>()};
            var billing=Billing(store);
            var first=billing.Request(false);await billing.Request(false);await billing.Request(true);
            Assert.That(store.Purchases,Is.EqualTo(1));Assert.That(store.Restores,Is.Zero);
            Assert.That(session.ReadShop().NoAdsOwned,Is.False);
            store.Pending.SetResult(new VerifiedStoreEntitlement(Profile,NoAdsBilling.ProductId));await first;
            Assert.That(session.ReadShop().NoAdsOwned,Is.True);
            await billing.Request(false);Assert.That(store.Purchases,Is.EqualTo(1));
            var codec=new UnityJsonSaveCodec();var restored=codec.Decode(codec.Encode(session.CaptureAtSafePoint(),content),content,R10Fixture.Versions);
            Assert.That(restored.Account.Shop.NoAdsOwned,Is.True);
            Assert.That(restored.Run.Exp,Is.EqualTo(GameNumber.FromInt64(100)));
            Assert.That(restored.Account.Advertisements.Offer,Is.Not.Null);
        }
        [TestCase("wrong-profile")][TestCase("wrong-product")][TestCase("cancelled")]
        public async Task IncorrectOrMissingStoreProofCannotActivateLifetime(string result)
        {
            var store=new BillingProvider();
            if(result!="cancelled")store.Result=new VerifiedStoreEntitlement(result=="wrong-profile"?"other":Profile,result=="wrong-product"?"gems":NoAdsBilling.ProductId);
            await Billing(store).Request(true);
            Assert.That(session.ReadShop().NoAdsOwned,Is.False);
            var run=session.CaptureAtSafePoint().Run.RunId;
            Assert.That(session.Execute(new StartAdvertisementCommand("forged",session.ReadView().Revision,Profile,run,"settlement1",0,withoutVideo:true)).Reason,Is.EqualTo("NoAdsRequired"));
        }
        [Test] public async Task RestoreRetriesLocalWriteWithoutOpeningCheckoutAgain()
        {
            var store=new BillingProvider{Result=new VerifiedStoreEntitlement(Profile,NoAdsBilling.ProductId)};
            var billing=Billing(store);fail=true;await billing.Request(false);
            Assert.That(session.ReadShop().NoAdsOwned,Is.False);Assert.That(billing.CanPurchase,Is.False);
            fail=false;await billing.Request(true);
            Assert.That(session.ReadShop().NoAdsOwned,Is.True);Assert.That(store.Purchases,Is.EqualTo(1));Assert.That(store.Restores,Is.Zero);
        }
        [Test] public async Task LifetimeSkipsOnlyVideoAndPreservesOfferAndCarryLimits()
        {
            var store=new BillingProvider{Result=new VerifiedStoreEntitlement(Profile,NoAdsBilling.ProductId)};
            await Billing(store).Request(true);Assert.That(store.Restores,Is.EqualTo(1));
            var perks=Perks();string run=session.CaptureAtSafePoint().Run.RunId;
            fail=true;await perks.Start(Profile,run);Assert.That(session.ReadAdvertisements().Offer,Is.Not.Null);
            fail=false;await perks.Start(Profile,run);await perks.Start(Profile,run);
            Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.FromInt64(180)));
            Assert.That(session.ReadAdvertisements().PaidSettlementSequence,Is.EqualTo(1));Assert.That(session.ReadAdvertisements().Attempt,Is.Null);
            await perks.Start(Profile,run,"reset.carry");Assert.That(perks.Error,Is.EqualTo("ResetLocked"));
            var state=session.CaptureAtSafePoint();R10Fixture.Set(state.Account,"ResetUnlocked",true);session=new GameSession(state,content);
            await perks.Start(Profile,run,"reset.carry");await perks.Start(Profile,run,"reset.carry");
            Assert.That(session.CaptureAtSafePoint().Run.TemporaryCarry,Is.True);Assert.That(perks.Error,Is.EqualTo("CarryAdAlreadyGranted"));
            Assert.That(provider.Shows,Is.Zero);
        }
        [Test]public async Task DefaultProviderDoesNotCreateAttemptOrReward()
        {await Start(Runtime(null));Assert.That(session.ReadAdvertisements().Attempt,Is.Null);Assert.That(writes,Is.Zero);}
        [Test]public async Task StartMustBeDurableBeforeProvider()
        {fail=true;await Start(Runtime(provider));Assert.That(provider.Shows,Is.Zero);Assert.That(session.ReadAdvertisements().Attempt,Is.Null);}
        [TestCase(AdvertisementOutcome.Cancelled)][TestCase(AdvertisementOutcome.Failed)]
        public async Task NonSuccessRetainsOfferForRetry(AdvertisementOutcome outcome)
        {provider.Result=outcome;var r=Runtime(provider);await Start(r);Assert.That(session.ReadAdvertisements().Pending,Is.False);Assert.That(session.ReadAdvertisements().Offer,Is.Not.Null);Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.FromInt64(100)));await Start(r);Assert.That(provider.Shows,Is.EqualTo(2));}
        [Test]public async Task CheckingThirtySecondsAndPersistedAbandonIgnoreLateSuccess()
        {
            var r=Runtime(provider);await Start(r);var id=session.ReadAdvertisements().Attempt.Id;now=29;r.Tick();Assert.That(session.ReadAdvertisements().Attempt.CanAbandon,Is.False);now=30;r.Tick();Assert.That(session.ReadAdvertisements().Attempt.CanAbandon,Is.True);
            var codec=new UnityJsonSaveCodec();session=new GameSession(codec.Decode(codec.Encode(session.CaptureAtSafePoint(),content),content,R10Fixture.Versions),content);r=Runtime(provider);r.Abandon();Assert.That(session.ReadAdvertisements().Attempt.State,Is.EqualTo(AdvertisementState.Abandoned));Assert.That(Resolve(id,AdvertisementOutcome.VerifiedSuccess).Reason,Is.EqualTo("AdAlreadyResolved"));Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.FromInt64(100)));
        }
        [Test]public async Task VideoTimeDoesNotCountTowardChecking()
        {
            provider.Pending=new TaskCompletionSource<AdvertisementOutcome>();var r=Runtime(provider);var task=Start(r);now=100;r.Tick();Assert.That(session.ReadAdvertisements().Attempt.CanAbandon,Is.False);provider.Pending.SetResult(AdvertisementOutcome.Unknown);await task;now=129;r.Tick();Assert.That(session.ReadAdvertisements().Attempt.CanAbandon,Is.False);now=130;r.Tick();Assert.That(session.ReadAdvertisements().Attempt.CanAbandon,Is.True);
        }
        [Test]public async Task UnknownAdvertisementAutomaticallyEndsAtSixtySeconds()
        {
            var r=Runtime(provider);await Start(r);var id=session.ReadAdvertisements().Attempt.Id;
            now=59;r.Tick();Assert.That(session.ReadAdvertisements().Pending,Is.True);
            now=60;r.Tick();Assert.That(session.ReadAdvertisements().Attempt.State,Is.EqualTo(AdvertisementState.Abandoned));
            Assert.That(session.ReadAdvertisements().Offer,Is.Not.Null);
            Assert.That(Resolve(id,AdvertisementOutcome.VerifiedSuccess).Reason,Is.EqualTo("AdAlreadyResolved"));
        }
        [Test]public async Task SkippedFramesStillEndUnknownAdvertisementOnFirstTickAfterDeadline()
        {
            var r=Runtime(provider);await Start(r);
            now=61;r.Tick();
            Assert.That(session.ReadAdvertisements().Attempt.State,Is.EqualTo(AdvertisementState.Abandoned));
        }
        [Test]public async Task KnownSuccessRetriesSaveAndWinsOverAbandonment()
        {
            provider.Pending=new TaskCompletionSource<AdvertisementOutcome>();var r=Runtime(provider);var task=Start(r);fail=true;provider.Pending.SetResult(AdvertisementOutcome.VerifiedSuccess);await task;now=50;r.Abandon();Assert.That(session.ReadAdvertisements().Pending,Is.True);Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.FromInt64(100)));fail=false;r.Abandon();Assert.That(session.ReadAdvertisements().Attempt.State,Is.EqualTo(AdvertisementState.Succeeded));Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.FromInt64(180)));
        }
        [Test]public async Task ReceiptSurvivesReloadAndOperationHistoryEviction()
        {
            provider.Result=AdvertisementOutcome.VerifiedSuccess;await Start(Runtime(provider));var id=session.ReadAdvertisements().Attempt.Id;
            for(int i=0;i<1025;i++)session.Execute(new SetAutoPushCommand("evict"+i,session.ReadView().Revision,false));var codec=new UnityJsonSaveCodec();session=new GameSession(codec.Decode(codec.Encode(session.CaptureAtSafePoint(),content),content,R10Fixture.Versions),content);
            Resolve(id,AdvertisementOutcome.VerifiedSuccess);Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.FromInt64(180)));Assert.That(session.ReadAdvertisements().Offer,Is.Null);
        }
        [Test]public async Task OldPendingRewardAndNewOfferRemainIndependent()
        {
            await Start(Runtime(provider));var s=session.CaptureAtSafePoint();var id=s.Account.Advertisements.Attempt.Id;s.Account.Advertisements.SettlementSequence=2;s.Account.Advertisements.Offer=new OfflineRewardOffer{Sequence=2,SettlementId="settlement2",RunId=s.Run.RunId,Exp=GameNumber.FromInt64(70),AppliedCapSeconds=14400};session=new GameSession(s,content);
            await Start(Runtime(provider));Assert.That(provider.Shows,Is.EqualTo(1));Resolve(id,AdvertisementOutcome.VerifiedSuccess);Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.FromInt64(180)));Assert.That(session.ReadAdvertisements().Offer.SettlementId,Is.EqualTo("settlement2"));provider.Result=AdvertisementOutcome.VerifiedSuccess;await Start(Runtime(provider));Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.FromInt64(320)));Resolve(id,AdvertisementOutcome.VerifiedSuccess);Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.FromInt64(320)));
        }
        [Test]public async Task ReloadedShowingReconcilesVerifiedReward()
        {
            provider.Pending=new TaskCompletionSource<AdvertisementOutcome>();var old=Start(Runtime(provider));Assert.That(session.ReadAdvertisements().Attempt.State,Is.EqualTo(AdvertisementState.Showing));
            var codec=new UnityJsonSaveCodec();session=new GameSession(codec.Decode(codec.Encode(session.CaptureAtSafePoint(),content),content,R10Fixture.Versions),content);
            provider.Result=AdvertisementOutcome.VerifiedSuccess;await Runtime(provider).Reconcile();Assert.That(session.ReadAdvertisements().Pending,Is.False);Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.FromInt64(180)));
            provider.Pending.SetResult(AdvertisementOutcome.VerifiedSuccess);await old;Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.FromInt64(180)));
        }
        sealed class Reward:IEncounterRewardPolicy
        {public EncounterRewardPlan Resolve(EncounterDefinition e,GameState s,IRandomStream r)=>new EncounterRewardPlan(GameNumber.One,Array.Empty<ItemInstanceState>());}
        [TestCase(0,3)][TestCase(1,4)][TestCase(2,6)][TestCase(3,8)][TestCase(4,10)][TestCase(5,12)]
        public void EveryShopCapLimitsActualSettlementWithoutChangingEfficiency(int level,int hours)
        {
            var state=R10Fixture.State(content,GameNumber.Zero);state.Account.Shop.Offline=level;var stage=content.Stages[content.StartingStageId];state.Run.CompletedStages.Add(stage.Id);state.Run.CompletedStageOrder.Add(stage.Id);state.Run.StageRequiredClears[stage.Id]=stage.BaseRequiredEncounters;session=new GameSession(state,content);var start=new DateTime(2026,10,31,0,0,0,DateTimeKind.Utc);session.MarkOfflineDeparture(start);var paid=session.SettleOfflineReturn(start.AddDays(1),balance,new Reward());Assert.That(paid.CapReached,Is.True);Assert.That(paid.VirtualClears,Is.EqualTo(hours*30));Assert.That(session.ReadAdvertisements().Offer.AppliedCapSeconds,Is.EqualTo(hours*3600));Assert.That(paid.ExpGranted,Is.EqualTo(GameNumber.FromInt64(hours*30)));
        }
        [Test]public void RealSettlementCreditsBaseOnceAndZeroPreservesOffer()
        {
            var state=R10Fixture.State(content,GameNumber.Zero);var stage=content.Stages[content.StartingStageId];state.Run.CompletedStages.Add(stage.Id);state.Run.CompletedStageOrder.Add(stage.Id);state.Run.StageRequiredClears[stage.Id]=stage.BaseRequiredEncounters;
            session=new GameSession(state,content);session.Execute(new SelectOfflineTargetCommand("target",session.ReadView().Revision,stage.Id));var start=new DateTime(2026,10,31,0,0,0,DateTimeKind.Utc);session.MarkOfflineDeparture(start);
            var result=session.SettleOfflineReturn(start.AddHours(1),balance,new Reward());Assert.That(result.ExpGranted.CompareTo(GameNumber.Zero),Is.Positive);var offer=session.ReadAdvertisements().Offer;Assert.That(offer.Exp,Is.EqualTo(result.ExpGranted));Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.Zero));
            Assert.That(session.SettleOfflineReturn(start.AddHours(1),balance,new Reward()).Applied,Is.False);session.MarkOfflineDeparture(start.AddHours(1));session.SettleOfflineReturn(start.AddHours(1),balance,new Reward());Assert.That(session.ReadAdvertisements().Offer.SettlementId,Is.EqualTo(offer.SettlementId));
            session.Execute(new StartAdvertisementCommand("start",session.ReadView().Revision,state.Account.ProfileId,state.Run.RunId,offer.SettlementId,0));Resolve(session.ReadAdvertisements().Attempt.Id,AdvertisementOutcome.VerifiedSuccess);Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(result.ExpGranted.Multiply(GameNumber.FromInt64(2))));
        }
        [Test]public async Task PendingBlocksResetAndResolvedResetExpiresOfferPreservesShop()
        {
            var state=session.CaptureAtSafePoint();R10Fixture.Set(state.Account,"ResetUnlocked",true);R10Fixture.Set(state.Run,"HighestResetDepth",50);state.Account.Shop.Strength=2;session=new GameSession(state,content);await Start(Runtime(provider));
            var data=session.ReadResetPreparation(balance);Assert.That(data.CanReset,Is.False);var command=new ConfirmResetCommand("reset",session.ReadView().Revision,data.RunId,data.ContextId,Array.Empty<ContentId>(),"new-run",123,DateTime.UtcNow);Assert.That(session.Execute(command,purchaseBalance:balance).Reason,Is.EqualTo("AdPending"));
            Resolve(session.ReadAdvertisements().Attempt.Id,AdvertisementOutcome.Cancelled);data=session.ReadResetPreparation(balance);Assert.That(data.CanReset,Is.False);
            command=new ConfirmResetCommand("reset2",session.ReadView().Revision,data.RunId,data.ContextId,Array.Empty<ContentId>(),"new-run",123,DateTime.UtcNow);Assert.That(session.Execute(command,purchaseBalance:balance).Reason,Is.EqualTo("OfflineRewardPending"));
            var offer=session.ReadAdvertisements().Offer;
            Assert.That(session.Execute(new ClaimOfflineRewardCommand("claim-before-reset",session.ReadView().Revision,offer.Sequence)).Status,Is.EqualTo(CommandStatus.Applied));
            data=session.ReadResetPreparation(balance);command=new ConfirmResetCommand("reset3",session.ReadView().Revision,data.RunId,data.ContextId,Array.Empty<ContentId>(),"new-run",123,DateTime.UtcNow);Assert.That(session.Execute(command,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.Applied));Assert.That(session.ReadAdvertisements().Offer,Is.Null);Assert.That(session.ReadShop().Strength,Is.EqualTo(2));
        }
    }
}
