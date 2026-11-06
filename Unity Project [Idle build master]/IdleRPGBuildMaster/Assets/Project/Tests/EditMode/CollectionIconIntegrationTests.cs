using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class CollectionIconIntegrationTests
    {
        const string CatalogPath="Assets/Project/Content/Authoring/Presentation/CollectionsCatalog.asset";
        static IEnumerable<string> Ids()
        {
            foreach(var group in new[]{("W",8),("B",8),("G",4),("P",4),("M",8)})
                for(int i=1;i<=group.Item2;i++)yield return group.Item1+i;
            yield return "E1";yield return "C025";yield return "END";
        }
        [TestCaseSource(nameof(Ids))]
        public void EveryCollectionDisplaysItsOwnUncroppedMobileSprite(string id)
        {
            var catalog=AssetDatabase.LoadAssetAtPath<CollectionsCatalog>(CatalogPath);
            var sprite=catalog.DisplayIcon(id);
            Assert.That(sprite,Is.Not.Null,id);
            string path=AssetDatabase.GetAssetPath(sprite);
            Assert.That(path,Does.EndWith("/November06/collection_"+id+".png"));
            Assert.That(sprite,Is.SameAs(catalog.Icon(id)),"No section fallback, spending override or obsolete crop");
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer.textureType,Is.EqualTo(TextureImporterType.Sprite));
            Assert.That(importer.alphaIsTransparency,Is.True);
            Assert.That(importer.mipmapEnabled,Is.False);
            Assert.That(importer.maxTextureSize,Is.EqualTo(256));
            Assert.That(importer.GetPlatformTextureSettings("Android").format,Is.EqualTo(TextureImporterFormat.ASTC_6x6));
        }
        [Test]
        public void CatalogCoversAllCurrentCollectionsWithoutDuplicateArt()
        {
            var catalog=AssetDatabase.LoadAssetAtPath<CollectionsCatalog>(CatalogPath);
            Assert.That(catalog.entries.Select(e=>e.id),Is.EquivalentTo(Ids()));
            Assert.That(catalog.entries.Select(e=>e.icon).Distinct().Count(),Is.EqualTo(35));
            Assert.That(CollectionRules.All.Select(e=>e.Id),Is.EquivalentTo(Ids()));
        }
    }
}
