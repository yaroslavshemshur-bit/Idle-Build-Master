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
                if (GUILayout.Button("Воспроизвести лаг на сейве 28692…")) StartLagReplay();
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

        [Serializable]
        private sealed class ReplayEnvelope
        {
            public string formatId;
            public int schemaVersion;
            public string payloadChecksum;
            public string payloadJson;
        }

        private static string Sha256(byte[] bytes)
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        private static void StartLagReplay()
        {
            string source = EditorUtility.OpenFilePanel("Выберите исходный save-00000000000000028692.bin", "", "bin");
            if (source.Length != 0) StartLagReplay(source);
        }

        private static void StartLagReplay(string source)
        {
            var bytes = File.ReadAllBytes(source);
            if (Sha256(bytes) != "f6c6a710b024e47e4951f6b4ce2e95191d1432b3f724966cfc5323faedab6842")
            {
                EditorUtility.DisplayDialog("Бой 4-2", "Для этого сценария нужен исходный файл 28692.", "OK");
                return;
            }

            // Only this measured fixture is adapted. Retain its combat, account and RNG payload verbatim.
            var utf8 = new System.Text.UTF8Encoding(false);
            var envelope = JsonUtility.FromJson<ReplayEnvelope>(utf8.GetString(bytes));
            envelope.payloadJson = envelope.payloadJson
                .Replace("c066f417fcb648bef4a787fd130e172be38765ad76bf7d95ab55b121da5e39f7",
                         "2e2481cc7e87b2aa98682555e980c043c91d36801316b50c93a055de0ccb8364")
                .Replace("\"collectionRulesVersion\":2", "\"collectionRulesVersion\":3");
            envelope.payloadChecksum = Sha256(utf8.GetBytes(envelope.payloadJson));
            var profile = Path.Combine(Path.GetTempPath(), "IBM-Editor-28692-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(profile);
            File.WriteAllText(Path.Combine(profile, "save-00000000000000028692.bin"), JsonUtility.ToJson(envelope), utf8);
            EnterPlay(profile);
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
