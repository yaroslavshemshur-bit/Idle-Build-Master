using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed class CombatParticipantView:MonoBehaviour
    {
        public HeroScreenCatalog catalog;
        public PowerPresentationCatalog powers;
        public RectTransform card,header,body,viewport,content,introduction,portraitRect,identityRect;
        public ScrollRect scroll;
        public Image portrait,targetIcon,hpFill,breakFill;
        public TMP_Text title,nameLabel,typeLabel,targetLabel,status,hpLabel,hpValue;
        public TMP_Text statsTitle,comparisonTitle,bossTitle,cycleTitle,resistanceTitle,effectsTitle,noEffects,phaseStrip,hint;
        public TMP_Text currentPhase,currentBlock,currentProgress;
        public TMP_Text featuresTitle,featuresText;
        public Button close,okay;
        public RectTransform primaryRoot,statsRoot,comparisonRoot,bossRoot,cycleRoot,resistanceRoot,effectsRoot;
        public LayoutElement introSize,portraitSize;
        public CombatParticipantRow rowPrefab,effectPrefab;
        public CombatPhaseCard phasePrefab;
        public CombatParticipantRow[] primaryRows,statRows,comparisonRows;
        public CombatPhaseCard[] phases;
        public CombatParticipantRow resistance;
        public Image phaseIcon;
        public Color rowLight=new Color(.965f,.914f,.847f),rowDark=new Color(.929f,.859f,.769f);
        readonly List<CombatParticipantRow> powerRows=new List<CombatParticipantRow>();
        readonly List<CombatParticipantRow> featureRows=new List<CombatParticipantRow>();
        readonly List<CombatParticipantRow> traitRows=new List<CombatParticipantRow>();
        RectTransform powerRoot;
        public readonly List<CombatParticipantRow> EffectRows=new List<CombatParticipantRow>();
        public CombatParticipantPresentation Data {get;private set;}
        string signature;
        float lastWidth;
        WorldScreenCatalog world;
        Action dismiss;
        readonly List<EffectData> effects=new List<EffectData>();
        readonly bool[] detailedStats=new bool[7];
        public void Initialize(HeroScreenCatalog shared,WorldScreenCatalog portraits,Action onClose)
        {
            if(catalog==null)catalog=shared;world=portraits;dismiss=onClose;
            close.onClick.RemoveAllListeners();okay.onClick.RemoveAllListeners();close.onClick.AddListener(()=>dismiss());okay.onClick.AddListener(()=>dismiss());
            resistance.UseDetailLayout();
            ApplyFonts(gameObject);
            for(int i=0;i<statRows.Length;i++)
            {
                int index=i;var row=statRows[i];row.button=row.GetComponent<Button>()??row.gameObject.AddComponent<Button>();
                row.button.targetGraphic=row.background;row.background.raycastTarget=true;row.button.onClick.RemoveAllListeners();
                row.button.onClick.AddListener(()=>{detailedStats[index]=!detailedStats[index];if(Data!=null)Bind(Data);});
            }
        }
        void ApplyFonts(GameObject subtree)
        {foreach(var text in subtree.GetComponentsInChildren<TMP_Text>(true))text.font=text.fontStyle.HasFlag(FontStyles.Bold)?catalog.font:catalog.bodyFont??catalog.font;}
        static string T(string key)=>GameLocalization.Text("participant."+key);
        static string N(GameNumber n)=>UiNumber.Format(n,NumberProfile.Participant,GameLocalization.Language);
        static string D(double n)=>n.ToString("0.#",UiNumber.Culture(GameLocalization.Language));
        static string Percent(double n)=>D(n*100)+"%";
        Sprite Icon(string id)=>ActiveStatePresentation.Icon(id,catalog,powers);
        void Row(CombatParticipantRow row,string label,string value,string icon,int index)
        {row.Bind(label,value,Icon(icon),index%2==0?rowLight:rowDark);}
        CombatParticipantRow DetailCard(Transform parent,bool interactive=false)
        {
            var row = Instantiate(effectPrefab, parent);
            row.UseDetailLayout(interactive);
            ApplyFonts(row.gameObject);
            return row;
        }
        string FeatureCardId(EffectDefinition feature)
        {
            string id = feature.Id.Value;
            string powerId = id.Split('.')[0];
            return powers?.Find(powerId) != null ? powerId : id;
        }
        public void Bind(CombatParticipantPresentation data)
        {
            ArrangeWindow();
            Data=data;var a=data.Actor;var d=a.Participant;
            title.text=T("title");okay.GetComponentInChildren<TMP_Text>().text=GameLocalization.Text("info.okay");
            nameLabel.text=catalog.Text(a.Hero?"hero":a.DefinitionId);
            portrait.sprite=a.Hero?Icon(a.EquippedSkinId)??Icon("hero.portrait")??Icon("hero"):world?.EnemyPortrait(a.DefinitionId)??Icon(a.DefinitionId)??Icon("goblin");
            typeLabel.text=T(a.Hero?"hero":a.EndlessBoss||d?.Boss!=null?"boss":"enemy");
            targetLabel.text=T("target");targetLabel.transform.parent.gameObject.SetActive(a.Target&&!data.Terminal);
            status.text=a.Life==ActorLifeState.Dead?T("defeated"):data.EncounterChanged?T("changed"):data.EncounterEnded?T("ended"):GameLocalization.Text("info.life."+a.Life);
            hpLabel.text=T("hp");hpValue.text=N(a.Hp)+" / "+N(a.MaxHp);hpFill.fillAmount=UiNumber.Ratio(a.Hp,a.MaxHp);
            statsTitle.text=T("stats");comparisonTitle.text=T(a.Hero?"against.target":"against.hero");
            effectsTitle.text=T("effects");noEffects.text=T("no.effects");
            var traits=new List<string>();if(d!=null)foreach(var tag in d.Tags)if(tag=="thorns"||tag=="deflect"||tag=="stun-on-hit")traits.Add(tag);
            featuresTitle.text=T("features");bool features=d!=null&&(d.Features.Count>0||traits.Count>0);featuresTitle.gameObject.SetActive(features);featuresText.transform.parent.gameObject.SetActive(features);
            featuresText.gameObject.SetActive(false);
            var groups=d?.Features.GroupBy(FeatureCardId).ToArray();
            int featureCount=groups?.Length??0;
            while(featureRows.Count<featureCount)featureRows.Add(DetailCard(featuresText.transform.parent));
            for(int i=0;i<featureRows.Count;i++)
            {
                var row=featureRows[i];row.gameObject.SetActive(i<featureCount);if(i>=featureCount)continue;
                var group=groups[i];
                var descriptions=group.Select(f=>HeroScreenPresenter.EffectDescription(new EffectData(f.Id.Value,0,0,definition:f)));
                var lines=descriptions.Distinct().ToList();
                string rootId=group.Key.Split('.')[0];
                foreach(var source in d.CurrentSources)
                {
                    if(!group.Any(f=>source.Id==f.Id.Value||(source.Id==rootId&&(source.Modifier.Target==f.StatTarget||
                        source.Condition=="frequency"||rootId=="N47"||rootId=="N53"||rootId=="N31"))))continue;
                    if(source.Modifier.Kind!=StatModifierKind.Multiplier&&source.Modifier.Kind!=StatModifierKind.Flat)continue;
                    string label=catalog.Text(source.Condition=="frequency"?"participant.speed":(int)source.Modifier.Target<4?"r03.primary."+(int)source.Modifier.Target:"r03.field."+source.Modifier.Target);
                    string value=source.Modifier.Kind==StatModifierKind.Multiplier?
                        UiNumber.Multiplier(source.Modifier.Amount,GameLocalization.Language):UiNumber.Format(source.Modifier.Amount);
                    string line=label+" "+value;
                    if(!lines.Any(text=>text.TrimEnd('.','。')==line))lines.Add(line);
                }
                foreach(var current in d.FeatureValues)if(current.Id==rootId)lines.Add(catalog.Text(current.Label)+": "+
                    (current.Multiplier?UiNumber.Multiplier(current.Value,GameLocalization.Language):current.Percent?UiNumber.Percent(current.Value.ToBoundedDouble(),GameLocalization.Language):UiNumber.Format(current.Value))+
                    (string.IsNullOrEmpty(current.Source)?"":" · "+catalog.Text(current.Source)));
                var icon=powers?.Find(group.Key)?.icon;
                if(icon==null)icon=ActiveStatePresentation.FeatureIcon(group.First(),catalog,powers);
                row.Bind(catalog.Text(group.Key),string.Join("\n",lines),icon,rowLight);
            }
            while(traitRows.Count<traits.Count)traitRows.Add(DetailCard(featuresText.transform.parent));
            for(int i=0;i<traitRows.Count;i++)
            {
                var row=traitRows[i];row.gameObject.SetActive(i<traits.Count);if(i>=traits.Count)continue;
                string id="trait."+traits[i];row.Bind(GameLocalization.Text(id),GameLocalization.Text(id+".description"),Icon(id),rowLight);
            }
            var owned=d?.Powers.Where(id=>!groups.Any(group=>group.Key==id.Value)).ToArray();
            if(powerRoot==null)
            {
                var go=new GameObject("EnemyPowers",typeof(RectTransform),typeof(VerticalLayoutGroup),typeof(LayoutElement));
                powerRoot=(RectTransform)go.transform;powerRoot.SetParent(content,false);powerRoot.SetSiblingIndex(Math.Min(2,content.childCount-1));
                var layout=go.GetComponent<VerticalLayoutGroup>();layout.childControlHeight=true;layout.childControlWidth=true;layout.childForceExpandHeight=false;layout.spacing=8;
            }
            int powerCount=owned?.Length??0;powerRoot.gameObject.SetActive(!a.Hero&&powerCount>0);
            while(powerRows.Count<powerCount)powerRows.Add(DetailCard(powerRoot));
            for(int i=0;i<powerRows.Count;i++)
            { var row=powerRows[i];row.gameObject.SetActive(i<powerCount);if(i<powerCount){string id=owned[i].Value;row.Bind(catalog.Text(id),GameLocalization.Text(id+".description",GameLocalization.Text("endless.enemy.power")),powers?.IconFor(id)??Icon(id),rowLight);} }
            var p=d?.Primary;
            var values=p.HasValue?new[]{p.Value.Strength,p.Value.Vitality,p.Value.Agility,p.Value.Dexterity}:null;
            var statKeys=new[]{"str","vit","agi","dex"};
            for(int i=0;i<4;i++)primaryRows[i].Bind(GameLocalization.Text("r03.primary."+i),values==null?T("unavailable"):N(values[i]),Icon(statKeys[i]),rowLight);
            if(d!=null)
            {
                var s=d.Stats;
                string Number(int index,GameNumber n)=>UiNumber.Format(n,detailedStats[index]?NumberProfile.Detail:NumberProfile.Participant,GameLocalization.Language);
                var nums=new[]{UiNumber.Range(s.MinDamage,s.MaxDamage,detailedStats[0]?NumberProfile.Detail:NumberProfile.Participant,GameLocalization.Language),Number(1,s.MaxHp),Number(2,s.RegenPerSecond)+GameLocalization.Text("per.second"),D(s.AttacksPerSecond)+GameLocalization.Text("per.second"),Number(4,s.Block),Number(5,s.Accuracy),Number(6,s.Evasion)};
                var keys=new[]{"damage","max.hp","regen","speed","block","accuracy","evasion"};
                var icons=new[]{"Sword","Heart","Regen","AttackSpeed","Shield","Accuracy","Evasion"};
                for(int i=0;i<statRows.Length;i++)Row(statRows[i],T(keys[i]),nums[i],"derived.icon."+icons[i],i);
            }
            bool compare=d?.Comparison!=null&&!data.Terminal;
            comparisonTitle.gameObject.SetActive(compare);comparisonRoot.gameObject.SetActive(compare);
            if(compare)
            {
                var c=d.Comparison;
                if(a.Hero)comparisonTitle.text+=" · "+catalog.Text(c.OpponentDefinitionId);
                Row(comparisonRows[0],T("your.hit"),Percent(c.HeroHitChance),"derived.icon.Accuracy",0);
                Row(comparisonRows[1],T("enemy.hit"),Percent(c.EnemyHitChance),"derived.icon.Sword",1);
                Row(comparisonRows[2],T("block.ordinary"),Percent(c.OrdinaryReduction),"derived.icon.Shield",2);
                bool bypass=Math.Abs(c.OrdinaryReduction-c.EffectiveReduction)>1e-8;
                comparisonRows[3].gameObject.SetActive(!a.Hero||bypass);
                Row(comparisonRows[3],T("block.effective"),Percent(c.EffectiveReduction),"derived.icon.Shield",3);
            }
            bool boss=d?.Boss!=null;bossRoot.gameObject.SetActive(boss);bossTitle.gameObject.SetActive(boss);cycleRoot.gameObject.SetActive(boss);cycleTitle.gameObject.SetActive(boss);
            hint.transform.parent.gameObject.SetActive(boss);phaseStrip.transform.parent.gameObject.SetActive(boss);
            if(boss)
            {
                var b=d.Boss;var c=b.Cycle;
                bossTitle.text=T("boss.features");cycleTitle.text=T("cycle");hint.text=T("hint");
                phaseStrip.text=T("block")+" ×"+N(b.BlockMultiplier)+" · "+T("phase."+b.PhaseIndex);
                currentPhase.text=T("now")+" "+T("phase."+b.PhaseIndex);currentBlock.text=T("block")+" ×"+N(b.BlockMultiplier);
                currentProgress.text=data.Terminal?T("ended"):b.PhaseIndex==1?
                    T("direct.hits")+" "+b.Hits+" / "+c.FortifyBreakHits:
                    T("remaining")+" "+D(b.RemainingSeconds??0)+GameLocalization.Text("seconds.short");
                if(b.Paused&&!data.Terminal)currentProgress.text+="\n"+T("clocks.paused");
                breakFill.transform.parent.parent.gameObject.SetActive(b.PhaseIndex==1&&!data.Terminal);
                breakFill.fillAmount=Mathf.Clamp01((float)((double)b.Hits/c.FortifyBreakHits));
                var durations=new[]{D(c.NormalDuration.Microseconds/1000000d),"",D(c.ExposedDuration.Microseconds/1000000d)};
                var factors=new[]{c.NormalBlockMultiplier,c.FortifyBlockMultiplier,c.ExposedBlockMultiplier};
                for(int i=0;i<3;i++)
                {
                    phases[i].arrow.gameObject.SetActive(i<2);phases[i].number.text=(i+1).ToString();phases[i].title.text=T("phase."+i)+(i==1?"":" · "+durations[i]+GameLocalization.Text("seconds.short"));
                    phases[i].description.text=T("block")+" ×"+N(factors[i])+". "+(i==1?string.Format(T("break.description"),c.FortifyBreakHits):T(i==2?"repeat":"normal.description"));
                    phases[i].disc.color=i==b.PhaseIndex&&!data.Terminal?new Color(0,.66f,1):i==2?new Color(1,.1f,.35f):new Color(.45f,.53f,.65f);
                }
            }
            bool resistant=d!=null&&d.StunDurationMultiplier<1;
            resistanceRoot.gameObject.SetActive(resistant);resistanceTitle.gameObject.SetActive(resistant);resistanceTitle.text=T("resistances");
            if(resistant)resistance.Bind(T("stun.duration"),"×"+D(d.StunDurationMultiplier),Icon("P005.stun"),rowLight);
            effects.Clear();if(!data.Terminal)effects.AddRange(a.Effects);
            noEffects.gameObject.SetActive(effects.Count==0);
            while(EffectRows.Count<effects.Count)
            {
                int index=EffectRows.Count;var row=DetailCard(effectsRoot,interactive:true);EffectRows.Add(row);
                row.button.onClick.AddListener(()=>{if(index<effects.Count&&!Data.Terminal)Data.InspectEffect?.Invoke(effects[index]);});
            }
            for(int i=0;i<EffectRows.Count;i++)
            {
                var row=EffectRows[i];row.gameObject.SetActive(i<effects.Count);if(i>=effects.Count)continue;
                var effect=effects[i];row.Bind(ActiveStatePresentation.Name(effect,catalog),ActiveStatePresentation.Summary(effect)+
                    (string.IsNullOrEmpty(effect.SourceId)?"":"\n"+GameLocalization.Text("info.source")+": "+catalog.Text(effect.SourceId)),Icon(effect.IconId),rowLight);
            }
            // Reflow only when text or available size changes. Instances and scroll position persist.
            var textKey=GameLocalization.Language+"|"+data.Terminal+"|"+compare+"|"+boss+"|"+resistant;
            foreach(var text in GetComponentsInChildren<TMP_Text>())textKey+="|"+text.text;
            float width=viewport.rect.width;
            if(signature!=textKey||Mathf.Abs(width-lastWidth)>.1f){signature=textKey;lastWidth=width;Reflow();}
        }
        public void Reflow()
        {
            float y=content.anchoredPosition.y;
            float width=Mathf.Max(200,viewport.rect.width-40);
            float portraitWidth=width*.44f;portraitSize.preferredWidth=portraitWidth;
            portraitSize.preferredHeight=portraitWidth;
            introSize.preferredHeight=Mathf.Max(portraitWidth,nameLabel.GetPreferredValues(nameLabel.text,width-portraitWidth-24,Mathf.Infinity).y+280);
            foreach(var row in statRows)row.Reflow(width);foreach(var row in comparisonRows)if(row.gameObject.activeSelf)row.Reflow(width);
            foreach(var row in powerRows)if(row.gameObject.activeSelf)row.ReflowDetail(width);
            float featureWidth=width-featuresText.transform.parent.GetComponent<VerticalLayoutGroup>().padding.horizontal;
            foreach(var row in featureRows)if(row.gameObject.activeSelf)row.ReflowDetail(featureWidth);
            foreach(var row in traitRows)if(row.gameObject.activeSelf)row.ReflowDetail(featureWidth);
            foreach(var row in EffectRows)if(row.gameObject.activeSelf)row.ReflowDetail(width);
            if(resistanceRoot.gameObject.activeSelf)resistance.ReflowDetail(width);
            foreach(var phase in phases)phase.Reflow(width);
            // Reserve the icon slot and fit ordinary decimals as one number. Exceptional values can still wrap.
            float primaryTextWidth=Mathf.Max(48,(width-36)/4-112);
            foreach(var row in primaryRows)
            {
                row.FitValue(primaryTextWidth-2,50,28);
                row.size.preferredHeight=Mathf.Max(166,row.value.GetPreferredValues(row.value.text,primaryTextWidth,Mathf.Infinity).y+78);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            content.anchoredPosition=new Vector2(content.anchoredPosition.x,Mathf.Clamp(y,0,Mathf.Max(0,content.rect.height-viewport.rect.height)));
        }
        public void ResetScroll(){scroll.StopMovement();content.anchoredPosition=Vector2.zero;scroll.verticalNormalizedPosition=1;}
        public void RestoreScroll(float y){Reflow();scroll.StopMovement();content.anchoredPosition=new Vector2(0,Mathf.Clamp(y,0,Mathf.Max(0,content.rect.height-viewport.rect.height)));}
        void ArrangeWindow()
        {
            float w=card.rect.width,scale=w/711f,h=127*scale;
            header.anchorMin=new Vector2(0,1);header.anchorMax=Vector2.one;header.pivot=new Vector2(.5f,1);header.anchoredPosition=Vector2.zero;header.sizeDelta=new Vector2(0,h);
            body.anchorMin=Vector2.zero;body.anchorMax=Vector2.one;body.offsetMin=Vector2.zero;body.offsetMax=new Vector2(0,-h+20*scale);
            viewport.anchorMin=Vector2.zero;viewport.anchorMax=Vector2.one;viewport.offsetMin=new Vector2(28,190);viewport.offsetMax=new Vector2(-40,-30);
            var footer=(RectTransform)okay.transform;footer.anchorMin=footer.anchorMax=new Vector2(.5f,0);footer.pivot=new Vector2(.5f,0);footer.anchoredPosition=new Vector2(0,28);footer.sizeDelta=new Vector2(w*.64f,144);
            header.GetComponent<Image>().pixelsPerUnitMultiplier=1/scale;
        }
    }
}
