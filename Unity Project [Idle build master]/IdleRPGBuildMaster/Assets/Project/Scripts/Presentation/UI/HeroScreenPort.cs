using System;
using IBM.Application;
using IBM.Domain;
namespace IBM.Presentation.UI
{
    public interface IHeroScreenPort
    {
        HeroScreenData Read(int mode);
        CommandResult Buy(PrimaryStatKind stat,long count);
        CommandResult AutoPush(bool value);
        CommandResult Choose(string id);
    }
    // Only this adapter knows the composition root; Views never receive GameSession.
    public interface ICombatFeedbackPort{event Action<CombatTimelineResult> CombatAdvanced;}
    public interface IDeferredPurchasePort{event Action<CommandResult> PurchaseCompleted;}
    public interface IStatBatchPurchasePort{CommandResult BuyBatch(PrimaryStatKind stat,int batch);PrimaryStatKind? PendingStatPurchase{get;}}
    public interface IContextualPowerChoicePort{CommandResult Choose(string contextId,string id);}
    public interface IPowersBrowserScreenPort{PowersBrowserScreenData ReadPowersBrowser();}
    public interface ISkinContentPort
    {
        System.Collections.Generic.IReadOnlyList<SkinContentView> ReadSkinContent();
        SkinOwnershipView ReadSkins();
        SkinWardrobeData ReadWardrobe();
        bool HasUnseenSkins { get; }
        CommandResult EquipSkin(ContentId id);
        CommandResult MarkSkinViewed(ContentId id);
    }
    public interface ISeasonContentPort
    {
        System.Collections.Generic.IReadOnlyList<SeasonContentView> ReadSeasonContent();
        DateTime? ConfirmedSeasonUtc { get; }
    }
    internal interface IHeroHudPort { HeroScreenData ReadHud(int mode); }
    internal sealed class HeroScreenPort : IBundleStorePort,IHardResetPort,IDeveloperGiftPort,IEquipmentInspectionPort,IUiAnalyticsPort, IResetAnalyticsPort, IAutoSellSettingsPort, IHeroHudPort, INoAdsStorePort,ICarryScreenPort,IRewardsScreenPort,IRewardsProgressPort,IDailyRewardCountdownPort,IHeroScreenPort,IHeroRevivePort,ICombatBoostPort, IEquipmentScreenPort,IEquipmentPreviewPort,ICollectionsScreenPort,ICombatFeedbackPort,IEquipmentDecisionPort,IContextualPowerChoicePort,IPowersBrowserScreenPort,ISkinContentPort,ISeasonContentPort,IResetScreenPort,IResetUpgradeRefundPort,IResetPreparationScreenPort,IResetRunOptionsPort,IWorldScreenPort,IDeferredPurchasePort,IStatBatchPurchasePort,IAdPrivacyOptionsPort
    {
        private readonly GameRoot root;
        public void ViewShown(string current,string previous)=>root.Analytics?.ObserveView(current,previous,"navigation");
        public void ResetPreviewShown(ResetPreparationData data,System.Collections.Generic.IReadOnlyList<string> selected)=>root.NotifyResetPreview(data,selected);
        public bool OwnsNoAds=>root.OwnsNoAds;
        public bool OwnsBundle(string productId)=>root.OwnsBundle(productId);
        public bool CanBuyBundle(string productId)=>root.CanBuyBundle(productId);
        public string BundleCheckoutError=>root.BundleCheckoutError;
        public System.Threading.Tasks.Task BuyBundle(string productId)=>root.BuyBundle(productId);
        public bool CanBuyCrystalPack(string productId)=>root.CanBuyCrystalPack(productId);
        public void BuyCrystalPack(string productId)=>root.BuyCrystalPack(productId);
        public string RealMoneyPrice(string productId)=>root.RealMoneyPrice(productId);
        public HardResetQuote QuoteHardReset()=>root.QuoteHardReset();
        public CommandResult ConfirmHardReset(HardResetQuote quote)=>root.ConfirmHardReset(quote);
        public bool AdPrivacyOptionsRequired=>root.AdPrivacyOptionsRequired;
        public bool AdPrivacyOptionsBusy=>root.AdPrivacyOptionsBusy;
        public void ShowAdPrivacyOptions()=>root.ShowAdPrivacyOptions();
        public bool CanBuyNoAds=>root.Billing?.CanPurchase==true && root.NoAdsProductAvailable;
        public bool CanRestoreNoAds=>root.Billing?.CanRestore==true;
        public string NoAdsError=>root.Billing?.Error;
        public void BuyNoAds(){if(CanBuyNoAds)_=root.Billing.Request(false);}
        public void RestoreNoAds(){if(CanRestoreNoAds)_=root.Billing.Request(true);}
        public CommandResult SetAutoSellLevel(int level)=>root.SetAutoSellLevel(level);
        public ShopQuote QuoteShop(string id)=>root.ReadConfirmedShopQuote(id);
        public CommandResult BuyShop(ShopQuote quote)=>root.BuyShop(quote);
        public AdvertisementRewards ReadAdvertisements()=>root.ReadConfirmedAdvertisements();
        public bool AdAvailable=>AdAvailableFor("offline.exp");
        public bool CarryAdAvailable=>AdAvailableFor("reset.carry");
        public bool RefundAdAvailable=>AdAvailableFor(RefundResetUpgradesCommand.AdPlacement);
        public bool CombatBoostAdAvailable=>AdAvailableFor(CombatBoostRules.Placement);
        bool AdAvailableFor(string placement)=>root.Advertisements?.AvailableFor(placement)==true;
        public string AdError=>root.Advertisements?.Error;
        public string ReviveTarget=>root.Session?.ReviveOfferTarget;
        public bool ReviveAvailable=>ReviveTarget!=null && AdAvailableFor("combat.revive") &&
            !root.Advertisements.Busy && !root.ReadConfirmedAdvertisements().Pending;
        public long CrystalBalance=>ReadRewards().Balance;
        public bool AdvertisementBusy=>root.Advertisements?.Busy==true;
        public CommandResult RefundResetUpgrades(string runId)=>
            Execute(new RefundResetUpgradesCommand(Guid.NewGuid().ToString("N"),root.CommandRevision,runId));
        public void StartResetRefundAdvertisement()=>root.StartResetRefundAdvertisement();
        public void StartReviveAdvertisement()=>root.StartReviveAdvertisement();
        public long CombatBoostExpiresUtcTicks=>root.Session?.CombatBoostExpiresUtcTicks??0;
        public long CombatBoostUtcTicks=>DateTime.UtcNow.Ticks;
        public bool CombatBoostBusy=>root.Advertisements?.Busy==true;
        public void StartCombatBoostAdvertisement()=>root.StartCombatBoostAdvertisement();
        public CommandResult SelectCarry(string run,ulong item,bool selected)=>root.Execute(new CarrySelectionCommand(Guid.NewGuid().ToString("N"),root.CommandRevision,run,item,selected));public void StartCarryAd()=>root.StartCarryAdvertisement();public void StartOfflineAd()=>root.StartOfflineAdvertisement();
        public void CheckAd(){if(root.Advertisements!=null)_=root.Advertisements.Reconcile();}
        public void AbandonAd()=>root.Advertisements?.Abandon();
        public CommandResult ClaimOfflineReward(long sequence)=>root.ClaimOfflineReward(sequence);
        public AccountRewards ReadRewards()=>root.ReadConfirmedRewards();
        public CommandResult ClaimDeveloperGift()=>Execute(new ClaimDeveloperGiftCommand(Guid.NewGuid().ToString("N"),root.CommandRevision));
        public long DisplayActiveTicks=>root.Rewards==null?ReadRewards().ActiveTicks:root.Rewards.DisplayActiveTicks;
        public long? SecondsUntilDailyReset=>root.Rewards?.SecondsUntilDailyReset;
        public string RewardsError=>root.Rewards?.Error;
        public bool RewardsBusy=>root.Rewards?.Busy??false;
        public void ClaimDaily(int kind)=>root.Rewards?.Claim(kind);
        public void CheckRewardTime()=>root.Rewards?.RefreshTime();
        public HeroScreenPort(GameRoot value) { root=value; }
        public event Action<CommandResult> PurchaseCompleted{add{root.PurchaseCompleted+=value;}remove{root.PurchaseCompleted-=value;}}
        public CommandResult BuyBatch(PrimaryStatKind stat,int batch)=>root.BuyStatBatch(stat,batch);
        public PrimaryStatKind? PendingStatPurchase=>root.PendingStatPurchase;
        public WorldScreenData ReadWorld()=>root.Session.ReadWorldScreen();
        public CommandResult FarmWorld(string run,string current,string stage)=>root.FarmStage(run,current,stage);
        public event Action<CombatTimelineResult> CombatAdvanced{add{root.CombatPresented+=value;}remove{root.CombatPresented-=value;}}
        public HeroScreenData ReadHud(int mode) => root.Session.ReadHeroHud(root.Balance, mode);
        public HeroScreenData Read(int mode)=>root.Session.ReadHeroScreen(root.Balance,mode);
        public PowersBrowserScreenData ReadPowersBrowser()=>root.Session.ReadPowersBrowser();
        public System.Collections.Generic.IReadOnlyList<SkinContentView> ReadSkinContent()=>root.Session.ReadSkinContent();
        public DateTime? ConfirmedSeasonUtc => root.Rewards?.ConfirmedUtcNow;
        public SkinOwnershipView ReadSkins()=>root.Session.ReadSkins();
        public SkinWardrobeData ReadWardrobe() => root.Session.ReadSkinWardrobe();
        public bool HasUnseenSkins => root.Session.HasUnseenSkins;
        public CommandResult EquipSkin(ContentId id) => Execute(new EquipSkinCommand(Guid.NewGuid().ToString("N"),root.CommandRevision,id));
        public CommandResult MarkSkinViewed(ContentId id) => Execute(new MarkSkinViewedCommand(Guid.NewGuid().ToString("N"),root.CommandRevision,id));
        public System.Collections.Generic.IReadOnlyList<SeasonContentView> ReadSeasonContent()=>root.Session.ReadSeasonContent();
        public ResetScreenSnapshot ReadResetScreen()=>root.Session.ReadResetScreen();
        public ResetPreparationData ReadResetPreparation()=>root.Session.ReadResetPreparation(root.Balance);
        public System.Collections.Generic.IReadOnlyList<RunOptionView> ReadRunOptions()=>root.Session.ReadRunOptions();
        public ResetResultData ReadResetResult()=>root.Session.ReadResetResult(root.Balance);
        public CommandResult ConfirmReset(string run,string context,System.Collections.Generic.IReadOnlyList<string> powers)
        {var ids=new System.Collections.Generic.List<ContentId>();foreach(var id in powers)ids.Add(new ContentId(id));return root.ConfirmReset(run,context,ids);}
        public CommandResult ConfirmReset(string run,string context,System.Collections.Generic.IReadOnlyList<string> powers,string rulesetId,string revision)
        {var ids=new System.Collections.Generic.List<ContentId>();foreach(var id in powers)ids.Add(new ContentId(id));return root.ConfirmReset(run,context,ids,rulesetId,revision);}
        public CommandResult CloseResetResult(string receipt)=>root.AcknowledgeResetResult(receipt);
        public void SetResetConfirmationPaused(bool paused)=>root.SetResetConfirmationPaused(paused);
        public CommandResult PurchaseResetUpgrade(string runId,string id,int batch,int expectedLevel)=>
            Execute(new PurchaseResetUpgradeCommand(Guid.NewGuid().ToString("N"),root.CommandRevision,runId,id,batch,expectedLevel));
        public EquipmentQueueData ReadEquipmentQueue()
        {
            var data=root.Session.ReadPendingEquipment(root.Balance);
            return new EquipmentQueueData(data.ContextId,data.Count,data.Candidate==null?null:new EquipmentSwapData(data.Current,data.Candidate,data.SaleExp));
        }
        public void SetEquipmentInspection(string contextId,ulong candidateId)
        {
            if(candidateId==0){root.Session.SetEquipmentInspection(null,0);return;}
            var data=root.Session.ReadPendingEquipment(root.Balance);
            if(data.ContextId==contextId&&data.Candidate?.InstanceId==candidateId)
                root.Session.SetEquipmentInspection(data.RunId,candidateId);
        }
        public CommandResult DecideEquipment(string contextId,ulong candidateId,bool sell)
        {
            var data=root.Session.ReadPendingEquipment(root.Balance);
            if(data.ContextId!=contextId||data.Candidate?.InstanceId!=candidateId)
                return new CommandResult(CommandStatus.Rejected,root.CommandRevision,"StaleCandidate");
            return Execute(new ResolveEquipmentCommand(Guid.NewGuid().ToString("N"),root.CommandRevision,data.RunId,candidateId,sell));
        }
        public CollectionsData ReadCollections()=>root.Session.ReadCollections();
        public CommandResult ClaimCollection(string id,int tier)=>Execute(new ClaimCollectionCommand(Guid.NewGuid().ToString("N"),root.CommandRevision,id,tier));
        public CommandResult ClaimAllCollections()=>Execute(new ClaimCollectionCommand(Guid.NewGuid().ToString("N"),root.CommandRevision));
        public System.Collections.Generic.IReadOnlyList<EquippedItemData> ReadEquipment()=>root.Session.ReadEquipmentScreen(root.Balance);
        public EquippedItemData ReadEquipmentPreview(ItemInstanceState item)=>root.Session.ReadEquipmentPreview(item,root.Balance);
        public CommandResult Buy(PrimaryStatKind stat,long count)=>Execute(new BuyStatUpgradeCommand(Guid.NewGuid().ToString("N"),root.CommandRevision,stat,count));
        public CommandResult AutoPush(bool value)=>Execute(new SetAutoPushCommand(Guid.NewGuid().ToString("N"),root.CommandRevision,value));
        public CommandResult Choose(string id)=>Execute(new ChoosePowerCommand(Guid.NewGuid().ToString("N"),root.CommandRevision,new ContentId(id)));
        public CommandResult Choose(string contextId,string id)=>Execute(new ChoosePowerCommand(Guid.NewGuid().ToString("N"),root.CommandRevision,new ContentId(id),contextId));
        private CommandResult Execute(GameCommand command) => root.Execute(command);
    }
}
