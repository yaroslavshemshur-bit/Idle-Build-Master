#if DEBUG
using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace IBM.Presentation
{
    // Opt-in standalone verification only. Absent from non-development builds.
    public sealed class DevelopmentSmokeProbe : MonoBehaviour
    {
        [Serializable] sealed class Report
        {
            public bool sessionReady, recoveryRequired;
            public int frames, errorCount, audioSources, audioListeners, targetFrameRate, vSyncCount;
            public float sampledFramesPerSecond;
            public string scene, saveDirectory, screenshot;
        }
        string destination;
        int errors;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            if (!Debug.isDebugBuild || UnityEngine.Application.isEditor) return;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "--ibm-smoke-report")
                {
                    // Explicit test path only; never silently choose the user's profile.
                    if (Array.IndexOf(args, "--ibm-save-directory") < 0)
                        throw new ArgumentException("Standalone smoke requires --ibm-save-directory.");
                    if (!Path.IsPathFullyQualified(args[i + 1]))
                        throw new ArgumentException("Smoke report path must be absolute.");
                    var go = new GameObject("Development Smoke Probe");
                    DontDestroyOnLoad(go);
                    var probe = go.AddComponent<DevelopmentSmokeProbe>();
                    probe.destination = args[i + 1];
                    UnityEngine.Application.logMessageReceived += probe.Observe;
                    return;
                }
        }
        void Observe(string message, string stack, LogType type)
        { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++; }
        IEnumerator Start()
        {
            int initialFrame = Time.frameCount;
            float initialTime = Time.realtimeSinceStartup;
            yield return new WaitForSecondsRealtime(8);
            var root = FindAnyObjectByType<GameRoot>();
            var audio = FindAnyObjectByType<IBM.Presentation.UI.GameAudioManager>();
            var report = new Report {
                sessionReady = root != null && root.Session != null,
                recoveryRequired = root != null && root.PersistenceRecoveryRequired,
                frames = Time.frameCount,
                targetFrameRate = UnityEngine.Application.targetFrameRate,
                vSyncCount = QualitySettings.vSyncCount,
                sampledFramesPerSecond = (Time.frameCount - initialFrame) / Mathf.Max(.001f, Time.realtimeSinceStartup - initialTime),
                audioSources = audio == null ? 0 : audio.GetComponents<AudioSource>().Length,
                audioListeners = FindObjectsByType<AudioListener>().Length,
                scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path,
                saveDirectory = LocalSaveLocation.Resolve(UnityEngine.Application.persistentDataPath),
                screenshot = Path.ChangeExtension(destination, ".png")
            };
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            ScreenCapture.CaptureScreenshot(report.screenshot);
            yield return new WaitForSecondsRealtime(1);
            report.errorCount = errors;
            File.WriteAllText(destination, JsonUtility.ToJson(report, true));
            UnityEngine.Application.Quit(report.sessionReady && !report.recoveryRequired && errors == 0 ? 0 : 1);
        }
        void OnDestroy() { UnityEngine.Application.logMessageReceived -= Observe; }
    }
}
#endif
