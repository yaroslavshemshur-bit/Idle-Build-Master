using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Infrastructure;
using IBM.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class EquipmentMultiplierTests
    {
        private const string Root = "Assets/Project/Content/Authoring/";
        private static ContentId Id(string value) => new ContentId(value);

        private sealed class Rolls : IRandomStream
        {
            private readonly double rarity;
            private readonly Queue<uint> picks;
            public Rolls(double rarity, params uint[] picks)
            { this.rarity = rarity; this.picks = new Queue<uint>(picks); }
            public double NextUnitDouble() => rarity;
            public uint NextUInt32() => throw new InvalidOperationException("Unexpected raw draw.");
            public uint NextBounded(uint bound)
            {
                uint pick = picks.Dequeue();
                if (pick >= bound) throw new InvalidOperationException("Invalid test draw.");
                return pick;
            }
        }

        private static ProductionCatalogBinding Production()
        {
            var content = AssetDatabase.LoadAssetAtPath<GameContentAsset>(Root + "GameContent.asset");
            var balance = AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>(Root + "Tuning/BalanceTuning.asset");
            Assert.That(content, Is.Not.Null);
            Assert.That(balance, Is.Not.Null);
            return new ProductionCatalogBinding(content, balance);
        }

        [Test]
        public void PercentageAffixesUseTheReachableEightLocationRangeAndCap()
        {
            var production = Production();
            var top = production.Content.RewardProfiles[Id("location-08.encounter-100")].Rolls[0];
            Assert.That(top.ItemLevel, Is.EqualTo(560));
            var generator = new ProceduralGearGenerator(production.Content, production.Balance);
            foreach (var name in new[] { "strength", "vitality", "agility", "dexterity" })
            {
                var id = Id("affix." + name + "-percent");
                Assert.That(generator.ResolveAffix(id, 1).Amount, Is.EqualTo(GameNumber.Parse("102", "-2")));
                Assert.That(generator.ResolveAffix(id, 560).Amount, Is.EqualTo(GameNumber.Parse("15", "-1")));
                Assert.That(generator.ResolveAffix(id, 1000).Amount, Is.EqualTo(GameNumber.Parse("15", "-1")));
                Assert.That(generator.ResolveAffix(id, 280).Amount.CompareTo(GameNumber.One), Is.GreaterThan(0));
                Assert.That(generator.ResolveAffix(id, 280).Kind, Is.EqualTo(StatModifierKind.Multiplier));
            }
        }

        [TestCase(.25, 1, 5)]
        [TestCase(.75, 2, 15)]
        [TestCase(.90, 3, 30)]
        [TestCase(.97, 4, 45)]
        [TestCase(.995, 5, 60)]
        [TestCase(.9995, 6, 75)]
        public void MultiplierChanceIncreasesWithRarityAndHasExactBoundary(double draw, int rarity, int chance)
        {
            var production = Production();
            var generator = new ProceduralGearGenerator(production.Content, production.Balance);
            var roll = production.Content.RewardProfiles[Id("location-08.encounter-100")].Rolls[0];
            var passed = generator.Generate(Id("procedural-weapon"), roll, new Rolls(draw, 0, (uint)(chance - 1), 0, 0));
            Assert.That((int)passed.Rarity, Is.EqualTo(rarity));
            Assert.That(passed.AffixIds.Count(id => production.Content.Affixes[id].Multiplier), Is.EqualTo(1));
            var failed = generator.Generate(Id("procedural-weapon"), roll, new Rolls(draw, 0, (uint)chance, 0, 0));
            Assert.That(failed.AffixIds.Count(id => production.Content.Affixes[id].Multiplier), Is.Zero);
            Assert.That(failed.AffixIds.Length, Is.EqualTo(EquipmentAffixRules.Count((ItemRarity)rarity)));
        }

        [Test]
        public void OldSaveHashIsDerivedByRemovingOnlyTheNewAffixesAndLoadsWithSameVersions()
        {
            var production = Production();
            var source = AssetDatabase.LoadAssetAtPath<GameContentAsset>(Root + "GameContent.asset");
            var predecessor = UnityEngine.Object.Instantiate(source);
            try
            {
                predecessor.affixes = predecessor.affixes.Where(affix => !affix.multiplier).ToArray();
                var oldCatalog = predecessor.Compile(new HashSet<EffectOperation>(
                    (EffectOperation[])Enum.GetValues(typeof(EffectOperation))), production.Balance);
                Assert.That(production.Content.LegacyAffixMechanicalHash, Is.EqualTo(oldCatalog.MechanicalHash));
                Assert.That(oldCatalog.MechanicalHash,
                    Is.EqualTo("2e2481cc7e87b2aa98682555e980c043c91d36801316b50c93a055de0ccb8364"));
                Assert.That(production.Content.MechanicalHash, Is.Not.EqualTo(oldCatalog.MechanicalHash));
                using (var fixture = new CE08Fixture())
                {
                    var state = fixture.State();
                    var oldBytes = new UnityJsonSaveCodec().Encode(state, oldCatalog);
                    var migrated = new UnityJsonSaveCodec().Decode(oldBytes, production.Content, production.Versions);
                    Assert.That(migrated.RequiresVerifiedMigration, Is.True);
                    var currentBytes = new UnityJsonSaveCodec().Encode(migrated, production.Content);
                    var reloaded = new UnityJsonSaveCodec().Decode(currentBytes, production.Content, production.Versions);
                    Assert.That(reloaded.RequiresVerifiedMigration, Is.False);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(predecessor); }
        }

        [Test]
        public void ActualLocation5EditorProfileActivatesWithoutChangingItsSavedBytes()
        {
            var production = Production();
            var path = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,
                "../../../Docs/IterationNov/Profiles/L5-group/save-00000000000000000001.bin"));
            var before = File.ReadAllBytes(path);
            var restored = production.Codec.Decode(before, production.Content, production.Versions);
            Assert.That(restored, Is.Not.Null);
            Assert.That(restored.RequiresVerifiedMigration, Is.True);
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(before));
        }
    }
}
