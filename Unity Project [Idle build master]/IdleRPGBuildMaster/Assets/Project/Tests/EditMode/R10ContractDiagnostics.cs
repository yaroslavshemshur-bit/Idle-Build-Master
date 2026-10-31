using System;
using System.Numerics;
using IBM.Application;
using IBM.Domain;
using IBM.Presentation.UI;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    // Assertions express R09, never the known wrong answer. Run explicitly by fixture name.
    [Explicit("R10.1 known contract discrepancies; see R10_Implementation_Baseline.md")]
    [Category("R10ContractDiagnostics")]
    public sealed class R10ContractDiagnostics
    {
        [TestCase(5,11)] [TestCase(-5,11)]
        public void DivideMustRoundOnlyOnce(int numerator,int denominator) => R10NumberBaselineTests.Equal(
            new R10RationalOracle(numerator,denominator).Round34(),
            GameNumber.FromInt64(numerator).Divide(GameNumber.FromInt64(denominator)),numerator+"/"+denominator);

        [Test] public void UpperOrderIsRepresentable()
        {
            var actual=GameNumber.Create(1,long.MaxValue);
            Assert.That(actual.Coefficient,Is.EqualTo(BigInteger.One));
            Assert.That(actual.Exponent,Is.EqualTo(long.MaxValue)); Assert.That(actual.Order,Is.EqualTo(long.MaxValue));
        }
        [Test] public void NormalizationCanReachUpperOrder()
        {
            var actual=GameNumber.Create(10,long.MaxValue-1);
            Assert.That(actual.Coefficient,Is.EqualTo(BigInteger.One)); Assert.That(actual.Exponent,Is.EqualTo(long.MaxValue));
        }
        [Test] public void DivideIdentityAtMinimumExponent()
        {
            var input=GameNumber.Create(1,long.MinValue);
            Assert.That(input.Divide(GameNumber.One),Is.EqualTo(input));
        }
        [Test] public void MultiplyIntermediateUnderflowHasRepresentableResult()
        {
            var actual=GameNumber.Create(2,long.MinValue).Multiply(GameNumber.Create(5,-1));
            Assert.That(actual.Coefficient,Is.EqualTo(BigInteger.One)); Assert.That(actual.Exponent,Is.EqualTo(long.MinValue));
        }
        [TestCase(1000)] [TestCase(-1000)]
        public void HitChanceMustClampBeforeConversion(int exponent)
        {
            var b=R10Fixture.Balance();
            var expected=b.Require(new ContentId(exponent>0?"combat.hit.max":"combat.hit.min"),BalanceValueKind.Number).Number.ToBoundedDouble();
            Assert.That(CombatMath.HitChance(R10Fixture.Stats(GameNumber.Create(1,exponent),GameNumber.One),
                R10Fixture.Stats(GameNumber.One,GameNumber.One),b),Is.EqualTo(expected));
        }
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
        [Test] public void BlockPreviewMustAllowTinyBoundedFraction()
        {
            var b=R10Fixture.Balance(); var content=R10Fixture.Content(b);
            var policy=new CatalogAttackModifierPolicy(content,new RunState("r10-block",content.StartingStageId));
            // 1 - reference/(10^1000+reference) rounds to 1 in double, without an exception.
            Assert.That(policy.PreviewReduction(GameNumber.Create(1,1000),b),Is.EqualTo(1d));
        }
        [Test] public void CurrentDtoMustRejectNoncanonicalCoefficientWithoutMigration()
        {
            var content=R10Fixture.Content(R10Fixture.Balance());
            var dto=GameSnapshotDto.FromState(R10Fixture.State(content,GameNumber.One),content.MechanicalHash);
            dto.exp=new NumberDto { coefficient="10000000000000000000000000000000001", exponent="0" };
            Assert.That(()=>dto.ToState(content,R10Fixture.Versions),Throws.Exception,
                "35 significant digits in current DTO need explicit bounded legacy handling, not silent rounding");
        }
        [Test] public void SmallDivisionGridFindsMinimalDiscrepancyReproducibly()
        {
            // Exhaustive denominator-first order, 55 pairs, no random generator and no unbounded search.
            for(int d=2;d<=11;d++) for(int n=1;n<d;n++)
                R10NumberBaselineTests.Equal(new R10RationalOracle(n,d).Round34(),
                    GameNumber.FromInt64(n).Divide(GameNumber.FromInt64(d)),n+"/"+d);
        }
        [TestCase("999950",0,1,"1M")]
        [TestCase("99995",40,2,"1e45")]
        [TestCase("1",-3,2,"1e-3")]
        public void UiMustRenormalizeAndKeepTinyNonzero(string coefficient,int exponent,int decimals,string expected) =>
            Assert.That(UiNumber.Format(GameNumber.Create(BigInteger.Parse(coefficient),exponent),decimals),Is.EqualTo(expected));
    }
}
