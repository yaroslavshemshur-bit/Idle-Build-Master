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
        [Serializable] sealed class LayoutEvidence
        {public int width,height;public Rect safeArea;public BodyEvidence[] bodies;}
        [Serializable] sealed class BodyEvidence
        {public string sprite;public Rect visible;}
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
            var args = Environment.GetCommandLineArgs();
            int artFlag = Array.IndexOf(args, "--ibm-enemy-art");
            if (artFlag >= 0)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                yield return CaptureEnemyArt(artFlag + 1 < args.Length ? args[artFlag + 1] : "");
            }
            else yield return new WaitForSecondsRealtime(8);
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
        IEnumerator CaptureEnemyArt(string variant)
        {
            var parts = variant.Split('-');
            if (parts.Length != 2 || parts[0].Length != 2 || parts[0][0] != 'L' || parts[0][1] < '1' || parts[0][1] > '8' ||
                !new[] { "pilot", "single", "pair", "group", "boss", "action", "fast", "swarm", "armored", "elite" }.Contains(parts[1]))
            {
                Debug.LogError("Unknown enemy art fixture: " + variant);
                yield break;
            }
            var expires = Time.realtimeSinceStartup + 30f;
            GameRoot root;
            HeroScreenPresenter hero;
            do
            {
                yield return null;
                root = FindAnyObjectByType<GameRoot>();
                hero = FindAnyObjectByType<HeroScreenPresenter>();
            } while ((root?.Session == null || hero == null || hero.worldRoot.childCount == 0) && Time.realtimeSinceStartup < expires);
            if (root?.Session == null || hero == null)
            {
                Debug.LogError("Enemy art fixture did not start.");
                yield break;
            }
            var arguments=Environment.GetCommandLineArgs();int sizeFlag=Array.IndexOf(arguments,"--ibm-smoke-size");
            if(sizeFlag>=0&&sizeFlag+1<arguments.Length)
            {
                var size=arguments[sizeFlag+1].Split('x');
                Screen.SetResolution(int.Parse(size[0]),int.Parse(size[1]),FullScreenMode.Windowed);
                yield return new WaitForSecondsRealtime(.5f);
            }

            var state = root.Session.CaptureAtSafePoint();
            string stage = state.Run.SelectedStageId.Value;
            if (!stage.StartsWith("location-0" + parts[0][1] + ".", StringComparison.Ordinal))
            {
                Debug.LogError("Unexpected fixture stage: " + stage);
                yield break;
            }
            Debug.Log("[EnemyArt] " + variant + " " + stage + " " + state.Combat.EncounterId + ": " +
                string.Join(", ", state.Combat.Actors.Select(a => a.DefinitionId.Value)));
            if (parts[1] == "action")
            {
                bool hit = false, fall = false;
                while ((!hit || !fall) && Time.realtimeSinceStartup < expires)
                {
                    yield return new WaitForEndOfFrame();
                    foreach (var body in hero.worldRoot.GetComponentsInChildren<SpriteRenderer>())
                    {
                        if (!hit && body.name == "R18 Attack stroke" && body.sprite == hero.catalog.combatMotion.impactSprite && body.color.a > .12f)
                        {
                            CaptureRenderedFrame("hit");
                            hit = true;
                        }
                        float tilt = Mathf.Abs(Mathf.DeltaAngle(0, body.transform.localEulerAngles.z));
                        if (!fall && body.name == "Falling enemy" && tilt > 18f && body.color.a > .2f)
                        {
                            CaptureRenderedFrame("fall");
                            fall = true;
                        }
                    }
                }
                if (!hit || !fall) Debug.LogError("Enemy art action frame missing. Hit=" + hit + " fall=" + fall);
                yield break;
            }

            GameLocalization.SetLanguage("ru");
            yield return Frame("battle");
            var bodies=hero.worldRoot.GetComponentsInChildren<CombatActorVisual>().Select(actor=>
            {
                var body=actor.body;var visible=hero.catalog.VisibleBounds(body.sprite);
                var min=hero.worldCamera.WorldToScreenPoint(body.transform.TransformPoint(visible.min));
                var max=hero.worldCamera.WorldToScreenPoint(body.transform.TransformPoint(visible.max));
                return new BodyEvidence{sprite=body.sprite.name,visible=Rect.MinMaxRect(min.x,min.y,max.x,max.y)};
            }).ToArray();
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(destination),"layout.json"),JsonUtility.ToJson(new LayoutEvidence{width=Screen.width,height=Screen.height,safeArea=Screen.safeArea,bodies=bodies},true));
            var participants=hero.view.actorHudLayer.GetComponentsInChildren<ActorHudView>().Where(h=>h.gameObject.activeSelf).ToArray();
            foreach(var participant in participants)
            {
                Click(participant.inspect);
                var detail=hero.view.dialog.GetComponent<InformationPopup>();
                if(detail==null||!detail.IsParticipantContext)Debug.LogError("Participant information did not open.");
                detail?.Close();
            }
            var target = participants.FirstOrDefault(h => h.target.activeSelf);
            if (target == null) Debug.LogError("Active enemy target HUD not found.");
            else
            {
                target.inspect.onClick.Invoke();
                var popup = hero.view.dialog.GetComponent<InformationPopup>();
                if (popup == null || !popup.IsParticipantContext) Debug.LogError("Enemy information did not open.");
                yield return Frame("information");
                popup?.Close();
            }
            hero.OpenWorld();
            if (!hero.WorldOpen || !hero.view.world.OpenSource(stage)) Debug.LogError("World stage did not open: " + stage);
            yield return Frame("world");
            hero.CloseWorld();
        }

        // Capture this exact rendered frame; a deferred capture could miss the short impact or fall.
        void CaptureRenderedFrame(string id)
        {
            var frame = ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(destination), id + ".png"), frame.EncodeToPNG()); }
            finally { Destroy(frame); }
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
