using System;
using System.Globalization;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed partial class HeroScreenPresenter
    {
        static string Info(string key)=>GameLocalization.Text("info."+key);
        void OpenInformation(string key,Func<InformationContent> read)
        {InformationPopup.Ensure(view,catalog).Show(key,read);}
        bool BeginInformation()
        {
            if(InputBusy())return false;
            CloseEquipmentInspection();settingsOpen=false;ClearChoices();
            view.dialog.SetActive(true);view.dialogConfirm.gameObject.SetActive(false);return true;
        }
        InformationContent ReadInformation(string title,string body,bool equipment)
        {
            if(equipment&&view.equipment?.InspectionSlotId!=null)
            {var card=view.equipment.cards.FirstOrDefault(c=>c.SlotId==view.equipment.InspectionSlotId);if(card!=null)return card.Information();}
            if(view.resetFlow?.InfoId!=null)
            {
                var power=view.resetFlow.Data?.Powers.FirstOrDefault(p=>p.Id==view.resetFlow.InfoId);
                if(power!=null)return new InformationContent(catalog.Text(power.Id),PowerDescriptionText.Format(power),PowerIcon(power.Id))
                    .Add(Info("context"),GameLocalization.Text("reset.prepare"));
            }
            return new InformationContent(title,body);
        }
        Sprite PowerIcon(string id)=>view.powerChoice?.catalog?.presentation?.IconFor(id);
        void ShowResetPreparationInformation()
        {
            if(!BeginInformation())return;
            string run=view.resetFlow?.Data?.RunId;
            OpenInformation("reset:preparation:"+run,()=>view.resetFlow?.Data?.RunId==run?view.resetFlow.PreparationInformation():null);
        }
        public void ShowStatInformation(int index,bool derived)
        {
            if(model==null||index<0||index>=(derived?view.derivedValues.Length:4)||!BeginInformation())return;
            if (derived && index >= 4 && index <= 6 && port is IHeroHudPort) model = port.Read(mode);
            OpenInformation((derived?"derived:":"stat:")+index,()=>{
                var id=(derived?"derived.":"stat.")+index;
                var icon=derived?HeroPrimaryParameters.Icon(index,true):view.statInfo[index].transform.parent.Find("Icon").GetComponent<Image>().sprite;
                var content=new InformationContent(catalog.Text(id),catalog.Text((derived?"derived.info.":"stat.info.")+index)+(derived?"":"\n\n"+GameLocalization.Text("r03.purchased.info")),icon)
                    .Add(derived?Info("value"):GameLocalization.Text("r03.purchased"),derived?view.derivedValues[index].text:UiNumber.Format(model.Purchases[index].Value));
                if(derived && index>=4 && index<=6)
                {
                    var comparison=model.Actors.FirstOrDefault(a=>a.Hero).Participant?.Comparison;
                    if(comparison!=null)
                    {
                        double ratio=index==4?comparison.HeroBlockReduction:index==5?comparison.HeroHitChance:1-comparison.EnemyHitChance;
                        content.Add(catalog.Text(comparison.OpponentDefinitionId),UiNumber.Percent(ratio,GameLocalization.Language));
                    }
                }
                if(!derived && model.PrimaryParameters!=null)AddTotalStatMultiplier(content,model.PrimaryParameters[index]);
                if(derived&&model.DerivedFormulas!=null&&index<model.DerivedFormulas.Count)
                {
                    string formula=model.DerivedFormulas[index];
                    if(index==1)
                    {
                        formula=formula.Replace("{MinDamage}",GameLocalization.Text("stat.minimum.before.replacement"));
                        content.Add(GameLocalization.Text("stat.minimum.before.replacement"),UiNumber.Format(model.OrdinaryMinDamage));
                        if(model.MinimumReplaced)content.Description+="\n\n"+GameLocalization.Text("stat.maximum.floor");
                    }
                    if(index==7)
                    {
                        string language=GameLocalization.Language;
                        formula=formula.Replace("{AttackSpeedRatingScale}",UiNumber.Format(model.AttackSpeedRatingScale,NumberProfile.Detail,language))
                            .Replace("{AttackFrequency}",UiNumber.Format(model.FlatAttackFrequency,NumberProfile.Detail,language));
                    }
                    for(int primary=0;primary<4;primary++)
                        if(formula.Contains("{"+((CombatStat)primary)+"}"))
                            content.Add(catalog.Text("r03.primary."+primary),UiNumber.Format(model.PrimaryParameters[primary].Value));
                    foreach(CombatStat stat in Enum.GetValues(typeof(CombatStat)))
                        formula=formula.Replace("{"+stat+"}",catalog.Text((int)stat<4?"r03.primary."+(int)stat:"r03.field."+stat));
                    content.Add(GameLocalization.Text("stat.formula"),formula);
                    content.Description+="\n\n"+GameLocalization.Text("stat.derived.note");
                    var target=HeroScreenData.DerivedStatOrder[index];
                    AddStatSources(content,model.StatSources.Where(x=>x.Modifier.Target==target&&x.Condition!="frequency").ToArray(),catalog);
                    if(index==7){content.Description+="\n\n"+GameLocalization.Text("stat.frequency.note");AddStatSources(content,model.StatSources.Where(x=>x.Condition=="frequency").ToArray(),catalog);}
                }
                return content;
            });
        }
        public void ShowPrimaryParameterInformation(int index)
        {
            if(model?.PrimaryParameters==null||index<0||index>=4||!BeginInformation())return;
            OpenInformation("primary:"+index,()=>PrimaryParameterInformation(model,index,catalog));
        }
        public static InformationContent PrimaryParameterInformation(HeroScreenData data,int index,HeroScreenCatalog catalog)
        {
            var parameter=data.PrimaryParameters[index];
            var content=new InformationContent(GameLocalization.Text("r03.primary."+index),
                catalog.Text("stat.info."+index)+"\n\n"+GameLocalization.Text("r03.total.info"),HeroPrimaryParameters.Icon(index,false));
            content.Add(GameLocalization.Text("r03.current"),UiNumber.Format(parameter.Value));
            content.Add(GameLocalization.Text("stat.purchase.count"),UiNumber.Format(GameNumber.FromInt64(parameter.PurchaseCount)));
            content.Add(GameLocalization.Text("stat.purchase.power"),"N^"+parameter.GrowthExponent.ToString("0.####",UiNumber.Culture(GameLocalization.Language)));
            content.Add(GameLocalization.Text("stat.purchase.result"),UiNumber.Format(parameter.PurchaseGrowth));
            content.Add(GameLocalization.Text("stat.starting"),UiNumber.Format(parameter.Starting));
            AddStatSources(content,parameter.Sources,catalog);
            AddTotalStatMultiplier(content,parameter);
            return content;
        }
        static void AddStatSources(InformationContent content,System.Collections.Generic.IReadOnlyList<HeroStatSource> sources,HeroScreenCatalog catalog)
        {
            foreach(var group in sources.GroupBy(x=>new{x.Category,x.Id,x.InstanceId,x.Condition,x.Modifier.Kind,x.Modifier.Source}))
            {
                var source=group.First();var m=source.Modifier;
                string label=GameLocalization.Text("r03.source."+source.Category);
                if(!string.IsNullOrEmpty(source.Id))
                {
                    string id = source.Category switch
                    {
                        "pet" => "pets.species." + source.Id,
                        "pet_trait" => "pets.trait." + source.Id,
                        "pet_ability" => "pets.ability." + source.Id,
                        _ => source.Id
                    };
                    label += " · " + GameLocalization.Text(id, catalog.Text(source.Id));
                }
                if(source.InstanceId!=0)label+=" #"+source.InstanceId;
                if(source.Condition=="primary_missing_hp")label+=" · "+GameLocalization.Text("stat.condition.missing.hp");
                if(source.Condition=="while_active")label+=" · "+GameLocalization.Text("stat.condition.active");
                var amount=group.Aggregate(m.Kind==StatModifierKind.Multiplier?GameNumber.One:GameNumber.Zero,
                    (v,x)=>m.Kind==StatModifierKind.Multiplier?(source.Condition=="additive_gear"?v.Add(x.Modifier.Amount.Subtract(GameNumber.One)):v.Multiply(x.Modifier.Amount)):v.Add(x.Modifier.Amount));
                string value=m.Kind==StatModifierKind.Multiplier?(source.Condition=="additive_gear"?"+"+UiNumber.Format(amount.Subtract(GameNumber.One).Multiply(GameNumber.FromInt64(100)))+"%":UiNumber.Multiplier(amount,GameLocalization.Language)):
                    m.Kind==StatModifierKind.Conversion?UiNumber.Format(amount.Multiply(GameNumber.FromInt64(100)))+"% "+GameLocalization.Text("r03.from")+" "+catalog.Text((int)m.Source<4?"r03.primary."+(int)m.Source:"r03.field."+m.Source):
                    m.Kind==StatModifierKind.ReplaceMinimum?GameLocalization.Text("stat.replacement")+" "+catalog.Text((int)m.Source<4?"r03.primary."+(int)m.Source:"r03.field."+m.Source):
                    (amount.CompareTo(GameNumber.Zero)>=0?"+":"")+UiNumber.Format(amount);
                if (m.Kind == StatModifierKind.Flat && m.Target is CombatStat.CriticalChance or CombatStat.CriticalDamage)
                    value = (amount.CompareTo(GameNumber.Zero) >= 0 ? "+" : "") +
                        UiNumber.Format(amount.Multiply(GameNumber.FromInt64(100)), NumberProfile.Detail, GameLocalization.Language) +
                        GameLocalization.LegacyText(" п.п.", " pp");
                content.Add(label,value);
            }
        }
        static void AddTotalStatMultiplier(InformationContent content,PrimaryParameterData parameter)
        {
            var total=GameNumber.One;var gearBonus=GameNumber.Zero;
            foreach(var source in parameter.Sources)
                if(source.Modifier.Kind==StatModifierKind.Multiplier){if(source.Condition=="additive_gear")gearBonus=gearBonus.Add(source.Modifier.Amount.Subtract(GameNumber.One));else total=total.Multiply(source.Modifier.Amount);}
            total=total.Multiply(GameNumber.One.Add(gearBonus));
            const string green="<color=#27843D>";
            content.Add(green+GameLocalization.Text("stat.after.additions")+"</color>",
                green+UiNumber.Multiplier(total,GameLocalization.Language)+"</color>");
            content.Description+="\n\n"+GameLocalization.Text("stat.purchase.note");
        }
        void ShowExpInformation()
        {
            if(model==null||!BeginInformation())return;
            OpenInformation("hero:exp-multiplier",()=>{
                var content=new InformationContent(GameLocalization.Text("exp.multiplier"),GameLocalization.Text("exp.sources.scope"),catalog.Sprite("exp"));
                foreach(var source in model.ExpSources??Array.Empty<HeroStatSource>())content.Add(string.IsNullOrEmpty(source.Id)?GameLocalization.Text("r03.source."+source.Category):catalog.Text(source.Id),UiNumber.Multiplier(source.Modifier.Amount,GameLocalization.Language));
                return content.Add(GameLocalization.Text("info.value"),UiNumber.Multiplier(model.ExpMultiplier,GameLocalization.Language));
            });
        }
        void ShowCardInformation(EquipmentCardView card)
        {
            if(card==null||!BeginInformation())return;
            var expected=card.ItemInstanceId;
            OpenInformation("item:"+card.SlotId+":"+expected,()=>card!=null&&card.ItemInstanceId==expected?card.Information():null);
        }
        void ShowResetInformation(string title,string body)
        {
            bool reward=title==GameLocalization.Text("reset.reward");
            if(!BeginInformation())return;
            OpenInformation(reward?"reset:reward":"reset:balance",()=>new InformationContent(
                GameLocalization.Text(reward?"reset.reward":"reset.points"),GameLocalization.Text(reward?"reset.reward.info":"reset.points.info"),reward?catalog.Sprite("reset"):view.reset.catalog.points)
                {IconScale=reward?1:.85f}
                .Add(Info("value"),reward?view.reset?.Data?.Reward:view.reset?.Data?.Balance));
        }
        void ShowResetUpgradeInformation(string id)
        {
            if(!BeginInformation())return;
            view.reset.RefreshFromPort();
            string run=view.reset?.Snapshot?.RunId;
            OpenInformation("reset:upgrade:"+run+":"+id,()=>{
                if(view.reset.Snapshot?.RunId!=run)return null;
                return ResetScreenProjection.Information(view.reset.Snapshot,id,view.reset.ModeIndex,view.reset.catalog);
            });
        }
        InformationContent ReadCandidateInformation(string id)
        {
            var data=view.powerChoice.Data?.FirstOrDefault(p=>p.Id==id);if(data==null)return null;
            return new InformationContent(catalog.Text(data.NameKey),data.Description,view.powerChoice.catalog.IconFor(data.IconId,true))
                .Add(GameLocalization.Text("power.choice.level"),data.Level.ToString())
                .Add(Info("context"),GameLocalization.Text("power.choice.candidate"));
        }
        public void ShowActorInformation(ActorData selected)
        {
            if(!BeginInformation())return;
            string encounter=model.EncounterId;object token=model.EncounterToken;var last=selected;
            if (port is IHeroHudPort) model = port.Read(mode);
            OpenInformation("actor:"+encounter+":"+selected.Id,()=>{
                var actor=last;bool found=false;
                bool same=ReferenceEquals(model.EncounterToken,token)&&model.EncounterId==encounter;
                if(same)foreach(var a in model.Actors)if(a.Id==selected.Id){actor=a;found=true;break;}
                last=actor;
                return new InformationContent(GameLocalization.Text("participant.title"),catalog.Text(actor.Hero?"hero":actor.DefinitionId))
                {Participant=new CombatParticipantPresentation(actor,!model.EncounterActive,!same||!found,effect=>{
                    if(InputBusy())return;
                    InformationPopup.Ensure(view,catalog).Push("effect:"+effect.InstanceId+":"+effect.CreatedAt,
                        ()=>ReadEffectInformation(selected.Id,effect,encounter,token));
                })};
            });
        }
        static string Seconds(double value)=>value.ToString("0.#",UiNumber.Culture(GameLocalization.Language))+GameLocalization.Text("seconds.short");
        void HookEffectInformation(ActorHudView hud)
        {
            for(int i=0;i<hud.effectIcons.Length;i++)
            {
                int index=i;var image=hud.effectIcons[i];image.raycastTarget=true;
                var button=image.GetComponent<Button>()??image.gameObject.AddComponent<Button>();button.targetGraphic=image;
                // Actor HUDs are pooled; query their current binding at click time, never capture a previous actor.
                button.onClick.RemoveAllListeners();button.onClick.AddListener(()=>{
                    var actor=actors.Values.FirstOrDefault(a=>a.hud==hud);
                    if(actor==null||index>=actor.data.Effects.Count)return;
                    ShowEffectInformation(actor.data.Id,actor.data.Effects[index]);
                });
            }
        }
        public void ShowEffectInformation(ulong actorId,EffectData selected)
        {
            if(!BeginInformation())return;string encounter=model.EncounterId;object token=model.EncounterToken;
            OpenInformation("effect:"+encounter+":"+selected.InstanceId+":"+selected.CreatedAt,()=>ReadEffectInformation(actorId,selected,encounter,token));
        }
        InformationContent ReadEffectInformation(ulong actorId,EffectData selected,string encounter,object token)
        {
                EffectData? live=null;
                if(model.EncounterActive&&model.EncounterId==encounter&&ReferenceEquals(model.EncounterToken,token))foreach(var actor in model.Actors)if(actor.Id==actorId&&actor.Life!=ActorLifeState.Dead)
                    foreach(var effect in actor.Effects)if(effect.InstanceId==selected.InstanceId&&effect.CreatedAt==selected.CreatedAt&&effect.Id==selected.Id&&effect.TargetId==selected.TargetId&&
                        (selected.Definition==null||selected.Deadlines==null||effect.Deadlines.Any(d=>selected.Deadlines.Any(old=>old.InstanceId==d.InstanceId)))){live=effect;break;}
                var e=live??selected;
                return ActiveStatePresentation.Information(e,live.HasValue,catalog,view.powerChoice?.catalog?.presentation,
                    id=>{foreach(var a in model.Actors)if(a.Id==id)return catalog.Text(a.Hero?"hero":a.DefinitionId);return Info("ended");});
        }
        public static string EffectDescription(EffectData data)
        {
            if(data.Id=="N40")return GameLocalization.Text("N40.bleed.description");
            if(data.Definition==null)return Info("effect.description");
            var d=data.Definition;
            var key=data.Id+".format";var text=GameLocalization.Text(key);
            if(text==key)
            {
                if(d.Operation==EffectOperation.ModifyStat)return catalogStat(d.StatTarget)+" "+
                    (d.StatKind==StatModifierKind.Multiplier?UiNumber.Multiplier(d.Magnitude,GameLocalization.Language):UiNumber.Format(d.Magnitude));
                var power=data.Id.Split('.')[0]+".description";var description=GameLocalization.Text(power);
                return description==power?Info("effect.description"):description;
            }
            return text.Replace("×{magnitude}",UiNumber.Multiplier(d.Magnitude,GameLocalization.Language))
                .Replace("{magnitude}",UiNumber.Format(d.Magnitude))
                .Replace("{percent}",UiNumber.Format(d.Magnitude.Multiply(GameNumber.FromInt64(100))))
                .Replace("{chance}",(d.Probability*100).ToString("0.#",UiNumber.Culture(GameLocalization.Language)))
                .Replace("{duration}",(d.Duration.Microseconds/1000000d).ToString("0.#",UiNumber.Culture(GameLocalization.Language)))
                .Replace("{cooldown}",(d.Cooldown.Microseconds/1000000d).ToString("0.#",UiNumber.Culture(GameLocalization.Language)));
        }
        static string catalogStat(CombatStat stat)=>GameLocalization.Text((int)stat<4?"r03.primary."+(int)stat:"r03.field."+stat);
    }
}
