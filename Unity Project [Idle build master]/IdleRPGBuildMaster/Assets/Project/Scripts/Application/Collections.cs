using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Domain;

namespace IBM.Application
{
    public enum CollectionBonus { Exp, Vitality, Reset, PortableEquip, Crystals, CarrySlot, Strength, Dexterity, Agility, Accuracy, Block, Regen, Evasion, MaxDamage, PowerUnlock, Egg }
    // One immutable reward per tier: a factor OR an unlock, never a bundle.
    public sealed class CollectionTierReward
    {
        public CollectionBonus Bonus {get;}
        public double Factor {get;}
        public GameNumber NumberFactor {get;}
        public long Crystals {get;}
        public PetRarity Egg {get;}
        public CollectionTierReward(CollectionBonus bonus,double factor,GameNumber numberFactor,long crystals=0,PetRarity egg=default)
        {
            if(bonus==CollectionBonus.PortableEquip&&(factor!=1||numberFactor!=GameNumber.One))throw new ArgumentException("An unlock cannot also grant a stat factor.");
            if(crystals<0||crystals>0&&bonus!=CollectionBonus.Crystals)throw new ArgumentException("Invalid crystal reward.");
            if ((bonus == CollectionBonus.Egg) != PetAccountState.IsEgg(egg))
                throw new ArgumentException("An egg reward requires an egg rarity.");
            Bonus=bonus;Factor=factor;NumberFactor=numberFactor;Crystals=crystals;Egg=egg;
        }
    }
    // Authored starter mechanics from Docs/Content/Collections.md. No Unity/UI dependency.
    public sealed class CollectionDefinition
    {
        public string Id { get; }
        public string Section {get;set;}
        public long[] SecondaryThresholds {get;set;}
        public bool Offline {get;set;}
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
        public bool Repeats => Id == "END";
        public long ThresholdAt(int tier) => tier <= Thresholds.Count ? Thresholds[tier-1] : Repeats ? checked(300L + 100L * (tier-Thresholds.Count)) : throw new ArgumentOutOfRangeException(nameof(tier));
        public CollectionTierReward RewardAt(int tier) => tier <= Rewards.Count ? Rewards[tier-1] : Repeats ? new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,100) : throw new ArgumentOutOfRangeException(nameof(tier));
        public double TierFactor(int tier) => RewardAt(tier).Factor;
    }
    public static class CollectionRules
    {
        public const int Version=5;
        public const string SpendingId="C025";
        public const string BossEggTrackId="boss-eggs";
        static readonly long[] spendingAmounts = {5,10,20,25,30,40,60,75,100,150,200,0};
        public static bool EarnedCarrySlot(AccountState account)=>Claimed(account,SpendingId)==spendingAmounts.Length;
        static CollectionDefinition SpendingTrack()
        {
            var track=new CollectionDefinition(SpendingId,null,null,CollectionBonus.Crystals,100,
                50,150,300,500,800,1200,1800,2500,3500,5000,7500,10000) {Section="legacy"};
            for(int i=0;i<spendingAmounts.Length-1;i++)
                track=track.WithReward(i+1,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,spendingAmounts[i]));
            return track.WithReward(spendingAmounts.Length,new CollectionTierReward(CollectionBonus.CarrySlot,1,GameNumber.One));
        }
        static CollectionDefinition BossEggTrack()
        {
            var rarities = new[] { PetRarity.Common, PetRarity.Uncommon, PetRarity.Rare, PetRarity.Epic, PetRarity.Epic };
            var track = new CollectionDefinition(BossEggTrackId, null, null, CollectionBonus.Exp, 100, 4, 5, 6, 7, 8)
                { Section = "boss", Offline = false };
            for (int i = 0; i < rarities.Length; i++)
                track = track.WithReward(i + 1, new CollectionTierReward(CollectionBonus.Egg, 1, GameNumber.One, egg: rarities[i]));
            return track;
        }
        public static IReadOnlyList<CollectionDefinition> All {get;private set;}=Array.AsReadOnly(new[] {
            new CollectionDefinition("W1",null,"location-01.stage-01",CollectionBonus.Exp,100,15,150,1500,15000,150000) { Section="world", Offline=true }.WithReward(1,new CollectionTierReward(CollectionBonus.Exp,1+2/100d,GameNumber.Create(102,-2))).WithReward(2,new CollectionTierReward(CollectionBonus.Strength,1+1/100d,GameNumber.Create(101,-2))).WithReward(3,new CollectionTierReward(CollectionBonus.Exp,1+4/100d,GameNumber.Create(104,-2))).WithReward(4,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,20)).WithReward(5,new CollectionTierReward(CollectionBonus.Exp,1+9/100d,GameNumber.Create(109,-2))),
            new CollectionDefinition("W2",null,"location-02.stage-01",CollectionBonus.Exp,100,15,75,300,1500,7500) { Section="world", Offline=true }.WithReward(1,new CollectionTierReward(CollectionBonus.Exp,1+2/100d,GameNumber.Create(102,-2))).WithReward(2,new CollectionTierReward(CollectionBonus.Vitality,1+1/100d,GameNumber.Create(101,-2))).WithReward(3,new CollectionTierReward(CollectionBonus.Exp,1+4/100d,GameNumber.Create(104,-2))).WithReward(4,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,20)).WithReward(5,new CollectionTierReward(CollectionBonus.Exp,1+9/100d,GameNumber.Create(109,-2))),
            new CollectionDefinition("W3",null,"location-03.stage-01",CollectionBonus.Exp,100,15,75,300,1500,7500) { Section="world", Offline=true }.WithReward(1,new CollectionTierReward(CollectionBonus.Exp,1+2/100d,GameNumber.Create(102,-2))).WithReward(2,new CollectionTierReward(CollectionBonus.Dexterity,1+1/100d,GameNumber.Create(101,-2))).WithReward(3,new CollectionTierReward(CollectionBonus.Exp,1+4/100d,GameNumber.Create(104,-2))).WithReward(4,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,20)).WithReward(5,new CollectionTierReward(CollectionBonus.Exp,1+9/100d,GameNumber.Create(109,-2))),
            new CollectionDefinition("W4",null,"location-04.stage-01",CollectionBonus.Exp,100,15,75,300,1500,7500) { Section="world", Offline=true }.WithReward(1,new CollectionTierReward(CollectionBonus.Exp,1+2/100d,GameNumber.Create(102,-2))).WithReward(2,new CollectionTierReward(CollectionBonus.Agility,1+1/100d,GameNumber.Create(101,-2))).WithReward(3,new CollectionTierReward(CollectionBonus.Exp,1+4/100d,GameNumber.Create(104,-2))).WithReward(4,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,20)).WithReward(5,new CollectionTierReward(CollectionBonus.Exp,1+9/100d,GameNumber.Create(109,-2))),
            new CollectionDefinition("W5",null,"location-05.stage-01",CollectionBonus.Exp,100,15,75,300,1500,7500) { Section="world", Offline=true }.WithReward(1,new CollectionTierReward(CollectionBonus.Exp,1+2/100d,GameNumber.Create(102,-2))).WithReward(2,new CollectionTierReward(CollectionBonus.Accuracy,1+1/100d,GameNumber.Create(101,-2))).WithReward(3,new CollectionTierReward(CollectionBonus.Exp,1+4/100d,GameNumber.Create(104,-2))).WithReward(4,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,20)).WithReward(5,new CollectionTierReward(CollectionBonus.Exp,1+9/100d,GameNumber.Create(109,-2))),
            new CollectionDefinition("W6",null,"location-06.stage-01",CollectionBonus.Exp,100,15,75,300,1500,7500) { Section="world", Offline=true }.WithReward(1,new CollectionTierReward(CollectionBonus.Exp,1+2/100d,GameNumber.Create(102,-2))).WithReward(2,new CollectionTierReward(CollectionBonus.Block,1+1/100d,GameNumber.Create(101,-2))).WithReward(3,new CollectionTierReward(CollectionBonus.Exp,1+4/100d,GameNumber.Create(104,-2))).WithReward(4,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,20)).WithReward(5,new CollectionTierReward(CollectionBonus.Exp,1+9/100d,GameNumber.Create(109,-2))),
            new CollectionDefinition("W7",null,"location-07.stage-01",CollectionBonus.Exp,100,15,75,300,1500,7500) { Section="world", Offline=true }.WithReward(1,new CollectionTierReward(CollectionBonus.Exp,1+2/100d,GameNumber.Create(102,-2))).WithReward(2,new CollectionTierReward(CollectionBonus.Regen,1+1/100d,GameNumber.Create(101,-2))).WithReward(3,new CollectionTierReward(CollectionBonus.Exp,1+4/100d,GameNumber.Create(104,-2))).WithReward(4,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,20)).WithReward(5,new CollectionTierReward(CollectionBonus.Exp,1+9/100d,GameNumber.Create(109,-2))),
            new CollectionDefinition("W8",null,"location-08.stage-01",CollectionBonus.Exp,100,15,75,300,1500,7500) { Section="world", Offline=true }.WithReward(1,new CollectionTierReward(CollectionBonus.Exp,1+2/100d,GameNumber.Create(102,-2))).WithReward(2,new CollectionTierReward(CollectionBonus.Evasion,1+1/100d,GameNumber.Create(101,-2))).WithReward(3,new CollectionTierReward(CollectionBonus.Exp,1+4/100d,GameNumber.Create(104,-2))).WithReward(4,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,20)).WithReward(5,new CollectionTierReward(CollectionBonus.Exp,1+9/100d,GameNumber.Create(109,-2))),
            new CollectionDefinition("B1",null,"location-01.boss",CollectionBonus.Exp,100,1,4,12,35,110) { Section="boss", Offline=false }.WithReward(1,new CollectionTierReward(CollectionBonus.Strength,1+1/100d,GameNumber.Create(101,-2))).WithReward(2,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,5)).WithReward(3,new CollectionTierReward(CollectionBonus.Strength,1+1/100d,GameNumber.Create(101,-2))).WithReward(4,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,20)).WithReward(5,new CollectionTierReward(CollectionBonus.Strength,1+2/100d,GameNumber.Create(102,-2))),
            new CollectionDefinition("B2",null,"location-02.boss",CollectionBonus.Exp,100,1,4,12,35,110) { Section="boss", Offline=false }.WithReward(1,new CollectionTierReward(CollectionBonus.Vitality,1+1/100d,GameNumber.Create(101,-2))).WithReward(2,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,5)).WithReward(3,new CollectionTierReward(CollectionBonus.Vitality,1+1/100d,GameNumber.Create(101,-2))).WithReward(4,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,20)).WithReward(5,new CollectionTierReward(CollectionBonus.Vitality,1+2/100d,GameNumber.Create(102,-2))),
            new CollectionDefinition("B3",null,"location-03.boss",CollectionBonus.Exp,100,1,4,12,35,110) { Section="boss", Offline=false }.WithReward(1,new CollectionTierReward(CollectionBonus.Dexterity,1+1/100d,GameNumber.Create(101,-2))).WithReward(2,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,5)).WithReward(3,new CollectionTierReward(CollectionBonus.Dexterity,1+1/100d,GameNumber.Create(101,-2))).WithReward(4,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,20)).WithReward(5,new CollectionTierReward(CollectionBonus.Dexterity,1+2/100d,GameNumber.Create(102,-2))),
            new CollectionDefinition("B4",null,"location-04.boss",CollectionBonus.Exp,100,1,4,12,35,110) { Section="boss", Offline=false }.WithReward(1,new CollectionTierReward(CollectionBonus.Agility,1+1/100d,GameNumber.Create(101,-2))).WithReward(2,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,5)).WithReward(3,new CollectionTierReward(CollectionBonus.Agility,1+1/100d,GameNumber.Create(101,-2))).WithReward(4,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,20)).WithReward(5,new CollectionTierReward(CollectionBonus.Agility,1+2/100d,GameNumber.Create(102,-2))),
            new CollectionDefinition("B5",null,"location-05.boss",CollectionBonus.Exp,100,1,4,12,35,110) { Section="boss", Offline=false }.WithReward(1,new CollectionTierReward(CollectionBonus.Accuracy,1+1/100d,GameNumber.Create(101,-2))).WithReward(2,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,5)).WithReward(3,new CollectionTierReward(CollectionBonus.Accuracy,1+1/100d,GameNumber.Create(101,-2))).WithReward(4,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,20)).WithReward(5,new CollectionTierReward(CollectionBonus.Accuracy,1+2/100d,GameNumber.Create(102,-2))),
            new CollectionDefinition("B6",null,"location-06.boss",CollectionBonus.Exp,100,1,4,12,35,110) { Section="boss", Offline=false }.WithReward(1,new CollectionTierReward(CollectionBonus.Block,1+1/100d,GameNumber.Create(101,-2))).WithReward(2,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,5)).WithReward(3,new CollectionTierReward(CollectionBonus.Block,1+1/100d,GameNumber.Create(101,-2))).WithReward(4,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,20)).WithReward(5,new CollectionTierReward(CollectionBonus.Block,1+2/100d,GameNumber.Create(102,-2))),
            new CollectionDefinition("B7",null,"location-07.boss",CollectionBonus.Exp,100,1,4,12,35,110) { Section="boss", Offline=false }.WithReward(1,new CollectionTierReward(CollectionBonus.Regen,1+1/100d,GameNumber.Create(101,-2))).WithReward(2,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,5)).WithReward(3,new CollectionTierReward(CollectionBonus.Regen,1+1/100d,GameNumber.Create(101,-2))).WithReward(4,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,20)).WithReward(5,new CollectionTierReward(CollectionBonus.Regen,1+2/100d,GameNumber.Create(102,-2))),
            new CollectionDefinition("B8",null,"location-08.boss",CollectionBonus.Exp,100,1,4,12,35,110) { Section="boss", Offline=false }.WithReward(1,new CollectionTierReward(CollectionBonus.Evasion,1+1/100d,GameNumber.Create(101,-2))).WithReward(2,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,5)).WithReward(3,new CollectionTierReward(CollectionBonus.Evasion,1+1/100d,GameNumber.Create(101,-2))).WithReward(4,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,20)).WithReward(5,new CollectionTierReward(CollectionBonus.Evasion,1+2/100d,GameNumber.Create(102,-2))),
            new CollectionDefinition("G1",null,null,CollectionBonus.Exp,100,15,150,1500,15000,150000) { Section="gear", Offline=true }.WithReward(1,new CollectionTierReward(CollectionBonus.Exp,1+2/100d,GameNumber.Create(102,-2))).WithReward(2,new CollectionTierReward(CollectionBonus.MaxDamage,1+1/100d,GameNumber.Create(101,-2))).WithReward(3,new CollectionTierReward(CollectionBonus.Exp,1+6/100d,GameNumber.Create(106,-2))).WithReward(4,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,25)).WithReward(5,new CollectionTierReward(CollectionBonus.Exp,1+12/100d,GameNumber.Create(112,-2))),
            new CollectionDefinition("G2",null,null,CollectionBonus.Exp,100,2,4,8,12,16) { Section="gear", Offline=true, SecondaryThresholds=new long[]{3,8,20,40,70} }.WithReward(1,new CollectionTierReward(CollectionBonus.Exp,1+2/100d,GameNumber.Create(102,-2))).WithReward(2,new CollectionTierReward(CollectionBonus.Vitality,1+1/100d,GameNumber.Create(101,-2))).WithReward(3,new CollectionTierReward(CollectionBonus.Exp,1+6/100d,GameNumber.Create(106,-2))).WithReward(4,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,25)).WithReward(5,new CollectionTierReward(CollectionBonus.Exp,1+12/100d,GameNumber.Create(112,-2))),
            new CollectionDefinition("G3",null,null,CollectionBonus.Exp,100,4) { Section="gear", Offline=false }.WithReward(1,new CollectionTierReward(CollectionBonus.Vitality,1+2/100d,GameNumber.Create(102,-2))),
            new CollectionDefinition("G4",null,null,CollectionBonus.Exp,100,4) { Section="gear", Offline=false }.WithReward(1,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,10)),
            new CollectionDefinition("P1",null,null,CollectionBonus.Exp,100,15,30,50,65,78) { Section="powers", Offline=false, SecondaryThresholds=new long[]{5,15,30,45,60} }.WithReward(1,new CollectionTierReward(CollectionBonus.Exp,1+2/100d,GameNumber.Create(102,-2))).WithReward(2,new CollectionTierReward(CollectionBonus.Dexterity,1+1/100d,GameNumber.Create(101,-2))).WithReward(3,new CollectionTierReward(CollectionBonus.Exp,1+6/100d,GameNumber.Create(106,-2))).WithReward(4,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,20)).WithReward(5,new CollectionTierReward(CollectionBonus.Exp,1+12/100d,GameNumber.Create(112,-2))),
            new CollectionDefinition("P2",null,null,CollectionBonus.Exp,100,10,20,30,45,60) { Section="powers", Offline=false }.WithReward(1,new CollectionTierReward(CollectionBonus.Exp,1+2/100d,GameNumber.Create(102,-2))).WithReward(2,new CollectionTierReward(CollectionBonus.Accuracy,1+1/100d,GameNumber.Create(101,-2))).WithReward(3,new CollectionTierReward(CollectionBonus.Exp,1+6/100d,GameNumber.Create(106,-2))).WithReward(4,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,20)).WithReward(5,new CollectionTierReward(CollectionBonus.Exp,1+12/100d,GameNumber.Create(112,-2))),
            new CollectionDefinition("P3",null,null,CollectionBonus.Exp,100,2,4,8) { Section="powers", Offline=false }.WithReward(1,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,5)).WithReward(2,new CollectionTierReward(CollectionBonus.Dexterity,1+1/100d,GameNumber.Create(101,-2))).WithReward(3,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,10)),
            new CollectionDefinition("P4",null,null,CollectionBonus.Exp,100,100) { Section="powers", Offline=false }.WithReward(1,new CollectionTierReward(CollectionBonus.PowerUnlock,1,GameNumber.One)),
            new CollectionDefinition("M1",null,null,CollectionBonus.Exp,100,1) { Section="combat", Offline=false }.WithReward(1,new CollectionTierReward(CollectionBonus.Vitality,1+2/100d,GameNumber.Create(102,-2))),
            new CollectionDefinition("M2",null,null,CollectionBonus.Exp,100,1) { Section="combat", Offline=false }.WithReward(1,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,5)),
            new CollectionDefinition("M3",null,null,CollectionBonus.Exp,100,1) { Section="combat", Offline=false }.WithReward(1,new CollectionTierReward(CollectionBonus.Regen,1+2/100d,GameNumber.Create(102,-2))),
            new CollectionDefinition("M4",null,null,CollectionBonus.Exp,100,1) { Section="combat", Offline=false }.WithReward(1,new CollectionTierReward(CollectionBonus.Evasion,1+2/100d,GameNumber.Create(102,-2))),
            new CollectionDefinition("M5",null,null,CollectionBonus.Exp,100,1) { Section="combat", Offline=false }.WithReward(1,new CollectionTierReward(CollectionBonus.Block,1+2/100d,GameNumber.Create(102,-2))),
            new CollectionDefinition("M6",null,null,CollectionBonus.Exp,100,1) { Section="combat", Offline=false }.WithReward(1,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,5)),
            new CollectionDefinition("M7",null,null,CollectionBonus.Exp,100,1) { Section="combat", Offline=false }.WithReward(1,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,5)),
            new CollectionDefinition("M8",null,null,CollectionBonus.Exp,100,1) { Section="combat", Offline=false }.WithReward(1,new CollectionTierReward(CollectionBonus.Accuracy,1+2/100d,GameNumber.Create(102,-2))),
            new CollectionDefinition("E1",null,"location-01.stage-08",CollectionBonus.Exp,100,2,15,100,1500,15000) { Section="gear", Offline=true }.WithReward(1,new CollectionTierReward(CollectionBonus.Vitality,1+1/100d,GameNumber.Create(101,-2))).WithReward(2,new CollectionTierReward(CollectionBonus.Vitality,1+1/100d,GameNumber.Create(101,-2))).WithReward(3,new CollectionTierReward(CollectionBonus.PortableEquip,1,GameNumber.One)).WithReward(4,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,10)).WithReward(5,new CollectionTierReward(CollectionBonus.Vitality,1+2/100d,GameNumber.Create(102,-2))),
            EndlessTrack(),
            SpendingTrack(),
        }.Append(BossEggTrack()).ToArray());
        static CollectionDefinition EndlessTrack()
        {
            var d = new CollectionDefinition("END",null,null,CollectionBonus.Exp,100,1,10,20,30,50,75,100,150,200,300) {Section="endless", Offline=false};
            int[] exp={10,10,20,20,40}; long[] crystals={40,60,80,100,120};
            for(int i=0;i<5;i++) { d=d.WithReward(i*2+1,new CollectionTierReward(CollectionBonus.Exp,1+exp[i]/100d,GameNumber.Create(100+exp[i],-2))); d=d.WithReward(i*2+2,new CollectionTierReward(CollectionBonus.Crystals,1,GameNumber.One,crystals[i])); }
            return d;
        }
        public static string Signature => BuildSignature(All);
        internal static string PreviousSignature => BuildSignature(All.Where(d => d.Id != BossEggTrackId));
        private static string BuildSignature(IEnumerable<CollectionDefinition> rows) =>
            string.Join(";",rows.Select(d=>d.Id+":"+string.Join(",",d.Thresholds)+":"+string.Join(",",d.SecondaryThresholds??Array.Empty<long>())+":"+string.Join(",",d.Rewards.Select(r=>((int)r.Bonus)+"/"+r.NumberFactor.Coefficient+"/"+r.NumberFactor.Exponent+"/"+r.Crystals+(r.Egg == default ? "" : "/" + (int)r.Egg)))));
        public static void Configure(IReadOnlyList<CollectionDefinition> definitions)
        {
            if(definitions==null||definitions.Count!=All.Count)throw new ArgumentException("Collection definition count mismatch.");
            var ordered=new List<CollectionDefinition>();
            foreach(var old in All){var found=definitions.Single(x=>x.Id==old.Id);ordered.Add(found);}
            All=ordered.AsReadOnly();
        }
        public static readonly string[] NamedItemIds={"hobgoblin-bulwark","quarry-sigil","scout-charm","warden-heart","goblin-warhorn","quarry-mail","raider-blade","citadel-greaves","amber-bough","grove-crown","frostguard","winterstep","sunstone-edge","solar-focus","elder-root","ruin-helm"};
        public static bool IsNamedItem(ContentId id)=>Array.IndexOf(NamedItemIds,id.Value)>=0;
        public static CollectionDefinition Find(string id) {foreach(var d in All)if(d.Id==id)return d;return null;}
        private static int BossEggProgress(AccountState account)
        {
            if (account.Pets.Catalog == null) return 0;
            int boss = 4;
            while (boss <= 8 && account.DefeatedBosses.Contains(new ContentId("location-0" + boss + ".boss"))) boss++;
            return boss == 4 ? 0 : boss - 1;
        }
        public static long Counter(AccountState account,string id)=>id==BossEggTrackId?BossEggProgress(account):id=="END"?account.EndlessBest:id==SpendingId?account.Rewards.CrystalsSpent:id=="P1"?account.UnlockedPowers.Count:id=="G2"?account.CollectionHistory.NamedItems.Count:id=="P2"?account.CollectionHistory.BossPowers.Count:id=="P3"?account.CollectionHistory.Builds.Count:id=="P4"?(account.UnlockedPowers.Contains(new ContentId("N31"))?100:0):account.CollectionCounters.TryGetValue(new ContentId(id),out long n)?n:0;
        public static int Claimed(AccountState account,string id)=>account.CollectionClaims.TryGetValue(new ContentId(id),out long n)?checked((int)n):0;
        public static long SecondaryCounter(AccountState a,string id)=>id=="G2"?a.CollectionHistory.NamedFinds:id=="P1"?a.CollectionHistory.ChosenPowers.Count:0;
        public static int Earned(AccountState account,CollectionDefinition d)
        {int n=0;long value=Counter(account,d.Id);foreach(long t in d.Thresholds)if(value>=t && (d.SecondaryThresholds==null||SecondaryCounter(account,d.Id)>=d.SecondaryThresholds[n]))n++;else break;return n+(d.Repeats?(int)EndlessProgression.RepeatEarned(account.EndlessBest):0);}
        public static double TrackFactor(AccountState account,CollectionDefinition d)
        {double f=1;for(int i=1;i<=Math.Min(Claimed(account,d.Id),d.Thresholds.Count);i++)f+=d.TierFactor(i)-1;return f;}
        public static double Factor(AccountState account,CollectionBonus bonus)
        {double f=1;if(account!=null)foreach(var d in All)for(int i=0;i<Math.Min(Claimed(account,d.Id),d.Thresholds.Count);i++)if(d.Rewards[i].Bonus==bonus)f+=d.Rewards[i].Factor-1;return f;}
        public static GameNumber FactorNumber(AccountState account,CollectionBonus bonus)
        {
            var result=GameNumber.One;
            if(account!=null)foreach(var d in All)for(int i=0;i<Math.Min(Claimed(account,d.Id),d.Thresholds.Count);i++)if(d.Rewards[i].Bonus==bonus)result=result.Add(d.Rewards[i].NumberFactor.Subtract(GameNumber.One));
            return result;
        }
        public static bool PortableEquipUnlocked(AccountState account)
        {if(account!=null)foreach(var d in All)for(int i=0;i<Math.Min(Claimed(account,d.Id),d.Thresholds.Count);i++)if(d.Rewards[i].Bonus==CollectionBonus.PortableEquip)return true;return false;}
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
            bool standard=state.Run.ProgressScopeId==RunRulesetDefinition.StandardScope;
            if(standard&&int.TryParse(stage.LocationId.Value.Replace("location-",""),out int location)&&location>=1&&location<=8)
                Add(state.Account,(stage.IsBossStage?"B":"W")+location,clears);
            if(standard&&stage.Id.Value=="location-01.stage-08")Add(state.Account,"E1",clears);
            Add(state.Account,"G1",items.Count);
            foreach(var item in items)if(IsNamedItem(item.DefinitionId))
            {
                state.Account.CollectionHistory.NamedItems.Add(item.DefinitionId);
                if(state.Account.CollectionHistory.NamedFinds<long.MaxValue)state.Account.CollectionHistory.NamedFinds++;
            }
        }
        internal static void Observe(GameState state)
        {
            var equipped=new HashSet<ulong>(state.Run.EquippedItems.Values);
            var items=state.Run.Inventory.Where(x=>equipped.Contains(x.InstanceId)).ToArray();
            if(items.Count(x=>x.Rarity>=ItemRarity.Legendary)>=4)Set(state.Account,"G3",4);
            if(items.Where(x=>IsNamedItem(x.DefinitionId)).Select(x=>x.DefinitionId).Distinct().Count()>=4)Set(state.Account,"G4",4);
        }
        static void Set(AccountState a,string id,long value)=>a.CollectionCounters[new ContentId(id)]=Math.Max(Counter(a,id),value);
        internal static void Victory(GameState state,StageDefinition stage)
        {
            var c=state.Combat;var r=c.Collections;var a=state.Account;
            var enemies=c.Actors.Where(x=>!x.IsHero).ToArray();
            if(enemies.Length==3&&!r.Died&&enemies.All(x=>x.ConnectedHits>0))Set(a,"M1",1);
            if(!stage.IsBossStage||state.Run.ProgressScopeId!=RunRulesetDefinition.StandardScope)return;
            a.CollectionHistory.BossPowers.UnionWith(state.Run.OwnedPowers);
            if(stage.LocationId.Value=="location-01")a.CollectionHistory.ObserveFirstBoss(state.Run.OwnedPowers);
            if(r.LowHpFinisher)Set(a,"M2",1);
            if(!r.Died&&!c.StartHp.IsZero&&r.HpLost.CompareTo(c.StartHp.Multiply(GameNumber.FromInt64(3)))>=0)Set(a,"M3",1);
            if(r.Dodges>=10&&r.HpLost.IsZero&&!r.Died)Set(a,"M4",1);
            if(r.Blocks>=20)Set(a,"M5",1);
            if(c.Time.Microseconds-r.StartedAt-r.DownedMicros>=60000000)Set(a,"M6",1);
            if(c.Revived)Set(a,"M7",1);
            if(r.BestStreak>=20)Set(a,"M8",1);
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
        public long SecondaryCounter {get;}
        public int Earned {get;}
        public int Claimed {get;}
        public bool HasCopy {get;}
        public bool SourceImplemented {get;}
        public double Progress(int tier)=>Math.Min(1,Math.Min((double)Counter/Definition.ThresholdAt(tier),Definition.SecondaryThresholds==null?1:(double)SecondaryCounter/Definition.SecondaryThresholds[tier-1]));
        public bool Complete=>!Definition.Repeats&&Claimed==Definition.Thresholds.Count;
        public int Available=>Earned-Claimed;
        public CollectionData(CollectionDefinition d,AccountState account,RunState run,ContentCatalog catalog)
        {
            SecondaryCounter=CollectionRules.SecondaryCounter(account,d.Id);Definition=d;Counter=CollectionRules.Counter(account,d.Id);Earned=CollectionRules.Earned(account,d);Claimed=CollectionRules.Claimed(account,d.Id);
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
            var rows=new List<CollectionData>();foreach(var d in CollectionRules.All)if((!d.Repeats||EndlessProgression.Unlocked(state.Account))&&(d.Id!=CollectionRules.BossEggTrackId||state.Account.Pets.Catalog!=null))rows.Add(new CollectionData(d,state.Account,state.Run,catalog));return rows;
        }
        public Dictionary<CollectionBonus,double> Factors {get;}=new Dictionary<CollectionBonus,double>();
        public CollectionsData(GameState state,ContentCatalog catalog):this(BuildRows(state,catalog),CollectionRules.Factor(state.Account,CollectionBonus.Exp),CollectionRules.Factor(state.Account,CollectionBonus.Vitality),CollectionRules.Factor(state.Account,CollectionBonus.Reset),CollectionRules.PortableEquipUnlocked(state.Account))
        {foreach(CollectionBonus b in Enum.GetValues(typeof(CollectionBonus)))Factors[b]=CollectionRules.Factor(state.Account,b);}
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
            foreach(var definition in CollectionRules.All)
                for(int tier=CollectionRules.Claimed(_state.Account,definition.Id)+1;tier<=CollectionRules.Claimed(draft.Account,definition.Id);tier++)
                {
                    var reward = definition.RewardAt(tier);
                    if (reward.Bonus == CollectionBonus.Egg && !draft.Account.Pets.GrantEgg(reward.Egg)) return "EggCountLimit";
                    draft.Account.Rewards.Balance=AccountRewards.Credit(draft.Account.Rewards.Balance,reward.Crystals);
                }
            draft.Account.Rewards.Collections(draft.Account);
            if(RequiresBuildTransition(draft.Combat)&&Enum.GetValues(typeof(CollectionBonus)).Cast<CollectionBonus>().Any(b=>CollectionRules.Factor(_state.Account,b)!=CollectionRules.Factor(draft.Account,b)))
            {if(transition==null)return "LiveStatPolicyRequired";transition.Apply(_state.Copy(),draft,PrimaryStatKind.Vitality);}
            return null;
        }
    }
}
