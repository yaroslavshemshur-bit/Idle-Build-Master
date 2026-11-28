using System;
using System.IO;
using System.Linq;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace IBM.Editor
{
    public sealed class GameBuildWindow : EditorWindow
    {
        public const string Scene = "Assets/Scenes/HeroScreen.unity";
        public const string Catalog = "Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset";
        private const string GooglePlayPackageId = "com.holysheep.rebornstronger";
        [SerializeField] private string outputRoot = "Builds";
        [SerializeField] private string androidId = "com.holysheep.rebornstronger";
        [SerializeField] private bool development;
        private string lastResult = "";

        [MenuItem("Tools/Idle Build Master/Build Game")]
        public static void Open() => GetWindow<GameBuildWindow>("Game Builder");

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Idle Build Master", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("HeroScreen • Русский / English (по умолчанию русский).\nWindows x64: портрет 9:19,5, окно под размер экрана.\nAndroid APK: тестовая подпись Unity.\nGoogle Play AAB: release, IL2CPP ARM64, ваш ключ загрузки; версия и package ID берутся из Player Settings.", MessageType.Info);
            outputRoot = EditorGUILayout.TextField("Папка сборок", outputRoot);
            if (GUILayout.Button("Выбрать папку"))
            {
                var path = EditorUtility.OpenFolderPanel("Папка сборок", Path.GetFullPath(outputRoot), "");
                if (!string.IsNullOrEmpty(path)) outputRoot = path;
            }
            androidId = EditorGUILayout.TextField("Android package ID", androidId);
            development = EditorGUILayout.Toggle("Development Build", development);
            using (new EditorGUI.DisabledScope(EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer))
            {
                if (GUILayout.Button("Проверить локализацию и шрифты")) Run(() => ValidateAndPrepare());
                if (GUILayout.Button("Собрать Windows x64")) Run(() => Build(BuildTarget.StandaloneWindows64, outputRoot, androidId, development));
                if (GUILayout.Button("Собрать Android APK")) Run(() => Build(BuildTarget.Android, outputRoot, androidId, development));
                if (GUILayout.Button("Собрать Google Play AAB")) Run(() => BuildGooglePlayAab(outputRoot));
            }
            if (!string.IsNullOrEmpty(lastResult)) EditorGUILayout.HelpBox(lastResult, MessageType.None);
        }

        private void Run(Func<string> action)
        {
            try { lastResult = action(); Debug.Log(lastResult); }
            catch (Exception e) { lastResult = e.Message; Debug.LogException(e); }
        }

        public static string ValidateAndPrepare()
        {
            var ru = GameLocalization.ReadTable("ru");
            var en = GameLocalization.ReadTable("en");
            if (!ru.Keys.OrderBy(x => x).SequenceEqual(en.Keys.OrderBy(x => x)))
                throw new BuildFailedException("Набор ключей ru/en различается.");
            var catalog = AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>(Catalog);
            if (catalog == null || AssetDatabase.LoadAssetAtPath<SceneAsset>(Scene) == null)
                throw new BuildFailedException("Не найдены HeroScreen или HeroScreenCatalog.");
            var characters = new string(string.Concat(ru.Values.Concat(en.Values)).Where(c => !char.IsControl(c)).Distinct().ToArray());
            foreach (var font in new[] { catalog.font, catalog.bodyFont }.Distinct())
            {
                if (font == null) throw new BuildFailedException("Не назначен шрифт интерфейса.");
                font.TryAddCharacters(characters, out string _);
                if (!font.HasCharacters(characters, out uint[] missing, true, true))
                    throw new BuildFailedException("Шрифт " + font.name + " не поддерживает Unicode: " + string.Join(", ", missing));
                EditorUtility.SetDirty(font);
            }
            AssetDatabase.SaveAssets();
            return "Локализация: " + ru.Count + " ключей × 2 языка; шрифты поддерживают все символы.";
        }

        // Also callable from Unity -executeMethod or the connected Editor CLI.
        public static void BuildWindows() => Debug.Log(Build(BuildTarget.StandaloneWindows64, "Builds", PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android), false));
        public static void BuildAndroid() => Debug.Log(Build(BuildTarget.Android, "Builds", PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android), false));

        [MenuItem("Tools/Idle Build Master/Build Google Play AAB")]
        public static void BuildGooglePlayAabMenu() => Debug.Log(BuildGooglePlayAab("Builds"));

        public static string BuildGooglePlayAab(string output)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || BuildPipeline.isBuildingPlayer)
                throw new BuildFailedException("Остановите Play Mode и дождитесь завершения компиляции/сборки.");
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
                throw new BuildFailedException("В Unity Hub установите Android Build Support (SDK, NDK, OpenJDK).");

            var packageId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            if (packageId != GooglePlayPackageId)
                throw new BuildFailedException("Для обновления Google Play нужен package ID " + GooglePlayPackageId + ".");
            var version = PlayerSettings.bundleVersion;
            var versionCode = PlayerSettings.Android.bundleVersionCode;
            if (string.IsNullOrWhiteSpace(version) || versionCode < 1)
                throw new BuildFailedException("Укажите версию и Android Bundle Version Code в Player Settings.");
            if (!PlayerSettings.Android.useCustomKeystore || string.IsNullOrWhiteSpace(PlayerSettings.Android.keystoreName) ||
                string.IsNullOrWhiteSpace(PlayerSettings.Android.keyaliasName))
                throw new BuildFailedException("В Player Settings → Android → Publishing Settings выберите Custom Keystore и alias ключа загрузки.");
            if (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) || string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
                throw new BuildFailedException("Введите Keystore Password и Key Password в Publishing Settings перед сборкой.");

            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length == 0 || scenes[0] != Scene)
                throw new BuildFailedException("HeroScreen должен быть первой включённой сценой в Build Profiles.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                throw new BuildFailedException("Сборка отменена: сцены не сохранены.");

            var directory = Path.Combine(Path.GetFullPath(output), "GooglePlay",
                version + "-" + versionCode + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            var path = Path.Combine(directory, "RebornStronger-" + version + "-" + versionCode + ".aab");
            Directory.CreateDirectory(directory);

            var oldBundle = EditorUserBuildSettings.buildAppBundle;
            var oldExport = EditorUserBuildSettings.exportAsGoogleAndroidProject;
            var oldBackend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android);
            var oldArchitecture = PlayerSettings.Android.targetArchitectures;
            try
            {
                EditorUserBuildSettings.buildAppBundle = true;
                EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes, locationPathName = path, target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android, options = BuildOptions.None
                });
                var summary = report.summary;
                File.WriteAllText(Path.Combine(directory, "BuildResult.txt"),
                    "Android AAB " + version + " (" + versionCode + ")\n" + summary.result +
                    "\nErrors: " + summary.totalErrors + "\nWarnings: " + summary.totalWarnings + "\n" + path);
                if (summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException("AAB-сборка " + summary.result + ". Ошибок: " + summary.totalErrors + ". См. Console и " + directory);
                return "Готово: " + path;
            }
            finally
            {
                EditorUserBuildSettings.buildAppBundle = oldBundle;
                EditorUserBuildSettings.exportAsGoogleAndroidProject = oldExport;
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, oldBackend);
                PlayerSettings.Android.targetArchitectures = oldArchitecture;
            }
        }

        public static string Build(BuildTarget target, string output, string packageId, bool developmentBuild)
        {
            if (target != BuildTarget.Android && target != BuildTarget.StandaloneWindows64)
                throw new ArgumentOutOfRangeException(nameof(target));
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || BuildPipeline.isBuildingPlayer)
                throw new BuildFailedException("Остановите Play Mode и дождитесь завершения компиляции/сборки.");
            var group = BuildPipeline.GetBuildTargetGroup(target);
            if (!BuildPipeline.IsBuildTargetSupported(group, target))
                throw new BuildFailedException("В Unity Hub установите модуль " + (target == BuildTarget.Android ? "Android Build Support (SDK, NDK, OpenJDK)" : "Windows Build Support") + " для текущего Editor.");
            if (target == BuildTarget.Android && !System.Text.RegularExpressions.Regex.IsMatch(packageId ?? "", @"^[a-zA-Z][a-zA-Z0-9_]*(\.[a-zA-Z][a-zA-Z0-9_]*)+$"))
                throw new BuildFailedException("Некорректный Android package ID.");
            ValidateAndPrepare();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                throw new BuildFailedException("Сборка отменена: сцены не сохранены.");
            var directory = Path.Combine(Path.GetFullPath(output), target == BuildTarget.Android ? "Android" : "Windows",
                DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            var path = Path.Combine(directory, "IdleBuildMaster" + (target == BuildTarget.Android ? ".apk" : ".exe"));
            Directory.CreateDirectory(directory);

            var oldMode = PlayerSettings.fullScreenMode;
            var oldWidth = PlayerSettings.defaultScreenWidth;
            var oldHeight = PlayerSettings.defaultScreenHeight;
            var oldResizable = PlayerSettings.resizableWindow;
            var oldNative = PlayerSettings.defaultIsNativeResolution;
            var oldOrientation = PlayerSettings.defaultInterfaceOrientation;
            var oldBundle = EditorUserBuildSettings.buildAppBundle;
            var oldExport = EditorUserBuildSettings.exportAsGoogleAndroidProject;
            var oldBackend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android);
            var oldArchitecture = PlayerSettings.Android.targetArchitectures;
            var oldId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            var oldKeystore = PlayerSettings.Android.useCustomKeystore;
            try
            {
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.defaultScreenWidth = 450;
                PlayerSettings.defaultScreenHeight = 975;
                PlayerSettings.defaultIsNativeResolution = false;
                PlayerSettings.resizableWindow = true;
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
                if (target == BuildTarget.Android)
                {
                    EditorUserBuildSettings.buildAppBundle = false;
                    EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
                    PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
                    PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, packageId);
                    PlayerSettings.Android.useCustomKeystore = false;
                }
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { Scene }, locationPathName = path, target = target, targetGroup = group,
                    options = developmentBuild ? BuildOptions.Development : BuildOptions.None
                });
                var summary = report.summary;
                File.WriteAllText(Path.Combine(directory, "BuildResult.txt"),
                    target + "\n" + summary.result + "\nErrors: " + summary.totalErrors + "\nWarnings: " + summary.totalWarnings + "\n" + path);
                if (summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException("Сборка " + summary.result + ". Ошибок: " + summary.totalErrors + ". См. Console и " + directory);
                return "Готово: " + path;
            }
            finally
            {
                PlayerSettings.fullScreenMode = oldMode;
                PlayerSettings.defaultScreenWidth = oldWidth;
                PlayerSettings.defaultScreenHeight = oldHeight;
                PlayerSettings.resizableWindow = oldResizable;
                PlayerSettings.defaultIsNativeResolution = oldNative;
                PlayerSettings.defaultInterfaceOrientation = oldOrientation;
                EditorUserBuildSettings.buildAppBundle = oldBundle;
                EditorUserBuildSettings.exportAsGoogleAndroidProject = oldExport;
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, oldBackend);
                PlayerSettings.Android.targetArchitectures = oldArchitecture;
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, oldId);
                PlayerSettings.Android.useCustomKeystore = oldKeystore;
            }
        }
    }
}
