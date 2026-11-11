using System;
using System.Collections.Generic;
using System.Globalization;
using IBM.Domain;

namespace IBM.Application
{
    // Durable levels are also the permanent receipt for each (product, purchased level).
    public sealed class ShopState
    {
        public int Strength, Vitality, Agility, Dexterity, Offline, Carry;
        public int Appearance, Rare, Epic, Legendary, Unique, AutoPower, InstantReset;
        public int RecallChanges;
        public int AutoSell, AutoSellBelowLevel;
        public bool NoAdsOwned {get; internal set;}
        // Copy on write: normal combat snapshots can share the immutable receipt set.
        Dictionary<string,PaidCrystalReceipt> paidCrystalPurchases=new Dictionary<string,PaidCrystalReceipt>(StringComparer.Ordinal);
        HashSet<string> ownedBundles=new HashSet<string>(StringComparer.Ordinal);
        internal IReadOnlyDictionary<string,PaidCrystalReceipt> PaidCrystalPurchases=>paidCrystalPurchases;
        public long PaidCrystals {get;private set;}
        public GameNumber BundleMultiplier {get;private set;}=GameNumber.One;
        public bool OwnsBundle(string productId)=>ownedBundles.Contains(productId);

        internal void AddPaidCrystalPurchase(VerifiedCrystalPurchase purchase)
        {
            paidCrystalPurchases=new Dictionary<string,PaidCrystalReceipt>(paidCrystalPurchases,StringComparer.Ordinal)
            {
                {purchase.TransactionId,new PaidCrystalReceipt(purchase.Quantity,purchase.BundleProductId)}
            };
            PaidCrystals=checked(PaidCrystals+purchase.Quantity);
            if(purchase.BundleProductId==null)return;
            ownedBundles=new HashSet<string>(ownedBundles,StringComparer.Ordinal){purchase.BundleProductId};
            BundleMultiplier=BundleMultiplier.Multiply(StoreBundle.Find(purchase.BundleProductId).Multiplier);
        }
        internal void RestorePaidCrystalPurchases(Dictionary<string,PaidCrystalReceipt> receipts,long total,HashSet<string> bundles)
        {
            paidCrystalPurchases=receipts;
            PaidCrystals=total;
            ownedBundles=bundles;
            BundleMultiplier=GameNumber.One;
            foreach(var bundle in StoreBundle.All)
                if(OwnsBundle(bundle.ProductId))BundleMultiplier=BundleMultiplier.Multiply(bundle.Multiplier);
        }
        public bool RecallEnabled=>AutoPower>0 && (RecallChanges&1)==0;
        public string LastPower;
        public GameNumber BestResetReward;
        public int Level(string id)
        {
            switch(id){case "str":return Strength;case "vit":return Vitality;case "agi":return Agility;
                case "dex":return Dexterity;case "offline":return Offline;case "carry":return Carry;
                case "appearance":return Appearance; case "rare":return Rare; case "epic":return Epic;
                case "unique":return Unique; case "legendary":return Legendary; case "auto-power":return AutoPower; case "instant-reset":return InstantReset;
                case "auto-sell":return AutoSell;
                default:return -1;}
        }
        internal void Set(string id,int n)
        {switch(id){case "str":Strength=n;break;case "vit":Vitality=n;break;case "agi":Agility=n;break;
            case "dex":Dexterity=n;break;case "offline":Offline=n;break;case "carry":Carry=n;break;
            case "appearance":Appearance=n;break; case "rare":Rare=n;break; case "epic":Epic=n;break;
            case "unique":Unique=n;break; case "legendary":Legendary=n;break; case "auto-power":AutoPower=n;break; case "instant-reset":InstantReset=n;break;
            case "auto-sell":AutoSell=n;break;
            default:throw new ArgumentException(nameof(id));}}
        public ShopState Copy()=>(ShopState)MemberwiseClone();
        internal ShopState KeepRealMoneyPurchases()=>new ShopState
        {
            NoAdsOwned=NoAdsOwned,
            paidCrystalPurchases=paidCrystalPurchases,
            PaidCrystals=PaidCrystals,
            ownedBundles=ownedBundles,
            BundleMultiplier=BundleMultiplier
        };
        public void Validate()
        {if(AutoSellBelowLevel<0||AutoSell==0&&AutoSellBelowLevel!=0)throw new InvalidOperationException("Invalid auto-sale setting.");
            if(RecallChanges<0||AutoPower==0&&RecallChanges!=0)throw new InvalidOperationException("Invalid recall setting.");
            foreach(var id in ShopCatalog.Products){int n=Level(id);if(n<0||n>ShopCatalog.ProductCap(id))throw new InvalidOperationException("Invalid shop level.");}}
    }

    public sealed class ShopQuote
    {
        public GameNumber ResetAward {get;}
        public bool AutoRecallEnabled {get;}
        public int AutoSellBelowLevel {get;}
        internal int RecallChanges {get;}
        public int Cap {get;}
        public string ProfileId {get;} public string Product {get;} public int Level {get;}
        public string CatalogSignature {get;} public long Price {get;} public long Balance {get;}
        public bool Unlocked {get;} public bool Max {get;}
        public string Before {get;} public string After {get;}
        public long Shortage=>Price>Balance?Price-Balance:0;
        public ShopQuote(GameState s,ShopCatalog catalog,string product)
        {
            ProfileId=s.Account.ProfileId;Product=product;Level=s.Account.Shop.Level(product);
            AutoSellBelowLevel=s.Account.Shop.AutoSellBelowLevel;
            if(Level<0)throw new ArgumentException("Unknown shop product.");
            Cap=catalog.Cap(product);CatalogSignature=catalog.Signature;Balance=s.Account.Rewards.Balance;
            ResetAward=s.Account.Shop.BestResetReward;AutoRecallEnabled=s.Account.Shop.RecallEnabled;RecallChanges=s.Account.Shop.RecallChanges;
            Unlocked=IsUnlocked(s,product);Max=Level>=catalog.Cap(product);
            Price=Max?0:catalog.Price(product,Level);Before=catalog.Effect(product,Level);After=catalog.Effect(product,Max?Level:Level+1);
        }
        internal static bool IsUnlocked(GameState state,string product)
        {
            if(product=="appearance")return false;
            if(product=="instant-reset")return state.Account.Shop.BestResetReward.CompareTo(GameNumber.Zero)>0;
            return product!="carry" || CollectionRules.PortableEquipUnlocked(state.Account);
        }
    }
    public sealed class PurchaseShopCommand:GameCommand
    {
        public ShopQuote Quote {get;}
        public PurchaseShopCommand(string operation,long revision,ShopQuote quote):base(operation,revision)=>Quote=quote??throw new ArgumentNullException(nameof(quote));
    }
    public sealed class SetAutoSellLevelCommand:GameCommand
    {
        public int Level {get;}
        public SetAutoSellLevelCommand(string operation,long revision,int level):base(operation,revision)=>Level=level;
    }
    public sealed partial class GameSession
    {
        string SetAutoSellLevel(GameState draft,SetAutoSellLevelCommand command)
        {
            if(draft.Account.Shop.AutoSell==0)return "ShopLocked";
            if(command.Level<0)return "InvalidAutoSellLevel";
            if(draft.Offline.Suspended)return "OfflineSettlementRequired";
            draft.Account.Shop.AutoSellBelowLevel=command.Level;
            return null;
        }
        // Called only for newly awarded loot. Discovery is credited separately, even when sold.
        void ReceiveEquipment(GameState draft,ItemInstanceState item)
        {
            if(!CollectionRules.IsNamedItem(item.DefinitionId) && draft.Account.Shop.AutoSell>0 && item.ItemLevel<draft.Account.Shop.AutoSellBelowLevel)
                draft.Run.Exp=draft.Run.Exp.Add(EquipmentSaleRules.Quote(item));
            else
            {
                draft.Run.Inventory.Add(item);
                EnqueueEquipment(draft,item);
            }
        }
        public ShopQuote QuoteShop(string product)=>new ShopQuote(_state,_state.Account.ShopCatalog,product);
        public ShopState ReadShop()=>_state.Account.Shop.Copy();
        public bool OwnsBundle(string productId)=>_state.Account.Shop.OwnsBundle(productId);
        string PurchaseShop(GameState draft,PurchaseShopCommand command,IEquipmentTransitionPolicy transition)
        {
            var q=command.Quote;var catalog=draft.Account.ShopCatalog;
            if(q.ProfileId!=draft.Account.ProfileId)return "ShopProfileMismatch";
            int level=draft.Account.Shop.Level(q.Product);
            if(level<0)return "UnknownShopProduct";
            if(q.Product=="appearance")return "ShopDisabled";
            if(level>q.Level)return "ShopAlreadyApplied";
            if(q.Product=="auto-power" && level==1 && q.Level==1)
            {
                if(q.CatalogSignature!=catalog.Signature || q.RecallChanges!=draft.Account.Shop.RecallChanges)return "StaleShopQuote";
                if(draft.Offline.Suspended)return "OfflineSettlementRequired";
                if(draft.Account.Shop.RecallChanges==int.MaxValue)return "ShopMax";
                draft.Account.Shop.RecallChanges++;
                return null;
            }
            if(level>=catalog.Cap(q.Product))return "ShopMax";
            bool unlocked=ShopQuote.IsUnlocked(draft,q.Product);
            if(q.Product=="instant-reset" && q.ResetAward!=draft.Account.Shop.BestResetReward)return "StaleShopQuote";
            if(level!=q.Level||catalog.Signature!=q.CatalogSignature||q.Price!=catalog.Price(q.Product,level)||q.Unlocked!=unlocked)return "StaleShopQuote";
            if(!unlocked)return "ShopLocked";
            if(draft.Offline.Suspended)return "OfflineSettlementRequired";
            if(draft.Account.Rewards.Balance<q.Price)return "InsufficientCrystals";
            bool stat=q.Product=="str"||q.Product=="vit"||q.Product=="agi"||q.Product=="dex";
            if(stat&&RequiresBuildTransition(draft.Combat)&&transition==null)return "LiveBuildPolicyRequired";
            draft.Account.Rewards.Balance=AccountRewards.Debit(draft.Account.Rewards.Balance,q.Price);
            var rewards=draft.Account.Rewards;
            rewards.CrystalsSpent=q.Price>long.MaxValue-rewards.CrystalsSpent?long.MaxValue:rewards.CrystalsSpent+q.Price;
            draft.Account.Shop.Set(q.Product,checked(level+1));
            if(q.Product=="instant-reset")draft.Account.ResetPoints=draft.Account.ResetPoints.Add(q.ResetAward);
            if(stat&&RequiresBuildTransition(draft.Combat))transition.Apply(_state.Copy(),draft,"shop."+q.Product);
            return null;
        }
    }
}
