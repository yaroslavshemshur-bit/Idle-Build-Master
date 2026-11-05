using System;
using System.Numerics;
using System.Reflection;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using IBM.Presentation.UI;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    public sealed class R103ProductionPriceTests
    {
        [TestCase(1,1)] [TestCase(2,1)] [TestCase(16,1)]
        [TestCase(1,10)] [TestCase(2,10)] [TestCase(16,10)]
        [TestCase(1,1000)] [TestCase(2,1000)] [TestCase(16,1000)]
        public void StatMaxEstimateIsOnlyAStartingPointForExactSearch(int power,int count)
        {
            var b=new BalanceCatalog("r103-search",new[]{
                new System.Collections.Generic.KeyValuePair<ContentId,BalanceValue>(new ContentId("primary.upgrade.cost.scale.strength"),new BalanceValue(BalanceValueKind.Integer,GameNumber.One)),
                new System.Collections.Generic.KeyValuePair<ContentId,BalanceValue>(new ContentId("primary.upgrade.cost.power"),new BalanceValue(BalanceValueKind.Integer,GameNumber.FromInt64(power)))});
            foreach(long owned in new[]{0L,1234567890123456L,long.MaxValue-count})
            {
                var budget=StatPurchaseQuote.TotalCost(PrimaryStatKind.Strength,owned,count,b);
                var job=new StatMaxCalculation(PrimaryStatKind.Strength,owned,budget,b);
                for(int step=0;step<200&&!job.IsComplete;step++)job.Advance(1);
                Assert.That(job.IsComplete,Is.True);
                Assert.That(job.Count,Is.EqualTo(count));
                if(count<long.MaxValue-owned)
                    Assert.That(StatPurchaseQuote.TotalCost(PrimaryStatKind.Strength,owned,count+1,b).CompareTo(budget),Is.Positive);
            }
        }
        [Test]
        public void UnfinishedCalculationsNeverExposeZeroAsAPrice()
        {
            var total=ResetRules.BeginTotal(ResetRules.Find("exp"),0,1000);
            Assert.Throws<InvalidOperationException>(()=>{var ignored=total.Cost;});
            total.Advance(0);Assert.That(total.PriceEvaluations,Is.Zero);
            Assert.That(ResetRules.BeginTotal(ResetRules.Find("exp"),0,0).Cost,Is.EqualTo(GameNumber.Zero));
            var quote=new ResetQuoteCalculation(ResetRules.Find("exp"),0,0,GameNumber.Create(1,1000));
            Assert.Throws<InvalidOperationException>(()=>{var ignored=quote.Result;});
        }
        [TestCase(1)] [TestCase(2)] [TestCase(16)]
        public void PrimaryLargeScaleAndCountHaveOneCanonicalRounding(int power)
        {
            var scale=GameNumber.Create(BigInteger.Parse("1234567890123456789012345678901234"),1000);
            var b=new BalanceCatalog("r103-polynomial",new[]{
                new System.Collections.Generic.KeyValuePair<ContentId,BalanceValue>(new ContentId("primary.upgrade.cost.scale.strength"),new BalanceValue(BalanceValueKind.Integer,scale)),
                new System.Collections.Generic.KeyValuePair<ContentId,BalanceValue>(new ContentId("primary.upgrade.cost.power"),new BalanceValue(BalanceValueKind.Integer,GameNumber.FromInt64(power)))});
            const long owned=long.MaxValue-10;
            BigInteger sum=0;
            for(int i=1;i<=10;i++)
            {
                var exact=R10RationalOracle.Pair(scale.Coefficient*BigInteger.Pow(new BigInteger(owned)+i,power),1000);
                var single=PrimaryStatProgression.Cost(PrimaryStatKind.Strength,owned+i,b);
                R10NumberBaselineTests.Equal(exact.Round34(),single,"canonical single price");
                Assert.That(StatPurchaseQuote.TotalCost(PrimaryStatKind.Strength,owned+i-1,1,b),Is.EqualTo(single));
                sum+=BigInteger.Pow(new BigInteger(owned)+i,power);
            }
            R10NumberBaselineTests.Equal(R10RationalOracle.Pair(scale.Coefficient*sum,1000).Round34(),
                StatPurchaseQuote.TotalCost(PrimaryStatKind.Strength,owned,10,b),"canonical package price");
        }
        [TestCaseSource(typeof(R103ResetAlgorithmTests),nameof(R103ResetAlgorithmTests.Vectors))]
        public void ProductionPackagesAreExactAndResumable(string id,int level,int count)
        {
            var d=ResetRules.Find(id);var job=ResetRules.BeginTotal(d,level,count);
            int slices=0;
            while(!job.IsComplete&&slices++<10000)
            {
                long before=job.PriceEvaluations;job.Advance(8);
                Assert.That(job.PriceEvaluations-before,Is.LessThanOrEqualTo(8));
            }
            Assert.That(job.IsComplete,Is.True);
            Assert.That(job.PriceEvaluations,Is.LessThanOrEqualTo(256),"Current authored vectors should use the certified fast path.");
            var probe=new R103ResetSumProbe(d);Assert.That(probe.Total(level,count,out var reference),Is.True);
            Assert.That(job.Cost,Is.EqualTo(reference));
            if(count<=1000&&ResetRules.Price(d,level+count-1).Order<4096)
            {
                BigInteger sum=0;
                for(int i=0;i<count;i++) {var price=ResetRules.Price(d,level+i);sum+=price.Coefficient*BigInteger.Pow(10,(int)price.Exponent);}
                R10NumberBaselineTests.Equal(new R10RationalOracle(sum,1).Round34(),job.Cost,"single rounding of exact integer price sum");
            }
        }
        static ResetUpgradeDefinition Custom(GameNumber price,GameNumber ratio)=>
            (ResetUpgradeDefinition)Activator.CreateInstance(typeof(ResetUpgradeDefinition),BindingFlags.Instance|BindingFlags.NonPublic,null,
                new object[]{"exp",price,ratio,"reset",int.MaxValue},null);
        [Test]
        public void ExactColumnsKeepStickyDigitAboveHalfway()
        {
            var d=Custom(GameNumber.One,GameNumber.Create(5,33));
            var job=ResetRules.BeginTotal(d,0,3);var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var series=typeof(ResetTotalCalculation).GetField("series",flags).GetValue(job);
            var type=typeof(ResetTotalCalculation).GetNestedType("ExactColumns",BindingFlags.NonPublic);
            typeof(ResetTotalCalculation).GetField("exact",flags).SetValue(job,
                Activator.CreateInstance(type,flags,null,new[]{series,(object)0,3},null));
            while(!job.IsComplete)job.Advance(1);
            var exact=new R10RationalOracle(25*BigInteger.Pow(10,66)+5*BigInteger.Pow(10,33)+1,1);
            R10NumberBaselineTests.Equal(exact.Round34(),job.Cost,"halfway plus tiny positive digit");
        }
        [Test]
        public void SlowGrowthContinuesPastFastProbeWithoutRefusal()
        {
            var d=Custom(GameNumber.Create(1,20),GameNumber.Create(1000000001,-9));
            var job=ResetRules.BeginTotal(d,0,512);job.Advance(256);
            Assert.That(job.IsComplete,Is.False);
            BigInteger sum=0;
            for(int i=0;i<512;i++){var p=ResetRules.Price(d,i);sum+=p.Coefficient*BigInteger.Pow(10,(int)p.Exponent);}
            for(int slice=0;slice<10000&&!job.IsComplete;slice++)job.Advance(1);
            Assert.That(job.IsComplete,Is.True);
            R10NumberBaselineTests.Equal(new R10RationalOracle(sum,1).Round34(),job.Cost,"slow rational growth");
        }
        [TestCase("exp",0,40)] [TestCase("powers",0,40)] [TestCase("str",100,40)]
        public void ExactColumnFallbackMatchesIndependentIntegerSum(string id,int level,int count)
        {
            var d=ResetRules.Find(id);var job=ResetRules.BeginTotal(d,level,count);
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var series=typeof(ResetTotalCalculation).GetField("series",flags).GetValue(job);
            var type=typeof(ResetTotalCalculation).GetNestedType("ExactColumns",BindingFlags.NonPublic);
            var exact=Activator.CreateInstance(type,flags,null,new[]{series,(object)level,count},null);
            typeof(ResetTotalCalculation).GetField("exact",flags).SetValue(job,exact);
            BigInteger sum=0;
            for(int i=0;i<count;i++){var p=ResetRules.Price(d,level+i);sum+=p.Coefficient*BigInteger.Pow(10,(int)p.Exponent);}
            for(int slice=0;slice<100000&&!job.IsComplete;slice++)job.Advance(1);
            Assert.That(job.IsComplete,Is.True);Assert.That(job.UsesExactColumns,Is.True);
            R10NumberBaselineTests.Equal(new R10RationalOracle(sum,1).Round34(),job.Cost,"exact columns");
        }
        [Test]
        public void ApproximatePreviewCannotAuthorizeTheWrongMax()
        {
            var b=R10Fixture.Balance();var content=R10Fixture.Content(b);
            var state=R10Fixture.State(content,GameNumber.Zero);
            R10Fixture.Set(state.Account,"CompletedRunCount",1L);R10Fixture.Set(state.Account,"ResetPoints",GameNumber.FromInt64(309));
            var s=new GameSession(state,content);var codec=new UnityJsonSaveCodec();var before=codec.Encode(s.CaptureAtSafePoint(),content);
            var preview=s.ReadResetScreen();var panel=ResetScreenProjection.Build(preview);
            Assert.That(panel.Upgrades[0].Quotes[2].Price,Does.Not.StartWith("~"));
            Assert.That(s.HasPendingResetPurchase,Is.False);CollectionAssert.AreEqual(before,codec.Encode(s.CaptureAtSafePoint(),content));
            var command=new PurchaseResetUpgradeCommand("r103-precise",s.ReadView().Revision,state.Run.RunId,"exp",0,0);
            var result=s.Execute(command,purchaseBalance:b);
            if(result.Status==CommandStatus.Pending)
            {
                Assert.That(ResetScreenProjection.Build(s.ReadResetScreen()).Upgrades[0].Quotes[2].Price,Is.EqualTo("..."));
                CollectionAssert.AreEqual(before,codec.Encode(s.CaptureAtSafePoint(),content));
            }
            result=R103TestQuotes.Settle(s,result,b);
            Assert.That(result.Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(ResetRules.Level(s.CaptureAtSafePoint().Account,"exp"),Is.EqualTo(4));
            Assert.That(s.CaptureAtSafePoint().Account.ResetPoints,Is.EqualTo(GameNumber.FromInt64(159)));
        }
        [Test]
        public void ClickBudgetSurvivesIncomeRevisionChangesAndDuplicateClicks()
        {
            var b=R10Fixture.Balance();var content=R10Fixture.Content(b);var state=R10Fixture.State(content,GameNumber.Zero);
            R10Fixture.Set(state.Account,"CompletedRunCount",1L);R10Fixture.Set(state.Account,"ResetPoints",GameNumber.FromInt64(310));
            var s=new GameSession(state,content);var c=new PurchaseResetUpgradeCommand("r103-budget",s.ReadView().Revision,state.Run.RunId,"exp",0,0);
            Assert.That(s.Execute(c,purchaseBalance:b).Status,Is.EqualTo(CommandStatus.Pending));
            Assert.That(s.Execute(c,purchaseBalance:b).Status,Is.EqualTo(CommandStatus.Pending));
            var current=(GameState)typeof(GameSession).GetField("_state",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(s);
            R10Fixture.Set(current.Account,"ResetPoints",GameNumber.FromInt64(1310));
            for(int i=0;i<1025;i++)s.Execute(new SetAutoPushCommand("r103-during-"+i,s.ReadView().Revision,(i&1)==0));
            var result=R103TestQuotes.Settle(s,new CommandResult(CommandStatus.Pending,s.ReadView().Revision,""),b);
            Assert.That(result.Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(ResetRules.Level(s.CaptureAtSafePoint().Account,"exp"),Is.EqualTo(5));
            Assert.That(s.CaptureAtSafePoint().Account.ResetPoints,Is.EqualTo(GameNumber.FromInt64(1000)));
            Assert.That(s.Execute(c,purchaseBalance:b).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
        }
        [Test]
        public void PendingCalculationIsNotSavedAsAnAlreadyGrantedPurchase()
        {
            var b=R10Fixture.Balance();var content=R10Fixture.Content(b);var state=R10Fixture.State(content,GameNumber.Zero);
            R10Fixture.Set(state.Account,"CompletedRunCount",1L);R10Fixture.Set(state.Account,"ResetPoints",GameNumber.FromInt64(310));
            var s=new GameSession(state,content);var codec=new UnityJsonSaveCodec();var before=codec.Encode(s.CaptureAtSafePoint(),content);
            var c=new PurchaseResetUpgradeCommand("r103-uncommitted",s.ReadView().Revision,state.Run.RunId,"exp",0,0);
            Assert.That(s.Execute(c,purchaseBalance:b).Status,Is.EqualTo(CommandStatus.Pending));
            CollectionAssert.AreEqual(before,codec.Encode(s.CaptureAtSafePoint(),content));
            var loaded=new GameSession(codec.Decode(before,content,R10Fixture.Versions),content);
            Assert.That(loaded.HasPendingResetPurchase,Is.False);
            Assert.That(R103TestQuotes.Settle(loaded,loaded.Execute(c,purchaseBalance:b),b).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(ResetRules.Level(loaded.CaptureAtSafePoint().Account,"exp"),Is.EqualTo(5));
        }
    }
}
