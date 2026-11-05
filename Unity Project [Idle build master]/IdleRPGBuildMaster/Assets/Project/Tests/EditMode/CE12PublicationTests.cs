using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using IBM.Authoring;
using IBM.Domain;
using IBM.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    // Explicit, repeatable authoring operation. Normal tests only load the persisted production asset.
    public sealed class CE12PublicationTests
    {
        public const string AssetPath = "Assets/Project/Content/Authoring/GameContent.asset";
        public const string BalancePath = "Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset";
        public static string Evidence => Path.Combine(CE05Fixture.Repository,"Docs/ContentExpansion/Evidence/CE12");
        public static T Read<T>(string path) => CE05Fixture.Read<T>(path);
        public static string Sha(string value)
        {using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-","").ToLowerInvariant();}
        public static void Write(string name, object value)
        {Directory.CreateDirectory(Evidence);File.WriteAllText(Path.Combine(Evidence,name),JsonUtility.ToJson(value,true)+"\n");}
        public static string Location01(GameContentAsset a) => JsonUtility.ToJson(new FirstWorld {
            locations=a.locations.Where(x=>x.id=="location-01").ToArray(),
            stages=a.stages.Where(x=>x.locationId=="location-01").ToArray(),
            encounters=a.encounters.Where(x=>x.id.StartsWith("location-01.",StringComparison.Ordinal)).ToArray(),
            enemies=a.enemies.Where(x=>x.id.StartsWith("location-01.",StringComparison.Ordinal)).ToArray(),
            bossCycles=a.bossCycles.Where(x=>x.id.StartsWith("location-01.",StringComparison.Ordinal)).ToArray(),
            rewardProfiles=a.rewardProfiles.Where(x=>x.encounterId.StartsWith("location-01.",StringComparison.Ordinal)).ToArray(),
            lootTables=a.lootTables.Where(x=>x.id.StartsWith("location-01.",StringComparison.Ordinal)).ToArray()});

        [Test, Explicit("Writes the CE12 production GameContent and approved balance parameters; run only for publication.")]
        public void PublishAcceptedFragments()
        {
            var target=AssetDatabase.LoadAssetAtPath<GameContentAsset>(AssetPath);
            if(target.locations.Any(x=>x.id=="location-05"))
                Assert.Fail("CE12 legacy publisher cannot replace the eight-location November catalog. Use Tools/IterationNov authoring sources.");
            var tuning=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>(BalancePath);
            var contentGuid=AssetDatabase.AssetPathToGUID(AssetPath);var tuningGuid=AssetDatabase.AssetPathToGUID(BalancePath);
            string before=Sha(Location01(target));
            var asset=UnityEngine.Object.Instantiate(target);var balanceAsset=UnityEngine.Object.Instantiate(tuning);
            asset.name=Path.GetFileNameWithoutExtension(AssetPath);balanceAsset.name=Path.GetFileNameWithoutExtension(BalancePath);
            try
            {
                // Idempotent composition from the preserved Location01/procedural base.
                var laterPowers=asset.powers.Where(p=>string.CompareOrdinal(p.id,"P025")>0).ToArray();
                var laterEffectIds=new HashSet<string>(laterPowers.SelectMany(p=>p.effectIds));
                var laterEffects=asset.effects.Where(e=>laterEffectIds.Contains(e.id)).ToArray();
                SliceFirstLocation(asset);
                var fragments=Enumerable.Range(11,15).Select(i=>Read<CE05Fixture.Fragment>(
                    "Docs/ContentExpansion/Staging/CE"+(i<=13?"05":i<=19?"06":"07")+"/P"+i.ToString("000")+".json")).ToArray();
                var parameters=tuning.Parameters.ToDictionary(p=>p.id,p=>p,StringComparer.Ordinal);
                foreach(var p in fragments.SelectMany(f=>f.balanceParameters))
                {
                    var entry=new BalanceParameter{id=p.id,kind=CE05Fixture.EnumValue<BalanceValueKind>(p.kind),coefficient=p.coefficient,exponent=p.exponent};
                    if(parameters.TryGetValue(p.id,out var prior))Assert.That(JsonUtility.ToJson(entry),Is.EqualTo(JsonUtility.ToJson(prior)),p.id);
                    else parameters.Add(p.id,entry);
                }
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new Tuning{revision=tuning.Revision,parameters=parameters.Values.ToArray()}),balanceAsset);
                var balance=balanceAsset.Compile();
                asset.contentVersion=ProductionCatalogBinding.ContentVersion;
                asset.effects.Single(e=>e.id=="P005.block-bypass").operation=EffectOperation.IgnoreBlock;
                asset.effects.Single(e=>e.id=="P007.block-bypass").operation=EffectOperation.IgnoreBlock;
                asset.effects.Single(e=>e.id=="P009.accuracy").statTarget=CombatStat.Accuracy;
                asset.effects=asset.effects.Concat(fragments.SelectMany(f=>f.effects).Select(CE05Fixture.ToEffect)).ToArray();
                asset.powers=asset.powers.Concat(fragments.Select(f=>f.power)).ToArray();
                asset.powerExpModifiers=asset.powerExpModifiers.Concat(fragments.SelectMany(f=>f.powerExpModifiers)).ToArray();
                foreach(var n in new[]{2,3,4})
                {
                    string packagePath="Docs/ContentExpansion/Staging/CE"+(n+7).ToString("00")+"/Location0"+n+".json";
                    var package=Read<CE11Fixture.Package>(packagePath);
                    Assert.That(package.worldFixture,Is.EqualTo("Docs/ContentExpansion/Fixtures/CE03/location-0"+n+".json"));
                    var world=Read<CE05Fixture.World>(package.worldFixture);
                    asset.locations=asset.locations.Concat(new[]{new LocationRecord{id=world.location.id,stageIds=world.location.stageIds,progressUnits=world.location.progressUnits,progressStageCount=world.location.progressStageCount,milestones=world.location.milestones.Select(CE05Fixture.ToMilestone).ToArray()}}).ToArray();
                    asset.stages=asset.stages.Concat(world.stages.Select(s=>new StageRecord{id=s.id,locationId=s.locationId,encounterIds=s.encounterIds,baseRequiredEncounters=s.baseRequiredEncounters,isBossStage=s.isBossStage})).ToArray();
                    asset.encounters=asset.encounters.Concat(world.encounters).ToArray();
                    asset.enemies=asset.enemies.Concat(world.enemies.Select(e=>Enemy(e,balance))).ToArray();
                    asset.bossCycles=asset.bossCycles.Concat(world.bossCycles).ToArray();
                    var item=Read<CE08Fixture.Fragment>(package.itemFragment);
                    asset.effects=asset.effects.Concat(item.effects.Select(CE05Fixture.ToEffect)).ToArray();
                    asset.items=asset.items.Concat(new[]{item.item}).ToArray();
                    asset.lootTables=asset.lootTables.Concat(item.lootTables).ToArray();
                    asset.rewardProfiles=asset.rewardProfiles.Concat(item.encounterRewardProfiles).Concat(package.encounterRewardProfiles).ToArray();
                }
                asset.powers=asset.powers.Concat(laterPowers).ToArray();
                asset.effects=asset.effects.Concat(laterEffects).ToArray();
                ThreeEnemyCatalog.Apply(asset);
                var binding=new ProductionCatalogBinding(asset,balanceAsset);
                Assert.That(Sha(Location01(asset)),Is.EqualTo(before),"Location01 authoring must remain exact");
                Assert.That(binding.Content.Encounters.Count,Is.EqualTo(404));
                EditorUtility.CopySerialized(asset,target);EditorUtility.CopySerialized(balanceAsset,tuning);
                EditorUtility.SetDirty(target);EditorUtility.SetDirty(tuning);AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(AssetPath,ImportAssetOptions.ForceUpdate);AssetDatabase.ImportAsset(BalancePath,ImportAssetOptions.ForceUpdate);
                var loaded=AssetDatabase.LoadAssetAtPath<GameContentAsset>(AssetPath);
                var persisted=new ProductionCatalogBinding(loaded,AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>(BalancePath));
                Assert.That(persisted.Content.MechanicalHash,Is.EqualTo(binding.Content.MechanicalHash));
                Assert.That(AssetDatabase.AssetPathToGUID(AssetPath),Is.EqualTo(contentGuid));
                Assert.That(AssetDatabase.AssetPathToGUID(BalancePath),Is.EqualTo(tuningGuid));
                Write("Publication.json",new Publication{location01HashBefore=before,location01HashAfter=Sha(Location01(loaded)),contentGuid=contentGuid,balanceGuid=tuningGuid,mechanicalHash=persisted.Content.MechanicalHash,balanceHash=persisted.Balance.MechanicalHash});
            }
            finally {UnityEngine.Object.DestroyImmediate(asset);UnityEngine.Object.DestroyImmediate(balanceAsset);}
        }

        internal static EnemyRecord Enemy(CE05Fixture.Enemy e,BalanceCatalog balance)
        {
            var stats=CombatMath.Baseline(new PrimaryAttributes(e.strength.Compile(),e.vitality.Compile(),e.agility.Compile(),e.dexterity.Compile()),balance);
            return new EnemyRecord{id=e.id,usePrimaryAttributes=true,strength=e.strength,vitality=e.vitality,agility=e.agility,dexterity=e.dexterity,maxHp=CE05Fixture.Number(stats.MaxHp),minDamage=CE05Fixture.Number(stats.MinDamage),maxDamage=CE05Fixture.Number(stats.MaxDamage),attackIntervalSeconds=CombatMath.AttackInterval(stats).Microseconds/1000000d,distanceFromHero=e.distanceFromHero,stunDurationMultiplier=e.stunDurationMultiplier,behaviorId=e.behaviorId};
        }
        public static void SliceFirstLocation(GameContentAsset a)
        {
            a.locations=a.locations.Where(x=>x.id=="location-01").ToArray();a.stages=a.stages.Where(x=>x.locationId=="location-01").ToArray();
            a.encounters=a.encounters.Where(x=>x.id.StartsWith("location-01.",StringComparison.Ordinal)).ToArray();a.enemies=a.enemies.Where(x=>x.id.StartsWith("location-01.",StringComparison.Ordinal)).ToArray();
            a.bossCycles=a.bossCycles.Where(x=>x.id.StartsWith("location-01.",StringComparison.Ordinal)).ToArray();a.rewardProfiles=a.rewardProfiles.Where(x=>x.encounterId.StartsWith("location-01.",StringComparison.Ordinal)).ToArray();a.lootTables=a.lootTables.Where(x=>x.id.StartsWith("location-01.",StringComparison.Ordinal)).ToArray();
            a.powers=a.powers.Where(x=>x.id.StartsWith("P",StringComparison.Ordinal) && string.CompareOrdinal(x.id,"P010")<=0).ToArray();a.items=a.items.Where(x=>x.id=="hobgoblin-bulwark"||x.id.StartsWith("procedural-",StringComparison.Ordinal)).ToArray();
            // CE04–CE11 reconstruct the historical ten-power fixture, including its original P008.
            a.powers.Single(x=>x.id=="P008").effectIds=new[]{"P008.max-damage"};
            a.effects.Single(x=>x.id=="P008.max-damage").magnitude.coefficient="10";
            a.effects.Single(x=>x.id=="P008.max-damage").magnitude.exponent="0";
            var itemIds=new HashSet<string>(a.items.Select(x=>x.id));
            foreach(var profile in a.rewardProfiles)
                if(a.stages.Any(stage=>stage.id=="location-01.stage-08"&&stage.encounterIds.Contains(profile.encounterId)))
                    foreach(var roll in profile.rolls)
                        if(roll.lootTableId=="location-01.named-2")roll.lootTableId="location-01.named-1";
            a.lootTables=a.lootTables.Where(x=>x.entries.All(entry=>itemIds.Contains(entry.itemId))).ToArray();
            var tableIds=new HashSet<string>(a.lootTables.Select(x=>x.id));
            foreach(var profile in a.rewardProfiles)
                profile.rolls=profile.rolls.Where(x=>tableIds.Contains(x.lootTableId)).ToArray();
            foreach(var enemy in a.enemies) { enemy.passiveEffectIds=Array.Empty<string>(); enemy.onHitEffectIds=Array.Empty<string>(); }
            var ids=new HashSet<string>(a.powers.SelectMany(x=>x.effectIds).Concat(a.items.SelectMany(x=>x.effectIds)));a.effects=a.effects.Where(x=>ids.Contains(x.id)).ToArray();a.powerExpModifiers=a.powerExpModifiers.Where(x=>string.CompareOrdinal(x.powerId,"P010")<=0).ToArray();
        }
        [Serializable] public sealed class Publication {public string location01HashBefore,location01HashAfter,contentGuid,balanceGuid,mechanicalHash,balanceHash;}
        [Serializable] public sealed class FirstWorld {public LocationRecord[] locations;public StageRecord[] stages;public EncounterRecord[] encounters;public EnemyRecord[] enemies;public BossCycleRecord[] bossCycles;public EncounterRewardProfileRecord[] rewardProfiles;public LootTableRecord[] lootTables;}
        [Serializable] public sealed class Tuning {public string revision;public BalanceParameter[] parameters;}
    }
}
