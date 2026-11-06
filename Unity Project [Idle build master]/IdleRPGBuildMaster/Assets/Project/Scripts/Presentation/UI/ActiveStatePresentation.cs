using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using UnityEngine;

namespace IBM.Presentation.UI
{
    public static class ActiveStatePresentation
    {
        // Explicit semantic aliases. Power icons never go through PowerPresentation's fallback.
        public static readonly IReadOnlyDictionary<string,string> Icons=new Dictionary<string,string>
        {
            ["state.stun"]="P005.stun",["state.silence"]="N30",["state.infection"]="N62",
            ["state.scar"]="N13",["state.seal"]="N59",["state.bleed"]="N40",
            ["state.momentum"]="A02",["state.aim"]="A03",["state.mirror"]="P024",
            ["state.cover"]="N03",["state.hunter"]="N07",["state.stance.block"]="derived.icon.Shield",
            ["state.stance.evasion"]="derived.icon.Evasion",["state.barrier.blood"]="N06",
            ["state.barrier.heal"]="N11",["state.barrier.guard"]="N42",["state.harvest"]="N28",
            ["state.weapon.light"]="derived.icon.Sword",["state.weapon.heavy"]="N15",
            ["state.molts"]="N17",["state.feast"]="N64",["state.debt"]="N20",
            ["state.fatal"]="N21",["state.deferral"]="N21",["state.echo"]="N19",
            ["state.repay"]="N37",["state.ransom"]="N39",["state.fortify"]="N42",
            ["state.exposed"]="N02",["N67.fury"]="N67",["N63.hero"]="N63",["N63.enemy"]="N63",
            ["N49.tempo"]="N49",["N61.tempo"]="N61",["N51.blind"]="N51",["N57.acid"]="N57",
            ["N02.breach"]="N02",["P013.str"]="P013",["state.swing"]="A01",["state.precision"]="N60",
            ["state.cut"]="N55",["state.acid.progress"]="N57",["state.seal.progress"]="N59",
            ["state.infection.progress"]="N62",["state.rhythm"]="N12",["state.intercept"]="N08",["state.dodge.cooldown"]="N56",
            ["trait.thorns"]="P007",["trait.deflect"]="P010",["trait.stun-on-hit"]="P005.stun"
        };
        public static Sprite Icon(string id,HeroScreenCatalog catalog,PowerPresentationCatalog powers)
        {
            if(string.IsNullOrEmpty(id))return null;
            var exact=catalog?.Sprite(id);if(exact!=null)return exact;
            if(Icons.TryGetValue(id,out var alias))
            {
                exact=catalog?.Sprite(alias);
                // Unity's missing serialized objects overload == null; ?? does not.
                if(exact==null)exact=powers?.Find(alias)?.icon;
                if(exact!=null)return exact;
            }
            if(id.StartsWith("state.cooldown.",StringComparison.Ordinal))return Icon(id.Substring("state.cooldown.".Length),catalog,powers);
            // Authored permanent features share their owning power's art.
            var root=id.Split('.')[0];return powers?.Find(root)?.icon;
        }
        static string T(string id)=>GameLocalization.Text(id);
        public static Sprite FeatureIcon(EffectDefinition feature,HeroScreenCatalog catalog,PowerPresentationCatalog powers)
        {
            var icon=Icon(feature.Id.Value,catalog,powers);if(icon!=null)return icon;
            if(feature.Operation!=EffectOperation.ModifyStat)return null;
            string key=feature.StatTarget==CombatStat.Strength?"str":feature.StatTarget==CombatStat.Vitality?"vit":
                feature.StatTarget==CombatStat.Agility?"agi":feature.StatTarget==CombatStat.Dexterity?"dex":
                "derived.icon."+(feature.StatTarget==CombatStat.Block?"Shield":feature.StatTarget==CombatStat.Accuracy?"Accuracy":
                feature.StatTarget==CombatStat.Evasion?"Evasion":feature.StatTarget==CombatStat.MaxHp?"Heart":
                feature.StatTarget==CombatStat.RegenPerSecond?"Regen":feature.StatTarget==CombatStat.AttackSpeedRating?"AttackSpeed":"Sword");
            return catalog.Sprite(key);
        }
        static string Sec(double value)=>value.ToString("0.#",UiNumber.Culture(GameLocalization.Language))+T("seconds.short");
        static string Precise(GameNumber value)=>value.IsZero?"0":value.Order>=-3&&value.Order<=6?
            value.ToBoundedDouble().ToString("0.###",UiNumber.Culture(GameLocalization.Language)):UiNumber.Format(value,NumberProfile.Detail,GameLocalization.Language);
        static string Exact(GameNumber value)
        {
            if(value.IsZero)return "0";
            if(value.Order < -3||value.Order>6)return UiNumber.Format(value,NumberProfile.Detail,GameLocalization.Language);
            string digits=System.Numerics.BigInteger.Abs(value.Coefficient).ToString(System.Globalization.CultureInfo.InvariantCulture);
            int point=checked(digits.Length+(int)value.Exponent);
            string number=point<=0?"0."+new string('0',-point)+digits:point>=digits.Length?digits+new string('0',point-digits.Length):digits.Insert(point,".");
            return (value.Coefficient.Sign<0?"−":"")+number.Replace(".",UiNumber.Culture(GameLocalization.Language).NumberFormat.NumberDecimalSeparator);
        }
        public static string Name(EffectData e,HeroScreenCatalog catalog)
        {
            if(e.Id=="state.stun")return catalog.Text("P005.stun");
            if(e.Id.StartsWith("state.stance.",StringComparison.Ordinal))return catalog.Text(e.NameId)+" · "+catalog.Text(e.Id.EndsWith("block",StringComparison.Ordinal)?"participant.block":"participant.evasion");
            if(e.Id.StartsWith("state.weapon.",StringComparison.Ordinal))return catalog.Text(e.NameId)+" · "+T(e.Id);
            return e.Id=="state.fatal"?T("state.fatal"):catalog.Text(e.NameId);
        }
        public static string Summary(EffectData e)
        {
            var parts=new List<string>{T("state.kind."+e.Kind),T("state.disposition."+e.Disposition)};
            bool progress=e.Id=="state.swing"||e.Id=="state.precision"||e.Id=="state.cut"||e.Id=="state.hunter"||
                e.Id.StartsWith("state.acid.progress.",StringComparison.Ordinal)||e.Id.StartsWith("state.seal.progress.",StringComparison.Ordinal)||
                e.Id.StartsWith("state.infection.progress.",StringComparison.Ordinal)||e.Id.StartsWith("state.rhythm.",StringComparison.Ordinal);
            if(e.Id=="state.mirror"&&e.Stacks>=3)parts.Add(T("state.ready"));
            if(e.Kind==ActiveStateKind.Charges)parts[0]+=" "+e.Stacks;
            else if(e.Stacks>1||progress)parts.Add(
                T(e.Id=="state.debt"?"state.payments":e.Id=="state.bleed"?"state.ticks":e.Kind==ActiveStateKind.Charges?"state.kind.Charges":e.Kind==ActiveStateKind.PreparedAction?"state.progress":"info.stacks")+" "+e.Stacks);
            if(progress&&!e.Amount.IsZero)parts[parts.Count-1]+=" / "+Precise(e.Amount);
            if(!progress&&!e.Amount.IsZero)parts.Add(e.Definition?.StatKind==StatModifierKind.Multiplier||e.Id=="state.momentum"||e.Id=="state.aim"||e.Id=="state.molts"||e.Id.StartsWith("state.stance.")?
                (e.Id=="state.momentum"||e.Id=="state.aim"?"+"+Precise(e.Amount.Subtract(GameNumber.One).Multiply(GameNumber.FromInt64(100)))+"%":"×"+Precise(e.Amount)):(e.Id=="state.feast"?"+":"")+Precise(e.Amount));
            if(e.RemainingSeconds.HasValue)parts.Add(Sec(e.RemainingSeconds.Value));
            else if(!string.IsNullOrEmpty(e.EndCondition))parts.Add(T(e.EndCondition));
            return string.Join(" · ",parts);
        }
        public static string Description(EffectData e)
        {
            if(e.Id=="state.fortify")return string.Format(T("participant.break.description"),Precise(e.Amount));
            if(e.Id=="state.exposed")return T("participant.repeat");
            if(e.Id=="state.stun")return T("state.stun.description");
            if(e.Definition!=null)return HeroScreenPresenter.EffectDescription(e);
            var text=T(e.Id+".description");
            if(text!=e.Id+".description")return text;
            var key=e.NameId+".description";text=T(key);
            return text==key?T("info.effect.description"):text;
        }
        public static InformationContent Information(EffectData e,bool live,HeroScreenCatalog catalog,PowerPresentationCatalog powers,Func<ulong,string> actorName=null)
        {
            var content=new InformationContent(Name(e,catalog),Description(e),Icon(e.IconId,catalog,powers));
            content.Add(T("info.value"),live?Summary(e):T("info.ended"));
            content.Add(T("info.remaining"),!live?T("info.ended"):e.RemainingSeconds.HasValue?Sec(e.RemainingSeconds.Value):T(e.EndCondition??"state.end.encounter"));
            if(e.Duration>0)content.Add(T("info.duration"),Sec(e.Duration));
            if(live&&!e.Amount.IsZero)content.Add(T("state.exact"),Exact(e.Amount));
            if(e.TargetId!=0)content.Add(T("state.target"),actorName?.Invoke(e.TargetId)??T("participant.target"));
            if(!string.IsNullOrEmpty(e.DetailId))content.Add(T("info.context"),catalog.Text(e.DetailId));
            if(live&&e.Deadlines!=null)for(int i=0;i<e.Deadlines.Count;i++)
            {var d=e.Deadlines[i];content.Add(T("state.deadline")+" "+(i+1),Sec(d.Seconds)+(d.Amount.IsZero?"":" · "+Precise(d.Amount)));}
            if(!string.IsNullOrEmpty(e.SourceId))content.Source=catalog.Text(e.SourceId);
            return content;
        }
    }
}
