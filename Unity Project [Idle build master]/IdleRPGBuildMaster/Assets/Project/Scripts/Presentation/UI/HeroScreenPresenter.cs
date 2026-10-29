using System;
using System.Collections.Generic;
using System.Globalization;
using IBM.Application;
using IBM.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed class HeroScreenPresenter : MonoBehaviour
    {
        public HeroScreenCatalog catalog;
        public HeroScreenView view;
        public Camera worldCamera;
        public SpriteRenderer backdrop;
        public Transform worldRoot;
        public CombatActorVisual actorPrefab;
        public ActorHudView hudPrefab;
        public SettingsRuntime settingsRuntime;
        public HeroCombatFeedback combatFeedback;
        private IHeroScreenPort port;
        private HeroScreenData model;
        private int mode=1;
        private float nextRefresh;
        private string selectedPower;
        private bool settingsOpen;
        private bool languageChanged;
        private bool powersReturnSwap;
        public int SelectedTab { get; private set; }
        private readonly List<Button> choices=new List<Button>();
        private readonly Dictionary<ulong,ActorBinding> actors=new Dictionary<ulong,ActorBinding>();
        private readonly Stack<ActorBinding> pool=new Stack<ActorBinding>();
        private readonly List<ulong> removals=new List<ulong>();
        private sealed class ActorBinding { public CombatActorVisual visual;public ActorHudView hud;public ActorData data;public GameNumber oldHp;public float flash;public int slot; }

        public void Bind(IHeroScreenPort value) { port=value;if(combatFeedback!=null)combatFeedback.Bind(this,value as ICombatFeedbackPort);view.equipment?.Bind(value as IEquipmentScreenPort);view.collections?.Bind(value as ICollectionsScreenPort);Refresh(); }
        private void Awake()
        {
            view.autoPushButton.onClick.AddListener(()=> { if(model!=null)Result(port.AutoPush(!model.AutoPush)); });
            for(int i=0;i<3;i++){int m=new[]{1,10,0}[i];view.modes[i].onClick.AddListener(()=>{mode=m;Refresh();});}
            for(int i=0;i<4;i++){int index=i;view.purchases[i].Purchase+=()=>Buy(index);view.statInfo[i].onClick.AddListener(()=>Show(catalog.Text("stat."+index),catalog.Text("stat.info."+index)));}
            for(int i=0;i<5;i++){int tab=i;view.tabs[i].onClick.AddListener(()=>SelectTab(tab));}
            if(view.equipment!=null)view.equipment.Inspect+=Show;
            if(view.equipmentSwap!=null)
            {
                view.equipmentSwap.Inspect+=Show;
                view.equipmentSwap.EquipmentRequested+=()=>SelectTab(1);
                view.swapResume.onClick.AddListener(ResumeEquipmentSwap);
            }
            view.expButton.onClick.AddListener(()=>Show(catalog.Text("exp"),catalog.Text("exp.info")));
            for(int i=0;i<8;i++){int index=i;view.derivedInfo[i].onClick.AddListener(()=>Show(catalog.Text("derived."+index),catalog.Text("derived.info."+index)));}
            view.settingsButton.onClick.AddListener(ShowSettings);
            view.locationButton.onClick.AddListener(()=>Show(view.location.text,catalog.Text("world.info")));
            view.stageButton.onClick.AddListener(()=>Show(view.stage.text,catalog.Text("world.info")));
            view.powersButton.onClick.AddListener(OpenPowersBrowser);
            if(view.powersBrowser!=null)view.powersBrowser.CloseRequested+=ClosePowersBrowser;
            if(view.reset!=null)view.reset.Inspect+=Show;
            if(view.collections!=null){view.collections.Inspect+=Show;view.collections.Notification+=visible=>view.SetNavigationNotification(4,visible);}
            view.dialogClose.onClick.AddListener(()=>{settingsOpen=false;view.dialog.SetActive(false);});
            view.dialogConfirm.onClick.AddListener(()=>{if(!string.IsNullOrEmpty(selectedPower)){Result(port.Choose(selectedPower));selectedPower=null;view.dialog.SetActive(false);Refresh();}});
            foreach(var p in view.purchases){p.delay=catalog.holdDelay;p.interval=catalog.holdInterval;}
        }
        private void OnEnable() => GameLocalization.Changed+=LanguageChanged;
        private void OnDisable() => GameLocalization.Changed-=LanguageChanged;
        private void LanguageChanged()
        {
            // Static catalog labels update in the same event. Refresh dynamic fields
            // on the next frame, after every label has received the new language.
            languageChanged=true;nextRefresh=0;
        }
        private void RefreshLanguage()
        {
            languageChanged=false;
            offerKey="";
            if(settingsOpen)ShowSettings();
            else if(view.dialog.activeSelf&&(model==null||model.PowerOffer.Count==0))view.dialog.SetActive(false);
            Refresh();
        }
        public void ShowSettings()
        {
            if(model!=null&&model.PowerOffer.Count>0)return;
            if(view.settings!=null){view.dialog.SetActive(false);view.settings.Open(settingsRuntime);return;}
            Show(catalog.Text("settings"),catalog.Text("language.choose"));settingsOpen=true;
            foreach(var code in new[]{"ru","en"})
            {
                var language=code;var button=Instantiate(view.choicePrefab,view.choicesRoot);button.gameObject.SetActive(true);
                button.GetComponentInChildren<TMP_Text>().text=(code==GameLocalization.Language?"[x] ":"")+(code=="ru"?"Русский":"English");
                choices.Add(button);button.onClick.AddListener(()=>GameLocalization.SetLanguage(language));
            }
        }
        private IEnumerable<string> Names(IReadOnlyList<string> ids) { foreach(var id in ids)yield return catalog.Text(id); }
        public void SelectTab(int tab)
        {
            if(model!=null&&model.PowerOffer.Count>0)return;
            bool resetTab=tab==3&&view.reset!=null&&view.reset.Data!=null;
            bool collectionsTab=tab==4&&view.collections!=null&&view.collections.Data!=null;
            if((tab>1&&!resetTab&&!collectionsTab)||tab<0||tab==1&&view.equipment==null){Show(catalog.Text("tab."+tab),catalog.Text("next.phase"));return;}
            SelectedTab=tab;view.panel.gameObject.SetActive(tab==0);
            if(view.equipment!=null)view.equipment.gameObject.SetActive(tab==1);
            if(view.equipmentSwap!=null)view.equipmentSwap.gameObject.SetActive(false);
            if(view.powerChoice!=null)view.powerChoice.gameObject.SetActive(false);
            if(view.powersBrowser!=null)view.powersBrowser.gameObject.SetActive(false);
            if(view.reset!=null)view.reset.gameObject.SetActive(resetTab);
            if(view.collections!=null)view.collections.gameObject.SetActive(collectionsTab);
            if(view.swapResume!=null)view.swapResume.gameObject.SetActive(tab==1&&view.equipmentSwap!=null&&view.equipmentSwap.Data!=null);
            for(int i=0;i<view.tabs.Length;i++)
            {
                var image=view.tabs[i].GetComponent<Image>();var sprite=catalog.Sprite(i==tab?"owner.nav.selected":"owner.nav");
                if(image is UiRoundedPanel skin)
                {if(skin.paletteSprites==null||skin.paletteSprites.Length<10)skin.paletteSprites=new Sprite[10];skin.paletteSprites[0]=sprite;skin.SetPalette(UiPanelPalette.Custom);}
                image.sprite=sprite;image.color=Color.white;
            }
        }
        public bool ShowPowersBrowserPreview(PowersBrowserData data)
        {
            if(view.powersBrowser==null||data==null||model!=null&&model.PowerOffer.Count>0)return false;
            view.powersBrowser.Bind(data);OpenPowersBrowser();return true;
        }
        public bool ShowResetPreview(ResetPanelData data)
        {
            if(view.reset==null||data==null||model!=null&&model.PowerOffer.Count>0)return false;
            view.reset.Bind(data);SelectTab(3);view.dialog.SetActive(false);return true;
        }
        public void OpenPowersBrowser()
        {
            if(model!=null&&model.PowerOffer.Count>0)return;
            if(view.powersBrowser==null||view.powersBrowser.Data==null)
            {Show(catalog.Text("powers"),model==null?"":string.Join("\n",Names(model.OwnedPowers)));return;}
            if(view.powersBrowser.gameObject.activeSelf)return;
            powersReturnSwap=view.equipmentSwap!=null&&view.equipmentSwap.gameObject.activeSelf;
            view.panel.gameObject.SetActive(false);view.equipment?.gameObject.SetActive(false);view.equipmentSwap?.gameObject.SetActive(false);
            view.reset?.gameObject.SetActive(false);
            view.collections?.gameObject.SetActive(false);
            if(view.swapResume!=null)view.swapResume.gameObject.SetActive(false);
            view.powerChoice?.gameObject.SetActive(false);view.dialog.SetActive(false);view.powersBrowser.gameObject.SetActive(true);
        }
        public void ClosePowersBrowser()
        {
            if(model!=null&&model.PowerOffer.Count>0)return;
            if(powersReturnSwap)ResumeEquipmentSwap();else SelectTab(SelectedTab);
        }
        public bool ShowPowerChoicePreview(IReadOnlyList<PowerChoiceCardData> data)
        {
            if(view.powerChoice==null||data==null||model!=null&&model.PowerOffer.Count>0)return false;
            view.powerChoice.Bind(data);SelectTab(0);view.panel.gameObject.SetActive(false);
            view.dialog.SetActive(false);view.powerChoice.gameObject.SetActive(true);return true;
        }
        public bool ShowEquipmentSwap(EquipmentSwapData data)
        {
            if(view.equipmentSwap==null||data==null||model!=null&&model.PowerOffer.Count>0)return false;
            view.equipmentSwap.Bind(data);ResumeEquipmentSwap();return true;
        }
        public void ResumeEquipmentSwap()
        {
            if(view.equipmentSwap==null||view.equipmentSwap.Data==null||model!=null&&model.PowerOffer.Count>0)return;
            SelectTab(1);view.equipment.gameObject.SetActive(false);view.swapResume.gameObject.SetActive(false);
            view.equipmentSwap.gameObject.SetActive(true);
        }
        public void ClearEquipmentSwap()
        {
            if(view.equipmentSwap==null)return;
            view.equipmentSwap.Bind(null);SelectTab(1);
        }
        private void Buy(int index) { if(port==null)return;var fresh=port.Read(mode);var p=fresh.Purchases[index];if(p.Affordable)Result(port.Buy(p.Stat,p.Count)); }
        private void Result(CommandResult r) {view.feedback.text=r.Status==CommandStatus.Applied?"":catalog.Text("error");Refresh();}
        private void Update() {if(languageChanged)RefreshLanguage();if(port!=null&&Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+catalog.refreshSeconds;Refresh();}}
        private void Refresh()
        {
            if(port==null)return;model=port.Read(mode);
            view.collections?.Refresh();
            view.location.text=catalog.Text(model.LocationId);
            view.stage.text=catalog.Text("stage")+" "+model.Stage+" / "+model.StageCount;
            view.battles.text=model.Clears+" / "+model.Required+" "+catalog.Text("battles");
            if(model.IsBoss){view.stage.text=catalog.Text("boss");view.battles.text=catalog.Text("boss."+model.BossPhase)+" "+(model.BossPhase=="fortify"?model.BossBreak+" / "+model.BossBreakRequired:model.BossSeconds.ToString("0.0")+catalog.Text("seconds.short"));}
            view.exp.text=catalog.Text("exp")+" "+UiNumber.Format(model.Exp);view.panelExp.text=UiNumber.Format(model.Exp);
            view.multiplier.text=catalog.Text("exp.multiplier")+" x"+UiNumber.Format(model.ExpMultiplier);
            view.crystals.text=catalog.Text("currency.pending");
            view.powerCount.text=model.OwnedPowers.Count.ToString();view.powerCount.transform.parent.gameObject.SetActive(model.OwnedPowers.Count>0);view.powerNew.SetActive(model.PowerOffer.Count>0);
            view.autoPush.text=catalog.Text("auto.title");view.autoPushState.text=catalog.Text(model.AutoPush?"on":"off");view.autoPushState.color=model.AutoPush?new Color(.04f,.60f,.07f):new Color(.60f,.14f,.1f);
            bool fortify=model.IsBoss&&model.BossPhase=="fortify";view.progress.transform.parent.gameObject.SetActive(fortify);view.stageTrack.SetActive(!fortify);
            for(int i=0;i<view.progressDots.Length;i++)view.progressDots[i].color=i<=model.Progress*4?new Color(.2f,.87f,.17f):new Color(.21f,.35f,.48f);
            view.progress.fillAmount=(float)model.Progress;
            if(model.IsBoss&&model.BossPhase=="fortify")view.progress.fillAmount=model.BossBreakRequired>0?(float)model.BossBreak/model.BossBreakRequired:0;
            for(int i=0;i<3;i++){var panel=view.modes[i].GetComponent<UiRoundedPanel>();panel.SetPalette(mode==new[]{1,10,0}[i]?UiPanelPalette.Blue:UiPanelPalette.Inset);panel.color=Color.white;view.modes[i].GetComponentInChildren<TMP_Text>().color=mode==new[]{1,10,0}[i]?Color.white:catalog.ink;}
            for(int i=0;i<4;i++)
            {var p=model.Purchases[i];view.statValues[i].text=UiNumber.Format(p.Value);view.statGains[i].text="+"+UiNumber.Format(p.Gain);
             view.statPrices[i].text=UiNumber.Format(p.Cost)+" "+catalog.Text("exp");
             if(!p.Affordable)view.statPrices[i].text+="\n"+(p.Count==0?catalog.Text("no.purchases"):catalog.Text("need")+" "+UiNumber.Format(GameNumber.Max(GameNumber.Zero,p.Cost.Subtract(model.Exp)))+" "+catalog.Text("exp"));view.purchases[i].GetComponent<Button>().interactable=p.Affordable;view.purchases[i].allowRepeat=mode==1;}
            var d=model.Derived;
            var values=new[]{UiNumber.Format(d.MinDamage),UiNumber.Format(d.MaxDamage),UiNumber.Format(d.MaxHp),UiNumber.Format(d.RegenPerSecond)+catalog.Text("per.second"),UiNumber.Format(d.Block),UiNumber.Format(d.Accuracy),UiNumber.Format(d.Evasion),d.AttacksPerSecond.ToString("0.00",CultureInfo.InvariantCulture)+catalog.Text("per.second")};
            for(int i=0;i<8;i++)view.derivedValues[i].text=values[i];
            SyncActors();
            if(model.PowerOffer.Count>0)PowerChoice();
        }
        private void Show(string title,string body)
        {
            if(model!=null&&model.PowerOffer.Count>0)return;
            settingsOpen=false;
            ClearChoices();view.dialog.SetActive(true);view.dialogTitle.text=title;view.dialogBody.text=body;
            view.dialogClose.gameObject.SetActive(true);view.dialogConfirm.gameObject.SetActive(false);
        }
        private void ClearChoices(){foreach(var c in choices)Destroy(c.gameObject);choices.Clear();}
        private string offerKey="";
        private void PowerChoice()
        {
            view.settings?.Close();
            var key=string.Join("|",model.PowerOffer);
            if(offerKey==key&&view.dialog.activeSelf)return;
            offerKey=key;selectedPower=null;ClearChoices();view.dialog.SetActive(true);
            view.dialogTitle.text=catalog.Text("choose.power");view.dialogBody.text=catalog.Text("choose.info");
            view.dialogClose.gameObject.SetActive(false);view.dialogConfirm.gameObject.SetActive(true);view.dialogConfirm.interactable=false;
            foreach(var id in model.PowerOffer)
            {var power=id;var button=Instantiate(view.choicePrefab,view.choicesRoot);button.gameObject.SetActive(true);button.GetComponentInChildren<TMP_Text>().text=catalog.Text(power);choices.Add(button);
             button.onClick.AddListener(()=>{selectedPower=power;view.dialogConfirm.interactable=true;foreach(var b in choices)b.image.color=b==button?catalog.blue:catalog.cream;view.dialogBody.text=catalog.Text(power+".description");});}
        }
        private void SyncActors()
        {
            removals.Clear();foreach(var pair in actors){bool found=false;foreach(var a in model.Actors)if(a.Id==pair.Key){found=true;break;}if(!found)removals.Add(pair.Key);}
            foreach(var id in removals){combatFeedback?.FlushActor(id);var a=actors[id];a.visual.gameObject.SetActive(false);a.hud.gameObject.SetActive(false);a.hud.inspect.onClick.RemoveAllListeners();pool.Push(a);actors.Remove(id);}
            int enemySlot=0;
            foreach(var data in model.Actors)
            {
                if(!actors.TryGetValue(data.Id,out var a))
                {a=pool.Count>0?pool.Pop():new ActorBinding{visual=Instantiate(actorPrefab,worldRoot),hud=Instantiate(hudPrefab,view.actorHudLayer)};
                 a.oldHp=data.Hp;a.flash=0;actors.Add(data.Id,a);var binding=a;
                 a.hud.inspect.onClick.AddListener(()=>Show(binding.hud.title.text,binding.hud.hp.text+"\n"+binding.hud.effects.text));}
                a.data=data;a.slot=data.Hero?-1:enemySlot++;
                a.visual.gameObject.SetActive(data.Life!=ActorLifeState.Dead);a.hud.gameObject.SetActive(data.Life!=ActorLifeState.Dead);
                string icon=data.Hero?"hero":catalog.Sprite(data.DefinitionId)!=null?data.DefinitionId:"goblin";
                a.visual.body.sprite=catalog.Sprite(icon);
                a.hud.title.text=data.Hero?catalog.Text("hero"):catalog.Text(data.DefinitionId);
                if(a.hud.title.text==data.DefinitionId)a.hud.title.text=catalog.Text("goblin");
                a.hud.hp.text=UiNumber.Format(data.Hp)+" / "+UiNumber.Format(data.MaxHp);
                a.hud.health.fillAmount=UiNumber.Ratio(data.Hp,data.MaxHp);a.hud.readiness.fillAmount=data.Readiness;a.hud.target.SetActive(data.Target);
                var effects=new List<string>();foreach(var e in data.Effects)effects.Add(catalog.Text(e.Id)+" ×"+e.Stacks+" "+e.Seconds.ToString("0.0")+catalog.Text("seconds.short"));
                if(data.Life==ActorLifeState.Downed)effects.Add(catalog.Text("recovering"));
                a.hud.effects.text=string.Join(" • ",effects);
                for(int i=0;i<a.hud.effectIcons.Length;i++)
                {
                    bool visible=i<data.Effects.Count;a.hud.effectIcons[i].transform.parent.gameObject.SetActive(visible);
                    if(!visible)continue;var effect=data.Effects[i];
                    a.hud.effectIcons[i].sprite=catalog.Sprite(effect.Id)??catalog.Sprite("exp");
                    a.hud.effectCounts[i].text=effect.Stacks+"\n"+effect.Seconds.ToString("0.0")+catalog.Text("seconds.short");
                }
                if(data.Life==ActorLifeState.Downed||data.Life==ActorLifeState.Reviving)a.hud.title.text=catalog.Text("recovering");
                if(combatFeedback!=null&&!combatFeedback.HasEventPort&&data.Hp.CompareTo(a.oldHp)<0)combatFeedback.Observe(data.Id,a.oldHp.Subtract(data.Hp),false,data.Hero);
                a.oldHp=data.Hp;
            }
        }
        private void LateUpdate()
        {
            combatFeedback?.RestoreCamera();
            view.panel.anchorMax=new Vector2(1,catalog.panelTop);view.navigation.anchorMax=new Vector2(1,catalog.navigationHeight);
            if(view.equipment!=null)((RectTransform)view.equipment.transform).anchorMax=new Vector2(1,catalog.panelTop);
            if(view.equipmentSwap!=null)((RectTransform)view.equipmentSwap.transform).anchorMax=new Vector2(1,catalog.panelTop);
            if(view.powerChoice!=null)((RectTransform)view.powerChoice.transform).anchorMax=new Vector2(1,catalog.panelTop);
            if(view.powersBrowser!=null)((RectTransform)view.powersBrowser.transform).anchorMax=new Vector2(1,view.powersBrowser.catalog.panelTop);
            var corners=new Vector3[4];view.battleViewport.GetWorldCorners(corners);
            var rect=new Rect(corners[0],corners[2]-corners[0]);
            foreach(var pair in actors)
            {
                var a=pair.Value;bool hero=a.data.Hero;int col=a.slot%3,row=a.slot/3;
                float x=hero?.20f:.48f+col*.19f;float y=hero?.31f:.26f+row*.49f;
                float jitter=hero?0:catalog.enemyJitter*((a.data.Id%17)/8f-1);
                Vector3 point=new Vector3(rect.x+rect.width*(x+jitter),rect.y+rect.height*y,10);
                var pos=worldCamera.ScreenToWorldPoint(point);pos.z=0;a.visual.transform.position=pos;
                float pixels=rect.height*(hero?.49f:.33f);var sprite=a.visual.body.sprite;
                if(sprite!=null)a.visual.transform.localScale=Vector3.one*(pixels/worldCamera.pixelHeight*(worldCamera.orthographicSize*2)/sprite.bounds.size.y);
                a.visual.body.sortingOrder=20-row;
                var hudPoint=new Vector2(point.x,point.y+pixels*.57f);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(view.actorHudLayer,hudPoint,null,out var local);
                ((RectTransform)a.hud.transform).anchoredPosition=local;
                a.hud.damage.gameObject.SetActive(false);
                bool mild=settingsRuntime!=null&&settingsRuntime.Preferences!=null&&settingsRuntime.Preferences.Current.reduceFlashes;
                a.visual.body.color=Time.unscaledTime<a.flash?(mild?new Color(1,.90f,.88f):new Color(1,.65f,.65f)):Color.white;
            }
        }
        public void PulseActor(ulong id,float seconds){if(actors.TryGetValue(id,out var a))a.flash=Time.unscaledTime+seconds;}
        public bool TryDamageAnchor(ulong id,out Vector3 point){if(actors.TryGetValue(id,out var a)){point=a.hud.damage.transform.position;return true;}point=Vector3.zero;return false;}
        private void OnDestroy(){foreach(var a in actors.Values)if(a.visual!=null)Destroy(a.visual.gameObject);foreach(var a in pool)if(a.visual!=null)Destroy(a.visual.gameObject);}
    }
}
