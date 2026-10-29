using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using IBM.Application;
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
        void WithFlow(Action<HeroScreenPresenter,GameRoot,Store> test,int gearCount=6,int retention=94,int capacity=2)
        {
            string language=GameLocalization.Language,preference=PlayerPrefs.GetString(GameLocalization.PreferenceKey,"");bool had=PlayerPrefs.HasKey(GameLocalization.PreferenceKey);
            var root=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab");var gameObject=new GameObject("IsolatedResetRoot");gameObject.SetActive(false);
            try
            {
                var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;root.transform.localScale=Vector3.one;((RectTransform)root.transform).sizeDelta=new Vector2(1206,2622);
                var game=gameObject.AddComponent<GameRoot>();Set(game,"Session",new GameSession(State(gearCount,retention,capacity),content));Set(game,"Content",content);Set(game,"Balance",balance);
                var store=new Store();Field(game,"_saves",new SaveCoordinator(new UnityJsonSaveCodec(),store,content,versions));game.ConfigureGameplay(new WeightedPowerOfferPolicy(content,balance));
                var hero=root.GetComponentInChildren<HeroScreenPresenter>(true);hero.combatFeedback=null;hero.settingsRuntime=null;
                var world=new GameObject("IsolatedCombatVisuals");world.transform.SetParent(root.transform,false);hero.worldRoot=world.transform;
                Invoke(hero,"Awake");Invoke(hero.view.reset,"Awake");
                var port=(IHeroScreenPort)Activator.CreateInstance(typeof(IHeroScreenPort).Assembly.GetType("IBM.Presentation.UI.HeroScreenPort"),new object[]{game});hero.Bind(port);
                test(hero,game,store);
            }
            finally
            {
                var flow=root.GetComponentInChildren<ResetPreparationPresenter>(true);if(flow!=null)Invoke(flow,"OnDisable");
                PrefabUtility.UnloadPrefabContents(root);UnityEngine.Object.DestroyImmediate(gameObject);GameLocalization.SetLanguage(language);
                if(had)PlayerPrefs.SetString(GameLocalization.PreferenceKey,preference);else PlayerPrefs.DeleteKey(GameLocalization.PreferenceKey);PlayerPrefs.Save();
            }
        }
        static ResetPreparationPresenter Open(HeroScreenPresenter hero)
        {hero.SelectTab(3);hero.view.reset.prepare.onClick.Invoke();Invoke(hero.view.resetFlow,"OnEnable");return hero.view.resetFlow;}
        [Test] public void RealPortPreparationSelectionAndInformationDoNotMutateGameOrRng()
        {
            WithFlow((hero,game,store)=>
            {
                var bytes=Encode(game.Session);var flow=Open(hero);flow.Reflow();
                Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Preparation));Assert.That(hero.view.reset.gameObject.activeSelf,Is.False);
                Assert.That(game.ResetConfirmationPaused,Is.False);Assert.That(flow.Rows.Count,Is.EqualTo(2));
                flow.Rows[0].toggle.onClick.Invoke();Assert.That(flow.Selected.Count,Is.EqualTo(1));
                flow.Rows[1].info.onClick.Invoke();Assert.That(flow.Selected.Count,Is.EqualTo(1));Assert.That(hero.view.dialog.activeSelf,Is.True);
                Assert.That(hero.view.dialogBody.text,Is.EqualTo(PowerDescriptionText.Format(flow.Data.Powers[1])));
                hero.view.dialogClose.onClick.Invoke();Assert.That(flow.InfoId,Is.Null);Assert.That(Encode(game.Session),Is.EqualTo(bytes));Assert.That(store.Saved,Is.Empty);
                flow.back.onClick.Invoke();Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Closed));Assert.That(hero.view.reset.gameObject.activeSelf,Is.True);
            });
        }
        [Test] public void ZeroCapacityOffersInformationButNoFreePortableSelection()
        {
            WithFlow((hero,game,store)=>
            {
                var flow=Open(hero);Assert.That(flow.summary.text,Does.Contain(GameLocalization.Text("reset.flow.zero.capacity")));
                Assert.That(flow.Rows.All(x=>!x.toggle.interactable&&x.info.interactable),Is.True);flow.Select("P001");Assert.That(flow.Selected,Is.Empty);
                flow.action.onClick.Invoke();Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Confirmation));Assert.That(game.ResetConfirmationPaused,Is.True);
                flow.back.onClick.Invoke();Assert.That(game.ResetConfirmationPaused,Is.False);Assert.That(store.Saved,Is.Empty);
            },capacity:0);
        }
        [Test] public void FinalConfirmationPausesRootDriverAndBlocksCommandsWithoutChangingTimescale()
        {
            WithFlow((hero,game,store)=>
            {
                float scale=Time.timeScale;var flow=Open(hero);Field(game,"_pendingMicroseconds",100000L);Invoke(game,"Update");Invoke(hero,"Refresh");long time=game.Session.CombatMicroseconds;
                flow.action.onClick.Invoke();Assert.That(game.ResetConfirmationPaused,Is.True);Assert.That(flow.blocker.activeSelf,Is.True);
                Field(game,"_pendingMicroseconds",100000L);Invoke(game,"Update");Assert.That(game.Session.CombatMicroseconds,Is.EqualTo(time));
                hero.SelectTab(0);hero.ShowSettings();hero.OpenWorld();Assert.That(hero.SelectedTab,Is.EqualTo(3));
                Assert.That(game.Execute(new SetAutoPushCommand("blocked",game.Session.ReadView().Revision,false)).Reason,Is.EqualTo("ResetConfirmationRequired"));
                flow.back.onClick.Invoke();Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Preparation));Assert.That(game.ResetConfirmationPaused,Is.False);
                Invoke(game,"Update");Assert.That(game.Session.CombatMicroseconds,Is.GreaterThan(time));Assert.That(Time.timeScale,Is.EqualTo(scale));
                Assert.That(game.Execute(new StartNewRunCommand("old-route",game.Session.ReadView().Revision,"illegal-reset",1,DateTime.UtcNow)).Reason,Is.EqualTo("ResetPreparationRequired"));
            });
        }
        [Test] public void EquipmentQueueReturnPreservesSelectionAndReadsActualReplacedSlot()
        {
            WithFlow((hero,game,store)=>
            {
                var state=game.Session.CaptureAtSafePoint();ulong candidate=state.Run.NextItemSequence++;
                state.Run.Inventory.Add(new ItemInstanceState{InstanceId=candidate,DefinitionId=new ContentId("procedural-head"),ItemLevel=50,Procedural=true,Rarity=ItemRarity.Common,AffixIds=new[]{new ContentId("affix.vitality")},SourceLocationId=new ContentId("location-01")});
                state.Run.PendingEquipment.Add(candidate);Set(game,"Session",new GameSession(state,content));
                var flow=Open(hero);flow.Select("P001");flow.equipment.onClick.Invoke();Assert.That(hero.view.equipmentSwap.gameObject.activeSelf,Is.True);
                var port=(IEquipmentDecisionPort)Activator.CreateInstance(typeof(IHeroScreenPort).Assembly.GetType("IBM.Presentation.UI.HeroScreenPort"),new object[]{game});
                var queue=port.ReadEquipmentQueue();Assert.That(port.DecideEquipment(queue.ContextId,candidate,false).Status,Is.EqualTo(CommandStatus.Applied));
                hero.view.tabs[3].onClick.Invoke();Assert.That(flow.gameObject.activeSelf,Is.True);Assert.That(flow.Selected,Is.EquivalentTo(new[]{"P001"}));
                Assert.That(flow.Data.Equipment.Single(x=>x.Slot=="Head").InstanceId,Is.EqualTo(candidate));Assert.That(game.ResetConfirmationPaused,Is.False);
                flow.equipment.onClick.Invoke();Assert.That(hero.view.equipment.gameObject.activeSelf,Is.True);hero.view.tabs[3].onClick.Invoke();Assert.That(flow.Selected.Count,Is.EqualTo(1));
            });
        }
        [Test] public void ConfirmedUiTransactionPersistsOnceRefreshesAllPanelsAndNeverRerollsResult()
        {
            WithFlow((hero,game,store)=>
            {
                var flow=Open(hero);flow.Select("P001");flow.action.onClick.Invoke();flow.action.onClick.Invoke();
                Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Result));Assert.That(game.ResetConfirmationPaused,Is.False);Assert.That(store.Saved.Count,Is.EqualTo(1));
                Assert.That(game.Session.CaptureAtSafePoint().Account.CompletedRunCount,Is.EqualTo(1));Assert.That(game.Session.CaptureAtSafePoint().Account.ResetPoints,Is.EqualTo(GameNumber.FromInt64(17)));
                Assert.That(game.Session.ReadEquipmentScreen(balance).Count,Is.EqualTo(6));Assert.That(hero.PendingEquipmentCount,Is.Zero);
                Assert.That(hero.view.powersBrowser.Data.Current.Select(x=>x.Id),Is.EqualTo(new[]{"P001"}));
                var bytes=Encode(game.Session);flow.action.onClick.Invoke();flow.action.onClick.Invoke();Assert.That(Encode(game.Session),Is.EqualTo(bytes));Assert.That(store.Saved.Count,Is.EqualTo(1));
                var loaded=new GameSession(new UnityJsonSaveCodec().Decode(store.Saved[0],content,versions),content);Assert.That(loaded.ReadResetResult(balance).Kept.Count,Is.EqualTo(6));
                flow.back.onClick.Invoke();Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Closed));Assert.That(hero.SelectedTab,Is.Zero);Assert.That(store.Saved.Count,Is.EqualTo(2));
                Assert.That(game.Session.ReadResetResult(balance),Is.Null);
                var upgrades=(IResetScreenPort)Activator.CreateInstance(typeof(IHeroScreenPort).Assembly.GetType("IBM.Presentation.UI.HeroScreenPort"),new object[]{game});
                Assert.That(upgrades.PurchaseResetUpgrade(game.Session.CaptureAtSafePoint().Run.RunId,"exp",1,0).Status,Is.EqualTo(CommandStatus.Applied));
                Assert.That(game.Session.ReadHeroScreen(balance,1).ExpMultiplier,Is.EqualTo(GameNumber.Create(15,-1)));Assert.That(game.Session.CaptureAtSafePoint().Account.ResetPoints,Is.EqualTo(GameNumber.FromInt64(7)));
            });
        }
        [Test] public void RestoreConfirmationReturnsToFreshPreparationWithSelectedPowersAndNoPause()
        {
            WithFlow((hero,game,store)=>
            {
                var flow=Open(hero);flow.Select("P002");flow.action.onClick.Invoke();
                var view=JsonUtility.FromJson<GameplayViewState>(JsonUtility.ToJson(hero.CaptureView()));var port=(IHeroScreenPort)Activator.CreateInstance(typeof(IHeroScreenPort).Assembly.GetType("IBM.Presentation.UI.HeroScreenPort"),new object[]{game});
                Set(game,"Session",new GameSession(new UnityJsonSaveCodec().Decode(Encode(game.Session),content,versions),content));hero.Bind(port);hero.RestoreView(view);
                Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Preparation));Assert.That(flow.Selected,Is.EquivalentTo(new[]{"P002"}));Assert.That(game.ResetConfirmationPaused,Is.False);Assert.That(store.Saved,Is.Empty);
            });
        }
        [Test] public void LaterZeroRewardResetIsExplicitInUiAndStillCompletesWithoutAnotherPayout()
        {
            WithFlow((hero,game,store)=>
            {
                var flow=Open(hero);flow.action.onClick.Invoke();flow.action.onClick.Invoke();flow.back.onClick.Invoke();
                var balanceBefore=game.Session.CaptureAtSafePoint().Account.ResetPoints;flow=Open(hero);
                Assert.That(flow.summary.text,Does.Contain(GameLocalization.Text("reset.flow.zero.reward")));
                flow.action.onClick.Invoke();Assert.That(flow.summary.text,Does.Contain(GameLocalization.Text("reset.flow.zero.reward")));
                flow.action.onClick.Invoke();Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Result));Assert.That(game.ResetConfirmationPaused,Is.False);
                Assert.That(game.Session.CaptureAtSafePoint().Account.ResetPoints,Is.EqualTo(balanceBefore));Assert.That(game.Session.CaptureAtSafePoint().Account.CompletedRunCount,Is.EqualTo(2));
            });
        }
        [Test] public void MandatoryChoiceInterruptsFinalConfirmationThenRestoresPreparation()
        {
            WithFlow((hero,game,store)=>
            {
                var flow=Open(hero);flow.Select("P001");flow.action.onClick.Invoke();var state=game.Session.CaptureAtSafePoint();
                var milestone=new ContentId("location-01.starter-choice");state.Run.TriggeredMilestones.Add(milestone);state.Run.PendingPowerChoiceMilestones.Add(milestone);state.Run.PendingPowerOffer.Add(new ContentId("P003"));Set(state.Run,"ActivePowerOfferMilestoneId",milestone);
                Set(game,"Session",new GameSession(state,content));Invoke(hero,"Refresh");
                Assert.That(game.ResetConfirmationPaused,Is.False);Assert.That(hero.view.powerChoice.gameObject.activeSelf,Is.True);Assert.That(flow.gameObject.activeSelf,Is.False);
                hero.view.powerChoice.cards[0].button.onClick.Invoke();hero.view.powerChoice.confirm.onClick.Invoke();
                Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Preparation));Assert.That(flow.gameObject.activeSelf,Is.True);Assert.That(flow.Selected,Is.EquivalentTo(new[]{"P001"}));
            });
        }
        [Test] public void StorageFailureKeepsOldRunAndCancelOrDisableAlwaysReleasesOnlyResetPause()
        {
            WithFlow((hero,game,store)=>
            {
                var flow=Open(hero);var before=Encode(game.Session);flow.action.onClick.Invoke();store.Fail=true;flow.action.onClick.Invoke();
                Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Confirmation));Assert.That(flow.error.text,Is.EqualTo(GameLocalization.Text("reset.flow.save.failure")));
                Assert.That(Encode(game.Session),Is.EqualTo(before));Assert.That(flow.back.interactable,Is.True);Assert.That(game.ResetConfirmationPaused,Is.True);
                flow.gameObject.SetActive(false);Invoke(flow,"OnDisable");Assert.That(game.ResetConfirmationPaused,Is.False);Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Preparation));
                hero.SelectTab(3);Assert.That(flow.gameObject.activeSelf,Is.True);Assert.That(store.Saved,Is.Empty);
            });
        }
        [Test] public void StalePointerCannotConfirmChangedConsequencesAndLanguageKeepsSelection()
        {
            WithFlow((hero,game,store)=>
            {
                var flow=Open(hero);flow.Select("P001");GameLocalization.SetLanguage("en");flow.Render();Assert.That(flow.Selected.Count,Is.EqualTo(1));
                flow.action.onClick.Invoke();flow.action.GetComponent<ResetPurchaseGuard>().OnPointerDown(null);
                var state=game.Session.CaptureAtSafePoint();Set(state.Run,"HighestResetDepth",100);Set(game,"Session",new GameSession(state,content));Invoke(hero,"Refresh");
                flow.action.onClick.Invoke();Assert.That(flow.Phase,Is.EqualTo(ResetFlowPhase.Preparation));Assert.That(store.Saved,Is.Empty);Assert.That(game.ResetConfirmationPaused,Is.False);
                Assert.That(flow.Selected,Is.EquivalentTo(new[]{"P001"}));
            });
        }
        [TestCase(1206,1180,"ru")][TestCase(1206,940,"en")][TestCase(680,825,"ru")][TestCase(680,825,"en")]
        public void PreparationAndConfirmationGeometryUseScrollAndKeepFooterOutsideContent(int width,int height,string language)
        {
            WithFlow((hero,game,store)=>
            {
                var flow=Open(hero);GameLocalization.SetLanguage(language);flow.card.anchorMin=flow.card.anchorMax=Vector2.zero;flow.card.sizeDelta=new Vector2(width,height);flow.Render();flow.Reflow();
                foreach(bool confirmation in new[]{false,true})
                {
                    if(confirmation)flow.action.onClick.Invoke();flow.Reflow();
                    Assert.That(flow.scroll.viewport.rect.height,Is.GreaterThan(40));Assert.That(((RectTransform)flow.scroll.verticalScrollbar.transform).rect.width,Is.EqualTo(48));
                    Assert.That(flow.footer.parent,Is.Not.SameAs(flow.scroll.content));Assert.That(flow.scroll.content.rect.height,Is.GreaterThan(flow.scroll.viewport.rect.height));
                    flow.scroll.verticalNormalizedPosition=0;var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(flow.scroll.viewport,flow.scroll.content);
                    Assert.That(bounds.min.y,Is.EqualTo(flow.scroll.viewport.rect.yMin).Within(1));
                    Assert.That(flow.title.text,Does.Not.StartWith("reset.flow."));
                }
                Assert.That(store.Saved,Is.Empty);
            });
        }
    }
}
