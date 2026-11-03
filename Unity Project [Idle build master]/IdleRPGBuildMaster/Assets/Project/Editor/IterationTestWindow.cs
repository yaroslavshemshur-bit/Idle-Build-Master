using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace IBM.Editor
{
    [InitializeOnLoad]
    public sealed class IterationTestWindow : EditorWindow
    {
        private const string Prefix = "IBM.IterationPreview.";
        private const string SaveOverride = "IBM_TEST_SAVE_DIRECTORY";
        private static readonly string[] Locations = { "5 · Янтарная роща", "6 · Снежная долина", "7 · Долина солнечного камня", "8 · Долина древних руин" };
        private int location;
        private bool boss;

        static IterationTestWindow()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode) RestoreEditor();
            };
        }

        [MenuItem("IBM/Тестирование/Ноябрьская итерация")]
        public static void Open() => GetWindow<IterationTestWindow>("Тестирование игры");

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("Каждый новый сценарий получает отдельный профиль. Остановите Play, чтобы выбрать другой сценарий.", MessageType.Info);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
            {
                if (GUILayout.Button("Начать с чистого профиля")) StartScenario(null);
                EditorGUILayout.Space();
                location = EditorGUILayout.Popup("Локация", location, Locations);
                boss = EditorGUILayout.Toggle("Босс", boss);
                if (GUILayout.Button("Открыть бой")) StartScenario("L" + (location + 5) + (boss ? "-boss" : "-group"));
                if (GUILayout.Button("Открыть с незабранной офлайн-наградой")) StartScenario("Offline");
                string previous = SessionState.GetString(Prefix + "LastProfile", "");
                using (new EditorGUI.DisabledScope(!Directory.Exists(previous)))
                    if (GUILayout.Button("Продолжить последний тестовый профиль")) EnterPlay(previous);
            }
        }

        private static void StartScenario(string seed)
        {
            var profile = Path.Combine(Path.GetTempPath(), "IBM-Editor-Nov-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(profile);
            if (seed != null)
            {
                var folder = Path.Combine(UnityEngine.Application.dataPath, "../../../Docs/IterationNov/Profiles", seed);
                var files = Directory.GetFiles(folder, "save-*.bin");
                if (files.Length != 1) throw new InvalidDataException("Expected one verified test save in " + folder);
                File.Copy(files[0], Path.Combine(profile, Path.GetFileName(files[0])));
            }
            EnterPlay(profile);
        }

        private static void EnterPlay(string profile)
        {
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/HeroScreen.unity");
            if (scene == null) throw new FileNotFoundException("Missing gameplay scene.");
            SessionState.SetString(Prefix + "Environment", Environment.GetEnvironmentVariable(SaveOverride) ?? "");
            SessionState.SetString(Prefix + "StartScene", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) ?? "");
            SessionState.SetString(Prefix + "LastProfile", profile);
            SessionState.SetBool(Prefix + "Active", true);
            Environment.SetEnvironmentVariable(SaveOverride, profile);
            EditorSceneManager.playModeStartScene = scene;
            try { EditorApplication.EnterPlaymode(); }
            catch { RestoreEditor(); throw; }
        }

        private static void RestoreEditor()
        {
            if (!SessionState.GetBool(Prefix + "Active", false)) return;
            string environment = SessionState.GetString(Prefix + "Environment", "");
            Environment.SetEnvironmentVariable(SaveOverride, environment.Length == 0 ? null : environment);
            string scene = SessionState.GetString(Prefix + "StartScene", "");
            EditorSceneManager.playModeStartScene = scene.Length == 0 ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(scene);
            SessionState.EraseBool(Prefix + "Active");
        }
    }
}
