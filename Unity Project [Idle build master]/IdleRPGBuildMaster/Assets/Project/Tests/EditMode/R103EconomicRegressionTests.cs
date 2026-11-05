using System;
using IBM.Application;
using IBM.Domain;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    internal static class R103TestQuotes
    {
        internal static GameNumber Total(ResetUpgradeDefinition d,int level,int count)
        {
            var job=ResetRules.BeginTotal(d,level,count);
            for(int i=0;i<100000&&!job.IsComplete;i++)job.Advance(8);
            Assert.That(job.IsComplete,Is.True,"Test driver did not finish; not a production work limit.");
            return job.Cost;
        }
        internal static ResetPurchaseQuote Quote(AccountState a,ResetUpgradeDefinition d,int batch)
        {
            var job=ResetRules.BeginQuote(a,d,batch);
            for(int i=0;i<100000&&!job.IsComplete;i++)job.Advance(8);
            Assert.That(job.IsComplete,Is.True,"Test driver did not finish.");
            return job.Result;
        }
        internal static CommandResult Settle(GameSession s,CommandResult result,BalanceCatalog balance=null,
            IEquipmentTransitionPolicy equipment=null,IPrimaryStatTransitionPolicy primary=null,Action<GameState> persist=null)
        {
            for(int i=0;i<100000&&result.Status==CommandStatus.Pending;i++)
                result=s.AdvanceResetPurchaseCalculation(8,persist,balance,equipment,primary)??result;
            Assert.That(result.Status,Is.Not.EqualTo(CommandStatus.Pending),"Test driver did not finish.");
            return result;
        }
    }
    public sealed class R103EconomicRegressionTests
    {
        [Test] public void ResetTotalMustSumIndividualCeil()
        {
            Assert.That(R103TestQuotes.Total(ResetRules.Find("equipment"),0,5),Is.EqualTo(GameNumber.FromInt64(13188)),"1000+1500+2250+3375+5063");
        }
        [TestCase(13187,4)] [TestCase(13188,5)]
        public void ResetMaxMustRespectCeilTotal(long balance,int count)
        {
            var a=new AccountState("r10-reset"); R10Fixture.Set(a,"ResetPoints",GameNumber.FromInt64(balance));
            var quote=R103TestQuotes.Quote(a,ResetRules.Find("equipment"),0);
            Assert.That(quote.Count,Is.EqualTo(count),"balance="+balance);
            Assert.That(quote.Cost,Is.EqualTo(GameNumber.FromInt64(count==4?8125:13188)));
        }
    }
}
