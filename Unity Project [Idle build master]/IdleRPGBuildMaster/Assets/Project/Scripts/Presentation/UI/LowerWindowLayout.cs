using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    // R01: the Hero is the visual source. Coordinates are relative to the safe-area shell.
    public static class LowerWindowLayout
    {
        public const float Bottom = .097f, Top = .525f, HeaderFraction = .125f;

        public static void Window(RectTransform rect, Image background = null)
        {
            rect.anchorMin = new Vector2(0, Bottom);
            rect.anchorMax = new Vector2(1, Top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var header=rect.GetComponentInParent<UnifiedCombatHeaderLayout>();
            if(header!=null)rect.offsetMax=new Vector2(0,-UnifiedCombatHeaderLayout.LowerInset*((RectTransform)header.transform).rect.width/1206);
            if (background != null) CopySkin(rect.GetComponent<Image>(), background);
            var image=rect.GetComponent<Image>();
            if(image!=null&&image.overrideSprite!=null&&image.overrideSprite.name==IntegratedPanelMesh.SpriteName)
            {
                if(rect.rect.width>0)image.pixelsPerUnitMultiplier=image.overrideSprite.rect.width/rect.rect.width/image.pixelsPerUnit;
                if(rect.GetComponent<IntegratedPanelMesh>()==null)rect.gameObject.AddComponent<IntegratedPanelMesh>();
            }
        }

        // Share Hero's effective skin, including 9-slice scale and palette-backed rendering.
        // Keep input/masking ownership on the destination screen.
        static void CopySkin(Image target, Image source)
        {
            if (target == source) return;
            if (target is UiRoundedPanel rounded)
            {
                if (source is UiRoundedPanel reference)
                {
                    bool changed = rounded.radius != reference.radius || rounded.palette != reference.palette ||
                        rounded.paletteSprites != reference.paletteSprites;
                    rounded.radius = reference.radius;
                    rounded.paletteSprites = reference.paletteSprites;
                    if (changed) rounded.SetPalette(reference.palette);
                }
                else
                {
                    if (rounded.paletteSprites == null || rounded.paletteSprites.Length <= (int)rounded.palette)
                        rounded.paletteSprites = new Sprite[10];
                    rounded.paletteSprites[(int)rounded.palette] = source.overrideSprite;
                }
            }
            // SetPalette can select a stored sprite. The Hero's actual Image remains authoritative.
            target.sprite = source.sprite;
            target.overrideSprite = source.overrideSprite;
            target.type = source.type;
            target.color = source.color;
            target.material = source.material;
            target.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
            target.preserveAspect = source.preserveAspect;
            target.fillCenter = source.fillCenter;
            target.useSpriteMesh = source.useSpriteMesh;
        }

        public static void Bounds(RectTransform rect, float x0, float y0, float x1, float y1)
        {
            rect.anchorMin = new Vector2(x0, y0);
            rect.anchorMax = new Vector2(x1, y1);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        // Return the header height for the screen's own content/scroll layout.
        public static float Header(RectTransform heading, TMP_Text title, HeroScreenCatalog shared, float right = .97f)
        {
            var window = (RectTransform)heading.parent;
            float width = window.rect.width;
            if (width <= 0) return 0;
            var hero = heading.GetComponentInParent<HeroScreenView>();
            var referenceHeader = hero != null ? hero.panel.Find("HeroHeader").GetComponent<Image>() : null;
            var reference = referenceHeader != null ? referenceHeader.transform.Find("HeroLabel").GetComponent<TMP_Text>() : null;
            title.font = reference != null ? reference.font : shared.font;
            title.fontStyle = reference != null ? reference.fontStyle : FontStyles.Normal;
            title.fontSizeMax = reference != null ? reference.fontSizeMax : 60.72f;
            title.fontSizeMin = reference != null ? reference.fontSizeMin : 42.504f;
            title.fontSize = title.fontSizeMax;
            if (reference != null)
            {
                title.fontSharedMaterial = reference.fontSharedMaterial;
                title.fontWeight = reference.fontWeight;
                title.characterSpacing = reference.characterSpacing;
                title.wordSpacing = reference.wordSpacing;
            }
            title.enableAutoSizing = true;
            title.color = Color.white;
            title.alignment = TextAlignmentOptions.MidlineLeft;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.overflowMode = TextOverflowModes.Ellipsis;
            title.margin = reference != null ? reference.margin : Vector4.zero;
            // Keep the icon and title's absolute left edge identical even when the plate grows.
            float wanted = title.GetPreferredValues(title.text, Mathf.Infinity, Mathf.Infinity).x;
            float plate = Mathf.Clamp(.1225f + (wanted / width) + .0245f, .49f, Mathf.Max(.49f, right - .03f));
            Bounds(heading, .03f, 1 - HeaderFraction, .03f + plate, 1);
            Bounds(title.rectTransform, .1225f / plate, .1f, 1 - .0245f / plate, .9f);
            var image = heading.GetComponent<Image>();
            if (referenceHeader != null) CopySkin(image, referenceHeader);
            else
            {
                image.sprite = shared.Sprite("owner.header");
                image.type = Image.Type.Sliced;
                image.color = Color.white;
                image.pixelsPerUnitMultiplier = .72f;
                if (image is UiRoundedPanel rounded)
                {
                    if (rounded.paletteSprites == null || rounded.paletteSprites.Length <= (int)rounded.palette)
                        rounded.paletteSprites = new Sprite[10];
                    rounded.paletteSprites[(int)rounded.palette] = image.sprite;
                }
            }
            foreach (Transform child in heading)
            {
                if (child == title.transform || child.GetComponent<Image>() == null) continue;
                Bounds((RectTransform)child, .0196f / plate, .12f, .1078f / plate, .88f);
            }
            return window.rect.height * HeaderFraction;
        }

        static void Icon(RectTransform header, HeroScreenCatalog shared, string id)
        {
            var icon = header.Find("R01Icon");
            if (icon == null)
            {
                icon = new GameObject("R01Icon", typeof(RectTransform), typeof(Image)).transform;
                icon.SetParent(header, false);
            }
            var image = icon.GetComponent<Image>();
            image.sprite = shared.Sprite(id);
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        public static void Apply(HeroScreenView view)
        {
            var presenter = view.GetComponent<HeroScreenPresenter>();
            if (presenter == null || presenter.catalog == null) return;
            var shared = presenter.catalog;
            var background = view.panel.GetComponent<Image>();
            Window(view.panel); // Hero's existing anchors, skin, header and wallets are preserved.
            if (view.equipment != null)
            {
                var root = (RectTransform)view.equipment.transform; Window(root, background);
                var header = (RectTransform)root.Find("EquipmentHeader");
                Header(header, header.Find("Title").GetComponent<TMP_Text>(), shared, .895f);
            }
            if (view.equipmentSwap != null)
            {
                Window((RectTransform)view.equipmentSwap.transform, background);
                Header(view.equipmentSwap.heading, view.equipmentSwap.title, shared);
            }
            if (view.powersBrowser != null)
            {
                Window((RectTransform)view.powersBrowser.transform, background);
                Header(view.powersBrowser.heading, view.powersBrowser.title, shared, .88f);
            }
            if (view.reset != null)
            {
                Window((RectTransform)view.reset.transform, background);
                Header(view.reset.heading, view.reset.title, shared, .60f);
            }
            if (view.resetFlow != null && view.resetFlow.Phase != ResetFlowPhase.Confirmation)
            {
                Window(view.resetFlow.card, background);
                Icon(view.resetFlow.heading, shared, "reset");
                Header(view.resetFlow.heading, view.resetFlow.title, shared, .84f);
            }
            if (view.collections != null)
            {
                var collections = view.collections; Window((RectTransform)collections.transform, background);
                Header((RectTransform)collections.title.transform.parent, collections.title, shared, .55f);
                var header = collections.detailRoot.Find("R01Header") as RectTransform;
                if (header == null)
                {
                    header = new GameObject("R01Header", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                    header.SetParent(collections.detailRoot, false);
                    collections.detailTitle.transform.SetParent(header, false);
                }
                Icon(header, shared, "collection");
                Header(header, collections.detailTitle, shared, .78f);
                Bounds((RectTransform)collections.back.transform, .80f, .895f, .975f, .985f);
            }
            if (view.world != null)
            {
                var world = view.world; Window((RectTransform)world.transform, background);
                var header = (RectTransform)world.title.transform.parent;
                // Back and close remain independent controls, outside the expandable title plate.
                if (world.back.transform.parent != world.transform) world.back.transform.SetParent(world.transform, false);
                if (world.close.transform.parent != world.transform) world.close.transform.SetParent(world.transform, false);
                if (world.subtitle.transform.parent != world.transform) world.subtitle.transform.SetParent(world.transform, false);
                Icon(header, shared, "map");
                Header(header, world.title, shared, .75f);
                Bounds((RectTransform)world.back.transform, .77f, .89f, .85f, .98f);
                Bounds((RectTransform)world.close.transform, .875f, .89f, .98f, .98f);
                Bounds(world.subtitle.rectTransform, .03f, .825f, .75f, .87f);
                Bounds((RectTransform)world.locationsPage.transform, 0, .055f, 1, .82f);
                Bounds((RectTransform)world.stagesPage.transform, 0, .055f, 1, .82f);
            }
        }
    }
}
