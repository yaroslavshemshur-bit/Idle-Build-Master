using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Domain;

namespace IBM.Application
{
    public sealed class CombatComparisonData
    {
        public ulong OpponentId {get;internal set;}
        public string OpponentDefinitionId {get;internal set;}
        public double HeroHitChance {get;internal set;}
        public double HeroBlockReduction {get;internal set;}
        public double EnemyHitChance {get;internal set;}
        public double OrdinaryReduction {get;internal set;}
        public double EffectiveReduction {get;internal set;}
    }
    public sealed class BossInspectionData
    {
        public BossCycleDefinition Cycle {get;internal set;}
        public string PhaseId {get;internal set;}
        public int PhaseIndex {get;internal set;}
        public GameNumber BlockMultiplier {get;internal set;}
        public long Hits {get;internal set;}
        public double? RemainingSeconds {get;internal set;}
        public bool Paused {get;internal set;}
    }
    public sealed class CombatParticipantData
    {
        public PrimaryAttributes? Primary {get;internal set;}
        public DerivedStats Stats {get;internal set;}
        public BossInspectionData Boss {get;internal set;}
        public CombatComparisonData Comparison {get;internal set;}
        public double StunDurationMultiplier {get;internal set;}=1;
        public IReadOnlyList<ContentId> Powers {get;internal set;}=Array.Empty<ContentId>();
        public IReadOnlyList<string> Tags {get;internal set;}=Array.Empty<string>();
        public IReadOnlyList<EffectDefinition> Features {get;internal set;}=Array.Empty<EffectDefinition>();
        public bool ClocksPaused {get;internal set;}
        public IReadOnlyList<HeroStatSource> CurrentSources {get;internal set;}=Array.Empty<HeroStatSource>();
        public IReadOnlyList<FeatureValueData> FeatureValues {get;internal set;}=Array.Empty<FeatureValueData>();
    }
    public readonly struct FeatureValueData
    {
        public readonly string Id,Label,Source;
        public readonly GameNumber Value;
        public readonly bool Multiplier,Percent;
        public FeatureValueData(string id,string label,GameNumber value,bool multiplier=false,bool percent=false,string source=null)
        {Id=id;Label=label;Value=value;Multiplier=multiplier;Percent=percent;Source=source;}
    }
    public sealed partial class GameSession
    {
        internal static long InspectionClock(CombatState combat,bool hero)
        {
            if(!hero)foreach(var a in combat.Actors)if(a.IsHero&&a.Life==ActorLifeState.Downed)return combat.DownedStartedAt.Microseconds;
            return combat.Time.Microseconds;
        }
        Dictionary<ulong,CombatParticipantData> ReadCombatParticipants(BalanceCatalog balance,ActorState target)
        {
            var result=new Dictionary<ulong,CombatParticipantData>();var combat=_state.Combat;
            var heroes=new CatalogHeroStatSnapshotProvider(_catalog,balance);var enemies=new CatalogEnemyStatsProvider(_catalog,balance);
            var provider=new CatalogCombatStatsProvider(_state.Run,_catalog,balance,enemies,_state.Account);
            ActorState hero=null;foreach(var actor in combat.Actors)if(actor.IsHero){hero=actor;break;}
            bool paused=hero!=null&&hero.Life==ActorLifeState.Downed;
            foreach(var actor in combat.Actors)
            {
                var raw=provider.Resolve(actor,combat);var block=raw.Block;
                var item=new CombatParticipantData{ClocksPaused=!actor.IsHero&&paused};
                if(actor.IsHero){item.Primary=new PrimaryAttributes(
                    heroes.ResolvePrimary(_state.Run,combat,PrimaryStatKind.Strength,_state.Account),
                    heroes.ResolvePrimary(_state.Run,combat,PrimaryStatKind.Vitality,_state.Account),
                    heroes.ResolvePrimary(_state.Run,combat,PrimaryStatKind.Agility,_state.Account),
                    heroes.ResolvePrimary(_state.Run,combat,PrimaryStatKind.Dexterity,_state.Account));
                    var ids=new SortedSet<ContentId>();
                    foreach(var power in _state.Run.OwnedPowers)foreach(var id in _catalog.Powers[power].EffectIds)ids.Add(id);
                    foreach(var equipped in _state.Run.EquippedItems.Values)foreach(var inventory in _state.Run.Inventory)
                        if(inventory.InstanceId==equipped&&_catalog.Items.TryGetValue(inventory.DefinitionId,out var definition))foreach(var id in definition.EffectIds)ids.Add(id);
                    var features=new List<EffectDefinition>();foreach(var id in ids)if(_catalog.Effects[id].Operation!=EffectOperation.ModifyReward)features.Add(_catalog.Effects[id]);
                    item.Features=features.AsReadOnly();
                }
                else if(_catalog.Enemies.TryGetValue(actor.DefinitionId,out var enemy))
                {
                    item.Powers=EnemyPowerRules.Powers(_catalog,actor);
                    item.Primary=enemies.ResolvePrimary(actor,combat);item.StunDurationMultiplier=enemy.StunDurationMultiplier;
                    item.Tags=EndlessProgression.HasRolledPowers(actor) ? Array.Empty<string>() : enemy.Tags;
                    var features = new List<EffectDefinition>();
                    foreach (var passive in EnemyPowerRules.AuthoredPassives(enemy,actor))
                        if (passive != actor.SealedPassive) features.Add(_catalog.Effects[passive]);
                    foreach (var cast in EnemyPowerRules.AuthoredHitEffects(enemy,actor)) features.Add(_catalog.Effects[cast]);
                    var featureIds = new HashSet<ContentId>(); foreach (var feature in features) featureIds.Add(feature.Id);
                    foreach (var power in item.Powers)
                        foreach (var id in _catalog.Powers[power].EffectIds)
                            if (id != actor.SealedPassive && featureIds.Add(id)) features.Add(_catalog.Effects[id]);
                    item.Features=features.AsReadOnly();
                    if(!string.IsNullOrEmpty(enemy.BehaviorId.Value)&&_catalog.BossCycles.TryGetValue(enemy.BehaviorId,out var cycle)&&!string.IsNullOrEmpty(combat.Boss.PhaseId.Value))
                    {
                        var phase=combat.Boss.PhaseId;int index=phase==cycle.NormalPhaseId?0:phase==cycle.FortifyPhaseId?1:2;
                        var factor=index==0?cycle.NormalBlockMultiplier:index==1?cycle.FortifyBlockMultiplier:cycle.ExposedBlockMultiplier;
                        block=new BossCycleController(cycle,actor.InstanceId,0).EffectiveBlock(combat,actor,block);
                        item.Boss=new BossInspectionData{Cycle=cycle,PhaseId=phase.Value,PhaseIndex=index,BlockMultiplier=factor,
                            Hits=combat.Boss.Counter,Paused=paused,RemainingSeconds=index==1?(double?)null:Math.Max(0,
                            ((index==0?cycle.NormalDuration:cycle.ExposedDuration).Microseconds-(InspectionClock(combat,false)-combat.Boss.EnteredAt.Microseconds))/1000000d)};
                    }
                }
                var regen=actor.IsHero&&actor.Life==ActorLifeState.Downed?
                    ResetRules.DeathRecoveryRate(raw,balance,_state.Account):
                    !actor.IsHero&&paused?GameNumber.Zero:raw.RegenPerSecond;
                item.Stats=new DerivedStats(raw.MinDamage,raw.MaxDamage,raw.MaxHp,block,raw.Accuracy,raw.Evasion,regen,raw.AttacksPerSecond);
                result.Add(actor.InstanceId,item);
            }
            if(hero==null)return result;
            var values=new List<FeatureValueData>();var heroStats=result[hero.InstanceId].Stats;var owned=_state.Run.OwnedPowers;
            var kinetic = combat.Effects.Find(e => e.OwnerActorId == hero.InstanceId &&
                e.DefinitionId.Value == EffectDefinition.KineticStrikeBuff && e.ExpiresAt.CompareTo(combat.Time) > 0);
            if (kinetic != null)
            {
                var bonus = _catalog.Effects[kinetic.DefinitionId].AdditiveMultiplier(kinetic.Stacks).Subtract(GameNumber.One);
                values.Add(new FeatureValueData("N52", "info.value", bonus, percent: true));
            }
            if(owned.Contains(new ContentId("N44"))&&target!=null)
            {
                var bypass=CatalogAttackModifierPolicy.ExcessPierce(heroStats.Accuracy,result[target.InstanceId].Stats.Evasion,balance);
                values.Add(new FeatureValueData("N44","info.value",bypass,percent:true));
            }
            if(owned.Contains(new ContentId("N35")))foreach(var item in _state.Run.Inventory)
                if(_state.Run.EquippedItems.Values.Contains(item.InstanceId)&&_catalog.Items.TryGetValue(item.DefinitionId,out var definition)&&definition.Slot=="Weapon")
                {
                    var stacks = Math.Min(item.WeaponKills, CatalogHeroStatSnapshotProvider.WeaponKillCap);
                    values.Add(new FeatureValueData("N35", "info.stacks", GameNumber.FromInt64(stacks), source: item.DefinitionId.Value));
                    values.Add(new FeatureValueData("N35", "info.value", CatalogHeroStatSnapshotProvider.WeaponBonusFactor(stacks), multiplier: true));
                }
            if(owned.Contains(new ContentId("N53")))values.Add(new FeatureValueData("N53","info.value",heroes.ReserveMultiplier(_state.Run),multiplier:true));
            if(owned.Contains(new ContentId("N66")))values.Add(new FeatureValueData("N66","info.value",GameNumber.FromInt64(2),multiplier:true));
            if(owned.Contains(new ContentId("N69")))values.Add(new FeatureValueData("N69","r03.field.MinDamage",heroStats.MinDamage));
            result[hero.InstanceId].FeatureValues=values.AsReadOnly();
            var attackPolicy=new CatalogAttackModifierPolicy(_catalog,_state.Run);
            var heroBlockRatingScale = CombatTimeline.HeroBlockRatingScale(_catalog, combat, balance);
            var heroBlock = CatalogAttackModifierPolicy.TimedBlock(_catalog, combat, hero, heroStats.Block.Multiply(heroBlockRatingScale), balance);
            bool heavyWeapon = attackPolicy.Owns("N15") && combat.HeavyPhase;
            bool heavySwing = attackPolicy.HasHeavySwing && combat.SwingAttempts == 2;
            bool canRollKeenEdge = attackPolicy.Owns("N70") && !heavyWeapon && !heavySwing
                && heroStats.MinDamage.CompareTo(heroStats.MaxDamage) < 0;
            foreach(var actor in combat.Actors)
            {
                var enemy=actor.IsHero?target:actor;
                if(enemy==null||enemy.Life!=ActorLifeState.Alive||!combat.Active)continue;
                var stats=result[enemy.InstanceId].Stats;var hs=result[hero.InstanceId].Stats;
                var excessPierce = attackPolicy.HasExcessPierce
                    ? CatalogAttackModifierPolicy.ExcessPierce(hs.Accuracy, stats.Evasion, balance)
                    : GameNumber.Zero;
                var effectiveReduction = attackPolicy.PreviewReduction(stats.Block, balance, EffectiveBlock);
                if (canRollKeenEdge)
                {
                    // The higher of two rolls is in the bottom quarter only when both rolls are there.
                    double keenEdgeChance = attackPolicy.RollDamageTwice ? 0.0625 : 0.25;
                    effectiveReduction *= 1 - keenEdgeChance * CatalogAttackModifierPolicy.KeenEdgePierce.ToBoundedDouble();
                }
                result[actor.InstanceId].Comparison=new CombatComparisonData{OpponentId=actor.IsHero?enemy.InstanceId:hero.InstanceId,
                    OpponentDefinitionId=actor.IsHero?enemy.DefinitionId.Value:"hero",HeroHitChance=CombatMath.HitChance(hs,stats,balance),
                    HeroBlockReduction=CombatMath.PreviewBlockReduction(heroBlock,balance),
                    EnemyHitChance=CombatMath.HitChance(stats,hs,balance),OrdinaryReduction=CombatMath.PreviewBlockReduction(stats.Block,balance),
                    EffectiveReduction=effectiveReduction};

                GameNumber EffectiveBlock(GameNumber rating)
                {
                    rating = CatalogAttackModifierPolicy.TimedBlock(_catalog, combat, enemy, rating, balance);
                    if (heavyWeapon && combat.HeavyTarget == enemy.InstanceId)
                        rating = CombatMath.PierceBlock(rating, CatalogAttackModifierPolicy.HeavyPierce, balance);
                    return CombatMath.PierceBlock(rating, excessPierce, balance);
                }
            }
            return result;
        }
    }
}
