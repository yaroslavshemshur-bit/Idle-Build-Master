using System;
using System.IO;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Editor.UI
{
    public static class SkinWardrobeBuilder
    {
        const string Root = "Assets/Project/";
        const string Artwork = Root + "Art/UI/";
        const string Skins = Artwork + "SkinsUI/";
        const string Event = Artwork + "SeasonEvent/Christmas/";
        const string Settings = Artwork + "Settings/Owner/";
        const string Prefabs = Root + "Prefabs/UI/Skins/";
        const string Presentation = Root + "Resources/SkinWardrobePresentation.asset";
        static readonly Color Ink = new(.058f,.117f,.255f);
        static readonly Color Green = new(.052f,.37f,.055f);
        const string Fonts = Artwork + "HeroScreen/Fonts/";

        [MenuItem("IBM/UI/Skins/Build Prefabs")]
        public static void Build()
        {
            Directory.CreateDirectory(Prefabs);
            var art = AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>(
                Root + "Content/Authoring/Presentation/HeroScreenCatalog.asset");
            var settings = AssetDatabase.LoadAssetAtPath<SkinWardrobePresentation>(Presentation);
            var oldWindow = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "SkinWardrobeWindow.prefab");
            var oldCard = AssetDatabase.LoadAssetAtPath<SkinWardrobeCard>(Prefabs + "SkinCard.prefab");
            var ownedBadge = Skin("WardrobeBadgeOwned");
            var oldView = oldWindow ? oldWindow.GetComponent<SkinWardrobeWindow>() : null;
            var oldRequirement = oldView && oldView.unlockTitle ? oldView.unlockTitle.transform.parent.GetComponent<Image>() : null;
            bool revise = oldWindow && (!oldCard || oldCard.ownedStatus != ownedBadge ||
                !oldCard.selection || oldCard.selection.type != Image.Type.Sliced ||
                !oldRequirement || oldRequirement.sprite != Skin("WardrobeRequirementBadge"));
            if (settings && oldWindow && !revise) return;

            var card = Save("SkinCard", Card, revise);
            var total = Save("SkinTotalBonusTile", () => Tile(true), revise);
            var detail = Save("SkinDetailBonusRow", () => Tile(false), revise);
            var entry = Save("SkinHudEntry", () => Entry(art));
            var window = Save("SkinWardrobeWindow", () => Window(art, card, total, detail), revise);
            if (!settings)
            {
                settings = ScriptableObject.CreateInstance<SkinWardrobePresentation>();
                AssetDatabase.CreateAsset(settings, Presentation);
            }
            settings.window = window;
            settings.entry = entry;
            settings.art = art;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        static T Save<T>(string name, Func<T> create, bool revise = false) where T : Component
        {
            var path = Prefabs + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && !revise) return existing.GetComponent<T>();
            var root = create().gameObject;
            root.name = name;
            try { return PrefabUtility.SaveAsPrefabAsset(root, path).GetComponent<T>(); }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        static SkinWardrobeWindow Window(HeroScreenCatalog art, SkinWardrobeCard card, SkinBonusTile total, SkinBonusTile detail)
        {
            var root = Rect("Wardrobe", null, 0, 0, 1, 1);
            var view = root.gameObject.AddComponent<SkinWardrobeWindow>();
            view.art = art;
            var shade = Graphic("Backdrop",root,0,0,1,1);
            shade.color = new Color(0,0,0,.71f);
            shade.raycastTarget = true;
            shade.gameObject.AddComponent<CanvasDimmer>();
            var frame = Panel("Outer frame",root,.015f,.164f,.985f,.903f,Skin("WardrobeFrame"),.64f).rectTransform;
            Panel("Blue header",frame,.014f,.006f,.986f,.090f,Skin("WardrobeHeader"),.54f);
            Picture("Wardrobe icon",frame,.077f,-.027f,.241f,.075f,art.Sprite("skin.wardrobe"));
            view.heading = Text("Title",frame,.246f,.012f,.550f,.066f,88,Color.white,true);
            view.heading.alignment = TextAlignmentOptions.MidlineLeft;
            var count = Panel("Owned counter",frame,.590f,.020f,.870f,.060f,Skin("WardrobeCounter"),1).rectTransform;
            view.ownedCount = Text("Owned",count,.048f,.085f,.952f,.93f,43,Color.white);
            var closeSlot = Rect("Close slot",frame,.888f,.014f,.979f,.067f);
            var close = Picture("Close",closeSlot,0,0,1,1,Sprite(Settings+"settings_close_red_base.png"));
            view.closeButton = Button(close);
            Picture("Cross",close.rectTransform,.20f,.19f,.80f,.81f,Sprite(Settings+"settings_close_cross.png"));

            var totalArea = Panel("Total bonuses",frame,.018f,.077f,.982f,.209f,Skin("WardrobeParchment"),.7f).rectTransform;
            var sparkle = Sprite(Event+"Sparkle.png");
            Picture("Left star",totalArea,.224f,.105f,.285f,.34f,sparkle);
            Picture("Right star",totalArea,.715f,.105f,.776f,.34f,sparkle);
            view.totalsTitle = Text("Total heading",totalArea,.278f,.070f,.722f,.33f,53,Ink);
            view.totalsHint = Text("Active regardless of appearance",totalArea,.07f,.332f,.93f,.494f,34,new Color(.33f,.27f,.22f));
            view.totalsHint.fontStyle = FontStyles.Italic;
            view.totalsScroll = Scroll("Total bonus list",totalArea,.027f,.514f,.973f,.875f,true);
            view.totalsScroll.horizontal = false;
            var totalsLayout = view.totalsScroll.content.gameObject.AddComponent<HorizontalLayoutGroup>();
            totalsLayout.spacing = 8; totalsLayout.childControlHeight = totalsLayout.childControlWidth = true;
            totalsLayout.childForceExpandWidth = false;
            Fit(view.totalsScroll.content, true);
            view.emptyTotals = Text("No total bonuses",totalArea,.05f,.55f,.95f,.92f,31,Ink);

            var overview = Rect("Selected skin",frame,.018f,.207f,.982f,.526f);
            overview.gameObject.AddComponent<RectMask2D>();
            var extension = Rect("Hall continuation",overview,.568f,0,1.136f,1);
            Hall("Stone hall continuation",extension).localScale = new Vector3(-1,1,1);
            var crop = Rect("Hall crop",overview,0,0,.568f,1);
            view.hall = Hall("Stone hall",crop);
            view.artwork = Picture("Hero artwork",view.hall,.50f,.867f,.50f,.867f,null);
            view.artwork.rectTransform.pivot=new Vector2(.5f,0);
            view.artwork.rectTransform.anchoredPosition=Vector2.zero;
            var info = Panel("Skin information",overview,.556f,.022f,.996f,.981f,Skin("WardrobeParchment"),.66f).rectTransform;
            var ribbon = Graphic("Name ribbon",info,.031f,.035f,.969f,.202f,Skin("WardrobeNameRibbon")).rectTransform;
            view.skinName = Text("Skin name",ribbon,.109f,.100f,.891f,.715f,48,Color.white,true);
            view.skinName.fontSizeMin = 22;
            view.detailsScroll = Scroll("Individual bonuses",info,.062f,.205f,.938f,.679f,false);
            var detailLayout = view.detailsScroll.content.gameObject.AddComponent<VerticalLayoutGroup>();
            detailLayout.spacing=8; detailLayout.childControlHeight=detailLayout.childControlWidth=true;
            detailLayout.childForceExpandHeight=false;
            Fit(view.detailsScroll.content,false);
            view.emptyBonuses = Text("No skin bonuses",info,.071f,.235f,.929f,.617f,33,Ink,wrap:true);
            var unlock = Panel("Locked subsection",info,.063f,.724f,.937f,.805f,Skin("WardrobeRequirementBadge"),1).rectTransform;
            view.unlockTitle= Text("Requirement heading",unlock,.036f,.08f,.964f,.92f,34,Color.white);
            view.requirement = Text("Requirement",info,.068f,.818f,.932f,.954f,38,Ink,wrap:true);
            var action = Panel("Equip",info,.068f,.723f,.932f,.951f,Sprite(Event+"E01.png"),.95f);
            view.equipButton=Button(action);
            view.equipButton.transition=Selectable.Transition.SpriteSwap;
            view.equipButton.spriteState = new SpriteState
            {
                highlightedSprite = Sprite(Event+"E01.png"), selectedSprite = Sprite(Event+"E01.png"),
                pressedSprite = Sprite(Event+"E02.png"), disabledSprite = Sprite(Event+"E03.png")
            };
            view.equipLabel=Text("Equip caption",action.rectTransform,.055f,.10f,.945f,.87f,57,Color.white,true);
            view.feedback=Text("Persist result",info,.045f,.950f,.955f,1,22,new Color(.57f,.13f,.07f),wrap:true);
            view.feedback.gameObject.SetActive(false);

            var section = Panel("Collection",frame,.019f,.522f,.981f,.985f,Skin("WardrobeParchment"),.72f).rectTransform;
            var bar = Panel("Collection blue header",section,.016f,.014f,.984f,.105f,Skin("WardrobeSection"),.82f).rectTransform;
            view.collectionTitle = Text("Collection heading",bar,.030f,.04f,.956f,.92f,54,Color.white,true);
            view.collectionTitle.alignment=TextAlignmentOptions.MidlineLeft;
            view.collection=Scroll("Skin collection scroll",section,.019f,.112f,.981f,.981f,false);
            view.grid=view.collection.content.gameObject.AddComponent<GridLayoutGroup>();
            view.grid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;
            view.grid.constraintCount=3;
            view.grid.childAlignment=TextAnchor.UpperCenter;
            Fit(view.collection.content,false);
            view.cardPrefab=card;view.totalPrefab=total;view.detailPrefab=detail;
            root.gameObject.SetActive(false);
            return view;
        }

        static RectTransform Hall(string name, RectTransform crop)
        {
            crop.gameObject.AddComponent<RectMask2D>();
            var hall = Graphic(name,crop,0,0,1,1,Skin("SKUI01"));
            hall.gameObject.SetActive(false);
            var aspect = hall.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            aspect.aspectRatio = 1;
            hall.gameObject.SetActive(true);
            return hall.rectTransform;
        }

        static SkinWardrobeCard Card()
        {
            var root=Rect("Card",null,0,0,1,1);
            var card=root.gameObject.AddComponent<SkinWardrobeCard>();
            card.glow=Graphic("Gold selection halo",root,-.055f,-.05f,1.055f,1.05f,Skin("WardrobeSelectionGlow"));
            card.plate=Panel("Card plate",root,0,0,1,1,Skin("WardrobeCardOwned"),1);
            card.button=Button(card.plate);
            card.button.transition=Selectable.Transition.None;
            var crop=Rect("Portrait mask",root,.032f,.030f,.968f,.695f);
            crop.gameObject.AddComponent<RectMask2D>();
            card.portrait=Picture("Character",crop,.014f,.001f,.986f,1.13f,null);
            card.nameBacking=Panel("Name and status backing",root,.016f,.665f,.984f,.987f,Skin("WardrobeCardCaption"),1.5f);
            card.selection=Panel("Selection frame",root,0,0,1,1,Skin("WardrobeSelectionBorder"),1);
            card.skinName=Text("Name",root,.048f,.663f,.952f,.813f,39,new Color(.17f,.09f,.05f),wrap:true);
            card.skinName.fontSizeMin=19;
            card.normalName=card.skinName.fontSharedMaterial;
            card.lockedName=AssetDatabase.LoadAssetAtPath<Material>(Fonts+"NunitoSans-800-Outline.mat");
            card.status=Panel("Status",root,.115f,.814f,.885f,.964f,Skin("WardrobeBadgeOwned"),1);
            card.statusIcon=Picture("Status icon",card.status.rectTransform,.129f,.142f,.285f,.858f,null);
            card.statusLabel=Text("Status text",card.status.rectTransform,.284f,.058f,.917f,.936f,35,Color.white);
            card.equippedMark=Picture("Equipped check",root,.778f,.008f,.954f,.185f,Sprite(Event+"B04.png"));
            card.newMark=Picture("New dot",root,.866f,.008f,.986f,.135f,
                Sprite(Artwork+"HeroScreen/Owner/Red_Notification.png"));
            card.normalPlate=Skin("WardrobeCardOwned");card.lockedPlate=Skin("WardrobeCardLocked");
            card.ownedStatus=Skin("WardrobeBadgeOwned");
            card.equippedStatus=Skin("WardrobeBadgeEquipped");
            card.lockedStatus=Skin("WardrobeBadgeLocked");
            card.check=Skin("WardrobeBadgeCheck");
            card.padlock=Skin("WardrobeBadgeLock");
            return card;
        }

        static SkinBonusTile Tile(bool compact)
        {
            var plate=Panel("Bonus",null,0,0,1,1,Skin("WardrobeStat"),1);
            var tile=plate.gameObject.AddComponent<SkinBonusTile>();
            var layout=plate.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight=compact ? 66 : 54;
            tile.icon=Picture("Stat icon",plate.rectTransform,.042f,.038f,.247f,.962f,null);
            tile.title=Text("Stat title",plate.rectTransform,.294f,.08f,.650f,.92f,compact?39:44,Ink);
            tile.title.alignment=TextAlignmentOptions.MidlineLeft;
            tile.value=Text("Percentage",plate.rectTransform,.688f,.07f,.935f,.93f,compact?45:51,Green);
            tile.value.alignment=TextAlignmentOptions.MidlineRight;
            return tile;
        }

        static Button Entry(HeroScreenCatalog art)
        {
            var frame=Panel("Wardrobe",null,.032f,.082f,.161f,.155f,art.Sprite("owner.cream"),1.35f);
            Picture("Wardrobe icon",frame.rectTransform,.11f,.09f,.89f,.91f,art.Sprite("skin.wardrobe"));
            Picture("New",frame.rectTransform,.77f,-.045f,1.015f,.216f,Sprite(Artwork+"HeroScreen/Owner/Red_Notification.png"))
                .gameObject.SetActive(false);
            return Button(frame);
        }

        static ScrollRect Scroll(string name,Transform parent,float x0,float y0,float x1,float y1,bool horizontal)
        {
            var viewport=Graphic(name,parent,x0,y0,x1,y1);
            viewport.color=Color.clear;viewport.raycastTarget=true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll=viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=viewport.rectTransform;
            scroll.horizontal=horizontal;scroll.vertical=!horizontal;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity=42;
            scroll.content=Rect("Content",viewport.rectTransform,0,0,horizontal?0:1,horizontal?1:0);
            scroll.content.pivot=new Vector2(horizontal?0:.5f,1);
            scroll.content.anchoredPosition=Vector2.zero;
            return scroll;
        }

        static void Fit(RectTransform content,bool horizontal)
        {
            var fitter=content.gameObject.AddComponent<ContentSizeFitter>();
            if(horizontal)fitter.horizontalFit=ContentSizeFitter.FitMode.PreferredSize;
            else fitter.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
        }

        static RectTransform Rect(string name,Transform parent,float x0,float y0,float x1,float y1)
        {
            var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            if(parent!=null)rect.SetParent(parent,false);
            rect.anchorMin=new Vector2(x0,1-y1);rect.anchorMax=new Vector2(x1,1-y0);
            rect.offsetMin=rect.offsetMax=Vector2.zero;
            return rect;
        }

        static Image Graphic(string name,Transform parent,float x0,float y0,float x1,float y1,Sprite sprite=null)
        {
            var image=Rect(name,parent,x0,y0,x1,y1).gameObject.AddComponent<Image>();
            image.sprite=sprite;image.raycastTarget=false;return image;
        }

        static Image Picture(string name,Transform parent,float x0,float y0,float x1,float y1,Sprite sprite)
        {
            var image=Graphic(name,parent,x0,y0,x1,y1,sprite);image.preserveAspect=true;return image;
        }

        static Image Panel(string name,Transform parent,float x0,float y0,float x1,float y1,Sprite sprite,float ppu)
        {
            var image=Graphic(name,parent,x0,y0,x1,y1,sprite);image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=ppu;
            return image;
        }

        static Button Button(Image image)
        {
            var button=image.gameObject.AddComponent<Button>();image.raycastTarget=true;button.targetGraphic=image;
            button.navigation=new Navigation{mode=Navigation.Mode.None};return button;
        }

        static TMP_Text Text(string name,Transform parent,float x0,float y0,float x1,float y1,float size,Color color,
            bool outline=false,bool wrap=false)
        {
            var text=Rect(name,parent,x0,y0,x1,y1).gameObject.AddComponent<TextMeshProUGUI>();
            text.font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Fonts+"NunitoSans-800.asset");
            if(outline)text.fontSharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Fonts+"NunitoSans-800-Outline.mat");
            text.fontSize=text.fontSizeMax=size;text.fontSizeMin=size*.58f;text.enableAutoSizing=true;
            text.alignment=TextAlignmentOptions.Center;text.color=color;
            text.textWrappingMode=wrap?TextWrappingModes.Normal:TextWrappingModes.NoWrap;
            text.overflowMode=TextOverflowModes.Truncate;text.raycastTarget=false;return text;
        }

        static Sprite Skin(string name)=>Sprite(Skins+name+".png");
        static Sprite Sprite(string path)=>AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
