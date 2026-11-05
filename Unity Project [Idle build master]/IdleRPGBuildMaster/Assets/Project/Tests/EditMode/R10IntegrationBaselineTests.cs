using System;
using System.Collections.Generic;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
using UnityEditor;

namespace IBM.Tests.EditMode
{
    internal static class R10Fixture
    {
        internal static void TickSave(IBM.Presentation.GameRoot game, double now)
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(IBM.Presentation.GameRoot).GetMethod("TickAutosave", flags).Invoke(game, new object[] { now });
            typeof(IBM.Presentation.GameRoot).GetMethod("FinishAutosave", flags).Invoke(game, null);
        }

        internal static BalanceCatalog Balance() => AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>(
            "Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
        internal static ContentCatalog Content(BalanceCatalog balance) => AssetDatabase.LoadAssetAtPath<GameContentAsset>(
            "Assets/Project/Content/Authoring/GameContent.asset").Compile(
                new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),balance);
        internal static VersionStamp Versions => new VersionStamp(GameSnapshotDto.CurrentSchemaVersion,ResetRules.RulesVersion,GameNumber.NumericVersion,Pcg32.AlgorithmVersion,
            AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset").contentVersion);
        internal static void Set(object obj, string property, object value) => obj.GetType().GetProperty(property).SetValue(obj,value);
        internal static GameState State(ContentCatalog content, GameNumber exp)
        {
            var a = new AccountState("r10-synthetic"); a.DiscoveredStages.Add(content.StartingStageId);
            var run = new RunState("r10-run",content.StartingStageId); Set(run,"Exp",exp);
            return new GameState(a,run,new CombatState(),Versions,SessionRandomState.Create(101),new OfflineAccountingState());
        }
        internal static DerivedStats Stats(GameNumber accuracy, GameNumber evasion) => new DerivedStats(
            GameNumber.One,GameNumber.One,GameNumber.One,GameNumber.Zero,accuracy,evasion,GameNumber.Zero,1);
    }
    public sealed class R10IntegrationBaselineTests
    {
        [TestCase(-1)] [TestCase(0)] [TestCase(1)]
        public void PurchaseBoundaryAndTinyDebitReplay(int scenario)
        {
            var balance=R10Fixture.Balance(); var content=R10Fixture.Content(balance);
            var price=StatPurchaseQuote.TotalCost(PrimaryStatKind.Strength,0,1,balance);
            var initial=scenario<0?price.Subtract(GameNumber.One):scenario==0?price:GameNumber.Create(1,1000);
            var s=new GameSession(R10Fixture.State(content,initial),content);
            var command=new BuyStatUpgradeCommand("r10-buy",0,PrimaryStatKind.Strength);
            var result=s.Execute(command,purchaseBalance:balance);
            Assert.That(result.Status,Is.EqualTo(scenario<0?CommandStatus.Rejected:CommandStatus.Applied));
            var state=s.CaptureAtSafePoint(); var id=PrimaryStatProgression.Id(PrimaryStatKind.Strength);
            if(scenario<0) { Assert.That(state.Run.Exp,Is.EqualTo(initial)); Assert.That(state.Run.PurchasedStats.ContainsKey(id),Is.False); return; }
            Assert.That(state.Run.Exp,Is.EqualTo(scenario==0?GameNumber.Zero:initial));
            Assert.That(state.Run.PurchasedStats[id],Is.EqualTo(1));
            Assert.That(s.Execute(command,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            var codec=new UnityJsonSaveCodec(); var bytes=codec.Encode(state,content);
            var loaded=codec.Decode(bytes,content,R10Fixture.Versions);
            Assert.That(loaded.Run.Exp,Is.EqualTo(state.Run.Exp));
            Assert.That(loaded.Random.Combat.State,Is.EqualTo(state.Random.Combat.State));
            var restored=new GameSession(loaded,content);
            Assert.That(restored.Execute(command,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            Assert.That(restored.CaptureAtSafePoint().Run.PurchasedStats[id],Is.EqualTo(1));
        }
        [Test] public void StatTotalAndMaxAgainstExactSmallPowerSum()
        {
            var b=R10Fixture.Balance();
            int power=(int)b.Require(new ContentId("primary.upgrade.cost.power"),BalanceValueKind.Integer).Number.ToBoundedDouble();
            var scale=b.Require(new ContentId("primary.upgrade.cost.scale.strength"),BalanceValueKind.Integer).Number;
            var exact=R10RationalOracle.Pair(0,0);
            for(int n=8;n<=17;n++) exact=exact.Add(R10RationalOracle.Pair(System.Numerics.BigInteger.Pow(n,power),0));
            exact=exact.Multiply(R10RationalOracle.Pair(scale.Coefficient,checked((int)scale.Exponent)));
            var total=StatPurchaseQuote.TotalCost(PrimaryStatKind.Strength,7,10,b);
            R10NumberBaselineTests.Equal(exact.Round34(),total,"stat owned=7 count=10");
            Assert.That(StatPurchaseQuote.Affordable(PrimaryStatKind.Strength,7,total,b),Is.EqualTo(10));
            Assert.That(StatPurchaseQuote.Affordable(PrimaryStatKind.Strength,7,total.Subtract(GameNumber.One),b),Is.EqualTo(9));
        }
        [Test] public void ResetIndividualPricesHaveIndependentCeilVectors()
        {
            int[] expected={1000,1500,2250,3375,5063};
            var price=new R10RationalOracle(1000,1); var ratio=new R10RationalOracle(3,2);
            for(int i=0;i<expected.Length;i++)
            {
                Assert.That(price.Ceiling(),Is.EqualTo(new System.Numerics.BigInteger(expected[i])));
                Assert.That(ResetRules.Price(ResetRules.Find("equipment"),i),Is.EqualTo(GameNumber.FromInt64(expected[i])));
                price=price.Multiply(ratio);
            }
        }
        [Test] public void TinyDamageIsNotActualHpLost()
        {
            var hp=GameNumber.Create(1,1000);
            var result=CombatMath.ResolveDamage(GameNumber.One,GameNumber.Zero,hp,hp,R10Fixture.Balance());
            Assert.That(result.ResolvedDamage,Is.EqualTo(GameNumber.One));
            Assert.That(result.ActualHpLost,Is.EqualTo(GameNumber.Zero));
            Assert.That(result.FinalHp,Is.EqualTo(hp));
        }
        [TestCase(1000)] [TestCase(-1000)]
        public void RatioCanBeClampedBeforeDouble(int exponent)
        {
            var ratio=GameNumber.Create(1,exponent).Divide(GameNumber.One);
            var low=GameNumber.Create(1,-1); var high=GameNumber.Create(9,-1);
            var bounded=GameNumber.Max(low,GameNumber.Min(high,ratio));
            Assert.That(bounded,Is.EqualTo(exponent>0?high:low));
            Assert.That(bounded.ToBoundedDouble(),Is.EqualTo(exponent>0?0.9:0.1));
        }
    }
}
