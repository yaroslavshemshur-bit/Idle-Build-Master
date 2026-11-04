using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using IBM.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class R103TransactionTests
    {
        BalanceCatalog balance;
        ContentCatalog content;
        readonly UnityJsonSaveCodec codec = new UnityJsonSaveCodec();
        [SetUp] public void Setup() { balance = R10Fixture.Balance(); content = R10Fixture.Content(balance); }
        GameSession Session()
        {
            var state = R10Fixture.State(content, GameNumber.Create(1,1000));
            R10Fixture.Set(state.Account,"CompletedRunCount",1L);
            R10Fixture.Set(state.Account,"ResetPoints",GameNumber.Create(1,1000));
            state.Account.CollectionCounters[new ContentId("C001")] = 100;
            return new GameSession(state,content);
        }
        GameCommand Purchase(GameSession s, int kind) => kind == 0
            ? (GameCommand)new BuyStatUpgradeCommand("r103-original",s.ReadView().Revision,PrimaryStatKind.Strength)
            : kind == 1 ? new PurchaseResetUpgradeCommand("r103-original",s.ReadView().Revision,s.CaptureAtSafePoint().Run.RunId,"exp",1,0)
            : new ClaimCollectionCommand("r103-original",s.ReadView().Revision,"C001",1);
        byte[] Bytes(GameSession s) => codec.Encode(s.CaptureAtSafePoint(),content);
        GameSession Load(GameSession s) => new GameSession(codec.Decode(Bytes(s),content,R10Fixture.Versions),content);

        [TestCase(-1)] [TestCase(0)] [TestCase(1)]
        public void NeighboringRepresentableBalancesUseExactDebitAndCountLimit(int neighbor)
        {
            var state=R10Fixture.State(content,GameNumber.Zero);const long owned=long.MaxValue-10;
            var id=PrimaryStatProgression.Id(PrimaryStatKind.Strength);state.Run.PurchasedStats[id]=owned;
            var price=StatPurchaseQuote.TotalCost(PrimaryStatKind.Strength,owned,10,balance);
            var initial=GameNumber.Create(price.Coefficient+neighbor,price.Exponent);R10Fixture.Set(state.Run,"Exp",initial);
            var s=new GameSession(state,content);var before=Bytes(s);
            var result=s.Execute(new BuyStatUpgradeCommand("r103-neighbor",s.ReadView().Revision,PrimaryStatKind.Strength,10),purchaseBalance:balance);
            Assert.That(result.Status,Is.EqualTo(neighbor<0?CommandStatus.Rejected:CommandStatus.Applied));
            if(neighbor<0){CollectionAssert.AreEqual(before,Bytes(s));return;}
            s=Load(s);Assert.That(s.CaptureAtSafePoint().Run.PurchasedStats[id],Is.EqualTo(long.MaxValue));
            Assert.That(s.CaptureAtSafePoint().Run.Exp,Is.EqualTo(neighbor==0?GameNumber.Zero:GameNumber.Create(1,price.Exponent)));
            before=Bytes(s);
            Assert.That(s.Execute(new BuyStatUpgradeCommand("r103-limit",s.ReadView().Revision,PrimaryStatKind.Strength),purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.Rejected));
            CollectionAssert.AreEqual(before,Bytes(s));
        }
        [TestCase(-1)] [TestCase(0)] [TestCase(1)]
        public void InvalidOrOverflowingStatPriceCannotGrantOrMarkOperation(int scenario)
        {
            var scale=scenario==1?GameNumber.Create(1,long.MaxValue):GameNumber.FromInt64(scenario);
            var b=new BalanceCatalog("r103-invalid",new[]{
                new KeyValuePair<ContentId,BalanceValue>(new ContentId("primary.upgrade.cost.scale.strength"),new BalanceValue(BalanceValueKind.Integer,scale)),
                new KeyValuePair<ContentId,BalanceValue>(new ContentId("primary.upgrade.cost.power"),new BalanceValue(BalanceValueKind.Integer,GameNumber.FromInt64(2)))});
            var s=Session();var before=Bytes(s);
            var result=s.Execute(new BuyStatUpgradeCommand("r103-invalid",s.ReadView().Revision,PrimaryStatKind.Strength,10),purchaseBalance:b);
            Assert.That(result.Status,Is.EqualTo(CommandStatus.Rejected));
            Assert.That(result.Reason,Is.EqualTo(scenario==1?"PriceOutOfRange":"InvalidStatPrice"));
            CollectionAssert.AreEqual(before,Bytes(s));
        }

        [TestCase(0)] [TestCase(1000)]
        public void PrimaryCostAndMaxRetainExactLongCountBoundary(int scaleExponent)
        {
            var b=new BalanceCatalog("r103-cost",new[]{
                new KeyValuePair<ContentId,BalanceValue>(new ContentId("primary.upgrade.cost.scale.strength"),new BalanceValue(BalanceValueKind.Integer,GameNumber.Create(1,scaleExponent))),
                new KeyValuePair<ContentId,BalanceValue>(new ContentId("primary.upgrade.cost.power"),new BalanceValue(BalanceValueKind.Integer,GameNumber.FromInt64(2)))});
            const long owned=long.MaxValue-10;
            System.Numerics.BigInteger sum=0;
            for(int i=1;i<=10;i++)sum+=System.Numerics.BigInteger.Pow(new System.Numerics.BigInteger(owned)+i,2);
            var expected=R10RationalOracle.Pair(sum,scaleExponent).Round34();
            var cost=StatPurchaseQuote.TotalCost(PrimaryStatKind.Strength,owned,10,b);
            R10NumberBaselineTests.Equal(expected,cost,"exact integer polynomial sum at long boundary");
            Assert.That(StatPurchaseQuote.Affordable(PrimaryStatKind.Strength,owned,cost,b),Is.EqualTo(10));
            Assert.That(StatPurchaseQuote.Affordable(PrimaryStatKind.Strength,long.MaxValue,cost,b),Is.Zero);
            Assert.Throws<ArgumentOutOfRangeException>(()=>StatPurchaseQuote.TotalCost(PrimaryStatKind.Strength,owned,11,b));
            for(int i=1;i<=10;i++)Assert.That(StatPurchaseQuote.TotalCost(PrimaryStatKind.Strength,owned+i-1,1,b),
                Is.EqualTo(PrimaryStatProgression.Cost(PrimaryStatKind.Strength,owned+i,b)));
        }

        [Test]
        public void OldResetContextCannotBuyInNewRunEvenWithFreshRevision()
        {
            var s=Session(); string oldRun=s.CaptureAtSafePoint().Run.RunId;
            Assert.That(s.Execute(new StartNewRunCommand("r103-reset",s.ReadView().Revision,"r103-next",7,
                new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc))).Status,Is.EqualTo(CommandStatus.Applied));
            s=Load(s);var before=Bytes(s);
            var stale=new PurchaseResetUpgradeCommand("r103-stale-context",s.ReadView().Revision,oldRun,"exp",1,0);
            Assert.That(s.Execute(stale,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.Rejected));
            CollectionAssert.AreEqual(before,Bytes(s));
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void ImmutableOperationCannotReplayAfterEvictionAndReload(int kind)
        {
            var s = Session(); var command = Purchase(s,kind);
            Assert.That(s.Execute(command,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(s.Execute(command,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            s = Load(s);
            Assert.That(s.Execute(command,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            for (int i=0;i<1025;i++)
                Assert.That(s.Execute(new SetAutoPushCommand("r103-fill-"+i,s.ReadView().Revision,(i&1)==0)).Status,Is.EqualTo(CommandStatus.Applied));
            s = Load(s);
            Assert.That(s.CaptureAtSafePoint().RecentOperationIds,Does.Not.Contain(command.OperationId));
            var before = Bytes(s);
            Assert.That(s.Execute(command,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.Rejected));
            CollectionAssert.AreEqual(before,Bytes(s));
            // Legal independent operations remain possible even when tiny debit leaves balance unchanged.
            GameCommand fresh = kind == 0 ? (GameCommand)new BuyStatUpgradeCommand("r103-new",s.ReadView().Revision,PrimaryStatKind.Strength)
                : kind == 1 ? new PurchaseResetUpgradeCommand("r103-new",s.ReadView().Revision,s.CaptureAtSafePoint().Run.RunId,"exp",1,1)
                : new ClaimCollectionCommand("r103-new",s.ReadView().Revision,"C001",2);
            Assert.That(s.Execute(fresh,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.Applied));
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void PersistedPurchaseRollsBackAndSameRequestCanRetry(int kind)
        {
            var s=Session(); var command=Purchase(s,kind); var before=Bytes(s); byte[] committed=null;
            Assert.Throws<IOException>(()=>s.ExecutePersisted(command,_=>throw new IOException("synthetic write failure"),balance));
            CollectionAssert.AreEqual(before,Bytes(s));
            Assert.That(s.ExecutePersisted(command,state=>committed=codec.Encode(state,content),balance).Status,Is.EqualTo(CommandStatus.Applied));
            CollectionAssert.AreEqual(committed,Bytes(s));
            var loaded = new GameSession(codec.Decode(committed,content,R10Fixture.Versions),content);
            Assert.That(loaded.Execute(command,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
        }

        sealed class Store : ISaveStore
        {
            internal bool Fail; internal int Writes; internal byte[] Bytes;
            public IReadOnlyList<byte[]> ReadCandidatesNewestFirst()=>Bytes==null?Array.Empty<byte[]>():new[]{Bytes};
            public void Commit(byte[] bytes) { if(Fail)throw new IOException("synthetic store"); Bytes=bytes; Writes++; }
        }
        [TestCase(-1)] [TestCase(0)] [TestCase(1)]
        public void ExplicitRulesVersionsRoundTripOrRejectWithoutWriting(int difference)
        {
            var state=Session().CaptureAtSafePoint();
            var current=state.Versions;
            var version=new VersionStamp(current.Schema,current.Rules+difference,current.Numeric,current.Rng,current.Content);
            var fixture=new GameState(state.Account,state.Run,state.Combat,version,state.Random,state.Offline);
            var bytes=codec.Encode(fixture,content);var original=(byte[])bytes.Clone();var store=new Store{Bytes=bytes};
            var saves=new SaveCoordinator(codec,store,content,current);
            if(difference==0)CollectionAssert.AreEqual(bytes,codec.Encode(saves.RestoreOrThrow(),content));
            else Assert.Throws<IncompatibleSaveException>(()=>saves.RestoreOrThrow());
            CollectionAssert.AreEqual(original,store.Bytes);Assert.That(store.Writes,Is.Zero);
        }
        [Test] public void PrimaryMaxClickUsesExactCostInsteadOfPreviewCount()=>AssertPrimaryMaxBudget(false);
        [Test] public void PrimaryMaxPreservesIncomeArrivingAfterClick()=>AssertPrimaryMaxBudget(true);
        void AssertPrimaryMaxBudget(bool incomeDuringCalculation)
        {
            var s=Session();
            var current=(GameState)typeof(GameSession).GetField("_state",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(s);
            R10Fixture.Set(current.Run,"Exp",GameNumber.FromInt64(384));
            Assert.That(s.ReadHeroScreen(balance,0).Purchases[0].Count,Is.EqualTo(10),"Approximate integral estimate");
            var go=new GameObject("R103 isolated primary root");go.SetActive(false);
            try
            {
                var root=go.AddComponent<GameRoot>();R10Fixture.Set(root,"Session",s);R10Fixture.Set(root,"Content",content);R10Fixture.Set(root,"Balance",balance);
                var store=new Store();typeof(GameRoot).GetField("_saves",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(root,
                    new SaveCoordinator(codec,store,content,R10Fixture.Versions));
                var before=Bytes(s);
                Assert.That(root.BuyStatBatch(PrimaryStatKind.Strength,0).Status,Is.EqualTo(CommandStatus.Pending));
                CollectionAssert.AreEqual(before,Bytes(s));Assert.That(store.Writes,Is.Zero);
                if(incomeDuringCalculation)R10Fixture.Set(current.Run,"Exp",GameNumber.FromInt64(1384));
                CommandResult? finished=null;root.PurchaseCompleted+=r=>finished=r;
                for(int i=0;i<100&&root.PendingStatPurchase.HasValue;i++)root.AdvancePurchaseCalculations();
                Assert.That(finished.Value.Status,Is.EqualTo(CommandStatus.Applied));
                Assert.That(s.CaptureAtSafePoint().Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Strength)],Is.EqualTo(9));
                Assert.That(s.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.FromInt64(incomeDuringCalculation?1099:99)));
                Assert.That(store.Writes,Is.Zero);R10Fixture.TickSave(root,0);R10Fixture.TickSave(root,5);
                Assert.That(store.Writes,Is.EqualTo(1));CollectionAssert.AreEqual(store.Bytes,Bytes(s));
            }
            finally {UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test]
        public void DeferredMaxSaveFailureRollsBackAndAllowsRetry()
        {
            var s=Session();var current=(GameState)typeof(GameSession).GetField("_state",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(s);
            R10Fixture.Set(current.Account,"ResetPoints",GameNumber.FromInt64(133));
            var c=new PurchaseResetUpgradeCommand("r103-deferred-save",s.ReadView().Revision,current.Run.RunId,"exp",0,0);var before=Bytes(s);
            var result=s.Execute(c,purchaseBalance:balance);Assert.That(result.Status,Is.EqualTo(CommandStatus.Pending));
            Assert.Throws<IOException>(()=>R103TestQuotes.Settle(s,result,balance,persist:_=>throw new IOException("synthetic deferred failure")));
            CollectionAssert.AreEqual(before,Bytes(s));Assert.That(s.HasPendingResetPurchase,Is.False);
            byte[] committed=null;
            result=R103TestQuotes.Settle(s,s.Execute(c,purchaseBalance:balance),balance,persist:state=>committed=codec.Encode(state,content));
            Assert.That(result.Status,Is.EqualTo(CommandStatus.Applied));CollectionAssert.AreEqual(committed,Bytes(s));
            var loaded=Load(s);Assert.That(loaded.Execute(c,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
        }
        [Test]
        public void PendingPurchaseCannotCrossRunChange()
        {
            var s=Session();var c=new PurchaseResetUpgradeCommand("r103-old-intent",s.ReadView().Revision,s.CaptureAtSafePoint().Run.RunId,"exp",0,0);
            Assert.That(s.Execute(c,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.Pending));
            Assert.That(s.Execute(new StartNewRunCommand("r103-run-change",s.ReadView().Revision,"r103-fresh",33,
                new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc))).Status,Is.EqualTo(CommandStatus.Applied));
            var before=Bytes(s);var result=s.AdvanceResetPurchaseCalculation(8,null,balance);
            Assert.That(result.Value.Status,Is.EqualTo(CommandStatus.Rejected));Assert.That(result.Value.Reason,Is.EqualTo("StaleResetUpgrade"));
            CollectionAssert.AreEqual(before,Bytes(s));Assert.That(s.HasPendingResetPurchase,Is.False);
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void ProductionRootPublishesPurchaseAndCheckpointsItOnce(int kind)
        {
            var go=new GameObject("R103 isolated inactive root"); go.SetActive(false);
            try
            {
                var root=go.AddComponent<GameRoot>(); var session=Session();
                R10Fixture.Set(root,"Session",session); R10Fixture.Set(root,"Content",content); R10Fixture.Set(root,"Balance",balance);
                var store=new Store{Fail=true};
                typeof(GameRoot).GetField("_saves",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(root,
                    new SaveCoordinator(codec,store,content,R10Fixture.Versions));
                int notifications=0; root.ViewChanged+=_=>notifications++;
                R10Fixture.TickSave(root,0);
                var command=Purchase(session,kind);
                Assert.That(root.Execute(command).Status,Is.EqualTo(CommandStatus.Applied));
                Assert.That(notifications,Is.EqualTo(1));
                R10Fixture.TickSave(root,4.99);
                Assert.That(store.Writes,Is.Zero);
                store.Fail=false;
                R10Fixture.TickSave(root,5);
                Assert.That(store.Writes,Is.EqualTo(1));
                CollectionAssert.AreEqual(store.Bytes,Bytes(session));
                Assert.That(root.Execute(command).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
                Assert.That(store.Writes,Is.EqualTo(1));
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void OfflinePaidThroughNeverMovesBackwardsAcrossReloadAndDeparture()
        {
            var s=Session(); var paid=new DateTime(2026,1,2,12,0,0,DateTimeKind.Utc);
            s.MarkOfflineDeparture(paid);
            var policy=new CatalogEncounterRewardPolicy(content,new ProceduralGearGenerator(content,balance));
            Assert.That(s.SettleOfflineReturn(paid.AddHours(-1),balance,policy).Applied,Is.True);
            s=Load(s);
            Assert.That(s.CaptureAtSafePoint().Offline.AccountedThroughUtc,Is.EqualTo(paid.ToString("O",CultureInfo.InvariantCulture)));
            s.MarkOfflineDeparture(paid.AddMinutes(-30));
            s=Load(s);
            Assert.That(s.CaptureAtSafePoint().Offline.AccountedThroughUtc,Is.EqualTo(paid.ToString("O",CultureInfo.InvariantCulture)));
            var result=s.SettleOfflineReturn(paid,balance,policy);
            Assert.That(result.Applied,Is.True);
            Assert.That(s.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.Create(1,1000)));
            Assert.That(s.SettleOfflineReturn(paid,balance,policy).Applied,Is.False);
        }
    }
}
