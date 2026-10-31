using System;
using System.Numerics;
using IBM.Domain;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    public sealed class R10NumberBaselineTests
    {
        internal static void Equal(R10RationalOracle.Rounded expected, GameNumber actual, string input)
        {
            Assert.That(actual.Coefficient, Is.EqualTo(expected.Coefficient), input + "; expected " + expected + "; actual " + actual);
            Assert.That(actual.Exponent, Is.EqualTo(expected.Exponent), input + "; exponent");
        }
        [TestCase("0", 1000)] [TestCase("1", 0)] [TestCase("-1", 0)] [TestCase("1", 1000)]
        [TestCase("1000", -3)] [TestCase("-1000", -3)]
        [TestCase("1234567890123456789012345678901234", 0)]
        [TestCase("10000000000000000000000000000000004", 0)]
        [TestCase("10000000000000000000000000000000005", 0)]
        [TestCase("10000000000000000000000000000000006", 0)]
        [TestCase("10000000000000000000000000000000015", 0)]
        [TestCase("-10000000000000000000000000000000015", 0)]
        [TestCase("99999999999999999999999999999999995", 0)]
        public void CreateVectors(string c, int e) => Equal(R10RationalOracle.Pair(BigInteger.Parse(c), e).Round34(),
            GameNumber.Create(BigInteger.Parse(c), e), c + "e" + e);

        [TestCase(70, 1)] [TestCase(70, -1)] [TestCase(71, 1)] [TestCase(71, -1)]
        public void AlignmentBoundary(int gap, int sign) => Equal(
            R10RationalOracle.Pair(1, gap).Add(R10RationalOracle.Pair(sign, 0)).Round34(),
            GameNumber.Create(1, gap).Add(GameNumber.FromInt64(sign)), "gap=" + gap + ", sign=" + sign);

        [Test] public void CancellationAndAdjacentComparison()
        {
            var c = BigInteger.Parse("1000000000000000000000000000000001");
            var a = GameNumber.Create(c, 40); var b = GameNumber.Create(c-1, 40);
            Equal(R10RationalOracle.Pair(1, 40).Round34(), a.Subtract(b), "close cancellation");
            Assert.That(a.CompareTo(b), Is.GreaterThan(0));
            Assert.That(a.Negate().CompareTo(b.Negate()), Is.LessThan(0));
            Assert.That(a.Subtract(a), Is.EqualTo(GameNumber.Zero));
            Assert.That(GameNumber.Create(1,40).Add(GameNumber.One).Subtract(GameNumber.Create(1,40)), Is.EqualTo(GameNumber.Zero));
        }
        [TestCase(1, 8)] [TestCase(-1, 8)] [TestCase(1, -8)] [TestCase(1, 3)] [TestCase(2, 3)] [TestCase(10, 7)]
        public void DivisionVectors(int n, int d) => Equal(new R10RationalOracle(n,d).Round34(),
            GameNumber.FromInt64(n).Divide(GameNumber.FromInt64(d)), n + "/" + d);

        [Test] public void HugeProductsRatiosAndExplicitFaults()
        {
            Equal(R10RationalOracle.Pair(1,1000).Multiply(R10RationalOracle.Pair(1,1000)).Round34(),
                GameNumber.Create(1,1000).Multiply(GameNumber.Create(1,1000)), "huge product");
            Assert.That(GameNumber.Create(1,1000).Divide(GameNumber.Create(1,1000)), Is.EqualTo(GameNumber.One));
            Assert.That(GameNumber.Create(1,long.MinValue).Exponent, Is.EqualTo(long.MinValue));
            Assert.That(GameNumber.Create(1,long.MinValue).Multiply(GameNumber.Zero), Is.EqualTo(GameNumber.Zero));
            Assert.That(GameNumber.Create(1,long.MaxValue-1).CompareTo(GameNumber.Create(1,long.MinValue)), Is.GreaterThan(0));
            Assert.Throws<DivideByZeroException>(()=>GameNumber.One.Divide(GameNumber.Zero));
            Assert.Throws<OverflowException>(()=>GameNumber.Create(1,long.MinValue).Multiply(GameNumber.Create(1,-1)));
            Assert.Throws<OverflowException>(()=>GameNumber.Create(1,1000).ToBoundedDouble());
        }
    }
}
