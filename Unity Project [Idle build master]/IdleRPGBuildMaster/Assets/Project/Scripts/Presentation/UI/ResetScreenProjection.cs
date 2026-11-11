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
    public interface IResetUpgradeRefundPort:IShopScreenPort
    {
        long CrystalBalance {get;}
        bool AdvertisementBusy {get;}
        bool RefundAdAvailable {get;}
        CommandResult RefundResetUpgrades(string runId);
        void StartResetRefundAdvertisement();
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
                    bool pending=data.PendingUpgradeId==d.Id;
                    quotes.Add(new ResetQuoteData(FormatUpgradeEffect(r, r.DisplayNext[i]),pending?"...":
                        UiNumber.Format(r.DisplayPrices[i])+
                        (r.PreviewCounts[i]>1?" (+"+r.PreviewCounts[i]+")":""),r.Accessible&&q.Count>0&&data.PendingUpgradeId==null&&!data.RefundAdPending,data.PendingUpgradeId!=null||data.RefundAdPending));
                }
                string icon=IconId(d.Id);
                rows.Add(new ResetUpgradeData(d.Id,"reset.upgrade."+d.Id+".name","reset.upgrade."+d.Id+".description",icon,r.Level,d.Cap,
                    FormatUpgradeEffect(r, r.DisplayCurrent),quotes,r.Accessible?null:"reset.gate."+d.Gate,r.Level==d.Cap));
            }
            return new ResetPanelData(UiNumber.Format(data.Balance),UiNumber.Format(data.Reward),rows,data.CanReset);
        }
        public static string Format(ResetEffectValue effect)
        {
            switch(effect.Kind)
            {
                case ResetEffectKind.Multiplier:return "×"+UiNumber.Format(effect.Value);
                case ResetEffectKind.Percent:return effect.Value.Multiply(GameNumber.FromInt64(100)).ToBoundedDouble().ToString("0.#",UiNumber.Culture(GameLocalization.Language))+"%";
                case ResetEffectKind.Exponent:return "a="+effect.Value.ToBoundedDouble().ToString("0.####",UiNumber.Culture(GameLocalization.Language));
                default:return UiNumber.Format(effect.Value);
            }
        }
        private static string FormatUpgradeEffect(ResetUpgradeSnapshot row, ResetEffectValue effect)
        {
            if (row.Current.Kind == ResetEffectKind.Exponent)
                return "×" + effect.Value.ToBoundedDouble().ToString("0.####", UiNumber.Culture(GameLocalization.Language));
            return Format(effect);
        }
        public static string Level(int level,int limit)=>limit==int.MaxValue?
            string.Format(GameLocalization.Text("r05.level"),level):string.Format(GameLocalization.Text("reset.level"),level,limit);
        static string IconId(string id)=>id.StartsWith("amp.",StringComparison.Ordinal)?id.Substring(4):
            id=="item-stats"?"equipment":id=="choices"||id=="powers"?"powers":id=="compression"?"stage":id;
        public static InformationContent Information(ResetScreenSnapshot snapshot,string id,int mode,ResetScreenCatalog catalog)
        {
            if(snapshot==null||mode<0||mode>2)return null;
            ResetUpgradeSnapshot row=null;
            foreach(var candidate in snapshot.Upgrades)if(candidate.Definition.Id==id){row=candidate;break;}
            if(row==null||!row.Accessible)return null;
            var d=row.Definition;bool maximum=row.Level==d.Cap;
            var q=row.Quotes[mode];bool affordable=q.Count>0;
            var content=new InformationContent(GameLocalization.Text("reset.upgrade."+id+".name"),
                GameLocalization.Text("reset.upgrade."+id+".description"),catalog?.IconFor(IconId(id)));
            content.Add(GameLocalization.Text("r05.level.label"),Level(row.Level,d.Cap));
            content.Add(GameLocalization.Text("r05.effect"),GameLocalization.Text("r05.short."+id));
            content.Add(GameLocalization.Text("r05.current"),FormatUpgradeEffect(row, row.DisplayCurrent));
            if(!maximum)
            {
                content.Add(GameLocalization.Text(affordable&&row.Accessible?"r05.after.level":"r05.preview.level"),Level(row.Level+row.PreviewCounts[mode],d.Cap));
                content.Add(GameLocalization.Text(affordable&&row.Accessible?"r05.after":"r05.preview"),FormatUpgradeEffect(row, row.DisplayNext[mode]));
                content.Add(GameLocalization.Text("r05.batch"),row.PreviewCounts[mode].ToString());
                content.Add(GameLocalization.Text("r05.price"),snapshot.PendingUpgradeId==id?"...":
                    UiNumber.Format(row.DisplayPrices[mode]));
            }
            content.Add(GameLocalization.Text("r05.balance"),UiNumber.Format(snapshot.Balance));
            content.Add(GameLocalization.Text("r05.status"),GameLocalization.Text(maximum?"r05.maximum":!row.Accessible?"r05.locked":affordable?"r05.available":"r05.insufficient"));
            if(d.Gate!="always")content.Add(GameLocalization.Text("r05.unlock"),GameLocalization.Text("reset.gate."+d.Gate));
            if(id.StartsWith("amp.",StringComparison.Ordinal))
            {
                content.Add(GameLocalization.Text("stat.purchase.power"),Format(row.Current));
                content.Add(GameLocalization.Text("r05.purchases"),row.StatPurchases.ToString());
                if(row.StatPurchases<=1)content.Description+="\n\n"+GameLocalization.Text("r05.amplifier.empty");
            }
            return content;
        }
    }
}
