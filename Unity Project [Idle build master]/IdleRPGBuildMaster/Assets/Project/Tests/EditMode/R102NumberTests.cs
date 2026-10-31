using System;
using System.Globalization;
using System.Numerics;
using IBM.Domain;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    public sealed class R102NumberTests
    {
        [TestCase(0,1,2)] [TestCase(1,1,2)] [TestCase(0,1,4)] [TestCase(0,3,4)]
        [TestCase(1,1,4)] [TestCase(1,3,4)]
        public void DivideMidpointsAndBothSides(int lastDigit,int remainder,int denominator)
        {
            var q=BigInteger.Pow(10,33)+lastDigit;
            var numerator=q*denominator+remainder;
            foreach(int sign in new[]{1,-1})
                R10NumberBaselineTests.Equal(new R10RationalOracle(sign*numerator,denominator).Round34(),
                    GameNumber.Create(sign*numerator,0).Divide(GameNumber.FromInt64(denominator)),
                    sign*numerator+"/"+denominator);
        }
        [TestCase(-1000,1000)] [TestCase(1000,-1000)] [TestCase(0,0)]
        public void DivisionWithDifferentScales(int a,int b)
        {
            var left=R10RationalOracle.Pair(5,a); var right=R10RationalOracle.Pair(11,b);
            R10NumberBaselineTests.Equal(left.Divide(right).Round34(),GameNumber.Create(5,a).Divide(GameNumber.Create(11,b)),"5e"+a+"/11e"+b);
        }
        [TestCase(1)] [TestCase(-1)]
        public void ExtremeCanonicalResultsAndTrueFaults(int sign)
        {
            var top=GameNumber.Create(sign,long.MaxValue); var bottom=GameNumber.Create(sign,long.MinValue);
            Assert.That(top.Order,Is.EqualTo(long.MaxValue));
            Assert.That(top.Divide(top),Is.EqualTo(GameNumber.One));
            Assert.That(bottom.Divide(bottom),Is.EqualTo(GameNumber.One));
            Assert.That(top.Multiply(GameNumber.Zero),Is.EqualTo(GameNumber.Zero));
            Assert.That(bottom.Multiply(GameNumber.Zero),Is.EqualTo(GameNumber.Zero));
            Assert.That(top.Add(bottom),Is.EqualTo(top));
            Assert.That(top.Subtract(top),Is.EqualTo(GameNumber.Zero));
            Assert.That(top.CompareTo(bottom)*sign,Is.GreaterThan(0));
            var neighbor=GameNumber.Create(sign*BigInteger.Parse("1000000000000000000000000000000001"),long.MaxValue-33);
            Assert.That(neighbor.CompareTo(top)*sign,Is.GreaterThan(0));
            Assert.That(neighbor.Subtract(top),Is.EqualTo(GameNumber.Create(sign,long.MaxValue-33)));
            Assert.That(GameNumber.Create(sign*2,long.MinValue).Multiply(GameNumber.Create(5,-1)),Is.EqualTo(bottom));
            Assert.That(GameNumber.Create(sign,long.MaxValue-1).Divide(GameNumber.Create(2,-2)),Is.EqualTo(GameNumber.Create(sign*5,long.MaxValue)));
            Assert.Throws<OverflowException>(()=>top.Multiply(GameNumber.FromInt64(10)));
            Assert.Throws<OverflowException>(()=>bottom.Divide(GameNumber.FromInt64(10)));
            Assert.Throws<OverflowException>(()=>top.Divide(GameNumber.Create(1,long.MinValue)));
            Assert.Throws<OverflowException>(()=>GameNumber.Create(sign*11,long.MaxValue));
        }
        [Test] public void RoundingCarryAtFinalOrderBoundary()
        {
            var c=BigInteger.Pow(10,35)-5;
            var value=GameNumber.Create(c,long.MaxValue-35);
            Assert.That(value,Is.EqualTo(GameNumber.Create(1,long.MaxValue)));
            Assert.Throws<OverflowException>(()=>GameNumber.Create(c,long.MaxValue-34));
        }
        [Test] public void CrossProductComparisonUsesExactUnroundedValues()
        {
            var c=BigInteger.Parse("4545454545454545454545454545454545");
            Assert.That(GameNumber.FromInt64(5).CompareRatioTo(GameNumber.FromInt64(11),GameNumber.Create(c,-34)),Is.GreaterThan(0));
            Assert.That(GameNumber.FromInt64(5).CompareRatioTo(GameNumber.FromInt64(11),GameNumber.Create(c+1,-34)),Is.LessThan(0));
            Assert.That(GameNumber.Create(1,long.MaxValue).CompareRatioTo(GameNumber.Create(1,long.MinValue),GameNumber.One),Is.GreaterThan(0));
            Assert.That(GameNumber.Create(1,long.MinValue).CompareRatioTo(GameNumber.Create(1,long.MaxValue),GameNumber.One),Is.LessThan(0));
            Assert.That(GameNumber.FromInt64(-5).CompareRatioTo(GameNumber.FromInt64(11),GameNumber.Create(-c,-34)),Is.LessThan(0));
            Assert.Throws<ArgumentOutOfRangeException>(()=>GameNumber.One.CompareRatioTo(GameNumber.Zero,GameNumber.One));
        }
        [TestCase("0","0")] [TestCase("1","1000")] [TestCase("-1","-1000")]
        [TestCase("1","9223372036854775807")] [TestCase("1","-9223372036854775808")]
        public void CanonicalTextRoundTrips(string c,string e)
        {
            var value=GameNumber.ParseCanonical(c,e);
            Assert.That(value.Coefficient.ToString(CultureInfo.InvariantCulture),Is.EqualTo(c));
            Assert.That(value.Exponent.ToString(CultureInfo.InvariantCulture),Is.EqualTo(e));
        }
        [TestCase("01","0")] [TestCase("+1","0")] [TestCase("-0","0")]
        [TestCase("0","1")] [TestCase("10","0")] [TestCase("1","00")]
        [TestCase("1","+0")] [TestCase("1","-0")] [TestCase("1","9223372036854775808")]
        [TestCase("1.0","0")] [TestCase(" 1","0")] [TestCase("1 ","0")]
        [TestCase("١","0")] [TestCase("1e1","0")] [TestCase(null,"0")]
        [TestCase("1",null)] [TestCase("","0")]
        public void CanonicalTextRejectsNoncanonicalOrInvalid(string c,string e) =>
            Assert.Throws<FormatException>(()=>GameNumber.ParseCanonical(c,e));

        [Test] public void InputLimitIsSeparateFromArithmeticRounding()
        {
            Assert.Throws<FormatException>(()=>GameNumber.Parse(new string('1',GameNumber.MaxInputDigits+1),"0"));
            Assert.Throws<FormatException>(()=>GameNumber.Parse("1",new string('1',20)));
            Assert.Throws<FormatException>(()=>GameNumber.ParseCanonical(new string('1',35),"0"));
            Assert.That(GameNumber.Parse(new string('1',GameNumber.MaxInputDigits),"0").Coefficient.ToString().Length,Is.EqualTo(34));
            Assert.That(GameNumber.Parse("+1000","-3"),Is.EqualTo(GameNumber.One));
            Assert.That(GameNumber.Create(BigInteger.Pow(10,200),0),Is.EqualTo(GameNumber.Create(1,200)));
            Assert.Throws<OverflowException>(()=>GameNumber.Create(1,-1000).ToBoundedDouble());
        }
    }
}
