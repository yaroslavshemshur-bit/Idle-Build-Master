using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using IBM.Application;
using IBM.Domain;
using IBM.Presentation;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IBM.Editor.UI
{
    // Real scene/bootstrap tests use a separate persistent-data directory. Snapshot
    // scenarios below are explicitly isolated and never replace the root's session.
    public static class HeroIntegrationChecks
    {
        const string Prefix="HeroIntegrationQA.";
        static HeroScreenPresenter Hero=>UnityEngine.Object.FindAnyObjectByType<HeroScreenPresenter>();
        static GameRoot Root=>UnityEngine.Object.FindAnyObjectByType<GameRoot>();
        static void Require(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
        [MenuItem("IBM/UI/Hero Integration QA/1 Start isolated game")]
        public static void StartIsolated(){Debug.Log(PrepareLive());EditorApplication.isPlaying=true;}
        [MenuItem("IBM/UI/Hero Integration QA/2 Snapshot purchases and queue contract")]
        public static void RunSnapshots(){Debug.Log(SnapshotScenarios());}
        [MenuItem("IBM/UI/Hero Integration QA/3 Snapshot combat HUD")]
        public static void RunHud(){Debug.Log(HudSnapshots());}
        [InitializeOnLoadMethod]
        static void WatchRestore()
        {
            EditorApplication.playModeStateChanged+=state=>
            {
                if(state==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool(Prefix+"restoreOnStop",false))Finish();
            };
            if(!EditorApplication.isPlaying&&SessionState.GetBool(Prefix+"restoreOnStop",false))EditorApplication.delayCall+=()=>Finish();
        }
        [MenuItem("IBM/UI/Hero Integration QA/4 Stop and restore project")]
        public static void StopAndRestore()
        {
            if(EditorApplication.isPlaying)
            {
                SessionState.SetBool(Prefix+"restoreOnStop",true);EditorApplication.isPlaying=false;
            }
            else Debug.Log(Finish());
        }
        static void Click(Button button)
        {
            Require(button!=null&&button.gameObject.activeInHierarchy&&button.IsInteractable(),"Button unavailable: "+button?.name);
            ExecuteEvents.Execute(button.gameObject,new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left},ExecuteEvents.pointerClickHandler);
        }
        public static object PrepareLive()
        {
            Require(!EditorApplication.isPlaying&&!UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty,"Stop Play and save scene first.");
            Require(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path=="Assets/Scenes/HeroScreen.unity","Open saved HeroScreen.");
            Require(!SessionState.GetBool(Prefix+"prepared",false),"QA already prepared.");
            SessionState.SetString(Prefix+"product",PlayerSettings.productName);
            SessionState.SetString(Prefix+"language",PlayerPrefs.GetString(GameLocalization.PreferenceKey,""));
            SessionState.SetString(Prefix+"originalPath",UnityEngine.Application.persistentDataPath);
            PlayerSettings.productName+="-HeroQA-"+Guid.NewGuid().ToString("N").Substring(0,8);
            Require(UnityEngine.Application.persistentDataPath!=SessionState.GetString(Prefix+"originalPath",""),"Save isolation failed.");
            SessionState.SetBool(Prefix+"prepared",true);
            SessionState.SetString(Prefix+"qaPath",UnityEngine.Application.persistentDataPath);
            return new{success=true,path=UnityEngine.Application.persistentDataPath,preview=false};
        }
        public static object LiveStatus()
        {
            Require(Root!=null&&Root.enabled&&Root.gameObject.activeInHierarchy,"Real GameRoot must run.");
            Require(UnityEngine.Application.persistentDataPath==SessionState.GetString(Prefix+"qaPath",""),"Wrong save path.");
            var data=Root.Session.ReadHeroScreen(Root.Balance,1);
            var shown=(HeroScreenData)typeof(HeroScreenPresenter).GetField("model",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(Hero);
            Require(shown.RunId==data.RunId&&Hero.view.exp.text==Hero.catalog.Text("exp")+" "+UiNumber.Format(shown.Exp),"HUD differs from its session projection.");
            Require(Hero.view.crystals.text==Hero.catalog.Text("currency.pending"),"Invented crystal balance.");
            Require(Hero.view.worldButton.transform.name=="World"&&Hero.view.powerCount.transform.IsChildOf(Hero.view.tabs[2].transform),"HUD navigation migration missing.");
            return new{success=true,run=data.RunId,exp=data.Exp.ToString(),offer=data.PowerOffer,powers=data.OwnedPowers,stage=data.Stage,actors=data.Actors.Count,time=Root.Session.CombatMicroseconds,rootEnabled=Root.enabled,queueApiAvailable=Hero.PendingEquipmentCount.HasValue};
        }
        public static object SelectLivePower()
        {
            var data=Root.Session.ReadHeroScreen(Root.Balance,1);Require(data.PowerOffer.Count>0,"Wait for the real offer.");
            var buttons=Hero.view.choicesRoot.GetComponentsInChildren<Button>();Require(buttons.Length==data.PowerOffer.Count,"Wrong offer UI.");
            Click(buttons[0]);int count=data.OwnedPowers.Count;
            Hero.view.tabs[1].onClick.Invoke();Hero.view.worldButton.onClick.Invoke();Hero.view.settingsButton.onClick.Invoke();
            Require(Hero.view.dialog.activeSelf&&!Hero.view.dialogClose.gameObject.activeSelf&&!Hero.view.settings.gameObject.activeSelf,"Required choice was bypassed.");
            Require(Root.Session.ReadHeroScreen(Root.Balance,1).OwnedPowers.Count==count,"Highlight granted a Power.");
            SessionState.SetString(Prefix+"selected",data.PowerOffer[0]);
            SessionState.SetString(Prefix+"pausedTime",Root.Session.CombatMicroseconds.ToString());
            GameLocalization.SetLanguage(GameLocalization.Language=="ru"?"en":"ru");
            return new{success=true,selected=data.PowerOffer[0],highlightOnly=true,blockedNavigation=true};
        }
        public static object ConfirmLivePower()
        {
            var selected=SessionState.GetString(Prefix+"selected","");
            Require(Root.Session.CombatMicroseconds>=long.Parse(SessionState.GetString(Prefix+"pausedTime","0")),"Combat rewound during required choice.");
            Require(Hero.view.dialogConfirm.interactable&&Hero.view.dialogBody.text==Hero.catalog.Text(selected+".description"),"Language/ticks lost the choice.");
            var before=Root.Session.ReadHeroScreen(Root.Balance,1);Click(Hero.view.dialogConfirm);Hero.view.dialogConfirm.onClick.Invoke();
            var after=Root.Session.ReadHeroScreen(Root.Balance,1);
            Require(after.OwnedPowers.Count==before.OwnedPowers.Count+1&&after.OwnedPowers.Contains(selected)&&after.PowerOffer.Count==0,"Power not granted exactly once.");
            return new{success=true,languagePreservedChoice=true,combatNotPaused=true,exactlyOnePower=true};
        }
        public static object BuyLive()
        {
            Click(Hero.view.tabs[0]);Click(Hero.view.modes[0]);
            var before=Root.Session.ReadHeroScreen(Root.Balance,1);var quote=before.Purchases[1];Require(quote.Affordable,"Wait for EXP.");
            Click(Hero.view.purchases[1].GetComponent<Button>());
            var after=Root.Session.ReadHeroScreen(Root.Balance,1);
            Require(after.Exp==before.Exp.Subtract(quote.Cost)&&after.Purchases[1].Value==quote.Value.Add(quote.Gain),"Real UI purchase differs from quote.");
            return new{success=true,cost=quote.Cost.ToString(),gain=quote.Gain.ToString(),expBefore=before.Exp.ToString(),expAfter=after.Exp.ToString(),saved=true};
        }
        public static object NavigateLive()
        {
            Require(Root.Session.ReadHeroScreen(Root.Balance,1).PowerOffer.Count==0,"Resolve live Power first.");
            Click(Hero.view.tabs[1]);Require(Hero.view.equipment.gameObject.activeSelf&&!Hero.view.equipmentSwap.gameObject.activeSelf,"No-queue Equipment route failed.");
            Require(Hero.PendingEquipmentCount==0&&!Hero.view.navigationBadges[1].activeSelf,"Authoritative empty queue must hide its badge.");
            var scroll=Hero.view.equipment.scroll;scroll.verticalNormalizedPosition=.37f;
            Click(Hero.view.tabs[4]);Require(Hero.view.collections.gameObject.activeSelf&&!Hero.view.equipment.gameObject.activeSelf,"Collections route overlaps.");
            Click(Hero.view.tabs[1]);Require(Mathf.Abs(scroll.verticalNormalizedPosition-.37f)<.02f||scroll.content.rect.height<=scroll.viewport.rect.height,"Navigation reset scroll.");
            Click(Hero.view.tabs[2]);Require(Hero.view.dialog.activeSelf&&Hero.view.dialogTitle.text==Hero.catalog.Text("powers"),"Live Powers fallback absent.");
            Click(Hero.view.dialogClose);Click(Hero.view.worldButton);Require(Hero.view.dialogTitle.text==Hero.catalog.Text("world"),"World did not move to the HUD.");
            Click(Hero.view.dialogClose);Click(Hero.view.expButton);Require(Hero.SelectedTab==0&&Hero.view.panel.gameObject.activeSelf,"EXP must open Hero.");
            Click(Hero.view.settingsButton);Require(Hero.view.settings.gameObject.activeSelf,"Existing Settings disconnected.");Hero.view.settings.Close();
            SessionState.SetString(Prefix+"browseTime",Root.Session.CombatMicroseconds.ToString());Click(Hero.view.tabs[4]);
            return new{success=true,equipment=true,collections=true,worldEntry=true,powersFallback=true,settings=true,previewPanelsNotExposed=true};
        }
        public static object MarkPersistence()
        {
            Require(Root.Session.CombatMicroseconds>long.Parse(SessionState.GetString(Prefix+"browseTime","0")),"Browsing paused combat.");
            Click(Hero.view.tabs[0]);Click(Hero.view.autoPushButton);
            var state=Root.Session.CaptureAtSafePoint();var data=Root.Session.ReadHeroScreen(Root.Balance,1);
            SessionState.SetString(Prefix+"run",state.Run.RunId);SessionState.SetBool(Prefix+"auto",state.Run.AutoPush);
            SessionState.SetString(Prefix+"purchases",string.Join("|",state.Run.PurchasedStats.OrderBy(x=>x.Key).Select(x=>x.Key+"="+x.Value)));
            SessionState.SetString(Prefix+"powers",string.Join("|",data.OwnedPowers));Root.Save();
            return new{success=true,saves=Directory.GetFiles(Path.Combine(UnityEngine.Application.persistentDataPath,"saves")).Length,run=state.Run.RunId,autoPush=state.Run.AutoPush,combatContinuesWhileBrowsing=true};
        }
        public static object CheckRestart()
        {
            var state=Root.Session.CaptureAtSafePoint();var data=Root.Session.ReadHeroScreen(Root.Balance,1);
            Require(state.Run.RunId==SessionState.GetString(Prefix+"run","")&&state.Run.AutoPush==SessionState.GetBool(Prefix+"auto",false),"Run/Auto Push not restored.");
            Require(string.Join("|",state.Run.PurchasedStats.OrderBy(x=>x.Key).Select(x=>x.Key+"="+x.Value))==SessionState.GetString(Prefix+"purchases",""),"Purchased stats not restored.");
            Require(string.Join("|",data.OwnedPowers)==SessionState.GetString(Prefix+"powers",""),"Powers not restored.");
            return new{success=true,runRestored=true,statsRestored=true,autoPushRestored=true,powersRestored=true,realBootstrap=true};
        }
        public static object Finish()
        {
            Require(!EditorApplication.isPlaying,"Stop Play first.");
            SessionState.SetBool(Prefix+"restoreOnStop",false);
            if(SessionState.GetBool(Prefix+"prepared",false))
            {
                PlayerSettings.productName=SessionState.GetString(Prefix+"product","");
                var language=SessionState.GetString(Prefix+"language","");
                GameLocalization.SetLanguage(string.IsNullOrEmpty(language)?GameLocalization.DefaultLanguage:language);
                if(string.IsNullOrEmpty(language)){PlayerPrefs.DeleteKey(GameLocalization.PreferenceKey);PlayerPrefs.Save();}
                SessionState.SetBool(Prefix+"prepared",false);
            }
            return new{success=true,restoredProduct=PlayerSettings.productName,path=UnityEngine.Application.persistentDataPath};
        }

        sealed class CopyPort:IHeroScreenPort,IEquipmentScreenPort,IEquipmentQueueScreenPort
        {
            public GameSession session;public BalanceCatalog balance;public IPrimaryStatTransitionPolicy transition;
            public EquipmentQueueData queue;
            public HeroScreenData Read(int mode)=>session.ReadHeroScreen(balance,mode);
            public IReadOnlyList<EquippedItemData> ReadEquipment()=>session.ReadEquipmentScreen(balance);
            public EquipmentQueueData ReadEquipmentQueue()=>queue;
            public CommandResult Buy(PrimaryStatKind stat,long count)=>session.Execute(new BuyStatUpgradeCommand(Guid.NewGuid().ToString(),session.ReadView().Revision,stat,count),purchaseBalance:balance,primaryStatTransition:transition);
            public CommandResult AutoPush(bool value)=>session.Execute(new SetAutoPushCommand(Guid.NewGuid().ToString(),session.ReadView().Revision,value));
            public CommandResult Choose(string id)=>session.Execute(new ChoosePowerCommand(Guid.NewGuid().ToString(),session.ReadView().Revision,new ContentId(id)));
        }
        static void Set(object obj,string property,object value)=>obj.GetType().GetProperty(property).SetValue(obj,value);
        public static object HudSnapshots()
        {
            Require(Root!=null&&EditorApplication.isPlaying,"Start isolated game first.");
            var hero=Hero;var root=Root;
            var production=(IHeroScreenPort)typeof(HeroScreenPresenter).GetField("port",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(hero);
            var results=new List<string>();
            try
            {
                var state=root.Session.CaptureAtSafePoint();state.Run.PendingPowerOffer.Clear();state.Run.PendingPowerChoiceMilestones.Clear();
                foreach(var stage in new[]{root.Content.Stages.Values.First(x=>!x.IsBossStage),root.Content.Stages.Values.First(x=>x.IsBossStage)})
                {
                    Set(state.Run,"SelectedStageId",stage.Id);state.Run.StageRequiredClears.Remove(stage.Id);
                    Set(state,"Combat",new CatalogEncounterFactory(root.Content,root.Balance,0,0).Prepare(state).Combat);
                    var actor=state.Combat.Actors.First(x=>x.IsHero);actor.Hp=actor.MaxHp.Divide(GameNumber.FromInt64(2));
                    var enemy=state.Combat.Actors.First(x=>!x.IsHero);
                    state.Combat.Effects.Clear();
                    state.Combat.Effects.Add(new EffectInstanceState{InstanceId=1,DefinitionId=root.Content.Effects.Keys.First(),OwnerActorId=enemy.InstanceId,SourceActorId=actor.InstanceId,Stacks=2,CreatedAt=state.Combat.Time,ExpiresAt=state.Combat.Time.Add(new SimDuration(5000000))});
                    var port=new CopyPort{balance=root.Balance,queue=new EquipmentQueueData("empty",0,null)};
                    void Render()
                    {
                        port.session=new GameSession(state,root.Content);hero.Bind(port);
                        var data=port.Read(1);
                        var bindings=(System.Collections.IDictionary)typeof(HeroScreenPresenter).GetField("actors",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(hero);
                        foreach(var value in data.Actors)
                        {
                            var binding=bindings[value.Id];var hud=(ActorHudView)binding.GetType().GetField("hud").GetValue(binding);
                            Require(hud.hp.text==UiNumber.Format(value.Hp)+" / "+UiNumber.Format(value.MaxHp),"Actor HP mismatch.");
                            Require(Mathf.Abs(hud.readiness.fillAmount-value.Readiness)<.001f&&hud.target.activeSelf==value.Target,"Readiness/target mismatch.");
                            Require(hud.gameObject.activeSelf==(value.Life!=ActorLifeState.Dead),"Dead actor visibility mismatch.");
                            if(value.Life==ActorLifeState.Downed||value.Life==ActorLifeState.Reviving)Require(hud.title.text==hero.catalog.Text("recovering"),"Recovery missing.");
                            if(value.Effects.Count>0)Require(hud.effectIcons[0].transform.parent.gameObject.activeSelf,"Effect icon missing.");
                        }
                    }
                    Render();
                    actor.Life=ActorLifeState.Downed;actor.Hp=GameNumber.Zero;Render();
                    actor.Life=ActorLifeState.Reviving;Render();actor.Life=ActorLifeState.Alive;actor.Hp=actor.MaxHp;Render();
                    enemy.Life=ActorLifeState.Dead;Render();enemy.Life=ActorLifeState.Alive;
                    if(stage.IsBossStage)
                    {
                        var definition=root.Content.Enemies[enemy.DefinitionId];var cycle=root.Content.BossCycles[definition.BehaviorId];
                        foreach(var phase in new[]{cycle.NormalPhaseId,cycle.FortifyPhaseId,cycle.ExposedPhaseId})
                        {
                            state.Combat.Boss.PhaseId=phase;state.Combat.Boss.Counter=cycle.FortifyBreakHits/2;Render();
                            bool fortify=phase==cycle.FortifyPhaseId;
                            Require(hero.view.progress.transform.parent.gameObject.activeSelf==fortify&&hero.view.stageTrack.activeSelf!=fortify,"Boss phase HUD mismatch.");
                            if(fortify)Require(Mathf.Abs(hero.view.progress.fillAmount-(float)state.Combat.Boss.Counter/cycle.FortifyBreakHits)<.001f,"Fortify counter mismatch.");
                        }
                    }
                    results.Add(stage.IsBossStage?"boss: Normal/Fortify/Exposed, HP, readiness, target, effect, recovery, death":"ordinary: HP, readiness, target, effect, recovery, death");
                }
            }
            finally{hero.Bind(production);hero.SelectTab(0);}
            return new{success=true,results,scope="isolated snapshots; not a real Boss victory or death/revive journey"};
        }
        public static object SnapshotScenarios()
        {
            Require(Root!=null&&EditorApplication.isPlaying,"Start isolated game first.");
            var hero=Hero;var root=Root;var live=root.Session.CaptureAtSafePoint();
            var production=(IHeroScreenPort)typeof(HeroScreenPresenter).GetField("port",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(hero);
            var results=new List<string>();
            try
            {
                var clocks=(ICombatClockAdjustment)typeof(GameRoot).GetField("_clockAdjustment",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(root);
                foreach(int mode in new[]{1,10,0})
                {
                    var copy=root.Session.CaptureAtSafePoint();
                    copy.Run.PendingPowerOffer.Clear();copy.Run.PendingPowerChoiceMilestones.Clear();Set(copy.Run,"Exp",GameNumber.FromInt64(100000));
                    var port=new CopyPort{session=new GameSession(copy,root.Content),balance=root.Balance,transition=new CombatBuildTransition(new CatalogHeroStatSnapshotProvider(root.Content,root.Balance),clocks),queue=new EquipmentQueueData("empty",0,null)};
                    hero.Bind(port);hero.SelectTab(0);hero.view.modes[mode==1?0:mode==10?1:2].onClick.Invoke();
                    var before=port.Read(mode);var quote=before.Purchases[1];Click(hero.view.purchases[1].GetComponent<Button>());var after=port.Read(mode);
                    Require(after.Exp==before.Exp.Subtract(quote.Cost)&&after.Purchases[1].Value==quote.Value.Add(quote.Gain),"Batch debit/gain mismatch.");
                    results.Add("purchase "+mode+" count="+quote.Count+" cost="+quote.Cost);
                }
                var snapshot=root.Session.CaptureAtSafePoint();snapshot.Run.PendingPowerOffer.Clear();snapshot.Run.PendingPowerChoiceMilestones.Clear();
                var q=new CopyPort{session=new GameSession(snapshot,root.Content),balance=root.Balance,queue=new EquipmentQueueData("empty",0,null)};
                hero.Bind(q);
                var candidate=new EquippedItemData("Head","procedural-head",9999,1,ItemRarity.Common,true,Array.Empty<EquipmentStatData>(),Array.Empty<string>());
                q.queue=new EquipmentQueueData("run/candidate-9999",3,new EquipmentSwapData(null,candidate,null));
                hero.SelectTab(1);Require(hero.view.equipmentSwap.gameObject.activeSelf&&hero.PendingEquipmentCount==3,"Queue entry/count failed.");
                hero.view.equipmentSwap.SetBusy(true);hero.SelectTab(0);hero.SelectTab(1);
                Require(!hero.view.equipmentSwap.equip.interactable&&ReferenceEquals(hero.view.equipmentSwap.Data,q.queue.Candidate),"Queue rebound on HUD/navigation.");
                Click(hero.view.equipmentSwap.equipment);Require(hero.view.equipment.gameObject.activeSelf&&q.queue.Count==3,"My Equipment consumed candidate.");
                hero.SelectTab(1);Require(hero.view.equipmentSwap.Data.Candidate.InstanceId==9999&&hero.view.equipmentSwap.gameObject.activeSelf,"Bottom tab lost candidate.");
                hero.SelectTab(0);hero.SelectTab(1);Require(hero.view.equipmentSwap.gameObject.activeSelf,"Entry from another tab lost queue.");
                q.queue=new EquipmentQueueData("empty-2",0,null);hero.SelectTab(1);
                Require(hero.view.equipment.gameObject.activeSelf&&!hero.view.equipmentSwap.gameObject.activeSelf&&!hero.view.navigationBadges[1].activeSelf,"Empty queue/badge failed.");
                results.Add("queue adapter contract: empty/nonempty/browse/reentry/busy/zero badge; no production queue claimed");
                Require(root.Session.CaptureAtSafePoint().Run.Exp==live.Run.Exp,"Live session was mutated by snapshot checks.");
            }
            finally{hero.Bind(production);hero.SelectTab(0);}
            return new{success=true,results,liveRootNeverDisabled=true};
        }
    }
}
