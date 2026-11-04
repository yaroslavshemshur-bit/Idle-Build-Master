using System;
using System.Globalization;
using System.Numerics;
using IBM.Domain;
using IBM.Presentation.UI;
using NUnit.Framework;
namespace IBM.Tests.EditMode
{
    public sealed class R105FormattingTests
    {
        [TestCase("0",0,"0")][TestCase("999",0,"999")][TestCase("1000",0,"1K")]
        [TestCase("999995",0,"1M")][TestCase("999995",3,"1B")][TestCase("999995",6,"1T")]
        [TestCase("999995",9,"1e15")][TestCase("99995",40,"1e45")]
        [TestCase("1",-3,"1e-3")][TestCase("-1",-3,"-1e-3")]
        [TestCase("12345",1000,"1.2e1004")][TestCase("12345",-1000,"1.2e-996")]
        [TestCase("123445",-2,"1.2K")][TestCase("1235",0,"1.2K")]
        public void CompactExactVectors(string c,long e,string expected)
        {
            var value=GameNumber.Create(BigInteger.Parse(c),e);
            Assert.That(UiNumber.Format(value,NumberProfile.Compact,"en"),Is.EqualTo(expected));
            Assert.That(UiNumber.Format(value,NumberProfile.Compact,"ru"),Is.EqualTo(expected.Replace('.',',')));
        }
        [TestCase("999950",0,"1M")][TestCase("125",-2,"1.2")][TestCase("135",-2,"1.4")]
        [TestCase("12345",1000,"1.2e1004")][TestCase("999",0,"999")]
        public void ParticipantVectors(string c,long e,string expected)=>Assert.That(UiNumber.Format(GameNumber.Create(BigInteger.Parse(c),e),NumberProfile.Participant,"en"),Is.EqualTo(expected));
        [TestCase(long.MaxValue)][TestCase(long.MinValue)]
        public void ExponentExtremesRemainBounded(long e)
        {var n=GameNumber.Create(1,e);Assert.That(UiNumber.Format(n,NumberProfile.Compact,"en"),Is.EqualTo("1e"+e.ToString(CultureInfo.InvariantCulture)));}
        [Test] public void LanguageIsExplicitAndDetailPreservesCoefficient()
        {
            var old=CultureInfo.CurrentCulture;
            try{CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("fr-FR");var n=GameNumber.Create(BigInteger.Parse("1234567890123456789012345678901234"),1000);
                Assert.That(UiNumber.Format(n,NumberProfile.Detail,"ru"),Is.EqualTo("1,234567890123456789012345678901234e1033"));
                Assert.That(UiNumber.Format(GameNumber.Create(12345,-1),NumberProfile.Compact,"en"),Is.EqualTo("1.2K"));
                Assert.That(UiNumber.Range(GameNumber.FromInt64(1000),GameNumber.FromInt64(2000),NumberProfile.Compact,"en"),Is.EqualTo("1K–2K"));
                Assert.That(UiNumber.Percent(.125,"ru"),Is.EqualTo("12,5%"));Assert.That(UiNumber.Multiplier(GameNumber.Create(15,-1),"ru"),Is.EqualTo("×1,5"));
                Assert.That(UiNumber.Multiplier(GameNumber.Create(102,-2),"en"),Is.EqualTo("+2%"));
                Assert.That(UiNumber.Multiplier(GameNumber.Create(98,-2),"de"),Is.EqualTo("−2%"));
                Assert.That(UiNumber.Exact(long.MaxValue,"ru"),Is.EqualTo("9223372036854775807"));
            }finally{CultureInfo.CurrentCulture=old;}
        }
    }
}
