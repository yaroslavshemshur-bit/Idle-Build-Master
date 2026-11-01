using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
namespace IBM.Tests.EditMode
{
    internal sealed class CE09Fixture : IDisposable
    {
        private readonly CE05Fixture _base=new CE05Fixture();
        public readonly Package Data=CE05Fixture.Read<Package>("Docs/ContentExpansion/Staging/CE09/Location02.json");
        public readonly CE08Fixture.Fragment Item;
        public readonly ContentCatalog Catalog;
        public GameContentAsset Asset=>_base.Asset;
        public BalanceCatalog Balance=>_base.Balance;
        public CE05Fixture.World World=>_base.WorldData;
        public VersionStamp Versions=>_base.Versions;
        public static ContentId Id(string s)=>new ContentId(s);
        public static GameNumber N(long n)=>GameNumber.FromInt64(n);
        public static void Set(object o,string p,object v)=>CE05Fixture.Set(o,p,v);
        public CE09Fixture(bool nextLocationWitness=false)
        {
            if(Data.worldFixture!="Docs/ContentExpansion/Fixtures/CE03/location-02.json")throw new InvalidOperationException("Unexpected CE09 world source");
            Item=CE05Fixture.Read<CE08Fixture.Fragment>(Data.itemFragment);
            Asset.effects=Asset.effects.Concat(Item.effects.Select(CE05Fixture.ToEffect)).ToArray();Asset.items=Asset.items.Concat(new[]{Item.item}).ToArray();
            Asset.lootTables=Asset.lootTables.Concat(Item.lootTables).ToArray();Asset.rewardProfiles=Asset.rewardProfiles.Concat(Item.encounterRewardProfiles).Concat(Data.encounterRewardProfiles).ToArray();
            if(nextLocationWitness)
            {
                // Test boundary only: no CE10 stats/content. Existing first-location enemy reused.
                Asset.locations=Asset.locations.Concat(new[]{new LocationRecord{id="location-03",stageIds=new[]{"fixture.ce09.next-stage"},progressStageCount=1}}).ToArray();
                Asset.stages=Asset.stages.Concat(new[]{new StageRecord{id="fixture.ce09.next-stage",locationId="location-03",encounterIds=new[]{"fixture.ce09.next-encounter"},baseRequiredEncounters=1}}).ToArray();
                Asset.encounters=Asset.encounters.Concat(new[]{new EncounterRecord{id="fixture.ce09.next-encounter",enemyIds=new[]{Asset.enemies[0].id},expBudget=CE05Fixture.Number(GameNumber.Zero)}}).ToArray();
            }
            Catalog=Asset.Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),Balance);
        }
        public void Dispose()=>_base.Dispose();
        public CatalogEncounterRewardPolicy Rewards=>new CatalogEncounterRewardPolicy(Catalog,new ProceduralGearGenerator(Catalog,Balance));
        public CatalogHeroStatSnapshotProvider Hero=>new CatalogHeroStatSnapshotProvider(Catalog,Balance);
        public CatalogCombatStatsProvider Stats(GameState s)=>new CatalogCombatStatsProvider(s.Run,Catalog,Balance,new CatalogEnemyStatsProvider(Catalog,Balance),s.Account);
        public GameState State(int required=10,params string[] powers)=>_base.State(required,powers);
        public GameState BossReady(GameState s=null)
        {
            s=s??State();foreach(var id in Catalog.Locations[Id("location-02")].StageIds)
            {
                var stage=Catalog.Stages[id];if(stage.IsBossStage)continue;
                if(s.Run.CompletedStages.Add(id))s.Run.CompletedStageOrder.Add(id);s.Run.StageRequiredClears[id]=10;s.Run.StageEncounterRequirements[id]=10;
            }
            Set(s.Run,"SelectedStageId",Id("location-02.boss"));s.Account.DiscoveredStages.Add(Id("location-02.boss"));return s;
        }
        public GameState Prepare(GameState s)
        {Set(s,"Combat",new CatalogEncounterFactory(Catalog,Balance,0,3).Prepare(s).Combat);return s;}
        public GameState Cleared(GameState s)
        {foreach(var a in s.Combat.Actors)if(!a.IsHero){a.Hp=GameNumber.Zero;a.RegenAnchorHp=GameNumber.Zero;a.Life=ActorLifeState.Dead;}Set(s.Combat,"Active",false);return s;}
        public BossCycleController Cycle=>new BossCycleController(Catalog.BossCycles[Id("location-02.quarry-overseer-cycle")],2,3);
        public CombatTimelineResult Advance(GameState s,SimTime to,int budget=50)=>CombatTimeline.Advance(s.Combat,s.Random,to,budget,Stats(s),new NearestCombatTargetPolicy(),Balance,0,1,HeroDownedAttackClockPolicy.PauseRemaining,bossCycle:Cycle,effects:new EffectLifetimeController(Catalog,2),attackModifiers:new CatalogAttackModifierPolicy(Catalog,s.Run),hitTakenActions:new CatalogHitTakenActionPolicy(Catalog,s.Run));
        public void Schedule(GameState s,ulong actorId)
        {
            s.Combat.PendingEvents.RemoveAll(e=>e.Kind==ScheduledEventKind.Attack);var scheduler=SimulationScheduler.Restore(s.Combat.Time,s.Combat.NextScheduleSequence,s.Combat.PendingEvents);var actor=s.Combat.Actors.Single(a=>a.InstanceId==actorId);actor.NextAttackAt=s.Combat.Time;
            scheduler.Schedule(s.Combat.Time,0,ScheduledEventKind.Attack,new InstanceId(actorId),actor.AttackClockRevision,actor.DefinitionId);Set(s.Combat,"NextScheduleSequence",scheduler.NextSequence);s.Combat.PendingEvents.Clear();s.Combat.PendingEvents.AddRange(scheduler.CapturePending());
        }
        public GameState With(GameState s,CombatTimelineResult r){Set(s,"Combat",r.Combat);Set(s,"Random",r.Random);return s;}
        public GameState Seed(GameState s,ulong actorId,Func<CombatTimelineResult,bool> predicate)
        {
            Schedule(s,actorId);for(ulong seed=1;seed<=8192;seed++)
            {Set(s,"Random",SessionRandomState.Create(seed));var r=Advance(s,s.Combat.Time,1);if(predicate(r))return s;}
            throw new InvalidOperationException("No bounded action fixture seed");
        }
        [Serializable] public sealed class Package{public string format,contentId,worldFixture,itemFragment;public string[] powerFragments;public EncounterRewardProfileRecord[] encounterRewardProfiles;}
    }
}
