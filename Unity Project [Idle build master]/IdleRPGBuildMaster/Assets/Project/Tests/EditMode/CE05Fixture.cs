using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    // Test-only bridge: reads the delivered fragments and accepted world fixture, never writes an asset.
    internal sealed class CE05Fixture : IDisposable
    {
        public static readonly string Repository = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "../../.."));
        public const string Staging = "Docs/ContentExpansion/Staging/CE05/";
        public readonly Fragment[] Fragments;
        public readonly World WorldData;
        public readonly GameContentAsset Asset;
        public readonly ContentCatalog Catalog;
        public readonly BalanceCatalog Balance;
        public readonly VersionStamp Versions = new VersionStamp(7, 4, 2, 1, "content-expansion-v1");
        public static ContentId Id(string id) => new ContentId(id);
        public static void Set(object target, string field, object value) => target.GetType().GetProperty(field).SetValue(target, value);
        public static T Read<T>(string path) => JsonUtility.FromJson<T>(File.ReadAllText(Path.Combine(Repository, path)));
        public static T EnumValue<T>(string text) where T : struct => (T)Enum.Parse(typeof(T), text, false);
        public static AuthoredNumber Number(GameNumber value) => new AuthoredNumber {
            coefficient=value.Coefficient.ToString(System.Globalization.CultureInfo.InvariantCulture),
            exponent=value.Exponent.ToString(System.Globalization.CultureInfo.InvariantCulture) };

        public CE05Fixture()
        {
            Fragments = new[] { "P011", "P012", "P013" }.Select(id => Read<Fragment>(Staging+id+".json")).ToArray();
            WorldData = Read<World>("Docs/ContentExpansion/Fixtures/CE03/location-02.json");
            var tuning = AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset");
            var parameters = BaselineParameters(tuning).Select(p => new KeyValuePair<ContentId,BalanceValue>(Id(p.id),
                new BalanceValue(p.kind, GameNumber.Parse(p.coefficient,p.exponent)))).ToList();
            foreach (var fragment in Fragments)
                foreach (var p in fragment.balanceParameters)
                    parameters.Add(new KeyValuePair<ContentId,BalanceValue>(Id(p.id),
                        new BalanceValue(EnumValue<BalanceValueKind>(p.kind),GameNumber.Parse(p.coefficient,p.exponent))));
            Balance = new BalanceCatalog(tuning.Revision, parameters);
            Asset = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset"));
            // Keep historical staging tests isolated after CE12 production publication.
            // CE12 tests load the full persisted asset without this slice or corrections.
            CE12PublicationTests.SliceFirstLocation(Asset);
            Asset.contentVersion = "content-expansion-v1";
            // Accepted CE04 fixture correction only; the production ordinal correction belongs to CE12.
            foreach (var effect in Asset.effects)
                if (effect.trigger == EffectTrigger.OnAttack && effect.operation == EffectOperation.Revive)
                    effect.operation = EffectOperation.IgnoreBlock;
            Asset.effects = Asset.effects.Concat(Fragments.SelectMany(f=>f.effects).Select(ToEffect)).ToArray();
            Asset.powers = Asset.powers.Concat(Fragments.Select(f=>f.power)).ToArray();
            Asset.powerExpModifiers = Asset.powerExpModifiers.Concat(Fragments.SelectMany(f=>f.powerExpModifiers)).ToArray();
            Asset.locations = Asset.locations.Concat(new[] { new LocationRecord {
                id=WorldData.location.id, stageIds=WorldData.location.stageIds, progressUnits=WorldData.location.progressUnits,
                progressStageCount=WorldData.location.progressStageCount, milestones=WorldData.location.milestones.Select(ToMilestone).ToArray() } }).ToArray();
            Asset.stages = Asset.stages.Concat(WorldData.stages.Select(s=>new StageRecord {
                id=s.id,locationId=s.locationId,encounterIds=s.encounterIds,baseRequiredEncounters=s.baseRequiredEncounters,isBossStage=s.isBossStage })).ToArray();
            Asset.encounters = Asset.encounters.Concat(WorldData.encounters).ToArray();
            Asset.enemies = Asset.enemies.Concat(WorldData.enemies.Select(ToEnemy)).ToArray();
            Asset.bossCycles = Asset.bossCycles.Concat(WorldData.bossCycles).ToArray();
            Catalog = Compile();
        }
        public ContentCatalog Compile() => Asset.Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))), Balance);
        internal static IEnumerable<BalanceParameter> BaselineParameters(BalanceTuningAsset tuning) =>
            tuning.Parameters.Where(p=>!p.id.StartsWith("power.achievement.",StringComparison.Ordinal) &&
                (!p.id.StartsWith("power.offer.weight.",StringComparison.Ordinal) ||
                 string.CompareOrdinal(p.id.Substring("power.offer.weight.".Length),"P010")<=0));
        public void Dispose() => UnityEngine.Object.DestroyImmediate(Asset);
        public static EffectRecord ToEffect(Effect e) => new EffectRecord {
            id=e.id, trigger=EnumValue<EffectTrigger>(e.trigger),operation=EnumValue<EffectOperation>(e.operation),
            magnitude=e.magnitude,probability=e.probability,childEffectIds=e.childEffectIds,
            statTarget=EnumValue<CombatStat>(e.statTarget),statKind=EnumValue<StatModifierKind>(e.statKind),sourceStat=EnumValue<CombatStat>(e.sourceStat),
            durationSeconds=e.durationSeconds,cooldownSeconds=e.cooldownSeconds,
            recipient=EnumValue<EffectRecipient>(e.recipient),basis=EnumValue<EffectBasis>(e.basis) };
        public static ProgressMilestoneRecord ToMilestone(Milestone m) => new ProgressMilestoneRecord {
            id=m.id,point=m.point,kind=EnumValue<ProgressMilestoneKind>(m.kind),rewardId=m.rewardId,
            firstRunOnly=m.firstRunOnly,fixedOfferOptionIds=m.fixedOfferOptionIds };
        private EnemyRecord ToEnemy(Enemy e)
        {
            var stats=CombatMath.Baseline(new PrimaryAttributes(e.strength.Compile(),e.vitality.Compile(),e.agility.Compile(),e.dexterity.Compile()),Balance);
            return new EnemyRecord { id=e.id,usePrimaryAttributes=true,strength=e.strength,vitality=e.vitality,agility=e.agility,dexterity=e.dexterity,
                maxHp=Number(stats.MaxHp),minDamage=Number(stats.MinDamage),maxDamage=Number(stats.MaxDamage),
                attackIntervalSeconds=CombatMath.AttackInterval(stats).Microseconds/1000000d,
                distanceFromHero=e.distanceFromHero,stunDurationMultiplier=e.stunDurationMultiplier,behaviorId=e.behaviorId };
        }
        public GameState State(int required=10, params string[] owned)
        {
            var account=new AccountState("ce05-profile");
            account.UnlockedPowers.UnionWith(new[] {Id("P001"),Id("P002"),Id("P003")});
            account.DiscoveredStages.Add(Catalog.StartingStageId);
            if(required!=10) account.ResetUpgrades[Id("compression")]=10-required;
            var run=new RunState("ce05-run",Id("location-02.stage-01"));
            Set(run,"AutoPush",true);
            // A data/command fixture already past Boss1, without claiming a campaign clear.
            foreach(var stageId in Catalog.Locations[Id("location-01")].StageIds)
            {
                var stage=Catalog.Stages[stageId];
                run.CompletedStages.Add(stageId);run.CompletedStageOrder.Add(stageId);
                if(!stage.IsBossStage) {run.StageRequiredClears[stageId]=10;run.StageEncounterRequirements[stageId]=10;}
            }
            account.DefeatedBosses.Add(Id("location-01.boss"));
            account.DiscoveredStages.Add(run.SelectedStageId);
            foreach(var power in owned) {run.OwnedPowers.Add(Id(power));account.UnlockedPowers.Add(Id(power));}
            return new GameState(account,run,new CombatState(),Versions,SessionRandomState.Create(505),new OfflineAccountingState());
        }
        public CatalogCombatStatsProvider Stats(RunState run,AccountState account=null) =>
            new CatalogCombatStatsProvider(run,Catalog,Balance,new CatalogEnemyStatsProvider(Catalog,Balance),account);
        public GameState Battle(params string[] owned)
        {
            var state=State(10,owned);
            Set(state.Run,"SelectedStageId",Id("location-02.stage-03"));
            state.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Vitality)]=10000;
            var prepared=new CatalogEncounterFactory(Catalog,Balance,0,3).Prepare(state);
            return new GameState(state.Account,state.Run,prepared.Combat,Versions,state.Random,state.Offline);
        }
        public void Schedule(CombatState combat, SimTime at, params ulong[] attackers)
        {
            combat.PendingEvents.RemoveAll(e=>e.Kind==ScheduledEventKind.Attack);
            var scheduler=SimulationScheduler.Restore(combat.Time,combat.NextScheduleSequence,combat.PendingEvents);
            foreach(var id in attackers)
            {
                var actor=combat.Actors.Single(a=>a.InstanceId==id);actor.NextAttackAt=at;
                scheduler.Schedule(at,0,ScheduledEventKind.Attack,new InstanceId(id),actor.AttackClockRevision,actor.DefinitionId);
            }
            Set(combat,"NextScheduleSequence",scheduler.NextSequence);
            combat.PendingEvents.Clear();combat.PendingEvents.AddRange(scheduler.CapturePending());
        }
        public CombatTimelineResult Advance(GameState state,SimTime to,int budget=50) => CombatTimeline.Advance(
            state.Combat,state.Random,to,budget,Stats(state.Run,state.Account),new NearestCombatTargetPolicy(),Balance,0,1,
            HeroDownedAttackClockPolicy.PauseRemaining,effects:new EffectLifetimeController(Catalog,2),
            attackModifiers:new CatalogAttackModifierPolicy(Catalog,state.Run),hitTakenActions:new CatalogHitTakenActionPolicy(Catalog,state.Run));
        public GameState WithCombat(GameState state,CombatTimelineResult result) =>
            new GameState(state.Account,state.Run,result.Combat,Versions,result.Random,state.Offline);
        public SessionRandomState Seed(GameState state,int hits, bool outgoing=false, double? proc=null, int sourceIndex=1)
        {
            var stats=Stats(state.Run,state.Account);
            for(ulong seed=1;seed<=1024;seed++)
            {
                var rng=SessionRandomState.Create(seed);var random=Pcg32.Restore(rng.Combat.State,rng.Combat.Increment);
                if(proc.HasValue && random.NextUnitDouble()>=proc.Value)continue;
                bool eligible=true;
                for(int i=0;i<hits;i++)
                {
                    var attacker=state.Combat.Actors[outgoing?0:sourceIndex+i];
                    var target=outgoing ? state.Combat.Actors[1] : proc.HasValue ? attacker : state.Combat.Actors[0];
                    if(random.NextUnitDouble()>=CombatMath.HitChance(stats.Resolve(attacker,state.Combat),stats.Resolve(target,state.Combat),Balance)) {eligible=false;break;}
                    random.NextUInt32();
                }
                if(eligible)return rng;
            }
            throw new InvalidOperationException("No eligible bounded fixture seed.");
        }

        [Serializable] public sealed class Fragment { public string sourceContract,section,contentId;public Effect[] effects;public PowerRecord power;public PowerExpModifierRecord[] powerExpModifiers;public Parameter[] balanceParameters;public Unlock unlock;public Localization localization; }
        [Serializable] public sealed class Effect {public string id,trigger,operation,statTarget,statKind,sourceStat,recipient,basis;public AuthoredNumber magnitude;public double probability,durationSeconds,cooldownSeconds;public string[] childEffectIds;}
        [Serializable] public sealed class Parameter { public string id,kind,coefficient,exponent; }
        [Serializable] public sealed class Unlock {public string sourceContract,section,worldFixture,locationId;public int depth;public Milestone milestone;public bool grantsOwnership,mutatesExistingOffer;}
        [Serializable] public sealed class Milestone {public string id,kind,rewardId;public int point;public bool firstRunOnly;public string[] fixedOfferOptionIds;}
        [Serializable] public sealed class Localization {public Text ru,en;}
        [Serializable] public sealed class Text {public string name,description;}
        [Serializable] public sealed class World {public Location location;public Stage[] stages;public EncounterRecord[] encounters;public Enemy[] enemies;public BossCycleRecord[] bossCycles;public Profile[] profiles;}
        [Serializable] public sealed class Location {public string id;public string[] stageIds;public int progressUnits,progressStageCount;public Milestone[] milestones;}
        [Serializable] public sealed class Stage {public string id,locationId;public string[] encounterIds;public int baseRequiredEncounters;public bool isBossStage;public Compression[] compressionCases;}
        [Serializable] public sealed class Compression {public int required;public int[] sourceSlots;}
        [Serializable] public sealed class Enemy {public string id,behaviorId;public AuthoredNumber strength,vitality,agility,dexterity;public double distanceFromHero,stunDurationMultiplier;}
        [Serializable] public sealed class Profile {public string encounterId;public int progress,sourceSlot;public double sourceDepth;}
    }
}
