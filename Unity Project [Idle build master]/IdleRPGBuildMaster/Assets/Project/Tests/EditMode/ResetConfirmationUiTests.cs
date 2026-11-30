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
namespace IBM.Tests.EditMode
{
    public sealed partial class ResetConfirmationTests
    {
        sealed class Store:ISaveStore
        {
            public readonly List<byte[]> Saved=new List<byte[]>();public bool Fail;
            public IReadOnlyList<byte[]> ReadCandidatesNewestFirst()=>Saved.AsEnumerable().Reverse().ToArray();
            public void Commit(byte[] bytes){if(Fail)throw new System.IO.IOException("isolated reset storage failure");Saved.Add((byte[])bytes.Clone());}
        }
        static void Field(object target,string name,object value)=>target.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(target,value);
        static void Invoke(object target,string name)=>target.GetType().GetMethod(name,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(target,null);
        void WithFlow(Action<HeroScreenPresenter,GameRoot,Store> test,int gearCount=6,int retention=40,int capacity=2)
        {
            string language=GameLocalization.Language,preference=PlayerPrefs.GetString(GameLocalization.PreferenceKey,"");bool had=PlayerPrefs.HasKey(GameLocalization.PreferenceKey);
            var root=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab"));var gameObject=new GameObject("IsolatedResetRoot");gameObject.SetActive(false);
            try
            {
                var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;root.transform.localScale=Vector3.one;((RectTransform)root.transform).sizeDelta=new Vector2(1206,2622);
                var game=gameObject.AddComponent<GameRoot>();Set(game,"Session",new GameSession(State(gearCount,retention,capacity),content));Set(game,"Content",content);Set(game,"Balance",balance);
                var store=new Store();Field(game,"_saves",new SaveCoordinator(new UnityJsonSaveCodec(),store,content,versions));game.ConfigureGameplay(new WeightedPowerOfferPolicy(content,balance));
                var hero=root.GetComponentInChildren<HeroScreenPresenter>(true);hero.combatFeedback=null;hero.settingsRuntime=null;
                var world=new GameObject("IsolatedCombatVisuals");world.transform.SetParent(root.transform,false);hero.worldRoot=world.transform;
                // The production scene supplies its camera externally to UiRoot; isolated prefab tests must do the same.
                var cameraObject=new GameObject("IsolatedResetCamera");cameraObject.transform.SetParent(root.transform,false);
                hero.worldCamera=cameraObject.AddComponent<Camera>();hero.worldCamera.orthographic=true;canvas.worldCamera=hero.worldCamera;
                Invoke(hero,"Awake");Invoke(hero.view.reset,"Awake");
                var port=(IHeroScreenPort)Activator.CreateInstance(typeof(IHeroScreenPort).Assembly.GetType("IBM.Presentation.UI.HeroScreenPort"),new object[]{game});hero.Bind(port);
                test(hero,game,store);
            }
            finally
            {
                var flow=root.GetComponentInChildren<ResetPreparationPresenter>(true);if(flow!=null)Invoke(flow,"OnDisable");
                UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(gameObject);GameLocalization.SetLanguage(language);
                if(had)PlayerPrefs.SetString(GameLocalization.PreferenceKey,preference);else PlayerPrefs.DeleteKey(GameLocalization.PreferenceKey);PlayerPrefs.Save();
            }
        }
        static ResetPreparationPresenter Open(HeroScreenPresenter hero)
        {hero.SelectTab(3);hero.view.reset.prepare.onClick.Invoke();Invoke(hero.view.resetFlow,"OnEnable");return hero.view.resetFlow;}
        sealed class WinterResetPort : IResetPreparationScreenPort, IResetRunOptionsPort, ISeasonContentPort
        {
            readonly ProductionCatalogBinding binding;
            public GameSession Session { get; }
            public int Commits { get; private set; }
            public DateTime? ConfirmedSeasonUtc { get; set; } = new DateTime(2026,12,10,0,0,0,DateTimeKind.Utc);

            public WinterResetPort()
            {
                var fixture = new CE12Fixture();
                binding = new ProductionCatalogBinding(fixture.Asset,
                    AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>(CE12PublicationTests.BalancePath),
                    fixture.Binding.ResetTuning,Resources.Load<SkinCatalogAsset>("SkinCatalog"),
                    Resources.Load<SeasonCatalogAsset>("SeasonCatalog"));
                var state=fixture.State();
                CE12Fixture.Set(state.Account,"ResetUnlocked",true);
                CE12Fixture.Set(state.Account,"CompletedRunCount",1L);
                Session=binding.CreateSession(state,confirmedUtc:()=>ConfirmedSeasonUtc);
            }

            public ResetPreparationData ReadResetPreparation()=>Session.ReadResetPreparation(binding.Balance);
            public ResetResultData ReadResetResult()=>Session.ReadResetResult(binding.Balance);
            public IReadOnlyList<RunOptionView> ReadRunOptions()=>Session.ReadRunOptions();
            public IReadOnlyList<SeasonContentView> ReadSeasonContent()=>Session.ReadSeasonContent();
            public CommandResult ConfirmReset(string run,string context,IReadOnlyList<string> powers)=>
                ConfirmReset(run,context,powers,RunRulesetDefinition.StandardId,"1");
            public CommandResult ConfirmReset(string run,string context,IReadOnlyList<string> powers,string rulesetId,string revision)=>
                Session.ExecutePersisted(new ConfirmResetCommand("test-winter-reset",Session.ReadView().Revision,run,context,
                    powers.Select(id=>new ContentId(id)).ToArray(),"winter-ui-next",17,
                    ConfirmedSeasonUtc??new DateTime(2026,12,10,0,0,0,DateTimeKind.Utc),rulesetId,revision),
                    _=>Commits++,binding.Balance);
            public CommandResult CloseResetResult(string receipt)=>throw new NotSupportedException();
            public void SetResetConfirmationPaused(bool paused){}
        }

        [Test]
        public void WinterCheckboxShowsOnlyWhenAvailableAndExpiryDoesNotConfirmOrdinaryReset()
        {
            WithFlow((hero,game,store)=>
            {
                var port=new WinterResetPort { ConfirmedSeasonUtc=null };
                var flow=hero.view.resetFlow;
                flow.BindPort(port);
                Assert.That(flow.OpenPreparation(),Is.True);
                Assert.That(flow.eventToggle.gameObject.activeSelf,Is.False);
                port.ConfirmedSeasonUtc=new DateTime(2026,12,10,0,0,0,DateTimeKind.Utc);
                flow.RefreshFromPort();
                Assert.That(flow.eventToggle.gameObject.activeSelf,Is.True);
                Assert.That(flow.eventToggle.isOn,Is.False);
                flow.eventToggle.isOn=true;
                Assert.That(flow.NextRulesetId,Is.EqualTo("run.event.winter.2026"));
                Assert.That(flow.actionEvent.sprite,Is.Not.Null);
                flow.Reflow();
                Assert.That(flow.actionCurrency.rectTransform.anchoredPosition.x,
                    Is.GreaterThan(flow.actionText.rectTransform.anchoredPosition.x+flow.actionText.rectTransform.rect.width));
                Assert.That(flow.actionEvent.rectTransform.anchoredPosition.x,
                    Is.GreaterThan(flow.actionCurrency.rectTransform.anchoredPosition.x+flow.actionCurrency.rectTransform.rect.width));
                flow.eventToggle.isOn=false;
                Assert.That(flow.NextRulesetId,Is.EqualTo(RunRulesetDefinition.StandardId));
                Assert.That(flow.actionEvent.gameObject.activeSelf,Is.False);
                flow.eventToggle.isOn=true;
                port.ConfirmedSeasonUtc=new DateTime(2027,1,11,0,0,0,DateTimeKind.Utc);
                flow.Advance();
                Assert.That(port.Commits,Is.Zero);
                Assert.That(flow.eventToggle.gameObject.activeSelf,Is.False);
                Assert.That(flow.NextRulesetId,Is.EqualTo(RunRulesetDefinition.StandardId));
            });
        }

        [Test]
        public void EventButtonOpensPreparedWinterResetAndOnlyConfirmationStartsTheRun()
        {
            WithFlow((hero,game,store)=>
            {
                var port=new WinterResetPort();
                var flow=hero.view.resetFlow;
                flow.BindPort(port);
                var presenter=hero.gameObject.AddComponent<SeasonEventPresenter>();
                typeof(SeasonEventPresenter).GetMethod("Initialize",BindingFlags.NonPublic|BindingFlags.Instance)
                    .Invoke(presenter,new object[]{hero,port});
                Invoke(presenter,"OpenDefault");
                var window=hero.GetComponentInParent<SafeAreaRoot>().GetComponentInChildren<SeasonEventWindow>(true);
                Assert.That(window.gameObject.activeSelf,Is.True);
                Assert.That(window.startButton.interactable,Is.True);
                window.startButton.onClick.Invoke();
                Assert.That(window.gameObject.activeSelf,Is.False);
                Assert.That(flow.gameObject.activeSelf,Is.True);
                Assert.That(flow.eventToggle.isOn,Is.True);
                Assert.That(port.Commits,Is.Zero);
                flow.Advance();
                Assert.That(port.Commits,Is.EqualTo(1));
                Assert.That(port.Session.ReadSeasonContent().Single().CurrentRun,Is.True);
                Assert.That(flow.eventToggle.gameObject.activeSelf,Is.False);
                Assert.That(flow.actionEvent.gameObject.activeSelf,Is.False);
            });
        }

        [Test] public void RealPortPreparationSelectionAndR02DoNotMutateGameOrRng()
        {
            WithFlow((hero,game,store)=>{
                var bytes=Encode(game.Session);var flow=Open(hero);flow.Reflow();flow.scroll.verticalNormalizedPosition=.4f;
                Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Preparation));Assert.That(game.ResetConfirmationPaused,Is.False);
                Assert.That(AssetDatabase.GetAssetPath(flow.back.image.sprite),
                    Is.EqualTo("Assets/Project/Art/UI/Settings/Owner/settings_close_red_base.png"));
                flow.Rows[0].toggle.onClick.Invoke();Assert.That(flow.Rows[0].checkmark.gameObject.activeSelf,Is.True);
                Assert.That(flow.Selected.Count,Is.EqualTo(1));
                flow.help.onClick.Invoke();var popup=InformationPopup.Ensure(hero.view,hero.catalog);
                Assert.That(popup.Data.Title,Is.EqualTo(GameLocalization.Text("reset.flow.prepare.title")));
                Assert.That(popup.Data.Description,Is.EqualTo(GameLocalization.Text("r06.info")));
                Assert.That(popup.Data.Parameters.Any(p=>p.Value==flow.Data.PendingDiscarded.ToString()),Is.True);
                popup.Close();Assert.That(flow.Selected.Count,Is.EqualTo(1));Assert.That(flow.scroll.verticalNormalizedPosition,Is.EqualTo(.4f).Within(.01));
                flow.Rows[1].info.onClick.Invoke();Assert.That(hero.view.dialogBody.text,Is.EqualTo(PowerDescriptionText.Format(flow.Data.Powers[1])));
                hero.view.dialogClose.onClick.Invoke();Assert.That(flow.InfoId,Is.Null);
                Assert.That(Encode(game.Session),Is.EqualTo(bytes));Assert.That(store.Saved,Is.Empty);
                flow.back.onClick.Invoke();Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Closed));Assert.That(hero.view.reset.gameObject.activeSelf,Is.True);
            });
        }
        [Test] public void ZeroCapacityOffersInformationAndDirectResetWithoutFreeSelection()
        {
            WithFlow((hero,game,store)=>{
                var flow=Open(hero);Assert.That(flow.selectionHint.text,Is.EqualTo(GameLocalization.Text("r06.zero.capacity")));
                Assert.That(flow.Rows.All(x=>!x.toggle.interactable&&x.info.interactable),Is.True);flow.Select("P001");Assert.That(flow.Selected,Is.Empty);
                flow.action.onClick.Invoke();Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Result));Assert.That(game.ResetConfirmationPaused,Is.False);
                Assert.That(store.Saved.Count,Is.EqualTo(1));Assert.That(game.Session.CaptureAtSafePoint().Run.OwnedPowers,Is.Empty);
            },capacity:0);
        }
        [Test] public void PreparationKeepsCombatNavigationAndCommandsRunningWithoutChangingTimescale()
        {
            WithFlow((hero,game,store)=>{
                float scale=Time.timeScale;var flow=Open(hero);Field(game,"_pendingMicroseconds",100000L);Invoke(game,"Update");Invoke(hero,"Refresh");long time=game.Session.CombatMicroseconds;
                Field(game,"_pendingMicroseconds",100000L);Invoke(game,"Update");Assert.That(game.Session.CombatMicroseconds,Is.GreaterThan(time));
                Assert.That(flow.BlocksInput,Is.False);Assert.That(game.ResetConfirmationPaused,Is.False);Assert.That(flow.blocker==null||!flow.blocker.activeSelf,Is.True);
                Assert.That(game.Execute(new SetAutoPushCommand("allowed",game.Session.ReadView().Revision,false)).Status,Is.EqualTo(CommandStatus.Applied));
                hero.SelectTab(0);Assert.That(hero.SelectedTab,Is.Zero);Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Preparation));
                Assert.That(Time.timeScale,Is.EqualTo(scale));Assert.That(game.Session.CaptureAtSafePoint().Account.CompletedRunCount,Is.Zero);
                Assert.That(game.Execute(new StartNewRunCommand("old-route",game.Session.ReadView().Revision,"illegal-reset",1,DateTime.UtcNow)).Reason,Is.EqualTo("ResetPreparationRequired"));
            });
        }
        [Test] public void EquipmentTabReturnPreservesSelectionScrollAndRefreshesEquipmentRewardAndChance()
        {
            WithFlow((hero,game,store)=>{
                var state=game.Session.CaptureAtSafePoint();ulong candidate=state.Run.NextItemSequence++;
                state.Run.Inventory.Add(new ItemInstanceState{InstanceId=candidate,DefinitionId=new ContentId("procedural-head"),ItemLevel=50,Procedural=true,Rarity=ItemRarity.Common,AffixIds=new[]{new ContentId("affix.vitality")},SourceLocationId=new ContentId("location-01")});
                state.Run.PendingEquipment.Add(candidate);Set(game,"Session",new GameSession(state,content));
                var flow=Open(hero);flow.Select("P001");flow.Reflow();flow.scroll.verticalNormalizedPosition=.35f;
                Assert.That(flow.transform.Find("Card/Scroll/Viewport/Content/ChangeEquipment"),Is.Null);
                hero.view.tabs[1].onClick.Invoke();Assert.That(hero.view.equipmentSwap.gameObject.activeSelf,Is.True);
                var port=(IEquipmentDecisionPort)Activator.CreateInstance(typeof(IHeroScreenPort).Assembly.GetType("IBM.Presentation.UI.HeroScreenPort"),new object[]{game});
                var queue=port.ReadEquipmentQueue();Assert.That(port.DecideEquipment(queue.ContextId,candidate,false).Status,Is.EqualTo(CommandStatus.Applied));
                state=game.Session.CaptureAtSafePoint();state.Account.ResetUpgrades[new ContentId("equipment")]=1;Set(state.Run,"HighestResetDepth",100);Set(game,"Session",new GameSession(state,content));
                hero.view.tabs[3].onClick.Invoke();flow.Reflow();Assert.That(flow.gameObject.activeSelf,Is.True);Assert.That(flow.Selected,Is.EquivalentTo(new[]{"P001"}));
                Assert.That(flow.Data.Equipment.Single(x=>x.Slot=="Head").InstanceId,Is.EqualTo(candidate));Assert.That(flow.Data.Retention,Is.EqualTo(.02).Within(1e-12));
                Assert.That(flow.actionText.text,Does.Contain(UiNumber.Format(flow.Data.Reward)));Assert.That(flow.scroll.verticalNormalizedPosition,Is.EqualTo(.35f).Within(.01));
                hero.view.tabs[1].onClick.Invoke();Assert.That(hero.view.equipment.gameObject.activeSelf,Is.True);hero.view.tabs[3].onClick.Invoke();Assert.That(flow.Selected.Count,Is.EqualTo(1));
                Assert.That(game.ResetConfirmationPaused,Is.False);
            });
        }
        [Test] public void SingleClickPersistsOnceRefreshesPanelsAndRepeatedClickNeverRerollsResult()
        {
            WithFlow((hero,game,store)=>{
                var flow=Open(hero);flow.Select("P001");flow.action.onClick.Invoke();
                Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Result));Assert.That(game.ResetConfirmationPaused,Is.False);Assert.That(store.Saved.Count,Is.EqualTo(1));
                Assert.That(game.Session.CaptureAtSafePoint().Account.CompletedRunCount,Is.EqualTo(1));Assert.That(game.Session.CaptureAtSafePoint().Account.ResetPoints,Is.EqualTo(GameNumber.FromInt64(17)));
                Assert.That(game.Session.ReadEquipmentScreen(balance).Count,Is.EqualTo(4));Assert.That(hero.PendingEquipmentCount,Is.Zero);
                Assert.That(hero.view.powersBrowser.Data.Current.Select(x=>x.Id),Is.EqualTo(new[]{"P001"}));
                R10Fixture.TickSave(game,0);R10Fixture.TickSave(game,5);
                var loaded=new GameSession(new UnityJsonSaveCodec().Decode(store.Saved[0],content,versions),content);Assert.That(loaded.ReadResetResult(balance).Kept.Count,Is.EqualTo(4));
                flow.action.onClick.Invoke(); // Continue acknowledges the saved result.
                var bytes=Encode(game.Session);flow.action.onClick.Invoke();Assert.That(Encode(game.Session),Is.EqualTo(bytes));
                Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Closed));Assert.That(hero.SelectedTab,Is.Zero);Assert.That(store.Saved.Count,Is.EqualTo(1));
                Assert.That(game.Session.ReadResetResult(balance),Is.Null);
                var upgrades=(IResetScreenPort)Activator.CreateInstance(typeof(IHeroScreenPort).Assembly.GetType("IBM.Presentation.UI.HeroScreenPort"),new object[]{game});
                Assert.That(upgrades.PurchaseResetUpgrade(game.Session.CaptureAtSafePoint().Run.RunId,"exp",1,0).Status,Is.EqualTo(CommandStatus.Applied));
                Assert.That(game.Session.ReadHeroScreen(balance,1).ExpMultiplier,Is.EqualTo(GameNumber.FromInt64(2)));Assert.That(game.Session.CaptureAtSafePoint().Account.ResetPoints,Is.EqualTo(GameNumber.FromInt64(7)));
            });
        }
        [Test] public void LegacyConfirmationViewRestoresAsFreshPreparationWithoutPause()
        {
            WithFlow((hero,game,store)=>{
                var flow=Open(hero);flow.Select("P002");var view=JsonUtility.FromJson<GameplayViewState>(JsonUtility.ToJson(hero.CaptureView()));view.resetFlow.phase=(int)ResetFlowPhase.Confirmation;
                var port=(IHeroScreenPort)Activator.CreateInstance(typeof(IHeroScreenPort).Assembly.GetType("IBM.Presentation.UI.HeroScreenPort"),new object[]{game});
                Set(game,"Session",new GameSession(new UnityJsonSaveCodec().Decode(Encode(game.Session),content,versions),content));hero.Bind(port);hero.RestoreView(view);
                Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Preparation));Assert.That(flow.Selected,Is.EquivalentTo(new[]{"P002"}));Assert.That(game.ResetConfirmationPaused,Is.False);Assert.That(store.Saved,Is.Empty);
            });
        }
        [Test] public void LaterZeroRewardResetRemainsExplicitAndDoesNotAddPoints()
        {
            WithFlow((hero,game,store)=>{
                var flow=Open(hero);flow.action.onClick.Invoke();flow.back.onClick.Invoke();var before=game.Session.CaptureAtSafePoint().Account.ResetPoints;flow=Open(hero);
                Assert.That(flow.summary.text,Does.Contain(GameLocalization.Text("r06.zero.reward")));Assert.That(flow.actionText.text,Does.Contain("+0"));
                flow.action.onClick.Invoke();Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Result));Assert.That(game.ResetConfirmationPaused,Is.False);
                Assert.That(game.Session.CaptureAtSafePoint().Account.ResetPoints,Is.EqualTo(before));Assert.That(game.Session.CaptureAtSafePoint().Account.CompletedRunCount,Is.EqualTo(2));
            });
        }
        [Test] public void OutstandingChoiceAllowsResetWithoutGrantingTheUnchosenPower()
        {
            WithFlow((hero,game,store)=>{
                var flow=Open(hero);flow.Select("P001");var state=game.Session.CaptureAtSafePoint();var milestone=new ContentId("location-01.starter-choice");
                state.Run.TriggeredMilestones.Add(milestone);state.Run.PendingPowerChoiceMilestones.Add(milestone);state.Run.PendingPowerOffer.Add(new ContentId("P003"));Set(state.Run,"ActivePowerOfferMilestoneId",milestone);
                Set(game,"Session",new GameSession(state,content));flow.action.onClick.Invoke();Invoke(hero,"Refresh");
                Assert.That(store.Saved,Is.Not.Empty);Assert.That(game.ResetConfirmationPaused,Is.False);
                Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Result));
                Assert.That(game.Session.CaptureAtSafePoint().Run.OwnedPowers,Does.Contain(new ContentId("P001")));
                Assert.That(game.Session.CaptureAtSafePoint().Run.OwnedPowers,Has.No.Member(new ContentId("P003")));
                Assert.That(game.Session.CaptureAtSafePoint().Run.PendingPowerOffer,Is.Empty);
            });
        }
        [Test] public void PeriodicWriteFailureDoesNotRerollResetResult()
        {
            WithFlow((hero,game,store)=>{
                var flow=Open(hero);
                flow.action.onClick.Invoke();
                var result=Encode(game.Session);
                Assert.That(store.Saved.Count,Is.EqualTo(1));
                double now=Time.realtimeSinceStartupAsDouble;
                store.Fail=true;R10Fixture.TickSave(game,now+6);
                Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Result));
                Assert.That(store.Saved.Count,Is.EqualTo(1));
                store.Fail=false;R10Fixture.TickSave(game,now+12);
                Assert.That(store.Saved.Count,Is.EqualTo(2));
                CollectionAssert.AreEqual(result,store.Saved[0]);
                CollectionAssert.AreEqual(result,store.Saved[1]);
            });
        }
        [Test] public void StalePointerRejectsChangedRewardAndKeepsLanguageSelection()
        {
            WithFlow((hero,game,store)=>{
                var flow=Open(hero);flow.Select("P001");GameLocalization.SetLanguage("en");flow.Render();flow.action.GetComponent<ResetPurchaseGuard>().OnPointerDown(null);
                var state=game.Session.CaptureAtSafePoint();Set(state.Run,"HighestResetDepth",100);Set(game,"Session",new GameSession(state,content));Invoke(hero,"Refresh");
                flow.action.onClick.Invoke();Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Preparation));Assert.That(store.Saved,Is.Empty);Assert.That(game.ResetConfirmationPaused,Is.False);
                Assert.That(flow.Selected,Is.EquivalentTo(new[]{"P001"}));
                flow.action.onClick.Invoke();Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Result));
            });
        }
        [Test] public void FreshValidationRejectsUnrenderedChangesAndInvalidSelectionIsNeverReplaced()
        {
            WithFlow((hero,game,store)=>{
                var flow=Open(hero);flow.Select("P001");flow.Select("P002");var state=game.Session.CaptureAtSafePoint();state.Account.ResetUpgrades[new ContentId("powers")]=1;Set(game,"Session",new GameSession(state,content));
                flow.action.onClick.Invoke();Assert.That(store.Saved,Is.Empty);Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Preparation));Assert.That(flow.Selected,Is.Empty);
                Assert.That(flow.error.text,Is.EqualTo(GameLocalization.Text("reset.flow.stale")));Assert.That(flow.powersHeading.text,Is.EqualTo(string.Format(GameLocalization.Text("r06.transfer"),0,1)));
                state=game.Session.CaptureAtSafePoint();Set(state.Account,"ResetUnlocked",false);Set(game,"Session",new GameSession(state,content));flow.Advance();
                Assert.That(flow.action.interactable,Is.False);Assert.That(store.Saved,Is.Empty);
            });
        }
        [TestCase(0,"0%")][TestCase(1,"2%")][TestCase(40,"80%")]
        public void EquippedChancesAndGuaranteedRewardsAreAccurateAndReadOnly(int retention,string chance)
        {
            WithFlow((hero,game,store)=>{
                var before=Encode(game.Session);var flow=Open(hero);Assert.That(flow.equipmentSlots.Length,Is.EqualTo(6));
                Assert.That(flow.equipmentSlots.All(s=>s.icon.sprite!=null&&s.chance.text==string.Format(GameLocalization.Text("r06.chance"),chance)),Is.True);
                Assert.That(flow.unlockRewardRoot.gameObject.activeSelf,Is.True);Assert.That(flow.unlockReward.text,Does.Contain(GameLocalization.Text("P004")));
                Assert.That(flow.summary.text,Does.Contain(UiNumber.Format(flow.Data.Reward)));Assert.That(Encode(game.Session),Is.EqualTo(before));Assert.That(store.Saved,Is.Empty);
                flow.action.onClick.Invoke();Assert.That(flow.Result.Receipt.IronConstitutionUnlocked,Is.True);flow.back.onClick.Invoke();flow=Open(hero);Assert.That(flow.unlockRewardRoot.gameObject.activeSelf,Is.False);
            },retention:retention);
        }
        [Test] public void EmptySlotsNeverPromiseRetentionAndInformationTracksCurrentReward()
        {
            WithFlow((hero,game,store)=>{
                var flow=Open(hero);Assert.That(flow.equipmentSlots.All(s=>s.chance.text==GameLocalization.Text("equipment.empty")),Is.True);
                flow.help.onClick.Invoke();var popup=InformationPopup.Ensure(hero.view,hero.catalog);var old=popup.Data.Parameters[0].Value;
                var state=game.Session.CaptureAtSafePoint();Set(state.Run,"HighestResetDepth",100);Set(game,"Session",new GameSession(state,content));Invoke(hero,"Refresh");popup.RefreshContent();
                Assert.That(popup.Data.Parameters[0].Value,Is.Not.EqualTo(old));Assert.That(store.Saved,Is.Empty);
            },gearCount:0);
        }
        [TestCase(1206,2622,"ru",false)][TestCase(1206,2622,"en",true)]
        [TestCase(1080,1920,"ru",true)][TestCase(1080,1920,"en",false)]
        public void CompactPreparationFitsSafeAreaAndScrollKeepsActionsAndWarningVisible(int width,int height,string language,bool inset)
        {
            WithFlow((hero,game,store)=>{
                GameLocalization.SetLanguage(language);var canvas=hero.GetComponentInParent<Canvas>();((RectTransform)canvas.transform).sizeDelta=new Vector2(1206,height*1206f/width);
                if(inset)LowerWindowLayout.Bounds((RectTransform)hero.view.transform.parent,.02f,.04f,.98f,.96f);
                LowerWindowLayout.Apply(hero.view);var flow=Open(hero);Canvas.ForceUpdateCanvases();flow.Render();flow.Reflow();
                Assert.That(flow.scroll.viewport.rect.height,Is.GreaterThan(40));Assert.That(((RectTransform)flow.scroll.verticalScrollbar.transform).rect.width,Is.EqualTo(48));
                Assert.That(flow.footer.parent,Is.Not.SameAs(flow.scroll.content));Assert.That(flow.consequences.transform.parent,Is.EqualTo(flow.footer));
                Assert.That(flow.scroll.content.rect.height,Is.GreaterThan(flow.scroll.viewport.rect.height));
                foreach(var text in new[]{flow.title,flow.summary,flow.selectionHint,flow.consequences,flow.actionText,flow.unlockReward}.Concat(flow.equipmentSlots.SelectMany(s=>new[]{s.name,s.chance})).Concat(flow.Rows.Select(r=>r.title)))
                {text.ForceMeshUpdate(true,true);Assert.That(text.isTextOverflowing,Is.False,text.name+" "+language);}
                flow.scroll.verticalNormalizedPosition=0;var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(flow.scroll.viewport,flow.scroll.content);
                Assert.That(bounds.min.y,Is.EqualTo(flow.scroll.viewport.rect.yMin).Within(1));
                Assert.That(flow.action.image.sprite,Is.EqualTo(flow.primaryButtonSprite));Assert.That(flow.action.image.color.b,Is.GreaterThan(flow.action.image.color.r));
                Assert.That(flow.actionCurrency.sprite,Is.EqualTo(flow.catalog.points));Assert.That(store.Saved,Is.Empty);
            });
        }
        [TestCase("ru")][TestCase("en")]
        public void PreparationUsesConsistentTextScaleSquareChecksAndCenteredWrappingPowerRows(string language)
        {
            WithFlow((hero,game,store)=>{
                GameLocalization.SetLanguage(language);var flow=Open(hero);flow.Reflow();
                Assert.That(flow.summary.fontSize,Is.InRange(40,44));
                Assert.That(flow.powersHeading.fontSize,Is.InRange(40,44));
                Assert.That(flow.selectionHint.fontSize,Is.InRange(34,38));
                Assert.That(flow.consequences.fontSize,Is.InRange(34,38));
                Assert.That(flow.actionText.fontSizeMin,Is.GreaterThanOrEqualTo(40));
                Assert.That(flow.help.image.color.b,Is.GreaterThan(flow.help.image.color.r+.3f));
                Assert.That(flow.helpText.color,Is.EqualTo(Color.white));Assert.That(flow.helpText.fontSize,Is.GreaterThanOrEqualTo(60));
                Assert.That(((RectTransform)flow.help.transform).rect.size,Is.EqualTo(new Vector2(96,96)));
                var row=flow.Rows[0];Assert.That(row.title.fontSize,Is.InRange(40,44));
                foreach(var r in flow.Rows)
                {
                    Assert.That(r.selectionBox.rectTransform.rect.size,Is.EqualTo(new Vector2(96,96)));
                    Assert.That(((RectTransform)r.info.transform).rect.size,Is.EqualTo(new Vector2(96,96)));
                    Assert.That(r.info.image.color.b,Is.GreaterThan(r.info.image.color.r+.3f));
                    var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(r.transform,r.title.transform);
                    Assert.That(bounds.center.y,Is.EqualTo(((RectTransform)r.transform).rect.center.y).Within(.1));
                    var click=RectTransformUtility.CalculateRelativeRectTransformBounds(r.transform,r.toggle.transform);
                    var info=RectTransformUtility.CalculateRelativeRectTransformBounds(r.transform,r.info.transform);
                    Assert.That(click.max.x,Is.LessThan(info.min.x));
                }
                row.toggle.onClick.Invoke();Assert.That(row.checkmark.gameObject.activeSelf,Is.True);
                row.toggle.onClick.Invoke();Assert.That(row.checkmark.gameObject.activeSelf,Is.False);
                row.title.text=string.Join(" ",Enumerable.Repeat(language=="ru"?"Очень длинное название силы":"A very long Power name",8));
                float width=((RectTransform)row.transform).rect.width;
                row.GetComponent<UnityEngine.UI.LayoutElement>().preferredHeight=row.Arrange(width);
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(flow.scroll.content);row.title.ForceMeshUpdate(true,true);
                Assert.That(row.title.isTextOverflowing,Is.False);Assert.That(((RectTransform)row.transform).rect.height,Is.GreaterThan(136));
                Assert.That(store.Saved,Is.Empty);Assert.That(game.ResetConfirmationPaused,Is.False);
            });
        }
        [TestCase(680,"ru")][TestCase(1128,"ru")][TestCase(680,"en")][TestCase(1128,"en")]
        public void EquipmentUsesSixReadableRowsWithSeparateChanceColumnAndScrollableLastSlot(int width,string language)
        {
            WithFlow((hero,game,store)=>{
                GameLocalization.SetLanguage(language);var before=Encode(game.Session);var flow=Open(hero);
                flow.card.anchorMin=flow.card.anchorMax=Vector2.zero;flow.card.sizeDelta=new Vector2(width,940);flow.Reflow();
                Assert.That(flow.equipmentRoot.GetComponent<UnityEngine.UI.GridLayoutGroup>(),Is.Null);
                Assert.That(flow.equipmentRoot.GetComponent<UnityEngine.UI.VerticalLayoutGroup>(),Is.Not.Null);
                Assert.That(flow.equipmentSlots.Length,Is.EqualTo(6));
                Bounds? previous=null;
                foreach(var slot in flow.equipmentSlots)
                {
                    Assert.That(slot.root.rect.width,Is.EqualTo(flow.equipmentRoot.rect.width).Within(.1));
                    var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(flow.equipmentRoot,slot.root);
                    if(previous.HasValue)Assert.That(bounds.max.y,Is.LessThan(previous.Value.min.y));previous=bounds;
                    var name=RectTransformUtility.CalculateRelativeRectTransformBounds(slot.root,slot.name.transform);
                    var chance=RectTransformUtility.CalculateRelativeRectTransformBounds(slot.root,slot.chance.transform);
                    var icon=RectTransformUtility.CalculateRelativeRectTransformBounds(slot.root,slot.icon.transform);
                    Assert.That(icon.max.x,Is.LessThan(name.min.x));Assert.That(name.max.x,Is.LessThan(chance.min.x));
                    Assert.That(slot.name.rectTransform.anchoredPosition.x,Is.EqualTo(flow.Rows[0].title.rectTransform.anchoredPosition.x));
                    Assert.That(name.center.y,Is.EqualTo(slot.root.rect.center.y).Within(.1));
                    Assert.That(chance.center.y,Is.EqualTo(slot.root.rect.center.y).Within(.1));
                    foreach(var text in new[]{slot.name,slot.chance}){text.ForceMeshUpdate(true,true);Assert.That(text.isTextOverflowing,Is.False,text.name+" "+language);}
                }
                flow.equipmentSlots[0].name.text=string.Join(" ",Enumerable.Repeat(language=="ru"?"Длинное название предмета":"A long equipment name",8));
                Field(flow,"dirty",true);flow.Reflow();flow.equipmentSlots[0].name.ForceMeshUpdate(true,true);
                Assert.That(flow.equipmentSlots[0].root.rect.height,Is.GreaterThan(136));
                Assert.That(flow.equipmentSlots[0].name.isTextOverflowing,Is.False);
                flow.scroll.verticalNormalizedPosition=0;Canvas.ForceUpdateCanvases();
                var last=RectTransformUtility.CalculateRelativeRectTransformBounds(flow.scroll.viewport,flow.equipmentSlots.Last().root);
                Assert.That(last.min.y,Is.GreaterThanOrEqualTo(flow.scroll.viewport.rect.yMin-1));
                Assert.That(last.max.y,Is.LessThanOrEqualTo(flow.scroll.viewport.rect.yMax+1));
                Assert.That(Encode(game.Session),Is.EqualTo(before));Assert.That(store.Saved,Is.Empty);
            });
        }
    }
}
