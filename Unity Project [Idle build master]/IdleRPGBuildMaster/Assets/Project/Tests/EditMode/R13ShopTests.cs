using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using IBM.Authoring;
using IBM.Presentation.UI;
using IBM.Presentation;
using System.Reflection;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
namespace IBM.Tests.EditMode
{
    public sealed class R13ShopTests
    {
        BalanceCatalog balance;ContentCatalog content;
        [SetUp]public void Setup(){balance=R10Fixture.Balance();content=R10Fixture.Content(balance);}
        GameState State(long crystals=10000){var s=R10Fixture.State(content,GameNumber.FromInt64(100));s.Account.Rewards.Balance=crystals;return s;}
        GameSession Session(long crystals=10000)=>new GameSession(State(crystals),content);
        PurchaseShopCommand Buy(GameSession s,string id,ShopQuote q=null)=>new PurchaseShopCommand(Guid.NewGuid().ToString(),s.ReadView().Revision,q??s.QuoteShop(id));
        [TestCase("rare",100L)][TestCase("epic",400L)][TestCase("legendary",1600L)][TestCase("auto-power",100L)]
        public void ExtraPermanentUpgradeChargesExactlyOnce(string product,long cost)
        {
            var s=Session();var quote=s.QuoteShop(product);
            Assert.That(quote.Price,Is.EqualTo(cost));
            Assert.That(s.Execute(new PurchaseShopCommand("extra",s.ReadView().Revision,quote)).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(s.QuoteShop(product).Balance,Is.EqualTo(quote.Balance-cost));
            Assert.That(s.QuoteShop(product).Max,Is.True);
            Assert.That(s.Execute(new PurchaseShopCommand("again",s.ReadView().Revision,quote)).Status,Is.EqualTo(CommandStatus.Rejected));
            Assert.That(s.QuoteShop(product).Balance,Is.EqualTo(quote.Balance-cost));
        }
        [Test]public void CrystalSpendingClaimsSurviveReloadAndNeverCountRewardOrRejectedPurchase()
        {
            var session=Session();
            var quote=session.QuoteShop("rare");
            Assert.That(session.Execute(Buy(session,"rare",quote)).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.Execute(Buy(session,"rare",quote)).Status,Is.EqualTo(CommandStatus.Rejected));
            Assert.That(session.Execute(new ClaimCollectionCommand("claim1",session.ReadView().Revision,CollectionRules.SpendingId,1)).Status,Is.EqualTo(CommandStatus.Applied));
            var codec=new UnityJsonSaveCodec();
            session=new GameSession(codec.Decode(codec.Encode(session.CaptureAtSafePoint(),content),content,R10Fixture.Versions),content);
            Assert.That(session.ReadRewards().CrystalsSpent,Is.EqualTo(100));
            Assert.That(session.ReadRewards().Balance,Is.EqualTo(9915));
            Assert.That(session.Execute(new ClaimCollectionCommand("again",session.ReadView().Revision,CollectionRules.SpendingId,1)).Status,Is.EqualTo(CommandStatus.Rejected));
            Assert.That(session.Execute(new ClaimCollectionCommand("early",session.ReadView().Revision,CollectionRules.SpendingId,2)).Status,Is.EqualTo(CommandStatus.Rejected));
        }
        [Test]public void LastSpendingTierAddsPermanentGuaranteedGearSlot()
        {
            var state=State();
            state.Account.Rewards.CrystalsSpent=10000;
            var session=new GameSession(state,content);
            for(int tier=1;tier<=CollectionRules.Find(CollectionRules.SpendingId).Thresholds.Count;tier++)
                Assert.That(session.Execute(new ClaimCollectionCommand("tier"+tier,session.ReadView().Revision,CollectionRules.SpendingId,tier)).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(CarryoverRules.Capacity(session.CaptureAtSafePoint()),Is.EqualTo(1));
        }
        [Test] public void RecallSwitchIsFreeAndRejectsARepeatedOrOutdatedSettingQuote()
        {
            var s=Session();s.Execute(Buy(s,"auto-power"));
            var on=s.QuoteShop("auto-power");Assert.That(on.AutoRecallEnabled,Is.True);
            Assert.That(s.Execute(Buy(s,"auto-power",on)).Status,Is.EqualTo(CommandStatus.Applied));
            var off=s.QuoteShop("auto-power");Assert.That(off.AutoRecallEnabled,Is.False);Assert.That(off.Balance,Is.EqualTo(on.Balance));
            Assert.That(s.Execute(Buy(s,"auto-power",on)).Status,Is.EqualTo(CommandStatus.Rejected));
            Assert.That(s.Execute(Buy(s,"auto-power",off)).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(s.Execute(Buy(s,"auto-power",on)).Status,Is.EqualTo(CommandStatus.Rejected));
        }
        [TestCase("str")][TestCase("vit")][TestCase("agi")][TestCase("dex")][TestCase("offline")]
        public void WholeLinePricesAndDurableLevelReceipt(string id)
        {
            var s=Session();var quote=s.QuoteShop(id);long total=0;
            for(int i=0;i<5;i++){Assert.That(s.QuoteShop(id).Price,Is.EqualTo((id=="offline"?new long[]{10,20,30,100,200}:new long[]{50,100,200,400,800})[i]));total+=s.QuoteShop(id).Price;Assert.That(s.Execute(Buy(s,id)).Status,Is.EqualTo(CommandStatus.Applied));}
            Assert.That(s.QuoteShop(id).After,Is.EqualTo(id=="offline"?"12":"7.59375"));
            Assert.That(s.ReadRewards().Balance,Is.EqualTo(10000-total));Assert.That(total,Is.EqualTo(id=="offline"?360:1550));
            Assert.That(s.QuoteShop(id).Max,Is.True);
            for(int i=0;i<1025;i++)s.Execute(new SetAutoPushCommand("evict"+i,s.ReadView().Revision,false));
            var codec=new UnityJsonSaveCodec();s=new GameSession(codec.Decode(codec.Encode(s.CaptureAtSafePoint(),content),content,R10Fixture.Versions),content);
            Assert.That(s.Execute(Buy(s,id,quote)).Reason,Is.EqualTo("ShopAlreadyApplied"));Assert.That(s.ReadRewards().Balance,Is.EqualTo(10000-total));
        }
        [TestCase(49L,false)][TestCase(50L,true)][TestCase(long.MaxValue,true)]
        public void ExactLongBoundaryAndRollback(long amount,bool success)
        {
            var s=Session(amount);var c=Buy(s,"str");
            if(success){Assert.Throws<IOException>(()=>s.ExecutePersisted(c,_=>throw new IOException(),balance));Assert.That(s.ReadRewards().Balance,Is.EqualTo(amount));}
            Assert.That(s.Execute(c).Status,Is.EqualTo(success?CommandStatus.Applied:CommandStatus.Rejected));
            Assert.That(s.ReadRewards().Balance,Is.EqualTo(success?amount-50:amount));
        }
        [Test]public void CarryRequiresClaimAndCostsTwoHundredThenTwoThousand()
        {
            var state=State();var s=new GameSession(state,content);Assert.That(s.Execute(Buy(s,"carry")).Reason,Is.EqualTo("ShopLocked"));
            state.Account.CollectionCounters[new ContentId("C002")]=1000000;state.Account.CollectionClaims[new ContentId("C002")]=3;
            s=new GameSession(state,content);Assert.That(s.QuoteShop("carry").Price,Is.EqualTo(200));s.Execute(Buy(s,"carry"));Assert.That(s.QuoteShop("carry").Price,Is.EqualTo(2000));s.Execute(Buy(s,"carry"));Assert.That(s.ReadShop().Carry,Is.EqualTo(2));
        }
        [Test]public void CatalogChangeRequiresReconfirmation()
        {
            var q=Session().QuoteShop("str");var catalog=new ShopCatalog("changed",new long[]{60,100,200,400,800},new long[]{10,20,30,100,200},new long[]{200,2000},new[]{3,4,6,8,10,12},3,2);
            var s=new GameSession(State(),content,shopCatalog:catalog);Assert.That(s.Execute(Buy(s,"str",q)).Reason,Is.EqualTo("StaleShopQuote"));Assert.That(s.ReadRewards().Balance,Is.EqualTo(10000));
        }
        [Test]public void DepartureFreezesCapAndRejectsPurchasesUntilSettlement()
        {
            var s=Session();s.MarkOfflineDeparture(new DateTime(2026,10,31,0,0,0,DateTimeKind.Utc));Assert.That(s.CaptureAtSafePoint().Offline.FrozenCapSeconds,Is.EqualTo(10800));Assert.That(s.Execute(Buy(s,"offline")).Reason,Is.EqualTo("OfflineSettlementRequired"));
            var fresh=Session();fresh.Execute(Buy(fresh,"offline"));fresh.MarkOfflineDeparture(DateTime.UtcNow);Assert.That(fresh.CaptureAtSafePoint().Offline.FrozenCapSeconds,Is.EqualTo(14400));
        }
        [Test]public void VitalityPurchasePreservesAbsoluteHpAndCombatProgress()
        {
            var state=State();var combat=new CatalogEncounterFactory(content,balance,0,1).Prepare(state).Combat;
            state=new GameState(state.Account,state.Run,combat,state.Versions,state.Random,state.Offline);
            var hero=combat.Actors.Single(a=>a.IsHero);hero.Hp=hero.MaxHp.Divide(GameNumber.FromInt64(4));
            var session=new GameSession(state,content);var transition=new CombatBuildTransition(new CatalogHeroStatSnapshotProvider(content,balance),new RelativeCombatClockAdjustment(balance,0,1));
            Assert.That(session.Execute(Buy(session,"vit"),equipmentTransition:transition).Status,Is.EqualTo(CommandStatus.Applied));
            var after=session.CaptureAtSafePoint();var current=after.Combat.Actors.Single(a=>a.IsHero);Assert.That(current.MaxHp.CompareTo(hero.MaxHp),Is.Positive);Assert.That(current.Hp,Is.EqualTo(hero.Hp));Assert.That(after.Combat.Time,Is.EqualTo(combat.Time));Assert.That(after.Run.PurchasedStats,Is.Empty);
        }
        [TestCase(SaveWriteStage.BeforePublish)][TestCase(SaveWriteStage.AfterPublish)]
        public void PurchaseAndAdRewardUseVerifiedGeneration(SaveWriteStage stage)
        {
            string directory=Path.Combine(Path.GetTempPath(),"ibm-r13-"+Guid.NewGuid().ToString("N"));bool armed=false;
            try
            {
                var saves=new SaveCoordinator(new UnityJsonSaveCodec(),new FileSaveStore(directory,(at,path)=>{if(armed&&at==stage)throw new IOException();}),content,R10Fixture.Versions);
                var session=Session();saves.Save(session);var command=Buy(session,"str");armed=true;
                if(stage==SaveWriteStage.BeforePublish)Assert.Throws<IOException>(()=>session.ExecutePersisted(command,saves.SaveSnapshot,balance));else Assert.That(session.ExecutePersisted(command,saves.SaveSnapshot,balance).Status,Is.EqualTo(CommandStatus.Applied));
                armed=false;session=new GameSession(saves.RestoreOrThrow(),content);session.ExecutePersisted(command,saves.SaveSnapshot,balance);Assert.That(session.ReadShop().Strength,Is.EqualTo(1));Assert.That(session.ReadRewards().Balance,Is.EqualTo(9950));
                var state=session.CaptureAtSafePoint();state.Account.Advertisements.SettlementSequence=1;state.Account.Advertisements.Offer=new OfflineRewardOffer{Sequence=1,SettlementId="paid",RunId=state.Run.RunId,Exp=GameNumber.FromInt64(40),AppliedCapSeconds=10800};session=new GameSession(state,content);
                session.ExecutePersisted(new StartAdvertisementCommand("ad",session.ReadView().Revision,state.Account.ProfileId,state.Run.RunId,"paid",0),saves.SaveSnapshot,balance);
                var reward=new AdvertisementCommand("reward",session.ReadView().Revision,session.ReadAdvertisements().Attempt.Id,AdvertisementAction.Resolve,AdvertisementOutcome.VerifiedSuccess);armed=true;
                if(stage==SaveWriteStage.BeforePublish)Assert.Throws<IOException>(()=>session.ExecutePersisted(reward,saves.SaveSnapshot,balance));else Assert.That(session.ExecutePersisted(reward,saves.SaveSnapshot,balance).Status,Is.EqualTo(CommandStatus.Applied));
                armed=false;session=new GameSession(saves.RestoreOrThrow(),content);session.ExecutePersisted(reward,saves.SaveSnapshot,balance);Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.FromInt64(180)));
            }
            finally{if(Directory.Exists(directory))Directory.Delete(directory,true);}
        }
        [TestCase(3,false)][TestCase(3,true)][TestCase(4,false)][TestCase(4,true)]
        public void SupportedMigrationPreservesProfileAndFrozenLegacyAbsence(int schema,bool suspended)
        {
            var s=State();if(suspended){var session=new GameSession(s,content);session.MarkOfflineDeparture(DateTime.UtcNow);s=session.CaptureAtSafePoint();}
            R10Fixture.Set(s.Account,"ResetTuningHash",ResetTuning.LegacyHash);var old=new GameState(s.Account,s.Run,s.Combat,new VersionStamp(schema,2,2,1,"first-location-v1"),s.Random,s.Offline);
            // This fixture exercises the historical R14 adapter, whose target is Schema 6 / Rules 3.
            var target=new VersionStamp(6,3,2,1,"first-location-v1");
            var codec=new UnityJsonSaveCodec(new CarrySaveCompatibility(content));var loaded=codec.Decode(codec.Encode(old,content),content,target);
            Assert.That(loaded.Versions.Schema,Is.EqualTo(6));Assert.That(loaded.RequiresVerifiedMigration,Is.True);Assert.That(loaded.Account.ProfileId,Is.EqualTo(s.Account.ProfileId));Assert.That(loaded.Run.Exp,Is.EqualTo(s.Run.Exp));Assert.That(loaded.Offline.FrozenCapSeconds,Is.EqualTo(suspended?21600:10800));Assert.That(loaded.Account.Shop.Strength,Is.Zero);
        }
        [Test]public void AuthoredCatalogAndStatSourcesAgree()
        {
            var catalog=Resources.Load<ShopCatalogAsset>("ShopCatalog").Compile();Assert.That(catalog.Signature,Is.EqualTo(ShopCatalog.Baseline.Signature));
            var s=Session();s.Execute(Buy(s,"vit"));var state=s.CaptureAtSafePoint();var stats=new CatalogHeroStatSnapshotProvider(content,balance);var before=State();Assert.That(stats.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Vitality,state.Account),Is.EqualTo(stats.ResolvePrimary(before.Run,before.Combat,PrimaryStatKind.Vitality,before.Account).Multiply(GameNumber.FromInt64(3)).Divide(GameNumber.FromInt64(2))));
            Assert.That(state.Run.PurchasedStats,Is.Empty);var parameters=stats.ReadPrimaryParameters(state.Run,state.Combat,state.Account);Assert.That(parameters.Count,Is.EqualTo(4));
        }
        [TestCase("ru")][TestCase("en")]
        public void EditableShopShowsStrengthConfirmationAndNoAvailableProductionAd(string language)
        {
            string old=GameLocalization.Language;var root=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab"));
            try
            {
                GameLocalization.SetLanguage(language);
                var view=root.GetComponentInChildren<HeroScreenView>(true);
                var p=root.GetComponentInChildren<HeroScreenPresenter>(true);
                var shop=ShopPanel.Ensure(view,p.catalog);
                shop.Bind(new Port(Session()));
                Assert.That(shop.buyButtons.Length,Is.EqualTo(ShopCatalog.Products.Count));
                shop.OpenPurchase("str");
                Assert.That(shop.confirmation.gameObject.activeSelf,Is.True);
                Assert.That(shop.confirmLabel.text,Does.Contain("50"));
                var balanceText=shop.confirm.transform.parent.Find("CompactPurchaseDetails/Wallet/Balance").GetComponent<TMPro.TMP_Text>();
                Assert.That(balanceText.text,Is.EqualTo(string.Format(GameLocalization.Text("shop.compact.confirm.remaining"),"9950")));
                Assert.That(shop.ad.interactable,Is.False);
                Assert.That(shop.collections,Is.Not.Null);
            }
            finally{GameLocalization.SetLanguage(old);UnityEngine.Object.DestroyImmediate(root);}
        }
        sealed class Port:IShopScreenPort
        {readonly GameSession s;public Port(GameSession s){this.s=s;}public ShopQuote QuoteShop(string id)=>s.QuoteShop(id);public CommandResult BuyShop(ShopQuote q)=>s.Execute(new PurchaseShopCommand(Guid.NewGuid().ToString(),s.ReadView().Revision,q));public AdvertisementRewards ReadAdvertisements()=>s.ReadAdvertisements();public bool AdAvailable=>false;public string AdError=>null;public void StartOfflineAd(){}public void CheckAd(){}public void AbandonAd(){}public CommandResult ClaimOfflineReward(long sequence)=>s.Execute(new ClaimOfflineRewardCommand(Guid.NewGuid().ToString(),s.ReadView().Revision,sequence));}
        sealed class Store:ISaveStore
        {public bool Fail;public readonly List<byte[]> Saved=new List<byte[]>();public IReadOnlyList<byte[]> ReadCandidatesNewestFirst()=>Saved.AsEnumerable().Reverse().ToArray();public void Commit(byte[] bytes){if(Fail)throw new IOException();Saved.Add(bytes);}}
        [Test]public void ActualRootNavigationAndPurchaseUiWaitForConfirmedSave()
        {
            var root=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab");var go=new GameObject("R13 isolated root");go.SetActive(false);
            try
            {
                var game=go.AddComponent<GameRoot>();R10Fixture.Set(game,"Session",Session());R10Fixture.Set(game,"Content",content);R10Fixture.Set(game,"Balance",balance);var store=new Store();typeof(GameRoot).GetField("_saves",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(game,new SaveCoordinator(new UnityJsonSaveCodec(),store,content,R10Fixture.Versions));R10Fixture.TickSave(game,0);game.InitializeAdvertisements();
                var presenter=root.GetComponentInChildren<HeroScreenPresenter>(true);presenter.combatFeedback=null;presenter.settingsRuntime=null;typeof(HeroScreenPresenter).GetMethod("Awake",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(presenter,null);
                var port=(IHeroScreenPort)Activator.CreateInstance(typeof(IHeroScreenPort).Assembly.GetType("IBM.Presentation.UI.HeroScreenPort"),new object[]{game});presenter.Bind(port);var shop=presenter.view.GetComponent<ShopPanel>();
                presenter.view.tabs[4].onClick.Invoke();Assert.That(presenter.SelectedTab,Is.EqualTo((int)GameplayPanel.Shop));Assert.That(shop.window.gameObject.activeSelf,Is.True);presenter.SelectTab(0);presenter.view.crystals.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();Assert.That(presenter.view.dialog.transform.parent.Find("RewardsOverlay").gameObject.activeSelf,Is.True);
                shop.OpenPurchase("str");shop.Confirm();Assert.That(store.Saved,Is.Empty);R10Fixture.TickSave(game,5);Assert.That(shop.confirmation.gameObject.activeSelf,Is.False);Assert.That(game.ReadConfirmedShopQuote("str").Level,Is.EqualTo(1));Assert.That(game.ReadConfirmedShopQuote("str").Balance,Is.EqualTo(9950));
                var saved=new UnityJsonSaveCodec().Decode(store.Saved.Last(),content,R10Fixture.Versions);Assert.That(saved.Account.Shop.Strength,Is.EqualTo(1));Assert.That(saved.Account.Rewards.Balance,Is.EqualTo(9950));
            }
            finally{PrefabUtility.UnloadPrefabContents(root);UnityEngine.Object.DestroyImmediate(go);}
        }
    }
}
