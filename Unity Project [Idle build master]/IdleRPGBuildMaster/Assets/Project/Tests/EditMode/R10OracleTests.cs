using System;
using System.Numerics;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    public sealed class R10OracleTests
    {
        [TestCase("0", "-7", "0", 0)]
        [TestCase("1", "8", "125", -3)]
        [TestCase("-1", "8", "-125", -3)]
        [TestCase("1", "-8", "-125", -3)]
        [TestCase("-1", "-8", "125", -3)]
        [TestCase("1", "3", "3333333333333333333333333333333333", -34)]
        [TestCase("2", "3", "6666666666666666666666666666666667", -34)]
        [TestCase("5", "11", "4545454545454545454545454545454545", -34)]
        [TestCase("10000000000000000000000000000000005", "10", "1", 33)]
        [TestCase("10000000000000000000000000000000015", "10", "1000000000000000000000000000000002", 0)]
        [TestCase("-10000000000000000000000000000000015", "10", "-1000000000000000000000000000000002", 0)]
        [TestCase("99999999999999999999999999999999995", "10", "1", 34)]
        [TestCase("100000000000000000000000000000000049", "100", "1", 33)]
        [TestCase("100000000000000000000000000000000051", "100", "1000000000000000000000000000000001", 0)]
        public void HandCalculated(string n, string d, string coefficient, int exponent)
        {
            var actual = new R10RationalOracle(BigInteger.Parse(n), BigInteger.Parse(d)).Round34();
            Assert.That(actual.Coefficient, Is.EqualTo(BigInteger.Parse(coefficient)));
            Assert.That(actual.Exponent, Is.EqualTo(exponent));
        }
        [Test] public void ExactOperationsAndLimits()
        {
            var a = new R10RationalOracle(1, 3); var b = new R10RationalOracle(1, 6);
            Assert.That(a.Add(b).Round34().ToString(), Is.EqualTo("5e-1"));
            Assert.That(a.Multiply(b).Numerator, Is.EqualTo(BigInteger.One));
            Assert.That(a.Multiply(b).Denominator, Is.EqualTo(new BigInteger(18)));
            Assert.That(a.Divide(b).Round34().ToString(), Is.EqualTo("2e0"));
            Assert.That(new R10RationalOracle(-7, 3).Ceiling(), Is.EqualTo(new BigInteger(-2)));
            Assert.That(new R10RationalOracle(7, 3).Ceiling(), Is.EqualTo(new BigInteger(3)));
            Assert.Throws<DivideByZeroException>(() => new R10RationalOracle(1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => R10RationalOracle.Ten(4096));
            Assert.Throws<ArgumentOutOfRangeException>(() => new R10RationalOracle(BigInteger.Pow(10,4096),1));
        }
    }
}
