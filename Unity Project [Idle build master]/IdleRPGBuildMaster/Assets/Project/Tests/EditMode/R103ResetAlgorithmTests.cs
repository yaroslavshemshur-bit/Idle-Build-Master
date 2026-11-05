using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using NUnit.Framework;
using UnityEditor;

namespace IBM.Tests.EditMode
{
    // Research implementation only. No runtime consumer or authoring restrictions.
    internal sealed class R103ResetSumProbe
    {
        internal const int Tail = 256;
        readonly GameNumber basis;
        readonly bool fastGrowth;
        readonly GameNumber[] powers = new GameNumber[31];
        internal int PriceCalls, Multiplications;
        internal R103ResetSumProbe(ResetUpgradeDefinition d)
        {
            basis = d.BasePrice; powers[0] = d.Ratio;
            fastGrowth = d.Ratio.CompareTo(GameNumber.Create(15,-1)) >= 0;
            for (int i = 1; i < powers.Length; i++) powers[i] = powers[i - 1].Multiply(powers[i - 1]);
        }
        internal GameNumber Price(int level)
        {
            PriceCalls++;
            var value = GameNumber.One;
            for (int bit = 0; level != 0; bit++, level >>= 1)
                if ((level & 1) != 0) { value = value.Multiply(powers[bit]); Multiplications++; }
            Multiplications++;
            return ResetRules.RoundInteger(basis.Multiply(value), true);
        }
        internal bool Total(int level, int count, out GameNumber result)
        {
            if (count == 0) { result = GameNumber.Zero; return true; }
            int omitted = Math.Max(0, count - Tail);
            var low = new Bound(GameNumber.Zero); var high = low;
            result = GameNumber.Zero;
            for (int i = 0; i < count - omitted; i++)
            {
                var value = Price(checked(level + count - i - 1));
                low = low.Add(new Bound(value), false);
                high = high.Add(new Bound(value), true);
                if ((i+1)%32 == 0 || i+1 == count - omitted)
                {
                    int remaining = count-i-1;
                    var upper = remaining == 0 ? high : high.Add(new Bound(value).Multiply(8L*remaining,true),true);
                    result = low.Round34();
                    if (result == upper.Round34()) return true;
                }
            }
            // Positive input and level<=Int32.MaxValue: each rounded raw power lies
            // in [exact/2, exact*2]. Exact powers increase. Ceil adds <1, hence
            // every omitted Price <=8*first included Price, without monotonic-Pow assumptions.
            return false;
        }
        internal int Max(ResetUpgradeDefinition d, int level, GameNumber balance)
        {
            int low = 0, high = d.Cap - level;
            while (low < high)
            {
                int middle = low + (int)(((long)high - low + 1) / 2);
                var last = Price(checked(level + middle - 1));
                if (last.CompareTo(balance) > 0) { high = middle - 1; continue; }
                // For r>=1.5, sum exact raw <=3*last exact raw; each computed
                // raw <=2*exact, exact last <=2*computed last, and ceil adds <1.
                // Thus 16*last+count is a conservative bound (12 would suffice).
                var upper = fastGrowth
                    ? new Bound(last).Multiply(16,true).Add(new Bound(GameNumber.FromInt64(middle)),true).Round34()
                    : new Bound(last).Multiply(8L * middle, true).Round34();
                if (upper.CompareTo(balance) <= 0) { low = middle; continue; }
                if (!Total(level, middle, out var cost)) throw new InvalidOperationException("Research interval unresolved.");
                if (cost.CompareTo(balance) <= 0) low = middle; else high = middle - 1;
            }
            return low;
        }
        // Positive decimal directed arithmetic, 96 digits. No full-magnitude allocation.
        internal readonly struct Bound
        {
            const int Precision = 96;
            readonly BigInteger c;
            readonly long e;
            internal Bound(GameNumber n) { c = n.Coefficient; e = n.Exponent; }
            Bound(BigInteger coefficient, long exponent, bool up)
            {
                int remove = Math.Max(0, Digits(coefficient) - Precision);
                c = ShiftDown(coefficient, remove, up); e = checked(exponent + remove);
            }
            static int Digits(BigInteger n) => n.IsZero ? 1 : n.ToString(CultureInfo.InvariantCulture).Length;
            static BigInteger ShiftDown(BigInteger n, long shift, bool up)
            {
                if (n.IsZero) return n;
                if (shift > Digits(n)) return up ? BigInteger.One : BigInteger.Zero;
                if (shift <= 0) return n * BigInteger.Pow(10, checked((int)-shift));
                var q = BigInteger.DivRem(n, BigInteger.Pow(10, (int)shift), out var rem);
                return up && !rem.IsZero ? q + 1 : q;
            }
            internal Bound Add(Bound other, bool up)
            {
                if (c.IsZero) return other;
                if (other.c.IsZero) return this;
                long target = Math.Max(checked(e + Digits(c) - 1), checked(other.e + Digits(other.c) - 1)) - Precision + 1;
                return new Bound(ShiftDown(c, target - e, up) + ShiftDown(other.c, target - other.e, up), target, up);
            }
            internal Bound Multiply(long n, bool up) => new Bound(c * n, e, up);
            internal GameNumber Round34() => GameNumber.Create(c, e);
        }
    }

    public sealed class R103ResetAlgorithmTests
    {
        [Test]
        public void RecordRepresentativeMaxWork()
        {
            var rows = new List<string>();
            foreach (string id in new[] { "exp", "str", "powers", "amp.str" })
            foreach (int count in new[] { 1000000, int.MaxValue })
            {
                var d = Definition(id);
                var seed = new R103ResetSumProbe(d);
                Assert.That(seed.Total(0, count, out var balance), Is.True);
                for (int repeat = 0; repeat < 3; repeat++)
                {
                    long allocated = GC.GetAllocatedBytesForCurrentThread(); var watch = Stopwatch.StartNew();
                    var probe = new R103ResetSumProbe(d); int actual = probe.Max(d, 0, balance);
                    watch.Stop(); long bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
                    Assert.That(actual, Is.EqualTo(count));
                    rows.Add(string.Format(CultureInfo.InvariantCulture,
                        "{{\"id\":\"{0}\",\"count\":{1},\"repeat\":{2},\"milliseconds\":{3:F4},\"allocatedBytes\":{4},\"priceCalls\":{5},\"multiplications\":{6}}}",
                        id, count, repeat, watch.Elapsed.TotalMilliseconds, bytes, probe.PriceCalls, probe.Multiplications));
                }
            }
            string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath,
                "../../../Docs/UI/Verification/R10.3-ResetEditorBenchmark-Adaptive.json"));
            System.IO.File.WriteAllText(path,"{\"runtime\":\"Unity Editor " + UnityEngine.Application.unityVersion +
                "\",\"deviceEvidence\":false,\"allocationCaveat\":\"Mono counter returned zero; this is not proof of zero allocations\",\"algorithm\":\"research-only adaptive 32..256-price directed bounds with Max preclassification\",\"utc\":\"" +
                DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture) + "\",\"samples\":[" + string.Join(",",rows) + "]}");
        }
        static ResetUpgradeDefinition Definition(string id) => ResetTuning.Compile(
            AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Resources/ResetBalanceTuning.asset").Compile()).Find(id);

        [Test]
        public void SlowGrowthShowsWhyThisPrototypeIsNotAGeneralRuntimeReplacement()
        {
            var d = (ResetUpgradeDefinition)Activator.CreateInstance(typeof(ResetUpgradeDefinition),
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null,
                new object[]{"exp",GameNumber.Create(1,20),GameNumber.Create(1000000001,-9),"reset",int.MaxValue},null);
            var probe = new R103ResetSumProbe(d);
            Assert.That(probe.Total(0,1000000000,out _),Is.False,
                "This is an unresolved research result, never a production refusal or approximate price.");
            Assert.That(probe.PriceCalls,Is.EqualTo(256));
        }

        [Test]
        public void DeterministicAdditionalCurrentBalanceSamplesAreCertified()
        {
            uint seed=103;
            foreach (var authored in ResetRules.All)
            {
                var d=Definition(authored.Id); var probe=new R103ResetSumProbe(d);
                for(int sample=0;sample<8;sample++)
                {
                    seed=unchecked(seed*1664525+1013904223);
                    int count=1+(int)(seed%(uint)d.Cap);
                    seed=unchecked(seed*1664525+1013904223);
                    int level=(int)(seed%(uint)(d.Cap-count+1));
                    Assert.That(probe.Total(level,count,out var cost),Is.True,$"{d.Id}/{level}/{count}");
                    if(count>1)
                    {
                        Assert.That(probe.Total(level,count-1,out var less),Is.True);
                        Assert.That(cost.CompareTo(less),Is.Positive);
                    }
                }
            }
        }

        public static IEnumerable<TestCaseData> Vectors()
        {
            foreach (var d in ResetRules.All)
            {
                var seen = new HashSet<string>();
                foreach (int n in new[] { 1, 5, 10, 100, 1000, 1000000, d.Cap })
                {
                    int count = Math.Min(n, d.Cap);
                    if (seen.Add("0/" + count)) yield return new TestCaseData(d.Id, 0, count);
                }
                foreach (int n in new[] { 1, 10, 1000 })
                {
                    int count = Math.Min(n, d.Cap), level = d.Cap - count;
                    if (seen.Add(level + "/" + count)) yield return new TestCaseData(d.Id, level, count);
                }
            }
        }
        [TestCaseSource(nameof(Vectors))]
        public void AuthoredLargePackagesHaveCertifiedCost(string id, int level, int count)
        {
            var d = Definition(id); var probe = new R103ResetSumProbe(d);
            var watch = Stopwatch.StartNew(); long allocated = GC.GetAllocatedBytesForCurrentThread();
            bool certified = probe.Total(level, count, out var total);
            long bytes = GC.GetAllocatedBytesForCurrentThread() - allocated; watch.Stop();
            Assert.That(certified, Is.True, "Different interval endpoints; no quote is authorized by this research result.");
            Assert.That(total.Coefficient.Sign, Is.Positive);
            Assert.That(probe.PriceCalls, Is.LessThanOrEqualTo(256));
            Assert.That(probe.Price(level), Is.EqualTo(ResetRules.Price(d, level)), "Cached power ordering changed.");
            if (count <= 1000 && ResetRules.Price(d, level + count - 1).Order < 4096)
            {
                BigInteger exact = 0;
                for (int i = 0; i < count; i++)
                {
                    var p = ResetRules.Price(d, level + i);
                    Assert.That(p.Exponent, Is.GreaterThanOrEqualTo(0));
                    exact += p.Coefficient * BigInteger.Pow(10, (int)p.Exponent);
                }
                R10NumberBaselineTests.Equal(new R10RationalOracle(exact, 1).Round34(), total, "exact sum of canonical individual prices");
            }
            TestContext.WriteLine($"R103_PROBE id={id} level={level} count={count} ms={watch.Elapsed.TotalMilliseconds:F3} allocated={bytes} multiplications={probe.Multiplications}");
        }
        [TestCase("exp", 1000000)] [TestCase("str", 1000000)]
        [TestCase("powers", 1000000)] [TestCase("amp.str", 1000000)]
        [TestCase("exp", int.MaxValue)] [TestCase("str", int.MaxValue)]
        public void MaxUsesCertifiedCostsAndSatisfiesBoundary(string id, int count)
        {
            var d = Definition(id); var probe = new R103ResetSumProbe(d);
            Assert.That(probe.Total(0, count, out var balance), Is.True);
            var watch = Stopwatch.StartNew(); long allocated = GC.GetAllocatedBytesForCurrentThread();
            int actual = probe.Max(d, 0, balance);
            long bytes = GC.GetAllocatedBytesForCurrentThread() - allocated; watch.Stop();
            Assert.That(actual, Is.EqualTo(count));
            Assert.That(probe.Total(0, actual, out var cost), Is.True);
            Assert.That(cost.CompareTo(balance), Is.LessThanOrEqualTo(0));
            if (actual < d.Cap)
            {
                Assert.That(probe.Total(0, actual + 1, out var next), Is.True);
                Assert.That(next.CompareTo(balance), Is.Positive);
            }
            TestContext.WriteLine($"R103_MAX id={id} count={count} ms={watch.Elapsed.TotalMilliseconds:F3} allocated={bytes} priceCalls={probe.PriceCalls}");
        }
        [TestCase(13187, 4)] [TestCase(13188, 5)]
        public void D06HasExactCeilSumAndCorrectMax(int balance, int expected)
        {
            var d = Definition("equipment"); var probe = new R103ResetSumProbe(d);
            Assert.That(probe.Total(0, 5, out var total), Is.True);
            Assert.That(total, Is.EqualTo(GameNumber.FromInt64(13188)));
            Assert.That(probe.Max(d, 0, GameNumber.FromInt64(balance)), Is.EqualTo(expected));
        }
    }
}
