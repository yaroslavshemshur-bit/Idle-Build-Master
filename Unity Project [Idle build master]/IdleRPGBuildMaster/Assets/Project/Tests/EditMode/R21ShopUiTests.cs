using System;
using System.IO;
using System.Linq;
using System.Reflection;
using IBM.Application;
using IBM.Domain;
using IBM.Presentation.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Tests.EditMode
{
    public sealed class R21ShopUiTests
    {
        string PurchaseText(string path)=>shop.confirm.transform.parent.Find("CompactPurchaseDetails/"+path).GetComponent<TMP_Text>().text;
        GameObject root;ShopPanel shop;HeroScreenView view;HeroScreenCatalog catalog;string language;
        bool preferenceExisted;string preference;ContentCatalog content;BalanceCatalog balance;
        [SetUp]public void Setup()
        {
            language=GameLocalization.Language;preferenceExisted=PlayerPrefs.HasKey(GameLocalization.PreferenceKey);preference=PlayerPrefs.GetString(GameLocalization.PreferenceKey,"");
            root=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab");
            view=root.GetComponentInChildren<HeroScreenView>(true);catalog=root.GetComponentInChildren<HeroScreenPresenter>(true).catalog;
            shop=view.GetComponent<ShopPanel>();balance=R10Fixture.Balance();content=R10Fixture.Content(balance);
        }
        [TearDown]public void Cleanup()
        {
            PrefabUtility.UnloadPrefabContents(root);GameLocalization.SetLanguage(language);
            if(preferenceExisted)PlayerPrefs.SetString(GameLocalization.PreferenceKey,preference);else PlayerPrefs.DeleteKey(GameLocalization.PreferenceKey);
        }
        GameState State(long wallet){var state=R10Fixture.State(content,GameNumber.FromInt64(100));state.Account.Rewards.Balance=wallet;return state;}
        sealed class Port:IShopScreenPort,INoAdsStorePort,IRealMoneyStorePort,IRewardsScreenPort,IDailyRewardCountdownPort
        {
            public GameSession Session;public bool Fail;public int Calls;
            public Port(GameSession session){Session=session;}
            public ShopQuote QuoteShop(string id)=>Session.QuoteShop(id);
            public CommandResult BuyShop(ShopQuote quote){Calls++;return Session.ExecutePersisted(new PurchaseShopCommand(Guid.NewGuid().ToString(),Session.ReadView().Revision,quote),_=>{if(Fail)throw new IOException();},R10Fixture.Balance());}
            public bool Available,NoAds;
            public bool OwnsNoAds=>NoAds;public bool CanBuyNoAds=>false;public bool CanRestoreNoAds=>false;public string NoAdsError=>null;
            public void BuyNoAds(){}public void RestoreNoAds(){}
            public bool CanBuyCrystalPack(string productId)=>false;
            public void BuyCrystalPack(string productId){}
            public string RealMoneyPrice(string productId)=>productId switch
            {
                "crystals_500"=>"$5", "crystals_1100"=>"$10", "crystals_2250"=>"$20",
                "crystals_6500"=>"$50", "crystals_15000"=>"$100",
                "bundle_wayfarer"=>"$10", "bundle_hero"=>"$20", "bundle_legend"=>"$40",
                "no_ads_lifetime"=>"$20", _=>null
            };
            public AdvertisementRewards ReadAdvertisements()=>Session.ReadAdvertisements();public bool AdAvailable=>Available;public string AdError=>null;
            public void StartOfflineAd(){}public void CheckAd(){}public void AbandonAd(){}
            public AccountRewards Rewards=new AccountRewards();
            public AccountRewards ReadRewards()=>Rewards;
            public long? SecondsUntilDailyReset {get;set;}
            public string RewardsError=>null;
            public bool RewardsBusy=>false;
            public void ClaimDaily(int kind){}
            public void CheckRewardTime(){}
            public CommandResult ClaimOfflineReward(long sequence)=>Session.ExecutePersisted(new ClaimOfflineRewardCommand(Guid.NewGuid().ToString(),Session.ReadView().Revision,sequence),_=>{if(Fail)throw new IOException();},R10Fixture.Balance());
        }
        [TestCase(1,"1 предмет")][TestCase(2,"2 предмета")][TestCase(5,"5 предметов")][TestCase(11,"11 предметов")]
        public void OfflineRussianPluralAndCreditedInterval(int count,string expected)
        {
            GameLocalization.SetLanguage("ru");
            Assert.That(ShopPanel.OfflineItemCount(count),Is.EqualTo(expected));
            Assert.That(ShopPanel.OfflineInterval(8049),Is.EqualTo("2 ч 14 мин"));
            Assert.That(ShopPanel.OfflineInterval(59),Is.EqualTo("0 мин"));
        }
        [Test]
        public void CompactMiniBattleLoopsWithoutChangingRewardsAndResetsOnReopen()
        {
            shop=ShopPanel.Ensure(view,catalog);var port=new Port(new GameSession(State(1000),content));shop.Bind(port);shop.OpenOffline();
            root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;((RectTransform)root.transform).sizeDelta=new Vector2(1206,2622);
            Canvas.ForceUpdateCanvases();
            var mini=shop.offlineWindow.GetComponentInChildren<OfflineRewardMiniBattle>();
            Assert.That(mini,Is.Not.Null);
            Assert.That(mini.Hero.sprite,Is.SameAs(catalog.Sprite("hero")));
            Assert.That(mini.Goblin.sprite,Is.SameAs(catalog.Sprite("goblin")));
            Assert.That(shop.offlineWindow.Find("Card/ExperienceTile").GetComponent<Image>(),Is.Null,"No reward tile backgrounds");
            var card=(RectTransform)shop.offlineWindow.Find("Card");Assert.That(card.anchorMax.y-card.anchorMin.y,Is.LessThan(.4f));
            var revision=port.Session.ReadView().Revision;var before=port.Session.CaptureAtSafePoint();
            mini.RenderAt(0);var rest=mini.Hero.rectTransform.anchoredPosition;
            mini.RenderAt(OfflineRewardMiniBattle.StrikeTime+.001f);
            Assert.That(mini.Hero.rectTransform.anchoredPosition.x,Is.GreaterThan(rest.x));
            Assert.That(mini.Stroke.enabled&&mini.Impact.enabled,Is.True);
            Assert.That(mini.Impact.sprite,Is.SameAs(catalog.combatMotion.impactSprite));
            mini.RenderAt(.8f);Assert.That(mini.Hero.rectTransform.anchoredPosition.x,Is.EqualTo(rest.x).Within(.01f));
            Assert.That(mini.Stroke.enabled||mini.Impact.enabled,Is.False);
            int children=mini.transform.childCount;
            for(int i=1;i<=64;i++)mini.RenderAt(i*OfflineRewardMiniBattle.Period+OfflineRewardMiniBattle.StrikeTime+.001f);
            Assert.That(mini.StrikesObserved,Is.EqualTo(65));Assert.That(mini.transform.childCount,Is.EqualTo(children));
            Assert.That(port.Session.ReadView().Revision,Is.EqualTo(revision));
            Assert.That(port.Session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(before.Run.Exp));
            Assert.That(port.Session.CaptureAtSafePoint().Run.PendingEquipment.Count,Is.EqualTo(before.Run.PendingEquipment.Count));
            // Prefab-isolation EditMode does not dispatch normal Play-mode lifecycle callbacks.
            void Lifecycle(string method)=>typeof(OfflineRewardMiniBattle).GetMethod(method,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(mini,null);
            shop.CloseOverlays();Lifecycle("OnDisable");Assert.That(mini.Stroke.enabled||mini.Impact.enabled,Is.False);
            shop.OpenOffline();Lifecycle("OnEnable");Assert.That(mini.StrikesObserved,Is.Zero);Assert.That(mini.Hero.rectTransform.anchoredPosition.x,Is.EqualTo(rest.x).Within(.01f));
        }
        [Test]
        public void OfflineMultipleBatchesShowFirstItemAndSumWithoutMutatingOffer()
        {
            GameLocalization.SetLanguage("ru");shop=ShopPanel.Ensure(view,catalog);
            var state=State(1000);state.Account.Advertisements.SettlementSequence=1;
            var offer=new OfflineRewardOffer{Sequence=1,SettlementId="offline-items",RunId=state.Run.RunId,AppliedCapSeconds=10800,EligibleSeconds=8040,Exp=GameNumber.FromInt64(40)};
            foreach(var id in new[]{"procedural-head","procedural-weapon","procedural-chest"})
                offer.Batches.Add(new OfflineRewardBatch{StageId=state.Run.SelectedStageId,Items=new System.Collections.Generic.List<ItemInstanceState>{new ItemInstanceState{DefinitionId=new ContentId(id),ItemLevel=1}}});
            state.Account.Advertisements.Offer=offer;
            var port=new Port(new GameSession(state,content));shop.Bind(port);shop.OpenOffline();shop.RefreshView(false);
            var equipment=root.GetComponentInChildren<EquipmentScreenPresenter>(true).catalog;
            Assert.That(shop.offlineWindow.Find("Card/ItemsTile/Item").GetComponent<Image>().sprite,Is.SameAs(equipment.ItemSprite("procedural-head")));
            Assert.That(shop.offlineWindow.Find("Card/ItemsTile/Amount").GetComponent<TMP_Text>().text,Is.EqualTo("3 предмета"));
            Assert.That(shop.offlineWindow.Find("Card/Away").GetComponent<TMP_Text>().text,Does.Contain("2 ч 14 мин"));
            Assert.That(port.Session.ReadAdvertisements().Offer.Batches.Sum(b=>b.Items.Count),Is.EqualTo(3));
            Assert.That(port.Session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.FromInt64(100)));
        }
        [TestCase("ru")][TestCase("en")][TestCase("es")][TestCase("pt-BR")][TestCase("de")][TestCase("fr")][TestCase("zh-Hans")][TestCase("ja")][TestCase("ko")]
        public void OfflineActionsKeepPriorityAndNoAdsHidesVideo(string locale)
        {
            GameLocalization.SetLanguage(locale);shop=ShopPanel.Ensure(view,catalog);
            var state=State(1000);state.Account.Advertisements.SettlementSequence=1;
            state.Account.Advertisements.Offer=new OfflineRewardOffer{Sequence=1,SettlementId="offline-layout",RunId=state.Run.RunId,AppliedCapSeconds=10800,EligibleSeconds=8040,Exp=GameNumber.FromInt64(40)};
            var port=new Port(new GameSession(state,content)){Available=true};shop.Bind(port);shop.OpenOffline();
            var claim=(RectTransform)shop.closeLabel.GetComponentInParent<Button>().transform;
            var watch=(RectTransform)shop.ad.transform;
            Assert.That(claim.anchorMax.x,Is.LessThan(watch.anchorMin.x));
            Assert.That(watch.anchorMax.x-watch.anchorMin.x,Is.GreaterThan(claim.anchorMax.x-claim.anchorMin.x));
            var video=watch.Find("RewardedVideo").GetComponent<Image>();
            Assert.That(video.sprite,Is.Not.Null);Assert.That(video.preserveAspect,Is.True);
            root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            foreach(float height in new[]{2622f,1920f*1206f/1080})
            {
                ((RectTransform)root.transform).sizeDelta=new Vector2(1206,height);Canvas.ForceUpdateCanvases();
                foreach(var text in new[]{shop.adLabel,shop.closeLabel,shop.offlineWindow.Find("Card/Away").GetComponent<TMP_Text>()})
                {text.ForceMeshUpdate(true,true);Assert.That(text.isTextOverflowing,Is.False,locale+" "+height+" "+text.text);}
            }
            Assert.That(shop.offlineWindow.Find("Card/ItemsTile/Item").gameObject.activeSelf,Is.False);
            Assert.That(shop.offlineWindow.Find("Card/ItemsTile/Amount").GetComponent<TMP_Text>().text,Is.EqualTo(GameLocalization.Text("offline.b.empty")));
            port.NoAds=true;shop.RefreshView(false);Assert.That(video.gameObject.activeSelf,Is.False);Assert.That(shop.ad.gameObject.activeSelf,Is.True);
            port.Available=false;shop.RefreshView(false);Assert.That(shop.ad.gameObject.activeSelf,Is.False);
            Assert.That((claim.anchorMin.x+claim.anchorMax.x)/2,Is.EqualTo(.5f).Within(.001f));
            Assert.That(shop.closeLabel.GetComponentInParent<Button>().interactable,Is.True);
        }
        [Test]
        public void PendingOfflineWindowReopensAfterInputBlockAndRetainsFailedClaim()
        {
            shop=ShopPanel.Ensure(view,catalog);
            var state=State(1000);
            state.Account.Advertisements.SettlementSequence=1;
            var offer=new OfflineRewardOffer{Sequence=1,SettlementId="offline-ui",RunId=state.Run.RunId,AppliedCapSeconds=10800,Exp=GameNumber.FromInt64(40)};
            offer.Batches.Add(new OfflineRewardBatch{StageId=state.Run.SelectedStageId,Items=new System.Collections.Generic.List<ItemInstanceState>{new ItemInstanceState{DefinitionId=new ContentId("procedural-head"),ItemLevel=1}}});
            state.Account.Advertisements.Offer=offer;
            var port=new Port(new GameSession(state,content));
            shop.Bind(port);
            shop.RefreshView(true);
            Assert.That(shop.offlineWindow.gameObject.activeSelf,Is.True);
            Assert.That(shop.offlineWindow.Find("Card/ExperienceTile/Amount").GetComponent<TMP_Text>().text,Does.Contain("40"));
            Assert.That(shop.offlineWindow.Find("Card/ItemsTile/Amount").GetComponent<TMP_Text>().text,Does.Contain("1"));
            shop.CloseOverlays();
            shop.RefreshView(false);
            Assert.That(shop.offlineWindow.gameObject.activeSelf,Is.False);
            shop.RefreshView(true);
            Assert.That(shop.offlineWindow.gameObject.activeSelf,Is.True);
            port.Fail=true;
            shop.closeLabel.GetComponentInParent<Button>(true).onClick.Invoke();
            Assert.That(shop.offlineWindow.gameObject.activeSelf,Is.True);
            Assert.That(port.Session.ReadAdvertisements().Offer,Is.Not.Null);
            port.Fail=false;
            shop.closeLabel.GetComponentInParent<Button>(true).onClick.Invoke();
            Assert.That(shop.offlineWindow.gameObject.activeSelf,Is.False);
            Assert.That(port.Session.ReadAdvertisements().Offer,Is.Null);
            // A07: an acknowledged rewarded transaction consumes the offer and closes the same window.
            var rewarded=new Port(new GameSession(state,content));shop.Bind(rewarded);shop.OpenOffline();
            var before=rewarded.Session.CaptureAtSafePoint();
            Assert.That(rewarded.Session.Execute(new StartAdvertisementCommand("offline-start",before.Revision,before.Account.ProfileId,before.Run.RunId,offer.SettlementId,0)).Status,Is.EqualTo(CommandStatus.Applied));
            var attempt=rewarded.Session.ReadAdvertisements().Attempt;
            Assert.That(rewarded.Session.Execute(new AdvertisementCommand("offline-success",rewarded.Session.ReadView().Revision,attempt.Id,AdvertisementAction.Resolve,AdvertisementOutcome.VerifiedSuccess)).Status,Is.EqualTo(CommandStatus.Applied));
            shop.RefreshView(false);Assert.That(shop.offlineWindow.gameObject.activeSelf,Is.False);
            Assert.That(rewarded.Session.ReadAdvertisements().Offer,Is.Null);
            state.Account.Advertisements.AttemptSequence=1;
            state.Account.Advertisements.Attempt=new AdvertisementAttempt{Sequence=1,Id=AdvertisementRewards.AttemptId(state.Account.ProfileId,1),ProfileId=state.Account.ProfileId,RunId=state.Run.RunId,TargetId=state.Run.RunId,Placement="reset.carry",State=AdvertisementState.Checking};
            shop.Bind(new Port(new GameSession(state,content)));shop.OpenOffline();
            Assert.That(shop.offlineWindow.Find("Card/ExperienceTile/Amount").GetComponent<TMP_Text>().text,Does.Contain("40"),"Another ad placement must not hide a retained offline offer");
        }
        [TestCase("ru",1206,2622)][TestCase("en",1206,2622)][TestCase("ru",1080,1920)][TestCase("en",1080,1920)]
        public void AuthoredReferencesGridAndScrollStayInsideLowerWindow(string locale,int width,int height)
        {
            GameLocalization.SetLanguage(locale);
            Assert.That(shop.shopContent,Is.Not.Null,"Authored R21 content must exist before Ensure");
            root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;((RectTransform)root.transform).sizeDelta=new Vector2(1206,height*1206f/width);
            shop=ShopPanel.Ensure(view,catalog);shop.Bind(new Port(new GameSession(State(49),content)));shop.SetVisible(true);
            shop.ReflowContent();Canvas.ForceUpdateCanvases();
            var scroll=shop.shopContent.GetComponentInParent<ScrollRect>();
            Assert.That(scroll.vertical&&!scroll.horizontal,Is.True);Assert.That(scroll.viewport.GetComponent<RectMask2D>(),Is.Not.Null);
            Assert.That(shop.shopContent.rect.height,Is.GreaterThan(scroll.viewport.rect.height));
            Assert.That(shop.window.GetSiblingIndex(),Is.LessThan(view.autoPushButton.transform.GetSiblingIndex()));
            Assert.That(shop.heading.IsChildOf(scroll.viewport),Is.False);Assert.That(shop.walletButton.transform.IsChildOf(scroll.viewport),Is.False);
            Assert.That(shop.window.anchorMin.y,Is.EqualTo(LowerWindowLayout.Bottom));Assert.That(shop.window.anchorMax.y,Is.EqualTo(LowerWindowLayout.Top));
            Assert.That(catalog.entries.Count(e=>e.id.StartsWith("shop.")),Is.EqualTo(21));
            foreach(var entry in catalog.entries.Where(e=>e.id.StartsWith("shop.")))Assert.That(entry.sprite,Is.Not.Null,entry.id);
            foreach(var card in shop.cards){Assert.That(card.sprite.border.x,Is.GreaterThan(0));Assert.That(card.type,Is.EqualTo(Image.Type.Sliced));}
            Assert.That(shop.cards[0].rectTransform.anchorMin.y,Is.EqualTo(shop.cards[1].rectTransform.anchorMin.y));
            Assert.That(shop.cards[2].rectTransform.anchorMax.y,Is.LessThan(shop.cards[0].rectTransform.anchorMin.y));
            Assert.That(shop.priceIcons.Length,Is.EqualTo(ShopCatalog.Products.Count));
            for(int i=0;i<6;i++)
            {
                Assert.That(shop.priceIcons[i].sprite,Is.EqualTo(catalog.Sprite("crystal")));
                Assert.That(shop.priceIcons[i].raycastTarget,Is.False);
                Assert.That(shop.rowLabels[i].text,Does.Not.Contain("♦"));
                Assert.That(shop.priceIcons[i].gameObject.activeSelf,Is.EqualTo(i!=5));
            }
            foreach(var b in shop.buyButtons)Assert.That(((RectTransform)b.transform).rect.height,Is.GreaterThanOrEqualTo(60));
            var packages=shop.packagesLabel.GetComponentInParent<Button>();var r=(RectTransform)packages.transform;
            Assert.That(r.anchorMin.y,Is.GreaterThan(0));Assert.That(r.anchorMax.y,Is.LessThan(1));
            Assert.That(shop.productNames[5].text,Is.EqualTo(ShopPanel.T("Перенос экипировки","Equipment carryover")));
            Assert.That(shop.effects[5].text,Does.Contain(ShopPanel.T("Вещей после ресета:","Items kept after Reset:")));
            Assert.That(shop.statuses[5].text,Does.Contain(GameLocalization.Text("E1")));Assert.That(shop.buyButtons[5].interactable,Is.False);
            Assert.That(shop.confirmation.GetComponent<Image>().raycastTarget,Is.True);
            foreach(var text in shop.window.GetComponentsInChildren<TMP_Text>(true))Assert.That(text.raycastTarget,Is.EqualTo(text.name=="AutoSellHint"),text.name);
            shop.window.GetComponentsInChildren<TMP_Text>(true).Single(text=>text.name=="AutoSellHint").GetComponent<Button>().onClick.Invoke();
            Assert.That(view.dialog.gameObject.activeSelf,Is.True);
            Assert.That(view.dialog.GetComponentsInChildren<TMP_Text>().Any(text=>text.text.Contains(GameLocalization.Text("shop.product.auto-sell.description"))),Is.True);
            foreach(var component in root.GetComponentsInChildren<Component>(true))
            {
                Assert.That(component,Is.Not.Null,"Missing script");
                var serialized=new SerializedObject(component);var property=serialized.GetIterator();
                while(property.NextVisible(true))if(property.propertyType==SerializedPropertyType.ObjectReference)
                    Assert.That(property.objectReferenceValue==null&&property.objectReferenceEntityIdValue!=default,Is.False,component.name+"."+property.propertyPath);
            }
        }
        [TestCase("ru")][TestCase("en")]
        public void CompactWalletExactConfirmationAndRealPurchaseFailureRetry(string locale)
        {
            GameLocalization.SetLanguage(locale);shop=ShopPanel.Ensure(view,catalog);var port=new Port(new GameSession(State(long.MaxValue),content));shop.Bind(port);
            Assert.That(shop.balance.text,Is.EqualTo(UiNumber.Format(GameNumber.FromInt64(long.MaxValue))));
            shop.walletButton.onClick.Invoke();Assert.That(shop.confirmationText.text,Does.Contain(long.MaxValue.ToString()));Assert.That(shop.confirm.gameObject.activeSelf,Is.False);
            shop.OpenPurchase("str");
            Assert.That(PurchaseText("Wallet/Balance"),Is.EqualTo(string.Format(GameLocalization.Text("shop.compact.confirm.remaining"),ShopPanel.Exact(long.MaxValue-50))));
            Assert.That(shop.confirmLabel.text,Does.Contain("50"));
            port.Fail=true;shop.confirm.onClick.Invoke();Assert.That(port.Session.QuoteShop("str").Level,Is.Zero);Assert.That(shop.confirmation.gameObject.activeSelf,Is.True);
            Assert.That(PurchaseText("Status"),Does.Contain(ShopPanel.ErrorText("SaveUnavailable")));
            port.Fail=false;shop.confirm.onClick.Invoke();shop.confirm.onClick.Invoke();Assert.That(port.Session.QuoteShop("str").Level,Is.EqualTo(1));
            Assert.That(port.Session.QuoteShop("str").Balance,Is.EqualTo(long.MaxValue-50));
            var poor=new Port(new GameSession(State(49),content));shop.Bind(poor);shop.OpenPurchase("str");Assert.That(shop.confirm.interactable,Is.False);
            Assert.That(PurchaseText("Wallet/Balance"),Is.EqualTo(string.Format(GameLocalization.Text("shop.compact.confirm.balance"),"49")));
            Assert.That(PurchaseText("Status"),Does.Contain(ShopPanel.T("Не хватает: 1","Missing: 1")));
            Assert.That(shop.statuses[0].text,Does.Contain(ShopPanel.T("Не хватает: 1","Missing: 1")));
            var max=State(49);max.Account.Shop.Strength=5;shop.Bind(new Port(new GameSession(max,content)));Assert.That(shop.buyButtons[0].interactable,Is.False);Assert.That(shop.statuses[0].text,Is.EqualTo(ShopPanel.T("Максимум","Maximum")));
        }
        [TestCase("ru")][TestCase("en")]
        public void CompactUpgradeConfirmationShowsQuotedEffectsAndRestoresStandardLayout(string locale)
        {
            GameLocalization.SetLanguage(locale);
            shop=ShopPanel.Ensure(view,catalog);
            var state=State(1000000);
            var guardian=new ContentId("E1");
            state.Account.CollectionCounters[guardian]=100;
            state.Account.CollectionClaims[guardian]=3;
            state.Account.Rewards.CollectionTiers=3;
            state.Account.Rewards.PaidCollections=3;
            var port=new Port(new GameSession(state,content));
            shop.Bind(port);
            var card=(RectTransform)shop.confirm.transform.parent;
            var cancel=card.Find("Cancel").GetComponent<Button>();
            foreach(string id in new[]{"str","vit","agi","dex","offline","carry","rare","epic","legendary","unique"})
            {
                var quote=port.QuoteShop(id);
                shop.OpenPurchase(id);
                var details=card.Find("CompactPurchaseDetails");
                Assert.That(details.gameObject.activeSelf,Is.True,id);
                Assert.That(details.Find("Socket/Product").GetComponent<Image>().sprite,Is.Not.Null,id);
                Assert.That(PurchaseText("Title"),Does.Not.StartWith("shop."),id);
                Assert.That(PurchaseText("Effect/Multiplier"),Does.Contain("→"),id);
                Assert.That(PurchaseText("Wallet/Balance"),Does.Contain(ShopPanel.Exact(quote.Balance-quote.Price)),id);
                Assert.That(shop.confirm.interactable,Is.True,id);
                if(id=="str")Assert.That(PurchaseText("Effect/Multiplier"),Does.Contain(locale=="ru"?"×1,5":"×1.5"));
                if(id=="offline")Assert.That(PurchaseText("Effect/Multiplier"),Does.Contain(locale=="ru"?" ч":" h"));
                if(id=="carry")Assert.That(PurchaseText("Effect/Multiplier"),Does.StartWith("0 →"));
                if(id=="rare"||id=="epic"||id=="legendary"||id=="unique")Assert.That(PurchaseText("Effect/Multiplier"),Does.Contain("%"));
                cancel.onClick.Invoke();
                Assert.That(shop.confirmation.gameObject.activeSelf,Is.False,id);
            }
            Assert.That(port.Calls,Is.Zero);
            shop.OpenWallet();
            Assert.That(card.Find("CompactPurchaseDetails").gameObject.activeSelf,Is.False);
            Assert.That(card.anchorMax.y-card.anchorMin.y,Is.EqualTo(.44f).Within(.001f));
        }
        [TestCase("ru")][TestCase("en")]
        public void DisabledDyeAndRecallAreAbsentWithoutLeavingRowsOrPurchaseOverlays(string locale)
        {
            GameLocalization.SetLanguage(locale);shop=ShopPanel.Ensure(view,catalog);
            var state=State(1000);state.Account.Shop.Appearance=3;state.Account.Shop.AutoPower=1;
            var port=new Port(new GameSession(state,content));shop.Bind(port);shop.SetVisible(true);Canvas.ForceUpdateCanvases();
            Assert.That(shop.cards[ShopCatalog.Products.ToList().IndexOf("appearance")].gameObject.activeSelf,Is.False,"Armor Dye card is hidden");
            Assert.That(shop.cards[ShopCatalog.Products.ToList().IndexOf("auto-power")].gameObject.activeSelf,Is.False,"Power Recall card is hidden");
            Assert.That(port.Session.ReadShop().AutoPower,Is.EqualTo(1),"Hiding the purchase row does not revoke a previously purchased Power Recall");
            Assert.That(port.Session.QuoteShop("auto-power").AutoRecallEnabled,Is.True);
            foreach(var i in new[]{"rare","epic","legendary","unique","instant-reset"}.Select(id=>ShopCatalog.Products.ToList().IndexOf(id)))Assert.That(shop.cards[i].gameObject.activeSelf,Is.True);
            foreach(var pair in new[]{new[]{"rare","epic"},new[]{"epic","legendary"},new[]{"legendary","unique"},new[]{"unique","instant-reset"}}.Select(ids=>ids.Select(id=>ShopCatalog.Products.ToList().IndexOf(id)).ToArray()))
                {
                var current=shop.cards[pair[0]].rectTransform;
                var next=shop.cards[pair[1]].rectTransform;
                float cardHeight=current.anchorMax.y-current.anchorMin.y;
                Assert.That((current.anchorMin.y-next.anchorMin.y)/cardHeight,Is.EqualTo(248f/234f).Within(.001f),
                    "Adjacent 234-unit cards have a 14-unit gap at every scroll-content height");
            }
            var confirmationWasOpen=shop.confirmation.gameObject.activeSelf;
            shop.OpenPurchase("appearance");shop.OpenPurchase("auto-power");
            Assert.That(shop.confirmation.gameObject.activeSelf,Is.EqualTo(confirmationWasOpen));
            Assert.That(port.Session.Execute(new PurchaseShopCommand("dye-direct",port.Session.ReadView().Revision,port.Session.QuoteShop("appearance"))).Reason,Is.EqualTo("ShopDisabled"));
            Assert.That(port.Session.ReadRewards().Balance,Is.EqualTo(1000));
        }
        [TestCase("ru")][TestCase("en")]
        public void RealPendingAdStatesAndUnavailablePacksHaveNoGrant(string locale)
        {
            GameLocalization.SetLanguage(locale);shop=ShopPanel.Ensure(view,catalog);
            var state=State(1000);state.Account.Advertisements.SettlementSequence=1;
            state.Account.Advertisements.Offer=new OfflineRewardOffer{Sequence=1,SettlementId="r21-offline",RunId=state.Run.RunId,AppliedCapSeconds=10800,Exp=GameNumber.FromInt64(40)};
            var port=new Port(new GameSession(state,content));shop.Bind(port);shop.OpenOffline();
            Assert.That(shop.offlineWindow.Find("Card/ExperienceTile/Amount").GetComponent<TMP_Text>().text,Does.Contain("40"));Assert.That(shop.ad.gameObject.activeSelf,Is.False);Assert.That(shop.ad.interactable,Is.False);
            port.Session.Execute(new StartAdvertisementCommand("r21-ad",port.Session.ReadView().Revision,state.Account.ProfileId,state.Run.RunId,"r21-offline",0));
            shop.RefreshView(false);Assert.That(shop.ad.interactable||shop.check.interactable||shop.abandon.interactable,Is.False);
            Assert.That(shop.offlineText.text,Does.Contain(ShopPanel.T("Проверяем награду","Checking reward")));
            string id=port.Session.ReadAdvertisements().Attempt.Id;
            port.Session.Execute(new AdvertisementCommand("r21-check",port.Session.ReadView().Revision,id,AdvertisementAction.BeginChecking));
            port.Session.Execute(new AdvertisementCommand("r21-enable",port.Session.ReadView().Revision,id,AdvertisementAction.EnableAbandon));
            shop.RefreshView(false);Assert.That(shop.check.gameObject.activeSelf||shop.abandon.gameObject.activeSelf,Is.False);
            Assert.That(shop.closeLabel.GetComponentInParent<Button>().interactable,Is.True);
            shop.closeLabel.GetComponentInParent<Button>().onClick.Invoke();
            Assert.That(shop.offlineWindow.gameObject.activeSelf,Is.False);
            shop.RefreshView(true);Assert.That(shop.offlineWindow.gameObject.activeSelf,Is.False);
            shop.packagesLabel.GetComponentInParent<Button>(true).onClick.Invoke();Assert.That(shop.confirm.gameObject.activeSelf,Is.False);
            Assert.That(shop.storefront.gameObject.activeSelf,Is.True);Assert.That(shop.storefront.GetComponentsInChildren<TMP_Text>().Any(text=>text.text=="$5"),Is.True);shop.Confirm();
            Assert.That(port.Session.ReadAdvertisements().Pending,Is.True);Assert.That(port.Session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.FromInt64(100)));
            Assert.That(port.Session.QuoteShop("str").Balance,Is.EqualTo(1000));
        }
        [TestCase("ru")][TestCase("en")]
        public void TreasuryDisplaysApprovedPricesAndClosesWithoutChangingWallet(string locale)
        {
            GameLocalization.SetLanguage(locale);
            shop=ShopPanel.Ensure(view,catalog);
            var port=new Port(new GameSession(State(1234),content));shop.Bind(port);
            var entry=view.GetComponent<UnifiedCombatHeaderLayout>().chest;
            Assert.That(entry.GetComponentInChildren<Image>().sprite,Is.Not.Null);
            entry.GetComponent<Button>().onClick.Invoke();
            Assert.That(shop.HasOpenOverlay,Is.True);
            var labels=shop.storefront.GetComponentsInChildren<TMP_Text>().Select(label=>label.text).ToArray();
            foreach(var price in new[]{"$5","$10","$20","$50","$100"})Assert.That(labels,Does.Contain(price));
            var offers=shop.storefront.Find("Card/OffersViewport/Content/Offers");
            var scroll=shop.storefront.GetComponentInChildren<ScrollRect>();
            Assert.That(scroll.vertical,Is.True);Assert.That(scroll.horizontal,Is.False);
            Assert.That(scroll.content.rect.height,Is.GreaterThan(scroll.viewport.rect.height));
            var daily=scroll.content.Find("FreeCrystals");
            Assert.That(scroll.content.rect.height,Is.EqualTo(956));
            Assert.That(daily.Find("Achievements"),Is.Null);
            var timer=daily.Find("DailyResetTimer").GetComponent<TMP_Text>();
            Assert.That(timer.text,Is.EqualTo(GameLocalization.Text("daily.utc")));
            port.SecondsUntilDailyReset=86400;
            shop.RefreshView(false);
            Assert.That(timer.text,Does.EndWith("24:00:00"));
            port.SecondsUntilDailyReset=86399;
            shop.RefreshView(false);
            Assert.That(timer.text,Does.EndWith("23:59:59"));
            var free=(RectTransform)daily.Find("DailyFree");var video=(RectTransform)daily.Find("DailyAdvertisement");
            Assert.That(free.anchoredPosition.y,Is.EqualTo(video.anchoredPosition.y));
            Assert.That(video.anchoredPosition.x,Is.GreaterThan(free.anchoredPosition.x+free.rect.width));
            port.Rewards.LoginEligible=true;
            port.Available=true;
            shop.RefreshView(false);
            var freeDot=free.Find("DailyRewardNotification");
            var videoDot=video.Find("DailyRewardNotification");
            Assert.That(freeDot.gameObject.activeSelf&&videoDot.gameObject.activeSelf,Is.True);
            port.Rewards.LoginClaimed=true;
            shop.RefreshView(false);
            Assert.That(freeDot.gameObject.activeSelf,Is.False);
            Assert.That(videoDot.gameObject.activeSelf,Is.True);
            Canvas.ForceUpdateCanvases();
            foreach(var tile in new[]{free,video})
            {
                var icon=tile.Find("Crystals").GetComponent<Image>();
                using(var mesh=new VertexHelper())
                {
                    typeof(Image).GetMethod("OnPopulateMesh",BindingFlags.Instance|BindingFlags.NonPublic,
                        null,new[]{typeof(VertexHelper)},null).Invoke(icon,new object[]{mesh});
                    var vertices=new System.Collections.Generic.List<UIVertex>();
                    mesh.GetUIVertexStream(vertices);
                    Assert.That(vertices,Is.Not.Empty);
                    var rect=icon.rectTransform;
                    var imageToTile=Matrix4x4.TRS(rect.localPosition,rect.localRotation,rect.localScale);
                    var x=vertices.Select(vertex=>imageToTile.MultiplyPoint3x4(vertex.position).x).ToArray();
                    Assert.That(x.Max()-x.Min(),Is.GreaterThan(0),tile.name);
                    Assert.That((x.Min()+x.Max())*.5f,Is.EqualTo(tile.rect.center.x).Within(.01f),tile.name);
                }
            }
            var small=(RectTransform)offers.Find("Offer_shards");
            var second=(RectTransform)offers.Find("Offer_pouch");
            var last=(RectTransform)offers.Find("Offer_coffer");
            Assert.That(second.anchoredPosition.x-small.anchoredPosition.x-small.rect.width,Is.GreaterThanOrEqualTo(12));
            Assert.That(last.rect.width,Is.EqualTo(small.rect.width*2+12));
            foreach(var pair in new[]{(small,"Quantity",31f),(small,"Unit",13f),(small,"Name",16f),
                (small,"Price/Amount",22f),(last,"Quantity",38f),(last,"Name",23f)})
            {
                var text=pair.Item1.Find(pair.Item2).GetComponent<TMP_Text>();
                Assert.That(text.enableAutoSizing,Is.False);
                Assert.That(text.fontSize,Is.EqualTo(pair.Item3));
            }
            Assert.That(shop.confirmCrystal.transform.parent,Is.SameAs(shop.confirm.transform));
            var controls=shop.storefront.GetComponentsInChildren<Button>(true);
            controls.Single(button=>button.name=="BundleOffers").onClick.Invoke();
            Assert.That(scroll.content.Find("FreeCrystals"),Is.Null,"Daily rewards belong only to the Crystals tab");
            Assert.That(scroll.content.rect.height*scroll.content.localScale.y,Is.EqualTo(644).Within(.01f));
            Assert.That(shop.storefront.GetComponentsInChildren<TMP_Text>().Any(label=>label.text=="$40"),Is.True);
            var pass=shop.storefront.GetComponentsInChildren<Image>().Single(image=>image.name=="Offer_ad-shield");
            Assert.That(pass.GetComponentsInChildren<Image>().Single(image=>image.name=="Illustration").sprite,Is.Not.Null);
            Assert.That(pass.GetComponentsInChildren<TMP_Text>().Select(label=>label.text),Does.Contain("$20"));
            Assert.That(pass.GetComponentsInChildren<TMP_Text>().Select(label=>label.text),Does.Contain(locale=="ru"?"Навсегда":"Permanent"));
            Assert.That(pass.GetComponentInChildren<Button>().interactable,Is.False);

            shop.storefront.GetComponentsInChildren<Button>(true).Single(button=>button.name=="CloseStore").onClick.Invoke();
            Assert.That(shop.HasOpenOverlay,Is.False);
            Assert.That(port.Calls,Is.Zero);Assert.That(port.QuoteShop("str").Balance,Is.EqualTo(1234));
        }
        [Test]public void RuntimeRebuildRebindAndStaleQuoteUseProductionCommand()
        {
            shop=ShopPanel.Ensure(view,catalog);var state=State(1000);var port=new Port(new GameSession(state,content));shop.Bind(port);
            var old=shop.window;UnityEngine.Object.DestroyImmediate(old.gameObject);shop=ShopPanel.Ensure(view,catalog);
            for(int i=0;i<3;i++)ShopPanel.Ensure(view,catalog).Bind(port);
            Assert.That(view.panel.parent.GetComponentsInChildren<ScrollRect>(true).Count(s=>s.content==shop.shopContent),Is.EqualTo(1));
            shop.buyButtons[0].onClick.Invoke();
            var changed=new ShopCatalog("r21-stale",new long[]{60,100,200,400,800},new long[]{10,20,30,100,200},new long[]{200,2000},new[]{3,4,6,8,10,12},3,2);
            port.Session=new GameSession(state,content,shopCatalog:changed);shop.confirm.onClick.Invoke();
            Assert.That(port.Calls,Is.EqualTo(1));Assert.That(shop.confirmation.gameObject.activeSelf,Is.True);Assert.That(port.Session.QuoteShop("str").Level,Is.Zero);
            Assert.That(PurchaseText("Status"),Does.Contain(ShopPanel.ErrorText("StaleShopQuote")));
            Assert.That(shop.confirmLabel.text,Does.Contain("60"));
            shop.confirm.onClick.Invoke();Assert.That(port.Calls,Is.EqualTo(2));Assert.That(port.Session.QuoteShop("str").Balance,Is.EqualTo(940));Assert.That(port.Session.QuoteShop("str").Level,Is.EqualTo(1));
        }
    }
}
