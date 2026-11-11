using System;
using System.Globalization;
using IBM.Domain;
namespace IBM.Application
{
    [Serializable] public sealed class OfflineBatchDto
    {
        public string stage,clears;
        public ItemDto[] items;
        public static OfflineBatchDto From(OfflineRewardBatch batch)
        {
            var result=new OfflineBatchDto{stage=batch.StageId.Value,clears=batch.Clears.ToString(CultureInfo.InvariantCulture),items=new ItemDto[batch.Items.Count]};
            for(int i=0;i<batch.Items.Count;i++)
            {
                var item=batch.Items[i];
                var affixes=new string[item.AffixIds.Length];
                for(int j=0;j<affixes.Length;j++)affixes[j]=item.AffixIds[j].Value;
                result.items[i]=new ItemDto{definitionId=item.DefinitionId.Value,itemLevel=item.ItemLevel,saleExp=ItemDto.Sale(item.SaleExp),affixIds=affixes,procedural=item.Procedural,rarity=(int)item.Rarity,locked=item.Locked};
            }
            return result;
        }
        public OfflineRewardBatch ToState()
        {
            var batch=new OfflineRewardBatch{StageId=new ContentId(stage),Clears=long.Parse(clears,NumberStyles.None,CultureInfo.InvariantCulture)};
            foreach(var item in items)
            {
                var affixes=new ContentId[item.affixIds.Length];
                for(int j=0;j<affixes.Length;j++)affixes[j]=new ContentId(item.affixIds[j]);
                batch.Items.Add(new ItemInstanceState{DefinitionId=new ContentId(item.definitionId),ItemLevel=item.itemLevel,SaleExp=item.RestoreSale(),AffixIds=affixes,Procedural=item.procedural,Rarity=(ItemRarity)item.rarity,Locked=item.locked});
            }
            return batch;
        }
    }
    [Serializable] public sealed class OfflineOfferDto
    {
        public string sequence,id,run,coefficient,exponent,eligibleSeconds;public int cap;public bool includesPendingAttempt;public OfflineBatchDto[] batches;
        public static OfflineOfferDto From(OfflineRewardOffer v)
        {
            if(v==null)return null;
            var dto=new OfflineOfferDto{sequence=v.Sequence.ToString(CultureInfo.InvariantCulture),id=v.SettlementId,run=v.RunId,cap=v.AppliedCapSeconds,eligibleSeconds=v.EligibleSeconds.ToString(CultureInfo.InvariantCulture),includesPendingAttempt=v.IncludesPendingAttempt,coefficient=v.Exp.Coefficient.ToString(CultureInfo.InvariantCulture),exponent=v.Exp.Exponent.ToString(CultureInfo.InvariantCulture),batches=new OfflineBatchDto[v.Batches.Count]};
            for(int i=0;i<dto.batches.Length;i++)dto.batches[i]=OfflineBatchDto.From(v.Batches[i]);
            return dto;
        }
        public OfflineRewardOffer ToState()
        {
            var offer=new OfflineRewardOffer{Sequence=long.Parse(sequence,NumberStyles.None,CultureInfo.InvariantCulture),SettlementId=id,RunId=run,AppliedCapSeconds=cap,EligibleSeconds=string.IsNullOrEmpty(eligibleSeconds)?0m:decimal.Parse(eligibleSeconds,NumberStyles.Float,CultureInfo.InvariantCulture),IncludesPendingAttempt=includesPendingAttempt,Exp=GameNumber.Parse(coefficient,exponent)};
            if(batches!=null)foreach(var batch in batches)offer.Batches.Add(batch.ToState());
            return offer;
        }
    }
    [Serializable] public sealed class PaidCrystalPurchaseDto
    {
        public string transaction,quantity,bundleProductId;
    }
    [Serializable] public sealed class ShopSaveDto
    {
        public int str,vit,agi,dex,offline,carry,frozenCap;
        public int appearance,rare,epic,legendary,unique,autoPower,instantReset,recallChanges,autoSell,autoSellBelowLevel;
        public string lastPower,bestResetCoefficient,bestResetExponent;
        public string settlements,attempts,paid;
        public string combatBoostExpiresUtcTicks;
        public bool hasOffer,hasAttempt,canAbandon,noAdsOwned;
        public OfflineOfferDto offer,reward;
        public PaidCrystalPurchaseDto[] paidCrystalPurchases;
        public string attemptId,profile,placement,run,target;
        public int state;
        static string S(long n)=>n.ToString(CultureInfo.InvariantCulture);
        static long L(string s)=>long.Parse(s,NumberStyles.None,CultureInfo.InvariantCulture);
        public static ShopSaveDto From(GameState s)
        {
            var p=s.Account.Shop;var a=s.Account.Advertisements;var t=a.Attempt;
            var transactions=new System.Collections.Generic.List<string>(p.PaidCrystalPurchases.Keys);
            transactions.Sort(StringComparer.Ordinal);
            var purchases=transactions.ConvertAll(id=>
            {
                var receipt=p.PaidCrystalPurchases[id];
                return new PaidCrystalPurchaseDto{transaction=id,quantity=S(receipt.Quantity),bundleProductId=receipt.BundleProductId};
            });
            return new ShopSaveDto{noAdsOwned=p.NoAdsOwned,str=p.Strength,vit=p.Vitality,agi=p.Agility,dex=p.Dexterity,offline=p.Offline,carry=p.Carry,
                paidCrystalPurchases=purchases.ToArray(),
                autoSell=p.AutoSell,autoSellBelowLevel=p.AutoSellBelowLevel,appearance=p.Appearance,rare=p.Rare,epic=p.Epic,legendary=p.Legendary,unique=p.Unique,autoPower=p.AutoPower,instantReset=p.InstantReset,recallChanges=p.RecallChanges,lastPower=p.LastPower,
                bestResetCoefficient=p.BestResetReward.Coefficient.ToString(CultureInfo.InvariantCulture),bestResetExponent=S(p.BestResetReward.Exponent),
                frozenCap=s.Offline.FrozenCapSeconds,settlements=S(a.SettlementSequence),attempts=S(a.AttemptSequence),paid=S(a.PaidSettlementSequence),
                combatBoostExpiresUtcTicks=S(a.CombatBoostExpiresUtcTicks),
                hasOffer=a.Offer!=null,offer=OfflineOfferDto.From(a.Offer),hasAttempt=t!=null,attemptId=t?.Id,profile=t?.ProfileId,placement=t?.Placement,
                run=t?.RunId,target=t?.TargetId,state=(int)(t?.State??AdvertisementState.Showing),canAbandon=t?.CanAbandon??false,reward=OfflineOfferDto.From(t?.Reward)};
        }
        public void Apply(GameState s)
        {
            s.Account.Shop=new ShopState{NoAdsOwned=noAdsOwned,Strength=str,Vitality=vit,Agility=agi,Dexterity=dex,Offline=offline,Carry=carry,
                AutoSell=autoSell,AutoSellBelowLevel=autoSellBelowLevel,Appearance=appearance,Rare=rare,Epic=epic,Legendary=legendary,Unique=unique,AutoPower=autoPower,InstantReset=instantReset,RecallChanges=recallChanges,LastPower=lastPower,
                BestResetReward=string.IsNullOrEmpty(bestResetCoefficient)&&string.IsNullOrEmpty(bestResetExponent)?s.Account.LastReset?.Reward??GameNumber.Zero:GameNumber.ParseCanonical(bestResetCoefficient,bestResetExponent)};
            s.Account.Shop.Validate();
            long totalPaid=0;
            var receipts=new System.Collections.Generic.Dictionary<string,PaidCrystalReceipt>(StringComparer.Ordinal);
            var bundles=new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            if(paidCrystalPurchases!=null)foreach(var entry in paidCrystalPurchases)
            {
                if(entry==null||!VerifiedCrystalPurchase.ValidTransaction(entry.transaction)||!long.TryParse(entry.quantity,NumberStyles.None,CultureInfo.InvariantCulture,out long quantity)||quantity<=0||
                    receipts.ContainsKey(entry.transaction)||quantity>long.MaxValue-totalPaid)
                    throw new InvalidOperationException("Invalid paid crystal purchase.");
                string product=string.IsNullOrEmpty(entry.bundleProductId)?null:entry.bundleProductId;
                if(product!=null&&(StoreBundle.Find(product)==null||!bundles.Add(product)))
                    throw new InvalidOperationException("Invalid bundle purchase.");
                receipts.Add(entry.transaction,new PaidCrystalReceipt(quantity,product));
                totalPaid+=quantity;
            }
            s.Account.Shop.RestorePaidCrystalPurchases(receipts,totalPaid,bundles);
            if(s.Account.Shop.BestResetReward.CompareTo(GameNumber.Zero)<0 || !string.IsNullOrEmpty(lastPower)&&!s.Account.UnlockedPowers.Contains(new ContentId(lastPower)))
                throw new InvalidOperationException("Invalid shop progress.");
            if(frozenCap<=0)throw new InvalidOperationException("Invalid frozen offline cap.");
            s.Offline.FrozenCapSeconds=frozenCap;
            var a=new AdvertisementRewards{SettlementSequence=L(settlements),AttemptSequence=L(attempts),PaidSettlementSequence=L(paid)};
            a.CombatBoostExpiresUtcTicks=string.IsNullOrEmpty(combatBoostExpiresUtcTicks)?0:L(combatBoostExpiresUtcTicks);
            if(hasOffer)a.Offer=(offer??throw new InvalidOperationException("Missing offer.")).ToState();
            if(hasAttempt)a.Attempt=new AdvertisementAttempt{Sequence=a.AttemptSequence,Id=attemptId,ProfileId=profile,Placement=placement,RunId=run,
                TargetId=string.IsNullOrEmpty(target)?(placement=="offline.exp"?reward?.id:run):target,State=(AdvertisementState)state,CanAbandon=canAbandon,Reward=placement=="offline.exp"?(reward??throw new InvalidOperationException("Missing attempt reward.")).ToState():null};
            a.Validate(s.Account.ProfileId,s.Run.RunId);s.Account.Advertisements=a;
        }
    }
    public sealed class ShopSaveCompatibility:ISaveCompatibilityHandler
    {
        readonly ContentCatalog catalog;
        public ShopSaveCompatibility(ContentCatalog catalog)=>this.catalog=catalog;
        public bool CanTransform(GameSnapshotDto s,VersionStamp target,string hash)=>
            (s.schemaVersion==3||s.schemaVersion==4)&&target.Schema==5&&s.rulesVersion==target.Rules&&target.Rules==2&&
            s.numericVersion==target.Numeric&&target.Numeric==2&&s.rngVersion==target.Rng&&target.Rng==1&&s.contentVersion==target.Content&&s.mechanicalHash==hash;
        public GameSnapshotDto Transform(GameSnapshotDto s,VersionStamp target,string hash)
        {
            if(!CanTransform(s,target,hash))throw new IncompatibleSaveException("Unsupported R13 migration.");
            var r12=new VersionStamp(4,2,2,1,target.Content);
            if(s.schemaVersion==3)s=new RewardsSaveCompatibility(catalog).Transform(s,r12,hash);
            var original=s.ToState(catalog,r12);
            // Existing suspended absence keeps its old six-hour cap; subsequent departures use the shop.
            original.Offline.FrozenCapSeconds=original.Offline.Suspended?21600:10800;
            s.shop=ShopSaveDto.From(original);s.schemaVersion=5;return s;
        }
    }
}
