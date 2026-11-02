#if UNITY_EDITOR || DEBUG
using System;
using System.Collections;
using System.IO;
using System.Linq;
using IBM.Presentation.UI;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;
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
            if(root!=null && root.Session!=null && Array.IndexOf(Environment.GetCommandLineArgs(),"--ibm-ui-tour")>=0)
                yield return InspectScreens(root);
            ScreenCapture.CaptureScreenshot(report.screenshot);
            yield return new WaitForSecondsRealtime(1);
            report.errorCount = errors;
            File.WriteAllText(destination, JsonUtility.ToJson(report, true));
            UnityEngine.Application.Quit(report.sessionReady && !report.recoveryRequired && errors == 0 ? 0 : 1);
        }
        IEnumerator InspectScreens(GameRoot root)
        {
            var hero=FindAnyObjectByType<HeroScreenPresenter>();
            var shop=hero.view.GetComponent<ShopPanel>();
            GameLocalization.SetLanguage("ru");
            yield return Frame("restored");
            Click(hero.view.tabs[4]);
            yield return Frame("upgrades");
            shop.OpenPurchase("str");
            yield return Frame("purchase");
            shop.CloseOverlays();
            Click(hero.view.tabs[0]);
            yield return Frame("hero");
            Click(hero.view.derivedInfo[5]);
            yield return Frame("accuracy");
            Click(hero.view.dialog.GetComponentsInChildren<Button>().First(b=>b.name=="Close"));
            Click(hero.view.GetComponent<UnifiedCombatHeaderLayout>().chest.GetComponent<Button>());
            yield return Frame("crystals");
            var tabs=shop.storefront.GetComponentsInChildren<Button>();
            Click(tabs.First(b=>b.name=="BundleOffers"));
            yield return Frame("bundles");
            Click(tabs.First(b=>b.name=="CloseStore"));
            Click(hero.view.tabs[2]);
            yield return Frame("powers");
            bool pending=root.Session.CaptureAtSafePoint().Run.PendingPowerOffer.Count>0;
            if(pending && !hero.view.powerChoice.gameObject.activeInHierarchy)Debug.LogError("Cannot return to pending offer");
            hero.ShowMyPowers();
            hero.view.powersBrowser.SelectTab(1);
            yield return Frame("library");
            hero.view.powersBrowser.scroll.verticalNormalizedPosition=.55f;
            yield return Frame("locked");
            Click(hero.view.locationButton);
            yield return Frame("world");
            if(!hero.WorldOpen)Debug.LogError("Cannot navigate away from offer");
            hero.CloseWorld();
            Click(hero.view.tabs[1]);
            yield return Frame("equipment");
            long before=root.Session.ReadRewards().Balance;
            root.ShowDevelopmentPanel=true;
            root.GrantDevelopmentCurrency(true,5);
            root.GrantDevelopmentCurrency(false,10);
            if(root.Session.ReadRewards().Balance!=before+5)Debug.LogError("Development crystal grant failed");
            yield return Frame("development");
            root.ShowDevelopmentPanel=false;
            Click(hero.view.tabs[4]);
            Debug.Log("[IBM.Smoke] UI tour complete");
        }
        static void Click(Button button)
        {
            Canvas.ForceUpdateCanvases();
            var rect=(RectTransform)button.transform;
            var point=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center));
            var pointer=new PointerEventData(EventSystem.current){position=point};
            var hits=new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer,hits);
            if(hits.Count==0 || hits[0].gameObject.GetComponentInParent<Button>()!=button)
                Debug.LogError("[IBM.Smoke] blocked "+button.name+" by "+(hits.Count==0?"nothing":hits[0].gameObject.name));
            button.onClick.Invoke();
        }
        IEnumerator Frame(string id)
        {
            yield return new WaitForSecondsRealtime(.45f);
            ScreenCapture.CaptureScreenshot(Path.Combine(Path.GetDirectoryName(destination),id+".png"));
            yield return new WaitForSecondsRealtime(.22f);
        }
        void OnDestroy() { UnityEngine.Application.logMessageReceived -= Observe; }
    }
}
#endif
