using System;
using System.Linq;
using IBM.Application;
using IBM.Presentation.UI;
using UnityEditor;
using UnityEngine;

namespace IBM.Editor.UI
{
    public static class CollectionIconIntegration
    {
        public const string Art = "Assets/Project/Art/UI/CollectionIcons/November06/";
        public const string Catalog = "Assets/Project/Content/Authoring/Presentation/CollectionsCatalog.asset";

        public static void Bind(CollectionsCatalog catalog)
        {
            catalog.entries = CollectionRules.All.Select(track =>
            {
                string path = Art + "collection_" + track.Id + ".png";
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null) throw new InvalidOperationException("Missing collection icon: " + path);
                // The supplied square artwork already includes consistent transparent margins.
                return new CollectionsCatalog.Entry { id = track.Id, icon = sprite };
            }).ToArray();
            EditorUtility.SetDirty(catalog);
        }

        [MenuItem("IBM/UI/Import Individual Collection Icons")]
        public static void Import()
        {
            foreach (var track in CollectionRules.All)
            {
                string path = Art + "collection_" + track.Id + ".png";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) throw new InvalidOperationException("Missing artwork: " + path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.isReadable = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.maxTextureSize = 256;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                var android = importer.GetPlatformTextureSettings("Android");
                android.overridden = true;
                android.maxTextureSize = 256;
                android.format = TextureImporterFormat.ASTC_6x6;
                importer.SetPlatformTextureSettings(android);
                importer.SaveAndReimport();
            }
            var catalog = AssetDatabase.LoadAssetAtPath<CollectionsCatalog>(Catalog);
            if (catalog == null) throw new InvalidOperationException("Missing collections catalog");
            Bind(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
            Debug.Log("COLLECTION_ICONS_IMPORTED " + catalog.entries.Length);
        }
    }
}
