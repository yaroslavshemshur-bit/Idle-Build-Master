// Pipeline eval_file; BuildPlayer can outlive the CLI's main-thread request timeout.
// The authoritative result is the JSON written in finally, not that timeout.
if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
    throw new System.InvalidOperationException("Run only in idle Edit Mode.");
var output = System.IO.Path.GetFullPath("../../Builds/PowerIconOptimization-Nov06");
System.IO.Directory.CreateDirectory(output);
var catalog = AssetDatabase.LoadAssetAtPath<IBM.Presentation.UI.HeroScreenCatalog>("Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset");
var backups = new[] { catalog.font, catalog.bodyFont }.Where(f => f != null).Select(AssetDatabase.GetAssetPath)
    .Concat(new[] { "Assets/Settings/UniversalRP.asset" }).Distinct()
    .ToDictionary(p => p, p => System.IO.File.ReadAllBytes(p));
object result;
try
{
    var text = IBM.Editor.GameBuildWindow.Build(BuildTarget.Android, output, "com.yagames.idlebuildmaster", true);
    var report = UnityEditor.Build.Reporting.BuildReport.GetLatestReport();
    result = new { success = report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded, text,
        report.summary.outputPath, report.summary.totalSize, report.summary.totalErrors, report.summary.totalWarnings,
        seconds = report.summary.totalTime.TotalSeconds,
        packedAssets = report.packedAssets.Select(p => new { p.shortPath, overhead = p.overhead, contents = p.contents.Select(c => new { c.sourceAssetPath, c.packedSize, c.type }).ToArray() }).ToArray() };
}
catch (System.Exception ex) { result = new { success = false, error = ex.ToString() }; }
finally
{
    foreach (var pair in backups) { System.IO.File.WriteAllBytes(pair.Key, pair.Value); AssetDatabase.ImportAsset(pair.Key, ImportAssetOptions.ForceSynchronousImport); }
}
System.IO.File.WriteAllText(System.IO.Path.Combine(output, "BuildVerification.json"), Newtonsoft.Json.JsonConvert.SerializeObject(result, Newtonsoft.Json.Formatting.Indented));
return "Build finished; see Builds/PowerIconOptimization-Nov06/BuildVerification.json";
