if(UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode||UnityEditor.BuildPipeline.isBuildingPlayer)throw new System.InvalidOperationException("Idle Edit Mode required");
const string path="Assets/Project/Art/AppIcon/RebornStronger.png";
UnityEditor.AssetDatabase.ImportAsset(path,UnityEditor.ImportAssetOptions.ForceSynchronousImport);
var importer=(UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(path);
importer.textureType=UnityEditor.TextureImporterType.Default;importer.mipmapEnabled=false;importer.alphaIsTransparency=false;importer.maxTextureSize=2048;importer.textureCompression=UnityEditor.TextureImporterCompression.Uncompressed;importer.npotScale=UnityEditor.TextureImporterNPOTScale.None;importer.SaveAndReimport();
var image=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Texture2D>(path);
const string clearPath="Assets/Project/Art/AppIcon/AdaptiveForeground.png";
var clear=new UnityEngine.Texture2D(32,32,UnityEngine.TextureFormat.RGBA32,false);clear.SetPixels(new UnityEngine.Color[1024]);clear.Apply();System.IO.File.WriteAllBytes(clearPath,clear.EncodeToPNG());UnityEngine.Object.DestroyImmediate(clear);
UnityEditor.AssetDatabase.ImportAsset(clearPath,UnityEditor.ImportAssetOptions.ForceSynchronousImport);
var clearImporter=(UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(clearPath);clearImporter.mipmapEnabled=false;clearImporter.alphaIsTransparency=true;clearImporter.textureCompression=UnityEditor.TextureImporterCompression.Uncompressed;clearImporter.SaveAndReimport();
var foreground=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Texture2D>(clearPath);
UnityEditor.PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown,new[]{image},UnityEditor.IconKind.Any);
foreach(var target in new[]{UnityEditor.Build.NamedBuildTarget.Standalone,UnityEditor.Build.NamedBuildTarget.Android}){
var sizes=UnityEditor.PlayerSettings.GetIconSizes(target,UnityEditor.IconKind.Any);
if(sizes.Length>0)UnityEditor.PlayerSettings.SetIcons(target,sizes.Select(_=>image).ToArray(),UnityEditor.IconKind.Any);
}
var android=UnityEditor.Build.NamedBuildTarget.Android;
foreach(var kind in UnityEditor.PlayerSettings.GetSupportedIconKinds(android)){
var slots=UnityEditor.PlayerSettings.GetPlatformIcons(android,kind);
foreach(var slot in slots){if(slot.minLayerCount==2)slot.SetTextures(new[]{image,foreground});else slot.SetTexture(image);}
UnityEditor.PlayerSettings.SetPlatformIcons(android,kind,slots);
}
UnityEditor.AssetDatabase.SaveAssets();
return new{image=image.width+"x"+image.height,defaultIcons=UnityEditor.PlayerSettings.GetIcons(UnityEditor.Build.NamedBuildTarget.Unknown,UnityEditor.IconKind.Any).Length,windowsIcons=UnityEditor.PlayerSettings.GetIcons(UnityEditor.Build.NamedBuildTarget.Standalone,UnityEditor.IconKind.Any).Length,androidLegacy=UnityEditor.PlayerSettings.GetIcons(android,UnityEditor.IconKind.Any).Length,adaptiveSlots=UnityEditor.PlayerSettings.GetSupportedIconKinds(android).Select(k=>new{kind=k.ToString(),count=UnityEditor.PlayerSettings.GetPlatformIcons(android,k).Length}).ToArray()};
