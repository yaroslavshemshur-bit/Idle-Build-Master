// Pipeline eval_file; BuildPlayer can outlive the CLI's main-thread request timeout.
// The authoritative result is the JSON written in finally, not that timeout.
if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
    throw new System.InvalidOperationException("Run only in idle Edit Mode.");
var atlas = AssetDatabase.LoadAssetAtPath<UnityEngine.U2D.SpriteAtlas>("Assets/Project/Art/UI/Atlases/PowerIcons.spriteatlas");
var originalAndroid = UnityEditor.U2D.SpriteAtlasExtensions.GetPlatformSettings(atlas, "Android");
var controlFlag = System.IO.Path.GetFullPath("../../Builds/PowerIconASTC-Nov07/BuildRGBA32Control.flag");
bool control = System.IO.File.Exists(controlFlag);
bool astc = !control && originalAndroid.format == TextureImporterFormat.ASTC_4x4;
var output = System.IO.Path.GetFullPath(control ? "../../Builds/PowerIconASTC-Nov07/Control-RGBA32" : astc ? "../../Builds/PowerIconASTC-Nov07" : "../../Builds/PowerIconOptimization-Nov06");
System.IO.Directory.CreateDirectory(output);
var catalog = AssetDatabase.LoadAssetAtPath<IBM.Presentation.UI.HeroScreenCatalog>("Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset");
var backups = new[] { catalog.font, catalog.bodyFont }.Where(f => f != null).Select(AssetDatabase.GetAssetPath)
    .Concat(new[] { "Assets/Settings/UniversalRP.asset", "ProjectSettings/ProjectSettings.asset" }).Distinct()
    .ToDictionary(p => p, p => System.IO.File.ReadAllBytes(p));
object result;
try
{
    if (control)
    {
        var rgba = UnityEditor.U2D.SpriteAtlasExtensions.GetPlatformSettings(atlas, "Android");
        rgba.format = TextureImporterFormat.RGBA32;
        rgba.textureCompression = TextureImporterCompression.Uncompressed; rgba.compressionQuality = 50;
        UnityEditor.U2D.SpriteAtlasExtensions.SetPlatformSettings(atlas, rgba); AssetDatabase.SaveAssetIfDirty(atlas);
    }
    var text = IBM.Editor.GameBuildWindow.Build(BuildTarget.Android, output, "com.yagames.idlebuildmaster", true);
    var report = UnityEditor.Build.Reporting.BuildReport.GetLatestReport();
    result = new { success = report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded, text,
        report.summary.outputPath, report.summary.totalSize, report.summary.totalErrors, report.summary.totalWarnings,
        seconds = report.summary.totalTime.TotalSeconds,
        errorMessages = report.steps.SelectMany(s => s.messages).Where(m => m.type == LogType.Error || m.type == LogType.Exception).Select(m => m.content).ToArray(),
        packedAssets = report.packedAssets.Select(p => new { p.shortPath, overhead = p.overhead, contents = p.contents.Select(c => new { c.sourceAssetPath, c.packedSize, c.type }).ToArray() }).ToArray() };
}
catch (System.Exception ex) { result = new { success = false, error = ex.ToString() }; }
finally
{
    foreach (var pair in backups)
    {
        System.IO.File.WriteAllBytes(pair.Key, pair.Value);
        if (pair.Key.StartsWith("Assets/", System.StringComparison.Ordinal)) AssetDatabase.ImportAsset(pair.Key, ImportAssetOptions.ForceSynchronousImport);
    }
    if (control)
    {
        UnityEditor.U2D.SpriteAtlasExtensions.SetPlatformSettings(atlas, originalAndroid); AssetDatabase.SaveAssetIfDirty(atlas);
        System.IO.File.Delete(controlFlag);
    }
}
System.IO.File.WriteAllText(System.IO.Path.Combine(output, "BuildVerification.json"), Newtonsoft.Json.JsonConvert.SerializeObject(result, Newtonsoft.Json.Formatting.Indented));
return "Build finished; see " + output + "/BuildVerification.json";
