using System;
using System.Linq;
using IBM.Authoring;
using IBM.Domain;
using NUnit.Framework;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class PetCatalogTests
    {
        private static TextAsset Asset => Resources.Load<TextAsset>("PetCatalog");

        [Test]
        public void AuthoredCatalogCompilesAndExposesApprovedPools()
        {
            var catalog = PetCatalogCompiler.Compile(Asset);
            Assert.That(catalog.Pets.Count, Is.EqualTo(32));
            Assert.That(catalog.Traits.Count, Is.EqualTo(32));
            Assert.That(catalog.Abilities.Count, Is.EqualTo(32));
            Assert.That(catalog.Pets.Values.Any(pet => pet.Rarity == PetRarity.Unique), Is.False);
            var falcon = catalog.Pets[new ContentId("pet_storm_falcon")];
            Assert.That(falcon.OptionalBonus.Value.Stat, Is.EqualTo(PetStat.CriticalChance));
            Assert.That(falcon.OptionalBonus.Value.BasisPoints, Is.EqualTo(150));
            Assert.That(catalog.Traits[new ContentId("arcane")].Legendary.Select(bonus => bonus.BasisPoints),
                Is.EqualTo(new[] { 625, 625 }));
            Assert.That(catalog.Abilities[new ContentId("assassinate")].DurationSeconds, Is.EqualTo(5));
            Assert.That(catalog.Abilities[new ContentId("assassinate")].CooldownSeconds, Is.EqualTo(15));
            Assert.That(catalog.Abilities[new ContentId("fire_breath")].Parameters["damageBp"], Is.EqualTo(120_000));
        }

        [Test]
        public void EconomyRetainsExactPricesAndUnroundedDropCurve()
        {
            var catalog = PetCatalogCompiler.Compile(Asset);
            Assert.That(catalog.Nursery[9].Lifetime, Is.EqualTo(20));
            Assert.That(catalog.Nursery[19].Lifetime, Is.EqualTo(50));
            Assert.That(catalog.Nursery[49].Lifetime, Is.EqualTo(500));
            Assert.That(catalog.Incubation.GlobalPrices.Sum(), Is.EqualTo(2_626_915_934_685L));
            Assert.That(catalog.Incubation.GlobalPrices[29], Is.EqualTo(995_291_751_646L));
            Assert.That(catalog.EggDrop.BaseChance(8, true), Is.EqualTo(.225).Within(1e-12));
            Assert.That(catalog.EggDrop.BaseRarityWeight(2, PetRarity.Legendary), Is.EqualTo(.01 + .01 / 7).Within(1e-12));
            Assert.That(Enumerable.Range(1, 8).Sum(chapter => catalog.EggDrop.BaseChance(chapter, true)),
                Is.EqualTo(1.1).Within(1e-12));
            Assert.Throws<ArgumentOutOfRangeException>(() => catalog.EggDrop.BaseRarityWeight(8, PetRarity.Unique));
        }

        [Test]
        public void InvalidPriceIsRejectedAndMechanicalChangeHasDistinctHash()
        {
            var catalog = PetCatalogCompiler.Compile(Asset);
            using var assets = new TemporaryTextAssets();
            var invalid = assets.Create(Asset.text.Replace("995291751646", "995291751645"));
            Assert.Throws<InvalidOperationException>(() => PetCatalogCompiler.Compile(invalid));
            var different = assets.Create(Asset.text.Replace("\"value\":120000", "\"value\":120100"));
            var changed = PetCatalogCompiler.Compile(different);
            Assert.That(changed.Abilities[new ContentId("fire_breath")].Parameters["damageBp"], Is.EqualTo(120_100));
            Assert.That(changed.MechanicalHash, Is.Not.EqualTo(catalog.MechanicalHash));
            var whitespace = assets.Create("\n" + Asset.text + "\n");
            Assert.That(PetCatalogCompiler.Compile(whitespace).MechanicalHash, Is.EqualTo(catalog.MechanicalHash));
        }

        private sealed class TemporaryTextAssets : IDisposable
        {
            private readonly System.Collections.Generic.List<TextAsset> assets = new();
            public TextAsset Create(string text)
            {
                var asset = new TextAsset(text);
                assets.Add(asset);
                return asset;
            }
            public void Dispose()
            {
                foreach (var asset in assets) UnityEngine.Object.DestroyImmediate(asset);
            }
        }
    }
}
