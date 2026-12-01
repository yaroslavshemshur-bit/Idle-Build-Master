using System;
using IBM.Domain;

namespace IBM.Application
{
    // The store adapter supplies this only after verifying fulfillment for the profile.
    // The transaction ID must be stable across retries and unique across supported stores.
    public sealed class VerifiedCrystalPurchase
    {
        public string ProfileId {get;}
        public string TransactionId {get;}
        public long Quantity {get;}
        public string BundleProductId {get;}
        public VerifiedCrystalPurchase(string profileId,string transactionId,long quantity)
            :this(profileId,transactionId,quantity,null) {}

        public static VerifiedCrystalPurchase ForBundle(string profileId,string transactionId,string productId)
        {
            var bundle=StoreBundle.Find(productId)??throw new ArgumentException("Unknown bundle.",nameof(productId));
            return new VerifiedCrystalPurchase(profileId,transactionId,bundle.Crystals,bundle.ProductId);
        }

        private VerifiedCrystalPurchase(string profileId,string transactionId,long quantity,string bundleProductId)
        {
            if(string.IsNullOrWhiteSpace(profileId)||!ValidTransaction(transactionId)||quantity<=0)
                throw new ArgumentException("Invalid verified crystal purchase.");
            ProfileId=profileId;TransactionId=transactionId;Quantity=quantity;
            BundleProductId=bundleProductId;
        }
        internal static bool ValidTransaction(string id)=>!string.IsNullOrWhiteSpace(id)&&id.Length<=2048;
    }

    public sealed class CreditVerifiedCrystalPurchaseCommand:GameCommand
    {
        public VerifiedCrystalPurchase Purchase {get;}
        public CreditVerifiedCrystalPurchaseCommand(long revision,VerifiedCrystalPurchase purchase)
            :base(Guid.NewGuid().ToString("N"),revision)=>Purchase=purchase??throw new ArgumentNullException(nameof(purchase));
    }

    public sealed class HardResetQuote
    {
        public string RunId {get;}
        public long PaidCrystals {get;}
        internal HardResetQuote(string runId,long paidCrystals){RunId=runId;PaidCrystals=paidCrystals;}
    }

    public sealed partial class GameSession
    {
        static string ApplyVerifiedCrystalPurchase(GameState draft,VerifiedCrystalPurchase purchase)
        {
            if(purchase.ProfileId!=draft.Account.ProfileId)return "PurchaseMismatch";
            var shop=draft.Account.Shop;
            if(shop.PaidCrystalPurchases.TryGetValue(purchase.TransactionId,out var receipt))
                return receipt.Quantity==purchase.Quantity&&receipt.BundleProductId==purchase.BundleProductId
                    ?"PurchaseAlreadyCredited":"PurchaseMismatch";
            if(purchase.BundleProductId!=null&&shop.OwnsBundle(purchase.BundleProductId))
                return "BundleAlreadyOwned";
            var rewards=draft.Account.Rewards;
            if(purchase.Quantity>long.MaxValue-shop.PaidCrystals||purchase.Quantity>long.MaxValue-rewards.Balance)
                return "PurchaseOutOfRange";
            rewards.Balance=AccountRewards.Credit(rewards.Balance,purchase.Quantity);
            shop.AddPaidCrystalPurchase(purchase);
            return null;
        }

        public HardResetQuote QuoteHardReset()=>new HardResetQuote(_state.Run.RunId,_state.Account.Shop.PaidCrystals);

        public CommandResult HardReset(HardResetQuote quote,ulong seed,DateTime utcNow,Action<GameState> persist)
        {
            if(persist==null)throw new ArgumentNullException(nameof(persist));
            if(PersistenceRecoveryRequired)throw new SaveRecoveryRequiredException("Restore a new session before continuing.");
            var before=_state;
            if(quote==null||quote.RunId!=before.Run.RunId||quote.PaidCrystals!=before.Account.Shop.PaidCrystals)
                return new CommandResult(CommandStatus.Rejected,before.Revision,"StaleHardReset");
            if(before.Offline.Suspended||before.Combat.IsResolving)
                return new CommandResult(CommandStatus.Rejected,before.Revision,"HardResetUnavailable");
            var previous=before.Account;
            var fresh=CreateFreshState(_catalog,before.Versions,previous.ProfileId,seed,utcNow);
            var account=fresh.Account;
            account.Pets.Catalog = _petCatalog;
            account.ResetTuning=previous.ResetTuning;
            account.ResetTuningHash=previous.ResetTuningHash;
            account.ShopCatalog=previous.ShopCatalog;
            account.Shop=previous.Shop.KeepRealMoneyPurchases();
            account.SkinBonuses=previous.SkinBonuses;
            account.SkinCatalogHash=previous.SkinCatalogHash;
            account.Skins.Paid.UnionWith(previous.Skins.Paid);
            account.Skins.Unseen.UnionWith(previous.Skins.Unseen);
            account.Skins.Unseen.RemoveWhere(id=>!account.Skins.Paid.Contains(id));
            if(account.Skins.Paid.Contains(previous.Skins.Equipped))account.Skins.Equip(previous.Skins.Equipped);
            // Keep calendar and one-time claim receipts so resetting cannot reopen rewards.
            var rewards=previous.Rewards;
            account.Rewards=new AccountRewards
            {
                Balance=quote.PaidCrystals, DeveloperGiftClaimed=rewards.DeveloperGiftClaimed,
                Period=rewards.Period, ActiveTicks=rewards.ActiveTicks, LastHttpsTicks=rewards.LastHttpsTicks,
                ActivityThroughUtcTicks=rewards.ActivityThroughUtcTicks, LoginEligible=rewards.LoginEligible,
                LoginClaimed=rewards.LoginClaimed, ActiveClaimed=rewards.ActiveClaimed,
                ActiveCompleted=rewards.ActiveCompleted, ActivityRewardClaimed=rewards.ActivityRewardClaimed
            };
            // Reject callbacks from prior attempts without reusing IDs on the same profile.
            account.Advertisements.AttemptSequence=previous.Advertisements.AttemptSequence;
            account.Advertisements.SettlementSequence=previous.Advertisements.SettlementSequence;
            account.Advertisements.PaidSettlementSequence=previous.Advertisements.PaidSettlementSequence;
            fresh.Revision=checked(before.Revision+1);
            ResetProgress.InitializeCurrentFacts(fresh,_catalog);
            ReviewPowers.ReconcileUnlocks(fresh,_catalog);
            try{persist(fresh.Copy());}
            catch(SaveRecoveryRequiredException){PersistenceRecoveryRequired=true;throw;}
            _state=fresh;
            ClearResetCalculation();
            readyResetQuote=null;
            preparationSnapshot=null;
            return new CommandResult(CommandStatus.Applied,fresh.Revision,"");
        }

        public static GameState CreateFreshState(ContentCatalog content,VersionStamp versions,string profileId,ulong seed,DateTime utcNow)
        {
            var account=new AccountState(profileId){Tutorial=TutorialProgress.Enabled};
            account.DiscoveredStages.Add(content.StartingStageId);
            ProgressMilestone? firstOffer=null;
            foreach(var location in content.Locations.Values)
                foreach(var milestone in location.Milestones)
                    if(milestone.Kind==ProgressMilestoneKind.PowerChoice&&milestone.FixedOfferOptions.Count!=0&&
                        (!firstOffer.HasValue||milestone.Point<firstOffer.Value.Point))firstOffer=milestone;
            if(firstOffer.HasValue)
                foreach(var power in firstOffer.Value.FixedOfferOptions)
                    if(power.Value=="P001"||power.Value=="P002"||power.Value=="P003")account.UnlockedPowers.Add(power);
            return new GameState(account,new RunState(Guid.NewGuid().ToString("N"),content.StartingStageId)
                {RulesetHash=new RunRulesetCatalog(content).Standard.MechanicalHash},
                new CombatState(),versions,SessionRandomState.Create(seed),
                new OfflineAccountingState{AccountedThroughUtc=utcNow.ToUniversalTime().ToString("O")});
        }
    }
}
