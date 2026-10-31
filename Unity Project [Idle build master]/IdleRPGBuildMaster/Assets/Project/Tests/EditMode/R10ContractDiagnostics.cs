using System;
using System.Numerics;
using IBM.Application;
using IBM.Domain;
using IBM.Presentation.UI;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    // Assertions express R09, never the known wrong answer. Run explicitly by fixture name.
    [Explicit("R10.3 Reset and R10.5 UI contract discrepancies; see R10_Implementation_Baseline.md")]
    [Category("R10ContractDiagnostics")]
    public sealed class R10ContractDiagnostics
    {
        [Test] public void ResetTotalMustSumIndividualCeil()
        {
            Assert.That(ResetRules.Total(ResetRules.Find("exp"),0,5),Is.EqualTo(GameNumber.FromInt64(133)),"10+15+23+34+51");
        }
        [TestCase(132,4)] [TestCase(133,5)]
        public void ResetMaxMustRespectCeilTotal(long balance,int count)
        {
            var a=new AccountState("r10-reset"); R10Fixture.Set(a,"ResetPoints",GameNumber.FromInt64(balance));
            var quote=ResetRules.Quote(a,ResetRules.Find("exp"),0);
            Assert.That(quote.Count,Is.EqualTo(count),"balance="+balance);
            Assert.That(quote.Cost,Is.EqualTo(GameNumber.FromInt64(count==4?82:133)));
        }
        [TestCase("999950",0,1,"1M")]
        [TestCase("99995",40,2,"1e45")]
        [TestCase("1",-3,2,"1e-3")]
        public void UiMustRenormalizeAndKeepTinyNonzero(string coefficient,int exponent,int decimals,string expected) =>
            Assert.That(UiNumber.Format(GameNumber.Create(BigInteger.Parse(coefficient),exponent),decimals),Is.EqualTo(expected));
    }
}
