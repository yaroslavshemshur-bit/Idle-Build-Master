using System;
using System.Numerics;
using IBM.Application;
using IBM.Domain;
using IBM.Presentation.UI;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    // Assertions express R09, never the known wrong answer. Run explicitly by fixture name.
    [Explicit("R10.5 UI contract discrepancies; see R10_Implementation_Baseline.md")]
    [Category("R10ContractDiagnostics")]
    public sealed class R10ContractDiagnostics
    {
        [TestCase("999950",0,1,"1M")]
        [TestCase("99995",40,2,"1e45")]
        [TestCase("1",-3,2,"1e-3")]
        public void UiMustRenormalizeAndKeepTinyNonzero(string coefficient,int exponent,int decimals,string expected) =>
            Assert.That(UiNumber.Format(GameNumber.Create(BigInteger.Parse(coefficient),exponent),decimals),Is.EqualTo(expected));
    }
}
