using System;
using System.Collections.Generic;
using System.Collections;
using System.Linq;
using System.Reflection;
using IBM.Domain;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IBM.Editor.UI
{
    public static class SettingsScreenChecks
    {
        public sealed class MemoryStore:IUserSettingsStore{public string json;public int writes;public string Read()=>json;public void Write(string value){json=value;writes++;}}
        public sealed class PreviewAccount:IGameAccountService
        {
            public AccountConnectionState State{get;private set;}=AccountConnectionState.NotConfigured;
            public AccountProfile Profile{get;private set;}
            public event Action Changed;public int requests;
            public void Set(AccountConnectionState state,string name=null,Texture2D image=null){State=state;Profile=name==null?null:new AccountProfile(name,image);Changed?.Invoke();}
            public void Check(){}public void Connect(){requests++;Set(AccountConnectionState.Connecting);}public void Dispose(){Changed=null;}
        }
        static HeroScreenPresenter Hero=>UnityEngine.Object.FindAnyObjectByType<HeroScreenPresenter>();
        static SettingsWindowPresenter W=>Hero.view.settings;
        static MemoryStore store;static PreviewAccount account;
        static readonly List<object> reports=new List<object>();
        static object interactions,units,regressions,feedbackResult,gestures;
        public static object FeedbackResult=>feedbackResult;
        [InitializeOnLoadMethod] static void Watch()
        {
            EditorApplication.playModeStateChanged+=s=>{if(!SessionState.GetBool("SettingsQA.Auto",false))return;if(s==PlayModeStateChange.EnteredPlayMode)EditorApplication.delayCall+=BindOnce;if(s==PlayModeStateChange.EnteredEditMode){SessionState.SetBool("SettingsQA.Auto",false);store=null;account=null;EquipmentScreenChecks.Restore();}};
            if(EditorApplication.isPlaying&&SessionState.GetBool("SettingsQA.Auto",false))EditorApplication.delayCall+=BindOnce;
        }
        static void BindOnce(){if(store==null)Bind();}
        [MenuItem("IBM/UI/Preview Settings Screen")]
        public static void Preview()
        {if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play first.");if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Save scene first.");EquipmentScreenChecks.Prepare();SessionState.SetBool("SettingsQA.Auto",true);EditorApplication.isPlaying=true;}
        public static void Bind()
        {
            EquipmentScreenChecks.Bind();Hero.view.tabs[0].onClick.Invoke();store=new MemoryStore();account=new PreviewAccount();
            Hero.settingsRuntime.UsePreviewServices(store,account);
            var port=(IHeroScreenPort)typeof(HeroScreenPresenter).GetField("port",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(Hero);
            Hero.Bind(port);GameLocalization.SetLanguage("ru");Hero.ShowSettings();reports.Clear();
        }
        public static void Sample(){GameLocalization.SetLanguage("ru");account.Set(AccountConnectionState.NotConfigured);Hero.ShowSettings();}
        public static void English(){GameLocalization.SetLanguage("en");Hero.ShowSettings();}
        public static void Language(){W.languageOpen.onClick.Invoke();}
        public static void Bottom(){W.scroll.verticalNormalizedPosition=0;}
        public static void Connected(){account.Set(AccountConnectionState.Connected,"QA Google Profile — это не имя героя");}
        public static void LongProfile(){account.Set(AccountConnectionState.Connected,"QA — Очень длинное имя профиля Google Play Games для проверки переноса строк и независимости от имени героя");}
        public static void AccountState(int state){account.Set((AccountConnectionState)state);}
        public static void Narrow(){((RectTransform)W.transform).offsetMax=new Vector2(-Mathf.Max(0,((RectTransform)W.transform).rect.width-680),0);W.Reflow();}
        public static void Normal(){((RectTransform)W.transform).offsetMin=((RectTransform)W.transform).offsetMax=Vector2.zero;W.Reflow();}
        public static object Layout(string label)
        {
            W.Reflow();Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate(W.content.GetComponent<RectTransform>());Canvas.ForceUpdateCanvases();
            var problems=new List<string>();
            foreach(var f in W.fonts)
            {
                var t=f.text;if(!t.gameObject.activeInHierarchy||string.IsNullOrEmpty(t.text))continue;t.ForceMeshUpdate();
                var p=t.GetPreferredValues(t.text,t.rectTransform.rect.width,0);
                if(p.y>t.rectTransform.rect.height+3)problems.Add(t.name+" vertical overflow "+p.y+" > "+t.rectTransform.rect.height);
                if(t.rectTransform.rect.width<1)problems.Add(t.name+" zero width");
            }
            if(W.scroll.content.rect.height<1||W.scroll.viewport.rect.height<1)problems.Add("Empty scroll geometry");
            var result=new{label,language=GameLocalization.Language,width=W.panel.rect.width,height=W.panel.rect.height,content=W.scroll.content.rect.height,viewport=W.scroll.viewport.rect.height,scale=W.Scale,success=problems.Count==0,problems};reports.Add(result);return result;
        }
        static void Require(bool valid,string message){if(!valid)throw new InvalidOperationException(message);}
        static void Click(Button b)
        {var eventData=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};ExecuteEvents.Execute(b.gameObject,eventData,ExecuteEvents.pointerClickHandler);}
        public static object Interactions()
        {
            Sample();var runtime=Hero.settingsRuntime;
            W.volumes[0].value=23;W.volumes[1].value=41;W.toggles[0].isOn=false;W.toggles[1].isOn=true;W.toggles[2].isOn=false;Click(W.numberChoices[0]);
            Require(runtime.Preferences.Current.music==.23f&&runtime.Preferences.Current.sound==.41f,"Volumes did not save");
            Require(runtime.audioManager.musicSource.volume==.23f&&runtime.audioManager.soundSource.volume==.41f,"Audio channel volumes differ");
            var reload=new UserSettingsService(store,new UserSettings());Require(reload.Current.music==.23f&&reload.Current.shake&&!reload.Current.vibration&&!reload.Current.reduceFlashes&&!reload.Current.reducedNumbers,"Settings round trip failed");
            Click(W.closeCross);Require(!W.gameObject.activeSelf,"Cross did not close");Hero.ShowSettings();Require(W.volumes[0].value==23&&W.toggles[1].isOn,"Reopen did not restore real values");
            Click(W.languageOpen);Click(W.languageChoices[1]);Require(GameLocalization.Language=="en"&&W.currentLanguage.text=="English"&&W.languageChecks[1].enabled,"Language selection did not refresh");
            Click(W.languageClose);Require(!W.IsLanguageOpen&&W.gameObject.activeSelf,"Language close hid Settings");
            Click(W.close);Require(!W.gameObject.activeSelf,"Close button did not close");Hero.view.settingsButton.onClick.Invoke();Require(W.gameObject.activeSelf,"Gear did not open Settings");
            account.Set(AccountConnectionState.Disconnected);Click(W.connect);Require(account.requests==1&&account.State==AccountConnectionState.Connecting&&!W.connect.interactable,"Connect/repeat suppression failed");
            account.Set(AccountConnectionState.Error);Require(W.connect.interactable&&W.connectText.text==SettingsWindowPresenter.T("account.retry"),"Retry unavailable");
            account.Set(AccountConnectionState.Connected,"Isolated QA Google name");Require(W.profileName.text=="Isolated QA Google name"&&W.connectedCheck.enabled&&!W.connect.gameObject.activeSelf,"Profile did not bind");
            account.Set(AccountConnectionState.NotConfigured);Require(!W.connect.interactable&&W.profileName.text=="","Unconfigured service faked login");
            var feedback=Hero.combatFeedback;runtime.Preferences.Update(s=>{s.vibration=true;s.shake=true;});int v=feedback.VibrationCount,q=feedback.ShakeCount;feedback.VibrateForTests=()=>{};
            float now=Time.unscaledTime+10;feedback.HeroHit(now);feedback.HeroHit(now+.01f);feedback.HeroHit(now+.02f);Require(feedback.VibrationCount==v+1&&feedback.ShakeCount==q+1,"Feedback cooldown failed");
            feedback.HeroHit(now+runtime.catalog.feedbackCooldown+.01f);Require(feedback.VibrationCount==v+2,"Feedback cooldown never recovers");
            runtime.Preferences.Update(s=>{s.vibration=false;s.shake=false;});feedback.HeroHit(now+2);Require(feedback.VibrationCount==v+2&&feedback.ShakeCount==q+2,"Disabled feedback fired");
            runtime.Preferences.Update(s=>{s.music=.6f;s.sound=.8f;s.vibration=true;s.shake=false;s.reduceFlashes=true;s.reducedNumbers=true;});Sample();
            return interactions=new{success=true,persistence=true,independentAudio=true,immediateLanguage=true,openClose=true,accountStates=true,feedbackThrottle=true,writes=store.writes,authDeviceTest=false};
        }
        public static object RunUnitMethods()
        {
            var assembly=Assembly.Load("IBM.Tests.EditMode");
            var t=assembly.GetType("IBM.Tests.EditMode.SettingsTests",true);var instance=Activator.CreateInstance(t);var passed=new List<string>();
            foreach(var m in t.GetMethods(BindingFlags.Public|BindingFlags.Instance|BindingFlags.DeclaredOnly))
            {if(m.GetParameters().Length!=0)continue;try{m.Invoke(instance,null);passed.Add(m.Name);}catch(TargetInvocationException e){throw e.InnerException;}}
            return units=new{success=true,passed,runner="Direct invocation of NUnit assertion methods in Editor; not the Test Runner"};
        }
        public static object RunCombatRegressions()
        {
            var assembly=Assembly.Load("IBM.Tests.EditMode");
            var t=assembly.GetType("IBM.Tests.EditMode.ArchitectureTests",true);var instance=Activator.CreateInstance(t);var passed=new List<string>();
            foreach(string name in new[]{"OrdinaryAttackTimelineIsPartitionAndSaveInvariant","DownedHeroPausesEnemyClocksAndRevivesAfterExactRecovery","BossFortifyBreakAndTimedExposedContinueAcrossSave","HitTakenReflectAndStatBuffResolveByTierAndExpireAfterSave"})
            {try{t.GetMethod(name).Invoke(instance,null);passed.Add(name);}catch(TargetInvocationException e){throw e.InnerException;}}
            return regressions=new{success=true,passed,runner="Direct invocation of existing NUnit assertion methods"};
        }
        public static object Gestures()
        {
            var es=EventSystem.current;var p=new PointerEventData(es){position=new Vector2(10,10),button=PointerEventData.InputButton.Left};var hits=new List<RaycastResult>();es.RaycastAll(p,hits);
            Require(hits.Count>0&&hits[0].gameObject==W.dimmer.gameObject,"Dimmer did not intercept outside click");
            W.scroll.verticalNormalizedPosition=1;p.position=RectTransformUtility.WorldToScreenPoint(null,W.viewport.position);W.scroll.OnBeginDrag(p);p.position+=Vector2.up*900;W.scroll.OnDrag(p);W.scroll.OnEndDrag(p);
            Require(W.scroll.verticalNormalizedPosition<.01f,"Bottom not reachable by drag");
            p.position=RectTransformUtility.WorldToScreenPoint(null,W.closeCross.transform.position);hits.Clear();es.RaycastAll(p,hits);Require(hits.Count>0&&hits[0].gameObject.GetComponentInParent<Button>()==W.closeCross,"Cross not raycastable");
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,p,ExecuteEvents.pointerClickHandler);Require(!W.gameObject.activeSelf,"Raycast cross click did not close");Hero.ShowSettings();
            return gestures=new{success=true,outsideBlocked=true,dragToBottom=true,raycastCrossClick=true};
        }
        public static void FeedbackCheck(){feedbackResult=new{pending=true};Hero.StartCoroutine(FeedbackRoutine());}
        static IEnumerator FeedbackRoutine()
        {
            var h=Hero;var f=h.combatFeedback;var runtime=h.settingsRuntime;
            var port=(IHeroScreenPort)typeof(HeroScreenPresenter).GetField("port",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(h);
            f.Bind(h,port as ICombatFeedbackPort);
            var data=port.Read(0);ulong id=data.Actors[0].Id;
            var shown=new List<string>();Action<ulong,GameNumber,bool> sink=(actor,n,heal)=>shown.Add(actor+":"+n.ToBoundedDouble()+":"+heal);f.NumberShown+=sink;
            var bindings=(IDictionary)typeof(HeroScreenPresenter).GetField("actors",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(h);var binding=bindings[id];
            var visual=(CombatActorVisual)binding.GetType().GetField("visual").GetValue(binding);
            Vector3 origin=h.worldCamera.transform.localPosition;
            runtime.Preferences.Update(s=>{s.reducedNumbers=false;s.vibration=false;s.shake=false;s.reduceFlashes=true;});
            f.Observe(id,GameNumber.FromInt64(25),false,true);f.Observe(id,GameNumber.FromInt64(7),true,true);
            // Keep the same tint visible across Pipeline compilation stalls; production duration is unchanged.
            h.PulseActor(id,1);
            yield return null;yield return null;
            bool immediate=shown.Contains(id+":25:False")&&shown.Contains(id+":7:True");bool mild=visual.body.color.g>.85f&&visual.body.color.g<1;
            runtime.Preferences.Update(s=>s.reduceFlashes=false);h.PulseActor(id,1);
            yield return null;yield return null;
            bool stronger=visual.body.color.g<.7f;
            yield return new WaitForSecondsRealtime(.3f);
            runtime.Preferences.Update(s=>s.shake=true);f.HeroHit(Time.unscaledTime);
            yield return null;yield return null;
            bool moved=(h.worldCamera.transform.localPosition-origin).sqrMagnitude>1e-9;
            runtime.Preferences.Update(s=>s.shake=false);bool restored=(h.worldCamera.transform.localPosition-origin).sqrMagnitude<1e-9;
            runtime.Preferences.Update(s=>s.reducedNumbers=true);shown.Clear();
            f.Observe(id,GameNumber.FromInt64(10),false,true);f.Observe(id,GameNumber.FromInt64(20),false,true);f.Observe(id,GameNumber.FromInt64(8),true,true);
            yield return new WaitForSecondsRealtime(.58f);
            bool grouped=shown.Contains(id+":30:False")&&shown.Contains(id+":8:True");
            shown.Clear();f.Observe(id,GameNumber.FromInt64(11),false,true);f.FlushActor(id);
            yield return null;yield return null;
            bool flushed=shown.Contains(id+":11:False");f.NumberShown-=sink;
            runtime.Preferences.Update(s=>{s.music=.6f;s.sound=.8f;s.vibration=true;s.shake=false;s.reduceFlashes=true;s.reducedNumbers=true;});
            feedbackResult=new{success=immediate&&mild&&stronger&&moved&&restored&&grouped&&flushed,immediate,separateHealing=immediate,reducedFlash=mild,normalFlash=stronger,shakeMovesCamera=moved,disableRestoresCamera=restored,halfSecondGrouping=grouped,deathFlush=flushed};
        }
        public static void WriteReport()
        {string dir=PathToDocs();System.IO.Directory.CreateDirectory(dir);System.IO.File.WriteAllText(System.IO.Path.Combine(dir,"Settings-Layouts.json"),Newtonsoft.Json.JsonConvert.SerializeObject(new{layouts=reports,interactions,units,regressions,feedback=feedbackResult,gestures,androidDeviceTest=false},Newtonsoft.Json.Formatting.Indented));}
        static string PathToDocs()=>System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath,"../../../Docs/UI/Verification"));
    }
}
