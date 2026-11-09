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
            private readonly ItemRarity rarity;
            private readonly Queue<uint> picks;
            private int unitDraw;
            public readonly List<uint> Bounds = new List<uint>();
            public Rolls(ItemRarity rarity, params uint[] picks)
            { this.rarity = rarity; this.picks = new Queue<uint>(picks); }
            public double NextUnitDouble()
            {
                int draw = unitDraw++;
                // Skip uniqueness, then accept only the requested color in the rare-to-common cascade.
                return draw == (int)ItemRarity.Godlike - (int)rarity + 1 ? 0d : .99d;
            }
            public uint NextUInt32() => throw new InvalidOperationException("Unexpected raw draw.");
            public uint NextBounded(uint bound)
            {
                Bounds.Add(bound);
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
        public void PrimaryPercentageAffixesContinueGrowingBeyondTheCampaign()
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
                Assert.That(generator.ResolveAffix(id, 1000).Amount, Is.EqualTo(GameNumber.Parse("18778", "-4")));
                Assert.That(generator.ResolveAffix(id, 280).Amount.CompareTo(GameNumber.One), Is.GreaterThan(0));
                Assert.That(generator.ResolveAffix(id, 280).Kind, Is.EqualTo(StatModifierKind.Multiplier));
            }
        }

        [TestCase(ItemRarity.Common, 5)]
        [TestCase(ItemRarity.Uncommon, 15)]
        [TestCase(ItemRarity.Rare, 30)]
        [TestCase(ItemRarity.Epic, 45)]
        [TestCase(ItemRarity.Legendary, 60)]
        [TestCase(ItemRarity.Godlike, 75)]
        public void MultiplierChanceIncreasesWithRarityAndHasExactBoundary(ItemRarity rarity, int chance)
        {
            var production = Production();
            var generator = new ProceduralGearGenerator(production.Content, production.Balance);
            var roll = production.Content.RewardProfiles[Id("location-08.encounter-100")].Rolls[0];
            int slots = EquipmentAffixRules.Count(rarity);
            var firstOnly = slots == 1
                ? new Rolls(rarity, 0, (uint)(chance - 1), 0)
                : new Rolls(rarity, 0, (uint)(chance - 1), (uint)chance, 0, 0);
            var passed = generator.Generate(Id("procedural-weapon"), roll, firstOnly);
            Assert.That(passed.Rarity, Is.EqualTo(rarity));
            Assert.That(passed.AffixIds.Count(id => production.Content.Affixes[id].Multiplier), Is.EqualTo(1));
            var firstFailed = new Rolls(rarity, 0, (uint)chance, 0, 0);
            var failed = generator.Generate(Id("procedural-weapon"), roll, firstFailed);
            Assert.That(failed.AffixIds.Count(id => production.Content.Affixes[id].Multiplier), Is.Zero);
            Assert.That(failed.AffixIds.Length, Is.EqualTo(slots));
            Assert.That(firstFailed.Bounds.Where(bound => bound >= 100), Is.EqualTo(new uint[] { 100 }));
        }

        [TestCase(ItemRarity.Rare, 30)]
        [TestCase(ItemRarity.Epic, 45)]
        [TestCase(ItemRarity.Legendary, 60)]
        [TestCase(ItemRarity.Godlike, 75)]
        public void FurtherPercentageAffixesHaveExactConditionalChances(ItemRarity rarity, int chance)
        {
            var production = Production();
            var generator = new ProceduralGearGenerator(production.Content, production.Balance);
            var roll = production.Content.RewardProfiles[Id("location-08.encounter-100")].Rolls[0];
            int slots = EquipmentAffixRules.Count(rarity);
            var threshold = (uint)chance;
            var secondPass = slots == 2
                ? new Rolls(rarity, 0, 0, threshold - 1, 0, 0)
                : new Rolls(rarity, 0, 0, threshold - 1, threshold, 0, 0);
            var two = generator.Generate(Id("procedural-weapon"), roll, secondPass);
            Assert.That(two.AffixIds.Count(id => production.Content.Affixes[id].Multiplier), Is.EqualTo(2));
            Assert.That(secondPass.Bounds.Where(bound => bound >= 100),
                Is.EqualTo(slots == 2 ? new uint[] { 100, 200 } : new uint[] { 100, 200, 300 }));
            var secondFail = new Rolls(rarity, 0, 0, threshold, 0, 0);
            var one = generator.Generate(Id("procedural-weapon"), roll, secondFail);
            Assert.That(one.AffixIds.Count(id => production.Content.Affixes[id].Multiplier), Is.EqualTo(1));
            Assert.That(secondFail.Bounds.Where(bound => bound >= 100), Is.EqualTo(new uint[] { 100, 200 }));
            if (slots == 3)
            {
                var three = generator.Generate(Id("procedural-weapon"), roll, new Rolls(rarity, 0, 0, 0, threshold - 1, 0, 0, 0));
                Assert.That(three.AffixIds.All(id => production.Content.Affixes[id].Multiplier), Is.True);
                Assert.That(three.AffixIds.All(id => generator.Allowed(id, "Weapon")), Is.True);
                Assert.That(production.Content.Affixes[three.AffixIds[0]].Primary, Is.True);
            }
        }

        [Test]
        public void ThreePercentageAffixesSurviveSaveAndAddTheirBonuses()
        {
            var fixture = new CE12Fixture();
            var state = fixture.State();
            var generator = new ProceduralGearGenerator(fixture.Catalog, fixture.Balance);
            var roll = fixture.Catalog.RewardProfiles[Id("location-08.encounter-100")].Rolls[0];
            var weapon = generator.Generate(Id("procedural-weapon"), roll, new Rolls(ItemRarity.Legendary, 0, 0, 0, 0, 0, 0, 0));
            weapon.InstanceId = 1;
            weapon.SourceLocationId = Id("location-08");
            state.Run.Inventory.Add(weapon);
            state.Run.EquippedItems["Weapon"] = weapon.InstanceId;
            CE12Fixture.Set(state.Run, "NextItemSequence", 2UL);
            var loaded = fixture.Reload(state);
            Assert.That(loaded.Run.Inventory.Single().AffixIds, Is.EqualTo(weapon.AffixIds));
            Assert.That(weapon.AffixIds, Is.EqualTo(Enumerable.Repeat(Id("affix.agility-percent"), 3)));
            var withoutWeapon = fixture.State();
            var agility = fixture.Hero.ResolvePrimary(withoutWeapon.Run, withoutWeapon.Combat, PrimaryStatKind.Agility, withoutWeapon.Account);
            Assert.That(fixture.Hero.ResolvePrimary(loaded.Run, loaded.Combat, PrimaryStatKind.Agility, loaded.Account),
                Is.EqualTo(agility.Multiply(GameNumber.Create(25, -1))));
        }

        [Test]
        public void PredecessorAffixHashIsDerivedExactlyButRetiredSchemaCannotActivate()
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
                Assert.That(oldCatalog.MechanicalHash.Length, Is.EqualTo(64));
                Assert.That(production.Content.MechanicalHash, Is.Not.EqualTo(oldCatalog.MechanicalHash));
                using (var fixture = new CE08Fixture())
                {
                    var state = fixture.State();
                    var oldBytes = new UnityJsonSaveCodec().Encode(state, oldCatalog);
                    Assert.Throws<IncompatibleSaveException>(() =>
                        new UnityJsonSaveCodec().Decode(oldBytes, production.Content, production.Versions));
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(predecessor); }
        }

        [Test]
        public void ArchivedLocation5ProfileIsRejectedWithoutChangingItsSavedBytes()
        {
            var production = Production();
            var path = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,
                "../../../Docs/IterationNov/Profiles/L5-group/save-00000000000000000001.bin"));
            var before = File.ReadAllBytes(path);
            Assert.Throws<IncompatibleSaveException>(() => production.Codec.Decode(before, production.Content, production.Versions));
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(before));
        }
    }
}
