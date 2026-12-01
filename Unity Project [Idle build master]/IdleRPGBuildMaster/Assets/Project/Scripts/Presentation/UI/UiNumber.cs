using System;
using System.Globalization;
using System.Numerics;
using IBM.Domain;
namespace IBM.Presentation.UI
{
    public enum NumberProfile { Compact, Participant, Detail }
    public static class UiNumber
    {
        const int MinPlainOrder = -6;
        const int MaxPlainOrder = 14;

        public static CultureInfo Culture(string language)
        {
            switch (GameLocalization.Normalize(language))
            {
                case "ru": return CultureInfo.GetCultureInfo("ru-RU");
                case "es": return CultureInfo.GetCultureInfo("es-ES");
                case "pt-BR": return CultureInfo.GetCultureInfo("pt-BR");
                case "de": return CultureInfo.GetCultureInfo("de-DE");
                case "fr": return CultureInfo.GetCultureInfo("fr-FR");
                case "zh-Hans": return CultureInfo.GetCultureInfo("zh-CN");
                case "ja": return CultureInfo.GetCultureInfo("ja-JP");
                case "ko": return CultureInfo.GetCultureInfo("ko-KR");
                default: return CultureInfo.GetCultureInfo("en-US");
            }
        }
        public static string Format(GameNumber n)=>Format(n,NumberProfile.Compact,GameLocalization.Language);
        public static string Format(GameNumber n,int decimalPlaces)=>Compact(n,Math.Min(1,decimalPlaces),2,GameLocalization.Language);
        public static string Format(GameNumber n,NumberProfile profile,string language)
        {
            if(profile==NumberProfile.Detail)
            {
                if(n.IsZero)return "0";
                var coefficient=BigInteger.Abs(n.Coefficient);
                string digits=coefficient.ToString(CultureInfo.InvariantCulture);
                decimal order=(decimal)n.Exponent+digits.Length-1;
                string sign=n.Coefficient.Sign<0?"-":"";
                if(order>=MinPlainOrder && order<=MaxPlainOrder)
                    return sign+(n.Exponent<0
                        ? Fixed(coefficient,(int)-n.Exponent,language)
                        : digits+new string('0',(int)n.Exponent));
                return sign+Fixed(coefficient,digits.Length-1,language)+Exponent(order);
            }
            return Compact(n,1,2,language);
        }
        static string Separator(string language)=>Culture(language).NumberFormat.NumberDecimalSeparator;
        static string Exponent(decimal order)=>"e"+order.ToString("0",CultureInfo.InvariantCulture);
        static BigInteger Round(BigInteger c,decimal remove)
        {
            if(remove<=0)return c*BigInteger.Pow(10,checked((int)-remove));
            if(remove>c.ToString(CultureInfo.InvariantCulture).Length)return BigInteger.Zero;
            var divisor=BigInteger.Pow(10,(int)remove);var q=BigInteger.DivRem(c,divisor,out var r);
            if(r*2>divisor||(r*2==divisor&&!q.IsEven))q++;
            return q;
        }
        static string Fixed(BigInteger c,int places,string language)
        {
            string s=c.ToString(CultureInfo.InvariantCulture).PadLeft(places+1,'0');
            if(places==0)return s;
            s=s.Insert(s.Length-places,".").TrimEnd('0').TrimEnd('.');return s.Replace(".",Separator(language));
        }
        static string Compact(GameNumber n,int places,int significant,string language)
        {
            if(places<0||places>33)throw new ArgumentOutOfRangeException(nameof(places));
            if(n.IsZero)return "0";
            var c=BigInteger.Abs(n.Coefficient);decimal order=(decimal)n.Exponent+c.ToString(CultureInfo.InvariantCulture).Length-1;
            string sign=n.Coefficient.Sign<0?"-":"";
            if(order>=MinPlainOrder && order < -places)
            {
                int fractionalPlaces=Math.Max(places,significant-1-(int)order);
                return sign+Fixed(Round(c,-(decimal)n.Exponent-fractionalPlaces),fractionalPlaces,language);
            }
            if(order >= -places && order<=MaxPlainOrder)
            {
                int group=order<0?0:(int)(order/3);
                var rounded=Round(c,group*3-places-(decimal)n.Exponent);
                if(rounded>=BigInteger.Pow(10,places)*1000)
                    {group++;rounded=Round(c,group*3-places-(decimal)n.Exponent);}
                if(group<=4)return sign+Fixed(rounded,places,language)+new[]{"","K","M","B","T"}[group];
            }
            var mantissa=Round(c,order-significant+1-n.Exponent);
            if(mantissa>=BigInteger.Pow(10,significant)){mantissa/=10;order++;}
            return sign+Fixed(mantissa,significant-1,language)+Exponent(order);
        }
        public static string Range(GameNumber a,GameNumber b,NumberProfile profile,string language)=>Format(a,profile,language)+"–"+Format(b,profile,language);
        public static string StatPercent(GameNumber ratio) => Format(ratio.Multiply(GameNumber.FromInt64(100)), NumberProfile.Detail, GameLocalization.Language) + "%";
        public static string Percent(double ratio,string language)=> (Math.Max(0,Math.Min(1,ratio))*100).ToString("0.#",Culture(language))+"%";
        public static string Multiplier(GameNumber n,string language)
        {
            string rounded=Format(n,NumberProfile.Compact,language);
            if(n.CompareTo(GameNumber.One)!=0 && rounded=="1")
            {
                double delta=(n.ToBoundedDouble()-1)*100;
                if(Math.Abs(delta)>=.05)
                    return (delta>0?"+":"−")+Math.Abs(delta).ToString("0.#",Culture(language))+"%";
                return delta>0?"+<0.1%":"−<0.1%";
            }
            return "×"+rounded;
        }
        public static string Exact(long n,string language)=>n.ToString(Culture(language));
        public static float Ratio(GameNumber a,GameNumber b) { if(b.IsZero||a.CompareTo(GameNumber.Zero)<=0)return 0;var r=GameNumber.Min(GameNumber.One,a.Divide(b));return r.Order < -20?0:(float)r.ToBoundedDouble(); }
    }
}
