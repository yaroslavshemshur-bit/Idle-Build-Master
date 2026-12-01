using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    public sealed class HeroScreenData
    {
        public static IReadOnlyList<CombatStat> DerivedStatOrder { get; } = Array.AsReadOnly(new[]
        {
            CombatStat.MinDamage, CombatStat.MaxDamage, CombatStat.MaxHp, CombatStat.RegenPerSecond,
            CombatStat.Block, CombatStat.Accuracy, CombatStat.Evasion, CombatStat.AttackSpeedRating,
            CombatStat.CriticalChance, CombatStat.CriticalDamage
        });
        public string RunId { get; internal set; }
        public string EquippedSkinId { get; internal set; }
        public CombatPetData RearPet { get; internal set; }
        public CombatPetData FrontPet { get; internal set; }
        public string EncounterId { get; internal set; }
        public object EncounterToken { get; internal set; }
        public bool EncounterActive { get; internal set; }
        public string PowerOfferContext { get; internal set; }
        public string PowerOfferMilestoneId { get; internal set; }
        public int PowerOfferPoint { get; internal set; }
        public IReadOnlyList<PowerDescriptionData> PowerCandidates { get; internal set; }
        public long Revision { get; internal set; }
        public string LocationId { get; internal set; }
        public int Stage { get; internal set; }
        public int Appearance { get; internal set; }
        public int StageCount { get; internal set; }
        public long Clears { get; internal set; }
        public int Required { get; internal set; }
        public long HudClears { get; internal set; }
        public bool HasBossMarker { get; internal set; }
        public double Progress { get; internal set; }
        public bool AutoPush { get; internal set; }
        public GameNumber Exp { get; internal set; }
        public GameNumber ExpMultiplier { get; internal set; }
        public DerivedStats Derived { get; internal set; }
        public IReadOnlyList<PrimaryParameterData> PrimaryParameters { get; internal set; }
        public IReadOnlyList<HeroStatSource> StatSources { get; internal set; }
        public IReadOnlyList<HeroStatSource> ExpSources { get; internal set; }
        public IReadOnlyList<string> DerivedFormulas { get; internal set; }
        public GameNumber AttackSpeedRatingScale { get; internal set; }
        public GameNumber FlatAttackFrequency { get; internal set; }
        public GameNumber OrdinaryMinDamage { get; internal set; }
        public bool MinimumReplaced { get; internal set; }
        public IReadOnlyList<PurchaseData> Purchases { get; internal set; }
        public IReadOnlyList<ActorData> Actors { get; internal set; }
        public IReadOnlyList<string> OwnedPowers { get; internal set; }
        public IReadOnlyList<string> PowerOffer { get; internal set; }
        public string BossPhase { get; internal set; }
        public long BossBreak { get; internal set; }
        public bool IsBoss { get; internal set; }
        public long BossBreakRequired { get; internal set; }
        public double BossSeconds { get; internal set; }
    }
    public readonly struct CombatPetData
    {
        public ulong InstanceId { get; }
        public ContentId Species { get; }
        public PetRarity Rarity { get; }

        internal CombatPetData(ulong instanceId, ContentId species, PetRarity rarity) =>
            (InstanceId, Species, Rarity) = (instanceId, species, rarity);
    }

    public readonly struct PrimaryParameterData
    {
        public readonly PrimaryStatKind Stat;
        public readonly GameNumber Value, Baseline;
        public readonly long PurchaseCount;
        public readonly GameNumber PurchaseGrowth,LinearGrowthFactor,Starting;
        public readonly double GrowthExponent;
        public readonly IReadOnlyList<HeroStatSource> Sources;
        public PrimaryParameterData(PrimaryStatKind stat, GameNumber value, GameNumber baseline, IReadOnlyList<HeroStatSource> sources,long purchaseCount=0,GameNumber purchaseGrowth=default,GameNumber linearGrowthFactor=default,double growthExponent=0)
        { Stat=stat; Value=value; Baseline=baseline; Sources=sources; PurchaseCount=purchaseCount;PurchaseGrowth=purchaseGrowth;LinearGrowthFactor=linearGrowthFactor;GrowthExponent=growthExponent;Starting=baseline.Subtract(purchaseGrowth); }
    }
    public readonly struct HeroStatSource
    {
        public readonly string Category, Id, Condition;
        public readonly StatModifier Modifier;
        public readonly int Level;
        public readonly ulong InstanceId;
        public HeroStatSource(string category,string id,StatModifier modifier,int level=0,string condition="always",ulong instanceId=0)
        { Category=category; Id=id; Modifier=modifier; Level=level; Condition=condition;InstanceId=instanceId; }
    }
    public readonly struct PurchaseData
    {
        public readonly PrimaryStatKind Stat;
        public readonly GameNumber Value, Gain, Cost;
        public readonly long Count;
        public readonly bool Affordable;
        public PurchaseData(PrimaryStatKind stat, GameNumber value, GameNumber gain, GameNumber cost, long count, bool affordable)
        { Stat=stat; Value=value; Gain=gain; Cost=cost; Count=count; Affordable=affordable; }
    }
    public readonly struct EffectData
    {
        public readonly ActiveStateKind Kind;
        public readonly StateDisposition Disposition;
        public readonly string IconId, NameId, EndCondition, DetailId;
        public readonly ulong OwnerId, SourceActorId, TargetId;
        public readonly GameNumber Amount;
        public readonly IReadOnlyList<StateDeadline> Deadlines;
        public double? RemainingSeconds => Kind==ActiveStateKind.Timed || Deadlines?.Count>0 ? Seconds : (double?)null;
        public readonly string Id;
        public readonly int Stacks;
        public readonly double Seconds;
        public readonly ulong InstanceId;
        public readonly long CreatedAt;
        public readonly double Duration;
        public readonly string SourceId;
        public readonly EffectDefinition Definition;
        public EffectData(string id, int stacks, double seconds, ulong instanceId=0, long createdAt=0,
            double duration=0, string sourceId=null, EffectDefinition definition=null,
            ActiveStateKind kind=ActiveStateKind.Timed, StateDisposition disposition=StateDisposition.Neutral,
            string iconId=null,string nameId=null,string endCondition=null,string detailId=null,
            ulong ownerId=0,ulong sourceActorId=0,ulong targetId=0,GameNumber amount=default,
            IReadOnlyList<StateDeadline> deadlines=null)
        { Id=id; Stacks=stacks; Seconds=seconds; InstanceId=instanceId; CreatedAt=createdAt;
          Duration=duration; SourceId=sourceId; Definition=definition; Kind=kind; Disposition=disposition;
          IconId=iconId??id; NameId=nameId??id; EndCondition=endCondition; DetailId=detailId;
          OwnerId=ownerId;SourceActorId=sourceActorId;TargetId=targetId;Amount=amount;Deadlines=deadlines; }
    }
    public readonly struct ActorData
    {
        public readonly ulong Id;
        public readonly string DefinitionId;
        public readonly bool Hero, Target, EndlessBoss;
        public readonly string EquippedSkinId;
        public readonly GameNumber Hp, MaxHp, Barrier;
        public readonly ActorLifeState Life;
        public readonly float Readiness;
        public readonly IReadOnlyList<EffectData> Effects;
        public readonly CombatParticipantData Participant;
        public ActorData(ActorState actor, bool target, float readiness, List<EffectData> effects,CombatParticipantData participant=null,GameNumber barrier=default,string equippedSkinId=null)
        { Id=actor.InstanceId; DefinitionId=string.IsNullOrEmpty(actor.VisualDefinitionId.Value)?actor.DefinitionId.Value:actor.VisualDefinitionId.Value; Hero=actor.IsHero; EquippedSkinId=equippedSkinId; Target=target; EndlessBoss=EndlessProgression.IsBoss(actor);
          Hp=actor.Hp; MaxHp=actor.MaxHp; Barrier=barrier; Life=actor.Life; Readiness=readiness; Effects=effects.AsReadOnly(); Participant=participant; }
    }
    public sealed partial class GameSession
    {
        private BalanceCatalog heroScreenBalance;
        private CatalogHeroStatSnapshotProvider screenHeroStats;
        private CatalogEnemyStatsProvider screenEnemyStats;

        public long CombatMicroseconds => _state.Combat.Time.Microseconds;

        // Copies only presentation values: no save graph, mutable state, or RNG is exposed.
        public HeroScreenData ReadHeroScreen(BalanceCatalog balance, int buyMode) => ReadHeroScreen(balance, buyMode, true);

        public HeroScreenData ReadHeroHud(BalanceCatalog balance, int buyMode) => ReadHeroScreen(balance, buyMode, false);

        private CombatPetData ReadCombatPet(int slot)
        {
            var pets = _state.Account.Pets;
            if (_petCatalog == null || !pets.Unlocked ||
                (slot == 1 && pets.LifetimeObtained < _petCatalog.SecondPetLifetime) ||
                !pets.Instances.TryGetValue(pets.EquippedAt(slot), out var instance) ||
                !_petCatalog.Pets.TryGetValue(instance.DefinitionId, out var species))
                return default;
            return new CombatPetData(pets.EquippedAt(slot), species.Id, species.Rarity);
        }

        private HeroScreenData ReadHeroScreen(BalanceCatalog balance, int buyMode, bool includeParticipants)
        {
            if (buyMode != 1 && buyMode != 10 && buyMode != 0) throw new ArgumentOutOfRangeException(nameof(buyMode));
            var run=_state.Run; var combat=_state.Combat;
            var stage=_catalog.Stages[run.SelectedStageId]; var location=_catalog.Locations[stage.LocationId];
            int index=0; for(int i=0;i<location.StageIds.Count;i++) if(location.StageIds[i]==stage.Id) index=i;
            run.StageRequiredClears.TryGetValue(stage.Id,out long clears);
            int required=StageTraversal.Required(run,stage,_state.Account);
            bool endless = EndlessContent.IsStage(stage.Id);
            if (screenHeroStats == null || heroScreenBalance != balance)
            {
                screenHeroStats = new CatalogHeroStatSnapshotProvider(_catalog, balance);
                screenEnemyStats = new CatalogEnemyStatsProvider(_catalog, balance);
                heroScreenBalance = balance;
            }
            var purchases=new List<PurchaseData>();
            for(int i=0;i<4;i++)
            {
                var stat=(PrimaryStatKind)i; var id=PrimaryStatProgression.Id(stat);
                run.PurchasedStats.TryGetValue(id,out long owned);
                long count=buyMode==0?StatPurchaseQuote.PreviewCount(stat,owned,run.Exp,balance):Math.Min(buyMode,long.MaxValue-owned);
                long displayCount=count==0 && owned<long.MaxValue?1:count;
                var cost=buyMode==0 && displayCount>10?StatPurchaseQuote.PreviewCost(stat,owned,displayCount,balance):
                    displayCount==1?PrimaryStatProgression.Cost(stat,owned+1,balance):StatPurchaseQuote.TotalCost(stat,owned,displayCount,balance);
                var value=GameNumber.FromInt64(owned);
                var gain=GameNumber.FromInt64(count);
                purchases.Add(new PurchaseData(stat,value,gain,cost,count,count>0&&(buyMode==0||run.Exp.CompareTo(cost)>=0)));
            }
            ActorState target=null;
            foreach(var actor in combat.Actors)
                if(!actor.IsHero && actor.Life==ActorLifeState.Alive &&
                   (target==null||actor.DistanceFromHero<target.DistanceFromHero||
                    (actor.DistanceFromHero==target.DistanceFromHero&&actor.InstanceId<target.InstanceId))) target=actor;
            var actors=new List<ActorData>();
            var primaryData = screenHeroStats.ReadPrimaryParameters(run, combat, _state.Account, out var resolver,out var statSources);
            var derived = resolver.ResolveDerived();
            var frequencyFormula=resolver.DescribeFrequency(out var ratingScale,out var flatFrequency);
            var derivedFormulas=new List<string>();
            foreach(var stat in HeroScreenData.DerivedStatOrder)
                derivedFormulas.Add(resolver.DescribeBase(stat,balance.Contains(new ContentId("combat.hero.regen.base"))?balance.Require(new ContentId("combat.hero.regen.base"),BalanceValueKind.Number).Number:(GameNumber?)null)+(stat==CombatStat.AttackSpeedRating?"\n"+frequencyFormula:""));
            var inspections = includeParticipants ? ReadCombatParticipants(balance, target) : null;
            if(inspections!=null)foreach(var a in combat.Actors)if(a.IsHero)inspections[a.InstanceId].CurrentSources=statSources.AsReadOnly();
            foreach(var actor in combat.Actors)
            {
                var effects=ReadActiveStates(actor,balance,target);
                double rate=actor.IsHero?derived.AttacksPerSecond:screenEnemyStats.Resolve(actor,combat).AttacksPerSecond;
                double remaining=Math.Max(0,(actor.NextAttackAt.Microseconds-InspectionClock(combat,actor.IsHero))/1000000d);
                float ready=actor.Life==ActorLifeState.Alive?(float)Math.Max(0,Math.Min(1,1-remaining*rate)):0;
                var barrier = GameNumber.Zero;
                if (actor.Life == ActorLifeState.Alive)
                {
                    if (actor.IsHero) barrier = HeroBarrierPool.Total(combat, actor, combat.Time);
                    else foreach (var effect in effects)
                        if (effect.Kind == ActiveStateKind.Barrier) barrier = barrier.Add(effect.Amount);
                }
                actors.Add(new ActorData(actor,target!=null&&target.InstanceId==actor.InstanceId,ready,effects,inspections?[actor.InstanceId],barrier,actor.IsHero?_state.Account.Skins.Equipped.Value:null));
            }
            var expSources=new List<HeroStatSource>();
            void ExpSource(string category,string id,GameNumber factor){if(factor!=GameNumber.One)expSources.Add(new HeroStatSource(category,id,new StatModifier(CombatStat.Strength,StatModifierKind.Multiplier,factor)));}
            ExpSource("collections","",CollectionRules.FactorNumber(_state.Account,CollectionBonus.Exp));
            ExpSource("reset","reset.upgrade.exp.name",ResetRules.ExpFactor(_state.Account));
            ExpSource("effect","exp.progress",ProgressExpRules.Factor(_state.Account));
            ExpSource("effect","boost.title",CombatBoostRules.Factor(_state.Account));
            var powers=new List<string>(); var offers=new List<string>(); var multiplier=CollectionRules.FactorNumber(_state.Account,CollectionBonus.Exp);
            foreach(var id in run.OwnedPowers) { powers.Add(id.Value); if(_catalog.PowerExpModifiers.TryGetValue(id,out var mod)) {multiplier=multiplier.Multiply(mod.Multiplier);ExpSource("power",id.Value,mod.Multiplier);} }
            powers.Sort(StringComparer.Ordinal);
            multiplier=multiplier.Multiply(ResetRules.ExpFactor(_state.Account));
            multiplier=multiplier.Multiply(ProgressExpRules.Factor(_state.Account));
            var bundleExp=_state.Account.Shop.BundleMultiplier;
            multiplier=multiplier.Multiply(bundleExp);
            ExpSource("bundle","",bundleExp);
            var equipmentExp=EquipmentAffixRules.ExpFactor(run,_catalog,_state.Account);multiplier=multiplier.Multiply(equipmentExp);ExpSource("equipment","equipment.stat.ExperienceMultiplier",equipmentExp);
            multiplier=multiplier.Multiply(CombatBoostRules.Factor(_state.Account));
            foreach(var id in run.PendingPowerOffer) offers.Add(id.Value);
            string phase="";long breakRequired=0;double bossSeconds=0;
            foreach(var actor in combat.Actors)
            {
                if(actor.IsHero||!_catalog.Enemies.TryGetValue(actor.DefinitionId,out var enemy)||string.IsNullOrEmpty(enemy.BehaviorId.Value)||!_catalog.BossCycles.TryGetValue(enemy.BehaviorId,out var cycle))continue;
                phase=combat.Boss.PhaseId==cycle.FortifyPhaseId?"fortify":combat.Boss.PhaseId==cycle.ExposedPhaseId?"exposed":"normal";
                breakRequired=cycle.FortifyBreakHits;
                long duration=phase=="exposed"?cycle.ExposedDuration.Microseconds:cycle.NormalDuration.Microseconds;
                bossSeconds=phase=="fortify"?0:Math.Max(0,(duration-(combat.Time.Microseconds-combat.Boss.EnteredAt.Microseconds))/1000000d);
                break;
            }
            var candidates=new List<PowerDescriptionData>();foreach(var id in offers)candidates.Add(ReadPowerDescription(id));
            int offerPoint=ResolveMilestone(run.ActivePowerOfferMilestoneId)?.Point??0;
            return new HeroScreenData { RunId=run.RunId, EquippedSkinId=_state.Account.Skins.Equipped.Value, EncounterId=combat.EncounterId.Value, EncounterToken=combat.InspectionIdentity, EncounterActive=combat.Active, PowerOfferContext=PowerChoiceIdentity.For(run),
                RearPet=ReadCombatPet(0), FrontPet=ReadCombatPet(1),
                PowerOfferMilestoneId=run.ActivePowerOfferMilestoneId.Value,PowerOfferPoint=offerPoint,PowerCandidates=candidates.AsReadOnly(),
                Appearance=0, Revision=_state.Revision, LocationId=stage.LocationId.Value,
                Stage=EndlessContent.IsStage(stage.Id)?_state.Run.EndlessLevel:index+1, StageCount=location.ProgressStageCount, Clears=clears, Required=required,
                HudClears = endless ? (run.EndlessCleared >= run.EndlessLevel ? 1 : 0) : clears,
                HasBossMarker = stage.IsBossStage || (endless && EndlessProgression.IsBossFloor(run.EndlessLevel)),
                Progress=Math.Min(1,(Math.Min(index,location.ProgressStageCount)+Math.Min(1,(double)clears/required))/location.ProgressStageCount),
                AutoPush=run.AutoPush, Exp=run.Exp, ExpMultiplier=multiplier, Derived=derived,
                PrimaryParameters=primaryData,StatSources=statSources,ExpSources=expSources,DerivedFormulas=derivedFormulas,
                AttackSpeedRatingScale=ratingScale,FlatAttackFrequency=flatFrequency,
                OrdinaryMinDamage=resolver.Resolve(CombatStat.MinDamage),MinimumReplaced=statSources.Exists(x=>x.Modifier.Kind==StatModifierKind.ReplaceMinimum),
                Purchases=purchases.AsReadOnly(), Actors=actors.AsReadOnly(), OwnedPowers=powers.AsReadOnly(), PowerOffer=offers.AsReadOnly(),
                IsBoss=stage.IsBossStage, BossPhase=phase, BossBreak=combat.Boss.Counter, BossBreakRequired=breakRequired, BossSeconds=bossSeconds };
        }
    }
}
