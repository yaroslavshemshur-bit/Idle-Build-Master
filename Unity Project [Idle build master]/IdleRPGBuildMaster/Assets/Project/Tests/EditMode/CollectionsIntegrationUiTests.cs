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
                var store=new Store();Field(game,"_saves",production.Binding.CreateSaves(store));game.ConfigureGameplay(new WeightedPowerOfferPolicy(content,balance));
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
        [TestCase("ru")][TestCase("en")][TestCase("de")][TestCase("es")][TestCase("fr")]
        [TestCase("pt-BR")][TestCase("ja")][TestCase("ko")][TestCase("zh-Hans")]
        public void NovemberCollectionTitlesFitAndReopenAtList(string locale)
        {
            WithUI((hero,game,store)=>{
                GameLocalization.SetLanguage(locale);hero.SelectTab((int)GameplayPanel.Collections);
                var panel=hero.view.collections;
                foreach(var size in new[]{new Vector2(1206,2622),new Vector2(1206,2144)})
                {
                    ((RectTransform)hero.GetComponentInParent<Canvas>().transform).sizeDelta=size;
                    LowerWindowLayout.Apply(hero.view);
                    foreach(var definition in CollectionRules.All)
                    {
                        if(!panel.Data.Rows.Any(row=>row.Definition.Id==definition.Id))continue;
                        panel.Open(definition.Id);Canvas.ForceUpdateCanvases();panel.detailTitle.ForceMeshUpdate();
                        Assert.That(panel.detailTitle.isTextTruncated,Is.False,locale+" "+definition.Id);
                        Assert.That(panel.detailTitle.isTextOverflowing,Is.False,locale+" "+definition.Id);
                    }
                }
                hero.SelectTab(0);hero.SelectTab((int)GameplayPanel.Collections);
                // Prefab contents in an isolated EditMode scene do not dispatch MonoBehaviour lifecycle.
                Call(panel,"OnEnable");
                Assert.That(panel.listRoot.gameObject.activeSelf,Is.True);Assert.That(panel.detailRoot.gameObject.activeSelf,Is.False);
            },State());
        }
        [Test] public void RewardInsetClaimsTheDisplayedTierAndClearsRowHighlight()
        {
            var profile=State();
            profile.Account.Rewards.CrystalsSpent=50;
            WithUI((hero,game,store)=>{
                var panel=hero.view.collections;
                hero.view.GetComponent<ShopPanel>().collections.onClick.Invoke();
                var card=panel.Cards.Single(c=>c.Data.Definition.Id==CollectionRules.SpendingId);
                var button=card.rewardPanel.GetComponent<UnityEngine.UI.Button>();
                Assert.That(button.interactable,Is.True);
                Assert.That(card.GetComponent<UnityEngine.UI.Outline>().enabled,Is.True);
                Assert.That(card.reward.text,Is.EqualTo("5 ♦"));
                button.onClick.Invoke();
                Assert.That(game.Session.ReadRewards().Balance,Is.EqualTo(15));
                Assert.That(button.interactable,Is.False);
                Assert.That(card.GetComponent<UnityEngine.UI.Outline>().enabled,Is.False);
                button.onClick.Invoke();
                Assert.That(game.Session.ReadRewards().Balance,Is.EqualTo(15));
                Assert.That(panel.detailRoot.gameObject.activeSelf,Is.False);
            },profile);
        }
        [Test] public void RealNavigationBadgeAndClaimAllCountIgnoreFilterAndSaveAllClaimsOnce()
        {
            WithUI((hero,game,store)=>
            {
                var panel=hero.view.collections;Assert.That(hero.view.combatHeader.collectionsBadge.activeSelf,Is.True);
                hero.view.GetComponent<ShopPanel>().collections.onClick.Invoke();Assert.That(hero.SelectedTab,Is.EqualTo((int)GameplayPanel.Collections));Assert.That(panel.gameObject.activeSelf,Is.True);
                panel.filters[2].onClick.Invoke();Assert.That(panel.Filter,Is.Zero);Assert.That(panel.Cards.Count(c=>c.gameObject.activeSelf),Is.EqualTo(panel.Data.Rows.Count));
                Assert.That(panel.claimAllText.text,Does.EndWith("10"));panel.claimAll.onClick.Invoke();Assert.That(game.Session.ReadCollections().Available,Is.Zero);Assert.That(store.Saved,Is.Empty);
                Assert.That(hero.view.navigationBadges[4].activeSelf,Is.False);Assert.That(hero.view.combatHeader.collectionsBadge.activeSelf,Is.False);Assert.That(panel.claimAll.interactable,Is.False);panel.claimAll.onClick.Invoke();Assert.That(store.Saved,Is.Empty);
                R10Fixture.TickSave(game,0);R10Fixture.TickSave(game,5);
                var loaded=new GameSession(new UnityJsonSaveCodec().Decode(store.Saved.Single(),content,versions),content);Assert.That(loaded.ReadCollections().Available,Is.Zero);Assert.That(loaded.PortableEquipUnlocked,Is.True);
                Assert.That(loaded.ReadCollections().Exp,Is.EqualTo(Math.Pow(1.01,7)).Within(1e-12));Assert.That(loaded.ReadCollections().Vitality,Is.EqualTo(Math.Pow(1.01,3)*1.1).Within(1e-12));
                hero.view.tabs[0].onClick.Invoke();hero.view.GetComponent<ShopPanel>().collections.onClick.Invoke();Assert.That(panel.Filter,Is.Zero);Assert.That(store.Saved.Count,Is.EqualTo(1));
            });
        }
        [Test] public void RealCardAndDetailClaimsAreManualPersistedAndRepeatedOldTierIsSafe()
        {
            WithUI((hero,game,store)=>
            {
                hero.SelectTab(4);var panel=hero.view.collections;var card=panel.Cards.Single(c=>c.Data.Definition.Id=="C001");
                Assert.That(panel.summary.text,Is.EqualTo(CollectionsPanelPresenter.T("no.bonuses")));Assert.That(card.transform.Find("Claim"),Is.Null);
                card.inspect.onClick.Invoke();panel.detailAction.onClick.Invoke();Assert.That(Row(game.Session,"C001").Claimed,Is.EqualTo(1));Assert.That(store.Saved,Is.Empty);
                panel.Claim("C001",1);Assert.That(Row(game.Session,"C001").Claimed,Is.EqualTo(1));Assert.That(store.Saved,Is.Empty);
                Assert.That(panel.detailRoot.gameObject.activeSelf,Is.True);panel.detailAction.onClick.Invoke();Assert.That(Row(game.Session,"C001").Claimed,Is.EqualTo(2));Assert.That(store.Saved,Is.Empty);
                var target=game.Session.ReadWorldScreen().CurrentStageId;
                panel.source.onClick.Invoke();Assert.That(hero.WorldOpen,Is.True);Assert.That(hero.view.world.SelectedStageId,Is.EqualTo("location-01.stage-01"));
                Assert.That(game.Session.ReadWorldScreen().CurrentStageId,Is.EqualTo(target));
                Assert.That(store.Saved,Is.Empty);Assert.That(Reload(game.Session).ReadCollections().Available,Is.EqualTo(8));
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
                foreach(string id in new[]{"C006","C007","C008"})
                {
                    panel.Open(id);Assert.That(Row(game.Session,id).SourceImplemented,Is.True);
                    Assert.That(panel.detailBody.text,Does.Not.Contain(CollectionsPanelPresenter.T("source.future")));
                    Assert.That(panel.detailBody.text,Does.Contain(GameLocalization.Text(id+".source")));
                    Assert.That(Row(game.Session,id).Counter,Is.Zero);Assert.That(Row(game.Session,id).Claimed,Is.Zero);
                    Assert.That(panel.detailAction.interactable,Is.False,"An implemented source is not a discovered or claimed item");
                }
            });
        }
        [Test] public void LegacyFilterRequestsKeepTheFullListAndItsCardIdentity()
        {
            WithUI((hero,game,store)=>
            {
                hero.SelectTab(4);var panel=hero.view.collections;var card=panel.Cards[0];string id=card.Data.Definition.Id;
                panel.SetFilter(2);Assert.That(panel.Filter,Is.Zero);Assert.That(card.Data.Definition.Id,Is.EqualTo(id));
                Assert.That(panel.Cards.Count(c=>c.gameObject.activeSelf),Is.EqualTo(panel.Data.Rows.Count));
                Assert.That(panel.filters[0].transform.parent.gameObject.activeSelf,Is.False);
                Assert.That(store.Saved,Is.Empty);
            });
        }
        [Test] public void DetailAndBulkPointerRejectChangedRewardSetButUnchangedPollingAllowsClaim()
        {
            WithUI((hero,game,store)=>
            {
                hero.SelectTab(4);var panel=hero.view.collections;panel.Open("C001");var detail=panel.detailAction.GetComponent<CollectionClaimGuard>();
                detail.OnPointerDown(new PointerEventData(null){button=PointerEventData.InputButton.Left});Claim(game.Session,"C001",1);panel.Refresh();panel.detailAction.onClick.Invoke();Assert.That(Row(game.Session,"C001").Claimed,Is.EqualTo(1));Assert.That(store.Saved,Is.Empty);
                panel.CloseDetail();var bulk=panel.claimAll.GetComponent<CollectionClaimGuard>();bulk.OnPointerDown(new PointerEventData(null){button=PointerEventData.InputButton.Left});Claim(game.Session,"C001",2);panel.Refresh();panel.claimAll.onClick.Invoke();Assert.That(game.Session.ReadCollections().Available,Is.EqualTo(8));Assert.That(store.Saved,Is.Empty);
                bulk.OnPointerDown(new PointerEventData(null){button=PointerEventData.InputButton.Left});panel.Refresh();panel.claimAll.onClick.Invoke();Assert.That(game.Session.ReadCollections().Available,Is.Zero);Assert.That(store.Saved,Is.Empty);
            });
        }
        [Test] public void RealPortUpdatesLiveVitHpAndHudWhileCollectionsContinueCombat()
        {
            WithUI((hero,game,store)=>
            {
                var combat=new CatalogEncounterFactory(content,balance,0,1).Prepare(game.Session.CaptureAtSafePoint()).Combat;var initial=combat.Actors.Single(a=>a.IsHero);initial.Hp=initial.MaxHp.Divide(GameNumber.FromInt64(2));game.Session.BeginEncounter(combat);
                Call(hero,"Refresh");hero.SelectTab(4);var before=game.Session.CaptureAtSafePoint().Combat.Actors.Single(a=>a.IsHero).MaxHp;
                hero.view.collections.Open("C005");hero.view.collections.detailAction.onClick.Invoke();Call(hero,"Refresh");
                var after=game.Session.CaptureAtSafePoint().Combat.Actors.Single(a=>a.IsHero);Assert.That(after.MaxHp.CompareTo(before),Is.GreaterThan(0));Assert.That(after.MaxHp,Is.EqualTo(game.Session.ReadHeroScreen(balance,1).Derived.MaxHp));Assert.That(after.Hp,Is.EqualTo(before.Divide(GameNumber.FromInt64(2))));
                Assert.That(hero.view.statValues[(int)PrimaryStatKind.Vitality].text,Is.EqualTo(UiNumber.Format(game.Session.ReadHeroScreen(balance,1).Purchases[(int)PrimaryStatKind.Vitality].Value)));
                long time=game.Session.CombatMicroseconds;Field(game,"_pendingMicroseconds",100000L);Call(game,"Update");Assert.That(game.Session.CombatMicroseconds,Is.GreaterThan(time));Assert.That(game.ResetConfirmationPaused,Is.False);
                Assert.That(store.Saved,Is.Empty);
            });
        }
        [Test] public void RebindingAndNavigationDoNotRecreditItemsAndPendingRewardsSurviveRestore()
        {
            var s=Cleared(State());s.ResolveEncounterClear(new Rewards(Ordinary(),Named()));
            WithUI((hero,game,store)=>
            {
                var original=Encode(game.Session);hero.SelectTab(4);hero.view.collections.SetFilter(2);hero.SelectTab(1);Assert.That(hero.view.equipmentSwap.gameObject.activeSelf,Is.True);hero.ShowEquippedItems();hero.SelectTab(4);
                var view=JsonUtility.FromJson<GameplayViewState>(JsonUtility.ToJson(hero.CaptureView()));Set(game,"Session",Reload(game.Session));Call(hero,"Refresh");hero.RestoreView(view);
                Assert.That(hero.SelectedTab,Is.EqualTo(4));Assert.That(hero.view.collections.Filter,Is.Zero);Assert.That(hero.view.collections.Data.Available,Is.EqualTo(2));
                Assert.That(hero.view.combatHeader.collectionsBadge.activeSelf,Is.True);Assert.That(hero.PendingEquipmentCount,Is.EqualTo(2));Assert.That(Encode(game.Session),Is.EqualTo(original));Assert.That(store.Saved,Is.Empty);
            },s.CaptureAtSafePoint());
        }
        [TestCase("ru")] [TestCase("en")]
        public void PlayerCopyKeepsUnlockCardCompactAndDetailsFreeOfImplementationText(string language)
        {
            var state=ClaimableState();state.Account.CollectionClaims[new ContentId("C002")]=2;
            WithUI((hero,game,store)=>
            {
                GameLocalization.SetLanguage(language);hero.SelectTab(4);var panel=hero.view.collections;Call(panel,"Render");
                Canvas.ForceUpdateCanvases();var guard=panel.Cards.Single(c=>c.Data.Definition.Id=="C002");guard.Reflow();
                Assert.That(guard.reward.text,Is.EqualTo(CollectionsPanelPresenter.T("retention.label")));
                Assert.That(guard.rewardIcon.sprite,Is.SameAs(panel.catalog.portable));
                Assert.That(guard.reward.text,Does.Not.Contain("VIT").And.Not.Contain("%"));
                Assert.That(guard.reward.text,Does.Not.Contain(CollectionsPanelPresenter.T("retention.ready")));
                Assert.That(guard.GetComponent<UnityEngine.UI.LayoutElement>().preferredHeight,Is.LessThan(panel.catalog.rowHeight*1.5f),"Unlock explanation must not stretch the list row");
                foreach(string id in new[]{"C001","C002","C003","C004","C005","C006","C007","C008"})
                {
                    panel.Open(id);Assert.That(panel.detailNotes.gameObject.activeSelf,Is.False);
                    foreach(var label in panel.detailRoot.GetComponentsInChildren<TMPro.TMP_Text>())
                        Assert.That(System.Text.RegularExpressions.Regex.IsMatch(label.text,@"\b[IC]00[1-8]\b|Portable Equip|экземпляр|офлайн-награды|implemented|equipment instance"),Is.False,label.text);
                }
                double vitality=game.Session.ReadCollections().Vitality;panel.Open("C005");
                Assert.That(panel.detailProgress.gameObject.activeSelf,Is.False,"A one-time item discovery needs no redundant progress bar");
                Assert.That(panel.detailTiers.gameObject.activeSelf,Is.False);
                Assert.That(panel.detailReceivedTitle.text,Is.EqualTo(CollectionsPanelPresenter.T("reward.short")));
                Assert.That(panel.detailBonuses.GetComponentsInChildren<CollectionBonusView>().Single(b=>b.gameObject.activeSelf).label.text,Does.Contain("+10%"));
                Assert.That(game.Session.ReadCollections().Vitality,Is.EqualTo(vitality),"Preview must never apply a bonus");
            },state);
        }
        [TestCase("ru",1206,2622)] [TestCase("en",1206,2622)]
        [TestCase("ru",1080,1920)] [TestCase("en",1080,1920)]
        public void ApprovedVisualsKeepReadableGeometryScrollAndCroppedIcons(string language,int width,int height)
        {
            WithUI((hero,game,store)=>
            {
                GameLocalization.SetLanguage(language);hero.SelectTab(4);var panel=hero.view.collections;
                var canvas=hero.GetComponentInParent<Canvas>();((RectTransform)canvas.transform).sizeDelta=new Vector2(width,height);
                // This fixture edits prefab contents; the global R01 pass reparents unrelated
                // nested prefab children. Its runtime-clone coverage lives in LowerWindowLayoutTests.
                Call(panel,"LateUpdate");Canvas.ForceUpdateCanvases();
                foreach(var card in panel.Cards.Where(c=>c.gameObject.activeSelf)){card.Reflow();Assert.That(card.transform.Find("Claim"),Is.Null);Assert.That(card.icon.sprite,Is.Not.Null);Assert.That(card.rewardIcon.sprite,Is.Not.Null);Assert.That(card.icon.rectTransform.anchorMin.x,Is.GreaterThan(0));Assert.That(card.icon.rectTransform.anchorMax.x,Is.LessThan(1));}
                var first=panel.Cards.First();first.title.text=string.Join(" ",Enumerable.Repeat(first.title.text,3));first.Reflow();
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(panel.scroll.content);Canvas.ForceUpdateCanvases();
                foreach(var card in panel.Cards.Where(c=>c.gameObject.activeSelf))
                {
                    card.title.ForceMeshUpdate();Assert.That(card.title.isTextOverflowing,Is.False,card.title.text);
                    var titleBounds=RectTransformUtility.CalculateRelativeRectTransformBounds(card.transform,card.title.rectTransform);
                    var rewardBounds=RectTransformUtility.CalculateRelativeRectTransformBounds(card.transform,card.rewardPanel);
                    Assert.That(titleBounds.max.x,Is.LessThanOrEqualTo(rewardBounds.min.x+1));
                }
                panel.scroll.verticalNormalizedPosition=0;Canvas.ForceUpdateCanvases();
                var last=panel.Cards.Last(c=>c.gameObject.activeSelf);var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(panel.scroll.viewport,last.transform);
                Assert.That(bounds.min.y,Is.GreaterThanOrEqualTo(panel.scroll.viewport.rect.yMin-2),"Last collection must be reachable");
                var source=panel.catalog.Icon("C001");var display=panel.catalog.DisplayIcon("C001");Assert.That(display.texture,Is.SameAs(source.texture));Assert.That(display.rect.width*display.rect.height,Is.LessThan(source.rect.width*source.rect.height));
                panel.claimAll.onClick.Invoke();Canvas.ForceUpdateCanvases();UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(panel.bonusContent);
                var bonuses=panel.bonusContent.GetComponentsInChildren<CollectionBonusView>().Where(b=>b.gameObject.activeSelf).ToArray();Assert.That(bonuses.Length,Is.EqualTo(4));
                Assert.That(panel.bonusScroll.horizontal,Is.True);Assert.That(panel.bonusScroll.vertical,Is.False);Assert.That(panel.bonusContent.rect.width,Is.GreaterThan(panel.bonusScroll.viewport.rect.width));
                foreach(var bonus in bonuses){Assert.That(bonus.icon.sprite,Is.Not.Null);bonus.label.ForceMeshUpdate();Assert.That(bonus.label.isTextOverflowing,Is.False);Assert.That(bonus.layout.preferredHeight,Is.GreaterThan(bonus.icon.rectTransform.rect.height+30));}
                panel.bonusScroll.horizontalNormalizedPosition=1;Canvas.ForceUpdateCanvases();var right=RectTransformUtility.CalculateRelativeRectTransformBounds(panel.bonusScroll.viewport,bonuses.Last().transform);
                Assert.That(right.max.x,Is.LessThanOrEqualTo(panel.bonusScroll.viewport.rect.xMax+2),"Last bonus must be reachable");
                panel.Open("C002");Canvas.ForceUpdateCanvases();Call(panel,"RenderDetail");UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(panel.detailScroll.content);
                Assert.That(panel.detailTiers.GetComponentsInChildren<CollectionTierView>().Length,Is.EqualTo(5));
                Assert.That(panel.detailProgress.fill.type,Is.EqualTo(UnityEngine.UI.Image.Type.Sliced));Assert.That(panel.detailProgress.fill.sprite.border.x,Is.GreaterThan(0));
                Assert.That(panel.detailIcon.sprite.texture,Is.SameAs(panel.catalog.Icon("C002").texture));
                panel.back.onClick.Invoke();Assert.That(panel.listRoot.gameObject.activeSelf,Is.True);
            });
        }
    }
}
