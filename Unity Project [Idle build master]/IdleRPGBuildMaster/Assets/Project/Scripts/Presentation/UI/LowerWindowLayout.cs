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
        public const float LargeHeaderFraction=.078f;

        public static void PrepareLargeWindow(RectTransform root)
        {
            var face=root.GetComponent<Image>();
            face.overrideSprite=Resources.Load<Sprite>("InfoPopup/panel_cream");
            face.type=Image.Type.Sliced;
        }

        static void UpdateBattleShade(HeroScreenView view)
        {
            var window=view.world!=null&&view.world.gameObject.activeSelf?(RectTransform)view.world.transform:
                view.collections!=null&&view.collections.gameObject.activeSelf?(RectTransform)view.collections.transform:null;
            var shade=view.battleShade;
            if(window==null)
            {
                if(shade!=null&&shade.gameObject.activeSelf)shade.gameObject.SetActive(false);
                return;
            }
            if(shade==null)
            {
                shade=new GameObject("BattleShade",typeof(RectTransform),typeof(Image)).GetComponent<RectTransform>();
                shade.SetParent(window.parent,false);
                shade.GetComponent<Image>().color=new Color(.04f,.055f,.085f,.57f);
                view.battleShade=shade;
            }
            if(!shade.gameObject.activeSelf)shade.gameObject.SetActive(true);
            int panelIndex=window.GetSiblingIndex(),shadeIndex=shade.GetSiblingIndex();
            if(shadeIndex!=panelIndex-1)shade.SetSiblingIndex(shadeIndex<panelIndex?panelIndex-1:panelIndex);
            CanvasDimmer.Fit(shade,window);
        }

        static void LargeWindow(RectTransform rect,HeroScreenView view)
        {
            var shell=(RectTransform)rect.parent;
            var first=(RectTransform)view.tabs[0].transform;
            var storeArea=(RectTransform)view.dialog.transform.parent;
            float halfWidth=ShopPanel.TreasuryWidth(storeArea.rect)*.5f;
            if(shell.rect.width<=0||shell.rect.height<=0||halfWidth<=0)return;
            var center=storeArea.rect.center;
            var left=shell.InverseTransformPoint(storeArea.TransformPoint(center-Vector2.right*halfWidth));
            var right=shell.InverseTransformPoint(storeArea.TransformPoint(center+Vector2.right*halfWidth));
            var bottom=shell.InverseTransformPoint(first.TransformPoint(new Vector2(0,first.rect.yMax)));
            Bounds(rect,Rect.PointToNormalized(shell.rect,left).x,Rect.PointToNormalized(shell.rect,bottom).y,
                Rect.PointToNormalized(shell.rect,right).x,.865f);
        }

        public static float Header(RectTransform heading, TMP_Text title, HeroScreenCatalog shared, float right = .97f,float height=HeaderFraction)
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
            Bounds(heading, .03f, 1 - height, .03f + plate, 1);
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
            if (view.powerChoice != null)
                Window((RectTransform)view.powerChoice.transform, background);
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
                var collections = view.collections; LargeWindow((RectTransform)collections.transform,view);
                Header((RectTransform)collections.title.transform.parent, collections.title, shared, .55f,LargeHeaderFraction);
                Bounds((RectTransform)collections.completed.transform.parent,.57f,.93f,.86f,.985f);
                var header = collections.detailRoot.Find("R01Header") as RectTransform;
                if (header == null)
                {
                    header = new GameObject("R01Header", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                    header.SetParent(collections.detailRoot, false);
                    collections.detailTitle.transform.SetParent(header, false);
                }
                Icon(header, shared, "collection");
                Header(header, collections.detailTitle, shared, .67f,LargeHeaderFraction);
                collections.detailTitle.textWrappingMode = TextWrappingModes.Normal;
                collections.detailTitle.fontSizeMin = 28;
                collections.detailTitle.fontSizeMax = 48;
                Bounds((RectTransform)collections.back.transform, .69f, .927f, .856f, .987f);
            }
            if (view.world != null)
            {
                var world = view.world; LargeWindow((RectTransform)world.transform,view);
                var header = (RectTransform)world.title.transform.parent;
                // Back and close remain independent controls, outside the expandable title plate.
                if (world.back.transform.parent != world.transform) world.back.transform.SetParent(world.transform, false);
                if (world.close.transform.parent != world.transform) world.close.transform.SetParent(world.transform, false);
                if (world.subtitle.transform.parent != world.transform) world.subtitle.transform.SetParent(world.transform, false);
                Icon(header, shared, "map");
                Header(header, world.title, shared, .75f,LargeHeaderFraction);
                Bounds((RectTransform)world.back.transform, .77f, .927f, .86f, .987f);
                Bounds((RectTransform)world.close.transform, .875f, .927f, .98f, .987f);
                Bounds(world.subtitle.rectTransform, .035f, .875f, .96f, .92f);
                Bounds((RectTransform)world.locationsPage.transform, .009f, .045f, .991f, .87f);
                Bounds((RectTransform)world.stagesPage.transform, .009f, .045f, .991f, .87f);
            }
            UpdateBattleShade(view);
        }
    }
}
