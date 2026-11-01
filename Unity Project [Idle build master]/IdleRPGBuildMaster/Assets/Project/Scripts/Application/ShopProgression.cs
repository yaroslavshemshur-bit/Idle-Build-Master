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
        public int Level(string id)
        {
            switch(id){case "str":return Strength;case "vit":return Vitality;case "agi":return Agility;
                case "dex":return Dexterity;case "offline":return Offline;case "carry":return Carry;default:return -1;}
        }
        internal void Set(string id,int n)
        {switch(id){case "str":Strength=n;break;case "vit":Vitality=n;break;case "agi":Agility=n;break;
            case "dex":Dexterity=n;break;case "offline":Offline=n;break;case "carry":Carry=n;break;default:throw new ArgumentException(nameof(id));}}
        public ShopState Copy()=>(ShopState)MemberwiseClone();
        public void Validate()
        {foreach(var id in ShopCatalog.Products){int n=Level(id);if(n<0||n>(id=="carry"?2:5))throw new InvalidOperationException("Invalid shop level.");}}
    }

    public sealed class ShopQuote
    {
        public int Cap {get;}
        public string ProfileId {get;} public string Product {get;} public int Level {get;}
        public string CatalogSignature {get;} public long Price {get;} public long Balance {get;}
        public bool Unlocked {get;} public bool Max {get;}
        public string Before {get;} public string After {get;}
        public long Shortage=>Price>Balance?Price-Balance:0;
        public ShopQuote(GameState s,ShopCatalog catalog,string product)
        {
            ProfileId=s.Account.ProfileId;Product=product;Level=s.Account.Shop.Level(product);
            if(Level<0)throw new ArgumentException("Unknown shop product.");
            Cap=catalog.Cap(product);CatalogSignature=catalog.Signature;Balance=s.Account.Rewards.Balance;
            Unlocked=product!="carry"||CollectionRules.PortableEquipUnlocked(s.Account);Max=Level>=catalog.Cap(product);
            Price=Max?0:catalog.Price(product,Level);Before=catalog.Effect(product,Level);After=catalog.Effect(product,Max?Level:Level+1);
        }
    }
    public sealed class PurchaseShopCommand:GameCommand
    {
        public ShopQuote Quote {get;}
        public PurchaseShopCommand(string operation,long revision,ShopQuote quote):base(operation,revision)=>Quote=quote??throw new ArgumentNullException(nameof(quote));
    }
    public sealed partial class GameSession
    {
        public ShopQuote QuoteShop(string product)=>new ShopQuote(_state,_state.Account.ShopCatalog,product);
        public ShopState ReadShop()=>_state.Account.Shop.Copy();
        string PurchaseShop(GameState draft,PurchaseShopCommand command,IEquipmentTransitionPolicy transition)
        {
            var q=command.Quote;var catalog=draft.Account.ShopCatalog;
            if(q.ProfileId!=draft.Account.ProfileId)return "ShopProfileMismatch";
            int level=draft.Account.Shop.Level(q.Product);
            if(level<0)return "UnknownShopProduct";
            if(level>q.Level)return "ShopAlreadyApplied";
            if(level>=catalog.Cap(q.Product))return "ShopMax";
            bool unlocked=q.Product!="carry"||CollectionRules.PortableEquipUnlocked(draft.Account);
            if(level!=q.Level||catalog.Signature!=q.CatalogSignature||q.Price!=catalog.Price(q.Product,level)||q.Unlocked!=unlocked)return "StaleShopQuote";
            if(!unlocked)return "ShopLocked";
            if(draft.Offline.Suspended)return "OfflineSettlementRequired";
            if(draft.Account.Rewards.Balance<q.Price)return "InsufficientCrystals";
            bool stat=q.Product!="carry"&&q.Product!="offline";
            if(stat&&HasBuildClock(draft.Combat)&&transition==null)return "LiveBuildPolicyRequired";
            draft.Account.Rewards.Balance=AccountRewards.Debit(draft.Account.Rewards.Balance,q.Price);
            draft.Account.Shop.Set(q.Product,checked(level+1));
            if(stat&&HasBuildClock(draft.Combat))transition.Apply(_state.Copy(),draft,"shop."+q.Product);
            return null;
        }
    }
}
