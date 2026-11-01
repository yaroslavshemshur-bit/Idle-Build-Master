using System;
using System.IO;
using System.Linq;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
using UnityEngine;
namespace IBM.Tests.EditMode
{
    public sealed class CE09ContentTests
    {
        private CE09Fixture f;
        private static ContentId Id(string s)=>CE09Fixture.Id(s);
        [SetUp] public void Setup()=>f=new CE09Fixture();
        [TearDown] public void Cleanup()=>f.Dispose();
        private byte[] Encode(GameState s)=>new UnityJsonSaveCodec().Encode(s,f.Catalog);
        private GameState Reload(GameState s){var b=Encode(s);var after=new UnityJsonSaveCodec().Decode(b,f.Catalog,f.Versions);Assert.That(Encode(after),Is.EqualTo(b));return after;}
        [Test] public void CompleteStagingCompilesWithUniqueSourcesAndRealFallbackStats()
        {
            Assert.That(f.Catalog.Locations.Count,Is.EqualTo(2));Assert.That(f.World.stages.Length,Is.EqualTo(11));Assert.That(f.World.encounters.Length,Is.EqualTo(101));Assert.That(f.World.enemies.Length,Is.EqualTo(241));Assert.That(f.World.profiles.Length,Is.EqualTo(100));
            var provider=new CatalogEnemyStatsProvider(f.Catalog,f.Balance);
            foreach(var source in f.World.enemies)
            {
                var record=f.Asset.enemies.Single(e=>e.id==source.id);Assert.That(record.usePrimaryAttributes,Is.True);
                var primary=new PrimaryAttributes(source.strength.Compile(),source.vitality.Compile(),source.agility.Compile(),source.dexterity.Compile());var expected=CombatMath.Baseline(primary,f.Balance);
                Assert.That(record.maxHp.Compile(),Is.EqualTo(expected.MaxHp));Assert.That(record.minDamage.Compile(),Is.EqualTo(expected.MinDamage));Assert.That(record.maxDamage.Compile(),Is.EqualTo(expected.MaxDamage));Assert.That(record.attackIntervalSeconds,Is.EqualTo(CombatMath.AttackInterval(expected).Microseconds/1000000d));
                var actual=provider.Resolve(new ActorState{InstanceId=2,DefinitionId=Id(source.id),Life=ActorLifeState.Alive});Assert.That(actual.MaxHp,Is.EqualTo(expected.MaxHp));Assert.That(actual.Block,Is.EqualTo(expected.Block));Assert.That(actual.Accuracy,Is.EqualTo(expected.Accuracy));
            }
            foreach(var encounter in f.World.encounters)Assert.That(f.Catalog.RewardProfiles[Id(encounter.id)].Rolls.Count,Is.EqualTo(f.Item.encounterRewardProfiles.Any(r=>r.encounterId==encounter.id)?2:1));
        }
        [Test] public void ApprovedBossCycleAndPrimaryInputsAreExactNotDisplayRounded()
        {
            var source=f.World.enemies.Single(e=>e.id=="location-02.quarry-overseer");var boss=f.Catalog.Enemies[Id(source.id)];var cycle=f.Catalog.BossCycles[Id(source.behaviorId)];
            Assert.That(source.strength.Compile(),Is.Not.EqualTo(CE09Fixture.N(2850)));Assert.That(source.vitality.Compile(),Is.Not.EqualTo(CE09Fixture.N(6218)));Assert.That(source.stunDurationMultiplier,Is.EqualTo(.2));
            Assert.That(cycle.NormalDuration.Microseconds,Is.EqualTo(6000000));Assert.That(cycle.ExposedDuration.Microseconds,Is.EqualTo(6000000));Assert.That(cycle.FortifyBreakHits,Is.EqualTo(12));Assert.That(cycle.FortifyBlockMultiplier,Is.EqualTo(CE09Fixture.N(3)));Assert.That(cycle.ExposedBlockMultiplier,Is.EqualTo(GameNumber.Parse("25","-2")));
            var profile=f.Catalog.RewardProfiles[Id("location-02.boss-encounter")];Assert.That(profile.Rolls.Count,Is.EqualTo(1));Assert.That(profile.Rolls[0].Chance,Is.EqualTo(1));Assert.That(profile.Rolls[0].ItemLevel,Is.EqualTo(140));Assert.That(profile.Rolls[0].RarityWeights,Is.EqualTo(new double[]{0,0,60,30,9,1}));Assert.That(f.Catalog.Encounters[Id("location-02.boss-encounter")].ExpBudget,Is.EqualTo(CE09Fixture.N(19600)));
        }
        [Test] public void Stage8UsesAcceptedI002RecordsWithoutDuplicatingAnyId()
        {
            Assert.That(f.Catalog.Items.ContainsKey(Id("quarry-sigil")),Is.True);Assert.That(f.Item.source.collectionId,Is.EqualTo("C006"));
            foreach(var source in f.Item.encounterRewardProfiles)
            {
                var profile=f.Catalog.RewardProfiles[Id(source.encounterId)];Assert.That(profile.Rolls.Select(r=>r.Chance),Is.EqualTo(new[]{.35,.05}));Assert.That(profile.Rolls.Select(r=>r.Procedural),Is.EqualTo(new[]{true,false}));Assert.That(f.Catalog.LootTables[profile.Rolls[1].LootTableId].Entries.Single().ItemId,Is.EqualTo(Id("quarry-sigil")));
            }
            Assert.That(f.Data.encounterRewardProfiles.Length,Is.EqualTo(91));Assert.That(f.Data.encounterRewardProfiles.Any(r=>f.Item.encounterRewardProfiles.Any(i=>i.encounterId==r.encounterId)),Is.False);
        }
        [TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)][TestCase(5)][TestCase(6)][TestCase(7)][TestCase(8)][TestCase(9)][TestCase(10)]
        public void CompressionPaysOnlySelectedSourcesAndKeepsMilestonesAndDepth(int required)
        {
            var session=new GameSession(f.State(required),f.Catalog);var exp=GameNumber.Zero;int grants=0;
            for(int stage=1;stage<=10;stage++)for(int clear=1;clear<=required;clear++)
            {
                var before=session.CaptureAtSafePoint();var prepared=new CatalogEncounterFactory(f.Catalog,f.Balance,0,3).Prepare(before);var source=f.World.profiles.Single(p=>p.encounterId==prepared.Combat.EncounterId.Value);
                int slot=(10*clear+required-1)/required;Assert.That(source.progress,Is.EqualTo((stage-1)*10+slot));Assert.That(source.sourceSlot,Is.EqualTo(slot));
                var rng=Pcg32.Restore(before.Random.Loot.State,before.Random.Loot.Increment);var plan=f.Rewards.Resolve(f.Catalog.Encounters[prepared.Combat.EncounterId],before,rng);exp=exp.Add(f.Catalog.Encounters[prepared.Combat.EncounterId].ExpBudget);grants+=plan.Items.Count;
                session.BeginEncounter(prepared.Combat,new EffectLifetimeController(f.Catalog,2));var done=f.Cleared(session.CaptureAtSafePoint());session=new GameSession(done,f.Catalog);var result=session.ResolveEncounterClear(f.Rewards);Assert.That(result.Applied,Is.True);Assert.That(result.ItemsGranted.Count,Is.EqualTo(plan.Items.Count));Assert.That(result.ItemsGranted.All(i=>i.ItemLevel==(int)Math.Floor(source.sourceDepth)),Is.True);
                var after=session.CaptureAtSafePoint();Assert.That(after.Run.Exp,Is.EqualTo(exp));Assert.That(after.Random.Loot.State,Is.EqualTo(rng.State));Assert.That(after.Run.HighestResetDepth,Is.EqualTo((int)Math.Floor(source.sourceDepth)));Assert.That(after.Run.OwnedPowers,Is.Empty);
                foreach(var pair in new[]{new{Id="P011",P=14},new{Id="P012",P=28},new{Id="P013",P=43}})Assert.That(after.Account.UnlockedPowers.Contains(Id(pair.Id)),Is.EqualTo(source.progress>=pair.P));
                Assert.That(after.Run.PendingPowerChoiceMilestones.Count,Is.EqualTo(source.progress>=44?1:0));
                if(clear==required){Assert.That(slot,Is.EqualTo(10));session=new GameSession(Reload(after),f.Catalog);}
            }
            var final=session.CaptureAtSafePoint();Assert.That(final.Run.SelectedStageId,Is.EqualTo(Id("location-02.boss")));Assert.That(final.Run.CompletedStages.Contains(Id("location-02.boss")),Is.False);Assert.That(final.Run.Inventory.Count,Is.EqualTo(grants));Assert.That(CollectionRules.Counter(final.Account,"C004"),Is.EqualTo(grants));Assert.That(CollectionRules.Counter(final.Account,"C003"),Is.Zero);
        }
        [Test] public void FarmUsesSlotTenAndCannotReplayChoiceOrCompletedReward()
        {
            var s=f.BossReady();CE09Fixture.Set(s.Run,"SelectedStageId",Id("location-02.stage-08"));s=f.Cleared(f.Prepare(s));var session=new GameSession(s,f.Catalog);Assert.That(s.Combat.EncounterId,Is.EqualTo(Id("location-02.encounter-080")));session.ResolveEncounterClear(f.Rewards);var after=Reload(session.CaptureAtSafePoint());Assert.That(after.Run.PendingPowerChoiceMilestones,Is.Empty);
            var b=Encode(after);session=new GameSession(after,f.Catalog);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.False);Assert.That(Encode(session.CaptureAtSafePoint()),Is.EqualTo(b));
        }
        [Test] public void MaterializedAuthoringEvidenceUsesRealCompilerAndResolverOutput()
        {
            var dir=Path.Combine(CE05Fixture.Repository,"Docs/ContentExpansion/Evidence/CE09");Directory.CreateDirectory(dir);
            var records=new Records{location=f.Asset.locations.Single(l=>l.id=="location-02"),stages=f.Asset.stages.Where(r=>r.locationId=="location-02").ToArray(),encounters=f.Asset.encounters.Where(r=>r.id.StartsWith("location-02.")).ToArray(),enemies=f.Asset.enemies.Where(r=>r.id.StartsWith("location-02.")).ToArray(),bossCycles=f.Asset.bossCycles.Where(r=>r.id.StartsWith("location-02.")).ToArray(),rewardProfiles=f.Asset.rewardProfiles.Where(r=>r.encounterId.StartsWith("location-02.")).ToArray()};
            File.WriteAllText(Path.Combine(dir,"compiled-authoring.json"),JsonUtility.ToJson(records,true));File.WriteAllText(Path.Combine(dir,"compiled-fixture.json"),JsonUtility.ToJson(new Evidence{mechanicalHash=f.Catalog.MechanicalHash,balanceHash=f.Balance.MechanicalHash,stages=records.stages.Length,encounters=records.encounters.Length,enemies=records.enemies.Length,rewardProfiles=records.rewardProfiles.Length,ce03Feature="e00de4f",ce05Feature="ee3f483",ce08Feature="e07ac84184ec9739beeb76e867602f7f05732419"},true));
        }
        [Serializable] public sealed class Records{public LocationRecord location;public StageRecord[] stages;public EncounterRecord[] encounters;public EnemyRecord[] enemies;public BossCycleRecord[] bossCycles;public EncounterRewardProfileRecord[] rewardProfiles;}
        [Serializable] public sealed class Evidence{public string mechanicalHash,balanceHash,ce03Feature,ce05Feature,ce08Feature;public int stages,encounters,enemies,rewardProfiles;}
    }
}
