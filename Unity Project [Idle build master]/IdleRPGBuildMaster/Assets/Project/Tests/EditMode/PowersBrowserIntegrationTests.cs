using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Infrastructure;
using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed partial class PowersBrowserIntegrationTests
    {
        ContentCatalog content;BalanceCatalog balance;VersionStamp versions;
        bool hadLanguage;string originalPreference,originalLanguage;
        [SetUp] public void Setup()
        {
            var asset=AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
            balance=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
            content=asset.Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),balance);
            versions=new VersionStamp(GameSnapshotDto.CurrentSchemaVersion,1,1,Pcg32.AlgorithmVersion,asset.contentVersion);
            hadLanguage=PlayerPrefs.HasKey(GameLocalization.PreferenceKey);originalPreference=PlayerPrefs.GetString(GameLocalization.PreferenceKey,"");originalLanguage=GameLocalization.Language;
        }
        [TearDown] public void RestoreLanguage()
        {
            GameLocalization.SetLanguage(originalLanguage);
            if(hadLanguage)PlayerPrefs.SetString(GameLocalization.PreferenceKey,originalPreference);else PlayerPrefs.DeleteKey(GameLocalization.PreferenceKey);
            PlayerPrefs.Save();
        }
        GameState State(int owned=1,bool unlockAll=false,string runId="browser-run")
        {
            var account=new AccountState("browser-test");account.DiscoveredStages.Add(content.StartingStageId);
            if (unlockAll) account.DefeatedBosses.Add(EndlessContent.GateId);
            account.UnlockedPowers.UnionWith(unlockAll?content.Powers.Keys:Enumerable.Range(1,3).Select(i=>new ContentId("P"+i.ToString("000"))));
            var run=new RunState(runId,content.StartingStageId);run.OwnedPowers.UnionWith(Enumerable.Range(1,owned).Select(i=>new ContentId("P"+i.ToString("000"))));
            return new GameState(account,run,new CombatState(),versions,SessionRandomState.Create(55),new OfflineAccountingState());
        }
        static void Call(object instance,string method)=>instance.GetType().GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(instance,null);
        static void Set(object instance,string property,object value)=>instance.GetType().GetProperty(property).SetValue(instance,value);
        byte[] Encode(GameSession session)=>new UnityJsonSaveCodec().Encode(session.CaptureAtSafePoint(),content);
        [Test] public void NextChoiceShowsTheRealStageBattleIncludingCompressionAndAvailableOffer()
        {
            var state=State(0);
            var data=new GameSession(state,content).ReadPowersBrowser();
            Assert.That(data.NextChoice,Is.EqualTo((1,1,2)));
            state.Account.ResetUpgrades[new ContentId("compression")]=9;
            var session=new GameSession(state,content);
            Assert.That(session.ReadPowersBrowser().NextChoice,Is.EqualTo((1,1,1)));
            var starter=content.Locations[new ContentId("location-01")].Milestones
                .Single(m=>m.Kind==ProgressMilestoneKind.PowerChoice&&m.Point==2);
            state.Run.TriggeredMilestones.Add(starter.Id);
            state.Run.PendingPowerChoiceMilestones.Add(starter.Id);
            session=new GameSession(state,content);
            session.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(content,balance));
            Assert.That(session.ReadPowersBrowser().ChoiceReady,Is.True);
            Assert.That(session.ReadPowersBrowser().NextChoice,Is.Null);
        }
        [Test]
        public void PastBattleDoesNotAdvertiseTheStarterChoiceAgain()
        {
            var state = State(1);
            state.Run.StageRequiredClears[content.StartingStageId] = 2;
            state.Run.StageEncounterRequirements[content.StartingStageId] = 10;
            var data = new GameSession(state, content).ReadPowersBrowser();
            Assert.That(data.NextChoice, Is.Not.Null);
            Assert.That(data.NextChoice, Is.Not.EqualTo((1, 1, 2)));
        }

        [Test]
        public void EndlessChoiceHintShowsFloorUntilTheOfferIsReadyThenClearsAfterChoosing()
        {
            WithPanel((panel, port) =>
            {
                GameLocalization.SetLanguage("ru");
                var state = State(0, true);
                state.Run.CompletedStages.Add(EndlessContent.GateId);
                state.Run.CompletedStageOrder.Add(EndlessContent.GateId);
                state.Account.DiscoveredStages.Add(EndlessContent.StageId);
                Set(state.Run, "SelectedStageId", EndlessContent.StageId);
                port.session = new GameSession(state, content);
                panel.RefreshFromPort();
                var hint = panel.transform.Find("NextSkillChoice").GetComponent<TMPro.TMP_Text>();
                Assert.That(port.session.ReadPowersBrowser().NextEndlessChoice, Is.EqualTo(500));
                Assert.That(hint.text, Is.EqualTo("Следующий выбор\nПобеда на e-500"));

                var milestone = new ContentId("location-09.endless-500-choice");
                state.Run.TriggeredMilestones.Add(milestone);
                state.Run.PendingPowerChoiceMilestones.Add(milestone);
                Set(state.Run, "EndlessCleared", 500);
                Set(state.Account, "EndlessBest", 500);
                port.session = new GameSession(state, content);
                var offer = port.session.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(content, balance));
                panel.RefreshFromPort();
                Assert.That(hint.text, Is.EqualTo("Выбор умения доступен"));
                Assert.That(port.session.ReadPowersBrowser().NextEndlessChoice, Is.Null);

                var result = port.session.Execute(new ChoosePowerCommand("choose-endless", offer.Revision, offer.Options[0]));
                Assert.That(result.Status, Is.EqualTo(CommandStatus.Applied));
                panel.RefreshFromPort();
                Assert.That(hint.text, Is.EqualTo("Новых выборов нет"));
            }, owned: 0);
        }
        [Test] public void CurrentOwnershipAndPermanentUnlocksAreIndependentImmutableRealCatalogProjections()
        {
            var session=new GameSession(State(),content);var before=Encode(session);var data=session.ReadPowersBrowser();
            Assert.That(data.Current.Select(x=>x.Id),Is.EqualTo(new[]{"P001"}));
            Assert.That(data.Library.Select(x=>x.Power.Id),Is.EqualTo(content.Powers.Keys.OrderBy(x=>x).Select(x=>x.Value)));
            Assert.That(data.Library.Where(x=>x.Unlocked).Select(x=>x.Power.Id),
                Is.EquivalentTo(new[]{"P001","P002","P003"}));
            Assert.That(data.Library.Single(x=>x.Power.Id=="P010").Unlocked,Is.False);
            Assert.Throws<NotSupportedException>(()=>((IList<PowerDescriptionData>)data.Current).Clear());
            Assert.Throws<NotSupportedException>(()=>((IList<PowerLibraryEntryData>)data.Library).Clear());
            Assert.That(Encode(session),Is.EqualTo(before));
            var state=session.CaptureAtSafePoint();state.Account.UnlockedPowers.Add(new ContentId("P010"));
            Assert.That(data.Library.Single(x=>x.Power.Id=="P010").Unlocked,Is.False,"Previous snapshot must not observe future mutations.");
            var next=new GameSession(state,content).ReadPowersBrowser();Assert.That(next.Current.Select(x=>x.Id),Is.EqualTo(new[]{"P001"}));
            Assert.That(next.ContextId,Is.Not.EqualTo(data.ContextId));
        }
        [Test] public void CodecAndRunResetKeepAccountUnlocksButClearCurrentPowers()
        {
            var session=new GameSession(State(7,true),content);var codec=new UnityJsonSaveCodec();var data=session.ReadPowersBrowser();
            var loaded=new GameSession(codec.Decode(Encode(session),content,versions),content);var read=loaded.ReadPowersBrowser();
            Assert.That(read.ContextId,Is.EqualTo(data.ContextId));Assert.That(read.Current.Select(x=>x.Id),Is.EqualTo(data.Current.Select(x=>x.Id)));
            Assert.That(loaded.Execute(new StartNewRunCommand("reset",loaded.ReadView().Revision,"new-browser-run",77,DateTime.UtcNow)).Status,Is.EqualTo(CommandStatus.Applied));
            var reset=loaded.ReadPowersBrowser();Assert.That(reset.Current,Is.Empty);Assert.That(reset.Library.All(x=>x.Unlocked),Is.True);
            Assert.That(reset.RunId,Is.EqualTo("new-browser-run"));Assert.That(reset.ContextId,Is.Not.EqualTo(read.ContextId));
        }
        [Test] public void RealMilestoneUnlockChangesPowerDexWithoutGrantingThePower()
        {
            var state=State(0);var location=content.Locations.Values.First();
            var unlock=location.Milestones.First(x=>x.Kind==ProgressMilestoneKind.UnlockPower);
            int stageIndex=(unlock.Point-1)/10;var stage=content.Stages[location.StageIds[stageIndex]];
            state=new GameState(state.Account,new RunState("unlock-run",stage.Id),new CombatState(),versions,state.Random,state.Offline);
            state.Account.DiscoveredStages.Add(stage.Id);
            foreach(var prior in location.StageIds.Take(stageIndex))
            {state.Run.StageRequiredClears[prior]=content.Stages[prior].BaseRequiredEncounters;state.Run.CompletedStages.Add(prior);state.Run.CompletedStageOrder.Add(prior);}
            state.Run.StageRequiredClears[stage.Id]=unlock.Point-stageIndex*10-1;
            var combat=new CatalogEncounterFactory(content,balance,0,1).Prepare(state).Combat;
            foreach(var actor in combat.Actors)if(!actor.IsHero){actor.Hp=GameNumber.Zero;actor.Life=ActorLifeState.Dead;}
            Set(combat,"Active",false);var session=new GameSession(new GameState(state.Account,state.Run,combat,versions,state.Random,state.Offline),content);
            Assert.That(session.ReadPowersBrowser().Library.Single(x=>x.Power.Id==unlock.RewardId.Value).Unlocked,Is.False);
            Assert.That(session.ResolveEncounterClear(new CatalogEncounterRewardPolicy(content,new ProceduralGearGenerator(content,balance))).Applied,Is.True);
            var after=session.ReadPowersBrowser();Assert.That(after.Library.Single(x=>x.Power.Id==unlock.RewardId.Value).Unlocked,Is.True);Assert.That(after.Current,Is.Empty);
        }
        [Test] public void CombatTimeAndRevisionDoNotChangeBrowserIdentityOrGameplayStateOnRead()
        {
            var session=new GameSession(State(),content);var before=session.ReadPowersBrowser();
            var loop=new CatalogGameplayLoop(session,content,balance,new NearestCombatTargetPolicy(),new WeightedPowerOfferPolicy(content,balance),
                new CatalogEncounterRewardPolicy(content,new ProceduralGearGenerator(content,balance)),HeroDownedAttackClockPolicy.AttackImmediatelyOnRevive,0,1,2,3,10000);
            loop.Advance(SimDuration.FromSeconds(.1));long time=session.CombatMicroseconds;
            Assert.That(session.Execute(new SetAutoPushCommand("auto",session.ReadView().Revision,false)).Status,Is.EqualTo(CommandStatus.Applied));
            loop.Advance(SimDuration.FromSeconds(.1));Assert.That(session.CombatMicroseconds,Is.GreaterThan(time));
            var bytes=Encode(session);Assert.That(session.ReadPowersBrowser().ContextId,Is.EqualTo(before.ContextId));Assert.That(Encode(session),Is.EqualTo(bytes));
        }
        sealed class Port:IHeroScreenPort,IPowersBrowserScreenPort,IEquipmentScreenPort,IEquipmentQueueScreenPort,IContextualPowerChoicePort
        {
            public GameSession session;public BalanceCatalog balance;public int commands;
            public HeroScreenData Read(int mode)=>session.ReadHeroScreen(balance,mode);
            public PowersBrowserScreenData ReadPowersBrowser()=>session.ReadPowersBrowser();
            public IReadOnlyList<EquippedItemData> ReadEquipment()=>session.ReadEquipmentScreen(balance);
            public EquipmentQueueData ReadEquipmentQueue()
            {
                var data=session.ReadPendingEquipment(balance);
                return new EquipmentQueueData(data.ContextId,data.Count,data.Candidate==null?null:new EquipmentSwapData(data.Current,data.Candidate,data.SaleExp));
            }
            public CommandResult Buy(PrimaryStatKind stat,long count){commands++;throw new InvalidOperationException("Read-only browser.");}
            public CommandResult AutoPush(bool value){commands++;throw new InvalidOperationException("Read-only browser.");}
            public CommandResult Choose(string id)=>throw new InvalidOperationException("Context required.");
            public CommandResult Choose(string context,string id)
            {commands++;return session.Execute(new ChoosePowerCommand(Guid.NewGuid().ToString(),session.ReadView().Revision,new ContentId(id),context));}
        }
        Port Source(int owned=1,bool all=false)=>new Port{session=new GameSession(State(owned,all),content),balance=balance};
        void WithPanel(Action<PowersBrowserPanelPresenter,Port> action,int owned=7)
        {
            var root=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/PowersBrowser/PowersBrowserPanel.prefab");
            try
            {
                var rect=(RectTransform)root.transform;rect.anchorMin=rect.anchorMax=Vector2.zero;rect.sizeDelta=new Vector2(1206,1100);rect.localScale=Vector3.one;
                var panel=root.GetComponent<PowersBrowserPanelPresenter>();var port=Source(owned,true);panel.BindPort(port);panel.Reflow();action(panel,port);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        [Test] public void LiveRowsUseRealDescriptionsStatusAndSeparateEditableSOWithSafeFallback()
        {
            WithPanel((panel,port)=>
            {
                var choice=AssetDatabase.LoadAssetAtPath<PowerChoiceCatalog>("Assets/Project/Content/Authoring/Presentation/PowerChoiceCatalog.asset");
                var presentation=panel.catalog.cardStyle.presentation;
                Assert.That(presentation,Is.Not.SameAs(choice.presentation));presentation.Validate();
                foreach(var language in new[]{"ru","en"})
                {
                    GameLocalization.SetLanguage(language);panel.SelectTab(1);panel.Refresh();panel.Reflow();
                    Assert.That(panel.VisibleCount,Is.EqualTo(content.Powers.Count));
                    foreach(var row in panel.Rows.Where(x=>x.gameObject.activeSelf))
                    {
                        Assert.That(row.Data.Id,Does.Not.Contain("preview").And.Not.Contain("sample"));Assert.That(row.Data.Power,Is.Not.Null);
                        Assert.That(row.Data.Level,Is.EqualTo(1));Assert.That(row.Data.Tier,Is.EqualTo(presentation.Find(row.Data.Id).style));
                        Assert.That(row.icon.sprite,Is.SameAs(choice.presentation.IconFor(row.Data.Id)));
                        Assert.That(row.icon.sprite,Is.Not.Null.And.Not.SameAs(presentation.fallbackIcon));
                        Assert.That(row.description.text,Does.Contain(GameLocalization.Text("powers.browser.unlocked")));
                        Assert.That(row.description.text,Is.EqualTo(row.Data.Summary));Assert.That(row.Data.Description,Does.Contain(PowerDescriptionText.Format(row.Data.Power)));
                        Assert.That(row.button.enabled,Is.False);Assert.That(row.info.gameObject.activeSelf,Is.True);Assert.That(row.selection.enabled,Is.False);
                    }
                }
                var original=panel.catalog.cardStyle.presentation;var copy=UnityEngine.Object.Instantiate(original);
                try
                {
                    copy.entries=new[]{new PowerPresentationCatalog.Entry{powerId="P001",style=3,displayedLevel=5,icon=choice.shared.Sprite("exp")}};
                    var cards=PowersBrowserData.Project(port.ReadPowersBrowser(),copy);
                    Assert.That(cards.Library.Single(x=>x.Id=="P001").Tier,Is.EqualTo(3));Assert.That(cards.Library.Single(x=>x.Id=="P002").Tier,Is.EqualTo(1));
                    Assert.That(choice.presentation.Project(port.session.ReadPowerDescription("P001")).Tier,Is.EqualTo(1));
                }
                finally{UnityEngine.Object.DestroyImmediate(copy);}
                Assert.That(port.commands,Is.Zero);
            });
        }
        [Test] public void LockedRowsAreVisibleWithoutInventedEffectsAndEmptyCurrentKeepsPermanentScrollbar()
        {
            WithPanel((panel,port)=>
            {
                port.session=new GameSession(State(0),content);panel.RefreshFromPort();panel.Reflow();
                Assert.That(panel.VisibleCount,Is.Zero);Assert.That(panel.empty.gameObject.activeSelf,Is.True);
                Assert.That(panel.scroll.verticalScrollbarVisibility,Is.EqualTo(UnityEngine.UI.ScrollRect.ScrollbarVisibility.Permanent));
                Assert.That(panel.scroll.verticalScrollbar.gameObject.activeSelf,Is.True);
                panel.SelectTab(1);panel.Reflow();
                Assert.That(panel.VisibleCount,Is.EqualTo(content.Powers.Count));Assert.That(panel.Rows.Single(x=>x.Data?.Id=="P010").description.text,Does.Contain(GameLocalization.Text("P010.unlock")));
                Assert.That(panel.Rows.Single(x=>x.Data?.Id=="P010").Data.Power.Effects,Is.Not.Empty);Assert.That(port.commands,Is.Zero);
            },0);
        }
        [Test] public void TicksDoNotRenderOrAllocateRowsAndTabsPoolRowsWithIndependentPositionMemory()
        {
            WithPanel((panel,port)=>
            {
                panel.scroll.verticalNormalizedPosition=.45f;int render=panel.RenderVersion;var rows=panel.Rows.ToArray();
                port.session.Execute(new SetAutoPushCommand("revision",port.session.ReadView().Revision,false));panel.RefreshFromPort();
                Assert.That(panel.RenderVersion,Is.EqualTo(render));Assert.That(panel.Rows,Is.EqualTo(rows));
                Assert.That(panel.scroll.verticalNormalizedPosition,Is.EqualTo(.45f).Within(.01));
                panel.libraryTab.onClick.Invoke();panel.Reflow();panel.scroll.verticalNormalizedPosition=.2f;
                panel.currentTab.onClick.Invoke();panel.Reflow();Assert.That(panel.scroll.verticalNormalizedPosition,Is.EqualTo(.45f).Within(.01));
                panel.libraryTab.onClick.Invoke();panel.Reflow();Assert.That(panel.scroll.verticalNormalizedPosition,Is.EqualTo(.2f).Within(.01));
                Assert.That(panel.Rows.Count,Is.EqualTo(79));Assert.That(rows.All(x=>panel.Rows.Contains(x)),Is.True);
            });
        }
        [Test] public void ChangedMembershipKeepsVisibleStableIdInsteadOfJumpingToStart()
        {
            WithPanel((panel,port)=>
            {
                // Start at P002 so adding P001 inserts a row before the visible anchor.
                var state=State(0,true);state.Run.OwnedPowers.UnionWith(content.Powers.Keys.OrderBy(x=>x).Skip(1).Take(7));
                port.session=new GameSession(state,content);panel.RefreshFromPort();panel.Reflow();panel.scroll.verticalNormalizedPosition=.45f;
                var before=panel.CaptureView();Assert.That(before.currentAnchor,Is.Not.Null);
                state=port.session.CaptureAtSafePoint();state.Run.OwnedPowers.Add(new ContentId("P001"));port.session=new GameSession(state,content);
                panel.RefreshFromPort();panel.Reflow();var after=panel.CaptureView();
                Assert.That(after.currentAnchor,Is.EqualTo(before.currentAnchor));Assert.That(after.currentOffset,Is.EqualTo(before.currentOffset).Within(1));
                Assert.That(panel.ActiveTab,Is.Zero);Assert.That(panel.Data.Current.Count,Is.EqualTo(8));
            });
        }
        [Test] public void LanguageAndViewStateRoundTripRetainTabAnchorAndScroll()
        {
            WithPanel((panel,port)=>
            {
                panel.SelectTab(1);panel.Reflow();panel.scroll.verticalNormalizedPosition=.35f;
                var before=panel.CaptureView();GameLocalization.SetLanguage(GameLocalization.Language=="ru"?"en":"ru");panel.Refresh();panel.Reflow();
                var after=panel.CaptureView();Assert.That(after.libraryAnchor,Is.EqualTo(before.libraryAnchor));Assert.That(after.libraryOffset,Is.EqualTo(before.libraryOffset).Within(1));
                var saved=JsonUtility.FromJson<PowersBrowserViewState>(JsonUtility.ToJson(after));panel.SelectTab(0);panel.Reflow();panel.RestoreView(saved);panel.Reflow();
                var restored=panel.CaptureView();Assert.That(restored.tab,Is.EqualTo(1));Assert.That(restored.libraryAnchor,Is.EqualTo(after.libraryAnchor));
                Assert.That(restored.libraryOffset,Is.EqualTo(after.libraryOffset).Within(1));Assert.That(port.commands,Is.Zero);
            });
        }
        void WithHero(Action<HeroScreenPresenter,Port> action)
        {
            var root=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab");
            try
            {
                root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;root.transform.localScale=Vector3.one;((RectTransform)root.transform).sizeDelta=new Vector2(1206,2622);
                var hero=root.GetComponentInChildren<HeroScreenPresenter>(true);hero.combatFeedback=null;hero.settingsRuntime=null;Call(hero,"Awake");
                var port=Source(1);hero.Bind(port);action(hero,port);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        [Test] public void BottomRouteAndReturnPreserveComparisonOrEquippedBrowseWithoutResolvingQueue()
        {
            WithHero((hero,port)=>
            {
                var state=port.session.CaptureAtSafePoint();state.Run.Inventory.Add(new ItemInstanceState{InstanceId=1,DefinitionId=new ContentId("procedural-head"),
                    Procedural=true,ItemLevel=10,Rarity=ItemRarity.Common,AffixIds=new[]{new ContentId("affix.vitality")},SourceLocationId=content.Stages[content.StartingStageId].LocationId});
                state.Run.PendingEquipment.Add(1);state.Run.NextItemSequence=2;port.session=new GameSession(state,content);
                hero.SelectTab(1);Assert.That(hero.view.equipmentSwap.gameObject.activeSelf,Is.True);var before=Encode(port.session);
                hero.view.tabs[2].onClick.Invoke();Assert.That(hero.SelectedTab,Is.EqualTo(2));Assert.That(hero.view.powersBrowser.gameObject.activeSelf,Is.True);
                Assert.That(hero.view.dialog.activeSelf,Is.False);hero.view.powersBrowser.close.onClick.Invoke();Assert.That(hero.view.equipmentSwap.gameObject.activeSelf,Is.True);
                hero.ShowEquippedItems();hero.OpenPowersBrowser();hero.ClosePowersBrowser();Assert.That(hero.view.equipment.gameObject.activeSelf,Is.True);
                Assert.That(hero.view.equipmentSwap.gameObject.activeSelf,Is.False);Assert.That(Encode(port.session),Is.EqualTo(before));Assert.That(port.commands,Is.Zero);
                Assert.That(hero.ShowPowersBrowserPreview(new PowersBrowserData(Array.Empty<PowerChoiceCardData>(),Array.Empty<PowerChoiceCardData>())),Is.False);
            });
        }
        [Test] public void RequiredChoiceBlocksBrowserThenNewPowerAppearsAfterConfirmation()
        {
            WithHero((hero,port)=>
            {
                hero.OpenPowersBrowser();var panel=hero.view.powersBrowser;panel.SelectTab(1);panel.Reflow();
                var state=port.session.CaptureAtSafePoint();var mark=new ContentId("location-01.normal-choice");
                state.Run.TriggeredMilestones.Add(mark);state.Run.PendingPowerChoiceMilestones.Add(mark);state.Run.PendingPowerOffer.Add(new ContentId("P002"));
                Set(state.Run,"ActivePowerOfferMilestoneId",mark);port.session=new GameSession(state,content);Call(hero,"Refresh");
                hero.view.tabs[2].onClick.Invoke();Assert.That(panel.gameObject.activeSelf,Is.False);Assert.That(hero.view.powerChoice.gameObject.activeSelf,Is.True);
                hero.view.powerChoice.cards[0].button.onClick.Invoke();Assert.That(port.session.ReadPowersBrowser().Current.Count,Is.EqualTo(1));
                hero.view.powerChoice.confirm.onClick.Invoke();
                Assert.That(panel.gameObject.activeSelf,Is.True);Assert.That(panel.ActiveTab,Is.EqualTo(1));
                Assert.That(panel.Data.Current.Select(x=>x.Id),Is.EqualTo(new[]{"P001","P002"}));Assert.That(port.commands,Is.EqualTo(1));
            });
        }
        [Test] public void ReloadRestoresBrowserContextAndRunResetInvalidatesOldView()
        {
            WithHero((hero,port)=>
            {
                hero.OpenPowersBrowser();hero.view.powersBrowser.SelectTab(1);hero.view.powersBrowser.Reflow();hero.view.powersBrowser.scroll.verticalNormalizedPosition=.4f;
                var saved=JsonUtility.FromJson<GameplayViewState>(JsonUtility.ToJson(hero.CaptureView()));
                var codec=new UnityJsonSaveCodec();port.session=new GameSession(codec.Decode(Encode(port.session),content,versions),content);
                hero.Bind(port);hero.RestoreView(saved);hero.view.powersBrowser.Reflow();
                Assert.That(hero.SelectedTab,Is.EqualTo(2));Assert.That(hero.view.powersBrowser.ActiveTab,Is.EqualTo(1));
                Assert.That(hero.view.powersBrowser.CaptureView().libraryAnchor,Is.EqualTo(saved.powers.libraryAnchor));
                port.session.Execute(new StartNewRunCommand("reset",port.session.ReadView().Revision,"reset-browser",77,DateTime.UtcNow));Call(hero,"Refresh");
                Assert.That(hero.view.powersBrowser.Data.Current,Is.Empty);Assert.That(hero.view.powersBrowser.ActiveTab,Is.Zero);
                hero.RestoreView(saved);Assert.That(hero.view.powersBrowser.ActiveTab,Is.Zero);Assert.That(port.commands,Is.Zero);
            });
        }
        [TestCase(1206,1180,"ru")][TestCase(1206,940,"en")][TestCase(680,825,"ru")][TestCase(680,825,"en")]
        public void RealLibraryGeometryKeepsPermanentScrollbarAndLastRowReachable(int width,int height,string language)
        {
            WithPanel((panel,port)=>
            {
                ((RectTransform)panel.transform).sizeDelta=new Vector2(width,height);GameLocalization.SetLanguage(language);panel.SelectTab(1);panel.Reflow();
                Assert.That(panel.scroll.viewport.rect.height,Is.GreaterThan(100));
                Assert.That(((RectTransform)panel.scroll.verticalScrollbar.transform).rect.width,Is.EqualTo(48));
                Assert.That(panel.scroll.verticalScrollbar.gameObject.activeSelf,Is.True);panel.scroll.verticalNormalizedPosition=0;
                var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(panel.scroll.viewport,panel.Rows[panel.Rows.Count-1].transform);
                Assert.That(bounds.min.y,Is.EqualTo(panel.scroll.viewport.rect.yMin).Within(1));Assert.That(port.commands,Is.Zero);
            });
        }
    }
}
