using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Infrastructure;
using IBM.Presentation;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace IBM.Editor.UI
{
    // Supported nonblocking Editor checks. Never invoke the synchronous Pipeline Test Runner.
    public static class CollectionsScreenChecks
    {
        static ContentCatalog catalog;
        static BalanceCatalog balance;
        static GameContentAsset authored;
        static Fixture fixture;
        static HeroScreenPresenter Hero=>UnityEngine.Object.FindAnyObjectByType<HeroScreenPresenter>();
        static CollectionsPanelPresenter Panel=>Hero.view.collections;
        static readonly List<string> passed=new List<string>();
        static readonly List<object> layouts=new List<object>();
        static void Load()
        {
            authored=AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
            balance=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
            catalog=authored.Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),balance);
        }
        static VersionStamp Versions(int schema=2)=>new VersionStamp(schema,1,1,Pcg32.AlgorithmVersion,authored.contentVersion);
        public static GameState Fresh(int schema=2)=>(GameState)typeof(GameRoot).GetMethod("NewGame",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{catalog,Versions(schema)});
        static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
        static void Test(string name,Action action){action();passed.Add(name);}
        static CommandResult Claim(GameSession s,string id,int tier)=>s.Execute(new ClaimCollectionCommand(Guid.NewGuid().ToString("N"),s.ReadView().Revision,id,tier));
        static CollectionData Row(GameSession s,string id)=>s.ReadCollections().Rows.First(r=>r.Definition.Id==id);
        sealed class Reward:IEncounterRewardPolicy
        {
            public EncounterRewardPlan Resolve(EncounterDefinition e,GameState state,IRandomStream random)=>new EncounterRewardPlan(GameNumber.FromInt64(100).Multiply(CollectionRules.FactorNumber(state.Account,CollectionBonus.Exp)),new[]{new ItemInstanceState{DefinitionId=new ContentId("hobgoblin-bulwark"),ItemLevel=1}});
        }
        public static object Functional()
        {
            Load();passed.Clear();
            Test("thresholds remain earned until manual claim; several tiers accumulate",()=>{
                var a=Fresh();a.Account.CollectionCounters[new ContentId("C001")]=1000;var s=new GameSession(a,catalog);
                Require(Row(s,"C001").Earned==3&&s.ReadCollections().Available==3&&s.ReadCollections().Exp==1,"Earned/claimed split");
                var command=new ClaimCollectionCommand("one",s.ReadView().Revision,"C001",1);Require(s.Execute(command).Status==CommandStatus.Applied,"Claim");
                Require(s.Execute(command).Status==CommandStatus.AlreadyApplied,"Operation dedup");
                Require(Claim(s,"C001",1).Status==CommandStatus.Rejected&&Claim(s,"C001",3).Status==CommandStatus.Rejected,"Tier dedup/order");
                Require(Row(s,"C001").Claimed==1&&Row(s,"C001").Available==2,"Single tier only");
                Require(Claim(s,"C001",2).Status==CommandStatus.Applied&&Math.Abs(s.ReadCollections().Exp-Math.Pow(1.01,3))<1e-12,"Multiply tier factors once");
            });
            Test("claim all spans all tracks, exact count and no repeated bonuses",()=>{
                var a=Fresh();a.Account.CollectionCounters[new ContentId("C001")]=1000;a.Account.CollectionCounters[new ContentId("C002")]=100;a.Account.CollectionCounters[new ContentId("C003")]=3;
                var s=new GameSession(a,catalog);Require(s.ReadCollections().Available==8,"Count");
                Require(s.Execute(new ClaimCollectionCommand("all",s.ReadView().Revision)).Status==CommandStatus.Applied,"All");
                Require(s.ReadCollections().Available==0&&s.PortableEquipUnlocked&&Math.Abs(s.CollectionResetMultiplier-Math.Pow(1.02,3))<1e-12,"Pending system rewards saved");
                Require(s.Execute(new ClaimCollectionCommand("again",s.ReadView().Revision)).Status==CommandStatus.Rejected,"No duplicate bulk");
                var codec=new UnityJsonSaveCodec();var restored=new GameSession(codec.Decode(codec.Encode(s.CaptureAtSafePoint(),catalog),catalog,Versions()),catalog);
                Require(restored.PortableEquipUnlocked&&restored.CollectionResetMultiplier==s.CollectionResetMultiplier&&restored.ReadCollections().Available==0,"Pending effects survive save without reissue");
            });
            Test("online clear and named discovery credited once; triggering reward uses previous multiplier",()=>{
                var a=Fresh();var stage=catalog.Stages[new ContentId("location-01.stage-08")];var encounter=stage.EncounterIds[0];
                var combat=new CombatState(encounter,new SimTime(0),new[]{new ActorState{InstanceId=1,IsHero=true,DefinitionId=new ContentId("hero"),Life=ActorLifeState.Alive},new ActorState{InstanceId=2,DefinitionId=catalog.Encounters[encounter].EnemyIds[0],Life=ActorLifeState.Dead}},false);
                a.Account.CollectionCounters[new ContentId("C001")]=9;
                var state=new GameState(a.Account,new RunState("online-qa",stage.Id),combat,a.Versions,a.Random,a.Offline);var s=new GameSession(state,catalog);
                var result=s.ResolveEncounterClear(new Reward());Require(result.Applied&&result.ExpGranted==GameNumber.FromInt64(100),"Trigger reward");
                Require(Row(s,"C001").Counter==10&&Row(s,"C004").Counter==1&&Row(s,"C005").Counter==1,"Counters");
                Require(!s.ResolveEncounterClear(new Reward()).Applied&&Row(s,"C004").Counter==1,"Clear dedup");
                Require(s.ReadCollections().Exp==1&&Row(s,"C005").HasCopy,"No automatic reward");
            });
            Test("offline frozen payouts, counters, unique repeats and settlement dedup",()=>{
                var a=Fresh();var id=new ContentId("location-01.stage-08");var stage=catalog.Stages[id];a.Run.CompletedStages.Add(id);a.Run.CompletedStageOrder.Add(id);a.Run.StageRequiredClears[id]=stage.BaseRequiredEncounters;
                a.Account.CollectionCounters[new ContentId("C001")]=9;var s=new GameSession(a,catalog);var now=new DateTime(2026,10,29,0,0,0,DateTimeKind.Utc);s.MarkOfflineDeparture(now);
                var result=s.SettleOfflineReturn(now.AddHours(1),balance,new Reward());
                Require(result.VirtualClears>10&&result.ExpGranted==GameNumber.FromInt64(100).Multiply(GameNumber.FromInt64(result.VirtualClears)),"Frozen multipliers");
                Require(Row(s,"C001").Counter==9+result.VirtualClears&&Row(s,"C004").Counter==result.VirtualClears&&Row(s,"C005").Counter==1,"Offline counters");
                Require(Row(s,"C002").Counter==result.VirtualClears&&Row(s,"C003").Counter==0,"Offline guard but no boss");
                Require(s.ReadCollections().Exp==1&&!s.SettleOfflineReturn(now.AddHours(1),balance,new Reward()).Applied,"No auto/duplicate offline");
            });
            Test("save/load, reset and pending claims independent of physical copies",()=>{
                var a=Fresh();a.Account.CollectionCounters[new ContentId("C001")]=1000;a.Account.CollectionClaims[new ContentId("C001")]=1;a.Account.CollectionCounters[new ContentId("C005")]=1;
                var s=new GameSession(a,catalog);var codec=new UnityJsonSaveCodec(new CollectionsSaveCompatibility());var bytes=codec.Encode(s.CaptureAtSafePoint(),catalog);var restored=new GameSession(codec.Decode(bytes,catalog,Versions()),catalog);
                Require(Row(restored,"C001").Available==2&&Row(restored,"C005").Available==1,"Roundtrip pending");
                Require(restored.Execute(new StartNewRunCommand("reset",restored.ReadView().Revision,"collections-next-run",12,DateTime.UtcNow)).Status==CommandStatus.Applied,"Reset");
                Require(Row(restored,"C005").Counter==1&&!Row(restored,"C005").HasCopy&&Row(restored,"C001").Claimed==1&&restored.ReadCollections().Available==3,"Reset account");
                Require(Claim(restored,"C005",1).Status==CommandStatus.Applied,"Claim without copy");
                var twice=new GameSession(codec.Decode(codec.Encode(restored.CaptureAtSafePoint(),catalog),catalog,Versions()),catalog);
                Require(Claim(twice,"C005",1).Status==CommandStatus.Rejected&&Row(twice,"C001").Available==2,"Claim persists");
            });
            Test("live VIT claim rebases HP percentage and combat stats",()=>{
                var a=Fresh();a.Account.CollectionCounters[new ContentId("C002")]=1;var prepared=new CatalogEncounterFactory(catalog,balance,20,10).Prepare(a);var hero=prepared.Combat.Actors.First(x=>x.IsHero);hero.Hp=hero.MaxHp.Divide(GameNumber.FromInt64(2));var old=hero.Hp;
                var s=new GameSession(a,catalog);s.BeginEncounter(prepared.Combat);
                var transition=new CombatBuildTransition(new CatalogHeroStatSnapshotProvider(catalog,balance),new RelativeCombatClockAdjustment(balance,20,30));
                var result=s.Execute(new ClaimCollectionCommand("live",s.ReadView().Revision,"C002",1),purchaseBalance:balance,primaryStatTransition:transition);
                var after=s.CaptureAtSafePoint();var h=after.Combat.Actors.First(x=>x.IsHero);
                Require(result.Status==CommandStatus.Applied&&h.Hp.CompareTo(old)>0&&Math.Abs(h.Hp.Divide(h.MaxHp).ToBoundedDouble()-.5)<1e-12,"HP percentage");
                var provider=new CatalogCombatStatsProvider(after.Run,catalog,balance,new CatalogEnemyStatsProvider(catalog,balance),after.Account);
                Require(provider.Resolve(h,after.Combat).MaxHp==h.MaxHp,"Combat provider account modifiers");
            });
            Test("production EXP policy only uses claimed Collection factors",()=>{
                var a=Fresh();a.Account.CollectionCounters[new ContentId("C001")]=10;var s=new GameSession(a,catalog);var e=catalog.Encounters[catalog.Stages[catalog.StartingStageId].EncounterIds[0]];var policy=new CatalogEncounterRewardPolicy(catalog);var random=new Pcg32(1,2);
                Require(policy.Resolve(e,s.CaptureAtSafePoint(),random).ExpGranted==e.ExpBudget,"Unclaimed multiplier");Claim(s,"C001",1);
                Require(policy.Resolve(e,s.CaptureAtSafePoint(),random).ExpGranted==e.ExpBudget.Multiply(GameNumber.Create(101,-2)),"Claimed payout");
            });
            Test("first Boss reward counts once per run and remains independent of claim",()=>{
                var a=Fresh();var stage=catalog.Stages[new ContentId("location-01.boss")];var e=catalog.Encounters[stage.EncounterIds[0]];var actors=new List<ActorState>{new ActorState{InstanceId=1,IsHero=true,DefinitionId=new ContentId("hero"),Life=ActorLifeState.Alive}};ulong id=2;foreach(var enemy in e.EnemyIds)actors.Add(new ActorState{InstanceId=id++,DefinitionId=enemy,Life=ActorLifeState.Dead});
                var state=new GameState(a.Account,new RunState("boss-qa",stage.Id),new CombatState(e.Id,new SimTime(0),actors,false),a.Versions,a.Random,a.Offline);var s=new GameSession(state,catalog);
                Require(s.ResolveEncounterClear(new Reward()).Applied&&!s.ResolveEncounterClear(new Reward()).Applied,"Boss duplicate");Require(Row(s,"C003").Counter==1&&Row(s,"C003").Claimed==0&&s.CollectionResetMultiplier==1,"Boss unclaimed");
            });
            Test("legacy empty schema migrates without rewards; ambiguous counters preserved",()=>{
                var codec=new UnityJsonSaveCodec(new CollectionsSaveCompatibility());var legacy=Fresh(1);var migrated=codec.Decode(codec.Encode(legacy,catalog),catalog,Versions());
                Require(migrated.Versions.Schema==2&&migrated.Account.CollectionClaims.Count==0,"Migration");
                legacy.Account.CollectionCounters[new ContentId("C001")]=10;bool rejected=false;try{codec.Decode(codec.Encode(legacy,catalog),catalog,Versions());}catch(IncompatibleSaveException){rejected=true;}Require(rejected,"Ambiguous migration must fail");
            });
            Test("invalid claims rejected on load; stale revision cannot mutate rewards",()=>{
                var a=Fresh();a.Account.CollectionClaims[new ContentId("C001")]=1;bool rejected=false;try{GameSnapshotDto.FromState(a,catalog.MechanicalHash).ToState(catalog,Versions());}catch(InvalidOperationException){rejected=true;}Require(rejected,"Corrupt claims");
                a=Fresh();a.Account.CollectionCounters[new ContentId("C001")]=10;var s=new GameSession(a,catalog);Require(s.Execute(new ClaimCollectionCommand("stale",99,"C001",1)).Status==CommandStatus.Rejected&&s.ReadCollections().Exp==1,"Stale");
            });
            SaveReport();return new{success=true,checks=passed.ToArray()};
        }
        sealed class Fixture:ICollectionsScreenPort
        {
            public GameSession Session;public int Commands;
            public CollectionsData Override;
            public CollectionsData ReadCollections()=>Override??Session.ReadCollections();
            public CommandResult ClaimCollection(string id,int tier){Commands++;return Claim(Session,id,tier);}
            public CommandResult ClaimAllCollections(){Commands++;return Session.Execute(new ClaimCollectionCommand(Guid.NewGuid().ToString("N"),Session.ReadView().Revision));}
        }
        [InitializeOnLoadMethod]static void Watch(){EditorApplication.playModeStateChanged+=s=>{if(!SessionState.GetBool("CollectionsQA",false))return;if(s==PlayModeStateChange.EnteredPlayMode)EditorApplication.delayCall+=Bind;if(s==PlayModeStateChange.EnteredEditMode){SessionState.SetBool("CollectionsQA",false);EquipmentScreenChecks.Restore();}};}
        [MenuItem("IBM/UI/Preview Collections Screen")]
        public static void Preview(){EquipmentScreenChecks.Prepare();SessionState.SetBool("CollectionsQA",true);EditorApplication.isPlaying=true;}
        public static void Bind(){EquipmentScreenChecks.Bind();Load();layouts.Clear();ReadSavedChecks();Sample();}
        public static void Sample()
        {
            var a=Fresh();a.Account.CollectionCounters[new ContentId("C001")]=1000;a.Account.CollectionClaims[new ContentId("C001")]=1;a.Account.CollectionCounters[new ContentId("C002")]=48;a.Account.CollectionCounters[new ContentId("C004")]=100000;a.Account.CollectionClaims[new ContentId("C004")]=5;a.Account.CollectionCounters[new ContentId("C005")]=1;
            fixture=new Fixture{Session=new GameSession(a,catalog)};Panel.Bind(fixture);Panel.CloseDetail();Panel.SetFilter(0);Hero.SelectTab(4);Hero.view.dialog.SetActive(false);Panel.scroll.verticalNormalizedPosition=1;
        }
        public static void ClaimedItem(){Claim(fixture.Session,"C005",1);Panel.Refresh();Panel.SetFilter(2);}
        public static void PendingEffects(){var a=fixture.Session.CaptureAtSafePoint();a.Account.CollectionCounters[new ContentId("C003")]=3;a.Account.CollectionClaims[new ContentId("C003")]=2;a.Account.CollectionCounters[new ContentId("C002")]=100;a.Account.CollectionClaims[new ContentId("C002")]=3;fixture.Session=new GameSession(a,catalog);Panel.Refresh();}
        public static void Empty(){var a=Fresh();fixture=new Fixture{Session=new GameSession(a,catalog)};Panel.Bind(fixture);Panel.CloseDetail();Panel.SetFilter(0);}
        public static void EmptyFilter(){Empty();fixture.Override=new CollectionsData(Array.Empty<CollectionData>());Panel.Refresh();Panel.SetFilter(2);}
        public static object Layout(string name)
        {
            Canvas.ForceUpdateCanvases();var errors=new List<string>();
            foreach(var t in Panel.GetComponentsInChildren<TMP_Text>())
            {
                t.ForceMeshUpdate();if(t==Panel.detailBody)continue;
                float height=t.enableAutoSizing?t.textBounds.size.y:t.preferredHeight;
                if(height>t.rectTransform.rect.height+3)errors.Add(t.name+": height "+height+">"+t.rectTransform.rect.height);
                if(t.textBounds.size.x>t.rectTransform.rect.width+3)errors.Add(t.name+": width");
            }
            if(Panel.scroll.content.rect.height<Panel.scroll.viewport.rect.height&&Panel.Cards.Count(x=>x.gameObject.activeSelf)>3)errors.Add("List must overflow");
            var result=new{name,success=errors.Count==0,language=GameLocalization.Language,width=Screen.width,height=Screen.height,filter=Panel.Filter,errors=errors.ToArray()};layouts.Add(result);SaveReport();return result;
        }
        public static object Interactions()
        {
            Sample();Panel.filters[2].onClick.Invoke();Require(Panel.Filter==2&&Panel.Cards.Count(x=>x.gameObject.activeSelf)==4,"Item filter");
            int available=fixture.Session.ReadCollections().Available;Panel.claimAll.onClick.Invoke();Require(fixture.Session.ReadCollections().Available==0&&fixture.Commands==1,"Claim all outside filter");Require(available==5,"All count");Panel.claimAll.onClick.Invoke();Require(fixture.Commands==1,"Disabled duplicate bulk");
            Sample();var row=Panel.Cards.First(x=>x.Data.Definition.Id=="C001");row.inspect.onClick.Invoke();Require(Panel.detailRoot.gameObject.activeSelf&&Panel.detailBody.text.Contains("1,000"),"Details");Panel.detailAction.onClick.Invoke();Require(Row(fixture.Session,"C001").Claimed==2,"Detail claim");Panel.source.onClick.Invoke();Require(Hero.view.dialog.activeSelf,"Source dialog");Hero.view.dialogClose.onClick.Invoke();Panel.back.onClick.Invoke();
            Panel.filters[1].onClick.Invoke();Require(Panel.Cards.Count(x=>x.gameObject.activeSelf)==4,"Farm filter");Hero.SelectTab(0);Require(!Panel.gameObject.activeSelf&&Hero.view.panel.gameObject.activeSelf,"Hero navigation");Hero.SelectTab(4);Require(Panel.gameObject.activeSelf,"Reopen");
            var data=new PointerEventData(EventSystem.current){scrollDelta=new Vector2(0,-30)};Panel.scroll.OnScroll(data);Require(Panel.scroll.verticalNormalizedPosition<1,"Wheel");
            passed.Add("UI filters, global bulk count, single detail claim, source, navigation and scroll callbacks");SaveReport();return new{success=true};
        }
        static PointerEventData Pointer(RectTransform rect,float x=0)
        {var pos=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center+Vector2.right*x));return new PointerEventData(EventSystem.current){position=pos,pressPosition=pos,button=PointerEventData.InputButton.Left};}
        static GameObject Hit(PointerEventData pointer)
        {var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(pointer,hits);Require(hits.Count>0,"Raycast hit");pointer.pointerCurrentRaycast=pointer.pointerPressRaycast=hits[0];return hits[0].gameObject;}
        static void Click(Button b)
        {var p=Pointer((RectTransform)b.transform);var hit=Hit(p);Require(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit)==b.gameObject,"Button raycast ownership "+b.name);ExecuteEvents.ExecuteHierarchy(hit,p,ExecuteEvents.pointerClickHandler);}
        public static object PointerInput()
        {
            ((RectTransform)Panel.transform).offsetMax=Vector2.zero;Sample();Canvas.ForceUpdateCanvases();
            foreach(var rect in new[]{Panel.Cards[0].title.rectTransform,Panel.Cards[0].icon.rectTransform})
            {
                Panel.scroll.verticalNormalizedPosition=1;Canvas.ForceUpdateCanvases();var p=Pointer(rect);var hit=Hit(p);
                ExecuteEvents.ExecuteHierarchy(hit,p,ExecuteEvents.initializePotentialDrag);ExecuteEvents.ExecuteHierarchy(hit,p,ExecuteEvents.beginDragHandler);p.position+=Vector2.up*180;
                ExecuteEvents.ExecuteHierarchy(hit,p,ExecuteEvents.dragHandler);ExecuteEvents.ExecuteHierarchy(hit,p,ExecuteEvents.endDragHandler);Panel.scroll.StopMovement();Require(Panel.scroll.verticalNormalizedPosition<.99f,"Swipe over "+rect.name);
            }
            Panel.scroll.verticalNormalizedPosition=.5f;Canvas.ForceUpdateCanvases();var bar=Panel.scroll.verticalScrollbar;var grab=Pointer(bar.handleRect,17);var target=Hit(grab);float before=bar.value;
            ExecuteEvents.ExecuteHierarchy(target,grab,ExecuteEvents.initializePotentialDrag);ExecuteEvents.ExecuteHierarchy(target,grab,ExecuteEvents.pointerDownHandler);ExecuteEvents.ExecuteHierarchy(target,grab,ExecuteEvents.beginDragHandler);grab.position+=Vector2.down*140;
            ExecuteEvents.ExecuteHierarchy(target,grab,ExecuteEvents.dragHandler);ExecuteEvents.ExecuteHierarchy(target,grab,ExecuteEvents.endDragHandler);ExecuteEvents.ExecuteHierarchy(target,grab,ExecuteEvents.pointerUpHandler);Require(bar.value<before-.01f&&bar.handleRect.rect.width>=48,"Wide scrollbar drag");
            var wheel=Pointer(Panel.scroll.viewport);wheel.scrollDelta=new Vector2(0,-100000);ExecuteEvents.ExecuteHierarchy(Hit(wheel),wheel,ExecuteEvents.scrollHandler);Canvas.ForceUpdateCanvases();Require(Panel.scroll.verticalNormalizedPosition<.001f,"Wheel to last row");
            var last=(RectTransform)Panel.Cards.Last(x=>x.gameObject.activeSelf).transform;var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(Panel.scroll.viewport,last);Require(bounds.min.y>=Panel.scroll.viewport.rect.yMin-2,"Final card visible");
            Sample();Canvas.ForceUpdateCanvases();Click(Panel.filters[2]);Canvas.ForceUpdateCanvases();Click(Panel.Cards[0].inspect);Canvas.ForceUpdateCanvases();Click(Panel.detailAction);Require(Row(fixture.Session,"C005").Claimed==1,"Pointer detail claim");Click(Panel.back);
            Click(Panel.claimAll);Require(fixture.Session.ReadCollections().Available==0&&!Hero.view.navigationBadges[4].activeSelf,"Pointer bulk and notification clear");
            EmptyFilter();
            passed.Add("Raycast claim clicks, title/icon swipes, 48-unit scrollbar drag, wheel to final card and badge clear");SaveReport();return new{success=true,next="Call EmptyInput after the next rendered frame for the newly enabled masked button"};
        }
        public static object EmptyInput()
        {Click(Panel.clearFilter);Require(Panel.Filter==0,"Empty filter reset");Empty();Require(!Panel.claimAll.interactable&&Panel.Data.Available==0&&Panel.summary.text.Contains(CollectionsPanelPresenter.T("no.bonuses")),"No rewards/bonuses state");passed.Add("Raycast empty-filter reset after render; no rewards and no bonuses state");SaveReport();return new{success=true};}
        static void SaveReport()
        {
            string path=Path.GetFullPath("../../Docs/UI/Verification/Collections-Screen-Checks.json");Directory.CreateDirectory(Path.GetDirectoryName(path));
            ReadSavedChecks();
            // JsonUtility does not serialize anonymous objects; keep layout records as JSON strings.
            File.WriteAllText(path,"{\n  \"unityVersion\": \""+UnityEngine.Application.unityVersion+"\",\n  \"scope\": \"Session transactions and isolated Play Mode UI; no device build\",\n  \"functional\": "+Newtonsoft.Json.JsonConvert.SerializeObject(passed)+",\n  \"layouts\": "+Newtonsoft.Json.JsonConvert.SerializeObject(layouts,Newtonsoft.Json.Formatting.Indented)+"\n}\n");
        }
        static void ReadSavedChecks(){var path=Path.GetFullPath("../../Docs/UI/Verification/Collections-Screen-Checks.json");if(passed.Count==0&&File.Exists(path)){var previous=Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(path));foreach(var name in previous["functional"]??new Newtonsoft.Json.Linq.JArray())passed.Add(name.ToString());}}
    }
}
