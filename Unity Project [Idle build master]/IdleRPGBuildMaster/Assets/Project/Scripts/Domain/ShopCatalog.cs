using System;
using System.Collections.Generic;
using System.Globalization;
namespace IBM.Domain
{
    // Prices stay Int64 end to end; only stat effects use the existing GameNumber.
    public sealed class ShopCatalog
    {
        public static readonly IReadOnlyList<string> Products=Array.AsReadOnly(new[]{"str","vit","agi","dex","offline","carry"});
        public static readonly ShopCatalog Baseline=new ShopCatalog("r13.1",new long[]{50,100,200,400,800},
            new long[]{10,20,30,100,200},new long[]{200,2000},new[]{3,4,6,8,10,12},3,2);
        readonly long[] stats,offline,carry;readonly int[] hours;
        public string Version {get;}
        public string Signature {get;}
        public int FactorNumerator {get;} public int FactorDenominator {get;}
        public ShopCatalog(string version,long[] stats,long[] offline,long[] carry,int[] hours,int numerator,int denominator)
        {
            if(string.IsNullOrWhiteSpace(version)||stats==null||stats.Length!=5||offline==null||offline.Length!=5||carry==null||carry.Length!=2||hours==null||hours.Length!=6||numerator<=0||denominator<=0)
                throw new ArgumentException("Invalid shop catalog.");
            foreach(var prices in new[]{stats,offline,carry})foreach(long p in prices)if(p<=0)throw new ArgumentException("Shop prices must be positive Int64.");
            for(int i=0;i<hours.Length;i++)if(hours[i]<=0||(i>0&&hours[i]<=hours[i-1]))throw new ArgumentException("Invalid offline caps.");
            Version=version;this.stats=(long[])stats.Clone();this.offline=(long[])offline.Clone();this.carry=(long[])carry.Clone();this.hours=(int[])hours.Clone();
            FactorNumerator=numerator;FactorDenominator=denominator;
            Signature=version+"|"+string.Join(",",stats)+"|"+string.Join(",",offline)+"|"+string.Join(",",carry)+"|"+string.Join(",",hours)+"|"+numerator+"/"+denominator;
        }
        public int Cap(string id)=>id=="carry"?2:5;
        public long Price(string id,int level)=> (id=="carry"?carry:id=="offline"?offline:stats)[level];
        public int OfflineSeconds(int level)=>checked(hours[level]*3600);
        public GameNumber StatFactor(int level){var factor=GameNumber.FromInt64(FactorNumerator).Divide(GameNumber.FromInt64(FactorDenominator));var result=GameNumber.One;for(int i=0;i<level;i++)result=result.Multiply(factor);return result;}
        public string Effect(string id,int n)=>id=="offline"?hours[n].ToString(CultureInfo.InvariantCulture):id=="carry"?n.ToString(CultureInfo.InvariantCulture):StatFactor(n).ToBoundedDouble().ToString("0.#####",CultureInfo.InvariantCulture);
    }
}
