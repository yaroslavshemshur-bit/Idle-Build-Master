using System;
using System.Collections.Generic;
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
                    item.Powers=enemy.PowerIds;
                    item.Primary=enemy.Primary;item.StunDurationMultiplier=enemy.StunDurationMultiplier;item.Tags=enemy.Tags;
                    var features = new List<EffectDefinition>();
                    foreach (var passive in enemy.PassiveEffects)
                        if (passive != actor.SealedPassive) features.Add(_catalog.Effects[passive]);
                    foreach (var cast in enemy.OnHitEffects) features.Add(_catalog.Effects[cast]);
                    var featureIds = new HashSet<ContentId>(); foreach (var feature in features) featureIds.Add(feature.Id);
                    foreach (var power in enemy.PowerIds)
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
                    CombatMath.DeathRegenerationPerSecond(raw,balance).Multiply(ResetRules.DeathFactor(_state.Account)):
                    !actor.IsHero&&paused?GameNumber.Zero:raw.RegenPerSecond;
                item.Stats=new DerivedStats(raw.MinDamage,raw.MaxDamage,raw.MaxHp,block,raw.Accuracy,raw.Evasion,regen,raw.AttacksPerSecond);
                result.Add(actor.InstanceId,item);
            }
            if(hero==null)return result;
            var attackPolicy=new CatalogAttackModifierPolicy(_catalog,_state.Run);
            foreach(var actor in combat.Actors)
            {
                var enemy=actor.IsHero?target:actor;
                if(enemy==null||enemy.Life!=ActorLifeState.Alive||!combat.Active)continue;
                var stats=result[enemy.InstanceId].Stats;var hs=result[hero.InstanceId].Stats;
                result[actor.InstanceId].Comparison=new CombatComparisonData{OpponentId=actor.IsHero?enemy.InstanceId:hero.InstanceId,
                    OpponentDefinitionId=actor.IsHero?enemy.DefinitionId.Value:"hero",HeroHitChance=CombatMath.HitChance(hs,stats,balance),
                    HeroBlockReduction=CombatMath.PreviewBlockReduction(hs.Block,balance),
                    EnemyHitChance=CombatMath.HitChance(stats,hs,balance),OrdinaryReduction=CombatMath.PreviewBlockReduction(stats.Block,balance),
                    EffectiveReduction=attackPolicy.PreviewReduction(stats.Block,balance)};
            }
            return result;
        }
    }
}
