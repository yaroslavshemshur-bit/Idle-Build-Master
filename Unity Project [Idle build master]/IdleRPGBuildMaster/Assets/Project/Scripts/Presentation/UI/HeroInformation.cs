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
            if(model==null||index<0||index>=(derived?8:4)||!BeginInformation())return;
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
            content.Add(GameLocalization.Text("r03.purchased"),UiNumber.Format(data.Purchases[index].Value));
            content.Add(GameLocalization.Text("r03.baseline"),UiNumber.Format(parameter.Baseline));
            var grouped=new System.Collections.Generic.Dictionary<string,GameNumber>();
            var groupSources=new System.Collections.Generic.Dictionary<string,System.Collections.Generic.HashSet<string>>();
            foreach(var source in parameter.Sources)
            {
                string label=GameLocalization.Text("r03.source."+source.Category);
                if(!string.IsNullOrEmpty(source.Id))label+=" · "+catalog.Text(source.Id);
                var m=source.Modifier;
                if(m.Kind==StatModifierKind.Multiplier && source.Category!="reset")
                {
                    grouped[source.Condition]=grouped.TryGetValue(source.Condition,out var product)?product.Multiply(m.Amount):m.Amount;
                    if(!groupSources.TryGetValue(source.Condition,out var labels))
                        groupSources[source.Condition]=labels=new System.Collections.Generic.HashSet<string>();
                    labels.Add(label);
                    continue;
                }
                string value=source.Category=="reset"?
                    (source.Id.Contains(".amp.")?"n^"+ResetRules.AmplifierExponent(source.Level).ToString("0.#",UiNumber.Culture(GameLocalization.Language)):
                        "×"+UiNumber.Format(GameNumber.FromInt64(1+source.Level))):
                    m.Kind==StatModifierKind.Conversion?UiNumber.Format(m.Amount.Multiply(GameNumber.FromInt64(100)))+"% "+GameLocalization.Text("r03.from")+" "+catalog.Text((int)m.Source<4?"r03.primary."+(int)m.Source:"r03.field."+m.Source):
                    (m.Amount.CompareTo(GameNumber.Zero)>=0?"+":"")+UiNumber.Format(m.Amount);
                content.Add(label,value);
            }
            foreach(var entry in grouped)
            {
                string condition=entry.Key;
                string label=groupSources[condition].Count==1?groupSources[condition].First():
                    GameLocalization.LegacyText("Множители","Multipliers");
                if(condition=="primary_missing_hp")label+=" · "+GameLocalization.LegacyText("по недостающему HP врага","by enemy missing HP");
                if(condition=="while_active")label+=" · "+GameLocalization.LegacyText("пока действует","while active");
                content.Add(label,"×"+UiNumber.Format(entry.Value));
            }
            AddTotalStatMultiplier(content,parameter);
            return content;
        }
        static void AddTotalStatMultiplier(InformationContent content,PrimaryParameterData parameter)
        {
            var total=GameNumber.One;
            foreach(var source in parameter.Sources)
                if(source.Modifier.Kind==StatModifierKind.Multiplier)total=total.Multiply(source.Modifier.Amount);
            const string green="<color=#27843D>";
            content.Add(green+GameLocalization.Text("r03.total.multiplier")+"</color>",
                green+UiNumber.Multiplier(total,GameLocalization.Language)+"</color>");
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
                    foreach(var effect in actor.Effects)if(effect.InstanceId==selected.InstanceId&&effect.CreatedAt==selected.CreatedAt&&effect.Id==selected.Id){live=effect;break;}
                var e=live??selected;
                var content=new InformationContent(catalog.Text(e.Id),EffectDescription(e),catalog.Sprite(e.Id));
                content.Add(Info("duration"),Seconds(e.Duration)).Add(Info("remaining"),live.HasValue?Seconds(e.Seconds):Info("ended"));
                content.Add(Info("stacks"),live.HasValue?e.Stacks.ToString():"0");
                if(!string.IsNullOrEmpty(e.SourceId))content.Source=catalog.Text(e.SourceId);
                return content;
        }
        public static string EffectDescription(EffectData data)
        {
            if(data.Id=="N40")return GameLocalization.Text("N40.bleed.description");
            if(data.Definition==null)return Info("effect.description");
            var d=data.Definition;
            var key=data.Id+".format";var text=GameLocalization.Text(key);
            if(text==key)return Info("effect.description");
            return text.Replace("×{magnitude}",UiNumber.Multiplier(d.Magnitude,GameLocalization.Language))
                .Replace("{magnitude}",UiNumber.Format(d.Magnitude))
                .Replace("{percent}",UiNumber.Format(d.Magnitude.Multiply(GameNumber.FromInt64(100))))
                .Replace("{chance}",(d.Probability*100).ToString("0.#",UiNumber.Culture(GameLocalization.Language)))
                .Replace("{duration}",(d.Duration.Microseconds/1000000d).ToString("0.#",UiNumber.Culture(GameLocalization.Language)))
                .Replace("{cooldown}",(d.Cooldown.Microseconds/1000000d).ToString("0.#",UiNumber.Culture(GameLocalization.Language)));
        }
    }
}
