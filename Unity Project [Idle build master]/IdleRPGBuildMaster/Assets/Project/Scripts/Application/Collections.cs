using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    public enum CollectionBonus { Exp, Vitality, Reset, PortableEquip, Crystals, CarrySlot }
    // One immutable reward per tier: a factor OR an unlock, never a bundle.
    public sealed class CollectionTierReward
    {
        public CollectionBonus Bonus {get;}
        public double Factor {get;}
        public GameNumber NumberFactor {get;}
        public long Crystals {get;}
        public CollectionTierReward(CollectionBonus bonus,double factor,GameNumber numberFactor,long crystals=0)
        {
            if(bonus==CollectionBonus.PortableEquip&&(factor!=1||numberFactor!=GameNumber.One))throw new ArgumentException("An unlock cannot also grant a stat factor.");
            if(crystals<0||crystals>0&&bonus!=CollectionBonus.Crystals)throw new ArgumentException("Invalid crystal reward.");
            Bonus=bonus;Factor=factor;NumberFactor=numberFactor;Crystals=crystals;
        }
    }
    // Authored starter mechanics from Docs/Content/Collections.md. No Unity/UI dependency.
    public sealed class CollectionDefinition
    {
        public string Id { get; }
        public string ItemId { get; }
        public string SourceStageId { get; }
        public CollectionBonus Bonus { get; }
        public IReadOnlyList<long> Thresholds { get; }
        public double BaseFactor { get; }
        public GameNumber BaseReward {get;}
        public bool Unique => ItemId != null;
        CollectionTierReward[] rewards;
        public IReadOnlyList<CollectionTierReward> Rewards {get;private set;}
        public CollectionDefinition(string id,string item,string source,CollectionBonus bonus,int hundredths,params long[] thresholds)
        {
            Id=id;ItemId=item;SourceStageId=source;Bonus=bonus;BaseFactor=hundredths/100d;BaseReward=GameNumber.Create(hundredths,-2);Thresholds=Array.AsReadOnly((long[])thresholds.Clone());
            rewards=new CollectionTierReward[thresholds.Length];
            for(int i=0;i<rewards.Length;i++){var number=GameNumber.One;for(int j=0;j<(Unique?1:i+1);j++)number=number.Multiply(BaseReward);rewards[i]=new CollectionTierReward(bonus,Unique?BaseFactor:Math.Pow(BaseFactor,i+1),number);}
            Rewards=Array.AsReadOnly(rewards);
        }
        public CollectionDefinition WithReward(int tier,CollectionTierReward reward)
        {
            if(tier<1||tier>rewards.Length||reward==null)throw new ArgumentException("A tier requires one reward.");
            var copy=(CollectionDefinition)MemberwiseClone();copy.rewards=(CollectionTierReward[])rewards.Clone();copy.rewards[tier-1]=reward;copy.Rewards=Array.AsReadOnly(copy.rewards);return copy;
        }
        public double TierFactor(int tier) => Rewards[tier-1].Factor;
    }
    public static class CollectionRules
    {
        public const int Version=3;
        public const string SpendingId="C025";
        static readonly long[] spendingAmounts = {5,10,20,25,30,40,60,75,100,150,200,0};
        public static bool EarnedCarrySlot(AccountState account)=>Claimed(account,SpendingId)==spendingAmounts.Length;
        static CollectionDefinition SpendingTrack()
        {
            var track=new CollectionDefinition(SpendingId,null,null,CollectionBonus.Crystals,100,
                50,150,300,500,800,1200,1800,2500,3500,5000,7500,10000);
            for(int i=0;i<spendingAmounts.Length-1;i++)
                track=track.WithReward(i+1,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,spendingAmounts[i]));
            return track.WithReward(spendingAmounts.Length,new CollectionTierReward(CollectionBonus.CarrySlot,1,GameNumber.One));
        }
        public static readonly IReadOnlyList<CollectionDefinition> All=Array.AsReadOnly(new[] {
            new CollectionDefinition("C001",null,"location-01.stage-01",CollectionBonus.Exp,101,10,100,1000,10000,100000),
            new CollectionDefinition("C002",null,"location-01.stage-08",CollectionBonus.Vitality,101,1,10,100,1000,10000).WithReward(3,new CollectionTierReward(CollectionBonus.PortableEquip,1,GameNumber.One)),
            new CollectionDefinition("C003",null,"location-01.boss",CollectionBonus.Reset,102,1,3,10,30,100),
            SpendingTrack(),
            new CollectionDefinition("C004",null,null,CollectionBonus.Exp,101,10,100,1000,10000,100000),
            new CollectionDefinition("C005","hobgoblin-bulwark","location-01.stage-01",CollectionBonus.Vitality,110,1),
            new CollectionDefinition("C006","quarry-sigil","location-02.stage-01",CollectionBonus.Exp,105,1),
            new CollectionDefinition("C007","scout-charm","location-03.stage-01",CollectionBonus.Exp,105,1),
            new CollectionDefinition("C008","warden-heart","location-04.stage-01",CollectionBonus.Vitality,105,1),
            new CollectionDefinition("C009",null,"location-02.stage-01",CollectionBonus.Exp,101,10,50,200,1000,5000),
            new CollectionDefinition("C010",null,"location-03.stage-01",CollectionBonus.Vitality,101,10,50,200,1000,5000),
            new CollectionDefinition("C011",null,"location-04.stage-01",CollectionBonus.Reset,101,10,50,200,1000,5000),
            new CollectionDefinition("C012",null,null,CollectionBonus.Exp,102,10,25,50,65,79),
            new CollectionDefinition("C013","goblin-warhorn","location-01.stage-06",CollectionBonus.Exp,105,1),
            new CollectionDefinition("C014","quarry-mail","location-02.stage-06",CollectionBonus.Vitality,105,1),
            new CollectionDefinition("C015","raider-blade","location-03.stage-06",CollectionBonus.Exp,105,1),
            new CollectionDefinition("C016","citadel-greaves","location-04.stage-06",CollectionBonus.Vitality,105,1),
            new CollectionDefinition("C017","amber-bough","location-05.stage-01",CollectionBonus.Exp,105,1),
            new CollectionDefinition("C018","grove-crown","location-05.stage-06",CollectionBonus.Vitality,105,1),
            new CollectionDefinition("C019","frostguard","location-06.stage-01",CollectionBonus.Vitality,105,1),
            new CollectionDefinition("C020","winterstep","location-06.stage-06",CollectionBonus.Exp,105,1),
            new CollectionDefinition("C021","sunstone-edge","location-07.stage-01",CollectionBonus.Exp,105,1),
            new CollectionDefinition("C022","solar-focus","location-07.stage-06",CollectionBonus.Exp,105,1),
            new CollectionDefinition("C023","elder-root","location-08.stage-01",CollectionBonus.Vitality,105,1),
            new CollectionDefinition("C024","ruin-helm","location-08.stage-06",CollectionBonus.Vitality,105,1),
        });
        public static bool IsNamedItem(ContentId id)
        {
            foreach (var track in All) if (track.Unique && track.ItemId == id.Value) return true;
            return false;
        }
        public static CollectionDefinition Find(string id) {foreach(var d in All)if(d.Id==id)return d;return null;}
        public static long Counter(AccountState account,string id)=>id==SpendingId?account.Rewards.CrystalsSpent:id=="C012"?account.UnlockedPowers.Count:account.CollectionCounters.TryGetValue(new ContentId(id),out long n)?n:0;
        public static int Claimed(AccountState account,string id)=>account.CollectionClaims.TryGetValue(new ContentId(id),out long n)?checked((int)n):0;
        public static int Earned(AccountState account,CollectionDefinition d)
        {int n=0;long value=Counter(account,d.Id);foreach(long t in d.Thresholds)if(value>=t)n++;return n;}
        public static double TrackFactor(AccountState account,CollectionDefinition d)
        {double f=1;for(int i=1;i<=Claimed(account,d.Id);i++)f*=d.TierFactor(i);return f;}
        public static double Factor(AccountState account,CollectionBonus bonus)
        {double f=1;if(account!=null)foreach(var d in All)for(int i=0;i<Claimed(account,d.Id);i++)if(d.Rewards[i].Bonus==bonus)f*=d.Rewards[i].Factor;return f;}
        public static GameNumber FactorNumber(AccountState account,CollectionBonus bonus)
        {
            var result=GameNumber.One;
            if(account!=null)foreach(var d in All)for(int i=0;i<Claimed(account,d.Id);i++)if(d.Rewards[i].Bonus==bonus)result=result.Multiply(d.Rewards[i].NumberFactor);
            return result;
        }
        public static bool PortableEquipUnlocked(AccountState account)
        {if(account!=null)foreach(var d in All)for(int i=0;i<Claimed(account,d.Id);i++)if(d.Rewards[i].Bonus==CollectionBonus.PortableEquip)return true;return false;}
        public static int Available(AccountState account)
        {int n=0;foreach(var d in All)n+=Earned(account,d)-Claimed(account,d.Id);return n;}
        public static void Validate(AccountState account)
        {
            foreach(var p in account.CollectionCounters)if(Find(p.Key.Value)==null||p.Value<0)throw new InvalidOperationException("Unknown/negative Collection counter: "+p.Key);
            foreach(var p in account.CollectionClaims)
            {var d=Find(p.Key.Value);if(d==null||p.Value<0||p.Value>Earned(account,d))throw new InvalidOperationException("Invalid Collection claim: "+p.Key);}
        }
        static void Add(AccountState account,string id,long amount)
        {long n=Counter(account,id);account.CollectionCounters[new ContentId(id)]=amount>long.MaxValue-n?long.MaxValue:n+amount;}
        // Called inside the existing successful reward transaction, after payout calculation.
        internal static void Credit(GameState state,StageDefinition stage,IReadOnlyList<ItemInstanceState> items,long clears=1)
        {
            if(stage.LocationId.Value=="location-01")
            {
                if(stage.IsBossStage)Add(state.Account,"C003",clears);
                else Add(state.Account,"C001",clears);
                if(stage.Id.Value=="location-01.stage-08")Add(state.Account,"C002",clears);
            }
            switch(stage.LocationId.Value)
            {
                case "location-02":Add(state.Account,"C009",clears);break;
                case "location-03":Add(state.Account,"C010",clears);break;
                case "location-04":Add(state.Account,"C011",clears);break;
            }
            Add(state.Account,"C004",items.Count);
            foreach(var item in items)foreach(var d in All)
                if(d.Unique&&d.ItemId==item.DefinitionId.Value)state.Account.CollectionCounters[new ContentId(d.Id)]=1;
        }
    }
    public sealed class ClaimCollectionCommand : GameCommand
    {
        public string CollectionId {get;}
        public int Tier {get;}
        public bool All {get;}
        // Tier is required for a single claim: a repeated pointer event cannot claim the next tier.
        public ClaimCollectionCommand(string operation,long revision,string id,int tier):base(operation,revision){CollectionId=id;Tier=tier;}
        public ClaimCollectionCommand(string operation,long revision):base(operation,revision){All=true;}
    }
    public sealed class CollectionData
    {
        public CollectionDefinition Definition {get;}
        public long Counter {get;}
        public int Earned {get;}
        public int Claimed {get;}
        public bool HasCopy {get;}
        public bool SourceImplemented {get;}
        public bool Complete=>Claimed==Definition.Thresholds.Count;
        public int Available=>Earned-Claimed;
        public CollectionData(CollectionDefinition d,AccountState account,RunState run,ContentCatalog catalog)
        {
            Definition=d;Counter=CollectionRules.Counter(account,d.Id);Earned=CollectionRules.Earned(account,d);Claimed=CollectionRules.Claimed(account,d.Id);
            foreach(var item in run.Inventory)if(item.DefinitionId.Value==d.ItemId)HasCopy=true;
            SourceImplemented=d.SourceStageId==null||catalog.Stages.ContainsKey(new ContentId(d.SourceStageId))&&(!d.Unique||catalog.Items.ContainsKey(new ContentId(d.ItemId)));
        }
    }
    public sealed class CollectionsData
    {
        public IReadOnlyList<CollectionData> Rows {get;}
        public int Available {get;}
        public int Completed {get;}
        public double Exp {get;}
        public double Vitality {get;}
        public double Reset {get;}
        public bool PortableEquip {get;}
        static IReadOnlyList<CollectionData> BuildRows(GameState state,ContentCatalog catalog)
        {
            var rows=new List<CollectionData>();foreach(var d in CollectionRules.All)rows.Add(new CollectionData(d,state.Account,state.Run,catalog));return rows;
        }
        public CollectionsData(GameState state,ContentCatalog catalog):this(BuildRows(state,catalog),CollectionRules.Factor(state.Account,CollectionBonus.Exp),CollectionRules.Factor(state.Account,CollectionBonus.Vitality),CollectionRules.Factor(state.Account,CollectionBonus.Reset),CollectionRules.PortableEquipUnlocked(state.Account)){}
        public CollectionsData(IReadOnlyList<CollectionData> rows,double exp=1,double vitality=1,double reset=1,bool portableEquip=false)
        {var copied=new List<CollectionData>(rows);Rows=copied.AsReadOnly();foreach(var r in Rows){if(r.Complete)Completed++;Available+=r.Available;}Exp=exp;Vitality=vitality;Reset=reset;PortableEquip=portableEquip;}
    }
    public sealed partial class GameSession
    {
        public CollectionsData ReadCollections()=>new CollectionsData(_state,_catalog);
        public double CollectionResetMultiplier=>CollectionRules.Factor(_state.Account,CollectionBonus.Reset);
        public bool PortableEquipUnlocked=>CollectionRules.PortableEquipUnlocked(_state.Account);
        string Claim(GameState draft,ClaimCollectionCommand command,IPrimaryStatTransitionPolicy transition,BalanceCatalog balance=null)
        {
            if(draft.Run.PendingPowerOffer.Count>0||draft.Run.PendingPowerChoiceMilestones.Count>0&&
                (balance==null||HasActionablePowerCredit(draft,balance)))return "PendingPowerChoice";
            if(draft.Offline.Suspended)return "OfflineSettlementRequired";
            if(command.All)
            {
                if(CollectionRules.Available(draft.Account)==0)return "NoCollectionRewards";
                foreach(var d in CollectionRules.All)draft.Account.CollectionClaims[new ContentId(d.Id)]=CollectionRules.Earned(draft.Account,d);
            }
            else
            {
                var d=CollectionRules.Find(command.CollectionId);if(d==null)return "UnknownCollection";
                int claimed=CollectionRules.Claimed(draft.Account,d.Id);
                if(command.Tier!=claimed+1||command.Tier>CollectionRules.Earned(draft.Account,d))return "CollectionRewardUnavailable";
                draft.Account.CollectionClaims[new ContentId(d.Id)]=command.Tier;
            }
            for(int tier=CollectionRules.Claimed(_state.Account,CollectionRules.SpendingId)+1;
                tier<=CollectionRules.Claimed(draft.Account,CollectionRules.SpendingId);tier++)
                draft.Account.Rewards.Balance=AccountRewards.Credit(draft.Account.Rewards.Balance,CollectionRules.Find(CollectionRules.SpendingId).Rewards[tier-1].Crystals);
            draft.Account.Rewards.Collections(draft.Account);
            if(RequiresBuildTransition(draft.Combat)&&CollectionRules.Factor(_state.Account,CollectionBonus.Vitality)!=CollectionRules.Factor(draft.Account,CollectionBonus.Vitality))
            {if(transition==null)return "LiveStatPolicyRequired";transition.Apply(_state.Copy(),draft,PrimaryStatKind.Vitality);}
            return null;
        }
    }
}
