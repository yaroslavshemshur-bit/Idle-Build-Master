using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;

public static class FirebaseEditorInspection
{
    public static object Inspect()
    {
        var resolver = AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => {
            try { return a.GetTypes(); } catch { return new Type[0]; }
        }).FirstOrDefault(t => t.FullName == "GooglePlayServices.PlayServicesResolver");
        return new {
            activeTarget = EditorUserBuildSettings.activeBuildTarget.ToString(),
            androidDefines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android),
            standaloneDefines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone),
            assemblies = AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name.StartsWith("Firebase") || a.GetName().Name.StartsWith("IBM.Integrations")).Select(a => a.GetName().FullName).ToArray(),
            resolverMethods = resolver?.GetMethods(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public).Select(m => m.ToString()).ToArray()
        };
    }
}
