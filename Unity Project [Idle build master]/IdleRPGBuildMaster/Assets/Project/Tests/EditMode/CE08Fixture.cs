using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
namespace IBM.Tests.EditMode
{
    internal sealed class CE08Fixture : IDisposable
    {
        private readonly CE07Fixture _base=new CE07Fixture();
        public readonly Fragment[] Fragments;
        public readonly CE05Fixture.World[] Worlds;
        public GameContentAsset Asset=>_base.Asset;
        public BalanceCatalog Balance=>_base.Balance;
        public readonly ContentCatalog Catalog;
        public VersionStamp Versions=>_base.Versions;
        public static ContentId Id(string s)=>new ContentId(s);
        public static GameNumber N(long n)=>GameNumber.FromInt64(n);
        public static void Set(object o,string property,object value)=>CE05Fixture.Set(o,property,value);
        public CE08Fixture()
        {
            Worlds=new[]{2,3,4}.Select(n=>CE05Fixture.Read<CE05Fixture.World>("Docs/ContentExpansion/Fixtures/CE03/location-0"+n+".json")).ToArray();
            foreach(var world in Worlds.Skip(1))
            {
                Asset.locations=Asset.locations.Concat(new[]{new LocationRecord{id=world.location.id,stageIds=world.location.stageIds,progressUnits=world.location.progressUnits,progressStageCount=world.location.progressStageCount,milestones=world.location.milestones.Select(CE05Fixture.ToMilestone).ToArray()}}).ToArray();
                Asset.stages=Asset.stages.Concat(world.stages.Select(s=>new StageRecord{id=s.id,locationId=s.locationId,encounterIds=s.encounterIds,baseRequiredEncounters=s.baseRequiredEncounters,isBossStage=s.isBossStage})).ToArray();
                Asset.encounters=Asset.encounters.Concat(world.encounters).ToArray();Asset.enemies=Asset.enemies.Concat(world.enemies.Select(ToEnemy)).ToArray();Asset.bossCycles=Asset.bossCycles.Concat(world.bossCycles).ToArray();
            }
            Fragments=new[]{"I002","I003","I004"}.Select(id=>CE05Fixture.Read<Fragment>("Docs/ContentExpansion/Staging/CE08/"+id+".json")).ToArray();
            Asset.effects=Asset.effects.Concat(Fragments.SelectMany(f=>f.effects).Select(CE05Fixture.ToEffect)).ToArray();Asset.items=Asset.items.Concat(Fragments.Select(f=>f.item)).ToArray();
            Asset.lootTables=Asset.lootTables.Concat(Fragments.SelectMany(f=>f.lootTables)).ToArray();Asset.rewardProfiles=Asset.rewardProfiles.Concat(Fragments.SelectMany(f=>f.encounterRewardProfiles)).ToArray();
            ThreeEnemyCatalog.Apply(Asset);
            Catalog=Asset.Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),Balance);
        }
        private EnemyRecord ToEnemy(CE05Fixture.Enemy e)
        {
            var stats=CombatMath.Baseline(new PrimaryAttributes(e.strength.Compile(),e.vitality.Compile(),e.agility.Compile(),e.dexterity.Compile()),Balance);
            return new EnemyRecord{id=e.id,usePrimaryAttributes=true,strength=e.strength,vitality=e.vitality,agility=e.agility,dexterity=e.dexterity,maxHp=CE05Fixture.Number(stats.MaxHp),minDamage=CE05Fixture.Number(stats.MinDamage),maxDamage=CE05Fixture.Number(stats.MaxDamage),attackIntervalSeconds=CombatMath.AttackInterval(stats).Microseconds/1000000d,distanceFromHero=e.distanceFromHero,stunDurationMultiplier=e.stunDurationMultiplier,behaviorId=e.behaviorId};
        }
        public void Dispose()=>_base.Dispose();
        public CatalogHeroStatSnapshotProvider Hero=>new CatalogHeroStatSnapshotProvider(Catalog,Balance);
        public CombatBuildTransition Transition=>new CombatBuildTransition(Hero,new RelativeCombatClockAdjustment(Balance,0,1));
        public CatalogEncounterRewardPolicy Rewards=>new CatalogEncounterRewardPolicy(Catalog,new ProceduralGearGenerator(Catalog,Balance));
        public GameState State(params string[] powers)=>_base.State(powers);
        public GameState Stage8(int location,int completed=9,int required=10,params string[] powers)
        {
            var s=State(powers);string loc="location-0"+location;var selected=Id(loc+".stage-08");
            foreach(var l in Catalog.Locations.Values)
                if(string.CompareOrdinal(l.Id.Value,loc)<=0)foreach(var stageId in l.StageIds)
                {
                    if(l.Id.Value==loc && string.CompareOrdinal(stageId.Value,selected.Value)>=0)continue;
                    var stage=Catalog.Stages[stageId];if(l.Id.Value==loc&&stage.IsBossStage)continue;
                    if(s.Run.CompletedStages.Add(stageId))s.Run.CompletedStageOrder.Add(stageId);
                    if(stage.IsBossStage)s.Account.DefeatedBosses.Add(stage.Id);
                    else{s.Run.StageRequiredClears[stageId]=10;s.Run.StageEncounterRequirements[stageId]=10;}
                }
            Set(s.Run,"SelectedStageId",selected);s.Account.DiscoveredStages.Add(selected);
            if(required!=10)s.Account.ResetUpgrades[Id("compression")]=10-required;
            s.Run.StageEncounterRequirements[selected]=required;s.Run.StageRequiredClears[selected]=completed;
            var combat=new CatalogEncounterFactory(Catalog,Balance,0,1).Prepare(s).Combat;
            Set(s,"Combat",combat);return s;
        }
        public GameState Cleared(int location,int completed=9,int required=10)
        {
            var s=Stage8(location,completed,required);foreach(var actor in s.Combat.Actors)if(!actor.IsHero){actor.Life=ActorLifeState.Dead;actor.Hp=GameNumber.Zero;actor.RegenAnchorHp=GameNumber.Zero;}
            Set(s.Combat,"Active",false);return s;
        }
        public GameState SeededDrop(GameState s,int count,bool named=true)
        {
            for(ulong seed=1;seed<=8192;seed++)
            {
                var rng=SessionRandomState.Create(seed);var plan=Rewards.Resolve(Catalog.Encounters[s.Combat.EncounterId],s,Pcg32.Restore(rng.Loot.State,rng.Loot.Increment));
                if(plan.Items.Count!=count || named&&!plan.Items.Any(i=>!i.Procedural))continue;
                Set(s,"Random",rng);return s;
            }
            throw new InvalidOperationException("No bounded reward fixture seed");
        }
        public static void Pending(GameState s,string item,ulong instance,int level=120,string location="location-02")
        {s.Run.Inventory.Add(new ItemInstanceState{InstanceId=instance,DefinitionId=Id(item),ItemLevel=level,SourceLocationId=Id(location)});s.Run.PendingEquipment.Add(instance);s.Run.NextItemSequence=Math.Max(s.Run.NextItemSequence,instance+1);}
        public static ResolveEquipmentCommand Decide(GameSession session,ulong id,bool sell,string op)=>new ResolveEquipmentCommand(op,session.ReadView().Revision,session.CaptureAtSafePoint().Run.RunId,id,sell);
        [Serializable] public sealed class Fragment{public string sourceContract,section,contentId,approvedId;public CE05Fixture.Effect[] effects;public ItemRecord item;public PowerExpModifierRecord[] powerExpModifiers;public Source source;public CE05Fixture.Localization localization;public LootTableRecord[] lootTables;public Profile[] sourceProfiles;public EncounterRewardProfileRecord[] encounterRewardProfiles;}
        [Serializable] public sealed class Source{public string locationId,stageId,worldFixture,collectionId,itemLevel;public double chance;public bool independentFromProcedural,proceduralAffixes;}
        [Serializable] public sealed class Profile{public string encounterId;public double sourceDepth;public int sourceSlot,itemLevel;}
    }
}
