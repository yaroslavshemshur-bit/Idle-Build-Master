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
            if(RequiredChoice())return false;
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
        public void ShowStatInformation(int index,bool derived)
        {
            if(model==null||index<0||index>=(derived?8:4)||!BeginInformation())return;
            OpenInformation((derived?"derived:":"stat:")+index,()=>{
                var id=(derived?"derived.":"stat.")+index;
                string sprite=derived?new[]{"Sword","Sword","Heart","Regen","Shield","Target","Wing","Boot"}[index]:new[]{"str","vit","agi","dex"}[index];
                return new InformationContent(catalog.Text(id),catalog.Text((derived?"derived.info.":"stat.info.")+index),catalog.Sprite(derived?"derived.icon."+sprite:sprite))
                    .Add(Info("value"),derived?view.derivedValues[index].text:UiNumber.Format(model.Purchases[index].Value));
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
                GameLocalization.Text(reward?"reset.reward":"reset.points"),GameLocalization.Text(reward?"reset.reward.info":"reset.points.info"),catalog.Sprite("reset"))
                .Add(Info("value"),reward?view.reset?.Data?.Reward:view.reset?.Data?.Balance));
        }
        InformationContent ReadCandidateInformation(string id)
        {
            var data=view.powerChoice.Data?.FirstOrDefault(p=>p.Id==id);if(data==null)return null;
            return new InformationContent(catalog.Text(data.NameKey),data.Description,view.powerChoice.catalog.IconFor(data.IconId,true))
                .Add(GameLocalization.Text("power.choice.level"),data.Level.ToString())
                .Add(Info("context"),GameLocalization.Text("power.choice.candidate"));
        }
        void ShowActorInformation(ActorData selected)
        {
            if(!BeginInformation())return;
            string encounter=model.EncounterId;var last=selected;
            OpenInformation("actor:"+encounter+":"+selected.Id,()=>{
                var actor=last;bool found=false;
                if(model.EncounterId==encounter)foreach(var a in model.Actors)if(a.Id==selected.Id){actor=a;found=true;break;}
                last=actor;
                var result=new InformationContent(catalog.Text(actor.Hero?"hero":actor.DefinitionId),Info(found?"actor.description":"actor.finished"),
                    catalog.Sprite(actor.Hero?"hero.portrait":actor.DefinitionId)??catalog.Sprite(actor.Hero?"hero":"goblin"));
                result.Add(Info("hp"),UiNumber.Format(actor.Hp)+" / "+UiNumber.Format(actor.MaxHp));
                result.Add(Info("status"),Info(found?"life."+actor.Life:"ended"));
                if(found)foreach(var effect in actor.Effects)result.Add(catalog.Text(effect.Id),effect.Stacks+" × · "+Seconds(effect.Seconds));
                return result;
            });
        }
        static string Seconds(double value)=>value.ToString("0.0",CultureInfo.InvariantCulture)+GameLocalization.Text("seconds.short");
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
            if(!BeginInformation())return;string encounter=model.EncounterId;
            OpenInformation("effect:"+encounter+":"+selected.InstanceId+":"+selected.CreatedAt,()=>{
                EffectData? live=null;
                if(model.EncounterId==encounter)foreach(var actor in model.Actors)if(actor.Id==actorId)
                    foreach(var effect in actor.Effects)if(effect.InstanceId==selected.InstanceId&&effect.CreatedAt==selected.CreatedAt&&effect.Id==selected.Id){live=effect;break;}
                var e=live??selected;
                var content=new InformationContent(catalog.Text(e.Id),EffectDescription(e),catalog.Sprite(e.Id));
                content.Add(Info("duration"),Seconds(e.Duration)).Add(Info("remaining"),live.HasValue?Seconds(e.Seconds):Info("ended"));
                content.Add(Info("stacks"),live.HasValue?e.Stacks.ToString():"0");
                if(!string.IsNullOrEmpty(e.SourceId))content.Source=catalog.Text(e.SourceId);
                return content;
            });
        }
        static string EffectDescription(EffectData data)
        {
            if(data.Definition==null)return Info("effect.description");
            var d=data.Definition;
            var key=data.Id+".format";var text=GameLocalization.Text(key);
            if(text==key)return Info("effect.description");
            return text.Replace("{magnitude}",UiNumber.Format(d.Magnitude))
                .Replace("{percent}",UiNumber.Format(d.Magnitude.Multiply(GameNumber.FromInt64(100))))
                .Replace("{chance}",(d.Probability*100).ToString("0.##",CultureInfo.InvariantCulture))
                .Replace("{duration}",(d.Duration.Microseconds/1000000d).ToString("0.###",CultureInfo.InvariantCulture))
                .Replace("{cooldown}",(d.Cooldown.Microseconds/1000000d).ToString("0.###",CultureInfo.InvariantCulture));
        }
    }
}
