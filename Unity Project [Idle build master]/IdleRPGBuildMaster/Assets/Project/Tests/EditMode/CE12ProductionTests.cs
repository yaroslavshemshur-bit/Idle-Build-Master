using System;
using System.IO;
using System.Linq;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class CE12ProductionTests
    {
        CE12Fixture f;
        static ContentId Id(string s)=>CE12Fixture.Id(s);
        [SetUp] public void Setup()=>f=new CE12Fixture();
        [Test] public void LoadedProductionCatalogHasCompleteUniqueGraphAndExactStamp()
        {
            Assert.That(AssetDatabase.GetAssetPath(f.Asset),Is.EqualTo(CE12PublicationTests.AssetPath));
            Assert.That(f.Catalog.Locations.Count,Is.EqualTo(4));Assert.That(f.Catalog.Stages.Count,Is.EqualTo(44));Assert.That(f.Catalog.Stages.Values.Count(s=>s.IsBossStage),Is.EqualTo(4));
            Assert.That(f.Catalog.Encounters.Count,Is.EqualTo(404));Assert.That(f.Catalog.RewardProfiles.Count,Is.EqualTo(391));Assert.That(f.Catalog.BossCycles.Count,Is.EqualTo(4));
            Assert.That(f.Catalog.Powers.Keys.Select(x=>x.Value),Is.EquivalentTo(Enumerable.Range(1,25).Select(i=>"P"+i.ToString("000"))));
            Assert.That(f.Catalog.Items.Keys.Where(x=>!x.Value.StartsWith("procedural-",StringComparison.Ordinal)).Select(x=>x.Value),Is.EquivalentTo(new[]{"hobgoblin-bulwark","quarry-sigil","scout-charm","warden-heart"}));
            Assert.That(f.Catalog.Effects.Count,Is.EqualTo(55));Assert.That(f.Catalog.Enemies.Values.All(e=>e.Primary.HasValue),Is.True,"All production enemies support primary debuffs");
            Assert.That(f.Versions,Is.EqualTo(new VersionStamp(7,4,2,1,"content-expansion-v1")));Assert.That(f.Asset.schemaVersion,Is.EqualTo(1));Assert.That(CollectionRules.Version,Is.EqualTo(2));
            foreach(var e in f.Catalog.Effects.Values)EffectCapabilities.Validate(e);
            new WeightedPowerOfferPolicy(f.Catalog,f.Balance);new StatAchievementUnlockPolicy(f.Catalog,f.Balance,true);
            Assert.That(f.Catalog.Powers.Keys.Any(x=>x.Value.StartsWith("fixture.",StringComparison.Ordinal)),Is.False);
            CE12PublicationTests.Write("Compiled-Catalog.json",new Compiled{mechanicalHash=f.Catalog.MechanicalHash,balanceHash=f.Balance.MechanicalHash,resetTuningHash=f.Binding.ResetTuning.Hash,locations=f.Catalog.Locations.Count,stages=f.Catalog.Stages.Count,encounters=f.Catalog.Encounters.Count,enemies=f.Catalog.Enemies.Count,effects=f.Catalog.Effects.Count,powers=f.Catalog.Powers.Count,items=f.Catalog.Items.Count,rewardProfiles=f.Catalog.RewardProfiles.Count});
        }
        [Test] public void Location01DataAndBothAssetGuidsSurvivePublication()
        {
            var p=JsonUtility.FromJson<CE12PublicationTests.Publication>(File.ReadAllText(Path.Combine(CE12PublicationTests.Evidence,"Publication.json")));
            Assert.That(p.location01HashBefore,Is.EqualTo(p.location01HashAfter));Assert.That(CE12PublicationTests.Sha(CE12PublicationTests.Location01(f.Asset)),Is.EqualTo(p.location01HashBefore));
            Assert.That(AssetDatabase.AssetPathToGUID(CE12PublicationTests.AssetPath),Is.EqualTo("593f69cea26ec0b4dad3b06095a51b0c"));Assert.That(AssetDatabase.AssetPathToGUID(CE12PublicationTests.BalancePath),Is.EqualTo("13134ef0f2259f54aac7a8793cc8a8e5"));
        }
        [TestCase(2,240)][TestCase(3,310)][TestCase(4,360)]
        public void ProductionWorldMatchesAcceptedSourceAndRealFallbackResolvers(int location,int actors)
        {
            var world=CE05Fixture.Read<CE05Fixture.World>("Docs/ContentExpansion/Fixtures/CE03/location-0"+location+".json");
            Assert.That(world.profiles.Length,Is.EqualTo(100));Assert.That(world.enemies.Length,Is.EqualTo(actors+1));
            foreach(var e in world.enemies){var actual=f.Asset.enemies.Single(x=>x.id==e.id);var expected=CE12PublicationTests.Enemy(e,f.Balance);Assert.That(JsonUtility.ToJson(actual),Is.EqualTo(JsonUtility.ToJson(expected)),e.id);}
            foreach(var e in world.encounters)Assert.That(JsonUtility.ToJson(f.Asset.encounters.Single(x=>x.id==e.id)),Is.EqualTo(JsonUtility.ToJson(e)),e.id);
            foreach(var cycle in world.bossCycles)Assert.That(JsonUtility.ToJson(f.Asset.bossCycles.Single(x=>x.id==cycle.id)),Is.EqualTo(JsonUtility.ToJson(cycle)));
            foreach(var stage in world.stages)Assert.That(f.Catalog.Stages[Id(stage.id)].EncounterIds.Select(x=>x.Value),Is.EqualTo(stage.encounterIds));
        }
        [Test] public void AllStagedPowerEffectsAndApprovedBalanceParametersArePublishedExactly()
        {
            for(int i=11;i<=25;i++){
                var p=CE05Fixture.Read<CE05Fixture.Fragment>("Docs/ContentExpansion/Staging/CE"+(i<=13?"05":i<=19?"06":"07")+"/P"+i.ToString("000")+".json");
                foreach(var e in p.effects)Assert.That(JsonUtility.ToJson(f.Asset.effects.Single(x=>x.id==e.id)),Is.EqualTo(JsonUtility.ToJson(CE05Fixture.ToEffect(e))));
                foreach(var b in p.balanceParameters)Assert.That(f.Balance.Require(Id(b.id),CE05Fixture.EnumValue<BalanceValueKind>(b.kind)).Number,Is.EqualTo(GameNumber.Parse(b.coefficient,b.exponent)));
            }
        }
        [TestCase("P005","P005.block-bypass")][TestCase("P007","P007.block-bypass")]
        public void ProductionBypassActuallyReducesEnemyBlock(string power,string effect)
        {
            Assert.That(f.Asset.effects.Single(e=>e.id==effect).operation,Is.EqualTo(EffectOperation.IgnoreBlock));
            var s=f.Prepare(f.State(1,power));var rng=Pcg32.Restore(1,3);var before=rng.State;var block=CE12Fixture.N(100);
            var after=new CatalogAttackModifierPolicy(f.Catalog,s.Run).ModifyBlock(s.Combat.Actors[0],s.Combat.Actors[1],block,rng);
            var expectedRng=Pcg32.Restore(before,3);if(f.Catalog.Effects[Id(effect)].Probability<1)Assert.That(expectedRng.NextUnitDouble(),Is.LessThan(f.Catalog.Effects[Id(effect)].Probability));
            Assert.That(after,Is.EqualTo(block.Multiply(GameNumber.One.Subtract(f.Catalog.Effects[Id(effect)].Magnitude))));Assert.That(after.CompareTo(block),Is.LessThan(0));Assert.That(rng.State,Is.EqualTo(expectedRng.State));
        }
        [Test] public void ProductionP009AccuracyFiveFeedsP017ConversionWithoutBlockMultiplier()
        {
            var basic=f.State(1,"P017");var before=f.Hero.Resolve(basic);var boosted=f.State(1,"P017","P009");var after=f.Hero.Resolve(boosted);
            Assert.That(f.Asset.effects.Single(e=>e.id=="P009.accuracy").statTarget,Is.EqualTo(CombatStat.Accuracy));
            Assert.That(after.Accuracy,Is.EqualTo(before.Accuracy.Multiply(CE12Fixture.N(5))));Assert.That(after.Block,Is.EqualTo(before.Block));
            Assert.That(after.MinDamage,Is.EqualTo(before.MinDamage.Add(after.Accuracy.Subtract(before.Accuracy).Multiply(GameNumber.Parse("2","-1")))));
        }
        [TestCase(1,"hobgoblin-bulwark")][TestCase(2,"quarry-sigil")][TestCase(3,"scout-charm")][TestCase(4,"warden-heart")]
        public void EveryStage8HasIndependentNamedAndProceduralGroups(int location,string named)
        {
            foreach(var encounter in f.Catalog.Stages[Id("location-0"+location+".stage-08")].EncounterIds){var rolls=f.Catalog.RewardProfiles[encounter].Rolls;Assert.That(rolls.Count,Is.EqualTo(2));Assert.That(rolls[0].Chance,Is.EqualTo(.35));Assert.That(rolls[1].Chance,Is.EqualTo(.05));Assert.That(rolls[1].Procedural,Is.False);Assert.That(f.Catalog.LootTables[rolls[1].LootTableId].Entries.Single().ItemId,Is.EqualTo(Id(named)));}
        }
        [TestCase("quarry-sigil")][TestCase("scout-charm")][TestCase("warden-heart")]
        public void ProductionNamedItemEffectsUseActualEquippedInstance(string item)
        {
            var s=f.State(4,"P003","P008");var before=f.Hero.Resolve(s);var dex=f.Hero.ResolvePrimary(s.Run,s.Combat,PrimaryStatKind.Dexterity);
            CE08Fixture.Pending(s,item,1,280,"location-04");var session=new GameSession(s,f.Catalog);Assert.That(session.Execute(new ResolveEquipmentCommand("equip",s.Revision,s.Run.RunId,1,false),purchaseBalance:f.Balance,equipmentTransition:f.Transition).Status,Is.EqualTo(CommandStatus.Applied));var loaded=f.Reload(session.CaptureAtSafePoint());var after=f.Hero.Resolve(loaded);
            if(item=="quarry-sigil")Assert.That(after.MaxDamage,Is.EqualTo(before.MaxDamage.Add(dex.Multiply(CE12Fixture.N(20)))));
            if(item=="scout-charm"){Assert.That(after.Accuracy,Is.EqualTo(before.Accuracy.Multiply(CE12Fixture.N(2))));Assert.That(after.Evasion,Is.EqualTo(before.Evasion.Multiply(CE12Fixture.N(2))));}
            if(item=="warden-heart"){Assert.That(after.MaxHp,Is.EqualTo(before.MaxHp.Multiply(GameNumber.Parse("15","-1"))));Assert.That(after.RegenPerSecond,Is.EqualTo(before.RegenPerSecond.Multiply(CE12Fixture.N(2))));}
            Assert.That(CollectionRules.Counter(loaded.Account,item=="quarry-sigil"?"C006":item=="scout-charm"?"C007":"C008"),Is.Zero,"Equipping a supplied physical fixture does not manufacture discovery");
        }
        [TestCase("duplicate")][TestCase("missing-reference")][TestCase("negative-chance")][TestCase("nan-chance")][TestCase("unsupported-tuple")]
        public void FinalGraphCompilerRejectsInvalidAuthoring(string fault)
        {
            var copy=UnityEngine.Object.Instantiate(f.Asset);
            try{
                if(fault=="duplicate")copy.powers=copy.powers.Concat(new[]{copy.powers[0]}).ToArray();
                if(fault=="missing-reference")copy.encounters[0].enemyIds=new[]{"missing.enemy"};
                if(fault=="negative-chance")copy.effects[0].probability=-1;
                if(fault=="nan-chance")copy.effects[0].probability=double.NaN;
                if(fault=="unsupported-tuple")copy.effects.Single(e=>e.id=="P020.debuff").recipient=EffectRecipient.Hero;
                Assert.Catch(()=>copy.Compile(new System.Collections.Generic.HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),f.Balance));
            }finally{UnityEngine.Object.DestroyImmediate(copy);}
        }
        [Serializable] public sealed class Compiled {public string mechanicalHash,balanceHash,resetTuningHash;public int locations,stages,encounters,enemies,effects,powers,items,rewardProfiles;}
    }
}
