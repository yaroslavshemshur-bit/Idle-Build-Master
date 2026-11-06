using System;
using System.Collections.Generic;
using IBM.Domain;
namespace IBM.Application
{
    // Immutable, session-local mechanical configuration. Production supplies the authored SO;
    // Baseline is explicit selected-design data for standalone simulations and existing fixtures.
    public sealed class ResetTuning
    {
        public IReadOnlyList<ResetUpgradeDefinition> Upgrades {get;}
        readonly Dictionary<string,GameNumber> effects;
        public string Hash {get;}
        public BalanceCatalog BalanceSource {get;}
        public GameNumber Number(string id)=>effects[id];
        public double Scalar(string id)=>Number(id).ToBoundedDouble();
        public ResetUpgradeDefinition Find(string id){foreach(var d in Upgrades)if(d.Id==id)return d;return null;}
        public static readonly ResetTuning Baseline=Compile(BaselineBalance());
        ResetTuning(IReadOnlyList<ResetUpgradeDefinition> rows,Dictionary<string,GameNumber> values,BalanceCatalog source)
        {Upgrades=rows;effects=values;Hash=source.MechanicalHash;BalanceSource=source;}
        public static string LegacyHash=>BaselineBalance(true).MechanicalHash;
        public static BalanceCatalog BaselineBalance(bool legacy=false)
        {
            var values=new List<KeyValuePair<ContentId,BalanceValue>>();
            foreach(var d in ResetRules.All)
            {
                if(d.Id=="item-stats")continue; // Shares EXP pricing; preserve existing tuning/save hashes.
                Add(values,"price."+d.Id,d.BasePrice);Add(values,"ratio."+d.Id,legacy&&d.Id=="equipment"?GameNumber.FromInt64(10):legacy&&d.Id=="exp"?GameNumber.Create(15,-1):d.Ratio);Add(values,"cap."+d.Id,GameNumber.FromInt64(legacy&&d.Id=="equipment"?94:d.Cap));
            }
            Add(values,"effect.exp",legacy?GameNumber.Create(15,-1):GameNumber.FromInt64(2));Add(values,"effect.regen",GameNumber.FromInt64(2));
            Add(values,legacy?"effect.retention.decay":"effect.retention.step",legacy?GameNumber.Create(9,-1):GameNumber.Create(2,-2));Add(values,"effect.overkill.decay",GameNumber.Create(99,-2));
            Add(values,"effect.overkill.cap",GameNumber.Create(95,-2));Add(values,"effect.amplifier.decay",GameNumber.Create(98,-2));
            Add(values,"effect.amplifier.cap",GameNumber.Create(5,-1));
            return new BalanceCatalog("reset-v1",values);
        }
        static void Add(List<KeyValuePair<ContentId,BalanceValue>> list,string key,GameNumber n)=>
            list.Add(new KeyValuePair<ContentId,BalanceValue>(new ContentId("reset."+key),new BalanceValue(BalanceValueKind.Number,n)));
        public static ResetTuning Compile(BalanceCatalog source)
        {
            var rows=new List<ResetUpgradeDefinition>();var values=new Dictionary<string,GameNumber>();
            foreach(var d in ResetRules.All)
            {
                string pricingId=d.Id=="item-stats"?"exp":d.Id;
                var price=source.Require(new ContentId("reset.price."+pricingId),BalanceValueKind.Number).Number;
                var ratio=source.Require(new ContentId("reset.ratio."+pricingId),BalanceValueKind.Number).Number;
                double cap=source.Require(new ContentId("reset.cap."+pricingId),BalanceValueKind.Number).Number.ToBoundedDouble();
                if(price.CompareTo(GameNumber.Zero)<=0||ratio.CompareTo(GameNumber.One)<=0||cap<0||cap>int.MaxValue||Math.Truncate(cap)!=cap)
                    throw new InvalidOperationException("Invalid reset price/ratio/cap: "+d.Id);
                rows.Add(new ResetUpgradeDefinition(d.Id,price,ratio,d.Gate,(int)cap));
            }
            foreach(string id in new[]{"effect.exp","effect.regen","effect.retention.step","effect.overkill.decay","effect.overkill.cap","effect.amplifier.decay","effect.amplifier.cap"})
            {
                var n=source.Require(new ContentId("reset."+id),BalanceValueKind.Number).Number;
                if(n.CompareTo(GameNumber.Zero)<0||id.EndsWith("decay",StringComparison.Ordinal)&&n.CompareTo(GameNumber.One)>=0||
                    id.EndsWith("cap",StringComparison.Ordinal)&&n.CompareTo(GameNumber.One)>0||
                    (id=="effect.exp"||id=="effect.regen")&&n.CompareTo(GameNumber.One)<0)
                    throw new InvalidOperationException("Invalid reset effect: "+id);
                values.Add(id,n);
            }
            return new ResetTuning(rows.AsReadOnly(),values,source);
        }
    }
}
