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
using UnityEngine.EventSystems;

namespace IBM.Tests.EditMode
{
    public sealed partial class CollectionsIntegrationTests
    {
        sealed class Store:ISaveStore
        {
            public readonly List<byte[]> Saved=new List<byte[]>();
            public IReadOnlyList<byte[]> ReadCandidatesNewestFirst()=>Saved.AsEnumerable().Reverse().ToArray();
            public void Commit(byte[] bytes)=>Saved.Add((byte[])bytes.Clone());
        }
        static void Field(object target,string name,object value)=>target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(target,value);
        static void Call(object target,string method)=>target.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(target,null);
        GameState ClaimableState()
        {
            var state=State();foreach(var pair in new[]{("C001",1000L),("C002",100L),("C003",3L),("C004",10L),("C005",1L)})state.Account.CollectionCounters[new ContentId(pair.Item1)]=pair.Item2;
            return state;
        }
        void WithUI(Action<HeroScreenPresenter,GameRoot,Store> action,GameState state=null)
        {
            string language=GameLocalization.Language,preference=PlayerPrefs.GetString(GameLocalization.PreferenceKey,"");bool had=PlayerPrefs.HasKey(GameLocalization.PreferenceKey);
            var root=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab");var go=new GameObject("IsolatedCollectionsRoot");go.SetActive(false);
            try
            {
                root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;root.transform.localScale=Vector3.one;((RectTransform)root.transform).sizeDelta=new Vector2(1206,2622);
                var game=go.AddComponent<GameRoot>();Set(game,"Session",new GameSession(state??ClaimableState(),content));Set(game,"Content",content);Set(game,"Balance",balance);
                var store=new Store();Field(game,"_saves",new SaveCoordinator(new UnityJsonSaveCodec(),store,content,versions));game.ConfigureGameplay(new WeightedPowerOfferPolicy(content,balance));
                var hero=root.GetComponentInChildren<HeroScreenPresenter>(true);hero.combatFeedback=null;hero.settingsRuntime=null;
                var world=new GameObject("IsolatedCollectionActors");world.transform.SetParent(root.transform,false);hero.worldRoot=world.transform;
                Call(hero,"Awake");
                var port=(IHeroScreenPort)Activator.CreateInstance(typeof(IHeroScreenPort).Assembly.GetType("IBM.Presentation.UI.HeroScreenPort"),new object[]{game});hero.Bind(port);
                // Inactive production panels can receive their first binding before Awake.
                Call(hero.view.collections,"Awake");foreach(var card in hero.view.collections.Cards)Call(card,"Awake");
                action(hero,game,store);
            }
            finally
            {
                Call(root.GetComponentInChildren<CollectionsPanelPresenter>(true),"OnDisable");PrefabUtility.UnloadPrefabContents(root);UnityEngine.Object.DestroyImmediate(go);GameLocalization.SetLanguage(language);
                if(had)PlayerPrefs.SetString(GameLocalization.PreferenceKey,preference);else PlayerPrefs.DeleteKey(GameLocalization.PreferenceKey);PlayerPrefs.Save();
            }
        }
        [Test] public void RealNavigationBadgeAndClaimAllCountIgnoreFilterAndSaveAllClaimsOnce()
        {
            WithUI((hero,game,store)=>
            {
                var panel=hero.view.collections;Assert.That(hero.view.navigationBadges[4].activeSelf,Is.True);
                hero.view.tabs[4].onClick.Invoke();Assert.That(hero.SelectedTab,Is.EqualTo((int)GameplayPanel.Collections));Assert.That(panel.gameObject.activeSelf,Is.True);
                panel.filters[2].onClick.Invoke();Assert.That(panel.Filter,Is.EqualTo(2));Assert.That(panel.Cards.Count(c=>c.gameObject.activeSelf),Is.EqualTo(4));
                Assert.That(panel.claimAllText.text,Does.EndWith("10"));panel.claimAll.onClick.Invoke();Assert.That(game.Session.ReadCollections().Available,Is.Zero);Assert.That(store.Saved.Count,Is.EqualTo(1));
                Assert.That(hero.view.navigationBadges[4].activeSelf,Is.False);Assert.That(panel.claimAll.interactable,Is.False);panel.claimAll.onClick.Invoke();Assert.That(store.Saved.Count,Is.EqualTo(1));
                var loaded=new GameSession(new UnityJsonSaveCodec().Decode(store.Saved.Single(),content,versions),content);Assert.That(loaded.ReadCollections().Available,Is.Zero);Assert.That(loaded.PortableEquipUnlocked,Is.True);
                Assert.That(loaded.ReadCollections().Exp,Is.EqualTo(Math.Pow(1.01,7)).Within(1e-12));Assert.That(loaded.ReadCollections().Vitality,Is.EqualTo(Math.Pow(1.01,6)*1.1).Within(1e-12));
                hero.view.tabs[0].onClick.Invoke();hero.view.tabs[4].onClick.Invoke();Assert.That(panel.Filter,Is.EqualTo(2));Assert.That(store.Saved.Count,Is.EqualTo(1));
            });
        }
        [Test] public void RealCardAndDetailClaimsAreManualPersistedAndRepeatedOldTierIsSafe()
        {
            WithUI((hero,game,store)=>
            {
                hero.SelectTab(4);var panel=hero.view.collections;var card=panel.Cards.Single(c=>c.Data.Definition.Id=="C001");
                Assert.That(panel.summary.text,Is.EqualTo(CollectionsPanelPresenter.T("no.bonuses")));card.claim.onClick.Invoke();Assert.That(Row(game.Session,"C001").Claimed,Is.EqualTo(1));Assert.That(store.Saved.Count,Is.EqualTo(1));
                panel.Claim("C001",1);Assert.That(Row(game.Session,"C001").Claimed,Is.EqualTo(1));Assert.That(store.Saved.Count,Is.EqualTo(1));
                card.inspect.onClick.Invoke();Assert.That(panel.detailRoot.gameObject.activeSelf,Is.True);panel.detailAction.onClick.Invoke();Assert.That(Row(game.Session,"C001").Claimed,Is.EqualTo(2));Assert.That(store.Saved.Count,Is.EqualTo(2));
                var target=game.Session.ReadWorldScreen().CurrentStageId;
                panel.source.onClick.Invoke();Assert.That(hero.WorldOpen,Is.True);Assert.That(hero.view.world.SelectedStageId,Is.EqualTo("location-01.stage-01"));
                Assert.That(game.Session.ReadWorldScreen().CurrentStageId,Is.EqualTo(target));
                Assert.That(store.Saved.Count,Is.EqualTo(2));Assert.That(Reload(game.Session).ReadCollections().Available,Is.EqualTo(8));
            });
        }
        [TestCase("ru")] [TestCase("en")]
        public void SummaryContainsOnlyClaimedBonusesAndConnectedResetEffects(string language)
        {
            WithUI((hero,game,store)=>
            {
                GameLocalization.SetLanguage(language);var panel=hero.view.collections;hero.SelectTab(4);panel.Refresh();Call(panel,"Render");
                Assert.That(panel.summary.text,Is.EqualTo(CollectionsPanelPresenter.T("no.bonuses")));panel.claimAll.onClick.Invoke();
                Assert.That(panel.summary.text,Does.Contain(CollectionsPanelPresenter.T("bonus.reset")));Assert.That(panel.summary.text,Does.Contain(CollectionsPanelPresenter.T("retention.short")));
                panel.allBonuses.onClick.Invoke();Assert.That(panel.detailBody.text,Does.Contain(CollectionsPanelPresenter.T("retention.ready")));Assert.That(panel.detailBody.text,Does.Contain(CollectionsPanelPresenter.Percent(Math.Pow(1.02,3))));
                Assert.That(panel.detailBody.text,Does.Not.Contain("Эффект станет доступен").And.Not.Contain("when the system is connected"));
                foreach(string id in new[]{"C006","C007","C008"}){panel.Open(id);Assert.That(panel.detailBody.text,Does.Contain(CollectionsPanelPresenter.T("source.future")));Assert.That(panel.detailAction.interactable,Is.False);}
            });
        }
        [Test] public void CardPointerCannotClaimAnotherCollectionAfterFilterRebind()
        {
            WithUI((hero,game,store)=>
            {
                hero.SelectTab(4);var panel=hero.view.collections;var card=panel.Cards[0];Assert.That(card.Data.Definition.Id,Is.EqualTo("C001"));
                var guard=card.claim.GetComponent<CollectionClaimGuard>();guard.OnPointerDown(new PointerEventData(null){button=PointerEventData.InputButton.Left});panel.SetFilter(2);
                Assert.That(card.Data.Definition.Id,Is.EqualTo("C005"));card.claim.onClick.Invoke();Assert.That(store.Saved,Is.Empty);Assert.That(Row(game.Session,"C005").Claimed,Is.Zero);
                guard.OnPointerDown(new PointerEventData(null){button=PointerEventData.InputButton.Left});card.claim.onClick.Invoke();Assert.That(Row(game.Session,"C005").Claimed,Is.EqualTo(1));Assert.That(store.Saved.Count,Is.EqualTo(1));
            });
        }
        [Test] public void DetailAndBulkPointerRejectChangedRewardSetButUnchangedPollingAllowsClaim()
        {
            WithUI((hero,game,store)=>
            {
                hero.SelectTab(4);var panel=hero.view.collections;panel.Open("C001");var detail=panel.detailAction.GetComponent<CollectionClaimGuard>();
                detail.OnPointerDown(new PointerEventData(null){button=PointerEventData.InputButton.Left});Claim(game.Session,"C001",1);panel.Refresh();panel.detailAction.onClick.Invoke();Assert.That(Row(game.Session,"C001").Claimed,Is.EqualTo(1));Assert.That(store.Saved,Is.Empty);
                panel.CloseDetail();var bulk=panel.claimAll.GetComponent<CollectionClaimGuard>();bulk.OnPointerDown(new PointerEventData(null){button=PointerEventData.InputButton.Left});Claim(game.Session,"C001",2);panel.Refresh();panel.claimAll.onClick.Invoke();Assert.That(game.Session.ReadCollections().Available,Is.EqualTo(8));Assert.That(store.Saved,Is.Empty);
                bulk.OnPointerDown(new PointerEventData(null){button=PointerEventData.InputButton.Left});panel.Refresh();panel.claimAll.onClick.Invoke();Assert.That(game.Session.ReadCollections().Available,Is.Zero);Assert.That(store.Saved.Count,Is.EqualTo(1));
            });
        }
        [Test] public void RealPortUpdatesLiveVitHpAndHudWhileCollectionsContinueCombat()
        {
            WithUI((hero,game,store)=>
            {
                var combat=new CatalogEncounterFactory(content,balance,0,1).Prepare(game.Session.CaptureAtSafePoint()).Combat;var initial=combat.Actors.Single(a=>a.IsHero);initial.Hp=initial.MaxHp.Divide(GameNumber.FromInt64(2));game.Session.BeginEncounter(combat);
                Call(hero,"Refresh");hero.SelectTab(4);var before=game.Session.CaptureAtSafePoint().Combat.Actors.Single(a=>a.IsHero).MaxHp;
                hero.view.collections.Cards.Single(c=>c.Data.Definition.Id=="C005").claim.onClick.Invoke();Call(hero,"Refresh");
                var after=game.Session.CaptureAtSafePoint().Combat.Actors.Single(a=>a.IsHero);Assert.That(after.MaxHp.CompareTo(before),Is.GreaterThan(0));Assert.That(after.MaxHp,Is.EqualTo(game.Session.ReadHeroScreen(balance,1).Derived.MaxHp));Assert.That(after.Hp.Divide(after.MaxHp).ToBoundedDouble(),Is.EqualTo(.5).Within(1e-12));
                Assert.That(hero.view.statValues[(int)PrimaryStatKind.Vitality].text,Is.EqualTo(UiNumber.Format(game.Session.ReadHeroScreen(balance,1).Purchases[(int)PrimaryStatKind.Vitality].Value)));
                long time=game.Session.CombatMicroseconds;Field(game,"_pendingMicroseconds",100000L);Call(game,"Update");Assert.That(game.Session.CombatMicroseconds,Is.GreaterThan(time));Assert.That(game.ResetConfirmationPaused,Is.False);
                Assert.That(store.Saved.Count,Is.GreaterThanOrEqualTo(1));
            });
        }
        [Test] public void RebindingAndNavigationDoNotRecreditItemsAndPendingRewardsSurviveRestore()
        {
            var s=Cleared(State());s.ResolveEncounterClear(new Rewards(Ordinary(),Named()));
            WithUI((hero,game,store)=>
            {
                var original=Encode(game.Session);hero.SelectTab(4);hero.view.collections.SetFilter(2);hero.SelectTab(1);Assert.That(hero.view.equipmentSwap.gameObject.activeSelf,Is.True);hero.ShowEquippedItems();hero.SelectTab(4);
                var view=JsonUtility.FromJson<GameplayViewState>(JsonUtility.ToJson(hero.CaptureView()));Set(game,"Session",Reload(game.Session));Call(hero,"Refresh");hero.RestoreView(view);
                Assert.That(hero.SelectedTab,Is.EqualTo(4));Assert.That(hero.view.collections.Filter,Is.EqualTo(2));Assert.That(hero.view.collections.Data.Available,Is.EqualTo(2));
                Assert.That(hero.view.navigationBadges[4].activeSelf,Is.True);Assert.That(hero.PendingEquipmentCount,Is.EqualTo(2));Assert.That(Encode(game.Session),Is.EqualTo(original));Assert.That(store.Saved,Is.Empty);
            },s.CaptureAtSafePoint());
        }
    }
}
