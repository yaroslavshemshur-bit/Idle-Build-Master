using System.Globalization;
using IBM.Domain;
namespace IBM.Presentation.UI
{
    public static class UiNumber
    {
        public static string Format(GameNumber n)
        {
            if(n.IsZero)return "0";
            long group=n.Order/3;
            if(n.Order<3&&n.Order>=-3)return n.ToBoundedDouble().ToString("0.##",CultureInfo.InvariantCulture);
            if(group>=1&&group<=4)return n.Divide(GameNumber.Create(1,group*3)).ToBoundedDouble().ToString("0.##",CultureInfo.InvariantCulture)+new[]{"","K","M","B","T"}[group];
            return n.Divide(GameNumber.Create(1,n.Order)).ToBoundedDouble().ToString("0.##",CultureInfo.InvariantCulture)+"e"+n.Order;
        }
        public static float Ratio(GameNumber a,GameNumber b) { if(b.IsZero||a.CompareTo(GameNumber.Zero)<=0)return 0;var r=GameNumber.Min(GameNumber.One,a.Divide(b));return r.Order < -20?0:(float)r.ToBoundedDouble(); }
    }
}
