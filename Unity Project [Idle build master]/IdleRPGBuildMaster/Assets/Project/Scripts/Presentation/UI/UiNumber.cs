using System.Globalization;
using IBM.Domain;
namespace IBM.Presentation.UI
{
    public static class UiNumber
    {
        public static string Format(GameNumber n)=>Format(n,2);
        public static string Format(GameNumber n,int decimalPlaces)
        {
            if(n.IsZero)return "0";
            string pattern=decimalPlaces<=0?"0":"0."+new string('#',decimalPlaces);
            long group=n.Order/3;
            if(n.Order<3&&n.Order>=-3)return n.ToBoundedDouble().ToString(pattern,CultureInfo.InvariantCulture);
            if(group>=1&&group<=4)return n.Divide(GameNumber.Create(1,group*3)).ToBoundedDouble().ToString(pattern,CultureInfo.InvariantCulture)+new[]{"","K","M","B","T"}[group];
            return n.Divide(GameNumber.Create(1,n.Order)).ToBoundedDouble().ToString(pattern,CultureInfo.InvariantCulture)+"e"+n.Order;
        }
        public static float Ratio(GameNumber a,GameNumber b) { if(b.IsZero||a.CompareTo(GameNumber.Zero)<=0)return 0;var r=GameNumber.Min(GameNumber.One,a.Divide(b));return r.Order < -20?0:(float)r.ToBoundedDouble(); }
    }
}
