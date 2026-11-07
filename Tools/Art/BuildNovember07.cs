using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
public static class November07Build
{
    public static string Run(string platform)
        => RunDelivery(platform,"../../Builds/Development-Nov07");

    public static string RunDelivery(string platform,string directory)
    {
        var target=(BuildTarget)Enum.Parse(typeof(BuildTarget),platform);
        if(EditorApplication.isPlayingOrWillChangePlaymode||BuildPipeline.isBuildingPlayer)throw new InvalidOperationException("Idle Edit Mode required");
        var output=Path.GetFullPath(directory);Directory.CreateDirectory(output);
        var catalog=AssetDatabase.LoadAssetAtPath<IBM.Presentation.UI.HeroScreenCatalog>(IBM.Editor.GameBuildWindow.Catalog);
        var paths=new[]{catalog.font,catalog.bodyFont}.Where(f=>f!=null).Select(AssetDatabase.GetAssetPath)
            .Concat(new[]{"Assets/Project/Art/UI/HeroScreen/Fonts/NunitoSans-800.asset","Assets/Project/Art/UI/HeroScreen/Fonts/RobotoCondensed-600.asset","Assets/Project/Art/UI/HeroScreen/InterfaceBodyFont.asset","Assets/Settings/UniversalRP.asset","ProjectSettings/ProjectSettings.asset"}).Distinct().Where(File.Exists);
        var backups=paths.ToDictionary(p=>p,File.ReadAllBytes);
        var oldSymbolLevel=UnityEditor.Android.UserBuildSettings.DebugSymbols.level;
        var oldSymbolFormat=UnityEditor.Android.UserBuildSettings.DebugSymbols.format;
        object result;
        try
        {
            var package=PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            if(target==BuildTarget.Android)
            {
                UnityEditor.Android.UserBuildSettings.DebugSymbols.level=Unity.Android.Types.DebugSymbolLevel.Full;
                UnityEditor.Android.UserBuildSettings.DebugSymbols.format=Unity.Android.Types.DebugSymbolFormat.Zip;
            }
            string text=IBM.Editor.GameBuildWindow.Build(target,output,package,true);
            var report=BuildReport.GetLatestReport();
            result=new {success=report.summary.result==BuildResult.Succeeded,target=platform,sourceCommit=File.ReadAllText(Path.Combine(output,"SourceCommit.txt")).Trim(),packageId=package,product=PlayerSettings.productName,text,report.summary.outputPath,report.summary.totalSize,report.summary.totalErrors,report.summary.totalWarnings,seconds=report.summary.totalTime.TotalSeconds,
                errors=report.steps.SelectMany(s=>s.messages).Where(m=>m.type==LogType.Error||m.type==LogType.Exception).Select(m=>m.content).ToArray(),
                warnings=report.steps.SelectMany(s=>s.messages).Where(m=>m.type==LogType.Warning).Select(m=>m.content).Distinct().ToArray()};
        }
        catch(Exception error){result=new {success=false,target=platform,error=error.ToString()};}
        finally
        {
            if(target==BuildTarget.Android)
            {
                UnityEditor.Android.UserBuildSettings.DebugSymbols.level=oldSymbolLevel;
                UnityEditor.Android.UserBuildSettings.DebugSymbols.format=oldSymbolFormat;
            }
            foreach(var backup in backups){File.WriteAllBytes(backup.Key,backup.Value);if(backup.Key.StartsWith("Assets/",StringComparison.Ordinal))AssetDatabase.ImportAsset(backup.Key,ImportAssetOptions.ForceSynchronousImport);}
        }
        var file=Path.Combine(output,platform+".BuildVerification.json");File.WriteAllText(file,Newtonsoft.Json.JsonConvert.SerializeObject(result,Newtonsoft.Json.Formatting.Indented));return file;
    }
}
