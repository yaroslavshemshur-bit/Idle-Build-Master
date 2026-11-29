using UnityEngine.UI;
using TMPro;
using System;
using System.IO;
using System.Linq;
using IBM.Application;
using IBM.Authoring;
using IBM.Infrastructure;
using IBM.Presentation;
using IBM.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace IBM.Editor.UI
{
    [InitializeOnLoad]
    public static class SeasonEventPreview
    {
        const string Prefix = "IBM.SeasonPreview.";
        const string SaveOverride = "IBM_TEST_SAVE_DIRECTORY";
        const string ThemePath = "Assets/Project/Art/UI/SeasonEvent/Christmas/ChristmasEventPresentation.asset";
        static SeasonEventWindow window;
        static int captureStep;
        static int initialFrame;
        static double waitUntil, sizeDeadline, captureDeadline;
        static string pendingCapture;
        static string Evidence => Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "../../../Docs/Technical/ChristmasEventUI"));

        static SeasonEventPreview() => EditorApplication.playModeStateChanged += StateChanged;

        [MenuItem("IBM/UI/Christmas Event/Preview")]
        public static void Preview() => Begin(false);

        [MenuItem("IBM/UI/Christmas Event/Capture Visual Fixtures")]
        public static void Capture() => Begin(true);

        [MenuItem("IBM/UI/Christmas Event/No Progress")]
        static void NoProgress() => Show("open", 0, 1);

        [MenuItem("IBM/UI/Christmas Event/Midseason Progress")]
        static void Midseason() => Show("open", 35, 4);

        [MenuItem("IBM/UI/Christmas Event/Closed Entry, Active Run")]
        static void Closed() => Show("closedActive", 35, 4);

        [MenuItem("IBM/UI/Christmas Event/Unconfirmed Time")]
        static void Unconfirmed() => Show("timeUnavailable", 0, 0);

        [MenuItem("IBM/UI/Christmas Event/Short, Completed Track")]
        static void Completed() => Show("open", 80, 8);

        [MenuItem("IBM/UI/Christmas Event/Restarted Run and Two Seasons")]
        static void Restarted() => Show("open", 58, 1, () => Show("closedActive", 80, 8, Restarted));

        static void Begin(bool capture)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            SeasonEventBuilder.Build();
            SessionState.SetString(Prefix + "Environment", Environment.GetEnvironmentVariable(SaveOverride) ?? "");
            SessionState.SetString(Prefix + "StartScene", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) ?? "");
            SessionState.SetBool(Prefix + "Active", true);
            SessionState.SetBool(Prefix + "Capture", capture);
            string profile = Path.Combine(Path.GetTempPath(), "IBM-Christmas-Preview-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(profile);
            Environment.SetEnvironmentVariable(SaveOverride, profile);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/HeroScreen.unity");
            try
            {
                SeedPreviewProfile(profile);
                EditorApplication.EnterPlaymode();
            }
            catch { Restore(); throw; }
        }

        static void SeedPreviewProfile(string profile)
        {
            const string authoring = "Assets/Project/Content/Authoring/";
            var content = AssetDatabase.LoadAssetAtPath<GameContentAsset>(authoring + "GameContent.asset");
            var balance = AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>(authoring + "Tuning/BalanceTuning.asset");
            var reset = Resources.Load<BalanceTuningAsset>("ResetBalanceTuning");
            Resources.Load<CollectionTuningAsset>("CollectionTuning").Apply();
            var binding = new ProductionCatalogBinding(content, balance, ResetTuning.Compile(reset.Compile()),
                Resources.Load<SkinCatalogAsset>("SkinCatalog"), Resources.Load<SeasonCatalogAsset>("SeasonCatalog"));
            var state = GameSession.CreateFreshState(binding.Content, binding.Versions, Guid.NewGuid().ToString("N"), 349, DateTime.UtcNow);
            state.Account.Tutorial = TutorialProgress.None;
            binding.CreateSaves(new FileSaveStore(profile)).Save(binding.CreateSession(state));
        }

        static void StateChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Prefix + "Active", false)) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                captureStep = 0;
                initialFrame = Time.frameCount;
                waitUntil = EditorApplication.timeSinceStartup + 1;
                EditorApplication.update += Advance;
            }
            if (state == PlayModeStateChange.EnteredEditMode) Restore();
        }

        static void Restore()
        {
            EditorApplication.update -= Advance;
            pendingCapture = null;
            string environment = SessionState.GetString(Prefix + "Environment", "");
            Environment.SetEnvironmentVariable(SaveOverride, environment.Length == 0 ? null : environment);
            string scene = SessionState.GetString(Prefix + "StartScene", "");
            EditorSceneManager.playModeStartScene = scene.Length == 0 ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(scene);
            SessionState.SetBool(Prefix + "Active", false);
        }

        static void Advance()
        {
            if (EditorApplication.timeSinceStartup < waitUntil || Time.frameCount < initialFrame + 3) return;
            if (!SessionState.GetBool(Prefix + "Capture", false))
            {
                SetGameViewSize(1206, 2622);
                Midseason();
                EditorApplication.update -= Advance;
                return;
            }
            try { CaptureStep(); }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.update -= Advance;
            }
        }

        static void CaptureStep()
        {
            switch (captureStep++)
            {
                case 0:
                    Directory.CreateDirectory(Evidence);
                    SetGameViewSize(1206, 2622);
                    GameLocalization.SetPreviewLanguage("ru");
                    break;
                case 1:
                    var view = UnityEngine.Object.FindAnyObjectByType<HeroScreenView>();
                    var bells = view.transform.Find("Season Event Bells");
                    var wardrobe = view.transform.Find("SkinHudEntry(Clone)");
                    if (!bells || !bells.gameObject.activeInHierarchy || !wardrobe || !wardrobe.gameObject.activeInHierarchy)
                        throw new InvalidOperationException("The combat HUD must show both the bells and wardrobe.");
                    if (!Save("Christmas-Combat-HUD-1206x2622-RU.png",1206,2622)) captureStep--;
                    break;
                case 2:
                    GameLocalization.SetPreviewLanguage("en");
                    Midseason();
                    break;
                case 3:
                    if (!Save("Christmas-1206x2622-EN.png", 1206, 2622)) captureStep--;
                    break;
                case 4:
                    if (!window.nextButton.gameObject.activeSelf) throw new InvalidOperationException("Expected more rewards.");
                    window.nextButton.onClick.Invoke();
                    window.nextButton.onClick.Invoke();
                    break;
                case 5:
                    if (!window.previousButton.gameObject.activeSelf) throw new InvalidOperationException("Expected scroll to advance.");
                    if (!Save("Christmas-1206x2622-EN-scroll-end.png", 1206, 2622)) captureStep--;
                    break;
                case 6:
                    window.closeButton.onClick.Invoke();
                    if (window.gameObject.activeSelf) throw new InvalidOperationException("The close button did not dismiss the modal.");
                    SetGameViewSize(1080, 1920);
                    GameLocalization.SetPreviewLanguage("ru");
                    Midseason();
                    break;
                case 7:
                    if (!Save("Christmas-1080x1920-RU.png", 1080, 1920)) captureStep--;
                    break;
                case 8:
                    Closed();
                    if (window.startButton.interactable) throw new InvalidOperationException("Closed entry must disable the action.");
                    break;
                case 9:
                    if (!Save("Christmas-1080x1920-RU-closed.png", 1080, 1920)) captureStep--;
                    break;
                default:
                    GameLocalization.SetPreviewLanguage("en");
                    SetGameViewSize(1206, 2622);
                    Midseason();
                    EditorApplication.update -= Advance;
                    Debug.Log("Christmas Event visual fixtures captured.");
                    break;
            }
            waitUntil = EditorApplication.timeSinceStartup + .65;
            initialFrame = Time.frameCount;
        }

        internal static void SetGameViewSize(int width, int height)
        {
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var assembly = typeof(EditorWindow).Assembly;
            var sizesType = assembly.GetType("UnityEditor.GameViewSizes");
            var singleton = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
            var sizes = singleton.GetProperty("instance").GetValue(null);
            var group = sizesType.GetProperty("currentGroup", flags).GetValue(sizes);
            var groupType = group.GetType();
            var sizeType = assembly.GetType("UnityEditor.GameViewSize");
            var count = (int)groupType.GetMethod("GetTotalCount", flags).Invoke(group, null);
            string label = $"Christmas QA {width}x{height}";
            int i = 0;
            for (; i < count; i++)
            {
                var size = groupType.GetMethod("GetGameViewSize", flags).Invoke(group, new object[] { i });
                if ((string)sizeType.GetProperty("baseText", flags).GetValue(size) == label) break;
            }
            if (i == count)
            {
                var fixedResolution = Enum.ToObject(assembly.GetType("UnityEditor.GameViewSizeType"), 1);
                var size = Activator.CreateInstance(sizeType, fixedResolution, width, height, label);
                groupType.GetMethod("AddCustomSize", flags).Invoke(group, new[] { size });
            }
            var viewType = assembly.GetType("UnityEditor.GameView");
            var view = EditorWindow.GetWindow(viewType);
            viewType.GetProperty("selectedSizeIndex", flags).SetValue(view, i);
            view.Focus();
            view.Repaint();
            sizeDeadline = EditorApplication.timeSinceStartup + 12;
        }

        static bool Save(string name, int width, int height)
        {
            if (Screen.width != width || Screen.height != height)
            {
                if (EditorApplication.timeSinceStartup < sizeDeadline) return false;
                throw new InvalidOperationException($"Game View has {Screen.width}×{Screen.height}, expected {width}×{height}.");
            }
            string path = Path.Combine(Evidence, name);
            if (pendingCapture != path)
            {
                pendingCapture = path;
                captureDeadline = EditorApplication.timeSinceStartup + 12;
                RequestCapture(path);
                return false;
            }
            if (File.Exists(path) && ContainsGameView(path))
            {
                pendingCapture = null;
                return true;
            }
            if (EditorApplication.timeSinceStartup >= captureDeadline)
                throw new InvalidOperationException("Game View produced no rendered frame for " + name);
            RequestCapture(path);
            return false;
        }

        static void RequestCapture(string path)
        {
            if (File.Exists(path)) File.Delete(path);
            EditorApplication.QueuePlayerLoopUpdate();
            ScreenCapture.CaptureScreenshot(path);
        }

        static bool ContainsGameView(string path)
        {
            var sample = new Texture2D(2, 2);
            try
            {
                if (!ImageConversion.LoadImage(sample, File.ReadAllBytes(path))) return false;
                for (int row = 1; row < 4; row++)
                    for (int column = 1; column < 4; column++)
                    {
                        var pixel = sample.GetPixel(sample.width * column / 4, sample.height * row / 4);
                        if (pixel.r > .05f || pixel.g > .05f || pixel.b > .05f) return true;
                    }
                return false;
            }
            catch (IOException) { return false; }
            finally { UnityEngine.Object.DestroyImmediate(sample); }
        }

        static void Show(string status, int depth, int stage, Action switchSeason = null)
        {
            if (!EditorApplication.isPlaying || !SessionState.GetBool(Prefix + "Active", false)) return;
            var theme = AssetDatabase.LoadAssetAtPath<SeasonEventPresentation>(ThemePath);
            if (!window)
            {
                var safe = UnityEngine.Object.FindFirstObjectByType<SafeAreaRoot>();
                window = UnityEngine.Object.Instantiate(theme.window, safe.transform);
            }
            window.transform.SetAsLastSibling();
            var season = UnityEngine.Object.FindAnyObjectByType<GameRoot>().Session.ReadSeasonContent().Single();
            var milestones = SeasonEventPresenter.BuildMilestones(theme, season, depth);
            // Use the authored catalog and clock boundaries, with a fixed UTC fixture for repeatable captures.
            var sampleUtc = season.OpensUtc.Value.AddDays(14);
            var data = new SeasonWindowData
            {
                Title = GameLocalization.Text(theme.localizationPrefix + "title"),
                Subtitle = GameLocalization.Text(theme.localizationPrefix + "subtitle"),
                Description = GameLocalization.Text(theme.localizationPrefix + "description"),
                Status = status,
                Remaining = status == "open" ? season.ClosesUtc - sampleUtc : null,
                Depth = depth,
                Goal = season.GoalDepth,
                CountsBattles = true,
                Stage = stage,
                SeasonYear = switchSeason == null ? null : status == "open" ? 2027 : 2026,
                StageCount = season.LocationCount,
                Milestones = milestones
            };
            window.Open(data, () => Debug.Log("Preview action selected. The game session is unchanged."), switchSeason);
        }
    }
}


namespace IBM.Editor.UI
{
    public static class SeasonEventBuilder
    {
        const string Art = "Assets/Project/Art/UI/SeasonEvent/Christmas/";
        const string Fonts = "Assets/Project/Art/UI/HeroScreen/Fonts/";
        const string Prefabs = "Assets/Project/Prefabs/UI/SeasonEvent/";
        const string Theme = "Assets/Project/Art/UI/SeasonEvent/Christmas/ChristmasEventPresentation.asset";
        const string Catalog = "Assets/Project/Resources/SeasonEventPresentations.asset";
        const string Settings = "Assets/Project/Art/UI/Settings/Owner/";
        static readonly Color Ink = new(.10f, .075f, .16f);
        static readonly Color Gold = new(1f, .80f, .28f);
        static readonly Color Cream = new(1f, .90f, .70f);

        [MenuItem("IBM/UI/Build Christmas Event Prefabs")]
        public static void Build()
        {
            Directory.CreateDirectory(Prefabs);
            ConfigureSprites();
            var standard = ExistingOrSave("StandardEventRewardCard", () => Card(false));
            var premium = ExistingOrSave("PremiumEventRewardCard", () => Card(true));
            var existingMilestone = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "EventMilestoneItem.prefab");
            bool reviseMilestone = existingMilestone && !existingMilestone.GetComponent<SeasonMilestoneItem>().connector;
            var milestone = ExistingOrSave("EventMilestoneItem", () => Milestone(standard, premium), reviseMilestone);
            var existingWindow = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "ChristmasEventWindow.prefab");
            bool revise = existingWindow && (reviseMilestone || !existingWindow.GetComponentInChildren<Mask>(true));
            var window = ExistingOrSave("ChristmasEventWindow", () => Window(milestone), revise);
            var entry = ExistingOrSave("SeasonEventShortcut", Shortcut);
            var theme = AssetDatabase.LoadAssetAtPath<SeasonEventPresentation>(Theme);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<SeasonEventPresentation>();
                theme.eventId = "event.winter";
                theme.localizationPrefix = "season.christmas.";
                theme.window = window;
                theme.entry = entry;
                theme.crystals = Sprite("RewardCrystals");
                theme.fallbackReward = Sprite("D01");
                AssetDatabase.CreateAsset(theme, Theme);
            }
            if (theme.window != window)
            {
                theme.window = window;
                EditorUtility.SetDirty(theme);
            }
            if (AssetDatabase.LoadAssetAtPath<SeasonEventPresentationCatalog>(Catalog) == null)
            {
                var catalog = ScriptableObject.CreateInstance<SeasonEventPresentationCatalog>();
                catalog.themes = new[] { theme };
                AssetDatabase.CreateAsset(catalog, Catalog);
            }
            AssetDatabase.SaveAssets();
        }

        static T ExistingOrSave<T>(string name, System.Func<T> build, bool revise = false) where T : Component
        {
            string path = Prefabs + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path)?.GetComponent<T>();
            if (existing != null && !revise) return existing;
            var root = build().gameObject;
            try
            {
                root.name = name;
                return PrefabUtility.SaveAsPrefabAsset(root, path).GetComponent<T>();
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        static Button Shortcut()
        {
            var button = Panel("Season Event", null, "E01", .746f, .18f, .966f, .84f, 2);
            Label("Season Event Label", button.rectTransform, .055f, .08f, .945f, .87f, 31, Ink, false, true);
            return Button(button);
        }

        static SeasonEventWindow Window(SeasonMilestoneItem milestone)
        {
            var root = Rect("ChristmasEventWindow", null, 0, 0, 1, 1);
            var window = root.gameObject.AddComponent<SeasonEventWindow>();
            var shade = Graphic("Backdrop", root, 0, 0, 1, 1);
            shade.color = new Color(0, 0, 0, .74f);
            shade.raycastTarget = true;
            shade.gameObject.AddComponent<CanvasDimmer>();
            var frame = Panel("Frame", root, "Core05", .018f, .171f, .982f, .908f, 1);
            var body = frame.rectTransform;
            var artMask = Panel("Rounded Art Mask", body, "RoundedEventArtMask", .014f, .011f, .986f, .989f, 1);
            artMask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var art = artMask.rectTransform;
            Graphic("Story Sky", art, 0, 0, 1, .054f, Sprite("StorySky"));
            var story = Rect("Story Crop", art, 0, .051f, 1, .397f);
            story.gameObject.AddComponent<RectMask2D>();
            Cover("Story Banner", story, "Core02");
            var decoration = Rect("Footer Crop", art, 0, .820f, 1, 1);
            decoration.gameObject.AddComponent<RectMask2D>();
            Cover("Footer Decoration", decoration, "Core04");
            Picture("Header Artwork", body, "Core01", .071f, -.067f, .913f, .095f);
            window.title = Label("Title", body, .212f, .013f, .772f, .060f, 72, Color.white, true);
            window.subtitle = Label("Subtitle", body, .245f, .055f, .740f, .084f, 45, Cream, true);
            Picture("Subtitle Sparkle Left", body, "Sparkle", .282f, .056f, .312f, .083f);
            Picture("Subtitle Sparkle Right", body, "Sparkle", .675f, .056f, .705f, .083f);
            var close = Graphic("Close", body, .889f, .014f, .975f, .066f,
                AssetDatabase.LoadAssetAtPath<Sprite>(Settings + "settings_close_red_base.png"));
            AddAspect(close, AspectRatioFitter.AspectMode.FitInParent);
            var x = Graphic("Cross", close.rectTransform, .19f, .20f, .81f, .78f,
                AssetDatabase.LoadAssetAtPath<Sprite>(Settings + "settings_close_cross.png"));
            x.preserveAspect = true;
            window.closeButton = Button(close);

            var timer = Panel("Countdown Panel", body, "C01", .079f, .332f, .572f, .378f, 1.7f).rectTransform;
            Picture("Clock", timer, "D03", .065f, .11f, .205f, .85f);
            window.countdownTitle = Label("Countdown Title", timer, .227f, .13f, .656f, .87f, 36, Color.white, true, true);
            window.countdown = Label("Remaining", timer, .659f, .12f, .94f, .88f, 40, Gold, true);
            var stage = Panel("Stage Panel", body, "C05", .651f, .332f, .929f, .378f, 1.8f).rectTransform;
            window.stage = Label("Stage", stage, .08f, .14f, .92f, .84f, 42, new Color(.04f, .12f, .25f));
            window.otherSeason = Button(Panel("Other Season", body, "C01", .654f, .296f, .926f, .327f, 2));
            window.otherSeasonText = Label("Other Season Label", (RectTransform)window.otherSeason.transform,
                .06f, .06f, .94f, .92f, 27, Color.white, true, true);
            window.otherSeason.gameObject.SetActive(false);

            var description = Panel("Description Panel", body, "C02", .017f, .385f, .983f, .458f, 1.6f).rectTransform;
            Picture("Left Snowflake", description, "DescriptionFlake", .039f, .26f, .095f, .74f);
            Picture("Right Snowflake", description, "DescriptionFlake", .905f, .26f, .961f, .74f);
            window.description = Label("Description", description, .105f, .09f, .895f, .90f, 32, Ink, false, true);
            window.description.textWrappingMode = TextWrappingModes.Normal;

            var parchment = Panel("Progress and Rewards", body, "C04", .021f, .468f, .979f, .822f, 1.2f).rectTransform;
            var progress = Panel("Progress Panel", parchment, "C03", .02f, .027f, .98f, .218f, 1.85f).rectTransform;
            Picture("Progress Snowflake", progress, "ProgressFlake", .023f, .016f, .136f, .935f);
            window.progressTitle = Label("Progress Title", progress, .153f, .054f, .623f, .46f, 40, Color.white, true);
            window.progressTitle.alignment = TextAlignmentOptions.MidlineLeft;
            window.progressValue = Label("Progress Value", progress, .627f, .054f, .956f, .46f, 40, Color.white, true, true);
            window.progressValue.alignment = TextAlignmentOptions.MidlineRight;
            var progressTrack = Panel("Progress Track", progress, "B01", .151f, .55f, .968f, .855f, .72f).rectTransform;
            window.progressFill = Panel("Fill", progressTrack, "B02", 0, 0, 1, 1, .72f);

            var tray = Graphic("Reward Tray", parchment, .017f, .237f, .983f, .966f);
            tray.color = new Color(1, .94f, .87f, .43f);
            tray.raycastTarget = true;
            var scroll = tray.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = true;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 45;
            var viewport = Rect("Viewport", tray.rectTransform, .0f, .0f, .966f, 1f);
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll.viewport = viewport;
            scroll.content = LeftRect("Content", viewport, 0, 1);
            window.rewards = scroll;
            window.rail = Rail("Rail", scroll.content, "B01");
            window.railFill = Rail("Rail Fill", scroll.content, "B02");
            window.milestoneList = Rect("Milestones", scroll.content, 0, 0, 1, 1);
            window.milestonePrefab = milestone;
            window.previousButton = Arrow("Previous", parchment, .006f, .06f, true);
            window.nextButton = Arrow("Next", parchment, .94f, .996f, false);

            var action = Panel("Start Event", body, "E01", .157f, .838f, .843f, .921f, 1.25f);
            window.startButton = Button(action);
            window.startButton.transition = Selectable.Transition.SpriteSwap;
            window.startButton.spriteState = new SpriteState
            {
                highlightedSprite = Sprite("E01"), selectedSprite = Sprite("E01"),
                pressedSprite = Sprite("E02"), disabledSprite = Sprite("E03")
            };
            Picture("Swords", action.rectTransform, "D04", .068f, .173f, .193f, .800f);
            window.startText = Label("Action Label", action.rectTransform, .217f, .08f, .955f, .865f,
                50, new Color(.15f, .058f, .02f));
            window.startText.fontStyle = FontStyles.Bold;
            Picture("Footer Sparkle Left", body, "Sparkle", .191f, .924f, .222f, .954f);
            Picture("Footer Sparkle Right", body, "Sparkle", .778f, .924f, .809f, .954f);
            window.footer = Label("Footer Hint", body, .225f, .924f, .775f, .954f, 32, Color.white, true, true);
            window.footer.fontStyle = FontStyles.Italic;
            root.gameObject.SetActive(false);
            return window;
        }

        static SeasonMilestoneItem Milestone(SeasonRewardCard standard, SeasonRewardCard premium)
        {
            var root = LeftRect("Milestone", null, 0, 1);
            var item = root.gameObject.AddComponent<SeasonMilestoneItem>();
            item.standardCard = standard;
            item.premiumCard = premium;
            item.cards = Rect("Cards", root, 0, .035f, 1, .645f);
            var group = item.cards.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.childControlWidth = group.childControlHeight = true;
            group.childForceExpandWidth = group.childForceExpandHeight = true;
            item.connector = Picture("Connector", root, "B08", .467f, .592f, .533f, .816f);
            item.connector.color = new Color(.97f, .90f, .80f, .68f);
            item.marker = Picture("Marker", root, "B03", .33f, .742f, .67f, .851f);
            item.incomplete = Sprite("B03");
            item.completed = Sprite("B04");
            var threshold = Panel("Threshold Plate", root, "B06", .156f, .872f, .844f, .968f, 2);
            item.threshold = Label("Threshold", threshold.rectTransform, .06f, .03f, .94f, .95f, 32, Ink);
            return item;
        }

        static SeasonRewardCard Card(bool premium)
        {
            var root = Rect("Card", null, 0, 0, 1, 1);
            root.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var card = root.gameObject.AddComponent<SeasonRewardCard>();
            card.premium = premium;
            var plate = Graphic("Plate", root, premium ? 0 : .075f, premium ? -.012f : .18f,
                premium ? 1 : .925f, premium ? .995f : .91f, Sprite(premium ? "Core03" : "A01"));
            AddAspect(plate, AspectRatioFitter.AspectMode.FitInParent);
            card.icon = Picture("Reward Icon", plate.rectTransform, null, .06f, .06f, .94f, premium ? .735f : .62f);
            card.label = Label("Reward Label", plate.rectTransform, .04f, premium ? .736f : .625f,
                .96f, premium ? .966f : .94f, 33, Color.white, true);
            card.label.fontSizeMin = 17;
            card.label.lineSpacing = -5;
            card.label.fontSharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Art + "SeasonRewardLabelOutline.mat");
            card.label.extraPadding = true;
            card.label.textWrappingMode = TextWrappingModes.Normal;
            card.check = Picture("Received", plate.rectTransform, "B05", .66f, -.06f, .992f, .205f);
            return card;
        }

        static Image Rail(string name, RectTransform parent, string sprite)
        {
            var rail = Panel(name, parent, sprite, 0, .779f, 0, .818f, 3);
            rail.rectTransform.pivot = new Vector2(0, .5f);
            return rail;
        }

        static Button Arrow(string name, RectTransform parent, float left, float right, bool reverse)
        {
            var image = Picture(name, parent, "B07", left, .54f, right, .626f);
            if (reverse) image.rectTransform.localScale = new Vector3(-1, 1, 1);
            return Button(image);
        }

        static void Cover(string name, RectTransform parent, string sprite)
        {
            var image = Graphic(name, parent, 0, 0, 1, 1, Sprite(sprite));
            AddAspect(image, AspectRatioFitter.AspectMode.EnvelopeParent);
        }

        static void AddAspect(Image image, AspectRatioFitter.AspectMode mode)
        {
            var wrapper = image.rectTransform;
            var sprite = image.sprite;
            if (mode == AspectRatioFitter.AspectMode.FitInParent)
            {
                var holder = RectTransformClone(wrapper, image.name + " Bounds");
                wrapper.SetParent(holder, false);
            }
            image.gameObject.SetActive(false);
            var aspect = image.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = mode;
            aspect.aspectRatio = sprite.rect.width / sprite.rect.height;
            image.gameObject.SetActive(true);
        }

        static RectTransform RectTransformClone(RectTransform source, string name)
        {
            var target = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            target.SetParent(source.parent, false);
            target.SetSiblingIndex(source.GetSiblingIndex());
            target.anchorMin = source.anchorMin;
            target.anchorMax = source.anchorMax;
            target.offsetMin = source.offsetMin;
            target.offsetMax = source.offsetMax;
            return target;
        }

        static RectTransform Rect(string name, Transform parent, float left, float top, float right, float bottom)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            if (parent != null) rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(left, 1 - bottom);
            rect.anchorMax = new Vector2(right, 1 - top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        static RectTransform LeftRect(string name, Transform parent, float top, float bottom)
        {
            var rect = Rect(name, parent, 0, top, 0, bottom);
            rect.pivot = new Vector2(0, .5f);
            rect.anchoredPosition = Vector2.zero;
            return rect;
        }

        static TMP_Text Label(string name, Transform parent, float left, float top, float right, float bottom,
            float size, Color color, bool outline = false, bool condensed = false)
        {
            string family = condensed ? "RobotoCondensed-600" : "NunitoSans-800";
            var text = Rect(name, parent, left, top, right, bottom).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Fonts + family + ".asset");
            if (outline) text.fontSharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Fonts + family + "-Outline.mat");
            text.fontSize = text.fontSizeMax = size;
            text.fontSizeMin = size * .61f;
            text.enableAutoSizing = true;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Truncate;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        static Image Graphic(string name, Transform parent, float left, float top, float right, float bottom, Sprite sprite = null)
        {
            var image = Rect(name, parent, left, top, right, bottom).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        static Image Picture(string name, Transform parent, string sprite, float left, float top, float right, float bottom)
        {
            var image = Graphic(name, parent, left, top, right, bottom, sprite == null ? null : Sprite(sprite));
            image.preserveAspect = true;
            return image;
        }

        static Image Panel(string name, Transform parent, string sprite, float left, float top, float right, float bottom, float ppu)
        {
            var image = Graphic(name, parent, left, top, right, bottom, Sprite(sprite));
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = ppu;
            return image;
        }

        static Button Button(Image image)
        {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            return button;
        }

        static Sprite Sprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Art + name + ".png");

        static void ConfigureSprites()
        {
            AssetDatabase.Refresh();
            foreach (var path in System.Linq.Enumerable.Concat(Directory.GetFiles(Art, "*.png"),
                Directory.GetFiles("Assets/Project/Editor/SeasonEventArt", "*.png")))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
                string key = Path.GetFileNameWithoutExtension(path);
                Vector4 border = key switch
                {
                    "Core05" => new Vector4(34, 38, 34, 38),
                    "RoundedEventArtMask" => new Vector4(44, 44, 44, 44),
                    "C01" => new Vector4(55, 23, 55, 23),
                    "C02" => new Vector4(51, 31, 51, 31),
                    "C03" => new Vector4(39, 31, 39, 31),
                    "C04" => new Vector4(74, 71, 74, 71),
                    "C05" => new Vector4(76, 40, 76, 40),
                    "B01" or "B02" => new Vector4(17, 4, 17, 4),
                    "B06" => new Vector4(32, 9, 32, 9),
                    "E01" or "E02" or "E03" => new Vector4(58, 30, 58, 36),
                    _ => Vector4.zero
                };
                int max = key is "Core01" or "Core02" or "Core04" or "Core05" ? 2048 :
                    key.StartsWith("B") || key.StartsWith("D") || key is "RewardCrystals" or "Sparkle" or "StorySky" or "RoundedEventArtMask" or "ProgressFlake" or "DescriptionFlake" ? 256 : 1024;
                if (importer.textureType == TextureImporterType.Sprite && importer.spriteBorder == border &&
                    importer.maxTextureSize == max && !importer.mipmapEnabled &&
                    importer.textureCompression == TextureImporterCompression.Uncompressed) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100;
                importer.spriteBorder = border;
                importer.spritePivot = new Vector2(.5f, .5f);
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.mipmapEnabled = false;
                importer.isReadable = false;
                importer.sRGBTexture = true;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = max;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                foreach (string platform in new[] { "Android", "iPhone" })
                {
                    var mobile = importer.GetPlatformTextureSettings(platform);
                    mobile.overridden = true;
                    mobile.maxTextureSize = max;
                    mobile.format = key.StartsWith("Core") ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
                    importer.SetPlatformTextureSettings(mobile);
                }
                importer.SaveAndReimport();
            }
        }
    }
}
