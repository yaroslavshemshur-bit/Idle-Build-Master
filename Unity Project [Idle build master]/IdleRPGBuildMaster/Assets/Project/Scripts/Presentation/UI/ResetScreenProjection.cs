using System;
using System.Collections.Generic;
using System.Globalization;
using IBM.Application;
using IBM.Domain;
namespace IBM.Presentation.UI
{
    public interface IResetScreenPort
    {
        ResetScreenSnapshot ReadResetScreen();
        CommandResult PurchaseResetUpgrade(string runId,string id,int batch,int expectedLevel);
    }
    public static class ResetScreenProjection
    {
        public static ResetPanelData Build(ResetScreenSnapshot data)
        {
            var rows=new List<ResetUpgradeData>();
            foreach(var r in data.Upgrades)
            {
                var d=r.Definition;var quotes=new List<ResetQuoteData>();
                for(int i=0;i<3;i++)
                {
                    var q=r.Quotes[i];
                    quotes.Add(new ResetQuoteData(Format(r.Next[i]),UiNumber.Format(r.DisplayPrices[i])+(q.Count>1?" (+"+q.Count+")":""),r.Accessible&&q.Count>0));
                }
                string icon=d.Id.StartsWith("amp.",StringComparison.Ordinal)?d.Id.Substring(4):d.Id=="choices"||d.Id=="powers"?"powers":d.Id=="compression"?"stage":d.Id;
                rows.Add(new ResetUpgradeData(d.Id,"reset.upgrade."+d.Id+".name","reset.upgrade."+d.Id+".description",icon,r.Level,d.Cap,
                    Format(r.Current),quotes,r.Accessible?null:"reset.gate."+d.Gate,r.Level==d.Cap));
            }
            return new ResetPanelData(UiNumber.Format(data.Balance),UiNumber.Format(data.Reward),rows,data.CanReset);
        }
        public static string Format(ResetEffectValue effect)
        {
            switch(effect.Kind)
            {
                case ResetEffectKind.Multiplier:return "×"+UiNumber.Format(effect.Value);
                case ResetEffectKind.Percent:return effect.Value.Multiply(GameNumber.FromInt64(100)).ToBoundedDouble().ToString("0.##",CultureInfo.InvariantCulture)+"%";
                case ResetEffectKind.Exponent:return "a="+effect.Value.ToBoundedDouble().ToString("0.####",CultureInfo.InvariantCulture);
                default:return UiNumber.Format(effect.Value);
            }
        }
    }
}
