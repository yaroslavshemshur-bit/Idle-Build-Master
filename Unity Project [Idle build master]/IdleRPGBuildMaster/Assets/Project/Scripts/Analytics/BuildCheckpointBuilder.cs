using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using IBM.Application;
using IBM.Application.Telemetry;
using IBM.Domain;

namespace IBM.Analytics
{
    public sealed class EventDraft
    {
        public readonly string Name;public readonly Dictionary<string,object> Values;
        public EventDraft(string name,Dictionary<string,object> values){Name=name;Values=values;}
    }
    public sealed class BuildCheckpointBuilder
    {
        readonly ContentCatalog catalog;
        public BuildCheckpointBuilder(ContentCatalog catalog){this.catalog=catalog;}
        public static string List(IEnumerable<string> ids)
        {
            string value=string.Join("|",ids);if(value.Length==0)return "none";
            if(value.Length>100)throw new InvalidOperationException("ID list requires chunking");return value;
        }
        public List<EventDraft> Gear(TelemetryFrame frame,string build,ItemInstanceState item,string slot)
        {
            var result=new List<EventDraft>();
            string token=item==null?"none":AnalyticsManager.StableId(frame.Profile+"/item/"+item.InstanceId);
            var definition=item==null?null:catalog.Items[new ContentId(item.DefinitionId.Value)];
            result.Add(new EventDraft("build_gear",Parameters.Of("build_id",build,"slot",slot,"item_id",item?.DefinitionId.Value??"none","item_token",token,"item_level",item?.ItemLevel??0,"rarity",(int)(item?.Rarity??ItemRarity.None),"affix_ids",item==null?"none":List(item.AffixIds.Select(x=>x.Value)),"named_effect",definition==null?"none":List(definition.EffectIds.Select(x=>x.Value)),"affix_count",item?.AffixIds.Length??0)));
            if(item!=null&&item.AffixIds.Length>0)
            {
                var generator=new ProceduralGearGenerator(catalog,catalog.Balance);
                for(int i=0;i<item.AffixIds.Length;i++)
                    result.Add(new EventDraft("build_affix",Parameters.Of("build_id",build,"item_token",token,"affix_index",i,"affix_id",item.AffixIds[i].Value,"value",generator.ResolveAffix(item.AffixIds[i],item.ItemLevel).Amount)));
            }
            return result;
        }
        public List<EventDraft> Capture(TelemetryFrame frame,string build,string factor,string reason,string spent)
        {
            if(frame.Primary.Count!=4)throw new InvalidOperationException("Checkpoint needs permanent stat projection");
            var rows=new List<EventDraft>();var chunks=new List<string>();var chunk=new List<string>();int chars=0;
            foreach(var id in frame.Powers)
            {
                if(chunk.Count==20||chars+id.Length+(chunk.Count>0?1:0)>100){chunks.Add(List(chunk));chunk.Clear();chars=0;}
                chunk.Add(id);chars+=id.Length+(chunk.Count>1?1:0);
            }
            if(chunk.Count>0)chunks.Add(List(chunk));if(chunks.Count==0)chunks.Add("none");
            for(int i=0;i<chunks.Count;i++)rows.Add(new EventDraft("build_powers",Parameters.Of("build_id",build,"chunk_index",i,"chunk_total",chunks.Count,"power_ids",chunks[i],"carried_ids",List(chunks[i].Split('|').Where(x=>frame.Carried.Contains(x))))));
            string[] reset={"str","vit","agi","dex"};
            foreach(var primary in frame.Primary)
            {
                string id=PrimaryStatProgression.Id(primary.Stat).Value;frame.Purchases.TryGetValue(id,out long bought);
                var gear=GameNumber.Zero;var other=GameNumber.Zero;
                foreach(var source in primary.Sources)if(source.Modifier.Kind==StatModifierKind.Flat){if(source.Category=="equipment")gear=gear.Add(source.Modifier.Amount);else other=other.Add(source.Modifier.Amount);}
                frame.ResetLevels.TryGetValue(reset[(int)primary.Stat],out long level);frame.ResetLevels.TryGetValue("amp."+reset[(int)primary.Stat],out long amp);
                CollectionBonus bonus=(CollectionBonus)Enum.Parse(typeof(CollectionBonus),primary.Stat.ToString());
                double collection=1,shop=1;
                foreach(var source in primary.Sources)if(source.Modifier.Kind==StatModifierKind.Multiplier){if(source.Category=="collection")collection*=source.Modifier.Amount.ToBoundedDouble();else if(source.Category=="shop")shop*=source.Modifier.Amount.ToBoundedDouble();}
                rows.Add(new EventDraft("build_primary",Parameters.Of("build_id",build,"stat_id",id,"purchases",bought,"base_bought",primary.Baseline,"gear_flat",gear,"flat_other",other,"final_value",primary.Value,"reset_level",level,"amp_level",amp,"collection_factor",collection,"shop_factor",shop)));
            }
            var d=frame.Derived;
            var derived=new[]{d.MinDamage,d.MaxDamage,d.MaxHp,d.Block,d.Accuracy,d.Evasion,ResetRules.FromDouble(d.AttacksPerSecond),d.RegenPerSecond};
            string[] names={"min_damage","max_damage","max_hp","block","accuracy","evasion","attacks_per_second","regen_per_second"};
            for(int i=0;i<8;i++)rows.Add(new EventDraft("build_derived",Parameters.Of("build_id",build,"stat_id",names[i],"value",derived[i])));
            foreach(string slot in new[]{"Weapon","Head","Chest","Gloves","Boots","Accessory"})
            {
                frame.Slots.TryGetValue(slot,out ulong instance);var item=frame.Gear.FirstOrDefault(x=>x.InstanceId==instance);
                rows.AddRange(Gear(frame,build,item,slot));
            }
            foreach(var definition in ResetRules.All)
            {
                frame.ResetLevels.TryGetValue(definition.Id,out long level);
                rows.Add(new EventDraft("build_meta",Parameters.Of("build_id",build,"kind","reset","content_id",definition.Id,"level",level,"value",GameNumber.FromInt64(level))));
            }
            foreach(string product in new[]{"str","vit","agi","dex","offline","carry","appearance","rare","epic","legendary","auto-power","instant-reset","auto-sell"})
            {int level=frame.Shop.Level(product);rows.Add(new EventDraft("build_meta",Parameters.Of("build_id",build,"kind","shop","content_id",product,"level",level,"value",GameNumber.FromInt64(level))));}
            rows.Add(new EventDraft("build_meta",Parameters.Of("build_id",build,"kind","settings","content_id","auto_sell_level","level",frame.AutoSell,"value",GameNumber.FromInt64(frame.AutoSell))));
            rows.Add(new EventDraft("build_meta",Parameters.Of("build_id",build,"kind","progress","content_id","exp_tier","level",frame.ProgressTier,"value",GameNumber.FromInt64(frame.ProgressTier))));
            rows.Add(new EventDraft("build_meta",Parameters.Of("build_id",build,"kind","boost","content_id","combat","level",frame.BoostFactor>1?1:0,"value",ResetRules.FromDouble(frame.BoostFactor))));
            if(frame.Powers.Contains("N35"))rows.Add(new EventDraft("build_meta",Parameters.Of("build_id",build,"kind","item_input","content_id","weapon_kills","level",frame.WeaponKills,"value",GameNumber.FromInt64(frame.WeaponKills))));
            foreach(var c in frame.Collections)rows.Add(new EventDraft("build_meta",Parameters.Of("build_id",build,"kind","collection","content_id",c.Id,"level",c.Claimed,"value",GameNumber.FromInt64(c.Claimed))));
            rows.Insert(0,new EventDraft("build_header",Parameters.Of("build_id",build,"reason",reason,"power_count",frame.Powers.Count,"gear_count",6,"power_chunks",chunks.Count,"primary_rows",4,"derived_rows",8,"meta_rows",rows.Count(x=>x.Name=="build_meta"),"exp_unspent",frame.Exp,"exp_spent",spent,"reset_no",frame.RunNo-1,"affix_rows",rows.Count(x=>x.Name=="build_affix"),"factor_id",factor)));
            return rows;
        }
    }
    public sealed partial class AnalyticsManager
    {
        void ChangeBuild()
        {
            state.Build=NewId()??"none";
            if(state.StageSeconds>0)state.StageBuild="mixed";else state.StageBuild=state.Build;
            if(state.Boss!=null)state.Boss.BuildChanged=true;
        }
        void Factors(TelemetryFrame value,bool force=false)
        {
            string fingerprint=string.Join("|",new[]{value.ResetFactor,value.ProgressFactor,value.CollectionFactor,value.PowerFactor,value.BoostFactor,value.TotalFactor}.Select(x=>x.ToString("R",System.Globalization.CultureInfo.InvariantCulture)));
            if(!force&&state.FactorFingerprint==fingerprint)return;state.FactorFingerprint=fingerprint;state.Factor=NewId()??"none";
            value.ResetLevels.TryGetValue("exp",out long level);
            Emit("exp_factors",Parameters.Of("factor_id",state.Factor,"build_id",state.Build,"reset_factor",value.ResetFactor,"progress_factor",value.ProgressFactor,"collection_factor",value.CollectionFactor,"power_factor",value.PowerFactor,"boost_factor",value.BoostFactor,"total_factor",value.TotalFactor,"progress_tier",value.ProgressTier,"reset_level",level));
        }
        void Checkpoint(TelemetryFrame value,string reason,bool force)
        {
            if(state.Build=="none")ChangeBuild();Factors(value,force);
            var builder=new BuildCheckpointBuilder(catalog);var rows=builder.Capture(value,state.Build,state.Factor,reason,state.ExpSpent);
            var fingerprint=new StringBuilder();
            foreach(var row in rows.Where(x=>x.Name!="build_header"))
                fingerprint.Append(CanonicalJson.Event(row.Name,new System.Collections.ObjectModel.ReadOnlyDictionary<string,object>(row.Values.Where(x=>x.Key!="build_id"&&x.Key!="item_token").ToDictionary(x=>x.Key,x=>x.Value))));
            if(value.Powers.Contains("N53"))fingerprint.Append(NumberEncoding.Encode(value.Exp));
            fingerprint.Append("|exp_layers|").Append(state.FactorFingerprint);
            string hash=StableId(fingerprint.ToString());
            if(!force&&state.Fingerprint==hash){state.Build=state.LastCheckpointBuild??state.Build;return;}
            if(state.Fingerprint==hash&&state.LastCheckpointBuild!=null&&!Diagnostics.CheckpointPending){state.Build=state.LastCheckpointBuild;return;}
            var events=new List<AnalyticsEnvelope>();foreach(var row in rows){var e=Make(row.Name,row.Values);if(e!=null)events.Add(e);}
            if(events.Count!=rows.Count){Diagnostics.IncompleteWindows++;Diagnostics.CheckpointPending=true;return;}
            long dropped=Diagnostics.DroppedCore;Deliver(events);
            if(Diagnostics.DroppedCore!=dropped){Diagnostics.CheckpointPending=true;return;}
            state.Fingerprint=hash;state.LastCheckpointBuild=state.Build;Diagnostics.CheckpointPending=false;
        }
    }
}
