using System;
using System.IO;
using System.Linq;
using IBM.Domain;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Editor.UI
{
    public static class PetsWindowBuilder
    {
        private const string Project = "Assets/Project/";
        private const string Resources = Project + "Resources/";
        private const string Pets = Resources + "PetsUI/";
        private const string Art = Project + "Art/UI/";
        private const string Wardrobe = Art + "SkinsUI/";
        private static readonly Color Ink = new(.15f, .095f, .16f);

        [MenuItem("IBM/UI/Pets/Build Window Prefab")]
        public static void Build()
        {
            ConfigureSprites();
            var shared = AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>(
                Project + "Content/Authoring/Presentation/HeroScreenCatalog.asset");
            var root = Node("PetsWindow", null);
            try
            {
                var view = root.gameObject.AddComponent<PetsWindow>();
                view.shared = shared;
                var blocker = Graphic("HUD input blocker", root, null);
                blocker.color = Color.clear;
                blocker.raycastTarget = true;
                view.inputBlocker = blocker.rectTransform;
                var shade = Graphic("Battle shade", root, null);
                shade.color = new Color(.04f, .055f, .085f, .30f);
                view.shade = shade.rectTransform;
                var surface = Sliced("Window", root, Sprite(Resources + "InfoPopup/panel_cream.png"));
                surface.raycastTarget = true;
                view.panel = surface.rectTransform;

                var blue = Sprite(Wardrobe + "WardrobeHeader.png");
                var inset = Sprite(Resources + "InfoPopup/parameters_panel.png");
                var neutral = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
                BuildHeader(view, blue);
                BuildProgress(view, inset);
                BuildBonuses(view, inset);
                BuildMeadow(view, inset);
                BuildCollection(view, blue, inset);
                BuildNests(view, inset, blue, neutral);
                BuildNestDialog(view, surface.sprite, blue);

                view.portraitFallback = Sprite(Pets + "Species/wolf_pup/WolfPup_Portrait.png");
                view.worldFallback = Sprite(Pets + "Species/wolf_pup/WolfPup_Sprite.png");
                view.lockIcon = Sprite(Wardrobe + "WardrobeBadgeLock.png");
                view.clockIcon = Sprite(Art + "R21_Shop/icon_clock.png");
                view.checkIcon = Sprite(Wardrobe + "WardrobeBadgeCheck.png");
                view.petBonusIcon = Sprite(Art + "MainHud/HUD05_Pets.png");
                view.equipmentDropIcon = Sprite(Art + "EquipmentIcons/item_procedural_chest.png");
                view.equipmentRarityIcon = Sprite(Pets + "RarityFilters/Filter_Rare.png");
                view.rarityTiles = Enumerable.Range(1, 6)
                    .Select(i => Sprite(Pets + "CollectionTiles/Rounded/PetTile_" + (PetRarity)i + ".png")).ToArray();
                view.eggSprites = Enumerable.Range(1, 5)
                    .Select(i => Sprite(Pets + "Eggs/Egg_" + (PetRarity)i + ".png")).ToArray();
                CheckLayouts(root, view);
                root.gameObject.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(root.gameObject, Pets + "PetsWindow.prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(root.gameObject); }
        }

        private static void ConfigureSprites()
        {
            foreach (var file in Directory.GetFiles(Pets, "*.png", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) throw new InvalidOperationException("Sprite not imported: " + path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.sRGBTexture = true;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = !path.EndsWith("NurseryMeadow.png", StringComparison.Ordinal);
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                bool standing = path.Contains("/Eggs/") || path.EndsWith("Nest.png", StringComparison.Ordinal) ||
                    path.EndsWith("Pedestal.png", StringComparison.Ordinal) || path.EndsWith("_Sprite.png", StringComparison.Ordinal);
                settings.spriteAlignment = (int)(standing ? SpriteAlignment.BottomCenter : SpriteAlignment.Center);
                importer.SetTextureSettings(settings);
                importer.spritePixelsPerUnit = 100;
                bool tile = path.Contains("/CollectionTiles/");
                bool roundedTile = path.Contains("/CollectionTiles/Rounded/");
                importer.spriteBorder = tile ? Vector4.one * (roundedTile ? 54 : 74) : Vector4.zero;
                importer.maxTextureSize = path.EndsWith("NurseryMeadow.png", StringComparison.Ordinal) ? 4096 :
                    path.EndsWith("Pedestal.png", StringComparison.Ordinal) ? 2048 :
                    path.Contains("/RarityFilters/") || path.EndsWith("Icon_PetExchange.png", StringComparison.Ordinal) ? 256 :
                    path.EndsWith("Icon_UpgradeAvailable.png", StringComparison.Ordinal) ? 128 :
                    tile || path.EndsWith("_Portrait.png", StringComparison.Ordinal) ? 512 : 1024;
                importer.SaveAndReimport();
            }
        }

        private static void CheckLayouts(RectTransform root, PetsWindow view)
        {
            var shell = Node("Layout check", null);
            try
            {
                root.SetParent(shell, false);
                Bounds(root, 0, 0, 1, 1);
                foreach (var size in new[] { new Vector2(1080, 1920), new Vector2(1206, 2622) })
                {
                    float aspect = size.y / size.x;
                    shell.sizeDelta = size;
                    Bounds(view.panel, .022f, .097f, .978f, aspect >= 1.99f ? .865f : .875f);
                    view.Fit(aspect);
                    float inventoryBottom = -view.inventory.anchoredPosition.y + view.inventory.rect.height;
                    if (view.inventory.rect.height <= 0 || inventoryBottom >= -view.incubators.anchoredPosition.y ||
                        view.filters.anchoredPosition.y - view.filters.rect.height <= view.inventory.anchoredPosition.y)
                        throw new InvalidOperationException("Pets sections overlap at " + size);
                    Debug.Log($"[Pets UI] {size.x:0}×{size.y:0}: five columns, {(aspect >= 1.99f ? 3 : 2)} visible rows, incubators below the inventory.");
                }
            }
            finally
            {
                root.SetParent(null, false);
                Bounds(root, 0, 0, 1, 1);
                UnityEngine.Object.DestroyImmediate(shell.gameObject);
            }
        }

        private static void BuildHeader(PetsWindow view, Sprite blue)
        {
            var header = Sliced("Blue title", view.panel, blue);
            view.header = header.rectTransform;
            Picture("HUD cat", view.header, Sprite(Art + "MainHud/HUD05_Pets.png"), .062f, .17f, .23f, .83f);
            view.title = Label("Title", view.header, view.shared, .28f, .06f, .97f, .94f, 64, Color.white, TextAlignmentOptions.MidlineLeft);
            view.close = Button(Graphic("Close", view.panel, Sprite(Art + "Settings/Owner/settings_close_red_base.png")));
            Picture("Cross", (RectTransform)view.close.transform, Sprite(Art + "Settings/Owner/settings_close_cross.png"), .20f, .19f, .80f, .82f);
        }

        private static void BuildProgress(PetsWindow view, Sprite inset)
        {
            view.progress = Sliced("Nursery level", view.panel, inset).rectTransform;
            view.level = Label("Level", view.progress, view.shared, .028f, .57f, .88f, .94f, 47, Ink, TextAlignmentOptions.MidlineLeft);
            var track = Sliced("Progress track", view.progress, Sprite(Art + "HeroScreen/Owner/Combat_Bar_Back.png"));
            Bounds(track.rectTransform, .031f, .14f, .864f, .51f);
            track.pixelsPerUnitMultiplier = .54f;
            view.progressFill = Sliced("Progress fill", track.rectTransform, Sprite(Art + "HeroScreen/Owner/Combat_HP_Fill.png"));
            view.progressFill.pixelsPerUnitMultiplier = .48f;
            Bounds(view.progressFill.rectTransform, .003f, .045f, .997f, .955f);
            view.progressText = Label("Progress value", track.rectTransform, view.shared, 0, .01f, 1, .99f, 38, Color.white);
            var info = Picture("Nursery information", view.progress, Sprite(Resources + "InfoPopup/icon_info.png"), .914f, .41f, .974f, .88f);
            view.information = Button(info);
            view.information.interactable = false;
        }

        private static void BuildBonuses(PetsWindow view, Sprite inset)
        {
            view.bonuses = Node("Nursery bonuses", view.panel);
            view.bonusTitle = Label("Bonuses title", view.bonuses, view.shared, .007f, .69f, .98f, 1, 43, Ink, TextAlignmentOptions.MidlineLeft);
            var viewport = Node("Bonus viewport", view.bonuses);
            Bounds(viewport, 0, 0, 1, .65f);
            var scroll = Scroll(viewport, true, out var content);
            view.bonusScroll = scroll;
            view.bonusContent = content;
            content.anchorMin = Vector2.zero;
            content.anchorMax = Vector2.up;
            content.pivot = new Vector2(0, .5f);
            var horizontal = content.gameObject.AddComponent<HorizontalLayoutGroup>();
            horizontal.spacing = 12;
            horizontal.childAlignment = TextAnchor.MiddleLeft;
            horizontal.childControlWidth = true;
            horizontal.childControlHeight = true;
            horizontal.childForceExpandWidth = false;
            horizontal.childForceExpandHeight = true;
            content.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var template = Sliced("Bonus template", view.panel, inset).rectTransform;
            template.gameObject.AddComponent<LayoutElement>();
            Picture("Icon", template, null, .052f, .17f, .25f, .83f);
            var text = Label("Value", template, view.shared, .30f, .08f, .95f, .92f, 34, Ink, TextAlignmentOptions.MidlineLeft);
            text.enableAutoSizing = false;
            text.fontSize = 31;
            template.gameObject.SetActive(false);
            view.bonusTemplate = template.gameObject;
        }

        private static void BuildMeadow(PetsWindow view, Sprite inset)
        {
            var frame = Sliced("Meadow mask", view.panel, inset);
            view.meadow = frame.rectTransform;
            var mask = frame.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            var background = Graphic("Meadow artwork", view.meadow, Sprite(Pets + "Nursery/NurseryMeadow.png"));
            background.rectTransform.pivot = new Vector2(.5f, .48f);
            var aspect = background.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            aspect.aspectRatio = background.sprite.rect.width / background.sprite.rect.height;
            view.activePets = new Image[2];
            view.pedestals = new Image[2];
            view.slotLocks = new Image[2];
            var pedestal = Sprite(Pets + "Nursery/NurseryPedestal.png");
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? .35f : .65f;
                view.pedestals[i] = Picture("Pedestal " + (i + 1), view.meadow, pedestal, x - .128f, .067f, x + .128f, .41f);
                view.pedestals[i].rectTransform.pivot = new Vector2(.5f, 0);
                Bounds(view.pedestals[i].rectTransform, x - .128f, .067f, x + .128f, .41f);
                view.activePets[i] = Picture("Active pet " + (i + 1), view.meadow, null, x - .088f, .30f, x + .088f, .82f);
                view.activePets[i].rectTransform.pivot = new Vector2(.5f, 0);
                Bounds(view.activePets[i].rectTransform, x - .088f, .30f, x + .088f, .82f);
                view.slotLocks[i] = Picture("Locked slot", view.meadow, Sprite(Wardrobe + "WardrobeBadgeLock.png"), x - .035f, .24f, x + .035f, .53f);
            }
            view.lawnPets = new Image[8];
            var anchor = new[]
            {
                new Vector2(.10f,.12f), new Vector2(.89f,.12f), new Vector2(.192f,.09f), new Vector2(.80f,.09f),
                new Vector2(.06f,.32f), new Vector2(.94f,.32f), new Vector2(.176f,.36f), new Vector2(.824f,.36f)
            };
            for (int i = 0; i < anchor.Length; i++)
            {
                var position = anchor[i];
                float radius = i < 4 ? .036f : .026f;
                float height = i < 4 ? .25f : .185f;
                view.lawnPets[i] = Picture("Lawn pet " + (i + 1), view.meadow, null, position.x - radius, position.y,
                    position.x + radius, position.y + height);
                view.lawnPets[i].rectTransform.pivot = new Vector2(.5f, 0);
                Bounds(view.lawnPets[i].rectTransform, position.x - radius, position.y, position.x + radius, position.y + height);
            }
            var lockTarget = Graphic("Locked pedestal input", view.meadow, null);
            lockTarget.color = Color.clear;
            Bounds(lockTarget.rectTransform, .529f, .06f, .771f, .65f);
            view.lockedSlot = Button(lockTarget);
            var tip = Sliced("Second pedestal requirement", view.meadow, inset);
            Bounds(tip.rectTransform, .39f, .65f, .94f, .97f);
            view.lockedSlotTip = tip.gameObject;
            view.lockedSlotLabel = Label("Second pedestal condition", tip.rectTransform, view.shared,
                .055f, .08f, .945f, .92f, 37, Ink);
            tip.gameObject.SetActive(false);
        }

        private static void BuildCollection(PetsWindow view, Sprite blue, Sprite inset)
        {
            view.collectionHeader = Node("Collection row", view.panel);
            var titleBar = Sliced("Collection heading", view.collectionHeader, blue);
            Bounds(titleBar.rectTransform, 0, 0, .742f, 1);
            view.collectionTitle = Label("Collection", titleBar.rectTransform, view.shared, .033f, .06f, .77f, .94f, 46, Color.white, TextAlignmentOptions.MidlineLeft);
            view.count = Label("Owned count", titleBar.rectTransform, view.shared, .79f, .06f, .975f, .94f, 49, Color.white, TextAlignmentOptions.MidlineRight);
            var button = Sliced("Exchange", view.collectionHeader, blue);
            Bounds(button.rectTransform, .768f, 0, 1, 1);
            view.exchange = Button(button);
            view.exchange.interactable = false;
            view.exchangeIcon = Picture("Exchange arrows", button.rectTransform, Sprite(Pets + "Icons/Icon_PetExchange.png"), .074f, .14f, .32f, .86f);
            view.exchangeDisabled = inset;
            view.exchangeEnabled = blue;
            view.exchangeText = Label("Exchange label", button.rectTransform, view.shared, .34f, .075f, .95f, .925f, 40, Color.white);

            view.filters = Node("Rarity filters", view.panel);
            view.filterButtons = new Button[7];
            view.selectedFilter = blue;
            view.idleFilter = inset;
            for (int i = 0; i < view.filterButtons.Length; i++)
            {
                string name = i == 0 ? "All" : ((PetRarity)i).ToString();
                var buttonFace = Sliced("Filter " + name, view.filters, i == 0 ? blue : inset);
                Bounds(buttonFace.rectTransform, i / 7f, 0, (i + 1) / 7f - .008f, 1);
                view.filterButtons[i] = Button(buttonFace);
                Picture("Rarity icon", buttonFace.rectTransform, Sprite(Pets + "RarityFilters/Filter_" + name + ".png"),
                    .19f, .17f, .81f, .83f);
            }

            view.inventory = Node("Inventory", view.panel);
            var gridViewport = Node("Visible tiles", view.inventory);
            Bounds(gridViewport, 0, 0, .974f, 1);
            view.inventoryScroll = Scroll(gridViewport, false, out var grid);
            view.gridContent = grid;
            grid.anchorMin = new Vector2(0, 1);
            grid.anchorMax = Vector2.one;
            grid.pivot = new Vector2(.5f, 1);
            var scrollbarHit = Graphic("Scrollbar hit area", view.inventory, null);
            Bounds(scrollbarHit.rectTransform, .974f, 0, 1, 1);
            scrollbarHit.color = Color.clear;
            scrollbarHit.raycastTarget = true;
            var scrollGraphic = Sprite(Art + "HeroScreen/RoundedButton.png");
            var track = Sliced("Scrollbar track", scrollbarHit.rectTransform, scrollGraphic);
            Bounds(track.rectTransform, .21f, 0, .81f, 1);
            track.pixelsPerUnitMultiplier = 2.8f;
            track.color = new Color(.86f, .75f, .67f, .56f);
            var knob = Sliced("Thumb", track.rectTransform, scrollGraphic);
            knob.pixelsPerUnitMultiplier = 2.8f;
            knob.color = new Color(.70f, .53f, .43f);
            var scrollbar = scrollbarHit.gameObject.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = knob.rectTransform;
            scrollbar.targetGraphic = knob;
            scrollbar.transition = Selectable.Transition.None;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
            view.inventoryScroll.verticalScrollbar = scrollbar;
            view.inventoryScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            view.empty = Label("Empty collection", view.inventory, view.shared, .05f, .18f, .94f, .82f, 45, Ink);
            var tile = Sliced("Tile template", view.panel, null);
            tile.pixelsPerUnitMultiplier = 2.8f;
            Picture("Portrait", tile.rectTransform, null, .047f, .055f, .953f, .947f);
            Picture("Equipped", tile.rectTransform, Sprite(Wardrobe + "WardrobeBadgeCheck.png"), .74f, .73f, .96f, .96f);
            tile.gameObject.SetActive(false);
            view.tileTemplate = tile.gameObject;
        }

        private static void BuildNests(PetsWindow view, Sprite inset, Sprite blue, Sprite neutral)
        {
            view.incubators = Node("Incubators", view.panel);
            view.busyStatus = blue;
            view.readyStatus = Sprite(Art + "EquipmentSwap/Owner/swap_button_equip.png");
            view.lightningIcon = Sprite(Pets + "Icons/Icon_IncubationLightning.png");
            view.emptyPip = neutral;
            view.filledPip = Sprite(Art + "MainHud/HUD14_Battle_Marker_Completed.png");
            view.nests = new PetsWindow.NestView[3];
            var nestSprite = Sprite(Pets + "Nursery/IncubatorNest.png");
            var hint = Sprite(Pets + "Icons/Icon_UpgradeAvailable.png");
            static float GrowArt(float anchor) => .5f + (anchor - .5f) * 1.1f;
            const float gap = .018f;
            const float width = (1 - 2 * gap) / 3;
            for (int i = 0; i < view.nests.Length; i++)
            {
                var row = view.nests[i] = new PetsWindow.NestView();
                var card = Sliced("Nest " + (i + 1), view.incubators, inset);
                row.card = Button(card);
                var nestRoot = card.rectTransform;
                float left = i * (width + gap);
                Bounds(nestRoot, left, 0, left + width, 1);
                row.art = Node("Nest artwork", nestRoot);
                Bounds(row.art, .22f, .49f, .78f, .895f);
                Picture("Nest base", row.art, nestSprite, GrowArt(0), GrowArt(0), GrowArt(1), GrowArt(1));
                row.egg = Picture("Egg", row.art, null, GrowArt(.27f), GrowArt(.30f), GrowArt(.73f), GrowArt(1.065f));
                var clip = Node("Near rim clip", row.art);
                Bounds(clip, GrowArt(0), GrowArt(0), GrowArt(1), GrowArt(.445f));
                clip.gameObject.AddComponent<RectMask2D>();
                Picture("Nest foreground", clip, nestSprite, 0, 0, 1, 1 / .445f);
                var plus = Label("Plus", row.art, view.shared, .29f, .30f, .71f, .88f, 50, Color.white);
                plus.text = "+";
                row.plus = plus.gameObject;
                row.mark = Picture("Lock", row.art, null, .33f, .20f, .67f, .83f);
                row.pips = new Image[5];
                for (int p = 0; p < row.pips.Length; p++)
                {
                    float pipLeft = .265f + .09f * p;
                    row.pips[p] = Picture("Level " + (p + 1), nestRoot, neutral, pipLeft, .39f, pipLeft + .075f, .46f);
                }
                var action = Sliced("Primary action", nestRoot, blue);
                Bounds(action.rectTransform, .075f, .075f, .925f, .33f);
                row.statusBackground = action;
                row.action = Button(action);
                row.statusIcon = Picture("Action icon", action.rectTransform, null, .055f, .13f, .21f, .87f);
                row.status = Label("Action label", action.rectTransform, view.shared, .215f, .01f, .96f, .99f, 40, Ink);
                row.status.fontSizeMin = 20;
                row.upgrade = Button(Picture("Upgrade badge", nestRoot, hint, .80f, .77f, .966f, .97f));
            }
        }

        private static void BuildNestDialog(PetsWindow view, Sprite surface, Sprite blue)
        {
            var overlay = Graphic("Incubator dialog overlay", (RectTransform)view.transform, null);
            overlay.color = new Color(0, 0, 0, .48f);
            overlay.raycastTarget = true;
            view.nestDialog = overlay.gameObject;
            var card = Sliced("Incubator dialog", overlay.rectTransform, surface);
            Bounds(card.rectTransform, .11f, .35f, .89f, .66f);
            card.raycastTarget = true;
            view.nestDialogTitle = Label("Title", card.rectTransform, view.shared, .06f, .73f, .82f, .95f, 52, Ink);
            view.nestDialogMessage = Label("Message", card.rectTransform, view.shared, .05f, .48f, .95f, .72f, 42, Ink);
            view.nestDialogClose = Button(Picture("Close dialog", card.rectTransform,
                Sprite(Art + "Settings/Owner/settings_close_red_base.png"), .85f, .76f, .96f, .95f));
            Picture("Cross", (RectTransform)view.nestDialogClose.transform,
                Sprite(Art + "Settings/Owner/settings_close_cross.png"), .20f, .19f, .80f, .82f);
            view.nestDialogChoices = new Button[5];
            view.nestDialogLabels = new TMP_Text[5];
            view.nestDialogIcons = new Image[5];
            for (int i = 0; i < view.nestDialogChoices.Length; i++)
            {
                var button = Sliced("Choice " + (i + 1), card.rectTransform, blue);
                button.pixelsPerUnitMultiplier = 2.4f;
                float left = .065f + i * .176f;
                Bounds(button.rectTransform, left, .11f, left + .166f, .46f);
                view.nestDialogChoices[i] = Button(button);
                view.nestDialogChoices[i].transition = Selectable.Transition.ColorTint;
                view.nestDialogIcons[i] = Picture("Icon", button.rectTransform, null, .11f, .45f, .89f, .92f);
                view.nestDialogLabels[i] = Label("Caption", button.rectTransform, view.shared, .05f, .08f, .95f, .43f, 39, Color.white);
            }
            overlay.gameObject.SetActive(false);
        }


        private static ScrollRect Scroll(RectTransform viewport, bool horizontal, out RectTransform content)
        {
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            var hit = Graphic("Scroll hit area", viewport, null);
            hit.color = Color.clear;
            hit.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Node("Content", viewport);
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = horizontal;
            scroll.vertical = !horizontal;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 50;
            return scroll;
        }

        private static RectTransform Node(string name, RectTransform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            Bounds(rect, 0, 0, 1, 1);
            return rect;
        }

        private static Image Graphic(string name, RectTransform parent, Sprite sprite)
        {
            var image = Node(name, parent).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        private static Image Sliced(string name, RectTransform parent, Sprite sprite)
        {
            var image = Graphic(name, parent, sprite);
            image.type = Image.Type.Sliced;
            return image;
        }

        private static Image Picture(string name, RectTransform parent, Sprite sprite, float x, float y, float right, float top)
        {
            var image = Graphic(name, parent, sprite);
            image.preserveAspect = true;
            Bounds(image.rectTransform, x, y, right, top);
            return image;
        }

        private static Button Button(Image image)
        {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.transition = Selectable.Transition.None;
            return button;
        }

        private static TMP_Text Label(string name, RectTransform parent, HeroScreenCatalog shared, float x, float y,
            float right, float top, float max, Color tint, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var text = Node(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            Bounds(text.rectTransform, x, y, right, top);
            text.font = shared.font;
            text.fontStyle = FontStyles.Bold;
            text.enableAutoSizing = true;
            text.fontSizeMin = 12;
            text.fontSizeMax = max;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.alignment = align;
            text.color = tint;
            text.raycastTarget = false;
            return text;
        }

        private static Sprite Sprite(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault()
            ?? throw new FileNotFoundException("Missing UI sprite", path);

        private static void Bounds(RectTransform rect, float x, float y, float right, float top) =>
            LowerWindowLayout.Bounds(rect, x, y, right, top);
    }
}
