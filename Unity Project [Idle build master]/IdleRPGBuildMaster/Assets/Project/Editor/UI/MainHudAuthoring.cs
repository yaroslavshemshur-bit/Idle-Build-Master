using System.IO;
using System.Linq;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.U2D;

namespace IBM.Editor.UI
{
    public static class MainHudAuthoring
    {
        const string Art = "Assets/Project/Art/UI/MainHud";
        const string Prefabs = "Assets/Project/Prefabs/UI/HeroScreen/";
        const string SidePrefab = Prefabs + "MainHudSideButton.prefab";
        const string Atlas = "Assets/Project/Art/UI/Atlases/MainHud.spriteatlas";
        const string RootPrefab = Prefabs + "UiRoot.prefab";
        const string WinterTheme = "Assets/Project/Art/UI/SeasonEvent/Christmas/ChristmasEventPresentation.asset";
        const string OutlineMaterial = Art + "/MainHudTitleOutline.mat";
        static readonly Color Ink = new(.09f, .11f, .22f);

        [MenuItem("IBM/Main HUD/Apply v1.1")]
        public static void Apply()
        {
            AssetDatabase.Refresh();
            foreach (var path in Directory.GetFiles(Art, "HUD*.png"))
                Import(path.Replace('\\', '/'));
            var theme = AssetDatabase.LoadAssetAtPath<SeasonEventPresentation>(WinterTheme);
            if (!theme) throw new System.InvalidOperationException("The seasonal presentation asset is unavailable: " + WinterTheme);
            theme.hudEntryIcon = Sprite(9);
            EditorUtility.SetDirty(theme);

            ApplyLayout();
            EnsureAtlas();
            AssetDatabase.SaveAssets();
        }

        public static void ApplyLayout()
        {
            var root = PrefabUtility.LoadPrefabContents(RootPrefab);
            try
            {
                var view = root.GetComponentInChildren<HeroScreenView>(true);
                Configure(view);
                PrefabUtility.SaveAsPrefabAsset(root, RootPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
        }

        static void EnsureAtlas()
        {
            if (AssetDatabase.LoadAssetAtPath<SpriteAtlas>(Atlas)) return;
            var atlas = new SpriteAtlas();
            atlas.SetIncludeInBuild(true);
            atlas.SetPackingSettings(new SpriteAtlasPackingSettings
            {
                padding = 4,
                enableRotation = false,
                enableTightPacking = false
            });
            atlas.SetTextureSettings(new SpriteAtlasTextureSettings
            {
                filterMode = FilterMode.Bilinear,
                sRGB = true
            });
            atlas.SetPlatformSettings(new TextureImporterPlatformSettings
            {
                name = "DefaultTexturePlatform",
                maxTextureSize = 2048,
                format = TextureImporterFormat.RGBA32,
                textureCompression = TextureImporterCompression.Uncompressed
            });
            atlas.Add(new[] { AssetDatabase.LoadAssetAtPath<Object>(Art) });
            AssetDatabase.CreateAsset(atlas, Atlas);
        }

        static void Import(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            int id = int.Parse(Path.GetFileName(path).Substring(3, 2));
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.isReadable = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = id switch { 1 or 9 or 10 => 256, 12 => 1024, 11 or 13 or 14 or 15 => 64, _ => 128 };
            importer.spriteBorder = id switch
            {
                1 => new Vector4(103, 97, 103, 83),
                10 => new Vector4(115, 104, 115, 106),
                12 => new Vector4(137, 118, 137, 116),
                _ => Vector4.zero
            };
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteGenerateFallbackPhysicsShape = false;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        static Sprite Sprite(int id)
        {
            var path = Directory.GetFiles(Art, $"HUD{id:00}_*.png").Single().Replace('\\', '/');
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        internal static void Configure(HeroScreenView view)
        {
            var layout = view.GetComponent<UnifiedCombatHeaderLayout>();
            var reward = view.GetComponent<HeaderRewardView>();
            var header = view.combatHeader;
            if (layout == null || reward == null || header == null)
                throw new System.InvalidOperationException("The unified header must be authored first.");

            ConfigureStage(view);
            SkinButton(view.settingsButton, 2);
            SkinButton(header.collections, 3, header.collectionsBadge.transform);
            if (reward.icon.transform.parent == reward.button.transform)
                SkinButton(reward.button, 0, reward.icon.transform, reward.label.transform, reward.completionIcon.transform);
            reward.activityIcon = Sprite(6);
            reward.icon.sprite = reward.activityIcon;
            reward.icon.rectTransform.localScale = Vector3.one;
            Bounds(reward.icon.rectTransform, .18f, .39f, .82f, .93f);
            Bounds(reward.label.rectTransform, .05f, .07f, .95f, .41f);
            Text(reward.label, 16, 42, Ink);
            reward.label.text = "15:00";

            var side = CreateSidePrefab();
            layout.wardrobe = Side(layout.wardrobe, "Wardrobe", view.transform, side, 4);
            layout.pets = Side(layout.pets, "Pets", view.transform, side, 5);
            // The visible pets slot has no gameplay route.
            var pets = layout.pets.GetComponent<Button>();
            pets.transition = Selectable.Transition.None;
            pets.interactable = false;
            pets.image.raycastTarget = false;
            layout.chest = Side(layout.chest, "CrystalStoreButton", view.transform, side, 7);
            layout.season = ConfigureSeason(view, layout.season);
            layout.Apply();
        }

        static void ConfigureStage(HeroScreenView view)
        {
            var header = view.combatHeader;
            var button = view.locationButton;
            var hit = button.image;
            hit.sprite = null;
            hit.overrideSprite = null;
            hit.type = Image.Type.Simple;
            hit.color = Color.clear;
            if (hit is UiRoundedPanel rounded)
            {
                rounded.palette = UiPanelPalette.Custom;
                rounded.paletteSprites = null;
            }
            button.transition = Selectable.Transition.None;
            view.location.gameObject.SetActive(true);
            view.location.transform.SetParent(button.transform, false);
            Bounds(view.location.rectTransform, .08f, .48f, .92f, .90f);
            Text(view.location, 31, 63, Color.white);
            view.location.fontStyle |= FontStyles.Bold;
            view.location.fontSharedMaterial = Outline(view.location.font);
            RemoveBinding(view.location);

            var progress = header.stageProgress;
            if (!progress)
            {
                progress = Node("StageProgressPanel", button.transform).gameObject.AddComponent<StageProgressView>();
                progress.panel = progress.gameObject.AddComponent<Image>();
                progress.connectorsRoot = Node("Connectors", progress.transform);
                progress.markersRoot = Node("Markers", progress.transform);
                progress.markerTemplate = AddImage("MarkerTemplate", progress.transform, null, true);
                progress.connectorTemplate = AddImage("ConnectorTemplate", progress.transform, null, false);
                progress.markerTemplate.gameObject.SetActive(false);
                progress.connectorTemplate.gameObject.SetActive(false);
                header.stageProgress = progress;
            }
            progress.standard = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Project/Art/UI/CombatR17Unified/location_01_plaque.png");
            progress.inactive = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Project/Art/UI/CombatR17Unified/pip_pending.png");
            progress.completed = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Project/Art/UI/CombatR17Unified/pip_complete.png");
            progress.boss = Sprite(15);
            progress.inactiveConnector = Sprite(16);
            progress.completedConnector = Sprite(17);
            progress.panel.sprite = progress.standard;
            progress.panel.type = Image.Type.Simple;
            progress.panel.pixelsPerUnitMultiplier = 1f;
            progress.panel.raycastTarget = false;
            progress.transform.SetAsFirstSibling();
            Bounds((RectTransform)progress.transform, 0, 0, 1, 1);
            Bounds(progress.markersRoot, .12f, .08f, .88f, .27f);
            Bounds(progress.connectorsRoot, .12f, .08f, .88f, .27f);
            view.stage.transform.SetParent(progress.transform, false);
            view.stage.gameObject.SetActive(true);
            Bounds(view.stage.rectTransform, .10f, .27f, .90f, .53f);
            Text(view.stage, 24, 44, Color.white);
            view.stage.fontStyle |= FontStyles.Bold;
            view.stage.fontSharedMaterial = Outline(view.location.font);
            RemoveBinding(view.stage);
            view.battles.transform.SetParent(progress.transform, false);
            Bounds(view.battles.rectTransform, .56f, .08f, .88f, .27f);
            Text(view.battles, 22, 28, Color.white);
            RemoveBinding(view.battles);
            view.battles.gameObject.SetActive(false);
            header.dotsRoot.gameObject.SetActive(false);
        }

        static RectTransform ConfigureSeason(HeroScreenView view, RectTransform existing)
        {
            if (existing)
            {
                var shortcutView = existing.GetComponent<SeasonHudButton>();
                ConfigureEventTitle(shortcutView.title, view.location.font);
                shortcutView.countdown.transform.parent.GetComponent<Image>().pixelsPerUnitMultiplier = 3.8f;
                var countdown = shortcutView.countdown;
                countdown.textWrappingMode = TextWrappingModes.Normal;
                Bounds(countdown.rectTransform, .32f, .08f, .94f, .92f);
                return existing;
            }
            var root = Node("EventShortcut", view.transform);
            var hit = root.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var shortcut = root.gameObject.AddComponent<SeasonHudButton>();
            shortcut.button = root.gameObject.AddComponent<Button>();
            shortcut.emblem = AddImage("Emblem", root, Sprite(9), true);
            Bounds(shortcut.emblem.rectTransform, 0, .20f, 1, 1);
            shortcut.button.targetGraphic = shortcut.emblem;
            shortcut.button.navigation = new Navigation { mode = Navigation.Mode.None };
            SetColors(shortcut.button);

            shortcut.title = Label("EventTitle", root, view.location, 12, 34, new Color(1f, .96f, .8f));
            ConfigureEventTitle(shortcut.title, view.location.font);

            var timer = AddImage("EventCountdown", root, Sprite(10), false);
            timer.type = Image.Type.Sliced;
            timer.pixelsPerUnitMultiplier = 3.8f;
            Bounds(timer.rectTransform, .045f, 0, .955f, .247f);
            var clock = AddImage("Clock", timer.transform, Sprite(11), true);
            Bounds(clock.rectTransform, .10f, .19f, .32f, .82f);
            shortcut.countdown = Label("Time", timer.transform, view.stage, 15, 36, Color.white);
            shortcut.countdown.textWrappingMode = TextWrappingModes.Normal;
            Bounds(shortcut.countdown.rectTransform, .32f, .08f, .94f, .92f);
            root.gameObject.SetActive(false);
            return root;
        }

        static void ConfigureEventTitle(TMP_Text title, TMP_FontAsset font)
        {
            title.fontSharedMaterial = Outline(font);
            title.fontSizeMin = 17;
            title.fontSizeMax = 41;
            title.fontStyle |= FontStyles.Bold;
            title.color = new Color(1f, .96f, .84f);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            Bounds(title.rectTransform, .08f, .25f, .92f, .53f);
        }

        static GameObject CreateSidePrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(SidePrefab);
            if (existing)
            {
                var face = existing.GetComponent<Image>();
                if (!Mathf.Approximately(face.pixelsPerUnitMultiplier, 2.55f))
                {
                    face.pixelsPerUnitMultiplier = 2.55f;
                    EditorUtility.SetDirty(face);
                }
                return existing;
            }
            var root = Node("MainHudSideButton", null);
            root.gameObject.AddComponent<Image>();
            var button = root.gameObject.AddComponent<Button>();
            SkinButton(button, 2);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, SidePrefab);
            Object.DestroyImmediate(root.gameObject);
            return prefab;
        }

        static RectTransform Side(RectTransform current, string name, Transform parent, GameObject prefab, int id)
        {
            var root = current ? current : (RectTransform)((GameObject)PrefabUtility.InstantiatePrefab(prefab, parent)).transform;
            root.name = name;
            SkinButton(root.GetComponent<Button>(), id);
            return root;
        }

        static void SkinButton(Button button, int id, params Transform[] keep)
        {
            var background = button.GetComponent<Image>();
            var sprite = Sprite(1);
            background.sprite = sprite;
            background.overrideSprite = sprite;
            background.color = Color.white;
            background.type = Image.Type.Sliced;
            background.preserveAspect = false;
            background.pixelsPerUnitMultiplier = 2.55f;
            if (background is UiRoundedPanel rounded)
            {
                rounded.palette = UiPanelPalette.Custom;
                rounded.paletteSprites = new[] { sprite };
            }
            button.targetGraphic = background;
            SetColors(button);
            foreach (Transform child in button.transform)
                if (child.name != "MainHudIcon" && !keep.Contains(child)) child.gameObject.SetActive(false);
            if (id == 0) return;
            var icon = button.transform.Find("MainHudIcon")?.GetComponent<Image>() ??
                AddImage("MainHudIcon", button.transform, null, true);
            icon.sprite = Sprite(id);
            Bounds(icon.rectTransform, .16f, .15f, .84f, .85f);
        }

        static void SetColors(Button button)
        {
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.82f, .78f, .72f);
            colors.disabledColor = new Color(.65f, .65f, .65f);
            button.colors = colors;
        }

        static Material Outline(TMP_FontAsset font)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(OutlineMaterial);
            bool create = !material;
            if (create) material = new Material(font.material);
            material.EnableKeyword(ShaderUtilities.Keyword_Outline);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, .15f);
            material.SetFloat(ShaderUtilities.ID_FaceDilate, .04f);
            material.SetColor(ShaderUtilities.ID_OutlineColor, Ink);
            if (create) AssetDatabase.CreateAsset(material, OutlineMaterial);
            else EditorUtility.SetDirty(material);
            return material;
        }

        static void RemoveBinding(TMP_Text text)
        {
            var old = text.GetComponent<UiCatalogLabel>();
            if (old) Object.DestroyImmediate(old);
        }

        static TMP_Text Label(string name, Transform parent, TMP_Text source, int min, int max, Color color)
        {
            var label = Node(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = source.font;
            Text(label, min, max, color);
            return label;
        }

        static void Text(TMP_Text label, int min, int max, Color color)
        {
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = min;
            label.fontSizeMax = max;
            label.fontSize = max;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.color = color;
            label.raycastTarget = false;
        }

        static Image AddImage(string name, Transform parent, Sprite sprite, bool preserve)
        {
            var image = Node(name, parent).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            image.preserveAspect = preserve;
            return image;
        }

        static RectTransform Node(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            if (parent) rect.SetParent(parent, false);
            return rect;
        }

        static void Bounds(RectTransform rect, float x0, float y0, float x1, float y1) =>
            LowerWindowLayout.Bounds(rect, x0, y0, x1, y1);
    }
}
