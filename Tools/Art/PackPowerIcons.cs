
if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
    throw new System.InvalidOperationException("Run only in idle Edit Mode.");
const string folder = "Assets/Project/Art/UI/Atlases";
const string atlasPath = folder + "/PowerIcons.spriteatlas";
if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Project/Art/UI", "Atlases");
var atlas = AssetDatabase.LoadAssetAtPath<UnityEngine.U2D.SpriteAtlas>(atlasPath);
if (atlas == null) { atlas = new UnityEngine.U2D.SpriteAtlas(); AssetDatabase.CreateAsset(atlas, atlasPath); }
UnityEditor.U2D.SpriteAtlasExtensions.Remove(atlas, UnityEditor.U2D.SpriteAtlasExtensions.GetPackables(atlas));
var paths = System.IO.Directory.GetFiles("Assets/Project/Art/UI/ContentExpansion", "power_*.png")
    .Concat(System.IO.Directory.GetFiles("Assets/Project/Art/UI/PowerIcons", "power_*.png")).OrderBy(p => p).ToArray();
foreach (var path in paths)
{
    var importer = (TextureImporter)AssetImporter.GetAtPath(path);
    var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
    if (settings.spriteMeshType != SpriteMeshType.Tight)
        throw new System.InvalidOperationException("Set spriteMeshType to Tight before packing: " + path);
}
UnityEditor.U2D.SpriteAtlasExtensions.Add(atlas, paths.Select(p => AssetDatabase.LoadAssetAtPath<Texture2D>(p)).ToArray());
UnityEditor.U2D.SpriteAtlasExtensions.SetIncludeInBuild(atlas, true);
UnityEditor.U2D.SpriteAtlasExtensions.SetPackingSettings(atlas, new UnityEditor.U2D.SpriteAtlasPackingSettings { enableRotation = false, enableTightPacking = false, padding = 4 });
UnityEditor.U2D.SpriteAtlasExtensions.SetTextureSettings(atlas, new UnityEditor.U2D.SpriteAtlasTextureSettings { readable = false, generateMipMaps = false, sRGB = true, filterMode = FilterMode.Bilinear, anisoLevel = 1 });
foreach (var platform in new[] { "DefaultTexturePlatform", "Standalone", "Android" })
    UnityEditor.U2D.SpriteAtlasExtensions.SetPlatformSettings(atlas, new TextureImporterPlatformSettings {
        name = platform, overridden = platform != "DefaultTexturePlatform", maxTextureSize = 2048,
        format = platform == "Android" ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.RGBA32,
        textureCompression = platform == "Android" ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed,
        compressionQuality = platform == "Android" ? 100 : 50, crunchedCompression = false });
EditorUtility.SetDirty(atlas); AssetDatabase.SaveAssetIfDirty(atlas);
UnityEditor.U2D.SpriteAtlasUtility.PackAtlases(new[] { atlas }, EditorUserBuildSettings.activeBuildTarget);
AssetDatabase.SaveAssetIfDirty(atlas);
var sprites = new Sprite[atlas.spriteCount]; atlas.GetSprites(sprites);
var pages = sprites.Select(s => s.texture).Distinct().Select(t => new { t.name, t.width, t.height, t.format }).ToArray();
var result = new { atlasPath, count = sprites.Length, pages, example = sprites.Where(s => s.name.StartsWith("power_N63")).Select(s => new { s.name, rect = s.rect.ToString(), textureRect = s.textureRect.ToString(), offset = s.textureRectOffset.ToString(), padding = UnityEngine.Sprites.DataUtility.GetPadding(s).ToString() }).ToArray() };
foreach (var sprite in sprites) UnityEngine.Object.DestroyImmediate(sprite);
return result;
