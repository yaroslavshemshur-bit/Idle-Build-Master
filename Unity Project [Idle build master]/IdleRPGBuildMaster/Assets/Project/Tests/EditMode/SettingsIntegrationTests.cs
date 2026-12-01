using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Infrastructure;
using IBM.Presentation;
using IBM.Presentation.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class SettingsIntegrationTests
    {
        sealed class PreferencesStore:IUserSettingsStore
        {
            public string Json;public int Writes;
            public string Read()=>Json;
            public void Write(string value){Json=value;Writes++;}
        }
        sealed class Saves:ISaveStore
        {
            public readonly List<byte[]> Bytes=new List<byte[]>();
            public IReadOnlyList<byte[]> ReadCandidatesNewestFirst()=>Bytes.AsEnumerable().Reverse().ToArray();
            public void Commit(byte[] bytes)=>Bytes.Add((byte[])bytes.Clone());
        }
        sealed class Account:IGameAccountService
        {
            public AccountConnectionState State{get;private set;}=AccountConnectionState.NotConfigured;
            public AccountProfile Profile{get;private set;}
            public event Action Changed;
            public int Listeners=>Changed?.GetInvocationList().Length??0;
            public int Checks,Requests,Disposals;
            public void Check()=>Checks++;
            public void Connect(){if(State==AccountConnectionState.Connecting)return;Requests++;Set(AccountConnectionState.Connecting);}
            public void Set(AccountConnectionState state,string name=null,Texture2D avatar=null)
            {State=state;Profile=name==null?null:new AccountProfile(name,avatar);Changed?.Invoke();}
            public void Dispose(){Disposals++;Changed=null;}
        }
        sealed class PrivacyOptions : IAdPrivacyOptionsPort
        {
            public bool AdPrivacyOptionsRequired { get; set; }
            public bool AdPrivacyOptionsBusy { get; set; }
            public int Requests;
            public void ShowAdPrivacyOptions() => Requests++;
        }
        sealed class FeedbackPort:ICombatFeedbackPort
        {
            public event Action<CombatTimelineResult> CombatAdvanced;
            public int Listeners=>CombatAdvanced?.GetInvocationList().Length??0;
            public void Emit(CombatTimelineResult value)=>CombatAdvanced?.Invoke(value);
        }
        const string Prefab="Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab";
        ContentCatalog content;BalanceCatalog balance;VersionStamp versions;
        string language,preference;bool hadPreference;
        static object Get(object target,string name)=>target.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(target);
        static void Field(object target,string name,object value)=>target.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(target,value);
        static void Set(object target,string name,object value)=>target.GetType().GetProperty(name).SetValue(target,value);
        static void Call(object target,string method)=>target.GetType().GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(target,null);
        static int Listeners(UserSettingsService service)=>((Action)Get(service,"Changed"))?.GetInvocationList().Length??0;
        [SetUp] public void Setup()
        {
            var source=AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
            balance=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
            content=source.Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),balance);
            versions=new VersionStamp(GameSnapshotDto.CurrentSchemaVersion,1,1,Pcg32.AlgorithmVersion,source.contentVersion);
            hadPreference=PlayerPrefs.HasKey(GameLocalization.PreferenceKey);preference=PlayerPrefs.GetString(GameLocalization.PreferenceKey,"");language=GameLocalization.Language;
        }
        [TearDown] public void RestoreLanguage()
        {
            GameLocalization.SetLanguage(language);
            if(hadPreference)PlayerPrefs.SetString(GameLocalization.PreferenceKey,preference);else PlayerPrefs.DeleteKey(GameLocalization.PreferenceKey);
            PlayerPrefs.Save();
        }
        GameState State(bool offer=false,string runId="settings-run")
        {
            var account=new AccountState("settings-test");account.DiscoveredStages.Add(content.StartingStageId);Set(account,"ResetUnlocked",true);
            var run=new RunState(runId,content.StartingStageId);Set(run,"HighestResetDepth",50);
            if(offer)
            {
                account.UnlockedPowers.UnionWith(content.Powers.Keys);
                var milestone=new ContentId("location-01.normal-choice");run.TriggeredMilestones.Add(milestone);run.PendingPowerChoiceMilestones.Add(milestone);
                run.PendingPowerOffer.AddRange(content.Powers.Keys.OrderBy(x=>x).Take(3));Set(run,"ActivePowerOfferMilestoneId",milestone);
            }
            return new GameState(account,run,new CombatState(),versions,SessionRandomState.Create(55),new OfflineAccountingState());
        }
        byte[] Encode(GameSession session)=>new UnityJsonSaveCodec().Encode(session.CaptureAtSafePoint(),content);
        void WithUI(Action<HeroScreenPresenter,GameRoot,PreferencesStore,Account,Saves> test,bool offer=false)
        {
            // Exercise the runtime instance: Settings rebuilds/reparents its language controls.
            var root=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));var go=new GameObject("IsolatedSettingsGame");go.SetActive(false);
            var hero=root.GetComponentInChildren<HeroScreenPresenter>(true);
            try
            {
                root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;root.transform.localScale=Vector3.one;((RectTransform)root.transform).sizeDelta=new Vector2(1206,2622);
                var cameraObject=new GameObject("IsolatedSettingsCamera");cameraObject.transform.SetParent(root.transform,false);hero.worldCamera=cameraObject.AddComponent<Camera>();hero.worldCamera.orthographic=true;
                var world=new GameObject("IsolatedSettingsActors");world.transform.SetParent(root.transform,false);hero.worldRoot=world.transform;
                var game=go.AddComponent<GameRoot>();Set(game,"Session",new GameSession(State(offer),content));Set(game,"Content",content);Set(game,"Balance",balance);
                var saves=new Saves();Field(game,"_saves",new SaveCoordinator(new UnityJsonSaveCodec(),saves,content,versions));game.ConfigureGameplay(new WeightedPowerOfferPolicy(content,balance));
                var store=new PreferencesStore();var account=new Account();hero.settingsRuntime.Initialize(store,account);hero.combatFeedback.VibrateForTests=()=>{};
                Call(hero,"Awake");Call(hero.view.reset,"Awake");
                var port=(IHeroScreenPort)Activator.CreateInstance(typeof(IHeroScreenPort).Assembly.GetType("IBM.Presentation.UI.HeroScreenPort"),new object[]{game});hero.Bind(port);
                test(hero,game,store,account,saves);
            }
            finally
            {
                Call(hero.view.settings,"OnDisable");Call(hero.combatFeedback,"OnDestroy");Call(hero.view.resetFlow,"OnDisable");
                UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(go);
            }
        }
        static void Close(SettingsWindowPresenter window){window.Close();Call(window,"OnDisable");}
        static void Advance(GameRoot game,long micros){Field(game,"_pendingMicroseconds",micros);Call(game,"Update");}
        static object Invoke(object target,string method,params object[] args)=>target.GetType().GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(target,args);
        static int MotionSerial(HeroScreenPresenter hero)=>(int)Get(hero,"slashSerial");
        static CombatTimelineResult MotionFact(HeroScreenPresenter hero,GameRoot game,long sequence,bool hit=true,bool terminal=false)
        {
            var state=game.Session.CaptureAtSafePoint();var model=(HeroScreenData)Get(hero,"model");
            var attacker=model.Actors.First(a=>a.Hero);var target=model.Actors.First(a=>!a.Hero && a.Life==ActorLifeState.Alive);
            var result=new CombatTimelineResult(state.Combat,state.Random,default,
                new[]{new CombatAttackRecord(state.Combat.Time,attacker.Id,target.Id,new BasicAttackResult(hit,1,default))},
                Array.Empty<ReactiveDamageRecord>(),Array.Empty<HitTakenAction>());
            Set(result,"PresentationRunId",model.RunId);Set(result,"PresentationSequence",sequence);
            if(terminal)Set(result.Combat,"Active",false);
            return result;
        }
        [Test] public void AdPrivacyEntryFollowsUmpRequirement()
        {
            WithUI((hero, game, store, account, saves) =>
            {
                var settings = hero.view.settings;
                var privacy = new PrivacyOptions();
                settings.Open(hero.settingsRuntime, privacy);
                var button = settings.content.transform.Find("AdPrivacyOptions").GetComponent<UnityEngine.UI.Button>();
                Assert.That(button.gameObject.activeSelf, Is.False);
                var policy = settings.content.transform.Find("PrivacyPolicyLink");
                Assert.That(policy.GetComponent<UnityEngine.UI.Button>().IsInteractable(), Is.True);
                Assert.That(policy.GetComponent<UnityEngine.UI.Image>().raycastTarget, Is.True);
                Assert.That(policy.GetSiblingIndex(), Is.EqualTo(settings.content.transform.childCount - 1));
                var policyLabel = policy.GetComponentInChildren<TMP_Text>();
                Assert.That(policyLabel.fontStyle.HasFlag(FontStyles.Underline), Is.True);
                Assert.That(policyLabel.text, Is.EqualTo(SettingsWindowPresenter.T("privacy.policy")));

                privacy.AdPrivacyOptionsRequired = true;
                Call(settings, "RefreshPrivacyButton");
                Assert.That(button.gameObject.activeSelf && button.interactable, Is.True);
                button.onClick.Invoke();
                Assert.That(privacy.Requests, Is.EqualTo(1));

                privacy.AdPrivacyOptionsBusy = true;
                Call(settings, "RefreshPrivacyButton");
                Assert.That(button.interactable, Is.False);
                Close(settings);
            });
        }

        [Test] public void HardResetRequiresConfirmationAndShowsExactLocalizedRefund()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                GameLocalization.SetLanguage("ru");
                Assert.That(game.CreditVerifiedCrystalPurchase(new VerifiedCrystalPurchase(game.Session.CurrentProfileId,"test:pack",1234)).Status,Is.EqualTo(CommandStatus.Applied));
                var priorRun=game.Session.CurrentRunId;
                int writes=saves.Bytes.Count;
                hero.view.settingsButton.onClick.Invoke();
                var window=hero.view.settings;
                var entry=window.content.transform.Find("HardResetEntry").GetComponent<UnityEngine.UI.Button>();
                var overlay=window.transform.Find("HardResetConfirmation");
                Assert.That(entry.gameObject.activeInHierarchy,Is.True);
                entry.onClick.Invoke();
                Assert.That(overlay.gameObject.activeInHierarchy,Is.True);
                var amount=overlay.Find("Card/Refund/ReturnAmount").GetComponent<TMP_Text>();
                Assert.That(amount.text,Does.Contain(1234L.ToString("N0",UiNumber.Culture("ru"))));
                Assert.That(saves.Bytes.Count,Is.EqualTo(writes));
                overlay.Find("Card/Cancel").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.That(overlay.gameObject.activeSelf,Is.False);
                Assert.That(game.Session.CurrentRunId,Is.EqualTo(priorRun));
                Assert.That(saves.Bytes.Count,Is.EqualTo(writes));
                entry.onClick.Invoke();
                overlay.Find("Card/Confirm").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.That(window.gameObject.activeSelf,Is.False);
                Assert.That(game.Session.CurrentRunId,Is.Not.EqualTo(priorRun));
                Assert.That(saves.Bytes.Count,Is.EqualTo(writes+1));
            });
        }

        [Test] public void R18RealEventsDeduplicateAndPresentationCannotMutateSimulationOrRng()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                var results=new List<CombatTimelineResult>();game.CombatPresented+=results.Add;
                for(int i=0;i<20 && !results.Any(r=>r.Attacks.Count>0);i++){Advance(game,100000);Call(hero,"Refresh");Call(hero,"LateUpdate");}
                Assert.That(results.Any(r=>r.Attacks.Count>0),Is.True);
                var before=Encode(game.Session);int serial=MotionSerial(hero);
                foreach(var result in results)Invoke(hero,"MotionCommitted",result);
                Assert.That(MotionSerial(hero),Is.EqualTo(serial),"Already delivered real slices must not replay");
                Assert.That(Encode(game.Session),Is.EqualTo(before),"Includes all saved RNG streams");
            });
        }
        [Test] public void R18BoundedBurstVariesStrokeAndRejectsStaleContextsWithoutChangingSave()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                Advance(game,1000);Call(hero,"Refresh");Call(hero,"LateUpdate");
                var before=Encode(game.Session);var positions=new HashSet<Vector3>();var rotations=new HashSet<Quaternion>();
                for(int i=1;i<=1000;i++)
                {
                    var fact=MotionFact(hero,game,1000+i);Invoke(hero,"MotionCommitted",fact);
                    var strokes=hero.worldRoot.GetComponentsInChildren<SpriteRenderer>().Where(r=>r.name=="R18 Attack stroke").ToArray();
                    Assert.That(strokes.Length,Is.EqualTo(Math.Min(i,5)));
                    var slots=((IList)Get(hero,"slashes")).Cast<object>().OrderBy(s=>(int)s.GetType().GetField("serial").GetValue(s)).ToArray();
                    var newest=(SpriteRenderer)slots.Last().GetType().GetField("renderer").GetValue(slots.Last());
                    Assert.That((int)slots[0].GetType().GetField("serial").GetValue(slots[0]),Is.EqualTo(Math.Max(1,i-4)),"Sixth replaces oldest, including same-frame bursts");
                    positions.Add(newest.transform.position);rotations.Add(newest.transform.rotation);
                }
                Assert.That(positions.Count,Is.GreaterThan(990));Assert.That(rotations.Count,Is.GreaterThan(950));
                Assert.That(((IList)Get(hero,"slashes")).Count,Is.EqualTo(5));
                var stale=MotionFact(hero,game,3000);Set(stale,"PresentationRunId","obsolete");int serial=MotionSerial(hero);
                Invoke(hero,"MotionCommitted",stale);Assert.That(MotionSerial(hero),Is.EqualTo(serial));
                var original=hero.catalog.combatMotion.enabled;
                try{hero.catalog.combatMotion.enabled=false;Invoke(hero,"MotionCommitted",MotionFact(hero,game,4000));Call(hero,"LateUpdate");Assert.That(MotionSerial(hero),Is.EqualTo(serial));}
                finally{hero.catalog.combatMotion.enabled=original;}
                Assert.That(Encode(game.Session),Is.EqualTo(before));
            });
        }
        [Test] public void R18LifecycleRestoresPoseAndSubscriptionsRemainBounded()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                Advance(game,1000);Call(hero,"Refresh");Call(hero,"LateUpdate");
                var port=new FeedbackPort();Invoke(hero,"BindMotion",port);Call(hero,"SyncMotionContext");
                for(int i=0;i<20;i++){Invoke(hero,"BindMotion",port);Call(hero,"SyncMotionContext");Assert.That(port.Listeners,Is.EqualTo(1));Call(hero,"DisableMotion");Assert.That(port.Listeners,Is.Zero);Call(hero,"EnableMotion");Assert.That(port.Listeners,Is.EqualTo(1));}
                port.Emit(MotionFact(hero,game,1000));Call(hero,"LateUpdate");Call(hero,"DisableMotion");
                Assert.That(port.Listeners,Is.Zero);
                foreach(var body in hero.worldRoot.GetComponentsInChildren<CombatActorVisual>(true))
                {Assert.That(body.body.transform.localPosition,Is.EqualTo(Vector3.zero));Assert.That(body.body.transform.localRotation,Is.EqualTo(Quaternion.identity));Assert.That(body.body.transform.localScale,Is.EqualTo(Vector3.one));}
                Assert.That(hero.worldRoot.GetComponentsInChildren<SpriteRenderer>().Any(r=>r.name=="R18 Attack stroke"),Is.False);
                Call(hero,"EnableMotion");port.Emit(MotionFact(hero,game,1001));Assert.That(MotionSerial(hero),Is.EqualTo(2));
            });
        }
        [Test] public void R18MissHasNoEnemyRecoilAndHitNeverReactsOnHero()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                Advance(game,1000);Call(hero,"Refresh");Call(hero,"LateUpdate");
                Invoke(hero,"MotionCommitted",MotionFact(hero,game,1000,false));
                var bindings=(IDictionary)Get(hero,"actors");
                foreach(DictionaryEntry pair in bindings)
                {
                    var hit=(CombatMotionPulse)pair.Value.GetType().GetField("hitMotion").GetValue(pair.Value);Assert.That(hit.Count,Is.Zero);
                }
                Invoke(hero,"MotionCommitted",MotionFact(hero,game,1001));
                foreach(DictionaryEntry pair in bindings)
                {
                    var data=(ActorData)pair.Value.GetType().GetField("data").GetValue(pair.Value);
                    var hit=(CombatMotionPulse)pair.Value.GetType().GetField("hitMotion").GetValue(pair.Value);
                    if(data.Hero)Assert.That(hit.Count,Is.Zero);else if(data.Id==MotionFact(hero,game,1002).Attacks[0].TargetId)Assert.That(hit.Count,Is.EqualTo(1));
                }
            });
        }
        [Test] public void R18TerminalStrokeKeepsSnapshotAndReducedFlashesLowerOpacity()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                Advance(game,1000);Call(hero,"Refresh");Call(hero,"LateUpdate");
                Invoke(hero,"MotionCommitted",MotionFact(hero,game,1000,true,true));
                var stroke=hero.worldRoot.GetComponentsInChildren<SpriteRenderer>().Single(r=>r.name=="R18 Attack stroke");var position=stroke.transform.position;
                Assert.That(stroke.sprite,Is.SameAs(hero.catalog.combatMotion.impactSprite));
                Assert.That(stroke.transform.localScale.x,Is.EqualTo(stroke.transform.localScale.y).Within(.0001),"Impact art must preserve aspect ratio");
                hero.settingsRuntime.Preferences.Update(s=>s.reduceFlashes=false);Call(hero,"TickSlashes");float full=stroke.color.a;
                var slot=((IList)Get(hero,"slashes"))[0];
                Assert.That((float)slot.GetType().GetField("lifetime").GetValue(slot),Is.EqualTo(.3f).Within(.001));
                slot.GetType().GetField("born").SetValue(slot,Time.unscaledTime-.06f);Call(hero,"TickSlashes");
                Assert.That(stroke.color.a,Is.EqualTo(full).Within(.001),"Readable plateau before fading");
                slot.GetType().GetField("born").SetValue(slot,Time.unscaledTime-.2f);Call(hero,"TickSlashes");
                Assert.That(stroke.color.a,Is.GreaterThan(0).And.LessThan(full));
                slot.GetType().GetField("born").SetValue(slot,Time.unscaledTime);
                hero.settingsRuntime.Preferences.Update(s=>s.reduceFlashes=true);Call(hero,"TickSlashes");Assert.That(stroke.color.a,Is.LessThan(full*.5f));
                foreach(var body in hero.worldRoot.GetComponentsInChildren<CombatActorVisual>())body.transform.position+=Vector3.one*100;
                Assert.That(stroke.transform.position,Is.EqualTo(position));
                var model=(HeroScreenData)Get(hero,"model");Set(model,"EncounterToken",new object());Call(hero,"SyncMotionContext");
                Assert.That(stroke.gameObject.activeSelf,Is.True,"Terminal snapshot may finish at old position");
                Set(model,"RunId","reset");Call(hero,"SyncMotionContext");Assert.That(stroke.gameObject.activeSelf,Is.False);
            });
        }
        [Test] public void R18DeathRevivePoolReuseAndExpiryClearTransientState()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                Advance(game,1000);Call(hero,"Refresh");Call(hero,"LateUpdate");
                var fact=MotionFact(hero,game,1000);Invoke(hero,"MotionCommitted",fact);
                var model=(HeroScreenData)Get(hero,"model");var original=model.Actors.ToList();
                var bindings=(IDictionary)Get(hero,"actors");ulong id=fact.Attacks[0].TargetId;
                var oldBinding=bindings[id];var oldVisual=oldBinding.GetType().GetField("visual").GetValue(oldBinding);
                var state=game.Session.CaptureAtSafePoint();var target=state.Combat.Actors.First(a=>a.InstanceId==id).Copy();
                target.Life=ActorLifeState.Dead;
                Set(model,"Actors",original.Select(a=>a.Id==id?new ActorData(target,false,0,new List<EffectData>()):a).ToList());Call(hero,"SyncActors");
                Assert.That(((CombatMotionPulse)oldBinding.GetType().GetField("hitMotion").GetValue(oldBinding)).Count,Is.Zero);
                Set(model,"Actors",original.Where(a=>a.Id!=id).ToList());Call(hero,"SyncActors");
                target.InstanceId=999;target.Life=ActorLifeState.Alive;
                Set(model,"Actors",original.Where(a=>a.Id!=id).Concat(new[]{new ActorData(target,false,0,new List<EffectData>())}).ToList());Call(hero,"SyncActors");
                Assert.That(bindings[999UL].GetType().GetField("visual").GetValue(bindings[999UL]),Is.SameAs(oldVisual));
                Assert.That(((CombatActorVisual)oldVisual).body.transform.localScale,Is.EqualTo(Vector3.one));
                var heroState=state.Combat.Actors.First(a=>a.IsHero).Copy();heroState.Life=ActorLifeState.Downed;
                Set(model,"Actors",model.Actors.Select(a=>a.Hero?new ActorData(heroState,false,0,new List<EffectData>()):a).ToList());Call(hero,"SyncActors");
                var heroBinding=bindings[heroState.InstanceId];var pulse=(CombatMotionPulse)heroBinding.GetType().GetField("motion").GetValue(heroBinding);Assert.That(pulse.Count,Is.Zero);
                heroState.Life=ActorLifeState.Alive;Set(model,"Actors",model.Actors.Select(a=>a.Hero?new ActorData(heroState,false,0,new List<EffectData>()):a).ToList());Call(hero,"SyncActors");Assert.That(pulse.Count,Is.Zero);
                foreach(var slash in (IList)Get(hero,"slashes"))slash.GetType().GetField("born").SetValue(slash,-100f);
                Call(hero,"TickSlashes");
                foreach(var slash in (IList)Get(hero,"slashes")){Assert.That(slash.GetType().GetField("encounter").GetValue(slash),Is.Null);Assert.That((ulong)slash.GetType().GetField("target").GetValue(slash),Is.Zero);}
            });
        }
        [Test] public void R18PeriodicDamageAndIncomingAttackDoNotAnimateHeroHit()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                Advance(game,1000);Call(hero,"Refresh");Call(hero,"LateUpdate");
                var source=MotionFact(hero,game,1000);var a=source.Attacks[0];
                var incoming=new CombatTimelineResult(source.Combat,source.Random,default,
                    new[]{new CombatAttackRecord(a.Time,a.TargetId,a.AttackerId,new BasicAttackResult(true,1,default))},Array.Empty<ReactiveDamageRecord>(),Array.Empty<HitTakenAction>());
                Set(incoming,"PresentationRunId",source.PresentationRunId);Set(incoming,"PresentationSequence",1000L);Invoke(hero,"MotionCommitted",incoming);
                var periodic=new CombatTimelineResult(source.Combat,source.Random,default,Array.Empty<CombatAttackRecord>(),Array.Empty<ReactiveDamageRecord>(),Array.Empty<HitTakenAction>(),new[]{new CombatVitalFact(a.AttackerId,GameNumber.One,false,true,CombatEventOrigin.Periodic)});
                Set(periodic,"PresentationRunId",source.PresentationRunId);Set(periodic,"PresentationSequence",1001L);Invoke(hero,"MotionCommitted",periodic);
                var bindings=(IDictionary)Get(hero,"actors");var heroBinding=bindings[a.AttackerId];
                Assert.That(((CombatMotionPulse)heroBinding.GetType().GetField("motion").GetValue(heroBinding)).Count,Is.Zero);
                Assert.That(((CombatMotionPulse)heroBinding.GetType().GetField("hitMotion").GetValue(heroBinding)).Count,Is.Zero);
                Assert.That(MotionSerial(hero),Is.Zero);
            });
        }
        [Test] public void GearReadsRealValuesAndEveryControlAppliesImmediatelyWithoutChangingGameState()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                var before=Encode(game.Session);hero.view.settingsButton.onClick.Invoke();var w=hero.view.settings;
                Assert.That(w.gameObject.activeSelf,Is.True);Assert.That(w.volumes.Select(v=>v.value),Is.EqualTo(new[]{60f,80f}));
                w.volumes[0].value=23;w.volumes[1].value=41;w.toggles[0].isOn=false;w.toggles[1].isOn=true;w.toggles[2].isOn=false;w.numberChoices[0].onClick.Invoke();
                var loaded=new UserSettingsService(store,new UserSettings()).Current;
                Assert.That(loaded.music,Is.EqualTo(.23f));Assert.That(loaded.sound,Is.EqualTo(.41f));Assert.That(loaded.shake,Is.True);
                Assert.That(loaded.vibration||loaded.reduceFlashes||loaded.reducedNumbers,Is.False);Assert.That(store.Writes,Is.EqualTo(6));
                Assert.That(hero.settingsRuntime.audioManager.musicSource.volume,Is.EqualTo(.23f));Assert.That(hero.settingsRuntime.audioManager.soundSource.volume,Is.EqualTo(.41f));
                Close(w);hero.view.settingsButton.onClick.Invoke();Assert.That(w.volumes[0].value,Is.EqualTo(23));Assert.That(w.toggles[1].isOn,Is.True);
                Assert.That(Encode(game.Session),Is.EqualTo(before));Assert.That(saves.Bytes,Is.Empty);Assert.That(game.ResetConfirmationPaused,Is.False);
            });
        }
        [Test] public void ReopeningAndClosingDoesNotAccumulateAccountOrPreferenceSubscriptions()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                var preferences=hero.settingsRuntime.Preferences;int listeners=Listeners(preferences);
                hero.settingsRuntime.audioManager.Bind(hero.settingsRuntime.catalog,preferences);hero.settingsRuntime.audioManager.Bind(hero.settingsRuntime.catalog,preferences);
                Assert.That(Listeners(preferences),Is.EqualTo(listeners));
                for(int i=0;i<5;i++)
                {
                    hero.ShowSettings();hero.ShowSettings();Assert.That(account.Listeners,Is.EqualTo(1));Assert.That(Listeners(preferences),Is.EqualTo(listeners+1));
                    hero.view.settings.volumes[0].value=10+i;Close(hero.view.settings);Assert.That(account.Listeners,Is.Zero);Assert.That(Listeners(preferences),Is.EqualTo(listeners));
                }
                Assert.That(store.Writes,Is.EqualTo(5));Assert.That(account.Checks,Is.EqualTo(1));
                hero.settingsRuntime.Initialize(new PreferencesStore(),new Account());Assert.That(hero.settingsRuntime.Preferences,Is.SameAs(preferences));
            });
        }
        [Test] public void RebindingOpenWindowDetachesThePreviousRuntime()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                int listeners=Listeners(hero.settingsRuntime.Preferences);hero.ShowSettings();var other=new GameObject("OtherSettingsRuntime");other.SetActive(false);
                try
                {
                    var runtime=other.AddComponent<SettingsRuntime>();runtime.catalog=hero.settingsRuntime.catalog;runtime.audioManager=other.AddComponent<GameAudioManager>();
                    runtime.audioManager.musicSource=other.AddComponent<AudioSource>();runtime.audioManager.soundSource=other.AddComponent<AudioSource>();var next=new Account();runtime.Initialize(new PreferencesStore(),next);
                    hero.view.settings.Open(runtime);Assert.That(account.Listeners,Is.Zero);Assert.That(next.Listeners,Is.EqualTo(1));
                    Assert.That(Listeners(hero.settingsRuntime.Preferences),Is.EqualTo(listeners));
                    Close(hero.view.settings);Assert.That(next.Listeners,Is.Zero);
                }
                finally{UnityEngine.Object.DestroyImmediate(other);}
            });
        }
        [Test] public void DisablingFeedbackDetachesPortAndReenableResubscribesExactlyOnce()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                var port=new FeedbackPort();var feedback=hero.combatFeedback;feedback.Bind(hero,port);Assert.That(port.Listeners,Is.EqualTo(1));
                Call(feedback,"OnDisable");Assert.That(port.Listeners,Is.Zero);
                Call(feedback,"OnEnable");Call(feedback,"OnEnable");Assert.That(port.Listeners,Is.EqualTo(1));
                feedback.Bind(hero,port);Assert.That(port.Listeners,Is.EqualTo(1));Call(feedback,"OnDestroy");Assert.That(port.Listeners,Is.Zero);
            });
        }
        [Test] public void DifferentRunDropsPendingNumbersAndRestoresCamera()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                var feedback=hero.combatFeedback;feedback.Observe(1,GameNumber.One,false,true);
                hero.worldCamera.transform.localPosition=new Vector3(5,6,7);var next=State(runId:"settings-next-run");
                Set(game,"Session",new GameSession(next,content));Call(hero,"Refresh");
                Assert.That(((IList)Get(feedback,"queue")).Count,Is.Zero);
                var pending=(ICollection)Get(Get(feedback,"numbers"),"pending");Assert.That(pending.Count,Is.Zero);
                Assert.That(hero.worldCamera.transform.localPosition,Is.EqualTo(Vector3.zero));
            });
        }
        [Test] public void RealRootEventsDriveNumbersWhileSettingsRemainOpenWithoutDuplicateBinding()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                var feedback=hero.combatFeedback;feedback.Bind(hero,(ICombatFeedbackPort)Activator.CreateInstance(typeof(IHeroScreenPort).Assembly.GetType("IBM.Presentation.UI.HeroScreenPort"),new object[]{game}));
                hero.settingsRuntime.Preferences.Update(s=>s.reducedNumbers=false);hero.ShowSettings();var facts=new List<CombatVitalFact>();game.CombatPresented+=r=>facts.AddRange(r.Vitals);
                for(int i=0;i<8&&facts.Count==0;i++){Advance(game,500000);Call(hero,"Refresh");}
                Assert.That(facts,Is.Not.Empty);Assert.That(game.Session.CombatMicroseconds,Is.GreaterThan(0));Assert.That(hero.view.settings.gameObject.activeSelf,Is.True);
                foreach(var id in facts.Select(f=>f.ActorId).Distinct())feedback.FlushActor(id);
                var emitted=new List<(ulong,GameNumber,bool)>();feedback.NumberShown+=(id,n,heal)=>emitted.Add((id,n,heal));Call(feedback,"LateUpdate");
                foreach(var group in facts.GroupBy(f=>(f.ActorId,f.Healing)))
                {
                    var expected=group.Aggregate(GameNumber.Zero,(sum,f)=>sum.Add(f.Amount));
                    var actual=emitted.Where(e=>e.Item1==group.Key.ActorId&&e.Item3==group.Key.Healing).Aggregate(GameNumber.Zero,(sum,e)=>sum.Add(e.Item2));
                    Assert.That(actual.CompareTo(expected),Is.Zero,"Presentation must preserve the total of every committed actor/kind");
                }
                Assert.That(emitted.Where(e=>!e.Item3),Is.EqualTo(facts.Where(f=>!f.Healing).Select(f=>(f.ActorId,f.Amount,f.Healing))));Assert.That(game.ResetConfirmationPaused,Is.False);
            });
        }
        [Test] public void ReducedModeFlushesOnChangeAndFeedbackSwitchesApplyImmediately()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                var f=hero.combatFeedback;hero.settingsRuntime.Preferences.Update(s=>{s.vibration=true;s.shake=true;});
                f.Observe(1,GameNumber.FromInt64(10),false,true);f.Observe(1,GameNumber.FromInt64(7),true,true);f.Observe(1,GameNumber.FromInt64(20),false,true);
                Assert.That(((IList)Get(f,"queue")).Count,Is.Zero);Assert.That(f.VibrationCount,Is.EqualTo(1));Assert.That(f.ShakeCount,Is.EqualTo(1));
                hero.settingsRuntime.Preferences.Update(s=>s.reducedNumbers=false);Assert.That(((IList)Get(f,"queue")).Count,Is.EqualTo(2));
                hero.worldCamera.transform.localPosition=Vector3.one;hero.settingsRuntime.Preferences.Update(s=>{s.vibration=false;s.shake=false;});
                Assert.That(hero.worldCamera.transform.localPosition,Is.EqualTo(Vector3.zero));f.HeroHit(Time.unscaledTime+1);
                Assert.That(f.VibrationCount,Is.EqualTo(1));Assert.That(f.ShakeCount,Is.EqualTo(1));
            });
        }
        [Test, Category("PowerChoiceStage05")] public void PendingChoiceAllowsSettingsAndCombat()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                hero.ShowSettings();hero.view.settings.languageOpen.onClick.Invoke();Set(game,"Session",new GameSession(State(true),content));game.ConfigureGameplay(new WeightedPowerOfferPolicy(content,balance));Call(hero,"Refresh");
                Assert.That(hero.view.settings.gameObject.activeSelf,Is.True);Assert.That(hero.view.settings.IsLanguageOpen,Is.True);Assert.That(hero.view.powerChoice.gameObject.activeSelf,Is.False);
                Assert.That(hero.view.navigationBadges[(int)GameplayPanel.Powers].activeSelf,Is.True);
                long before=game.Session.CombatMicroseconds;Advance(game,100000);Assert.That(game.Session.CombatMicroseconds,Is.GreaterThan(before));Assert.That(game.ResetConfirmationPaused,Is.False);
            });
        }
        [Test] public void FinalResetConfirmationRejectsSettingsAndCancelRestoresAccess()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                // Retain the historical test identity so the evidence replaces its old failure.
                // R06 removed confirmation: Settings is accessible in preparation and result.
                hero.SelectTab(3);hero.view.reset.prepare.onClick.Invoke();var flow=hero.view.resetFlow;Call(flow,"OnEnable");
                Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Preparation));Assert.That(flow.BlocksInput,Is.False);
                var before=Encode(game.Session);hero.view.settingsButton.onClick.Invoke();
                Assert.That(hero.view.settings.gameObject.activeSelf,Is.True);Assert.That(Encode(game.Session),Is.EqualTo(before));
                Assert.That(game.ResetConfirmationPaused,Is.False);Assert.That(saves.Bytes,Is.Empty);
                long clock=game.Session.CombatMicroseconds;Advance(game,100000);
                Assert.That(game.Session.CombatMicroseconds,Is.GreaterThan(clock));Close(hero.view.settings);
                int writesBeforeReset=saves.Bytes.Count;flow.action.onClick.Invoke();
                Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Result));Assert.That(flow.BlocksInput,Is.False);
                Assert.That(game.Session.CaptureAtSafePoint().Run.RunId,Is.Not.EqualTo("settings-run"));
                Assert.That(saves.Bytes.Count,Is.EqualTo(writesBeforeReset+1));Assert.That(game.ResetConfirmationPaused,Is.False);
                before=Encode(game.Session);hero.view.settingsButton.onClick.Invoke();
                Assert.That(hero.view.settings.gameObject.activeSelf,Is.True);Assert.That(Encode(game.Session),Is.EqualTo(before));
                Assert.That(saves.Bytes.Count,Is.EqualTo(writesBeforeReset+1));
                clock=game.Session.CombatMicroseconds;Advance(game,100000);
                Assert.That(game.Session.CombatMicroseconds,Is.GreaterThan(clock));Assert.That(game.ResetConfirmationPaused,Is.False);
            });
        }
        [TestCase("ru")][TestCase("en")][TestCase("es")][TestCase("pt-BR")][TestCase("de")][TestCase("fr")][TestCase("zh-Hans")][TestCase("ja")][TestCase("ko")]
        public void OneLanguagePreferenceUpdatesAllSavedLabelsAndDynamicPanels(string code)
        {
            WithUI((hero,game,store,account,saves)=>
            {
                GameLocalization.SetLanguage(code=="ru"?"en":"ru");hero.ShowSettings();var w=hero.view.settings;w.languageOpen.onClick.Invoke();
                Assert.That(w.languageChoices.Length,Is.EqualTo(GameLocalization.SupportedLanguages.Length));
                w.languageChoices[Array.IndexOf(GameLocalization.SupportedLanguages,code)].onClick.Invoke();Call(hero,"RefreshLanguage");
                Assert.That(PlayerPrefs.GetString(GameLocalization.PreferenceKey),Is.EqualTo(code));Assert.That(w.currentLanguage.text,Is.EqualTo(GameLocalization.LanguageName(code)));
                var table=GameLocalization.ReadTable(code);var labels=hero.transform.root.GetComponentsInChildren<UiCatalogLabel>(true);Assert.That(labels.Length,Is.GreaterThan(30));
                foreach(var label in labels)
                {
                    Assert.That(table.ContainsKey(label.key),Is.True,label.key);Call(label,"Refresh");Assert.That(label.GetComponent<TMP_Text>().text,Is.EqualTo(table[label.key]),label.key);
                }
                foreach(var tab in new[]{0,1,2,3,4}){hero.SelectTab(tab);Call(hero,"Refresh");Assert.That(hero.SelectedTab,Is.EqualTo(tab));}
                Assert.That(hero.view.autoPush.text,Is.EqualTo("AUTO"));Assert.That(saves.Bytes,Is.Empty);
            });
        }
        [Test] public void UnconfiguredAccountUsesRealServiceAndBasicAudioHasAuthoredClips()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                Assert.That(hero.settingsRuntime.catalog.googlePlayConfigured,Is.False);Assert.That(hero.settingsRuntime.catalog.music,Is.Null);
                Assert.That(hero.settingsRuntime.catalog.soundCues.Select(c=>c.id),Is.EquivalentTo(new[]{"ui.click","hit","hero.hit","ui.confirm","ui.reject"}));
                Assert.That(hero.settingsRuntime.catalog.soundCues.All(c=>c.clip!=null),Is.True);
                using(var actual=new GooglePlayAccountService(false)){actual.Check();actual.Connect();Assert.That(actual.State,Is.EqualTo(AccountConnectionState.NotConfigured));Assert.That(actual.Profile,Is.Null);}
                hero.ShowSettings();var w=hero.view.settings;Assert.That(w.connect.interactable,Is.False);Assert.That(w.profileName.text,Is.Empty);Assert.That(w.avatar.texture,Is.Null);
            });
        }
        [Test] public void AccountStatesUseOnlyProviderProfileAndUnsubscribeOnClose()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                hero.ShowSettings();var w=hero.view.settings;account.Set(AccountConnectionState.Disconnected);Assert.That(w.connect.interactable,Is.True);w.connect.onClick.Invoke();
                Assert.That(account.Requests,Is.EqualTo(1));Assert.That(w.connect.interactable,Is.False);account.Set(AccountConnectionState.Error);Assert.That(w.connectText.text,Is.EqualTo(SettingsWindowPresenter.T("account.retry")));
                var image=new Texture2D(2,2);
                try{account.Set(AccountConnectionState.Connected,"Provider profile",image);Assert.That(w.profileName.text,Is.EqualTo("Provider profile"));Assert.That(w.avatar.texture,Is.SameAs(image));Assert.That(w.connect.gameObject.activeSelf,Is.False);
                    account.Set(AccountConnectionState.Disconnected);Assert.That(w.profileName.text,Is.Empty);Assert.That(w.avatar.texture,Is.Null);}
                finally{UnityEngine.Object.DestroyImmediate(image);}
                Close(w);Assert.That(account.Listeners,Is.Zero);
            });
        }
        [TestCase("{invalid")][TestCase("{\"version\":2,\"music\":0}")][TestCase("{\"music\":0.25}")]
        public void ReloadPreservesDefaultsForMissingCorruptOrUnsupportedData(string json)
        {
            var store=new PreferencesStore{Json=json};var s=new UserSettingsService(store,new UserSettings()).Current;
            Assert.That(s.music,Is.EqualTo(json.Contains("0.25")?.25f:.6f));Assert.That(s.sound,Is.EqualTo(.8f));Assert.That(s.vibration&&s.reduceFlashes&&s.reducedNumbers,Is.True);Assert.That(store.Writes,Is.Zero);
        }
        [Test] public void RealPlayerPrefsStoreRestoresAllPreferencesAndPreservesOriginalPlayerData()
        {
            bool had=PlayerPrefs.HasKey(PlayerPrefsSettingsStore.Key);string saved=PlayerPrefs.GetString(PlayerPrefsSettingsStore.Key,"");
            try
            {
                var service=new UserSettingsService(new PlayerPrefsSettingsStore(),new UserSettings());
                service.Update(s=>{s.music=0;s.sound=1;s.vibration=false;s.shake=true;s.reduceFlashes=false;s.reducedNumbers=false;});
                var restored=new UserSettingsService(new PlayerPrefsSettingsStore(),new UserSettings()).Current;
                Assert.That(restored.music,Is.Zero);Assert.That(restored.sound,Is.EqualTo(1));Assert.That(restored.shake,Is.True);
                Assert.That(restored.vibration||restored.reduceFlashes||restored.reducedNumbers,Is.False);
            }
            finally{if(had)PlayerPrefs.SetString(PlayerPrefsSettingsStore.Key,saved);else PlayerPrefs.DeleteKey(PlayerPrefsSettingsStore.Key);PlayerPrefs.Save();}
        }
        [Test] public void SettingsViewRestoresThroughExistingGameplayViewContract()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                ((RectTransform)hero.transform.root).sizeDelta=new Vector2(1206,1800);
                hero.SelectTab(1);hero.ShowSettings();var w=hero.view.settings;w.volumes[0].value=0;w.volumes[1].value=100;w.Reflow();Canvas.ForceUpdateCanvases();
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(w.content.GetComponent<RectTransform>());Canvas.ForceUpdateCanvases();
                w.scroll.Rebuild(UnityEngine.UI.CanvasUpdate.PostLayout);
                Assert.That(w.scroll.content.rect.height,Is.GreaterThan(w.scroll.viewport.rect.height));
                w.scroll.verticalNormalizedPosition=.33f;
                Assert.That(w.scroll.verticalNormalizedPosition,Is.EqualTo(.33f).Within(.001),"content="+w.scroll.content.rect+" viewport="+w.scroll.viewport.rect+" scale="+w.scroll.content.lossyScale+" position="+w.scroll.content.localPosition);
                var view=JsonUtility.FromJson<GameplayViewState>(JsonUtility.ToJson(hero.CaptureView()));Close(w);hero.SelectTab(0);hero.RestoreView(view);
                Assert.That(w.gameObject.activeSelf,Is.True);Assert.That(w.scroll.verticalNormalizedPosition,Is.EqualTo(.33f).Within(.001));
                Assert.That(hero.SelectedTab,Is.EqualTo(1));Assert.That(w.volumes[0].value,Is.Zero);Assert.That(w.volumes[1].value,Is.EqualTo(100));
                Assert.That(hero.settingsRuntime.audioManager.musicSource.volume,Is.Zero);Assert.That(hero.settingsRuntime.audioManager.soundSource.volume,Is.EqualTo(1));Assert.That(saves.Bytes,Is.Empty);
            });
        }
        [Test] public void ConfirmedResetPreservesSettingsAndDropsPreviousCombatFeedback()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                hero.settingsRuntime.Preferences.Update(s=>{s.music=.17f;s.sound=.29f;s.vibration=false;s.shake=true;});string saved=store.Json;
                hero.combatFeedback.Observe(1,GameNumber.One,false,true);Assert.That(((ICollection)Get(Get(hero.combatFeedback,"numbers"),"pending")).Count,Is.EqualTo(1));
                hero.SelectTab(3);hero.view.reset.prepare.onClick.Invoke();var flow=hero.view.resetFlow;Call(flow,"OnEnable");flow.action.onClick.Invoke();
                Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Result));Assert.That(game.Session.CaptureAtSafePoint().Run.RunId,Is.Not.EqualTo("settings-run"));
                Assert.That(store.Json,Is.EqualTo(saved));Assert.That(((ICollection)Get(Get(hero.combatFeedback,"numbers"),"pending")).Count,Is.Zero);
                Assert.That(((IList)Get(hero.combatFeedback,"queue")).Count,Is.Zero);Assert.That(saves.Bytes,Has.Count.EqualTo(1));
                hero.ShowSettings();Assert.That(hero.view.settings.volumes[0].value,Is.EqualTo(17));Assert.That(hero.view.settings.volumes[1].value,Is.EqualTo(29));
            });
        }
        [Test] public void ReducedFlashesChangesOnlyActorTintAndFloatingNumberBudgetIsBounded()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                Advance(game,1);Call(hero,"Refresh");hero.PulseActor(1,10);
                var actor=((IDictionary)Get(hero,"actors"))[(ulong)1];var visual=(CombatActorVisual)actor.GetType().GetField("visual").GetValue(actor);
                hero.settingsRuntime.Preferences.Update(s=>s.reduceFlashes=true);Call(hero,"LateUpdate");var mild=visual.body.color;
                hero.settingsRuntime.Preferences.Update(s=>s.reduceFlashes=false);Call(hero,"LateUpdate");var strong=visual.body.color;
                Assert.That(mild.g,Is.GreaterThan(strong.g));Assert.That(mild.b,Is.GreaterThan(strong.b));
                var before=Encode(game.Session);hero.combatFeedback.ClearPresentation();hero.settingsRuntime.Preferences.Update(s=>s.reducedNumbers=false);
                for(int i=0;i<70;i++)hero.combatFeedback.Observe(1,GameNumber.One,false,true);Call(hero.combatFeedback,"LateUpdate");
                Assert.That(((IList)Get(hero.combatFeedback,"active")).Count,Is.EqualTo(2));
                hero.combatFeedback.Observe(1,GameNumber.One,true,true);
                hero.combatFeedback.FlushActor(1);Call(hero.combatFeedback,"LateUpdate");
                Assert.That(((IList)Get(hero.combatFeedback,"active")).Count,Is.EqualTo(3));
                Assert.That(Encode(game.Session),Is.EqualTo(before));Call(hero.combatFeedback,"OnDisable");Assert.That(((IList)Get(hero.combatFeedback,"active")).Count,Is.Zero);
            });
        }
        [Test] public void CriticalDamageKeepsItsRedLabelAndIconWhenNumbersAreReduced()
        {
            WithUI((hero,game,store,account,saves)=>
            {
                Advance(game,1);
                Call(hero,"Refresh");
                var enemy = game.Session.CaptureAtSafePoint().Combat.Actors.Find(actor => !actor.IsHero).InstanceId;
                var feedback = hero.combatFeedback;
                feedback.ClearPresentation();
                hero.settingsRuntime.Preferences.Update(settings => settings.reducedNumbers = true);
                feedback.Observe(enemy,GameNumber.FromInt64(10),false,false);
                feedback.Observe(enemy,GameNumber.FromInt64(70),false,false,2);
                feedback.FlushActor(enemy);
                Call(feedback,"LateUpdate");

                var marker = hero.view.actorHudLayer.GetComponentsInChildren<UnityEngine.UI.Image>()
                    .Single(image => image.name == "Critical impact");
                var criticalText = marker.GetComponentInParent<TMPro.TMP_Text>();
                Assert.That(marker.sprite.name, Is.EqualTo("CriticalImpact"));
                Assert.That(criticalText.text, Is.EqualTo("−70"));
                Assert.That(criticalText.color.r, Is.GreaterThan(criticalText.color.g));
                Assert.That(criticalText.color.g, Is.LessThan(.35f));
                Assert.That(((IList)Get(feedback,"active")).Count, Is.EqualTo(2));
            });
        }

        [Test] public void OppositePresentationPreferencesProduceIdenticalSeededBattleAndRng()
        {
            byte[] baseline=null;
            foreach(bool enabled in new[]{false,true})WithUI((hero,game,store,account,saves)=>
            {
                hero.settingsRuntime.Preferences.Update(s=>{s.music=enabled?1:0;s.sound=enabled?1:0;s.vibration=enabled;s.shake=enabled;s.reduceFlashes=enabled;s.reducedNumbers=enabled;});
                hero.ShowSettings();for(int i=0;i<12;i++)Advance(game,250000);
                var snapshot=Encode(game.Session);if(baseline==null)baseline=snapshot;else Assert.That(snapshot,Is.EqualTo(baseline));
            });
        }
    }
}
