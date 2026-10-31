using System;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace IBM.Editor.UI
{
    // R08 authoring prototypes. Production UiRoot/catalog wiring waits for layout acceptance.
    public static class WorldR08PrefabBuilder
    {
        public const string Folder = "Assets/Project/Prefabs/UI/World/R08/";
        const string Art = "Assets/Project/Art/UI/";
        static Scene preview;
        static TMP_FontAsset font, body;
        static readonly Color Ink = new Color32(24,38,68,255);

        [MenuItem("IBM/UI/Build R08 World Card Prototypes")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before authoring prefabs.");
            var catalog = AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>("Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset");
            if (catalog == null) throw new InvalidOperationException("Hero screen catalog is missing.");
            font = catalog.font; body = catalog.bodyFont ?? font;
            System.IO.Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var badge = BuildBadge();
                var card = BuildCard(badge);
                foreach (var state in new[] { "Current", "Completed", "Locked", "Available" }) BuildVariant(card, state);
                BuildDetailIcon(); BuildDetailsShell(); BuildSymbols();
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
            Debug.Log("R08_CARD_PROTOTYPES_COMPLETE: base, four variants, capsule, detail icon and shell; production wiring unchanged.");
        }

        static GameObject BuildBadge()
        {
            var root = Node("WorldStatusCapsule", null); root.sizeDelta = new Vector2(264,61);
            Round(root,new Color32(13,100,195,255),30.5f);
            Round(Inset("Face",root,2),new Color32(20,129,249,255),28.5f);
            var label = Label("Caption",root,30,Color.white,.025f,.04f,.975f,.96f); label.text="Сейчас здесь"; label.font=font;label.alignment=TextAlignmentOptions.Center;
            return Save(root,"WorldStatusCapsule");
        }

        static GameObject BuildCard(GameObject badge)
        {
            var root=Node("WorldLocationCardLayout",null); root.sizeDelta=new Vector2(1120,260);
            root.gameObject.AddComponent<LayoutElement>().preferredHeight=260;
            var row=root.gameObject.AddComponent<WorldRowView>();
            row.selection=Round(Node("SelectionOutline",root),new Color32(33,139,224,255),29); row.selection.gameObject.SetActive(false);
            row.background=Skin(Inset("Body",root,3),"World/location_row.png");
            var mask=Node("ThumbnailMask",root,50f/1120,42f/260,300f/1120,218f/260);
            Round(mask,Color.white,20);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            row.illustration=Skin(Node("Image",mask),"LocationThumbnails/location_01_thumbnail.png");
            row.illustration.type=Image.Type.Simple; row.illustration.preserveAspect=false;
            var fit=row.illustration.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio=row.illustration.sprite.rect.width/row.illustration.sprite.rect.height;
            row.marker=Skin(Node("Lock",root,.105f,.32f,.181f,.68f),"ResetScreen/Owner/reset_lock_icon.png");
            row.marker.type=Image.Type.Simple; row.marker.preserveAspect=true; row.marker.gameObject.SetActive(false);
            row.title=Label("Title",root,42,Ink,350f/1120,154f/260,.70f,218f/260); row.title.text="1. Зелёные поля"; row.title.font=font;row.title.overflowMode=TextOverflowModes.Overflow;
            row.description=Label("ProgressLabel",root,33,Ink,350f/1120,100f/260,766f/1120,148f/260); row.description.text="Пройдено этапов: 6 / 10";
            var track=Node("ProgressTrack",root,350f/1120,44f/260,766f/1120,82f/260); Skin(track,"HeroScreen/Owner/Combat_Bar_Back.png");
            row.progress=Skin(Inset("Fill",track,5),"HeroScreen/Owner/Combat_Readiness_Fill.png");
            row.progress.type=Image.Type.Filled; row.progress.fillMethod=Image.FillMethod.Horizontal; row.progress.fillAmount=.6f;
            var badgeInstance=(GameObject)PrefabUtility.InstantiatePrefab(badge,preview); badgeInstance.transform.SetParent(root,false);
            row.statusBadge=badgeInstance;row.badgeText=badgeInstance.GetComponentInChildren<TMP_Text>(true);
            Bounds((RectTransform)badgeInstance.transform,814f/1120,157f/260,1078f/1120,218f/260);
            row.status=Label("Status",root,26,Ink,864f/1120,166f/260,1078f/1120,214f/260); row.status.text="Доступна";row.status.font=font; row.status.alignment=TextAlignmentOptions.Center;
            badgeInstance.SetActive(false);
            var check=Skin(Node("BossCheck",root,814f/1120,178f/260,854f/1120,218f/260),"Settings/Owner/settings_connected_check.png");
            check.type=Image.Type.Simple; check.preserveAspect=true; check.gameObject.SetActive(false);
            row.completedMark=check.gameObject;row.progressTrack=track.gameObject;
            row.normalAction=Sprite("World/button_gold.png");row.lockedAction=Sprite("World/button_disabled.png");
            row.progressBlue=Sprite("HeroScreen/Owner/Combat_Readiness_Fill.png");row.progressGreen=Sprite("HeroScreen/Owner/Combat_HP_Fill.png");
            row.action=Button(Node("Stages",root,814f/1120,42f/260,1078f/1120,126f/260),"World/button_gold.png"); row.guard=row.action.GetComponent<ResetPurchaseGuard>();
            row.actionText=Label("Caption",(RectTransform)row.action.transform,37,Ink,.03f,.03f,.97f,.97f); row.actionText.text="Этапы"; row.actionText.font=font; row.actionText.alignment=TextAlignmentOptions.Center;
            return Save(root,"WorldLocationCardLayout");
        }

        static void BuildVariant(GameObject card,string state)
        {
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(card,preview); var row=instance.GetComponent<WorldRowView>();
            instance.name="WorldLocation"+state;
            var capsule=instance.transform.Find("WorldStatusCapsule");
            bool current=state=="Current",completed=state=="Completed",locked=state=="Locked";
            capsule.gameObject.SetActive(current); row.status.gameObject.SetActive(!current);
            row.status.text=completed?"Босс побеждён":locked?"Закрыто":"Доступна";
            row.status.color=completed?new Color32(36,116,54,255):Ink;
            instance.transform.Find("BossCheck").gameObject.SetActive(completed);
            row.marker.gameObject.SetActive(locked); row.action.interactable=!locked;
            row.action.image.sprite=Sprite(locked?"World/button_disabled.png":"World/button_gold.png");
            row.description.text=locked?"Победите босса\nпредыдущей локации":"Пройдено этапов: "+(completed?"10":current?"6":"0")+" / 10";
            instance.transform.Find("ProgressTrack").gameObject.SetActive(!locked);
            row.progress.fillAmount=completed ? 1 : current ? .6f : 0;
            if(completed)row.progress.sprite=Sprite("HeroScreen/Owner/Combat_HP_Fill.png");
            if(locked)
            {
                row.illustration.color=new Color(.55f,.58f,.64f,1);
                Bounds(row.description.rectTransform,350f/1120,52f/260,766f/1120,148f/260);
            }
            PrefabUtility.SaveAsPrefabAsset(instance,Folder+instance.name+".prefab");
            UnityEngine.Object.DestroyImmediate(instance);
        }

        static void BuildDetailIcon()
        {
            var root=Node("WorldDetailIcon",null); root.sizeDelta=new Vector2(180,183);
            root.gameObject.AddComponent<LayoutElement>().preferredWidth=180;
            var icon=root.gameObject.AddComponent<WorldDetailIcon>();
            var socket=Node("BrownBackground",root,.105f,.22f,.895f,1); Skin(socket,"Collections/Owner/Brown_Panel.png");
            socket.gameObject.AddComponent<Mask>().showMaskGraphic=true;
            icon.icon=Skin(Node("Portrait",socket,.10f,.10f,.90f,.90f),"EnemyPortraits/portrait_guard.png"); icon.icon.type=Image.Type.Simple; icon.icon.preserveAspect=true;
            icon.portraitSource=icon.icon.sprite;
            icon.portraitVisiblePixels=CollectionsScreenBuilder.VisiblePixels(icon.portraitSource);
            icon.caption=Label("Caption",root,26,Ink,0,0,1,.22f); icon.caption.text="Страж"; icon.caption.font=body; icon.caption.alignment=TextAlignmentOptions.Center;icon.caption.overflowMode=TextOverflowModes.Overflow;
            Save(root,"WorldDetailIcon");
        }

        static void BuildDetailsShell()
        {
            var root=Node("WorldDetailsShell",null); root.sizeDelta=new Vector2(1120,422);
            Skin(root,"World/details_panel_with_header.png");
            var heading=Label("SelectedStageTitle",root,34,Color.white,.025f,.846f,.975f,.99f); heading.text="Выбран этап 7"; heading.font=font;
            // One combined sprite makes the header span the full width and overlap the body.
            Save(root,"WorldDetailsShell");
        }

        static void BuildSymbols()
        {
            var back=Node("WorldBackButton",null);back.sizeDelta=new Vector2(104,104);
            var panel=Round(back,Color.white,18);panel.palette=UiPanelPalette.Blue;panel.raycastTarget=true;
            back.gameObject.AddComponent<Button>().targetGraphic=panel;
            var arrow=Node("Arrow",back,.17f,.17f,.83f,.83f).gameObject.AddComponent<WorldNavigationSymbol>();
            arrow.kind=WorldNavigationSymbolKind.BackArrow;arrow.raycastTarget=false;
            Save(back,"WorldBackButton");
            var pin=Node("WorldCurrentLocationMarker",null);pin.sizeDelta=new Vector2(44,58);
            var symbol=pin.gameObject.AddComponent<WorldNavigationSymbol>();symbol.kind=WorldNavigationSymbolKind.CurrentLocation;symbol.raycastTarget=false;
            Save(pin,"WorldCurrentLocationMarker");
        }

        static GameObject Save(RectTransform root,string name)
        {var result=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+name+".prefab");UnityEngine.Object.DestroyImmediate(root.gameObject);return result;}
        static Sprite Sprite(string path)=>AssetDatabase.LoadAssetAtPath<Sprite>(Art+path)??throw new InvalidOperationException("Missing sprite: "+path);
        static Image Skin(RectTransform rect,string path)
        {var image=rect.gameObject.AddComponent<Image>();image.sprite=Sprite(path);image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=.72f;image.raycastTarget=false;return image;}
        static UiRoundedPanel Round(RectTransform rect,Color color,float radius)
        {var image=rect.gameObject.AddComponent<UiRoundedPanel>();image.palette=UiPanelPalette.Custom;image.color=color;image.radius=radius;image.raycastTarget=false;return image;}
        static Button Button(RectTransform rect,string path)
        {var image=Skin(rect,path);image.raycastTarget=true;var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=image;rect.gameObject.AddComponent<ResetPurchaseGuard>();return button;}
        static TMP_Text Label(string name,RectTransform parent,float size,Color color,float x,float y,float x1,float y1)
        {var text=Node(name,parent,x,y,x1,y1).gameObject.AddComponent<TextMeshProUGUI>();text.font=body;text.fontSize=size;text.color=color;text.textWrappingMode=TextWrappingModes.Normal;text.overflowMode=TextOverflowModes.Truncate;text.raycastTarget=false;return text;}
        static RectTransform Inset(string name,RectTransform parent,float padding)
        {var rect=Node(name,parent);rect.offsetMin=Vector2.one*padding;rect.offsetMax=-Vector2.one*padding;return rect;}
        static void Bounds(RectTransform rect,float x,float y,float x1,float y1)
        {rect.anchorMin=new Vector2(x,y);rect.anchorMax=new Vector2(x1,y1);rect.offsetMin=rect.offsetMax=Vector2.zero;}
        static RectTransform Node(string name,Transform parent,float x=0,float y=0,float x1=1,float y1=1)
        {var obj=new GameObject(name,typeof(RectTransform));if(parent!=null)obj.transform.SetParent(parent,false);else SceneManager.MoveGameObjectToScene(obj,preview);var rect=(RectTransform)obj.transform;Bounds(rect,x,y,x1,y1);return rect;}
    }
}
