using System;
using System.Collections.Generic;
using System.IO;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Editor.UI
{
    public static class WorldScreenBuilder
    {
        const string Root="Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab";
        const string Folder="Assets/Project/Prefabs/UI/World/",Art="Assets/Project/Art/UI/World/";
        static WorldScreenCatalog c;
        [Serializable] sealed class Manifest{public Entry[] sprites;}
        [Serializable] sealed class Entry{public string file;public int width,height;public float[] unityBorderLeftBottomRightTop;}
        [MenuItem("IBM/UI/Build World Screen")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before building World.");
            string before=File.ReadAllText(Root);
            var root=PrefabUtility.LoadPrefabContents(Root);
            try{Attach(root.GetComponentInChildren<HeroScreenView>(true));PrefabUtility.SaveAsPrefabAsset(root,Root);}
            finally{PrefabUtility.UnloadPrefabContents(root);}
            try{File.WriteAllText(Root,WorldPrefabIsolation.Preserve(before,File.ReadAllText(Root)),new System.Text.UTF8Encoding(false));}
            catch{File.WriteAllText(Root,before,new System.Text.UTF8Encoding(false));AssetDatabase.ImportAsset(Root);throw;}
            AssetDatabase.ImportAsset(Root);
            AssetDatabase.SaveAssetIfDirty(c);
            Debug.Log("WORLD_BUILD_COMPLETE");
        }
        public static void Attach(HeroScreenView hero)
        {
            Directory.CreateDirectory(Folder);Directory.CreateDirectory(Art);AssetDatabase.Refresh();
            const string path="Assets/Project/Content/Authoring/Presentation/WorldScreenCatalog.asset";
            c=AssetDatabase.LoadAssetAtPath<WorldScreenCatalog>(path);
            if(c==null){c=ScriptableObject.CreateInstance<WorldScreenCatalog>();AssetDatabase.CreateAsset(c,path);}
            c.shared=hero.GetComponent<HeroScreenPresenter>().catalog;
            var art=new List<WorldScreenCatalog.Art>();
            foreach(var e in JsonUtility.FromJson<Manifest>(File.ReadAllText(Art+"sprites.json")).sprites)
            {
                string png=Art+e.file;AssetDatabase.ImportAsset(png);
                var importer=(TextureImporter)AssetImporter.GetAtPath(png);var b=e.unityBorderLeftBottomRightTop;
                if(b.Length!=4||b[0]+b[2]>=e.width||b[1]+b[3]>=e.height)throw new InvalidOperationException("Invalid nine-slice: "+png);
                importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
                importer.spritePixelsPerUnit=100;importer.spriteBorder=new Vector4(b[0],b[1],b[2],b[3]);
                importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.filterMode=FilterMode.Bilinear;importer.wrapMode=TextureWrapMode.Clamp;importer.maxTextureSize=2048;
                var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);settings.spriteMeshType=SpriteMeshType.FullRect;importer.SetTextureSettings(settings);importer.SaveAndReimport();
                art.Add(new WorldScreenCatalog.Art{id=Path.GetFileNameWithoutExtension(e.file),sprite=AssetDatabase.LoadAssetAtPath<Sprite>(png)});
            }
            // Reuse the existing real Location 1 battlefield illustration, never a full UI mockup.
            art.Add(new WorldScreenCatalog.Art{id="location-01",sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Project/Art/UI/HeroScreen/GreenFields.png")});
            foreach(var iconEntry in hero.equipment.catalog.itemIcons)if(iconEntry.sprite!=null)art.Add(new WorldScreenCatalog.Art{id=iconEntry.id,sprite=iconEntry.sprite});
            art.Add(new WorldScreenCatalog.Art{id="world.lock",sprite=hero.reset.catalog.IconFor("lock")});
            foreach(var entry in c.shared.entries)if(entry.sprite!=null)art.Add(new WorldScreenCatalog.Art{id=entry.id,sprite=entry.sprite});
            // UI portraits and landscape crops are independent of shared battle art.
            foreach(var entry in c.art)
                if(entry.id!=null&&(entry.id.StartsWith("portrait.",StringComparison.Ordinal)||entry.id.StartsWith("location.thumbnail.",StringComparison.Ordinal)||entry.id.StartsWith("location.stage.",StringComparison.Ordinal)))
                {
                    art.RemoveAll(e=>e.id==entry.id);
                    art.Add(entry);
                }
            var visible=new Dictionary<Sprite,Rect>();
            for(int i=0;i<art.Count;i++)
            {
                var entry=art[i];
                if(entry.sprite!=null&&(entry.id.StartsWith("portrait.",StringComparison.Ordinal)||entry.id.Contains("bulwark")))
                {
                    if(!visible.TryGetValue(entry.sprite,out var rect)){rect=CollectionsScreenBuilder.VisiblePixels(entry.sprite);visible.Add(entry.sprite,rect);}
                    entry.visiblePixels=rect;art[i]=entry;
                }
            }
            c.art=art.ToArray();EditorUtility.SetDirty(c);
            WorldR08ScreenBuilder.Attach(hero,c);
        }
    }
}
