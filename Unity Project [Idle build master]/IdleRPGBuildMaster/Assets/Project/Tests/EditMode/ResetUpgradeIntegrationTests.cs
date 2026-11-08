using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
using UnityEditor;
namespace IBM.Tests.EditMode
{
    public sealed partial class ResetUpgradeIntegrationTests
    {
        ContentCatalog content;BalanceCatalog balance;VersionStamp versions;
        [SetUp] public void Setup()
        {
            var source=AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
            balance=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
            content=source.Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),balance);
            versions=new VersionStamp(GameSnapshotDto.CurrentSchemaVersion,1,1,Pcg32.AlgorithmVersion,source.contentVersion);
        }
        static void Set(object o,string p,object value)=>o.GetType().GetProperty(p).SetValue(o,value);
        GameState State(long points=1000000)
        {
            var a=new AccountState("reset-test");Set(a,"ResetPoints",GameNumber.FromInt64(points));Set(a,"CompletedRunCount",1L);
            Set(a,"HeroWasDowned",true);Set(a,"ResetUnlocked",true);
            a.DiscoveredStages.Add(content.StartingStageId);
            for(int i=1;i<=4;i++)a.DefeatedBosses.Add(new ContentId("location-0"+i+".boss"));
            a.CollectionCounters[new ContentId("E1")]=100;a.CollectionClaims[new ContentId("E1")]=3;a.Rewards.CollectionTiers=3;a.Rewards.PaidCollections=3;a.Rewards.Balance=30;
            return new GameState(a,new RunState("reset-run",content.StartingStageId),new CombatState(),versions,SessionRandomState.Create(55),new OfflineAccountingState());
        }
        PurchaseResetUpgradeCommand Buy(GameSession s,string id,int batch=1,int? level=null,string op=null)=>
            new PurchaseResetUpgradeCommand(op??Guid.NewGuid().ToString("N"),s.ReadView().Revision,s.CaptureAtSafePoint().Run.RunId,id,batch,level??ResetRules.Level(s.CaptureAtSafePoint().Account,id));
        CommandResult ExecuteSettled(GameSession s,GameCommand c,IEquipmentTransitionPolicy equipmentTransition=null,BalanceCatalog purchaseBalance=null,IPrimaryStatTransitionPolicy primaryStatTransition=null) => R103TestQuotes.Settle(s,s.Execute(c,equipmentTransition,purchaseBalance,primaryStatTransition),purchaseBalance,equipmentTransition,primaryStatTransition);
        byte[] Encode(GameSession s)=>new UnityJsonSaveCodec().Encode(s.CaptureAtSafePoint(),content);
        [TestCase("item-stats",10,20)] [TestCase("exp",10,20)] [TestCase("str",25,125)] [TestCase("vit",25,125)]
        [TestCase("agi",25,125)] [TestCase("dex",25,125)] [TestCase("choices",500,500000)]
        [TestCase("powers",10000,1000000000)] [TestCase("compression",250,12500)]
        [TestCase("equipment",1000,1500)] [TestCase("regen",100,1000)]
        [TestCase("overkill",10000,100000)] [TestCase("limit",100000,10000000)]
        [TestCase("amp.str",1000000,50000000)] [TestCase("amp.vit",1000000,50000000)]
        [TestCase("amp.agi",1000000,50000000)] [TestCase("amp.dex",1000000,50000000)]
        public void AuthoredPricesAndIndependentIds(string id,long first,long second)
        {var d=ResetRules.Find(id);Assert.That(ResetRules.Price(d,0),Is.EqualTo(GameNumber.FromInt64(first)));Assert.That(ResetRules.Price(d,1),Is.EqualTo(GameNumber.FromInt64(second)));Assert.That(ResetRules.All.Select(x=>x.Id).Distinct().Count(),Is.EqualTo(17));}
        [Test] public void CrystalRefundRestoresRoundedPricesAtomicallyAndKeepsTheRun()
        {
            var initial=State();
            initial.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Vitality)]=10;
            var combat=new CatalogEncounterFactory(content,balance,0,1).Prepare(initial).Combat;
            combat.Actors[0].Hp=combat.Actors[0].MaxHp.Divide(GameNumber.FromInt64(2));
            var state=new GameState(initial.Account,initial.Run,combat,versions,initial.Random,initial.Offline);
            var session=new GameSession(state,content);
            var transition=new CombatBuildTransition(new CatalogHeroStatSnapshotProvider(content,balance),new RelativeCombatClockAdjustment(balance,0,1));
            Assert.That(ExecuteSettled(session,Buy(session,"equipment",10),transition).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(ExecuteSettled(session,Buy(session,"vit",10),transition).Status,Is.EqualTo(CommandStatus.Applied));
            var before=Encode(session);
            var command=new RefundResetUpgradesCommand("refund",session.ReadView().Revision,state.Run.RunId);
            Assert.That(session.Execute(command).Reason,Is.EqualTo("LiveBuildPolicyRequired"));
            Assert.Throws<System.IO.IOException>(()=>session.ExecutePersisted(command,_=>throw new System.IO.IOException(),balance,transition));
            Assert.That(Encode(session),Is.EqualTo(before));
            Assert.That(session.ExecutePersisted(command,_=>{},balance,transition).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.Execute(command,transition).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            var result=session.CaptureAtSafePoint();
            Assert.That(result.Account.ResetUpgrades,Is.Empty);
            Assert.That(result.Account.ResetPoints,Is.EqualTo(initial.Account.ResetPoints));
            Assert.That(result.Account.Rewards.Balance,Is.EqualTo(20));
            Assert.That(result.Account.Rewards.CrystalsSpent,Is.EqualTo(10));
            Assert.That(result.Run.RunId,Is.EqualTo(initial.Run.RunId));
            Assert.That(result.Run.PurchasedStats,Is.EqualTo(initial.Run.PurchasedStats));
            Assert.That(result.Combat.Actors[0].MaxHp,Is.EqualTo(combat.Actors[0].MaxHp));
            Assert.That(result.Combat.Actors[0].Hp,Is.EqualTo(combat.Actors[0].Hp));
        }
        [Test] public void AdvertisementRefundRequiresVerifiedSuccessAndPaysOnce()
        {
            var session=new GameSession(State(50),content);
            Assert.That(ExecuteSettled(session,Buy(session,"exp")).Status,Is.EqualTo(CommandStatus.Applied));
            AdvertisementAttempt Start()
            {
                var s=session.CaptureAtSafePoint();
                var ad=new StartAdvertisementCommand(Guid.NewGuid().ToString("N"),s.Revision,s.Account.ProfileId,s.Run.RunId,
                    s.Run.RunId,s.Account.Advertisements.AttemptSequence,RefundResetUpgradesCommand.AdPlacement);
                Assert.That(session.Execute(ad).Status,Is.EqualTo(CommandStatus.Applied));
                return session.ReadAdvertisements().Attempt;
            }
            CommandResult Resolve(AdvertisementAttempt attempt,AdvertisementOutcome outcome) =>
                session.Execute(new AdvertisementCommand(Guid.NewGuid().ToString("N"),session.ReadView().Revision,
                    attempt.Id,AdvertisementAction.Resolve,outcome));
            var attempt=Start();
            Assert.That(session.ReadResetScreen().RefundAdPending,Is.True);
            Assert.That(ExecuteSettled(session,Buy(session,"exp")).Reason,Is.EqualTo("AdPending"));
            Assert.That(session.Execute(new RefundResetUpgradesCommand("blocked",session.ReadView().Revision,attempt.RunId)).Reason,Is.EqualTo("AdPending"));
            Assert.That(Resolve(attempt,AdvertisementOutcome.Cancelled).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.CaptureAtSafePoint().Account.ResetPoints,Is.EqualTo(GameNumber.FromInt64(40)));
            attempt=Start();
            session=new GameSession(new UnityJsonSaveCodec().Decode(Encode(session),content,versions),content);
            Assert.That(Resolve(attempt,AdvertisementOutcome.VerifiedSuccess).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(Resolve(attempt,AdvertisementOutcome.VerifiedSuccess).Reason,Is.EqualTo("AdAlreadyResolved"));
            var result=session.CaptureAtSafePoint().Account;
            Assert.That(result.ResetUpgrades,Is.Empty);
            Assert.That(result.ResetPoints,Is.EqualTo(GameNumber.FromInt64(50)));
            Assert.That(result.Rewards.Balance,Is.EqualTo(30));
            Assert.That(session.ReadResetScreen().RefundAdPending,Is.False);
        }
        [Test] public void RecoveryUpgradeFollowsTheFourStatMultipliers()
        {
            var ids=new GameSession(State(),content).ReadResetScreen().Upgrades.Select(row=>row.Definition.Id).ToList();
            Assert.That(ids.Skip(ids.IndexOf("str")).Take(5),Is.EqualTo(new[]{"str","vit","agi","dex","regen"}));
        }
        [Test] public void SequentialRoundedPricesPartialTenAndMaxUseOwnedBalanceOnly()
        {
            var state=State(150);var d=ResetRules.Find("exp");
            Assert.That(R103TestQuotes.Total(d,0,4),Is.EqualTo(GameNumber.FromInt64(150)),"10+20+40+80");
            Assert.That(R103TestQuotes.Quote(state.Account,d,10).Count,Is.EqualTo(4));
            Assert.That(R103TestQuotes.Quote(state.Account,d,0).Count,Is.EqualTo(4));
            var s=new GameSession(state,content);Assert.That(ExecuteSettled(s,Buy(s,"exp",10)).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(s.CaptureAtSafePoint().Account.ResetPoints,Is.EqualTo(GameNumber.Zero));
            Assert.That(ExecuteSettled(s,Buy(s,"exp")).Reason,Is.EqualTo("InsufficientResetPoints"));
            state=State(0);Set(state.Run,"HighestResetDepth",70);s=new GameSession(state,content);
            Assert.That(s.ReadResetScreen().Reward.CompareTo(GameNumber.Zero),Is.GreaterThan(0));
            Assert.That(ExecuteSettled(s,Buy(s,"exp")).Status,Is.EqualTo(CommandStatus.Rejected));
        }
        [Test] public void AllGatesArePermanentAndCollectionUnlockDoesNotGrantLevel()
        {
            var a=new AccountState("new");
            Assert.That(ResetRules.All.Where(d=>ResetRules.Accessible(a,d)).Select(d=>d.Id),Is.EqualTo(new[]{"exp","item-stats"}));
            Set(a,"CompletedRunCount",1L);Assert.That(ResetRules.Accessible(a,ResetRules.Find("exp")),Is.True);
            Set(a,"HeroWasDowned",true);
            foreach (string id in new[] { "powers", "regen" })
                Assert.That(ResetRules.Accessible(a, ResetRules.Find(id)), Is.False, id);
            a.DefeatedBosses.Add(new ContentId("location-01.boss"));
            foreach (string id in new[] { "powers", "regen" })
                Assert.That(ResetRules.Accessible(a, ResetRules.Find(id)), Is.True, id);
            for(int i=2;i<=4;i++)a.DefeatedBosses.Add(new ContentId("location-0"+i+".boss"));
            foreach(string id in new[]{"str","vit","agi","dex","choices","compression","overkill","amp.str","amp.vit","amp.agi","amp.dex"})Assert.That(ResetRules.Accessible(a,ResetRules.Find(id)),Is.True,id);
            Assert.That(ResetRules.Accessible(a,ResetRules.Find("limit")),Is.False);a.ResetUpgrades[new ContentId("overkill")]=1;
            Assert.That(ResetRules.Accessible(a,ResetRules.Find("limit")),Is.True);
            a.CollectionCounters[new ContentId("E1")]=100;a.CollectionClaims[new ContentId("E1")]=3;a.Rewards.CollectionTiers=3;a.Rewards.PaidCollections=3;a.Rewards.Balance=30;
            Assert.That(ResetRules.Accessible(a,ResetRules.Find("equipment")),Is.True);Assert.That(ResetRules.Level(a,"equipment"),Is.Zero);
        }
        [Test] public void DuplicateStaleWrongRunInvalidAndLockedCommandsCannotSpend()
        {
            var s=new GameSession(State(),content);var cmd=Buy(s,"exp",1,op:"repeat");
            Assert.That(s.Execute(cmd).Status,Is.EqualTo(CommandStatus.Applied));var bytes=Encode(s);
            Assert.That(s.Execute(cmd).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            Assert.That(ExecuteSettled(s,Buy(s,"exp",1,0)).Reason,Is.EqualTo("StaleResetUpgrade"));
            Assert.That(ExecuteSettled(s,Buy(s,"exp",7)).Reason,Is.EqualTo("InvalidResetBatch"));
            Assert.That(ExecuteSettled(s,Buy(s,"unknown")).Reason,Is.EqualTo("UnknownResetUpgrade"));
            var wrong=new PurchaseResetUpgradeCommand("wrong",s.ReadView().Revision,"old-run","exp",1,1);
            Assert.That(s.Execute(wrong).Reason,Is.EqualTo("StaleResetUpgrade"));Assert.That(Encode(s),Is.EqualTo(bytes));
            var state=State();state.Account.DefeatedBosses.Clear();s=new GameSession(state,content);bytes=Encode(s);
            Assert.That(ExecuteSettled(s,Buy(s,"str")).Reason,Is.EqualTo("ResetUpgradeLocked"));Assert.That(Encode(s),Is.EqualTo(bytes));
        }
        [TestCase("choices",4)] [TestCase("compression",9)] [TestCase("equipment",40)] [TestCase("overkill",299)] [TestCase("limit",98)]
        public void MaxHonorsCapsAndLargeCurrency(string id,int cap)
        {
            var state=State();Set(state.Account,"ResetPoints",GameNumber.Create(1,1000));state.Account.ResetUpgrades[new ContentId("overkill")]=1;
            var s=new GameSession(state,content);Assert.That(ExecuteSettled(s,Buy(s,id,0)).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(ResetRules.Level(s.CaptureAtSafePoint().Account,id),Is.EqualTo(cap));
            Assert.That(ExecuteSettled(s,Buy(s,id)).Reason,Is.EqualTo("ResetUpgradeMax"));
        }
        [Test] public void HugeMaxIsBoundedByPriceAndDoesNotLoopPerLevel()
        {
            var a=State().Account;Set(a,"ResetPoints",GameNumber.Create(1,100000));var d=ResetRules.Find("exp");
            var watch=System.Diagnostics.Stopwatch.StartNew();var q=R103TestQuotes.Quote(a,d,0);watch.Stop();
            Assert.That(q.Count,Is.GreaterThan(300000));Assert.That(q.Cost.CompareTo(a.ResetPoints),Is.LessThanOrEqualTo(0));
            Assert.That(R103TestQuotes.Total(d,0,q.Count+1).CompareTo(a.ResetPoints),Is.GreaterThan(0));
            Assert.That(watch.Elapsed.TotalSeconds,Is.LessThan(10));
        }
        [Test] public void LinearRpAppliesAfterAdditionsAndAmplifierHasZeroOneEdges()
        {
            var state=State();var p=PrimaryStatProgression.Id(PrimaryStatKind.Strength);
            state.Account.ResetUpgrades[new ContentId("str")]=2;state.Account.ResetUpgrades[new ContentId("amp.str")]=30;
            Assert.That(ResetRules.Growth(0,PrimaryStatKind.Strength,state.Account),Is.EqualTo(GameNumber.Zero));
            Assert.That(ResetRules.Growth(1,PrimaryStatKind.Strength,state.Account),Is.EqualTo(GameNumber.One));
            state.Run.PurchasedStats[p]=100;var stats=PrimaryStatProgression.Resolve(state.Run,balance,state.Account);
            Assert.That(stats.Strength.ToBoundedDouble(),Is.EqualTo(1+100*Math.Pow(100,.5*(1-Math.Pow(.98,30)))).Within(1e-9));
            Assert.That(new CatalogHeroStatSnapshotProvider(content,balance).ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Strength,state.Account),Is.EqualTo(stats.Strength.Multiply(GameNumber.FromInt64(3))));
            Assert.That(ResetRules.AmplifierExponent(int.MaxValue),Is.LessThanOrEqualTo(.5));
        }
        [Test] public void LiveStatPurchasePreservesHpFractionAndRequiresTransition()
        {
            var state=State();state.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Vitality)]=10;
            var combat=new CatalogEncounterFactory(content,balance,0,1).Prepare(state).Combat;
            combat.Actors[0].Hp=combat.Actors[0].MaxHp.Divide(GameNumber.FromInt64(2));
            state=new GameState(state.Account,state.Run,combat,versions,state.Random,state.Offline);var s=new GameSession(state,content);
            Assert.That(ExecuteSettled(s,Buy(s,"vit")).Reason,Is.EqualTo("LiveBuildPolicyRequired"));
            var transition=new CombatBuildTransition(new CatalogHeroStatSnapshotProvider(content,balance),new RelativeCombatClockAdjustment(balance,0,1));
            Assert.That(ExecuteSettled(s,Buy(s,"vit"),transition).Status,Is.EqualTo(CommandStatus.Applied));
            var hero=s.CaptureAtSafePoint().Combat.Actors[0];Assert.That(hero.Hp,Is.EqualTo(hero.MaxHp.Divide(GameNumber.FromInt64(2))));
            Assert.That(hero.MaxHp.CompareTo(combat.Actors[0].MaxHp),Is.GreaterThan(0));
        }
        [Test] public void CodecPersistsPermanentEconomySnapshotsAndRepeatProtectionAcrossNewRun()
        {
            var s=new GameSession(State(),content);var command=Buy(s,"exp",10,op:"persistent");s.Execute(command);
            var state=s.CaptureAtSafePoint();state.Run.StageEncounterRequirements[content.StartingStageId]=10;Set(state.Run,"HighestResetDepth",50);s=new GameSession(state,content);
            var loaded=new GameSession(new UnityJsonSaveCodec().Decode(Encode(s),content,versions),content);
            Assert.That(loaded.ReadResetScreen().Context,Is.EqualTo(s.ReadResetScreen().Context));
            Assert.That(loaded.Execute(command).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            loaded.Execute(new StartNewRunCommand("next",loaded.ReadView().Revision,"next-run",77,DateTime.UtcNow));
            Assert.That(loaded.CaptureAtSafePoint().Account.ResetPoints,Is.EqualTo(state.Account.ResetPoints));
            Assert.That(loaded.CaptureAtSafePoint().Account.ResetUpgrades,Is.EqualTo(state.Account.ResetUpgrades));
            Assert.That(loaded.CaptureAtSafePoint().Run.StageEncounterRequirements,Is.Empty);Assert.That(loaded.ReadResetScreen().Reward,Is.EqualTo(GameNumber.Zero));
        }
        [Test] public void CompressionSnapshotsCurrentStageAndSamplesFinalSourcesWithoutRewardsForOmissions()
        {
            var state=State();var s=new GameSession(state,content);var factory=new CatalogEncounterFactory(content,balance,0,1);
            s.BeginEncounter(factory.Prepare(s.CaptureAtSafePoint()).Combat);ExecuteSettled(s,Buy(s,"compression",1));state=s.CaptureAtSafePoint();
            Assert.That(StageTraversal.Required(state.Run,content.Stages[content.StartingStageId],state.Account),Is.EqualTo(10));
            var next=content.Stages[content.Locations.Values.First().StageIds[1]];
            Assert.That(StageTraversal.Required(state.Run,next,state.Account),Is.EqualTo(9));
            Assert.That(StageTraversal.SourceIndex(next,3,0),Is.EqualTo(3));Assert.That(StageTraversal.SourceIndex(next,3,1),Is.EqualTo(6));Assert.That(StageTraversal.SourceIndex(next,3,2),Is.EqualTo(9));
            Assert.That(s.ReadHeroScreen(balance,1).Required,Is.EqualTo(10));
            var loaded=new UnityJsonSaveCodec().Decode(Encode(s),content,versions);Assert.That(loaded.Run.StageEncounterRequirements[content.StartingStageId],Is.EqualTo(10));
        }
        [Test] public void CombatRewardsAndOfflineRewardsUseNewExpFactorOnce()
        {
            var state=State();var encounter=content.Encounters[content.Stages[content.StartingStageId].EncounterIds[0]];var policy=new CatalogEncounterRewardPolicy(content,new ProceduralGearGenerator(content,balance));
            var before=policy.Resolve(encounter,state,new Pcg32(1,3)).ExpGranted;
            state.Account.ResetUpgrades[new ContentId("exp")]=2;
            Assert.That(policy.Resolve(encounter,state,new Pcg32(1,3)).ExpGranted,Is.EqualTo(before.Multiply(GameNumber.FromInt64(3))));
            var s=new GameSession(state,content);Assert.That(s.ReadHeroScreen(balance,1).ExpMultiplier,Is.EqualTo(GameNumber.FromInt64(3)));
        }
        [Test] public void RetentionAndOverkillTotalsMatchCapsWithoutFreeLevels()
        {
            var a=State().Account;Assert.That(ResetRules.Retention(a),Is.Zero);Assert.That(ResetRules.OverkillLimit(a),Is.Zero);
            a.ResetUpgrades[new ContentId("equipment")]=13;Assert.That(ResetRules.Retention(a),Is.EqualTo(.26).Within(1e-12));
            a.ResetUpgrades[new ContentId("equipment")]=40;Assert.That(ResetRules.Retention(a),Is.EqualTo(.8));
            a.ResetUpgrades[new ContentId("overkill")]=299;a.ResetUpgrades[new ContentId("limit")]=98;
            Assert.That(ResetRules.OverkillFraction(a),Is.EqualTo(.95));Assert.That(ResetRules.OverkillLimit(a),Is.EqualTo(99));
        }
    }
}
