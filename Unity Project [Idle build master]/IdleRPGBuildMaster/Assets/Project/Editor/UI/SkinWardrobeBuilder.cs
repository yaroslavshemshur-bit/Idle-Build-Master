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
        const string Shop = Artwork + "R21_Shop/";
        const string Settings = Artwork + "Settings/Owner/";
        const string Prefabs = Root + "Prefabs/UI/Skins/";
        const string Presentation = Root + "Resources/SkinWardrobePresentation.asset";
        static readonly Color Ink = new(.058f,.117f,.255f);
        static readonly Color Green = new(.075f,.37f,.095f);

        [MenuItem("IBM/UI/Skins/Build Prefabs")]
        public static void Build()
        {
            Directory.CreateDirectory(Prefabs);
            var art = AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>(
                Root + "Content/Authoring/Presentation/HeroScreenCatalog.asset");
            var card = Save("SkinCard", Card);
            var total = Save("SkinTotalBonusTile", () => Tile(true));
            var detail = Save("SkinDetailBonusRow", () => Tile(false));
            var entry = Save("SkinHudEntry", () => Entry(art));
            var window = Save("SkinWardrobeWindow", () => Window(art, card, total, detail));
            if (AssetDatabase.LoadAssetAtPath<SkinWardrobePresentation>(Presentation) != null) return;
            var settings = ScriptableObject.CreateInstance<SkinWardrobePresentation>();
            settings.window = window;
            settings.entry = entry;
            settings.art = art;
            AssetDatabase.CreateAsset(settings, Presentation);
            AssetDatabase.SaveAssets();
        }

        static T Save<T>(string name, Func<T> create) where T : Component
        {
            var path = Prefabs + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing.GetComponent<T>();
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
            var frame = Panel("Outer frame",root,.015f,.164f,.985f,.903f,Sprite(Settings + "settings_window_panel.png"),.9f).rectTransform;
            Panel("Blue header",frame,.014f,.006f,.986f,.089f,Sprite(Settings+"settings_header_blue.png"),1);
            Picture("Wardrobe icon",frame,.078f,-.018f,.222f,.078f,art.Sprite("skin.wardrobe"));
            view.heading = Text("Title",frame,.226f,.014f,.521f,.066f,65,Color.white,true);
            view.heading.alignment = TextAlignmentOptions.MidlineLeft;
            var count = Panel("Owned counter",frame,.59f,.021f,.872f,.060f,Sprite(Event+"C01.png"),1.5f).rectTransform;
            view.ownedCount = Text("Owned",count,.06f,.12f,.94f,.90f,38,Color.white);
            var closeSlot = Rect("Close slot",frame,.888f,.014f,.979f,.067f);
            var close = Picture("Close",closeSlot,0,0,1,1,Sprite(Settings+"settings_close_red_base.png"));
            view.closeButton = Button(close);
            Picture("Cross",close.rectTransform,.20f,.19f,.80f,.81f,Sprite(Settings+"settings_close_cross.png"));

            var totalArea = Panel("Total bonuses",frame,.021f,.082f,.979f,.207f,Sprite(Artwork+"World/panel_cream.png"),.95f).rectTransform;
            var sparkle = Sprite(Event+"Sparkle.png");
            Picture("Left star",totalArea,.226f,.095f,.283f,.31f,sparkle);
            Picture("Right star",totalArea,.717f,.095f,.774f,.31f,sparkle);
            view.totalsTitle = Text("Total heading",totalArea,.286f,.07f,.714f,.30f,42,Ink);
            view.totalsHint = Text("Active regardless of appearance",totalArea,.07f,.31f,.93f,.50f,29,new Color(.28f,.23f,.19f));
            view.totalsHint.fontStyle = FontStyles.Italic;
            view.totalsScroll = Scroll("Total bonus list",totalArea,.027f,.55f,.973f,.91f,true);
            var totalsLayout = view.totalsScroll.content.gameObject.AddComponent<HorizontalLayoutGroup>();
            totalsLayout.spacing = 8; totalsLayout.childControlHeight = totalsLayout.childControlWidth = true;
            totalsLayout.childForceExpandWidth = false;
            Fit(view.totalsScroll.content, true);
            view.emptyTotals = Text("No total bonuses",totalArea,.05f,.55f,.95f,.92f,31,Ink);

            var overview = Rect("Selected skin",frame,.021f,.206f,.979f,.525f);
            var crop = Rect("Hall crop",overview,0,0,.565f,1);
            crop.gameObject.AddComponent<RectMask2D>();
            var hall = Graphic("Stone hall",crop,0,0,1,1,Skin("SKUI01"));
            hall.gameObject.SetActive(false);
            var aspect = hall.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            aspect.aspectRatio = 1;
            hall.gameObject.SetActive(true);
            view.hall = hall.rectTransform;
            view.artwork = Picture("Hero artwork",view.hall,.50f,.804f,.50f,.804f,null);
            view.artwork.rectTransform.pivot=new Vector2(.5f,0);
            view.artwork.rectTransform.anchoredPosition=Vector2.zero;
            var info = Panel("Skin information",overview,.547f,.013f,.996f,.99f,Skin("SKUI02"),1).rectTransform;
            Picture("Name ribbon",info,.038f,.031f,.962f,.194f,Skin("SKUI03"));
            view.skinName = Text("Skin name",info,.088f,.045f,.912f,.179f,41,Color.white,true);
            view.description = Text("Description",info,.055f,.186f,.945f,.302f,26,Ink,wrap:true);
            var detailHeading = Panel("Bonus subsection",info,.075f,.311f,.925f,.402f,Skin("SKUI07B"),1).rectTransform;
            view.bonusTitle = Text("Bonus caption",detailHeading,.036f,.07f,.964f,.92f,27,Color.white);
            view.detailsScroll = Scroll("Individual bonuses",info,.072f,.415f,.928f,.698f,false);
            var detailLayout = view.detailsScroll.content.gameObject.AddComponent<VerticalLayoutGroup>();
            detailLayout.spacing=5; detailLayout.childControlHeight=detailLayout.childControlWidth=true;
            detailLayout.childForceExpandHeight=false;
            Fit(view.detailsScroll.content,false);
            view.emptyBonuses = Text("No skin bonuses",info,.07f,.432f,.93f,.673f,28,Ink,wrap:true);
            var unlock = Panel("Locked subsection",info,.075f,.735f,.925f,.824f,Skin("SKUI07B"),1).rectTransform;
            view.unlockTitle= Text("Requirement heading",unlock,.036f,.08f,.964f,.92f,26,Color.white);
            view.requirement = Text("Requirement",info,.070f,.830f,.930f,.974f,31,Ink,wrap:true);
            var action = Panel("Equip",info,.080f,.742f,.920f,.945f,Sprite(Event+"E01.png"),1.27f);
            view.equipButton=Button(action);
            view.equipButton.transition=Selectable.Transition.SpriteSwap;
            view.equipButton.spriteState = new SpriteState
            {
                highlightedSprite = Sprite(Event+"E01.png"), selectedSprite = Sprite(Event+"E01.png"),
                pressedSprite = Sprite(Event+"E02.png"), disabledSprite = Sprite(Event+"E03.png")
            };
            view.equipLabel=Text("Equip caption",action.rectTransform,.055f,.12f,.945f,.86f,46,Color.white,true);
            view.feedback=Text("Persist result",info,.045f,.950f,.955f,1,22,new Color(.57f,.13f,.07f),wrap:true);
            view.feedback.gameObject.SetActive(false);

            var section = Panel("Collection",frame,.021f,.522f,.979f,.987f,Sprite(Artwork+"World/panel_cream.png"),1).rectTransform;
            var bar = Panel("Collection blue header",section,.016f,.013f,.984f,.111f,Sprite(Settings+"settings_header_blue.png"),1).rectTransform;
            view.collectionTitle = Text("Collection heading",bar,.030f,.050f,.956f,.92f,40,Color.white,true);
            view.collectionTitle.alignment=TextAlignmentOptions.MidlineLeft;
            view.collection=Scroll("Skin collection scroll",section,.023f,.135f,.977f,.983f,false);
            view.grid=view.collection.content.gameObject.AddComponent<GridLayoutGroup>();
            view.grid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;
            view.grid.constraintCount=3;
            view.grid.childAlignment=TextAnchor.UpperCenter;
            Fit(view.collection.content,false);
            view.cardPrefab=card;view.totalPrefab=total;view.detailPrefab=detail;
            root.gameObject.SetActive(false);
            return view;
        }

        static SkinWardrobeCard Card()
        {
            var root=Rect("Card",null,0,0,1,1);
            var card=root.gameObject.AddComponent<SkinWardrobeCard>();
            card.plate=Graphic("Card plate",root,0,0,1,1,Skin("SKUI04A"));
            card.button=Button(card.plate);
            card.button.transition=Selectable.Transition.None;
            var crop=Rect("Portrait mask",root,.044f,.040f,.956f,.690f);
            crop.gameObject.AddComponent<RectMask2D>();
            card.portrait=Picture("Character",crop,-.018f,-.013f,1.018f,1.28f,null);
            card.selection=Graphic("Selection frame",root,0,0,1,1,Skin("SKUI05"));
            card.skinName=Text("Name",root,.055f,.682f,.945f,.793f,32,new Color(.17f,.09f,.05f),wrap:true);
            card.skinName.fontSizeMin=18;
            card.status=Panel("Status",root,.135f,.812f,.865f,.946f,Skin("SKUI06A"),1);
            card.statusIcon=Picture("Status icon",card.status.rectTransform,.085f,.17f,.29f,.84f,null);
            card.statusLabel=Text("Status text",card.status.rectTransform,.30f,.06f,.94f,.92f,29,Color.white);
            card.equippedMark=Picture("Equipped check",root,.735f,.035f,.898f,.207f,Sprite(Event+"B04.png"));
            card.newMark=Picture("New dot",root,.902f,.039f,.985f,.14f,
                Sprite(Artwork+"HeroScreen/Owner/Red_Notification.png"));
            card.normalPlate=Skin("SKUI04A");card.lockedPlate=Skin("SKUI04B");
            card.ownedStatus=Skin("SKUI06A");card.equippedStatus=Skin("SKUI06B");card.lockedStatus=Skin("SKUI06C");
            card.check=Sprite(Event+"B05.png");card.padlock=Sprite(Shop+"icon_lock.png");
            return card;
        }

        static SkinBonusTile Tile(bool compact)
        {
            var plate=Panel("Bonus",null,0,0,1,1,Skin("SKUI07A"),2);
            var tile=plate.gameObject.AddComponent<SkinBonusTile>();
            var layout=plate.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight=compact ? 66 : 54;
            tile.icon=Picture("Stat icon",plate.rectTransform,.046f,.10f,.233f,.90f,null);
            tile.title=Text("Stat title",plate.rectTransform,.247f,.09f,.667f,.91f,compact?31:30,Ink);
            tile.title.alignment=TextAlignmentOptions.MidlineLeft;
            tile.value=Text("Percentage",plate.rectTransform,.670f,.08f,.948f,.91f,compact?34:32,Green);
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
            const string fonts=Artwork+"HeroScreen/Fonts/";
            text.font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fonts+"NunitoSans-800.asset");
            if(outline)text.fontSharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(fonts+"NunitoSans-800-Outline.mat");
            text.fontSize=text.fontSizeMax=size;text.fontSizeMin=size*.58f;text.enableAutoSizing=true;
            text.alignment=TextAlignmentOptions.Center;text.color=color;
            text.textWrappingMode=wrap?TextWrappingModes.Normal:TextWrappingModes.NoWrap;
            text.overflowMode=TextOverflowModes.Truncate;text.raycastTarget=false;return text;
        }

        static Sprite Skin(string name)=>Sprite(Skins+name+".png");
        static Sprite Sprite(string path)=>AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
