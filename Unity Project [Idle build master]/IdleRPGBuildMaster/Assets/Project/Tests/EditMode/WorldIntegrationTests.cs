using System;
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
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

namespace IBM.Tests.EditMode
{
    public sealed class WorldIntegrationTests
    {
        sealed class WorldFixture:IWorldScreenPort
        {public WorldScreenData Snapshot;public WorldScreenData ReadWorld()=>Snapshot;public CommandResult FarmWorld(string run,string current,string stage)=>throw new InvalidOperationException("Browse-only fixture");}
        sealed class Saves:ISaveStore
        {
            public List<byte[]> Bytes=new List<byte[]>();public bool Fail;
            public IReadOnlyList<byte[]> ReadCandidatesNewestFirst()=>Bytes.AsEnumerable().Reverse().ToArray();
            public void Commit(byte[] bytes){if(Fail)throw new System.IO.IOException("test");Bytes.Add(bytes);}
        }
        ContentCatalog content;BalanceCatalog balance;VersionStamp versions;string language,preference;bool hadPreference;
        static void Set(object target,string property,object value)=>target.GetType().GetProperty(property).SetValue(target,value);
        static void Field(object target,string field,object value)=>target.GetType().GetField(field,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(target,value);
        static void Call(object target,string method)=>target.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(target,null);
        static Bounds RootBounds(RectTransform relative,Transform target)
        {
            var corners=new Vector3[4];((RectTransform)target).GetWorldCorners(corners);var bounds=new Bounds(relative.InverseTransformPoint(corners[0]),Vector3.zero);
            for(int i=1;i<4;i++)bounds.Encapsulate(relative.InverseTransformPoint(corners[i]));return bounds;
        }
        [SetUp] public void Setup()
        {
            var source=AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
            balance=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
            content=source.Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),balance);
            versions=new VersionStamp(GameSnapshotDto.CurrentSchemaVersion,1,1,Pcg32.AlgorithmVersion,source.contentVersion);
            language=GameLocalization.Language;hadPreference=PlayerPrefs.HasKey(GameLocalization.PreferenceKey);preference=PlayerPrefs.GetString(GameLocalization.PreferenceKey,"");
        }
        [TearDown] public void Restore()
        {GameLocalization.SetLanguage(language);if(hadPreference)PlayerPrefs.SetString(GameLocalization.PreferenceKey,preference);else PlayerPrefs.DeleteKey(GameLocalization.PreferenceKey);PlayerPrefs.Save();}
        GameState State(string run="world-integration")
        {
            var account=new AccountState("world-test");account.DiscoveredStages.Add(content.StartingStageId);Set(account,"ResetUnlocked",true);
            var state=new GameState(account,new RunState(run,content.StartingStageId),new CombatState(),versions,SessionRandomState.Create(55),new OfflineAccountingState());
            Set(state.Run,"HighestResetDepth",50);return state;
        }
        byte[] Encode(GameSession session)=>new UnityJsonSaveCodec().Encode(session.CaptureAtSafePoint(),content);
        void WithUI(Action<HeroScreenPresenter,GameRoot,Saves> test)
        {
            var root=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab");var go=new GameObject("IsolatedWorldGame");go.SetActive(false);
            var hero=root.GetComponentInChildren<HeroScreenPresenter>(true);
            try
            {
                root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;root.transform.localScale=Vector3.one;((RectTransform)root.transform).sizeDelta=new Vector2(1206,2622);
                var cam=new GameObject("WorldTestCamera");cam.transform.SetParent(root.transform,false);hero.worldCamera=cam.AddComponent<Camera>();hero.worldCamera.orthographic=true;
                var actors=new GameObject("WorldTestActors");actors.transform.SetParent(root.transform,false);hero.worldRoot=actors.transform;
                var game=go.AddComponent<GameRoot>();Set(game,"Session",new GameSession(State(),content));Set(game,"Content",content);Set(game,"Balance",balance);
                var saves=new Saves();Field(game,"_saves",new SaveCoordinator(new UnityJsonSaveCodec(),saves,content,versions));game.ConfigureGameplay(new WeightedPowerOfferPolicy(content,balance));
                Call(hero,"Awake");Call(hero.view.reset,"Awake");Call(hero.view.world,"Awake");Call(hero.view.collections,"Awake");
                var port=(IHeroScreenPort)Activator.CreateInstance(typeof(IHeroScreenPort).Assembly.GetType("IBM.Presentation.UI.HeroScreenPort"),new object[]{game});hero.Bind(port);
                test(hero,game,saves);
            }
            finally{Call(hero.view.resetFlow,"OnDisable");PrefabUtility.UnloadPrefabContents(root);UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test] public void OrdinaryHudButtonOpensWorldAndKeepsFiveTabsAndBattle()
        {WithUI((h,g,s)=>{var before=Encode(g.Session);h.view.worldButton.onClick.Invoke();Assert.IsTrue(h.WorldOpen);Assert.AreEqual(5,h.view.tabs.Length);Assert.IsTrue(h.view.battleViewport.gameObject.activeSelf);Assert.IsFalse(h.view.panel.gameObject.activeSelf);Assert.AreNotEqual(Color.white,h.view.worldButton.image.color);CollectionAssert.AreEqual(before,Encode(g.Session));});}
        [TestCase(false)][TestCase(true)]
        public void StarterPowerTutorialKeepsTheCurrentPanelUntilPowersIsPressed(bool alreadyOpen)
        {
            WithUI((hero,game,saves)=>
            {
                hero.ShowEquippedItems();
                var state=State();
                Set(state.Account,"Tutorial",TutorialProgress.Enabled|TutorialProgress.Stats);
                var starter=new ContentId("location-01.starter-choice");
                state.Account.UnlockedPowers.Add(GameSession.TutorialPower);
                state.Run.TriggeredMilestones.Add(starter);
                state.Run.PendingPowerChoiceMilestones.Add(starter);
                state.Run.PendingPowerOffer.Add(GameSession.TutorialPower);
                Set(state.Run,"ActivePowerOfferMilestoneId",starter);
                Set(game,"Session",new GameSession(state,content));
                Call(hero,"Refresh");
                Assert.IsFalse(hero.view.powerChoice.gameObject.activeSelf,"The pending offer may already be present at load");
                if(alreadyOpen)hero.view.tabs[(int)GameplayPanel.Powers].onClick.Invoke();
                else
                {
                    hero.view.derivedInfo[0].onClick.Invoke();
                    Assert.IsTrue(hero.view.dialog.activeSelf);
                }
                typeof(HeroScreenPresenter).GetMethod("BindTutorial",BindingFlags.Instance|BindingFlags.NonPublic)
                    .Invoke(hero,new object[]{game});
                Assert.IsFalse(hero.view.dialog.activeSelf);
                Call(hero,"RenderTutorial");
                var heading=hero.view.transform.Find("FirstRunTutorial/CoachMark/Title").GetComponent<TMPro.TMP_Text>();
                Assert.That(heading.text,Is.EqualTo(GameLocalization.Text("tutorial.power.open.title")));
                Assert.That(hero.view.equipment.gameObject.activeSelf,Is.EqualTo(!alreadyOpen));
                Assert.That(hero.view.powerChoice.gameObject.activeSelf,Is.EqualTo(alreadyOpen));
                hero.view.tabs[(int)GameplayPanel.Powers].onClick.Invoke();
                Call(hero,"RenderTutorial");
                Assert.IsTrue(hero.view.powerChoice.gameObject.activeSelf);
                Assert.That(heading.text,Is.EqualTo(GameLocalization.Text("tutorial.power.title")));
                Assert.IsTrue(hero.view.powerChoice.cards.Any(card=>card.Data?.Id==GameSession.TutorialPower.Value));
            });
        }
        [Test] public void TutorialHidesCombatBoostAndOnlyFarmAllowsOpeningWorld()
        {
            WithUI((hero,game,saves)=>
            {
                Field(hero,"tutorialRoot",game);
                var changeGuide=typeof(HeroScreenPresenter).GetMethod("ChangeGuide",BindingFlags.Instance|BindingFlags.NonPublic);
                void Guide(string name)=>changeGuide.Invoke(hero,new[]{Enum.Parse(changeGuide.GetParameters()[0].ParameterType,name)});
                var boost=hero.view.GetComponent<CombatBoostView>();
                var action=hero.view.panel.parent.Find("CombatBoostAction").gameObject;
                Assert.IsTrue(action.activeSelf);
                boost.Open();
                Assert.IsTrue(boost.IsOpen);
                foreach(var guide in new[]{"Stats","Equipment","Power","Auto","Reset","Points"})
                {
                    Guide(guide);
                    Call(boost,"Refresh");
                    boost.Open();
                    hero.view.locationButton.onClick.Invoke();
                    Assert.IsFalse(action.activeSelf,guide);
                    Assert.IsFalse(boost.IsOpen,guide);
                    Assert.IsFalse(hero.WorldOpen,guide);
                }
                Guide("None");
                hero.view.locationButton.onClick.Invoke();
                Assert.IsTrue(hero.WorldOpen);
                Guide("Farm");
                Assert.IsFalse(hero.WorldOpen);
                hero.view.locationButton.onClick.Invoke();
                Assert.IsFalse(action.activeSelf);
                Assert.IsTrue(hero.WorldOpen);
                Assert.IsTrue(hero.view.world.stagesPage.activeSelf);
                hero.CloseWorld();
                Guide("None");
                Assert.IsTrue(action.activeSelf);
                hero.view.locationButton.onClick.Invoke();
                Assert.IsTrue(hero.WorldOpen);
            });
        }
        [Test] public void FifthWinClosesTheShopModalAndGuidesOnlyTheStrengthPurchase()
        {
            WithUI((hero,game,saves)=>
            {
                var state=State();
                state.Account.Tutorial=TutorialProgress.Enabled|TutorialProgress.FarmStarted;
                Set(state.Account,"ResetUnlocked",false);
                Set(state.Run,"AutoPush",false);
                var fourth=new ContentId("location-01.stage-04");
                Set(state.Run,"SelectedStageId",fourth);
                state.Account.DiscoveredStages.Add(fourth);
                foreach(var stage in content.Locations[new ContentId("location-01")].StageIds.Take(3))
                {
                    int required=content.Stages[stage].BaseRequiredEncounters;
                    state.Run.StageRequiredClears[stage]=required;
                    state.Run.StageEncounterRequirements[stage]=required;
                    state.Run.CompletedStages.Add(stage);
                    state.Run.CompletedStageOrder.Add(stage);
                    state.Account.DiscoveredStages.Add(stage);
                }
                state.Run.StageRequiredClears[fourth]=4;
                state.Run.StageEncounterRequirements[fourth]=content.Stages[fourth].BaseRequiredEncounters;
                Set(game,"Session",new GameSession(state,content));
                var access=BindingFlags.Instance|BindingFlags.NonPublic;
                typeof(HeroScreenPresenter).GetMethod("BindTutorial",access).Invoke(hero,new object[]{game});
                var allowed=(List<RectTransform>)typeof(HeroScreenPresenter).GetField("tutorialInput",access).GetValue(hero);
                var visible=(List<RectTransform>)typeof(HeroScreenPresenter).GetField("tutorialVisible",access).GetValue(hero);
                void CheckStep(UnityEngine.UI.Button button,params RectTransform[] revealed)
                {
                    Call(hero,"RenderTutorial");
                    Assert.That(allowed,Is.EqualTo(new[]{(RectTransform)button.transform}));
                    Assert.That(visible,Is.EquivalentTo(revealed));
                }

                CheckStep(hero.view.autoPushButton,(RectTransform)hero.view.autoPushButton.transform);
                hero.view.autoPushButton.onClick.Invoke();
                Assert.That(game.Session.QuoteShop("str").Balance,Is.Zero);
                Assert.That(saves.Bytes.Count,Is.EqualTo(1));
                hero.view.tabs[4].onClick.Invoke();
                var shop=hero.view.GetComponent<ShopPanel>();
                Assert.IsTrue(shop.window.gameObject.activeSelf);
                shop.OpenWallet();
                Assert.IsTrue(shop.HasOpenOverlay);
                var prepared=new CatalogEncounterFactory(content,balance,0,3).Prepare(game.Session.CaptureAtSafePoint());
                game.Session.BeginEncounter(prepared.Combat);
                var cleared=game.Session.CaptureAtSafePoint();
                foreach(var enemy in cleared.Combat.Actors.Where(actor=>!actor.IsHero))
                {enemy.Hp=GameNumber.Zero;enemy.RegenAnchorHp=GameNumber.Zero;enemy.Life=ActorLifeState.Dead;}
                Set(cleared.Combat,"Active",false);
                Set(game,"Session",new GameSession(cleared,content));
                var rewards=new CatalogEncounterRewardPolicy(content,new ProceduralGearGenerator(content,balance));
                Assert.IsTrue(game.Session.ResolveEncounterClear(rewards).Applied);
                Call(hero,"Refresh");
                Assert.IsFalse(shop.HasOpenOverlay);
                Assert.That(game.Session.QuoteShop("str").Balance,Is.EqualTo(50));
                CheckStep(hero.view.tabs[4],(RectTransform)hero.view.tabs[4].transform);
                hero.view.tabs[4].onClick.Invoke();
                var strength=shop.buyButtons.Single(button=>button.name=="Buy_str");
                var viewport=strength.GetComponentInParent<UnityEngine.UI.ScrollRect>().viewport;
                var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(viewport,strength.transform);
                Assert.That(bounds.min.y,Is.GreaterThanOrEqualTo(viewport.rect.yMin-1));
                Assert.That(bounds.max.y,Is.LessThanOrEqualTo(viewport.rect.yMax+1));
                CheckStep(strength,(RectTransform)shop.walletButton.transform,(RectTransform)strength.transform.parent);
                strength.onClick.Invoke();
                Assert.IsTrue(shop.confirmation.gameObject.activeSelf);
                var backdrop=shop.confirmation.Find("CanvasDimmer").gameObject;
                Assert.IsFalse(backdrop.activeSelf);
                CheckStep(shop.confirm,(RectTransform)shop.confirm.transform.parent);
                shop.confirm.onClick.Invoke();
                Call(hero,"Refresh");
                Assert.That(game.Session.ReadShop().Strength,Is.EqualTo(1));
                Assert.That(game.Session.QuoteShop("str").Balance,Is.Zero);
                Assert.IsFalse(game.Session.ReadTutorial().StrengthShop);
                Assert.IsFalse(hero.view.transform.Find("FirstRunTutorial").gameObject.activeSelf);
                Assert.IsTrue(backdrop.activeSelf);
                Assert.That(saves.Bytes.Count,Is.EqualTo(2));
            });
        }
        [Test] public void CloseReturnsToPreviousEquipmentPanel()
        {WithUI((h,g,s)=>{h.ShowEquippedItems();h.OpenWorld();h.view.world.close.onClick.Invoke();Assert.IsFalse(h.WorldOpen);Assert.IsTrue(h.view.equipment.gameObject.activeSelf);Assert.AreEqual(1,h.SelectedTab);});}
        [Test] public void BottomTabLeavesWorldNormally()
        {WithUI((h,g,s)=>{h.OpenWorld();h.view.tabs[4].onClick.Invoke();Assert.IsFalse(h.WorldOpen);Assert.IsTrue(h.view.GetComponent<ShopPanel>().window.gameObject.activeSelf);Assert.IsFalse(h.view.collections.gameObject.activeSelf);Assert.AreEqual(Color.white,h.view.worldButton.image.color);});}
        [Test] public void BrowseLockedStageDoesNotChangeFarmOrSave()
        {WithUI((h,g,s)=>{var before=Encode(g.Session);h.OpenWorld();h.view.world.OpenLocation("location-01");h.view.world.SelectStage("location-01.stage-08");Assert.AreEqual("location-01.stage-08",h.view.world.SelectedStageId);Assert.IsFalse(h.view.world.farm.interactable);CollectionAssert.AreEqual(before,Encode(g.Session));Assert.IsEmpty(s.Bytes);});}
        [Test] public void SuccessfulFarmRefreshesHudAndPersistsFreshBattle()
        {WithUI((h,g,s)=>{var state=State();state.Run.CompletedStages.Add(content.StartingStageId);state.Run.StageRequiredClears[content.StartingStageId]=10;state.Run.CompletedStageOrder.Add(content.StartingStageId);Set(g,"Session",new GameSession(state,content));h.OpenWorld();h.view.world.OpenSource("location-01.stage-02");h.view.world.farm.onClick.Invoke();Assert.IsFalse(g.Session.CaptureAtSafePoint().Run.AutoPush);Assert.AreEqual("location-01.stage-02",g.Session.ReadWorldScreen().CurrentStageId);Assert.IsTrue(g.Session.CaptureAtSafePoint().Combat.Active);Assert.That(h.view.stage.text,Does.Contain("2"));Assert.IsEmpty(s.Bytes);R10Fixture.TickSave(g,0);R10Fixture.TickSave(g,5);Assert.AreEqual(1,s.Bytes.Count);var restored=new UnityJsonSaveCodec().Decode(s.Bytes[0],content,versions);Assert.AreEqual("location-01.stage-02",restored.Run.SelectedStageId.Value);Assert.IsFalse(restored.Run.AutoPush);});}
        [Test] public void RejectedFarmShowsReasonAndKeepsAutoPushCombatAndSave()
        {WithUI((h,g,s)=>{h.OpenWorld();h.view.world.OpenSource("location-01.stage-08");var before=Encode(g.Session);h.view.world.Farm();Assert.That(h.view.world.message.text,Does.Contain(WorldScreenPresenter.T("requires")));CollectionAssert.AreEqual(before,Encode(g.Session));Assert.IsEmpty(s.Bytes);});}
        [Test] public void FailedPeriodicSaveRetriesLatestWorldState()
        {WithUI((h,g,s)=>{h.OpenWorld();h.view.world.OpenSource(content.StartingStageId.Value);R10Fixture.TickSave(g,0);h.view.world.Farm();s.Fail=true;R10Fixture.TickSave(g,5);Assert.IsEmpty(s.Bytes);s.Fail=false;R10Fixture.TickSave(g,9.99);Assert.IsEmpty(s.Bytes);R10Fixture.TickSave(g,10);CollectionAssert.AreEqual(Encode(g.Session),s.Bytes.Single());});}
        [Test] public void OldPointerCannotFarmNewlySelectedStage()
        {WithUI((h,g,s)=>{h.OpenWorld();var w=h.view.world;w.OpenSource(content.StartingStageId.Value);w.farmGuard.OnPointerDown(new PointerEventData(null));w.SelectStage("location-01.stage-02");w.farm.onClick.Invoke();Assert.IsEmpty(s.Bytes);Assert.IsTrue(g.Session.CaptureAtSafePoint().Run.AutoPush);Assert.AreEqual(WorldScreenPresenter.T("StaleWorldTarget"),w.message.text);});}
        [Test, Category("PowerChoiceStage05")] public void PendingChoiceAllowsWorldBrowsingAndReturn()
        {
            WithUI((h,g,s)=>
            {
                h.OpenWorld();
                var state=State();
                state.Account.UnlockedPowers.UnionWith(content.Powers.Keys);
                var milestone=new ContentId("location-01.normal-choice");
                state.Run.PendingPowerChoiceMilestones.Add(milestone);
                state.Run.TriggeredMilestones.Add(milestone);
                Set(state.Run,"ActivePowerOfferMilestoneId",milestone);
                state.Run.PendingPowerOffer.AddRange(content.Powers.Keys.OrderBy(x=>x).Take(3));
                Set(g,"Session",new GameSession(state,content));
                Call(h,"Refresh");
                Assert.IsTrue(h.WorldOpen);
                Assert.IsFalse(h.view.powerChoice.gameObject.activeSelf);
                Assert.IsTrue(h.view.navigationBadges[(int)GameplayPanel.Powers].activeSelf);
                h.SelectTab((int)GameplayPanel.Powers);
                Assert.IsFalse(h.WorldOpen);
                Assert.IsTrue(h.view.powerChoice.gameObject.activeSelf);
                Assert.AreEqual("PowerChoiceRequired",g.FarmStage(state.Run.RunId,state.Run.SelectedStageId.Value,state.Run.SelectedStageId.Value).Reason);
            });
        }
        [Test] public void ResetPreparationAllowsWorldBrowsingWithoutPauseOrMutation()
        {WithUI((h,g,s)=>{Assert.IsTrue(h.view.resetFlow.OpenPreparation());var before=Encode(g.Session);h.OpenWorld();Assert.IsTrue(h.WorldOpen);Assert.IsFalse(g.ResetConfirmationPaused);CollectionAssert.AreEqual(before,Encode(g.Session));});}
        [Test] public void CollectionSourceOpensStageWithoutFarming()
        {WithUI((h,g,s)=>{h.SelectTab(4);h.view.collections.Open("C005");var before=Encode(g.Session);h.view.collections.source.onClick.Invoke();Assert.IsTrue(h.WorldOpen);Assert.AreEqual("location-01.stage-01",h.view.world.SelectedStageId);CollectionAssert.AreEqual(before,Encode(g.Session));h.CloseWorld();Assert.IsTrue(h.view.collections.detailRoot.gameObject.activeSelf);});}
        [Test] public void CombatTicksRetainRowsSelectionAndScroll()
        {WithUI((h,g,s)=>{h.OpenWorld();var w=h.view.world;w.OpenSource("location-01.stage-08");Canvas.ForceUpdateCanvases();w.stagesScroll.verticalNormalizedPosition=.37f;var rows=w.StageRows.ToArray();for(int i=0;i<4;i++){Field(g,"_pendingMicroseconds",1000L);Call(g,"Update");w.Refresh();}Assert.AreEqual("location-01.stage-08",w.SelectedStageId);CollectionAssert.AreEqual(rows,w.StageRows);Assert.AreEqual(.37f,w.stagesScroll.verticalNormalizedPosition,.02f);Assert.IsTrue(g.Session.CaptureAtSafePoint().Combat.Active);});}
        [Test] public void ViewRoundTripRestoresWorldTargetAndStageScroll()
        {WithUI((h,g,s)=>{h.ShowEquippedItems();h.OpenWorld();var w=h.view.world;w.OpenSource("location-01.stage-08");Canvas.ForceUpdateCanvases();w.stagesScroll.verticalNormalizedPosition=.42f;var state=JsonUtility.FromJson<GameplayViewState>(JsonUtility.ToJson(h.CaptureView()));h.SelectTab(0);h.RestoreView(state);Assert.IsTrue(h.WorldOpen);Assert.AreEqual("location-01.stage-08",w.SelectedStageId);Assert.AreEqual(.42f,w.stagesScroll.verticalNormalizedPosition,.02f);h.CloseWorld();Assert.IsTrue(h.view.equipment.gameObject.activeSelf);});}
        [Test] public void NewRunClosesWorldAndInvalidatesOldSelection()
        {WithUI((h,g,s)=>{h.OpenWorld();h.view.world.OpenSource("location-01.stage-08");Set(g,"Session",new GameSession(State("new-world-run"),content));Call(h,"Refresh");Assert.IsFalse(h.WorldOpen);h.OpenWorld();Assert.IsTrue(h.view.world.stagesPage.activeSelf);Assert.AreEqual(content.StartingStageId.Value,h.view.world.SelectedStageId);});}
        [Test] public void LanguageUsesSharedTablesAndPreservesSelection()
        {WithUI((h,g,s)=>{h.OpenWorld();h.view.world.OpenSource("location-01.stage-08");GameLocalization.SetLanguage("ru");Call(h.view.world,"Language");Assert.AreEqual("Фармить здесь",h.view.world.farmText.text);GameLocalization.SetLanguage("en");Call(h.view.world,"Language");Assert.AreEqual("Farm here",h.view.world.farmText.text);Assert.AreEqual("location-01.stage-08",h.view.world.SelectedStageId);CollectionAssert.AreEquivalent(GameLocalization.ReadTable("en").Keys,GameLocalization.ReadTable("ru").Keys);});}
        [Test] public void ImportedArtHasUsableSliceCentersAndSavedScreenReferences()
        {WithUI((h,g,s)=>{Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/World/WorldStages.prefab"));foreach(var file in System.IO.Directory.GetFiles("Assets/Project/Art/UI/World","*.png")){var imp=(TextureImporter)AssetImporter.GetAtPath(file.Replace('\\','/'));Assert.AreEqual(TextureImporterType.Sprite,imp.textureType);Assert.IsFalse(imp.mipmapEnabled);Assert.AreEqual(TextureImporterCompression.Uncompressed,imp.textureCompression);var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(file);Assert.Less(sprite.border.x+sprite.border.z,sprite.rect.width);Assert.Less(sprite.border.y+sprite.border.w,sprite.rect.height);}Assert.AreEqual(3*h.view.world.catalog.stageHeight+2*h.view.world.catalog.spacing,h.view.world.stagesScroll.GetComponent<UnityEngine.UI.LayoutElement>().preferredHeight);});}
        [Test] public void BackKeepsLocationsScrollWithScrollableFixture()
        {WithUI((h,g,s)=>{var data=g.Session.ReadWorldScreen();var real=data.Locations[0];var many=Enumerable.Range(1,8).Select(i=>new WorldLocationData{Id="test-location-"+i,Number=i,Stages=real.Stages,Total=10,Accessible=true}).ToArray();data.Locations=many;var w=h.view.world;w.BindPort(new WorldFixture{Snapshot=data});h.OpenWorld();Canvas.ForceUpdateCanvases();w.locationsScroll.verticalNormalizedPosition=.38f;w.OpenLocation("test-location-1");w.Back();Assert.IsTrue(w.locationsPage.activeSelf);Assert.AreEqual(.38f,w.locationsScroll.verticalNormalizedPosition,.02f);w.locationsScroll.verticalNormalizedPosition=0;Canvas.ForceUpdateCanvases();var last=RootBounds(w.locationsScroll.viewport,w.LocationRows.Last().transform);Assert.That(last.min.y,Is.GreaterThanOrEqualTo(w.locationsScroll.viewport.rect.yMin-1));Assert.That(last.max.y,Is.LessThanOrEqualTo(w.locationsScroll.viewport.rect.yMax+1));Assert.IsEmpty(s.Bytes);});}
        [Test] public void ActualResetDropsOldWorldSelectionAndRestoresRunStart()
        {WithUI((h,g,s)=>{h.OpenWorld();h.view.world.OpenSource("location-01.stage-08");h.CloseWorld();h.SelectTab(3);Assert.IsTrue(h.view.resetFlow.OpenPreparation());h.view.resetFlow.Advance();Assert.IsFalse(g.ResetConfirmationPaused);Assert.AreNotEqual("world-integration",g.Session.ReadWorldScreen().RunId);h.OpenWorld();Assert.IsTrue(h.WorldOpen);Assert.IsTrue(h.view.world.stagesPage.activeSelf);Assert.AreEqual(content.StartingStageId.Value,h.view.world.SelectedStageId);Assert.AreEqual(content.StartingStageId.Value,g.Session.ReadWorldScreen().CurrentStageId);});}
        [Test] public void ActualRowButtonsBrowseWithoutFarmCommands()
        {WithUI((h,g,s)=>{h.OpenWorld();var w=h.view.world;var card=w.LocationRows[0];Call(card,"Awake");card.action.onClick.Invoke();Assert.IsTrue(w.stagesPage.activeSelf);var row=w.StageRows[7];Call(row,"Awake");row.action.onClick.Invoke();Assert.AreEqual("location-01.stage-08",w.SelectedStageId);Assert.AreEqual(content.StartingStageId.Value,g.Session.ReadWorldScreen().CurrentStageId);Assert.IsEmpty(s.Bytes);});}
        [Test] public void LoadRemovesAccessAndInvalidatesPressedFarmButton()
        {WithUI((h,g,s)=>{var state=State();state.Run.CompletedStages.Add(content.StartingStageId);Set(g,"Session",new GameSession(state,content));h.OpenWorld();var w=h.view.world;w.OpenSource("location-01.stage-02");Assert.IsTrue(w.farm.interactable);w.farmGuard.OnPointerDown(new PointerEventData(null));var loaded=new UnityJsonSaveCodec().Decode(Encode(new GameSession(State(),content)),content,versions);Set(g,"Session",new GameSession(loaded,content));w.Refresh();Assert.AreEqual("location-01.stage-02",w.SelectedStageId);Assert.IsFalse(w.farm.interactable);w.farm.onClick.Invoke();Assert.IsEmpty(s.Bytes);Assert.AreEqual(content.StartingStageId.Value,g.Session.ReadWorldScreen().CurrentStageId);});}
        [Test] public void StageListSharesHeightWithFarmDetailsOnAShortScreen()
        {
            WithUI((hero,game,saves)=>
            {
                hero.OpenWorld();
                var world=hero.view.world;
                world.OpenSource(content.StartingStageId.Value);
                ((RectTransform)hero.GetComponentInParent<Canvas>().transform).sizeDelta=new Vector2(1206,1800);
                LowerWindowLayout.Apply(hero.view);
                Canvas.ForceUpdateCanvases();
                Call(world,"LateUpdate");
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(world.detailsScroll.content);
                var listHeight=world.stagesScroll.GetComponent<UnityEngine.UI.LayoutElement>().preferredHeight;
                Assert.That(listHeight,Is.InRange(300f,world.detailsScroll.viewport.rect.height));
                Assert.That(world.StageRows[0].GetComponent<UnityEngine.UI.LayoutElement>().preferredHeight,Is.EqualTo(126));
                Assert.That(world.StageRows[0].description.fontSize,Is.GreaterThanOrEqualTo(32));
            });
        }
        [Test] public void OnlyBrowsedStageHasBlueOutlineAndLocationNumberIsNotDuplicated()
        {WithUI((h,g,s)=>{h.OpenWorld();var w=h.view.world;Assert.That(w.LocationRows[0].title.text,Is.EqualTo(GameLocalization.Text("location-01")));var before=Encode(g.Session);w.OpenSource("location-01.stage-02");Assert.IsFalse(w.StageRows[0].selection.gameObject.activeSelf);Assert.IsTrue(w.StageRows[1].selection.gameObject.activeSelf);Assert.IsTrue(w.StageRows[0].statusBadge.activeSelf);CollectionAssert.AreEqual(before,Encode(g.Session));});}
        [Test] public void AutoPushBadgeRefreshDoesNotChangeBrowsedStage()
        {WithUI((h,g,s)=>{var data=g.Session.ReadWorldScreen();data.AutoPush=true;var w=h.view.world;w.BindPort(new WorldFixture{Snapshot=data});h.OpenWorld();w.OpenSource("location-01.stage-02");Assert.That(w.StageRows[0].badgeText.text,Is.EqualTo(WorldScreenPresenter.T("here")));data.AutoPush=false;w.Refresh();Assert.That(w.StageRows[0].badgeText.text,Is.EqualTo(WorldScreenPresenter.T("farming")));Assert.That(w.SelectedStageId,Is.EqualTo("location-01.stage-02"));Assert.IsEmpty(s.Bytes);});}
        [TestCase(1206,2622,false,"ru")] [TestCase(1206,2622,true,"en")]
        [TestCase(1080,1920,false,"ru")] [TestCase(1080,1920,true,"en")]
        [TestCase(1206,2622,false,"en")] [TestCase(1206,2622,true,"ru")]
        [TestCase(1080,1920,false,"en")] [TestCase(1080,1920,true,"ru")]
        public void ApprovedWorldGeometrySupportsLongLabelsSafeAreaAndLastStage(int width,int height,bool insets,string lang)
        {
            WithUI((h,g,s)=>
            {
                GameLocalization.SetLanguage(lang);var w=h.view.world;h.OpenWorld();
                ((RectTransform)h.GetComponentInParent<Canvas>().transform).sizeDelta=new Vector2(1206,height*1206f/width);
                if(insets)LowerWindowLayout.Bounds((RectTransform)h.view.transform.parent,.01f,.035f,.99f,.96f);
                LowerWindowLayout.Apply(h.view);Canvas.ForceUpdateCanvases();
                var card=w.LocationRows[0];card.title.text=lang=="ru"?"1. Очень длинное название локации у дальнего каменного перевала":"1. A very long location name beyond the distant mountain crossing";
                card.SizeLocationTitle();UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(w.locationsScroll.content);Canvas.ForceUpdateCanvases();card.title.ForceMeshUpdate(true,true);
                Assert.That(card.GetComponent<UnityEngine.UI.LayoutElement>().preferredHeight,Is.EqualTo(260));
                Assert.That(card.title.textInfo.characterCount,Is.GreaterThan(10));
                Assert.That(card.illustration.GetComponentInParent<UnityEngine.UI.Mask>(true).showMaskGraphic,Is.False);
                w.OpenSource("location-01.boss");Canvas.ForceUpdateCanvases();
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(w.stagesScroll.content);UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(w.detailsScroll.content);
                w.stagesScroll.verticalNormalizedPosition=0;w.detailsScroll.verticalNormalizedPosition=0;Canvas.ForceUpdateCanvases();
                var last=RootBounds(w.stagesScroll.viewport,w.StageRows.Last().transform);
                Assert.That(last.min.y,Is.EqualTo(w.stagesScroll.viewport.rect.yMin).Within(2));
                var farm=RectTransformUtility.CalculateRelativeRectTransformBounds(w.detailsScroll.viewport,w.farm.transform);
                Assert.That(farm.min.y,Is.GreaterThanOrEqualTo(w.detailsScroll.viewport.rect.yMin-1));
                Assert.That(farm.max.y,Is.LessThanOrEqualTo(w.detailsScroll.viewport.rect.yMax+1));
                Assert.IsEmpty(s.Bytes);
            });
        }
        [TestCase("ru")] [TestCase("en")]
        public void LargeLocationCountersKeepUniformCardHeight(string lang)
        {
            WithUI((h,g,s)=>
            {
                GameLocalization.SetLanguage(lang);var data=g.Session.ReadWorldScreen();data.Locations[0].Completed=int.MaxValue;data.Locations[0].Total=int.MaxValue;
                var w=h.view.world;w.BindPort(new WorldFixture{Snapshot=data});h.OpenWorld();Canvas.ForceUpdateCanvases();
                var row=w.LocationRows[0];row.SizeLocationTitle();UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(w.locationsScroll.content);Canvas.ForceUpdateCanvases();
                Assert.That(row.description.rectTransform.rect.height,Is.GreaterThanOrEqualTo(row.description.preferredHeight-.5f));
                Assert.That(row.GetComponent<UnityEngine.UI.LayoutElement>().preferredHeight,Is.EqualTo(260));Assert.IsEmpty(s.Bytes);
            });
        }
        [Test] public void CurrentCompletedLocationKeepsBothCurrentAndBossStatusesWithoutOverlap()
        {
            WithUI((h,g,s)=>
            {
                var data=g.Session.ReadWorldScreen();data.Locations[0].BossDefeated=true;data.Locations[0].Completed=10;data.Locations[0].Current=true;
                var w=h.view.world;w.BindPort(new WorldFixture{Snapshot=data});h.OpenWorld();var row=w.LocationRows[0];
                Assert.IsTrue(row.statusBadge.activeSelf);Assert.That(row.status.text,Is.EqualTo(WorldScreenPresenter.T("boss.defeated")));
                Assert.That(row.status.rectTransform.anchorMax.y,Is.LessThan(((RectTransform)row.statusBadge.transform).anchorMin.y));
                Assert.That(((RectTransform)row.action.transform).anchorMax.y,Is.LessThan(row.status.rectTransform.anchorMin.y));Assert.IsEmpty(s.Bytes);
            });
        }
        [Test] public void CloseReturnsToUnresolvedEquipmentCandidate()
        {WithUI((h,g,s)=>{var state=State();state.Run.Inventory.Add(new ItemInstanceState{InstanceId=1,DefinitionId=content.Items.Keys.First(),ItemLevel=1});state.Run.PendingEquipment.Add(1);Set(g,"Session",new GameSession(state,content));h.SelectTab(1);Assert.IsTrue(h.view.equipmentSwap.gameObject.activeSelf);h.OpenWorld();h.CloseWorld();Assert.IsTrue(h.view.equipmentSwap.gameObject.activeSelf);Assert.AreEqual(1,g.Session.CaptureAtSafePoint().Run.PendingEquipment.Count);Assert.IsEmpty(s.Bytes);});}
    }
}
