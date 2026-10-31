using System;
using System.Globalization;
using System.Numerics;

namespace IBM.Tests.EditMode
{
    // Test-only exact fractions. No GameNumber, floating point or production rounding.
    internal sealed class R10RationalOracle
    {
        internal const int Limit = 4096;
        internal readonly BigInteger Numerator, Denominator;
        internal R10RationalOracle(BigInteger numerator, BigInteger denominator)
        {
            if (denominator.IsZero) throw new DivideByZeroException();
            Check(numerator); Check(denominator);
            if (denominator.Sign < 0) { numerator = -numerator; denominator = -denominator; }
            var gcd = BigInteger.GreatestCommonDivisor(numerator, denominator);
            Numerator = numerator / gcd; Denominator = denominator / gcd;
        }
        static void Check(BigInteger n)
        {
            if (BigInteger.Abs(n).ToString(CultureInfo.InvariantCulture).Length > Limit)
                throw new ArgumentOutOfRangeException(nameof(n), "Oracle resource limit");
        }
        internal static BigInteger Ten(int exponent)
        {
            if (exponent < 0 || exponent >= Limit) throw new ArgumentOutOfRangeException(nameof(exponent));
            return BigInteger.Pow(10, exponent);
        }
        internal static R10RationalOracle Pair(BigInteger coefficient, int exponent) => exponent >= 0
            ? new R10RationalOracle(coefficient * Ten(exponent), 1)
            : new R10RationalOracle(coefficient, Ten(checked(-exponent)));
        internal R10RationalOracle Add(R10RationalOracle b) => new R10RationalOracle(
            Numerator * b.Denominator + b.Numerator * Denominator, Denominator * b.Denominator);
        internal R10RationalOracle Multiply(R10RationalOracle b) => new R10RationalOracle(
            Numerator * b.Numerator, Denominator * b.Denominator);
        internal R10RationalOracle Divide(R10RationalOracle b) => new R10RationalOracle(
            Numerator * b.Denominator, Denominator * b.Numerator);
        internal BigInteger Ceiling()
        {
            var q = BigInteger.DivRem(Numerator, Denominator, out var remainder);
            return remainder.Sign > 0 ? q + 1 : q;
        }
        internal readonly struct Rounded
        {
            internal readonly BigInteger Coefficient;
            internal readonly long Exponent;
            internal Rounded(BigInteger c, long e) { Coefficient = c; Exponent = e; }
            public override string ToString() => Coefficient.ToString(CultureInfo.InvariantCulture) + "e" + Exponent;
        }
        internal Rounded Round34()
        {
            if (Numerator.IsZero) return new Rounded(0, 0);
            // Locate the decimal bin by exact comparisons, independently of Divide's digit scaling.
            BigInteger n = BigInteger.Abs(Numerator), d = Denominator;
            int order = 0;
            while (n < d) { n *= 10; order--; }
            while (n >= d * 10) { d *= 10; order++; }
            // n/d is in [1,10). Select the nearest point of the 34-digit lattice ONCE.
            n *= Ten(33);
            BigInteger lower = n / d;
            BigInteger distanceDown = n - lower * d;
            BigInteger distanceUp = (lower + 1) * d - n;
            BigInteger rounded = distanceDown < distanceUp ? lower : distanceDown > distanceUp ? lower + 1
                : lower.IsEven ? lower : lower + 1;
            long exponent = order - 33;
            while (rounded % 10 == 0) { rounded /= 10; exponent++; }
            return new Rounded(Numerator.Sign * rounded, exponent);
        }
    }
}
