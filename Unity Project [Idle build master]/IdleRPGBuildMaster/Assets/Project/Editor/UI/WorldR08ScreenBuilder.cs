using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace IBM.Editor.UI
{
    // Approved R08 v6. Replaces only the World child and its own nested assets.
    public static class WorldR08ScreenBuilder
    {
        const string Folder="Assets/Project/Prefabs/UI/World/",Art="Assets/Project/Art/UI/";
        static WorldScreenCatalog c;
        static Scene preview;
        public static void Attach(HeroScreenView hero,WorldScreenCatalog catalog)
        {
            c=catalog;preview=EditorSceneManager.NewPreviewScene();
            try{BuildScreen(hero);}finally{EditorSceneManager.ClosePreviewScene(preview);}
        }
        static void BuildScreen(HeroScreenView hero)
        {
            WorldR08PrefabBuilder.Build();c.stageHeight=126;c.locationHeight=260;c.spacing=8;
            c.current=new Color(1,.90f,.68f);c.locked=new Color(.86f,.86f,.88f);
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(WorldR08PrefabBuilder.Folder+"WorldLocationCardLayout.prefab");
            var row=(GameObject)PrefabUtility.InstantiatePrefab(source,preview);var location=PrefabUtility.SaveAsPrefabAsset(row,Folder+"WorldLocationCard.prefab").GetComponent<WorldRowView>();Object.DestroyImmediate(row);
            var stage=StageRow();var icon=AssetDatabase.LoadAssetAtPath<GameObject>(WorldR08PrefabBuilder.Folder+"WorldDetailIcon.prefab").GetComponent<WorldDetailIcon>();
            var root=Node("World",null,0,.097f,1,.525f);Skin(root,"HeroScreen/Owner/Bottom_Back_Simple.png").raycastTarget=true;
            var p=root.gameObject.AddComponent<WorldScreenPresenter>();p.catalog=c;p.locationPrefab=location;p.stagePrefab=stage;p.iconPrefab=icon;
            var header=Node("Header",root,.03f,.875f,.52f,1);Skin(header,"HeroScreen/Owner/Плашка_название_нижней_панели.png");
            p.title=Label("Title",header,60,Color.white,.25f,.1f,.95f,.9f);
            p.subtitle=Label("Subtitle",root,36,c.shared.ink,.035f,.825f,.75f,.87f);p.subtitle.font=c.shared.font;
            var back=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(WorldR08PrefabBuilder.Folder+"WorldBackButton.prefab"),root);
            back.name="Back";Bounds((RectTransform)back.transform,.77f,.89f,.85f,.98f);p.back=back.GetComponent<Button>();
            p.close=Button(Node("Close",root,.875f,.89f,.975f,.98f),"Settings/Owner/settings_close_red_base.png");
            p.close.image.type=Image.Type.Simple;p.close.image.preserveAspect=true;
            var cross=Skin(Node("Cross",p.close.transform,.20f,.20f,.80f,.80f),"Settings/Owner/settings_close_cross.png");cross.type=Image.Type.Simple;cross.preserveAspect=true;
            var lp=Node("LocationsPage",root,0,.055f,1,.82f);p.locationsPage=lp.gameObject;
            p.locationsScroll=Scroll("Locations",lp);Vertical(p.locationsScroll.content,10,18);
            p.locationsScroll.content.GetComponent<VerticalLayoutGroup>().padding=new RectOffset(30,30,18,18);
            var sp=Node("StagesPage",root,0,.055f,1,.82f);p.stagesPage=sp.gameObject;
            p.detailsScroll=Scroll("StagesAndDetails",sp);Vertical(p.detailsScroll.content,8,10);
            p.detailsScroll.content.GetComponent<VerticalLayoutGroup>().padding=new RectOffset(30,30,10,10);
            var content=p.detailsScroll.content;
            var summary=Node("CurrentAndAccess",content);summary.gameObject.AddComponent<LayoutElement>().preferredHeight=38;
            p.summary=Label("Current",summary,30,c.shared.ink,0,0,.60f,1);
            p.accessibleSummary=Label("Accessible",summary,30,c.shared.ink,.62f,0,1,1);p.accessibleSummary.alignment=TextAlignmentOptions.MidlineRight;
            p.stagesScroll=Scroll("StageList",content);p.stagesScroll.gameObject.AddComponent<LayoutElement>().preferredHeight=394;
            Vertical(p.stagesScroll.content,8,0);
            var detail=Node("SelectedStage",content);Skin(detail,"World/details_panel_with_header.png");detail.gameObject.AddComponent<LayoutElement>().preferredHeight=388;
            p.detailsTitle=Label("SelectedStageTitle",detail,34,Color.white,.025f,.846f,.975f,.99f);p.detailsTitle.font=c.shared.font;
            p.enemiesTitle=Label("EnemiesTitle",detail,32,c.shared.ink,.03f,.72f,.49f,.82f);p.enemiesTitle.font=c.shared.font;
            p.findsTitle=Label("FindsTitle",detail,32,c.shared.ink,.53f,.72f,.97f,.82f);p.findsTitle.font=c.shared.font;
            p.enemiesRoot=Node("Enemies",detail,.03f,.33f,.49f,.70f);Horizontal(p.enemiesRoot);
            p.findsRoot=Node("Finds",detail,.53f,.33f,.97f,.70f);Horizontal(p.findsRoot);
            Skin(Node("Divider",detail,.497f,.32f,.501f,.81f),"World/divider_vertical.png");
            p.farm=Button(Node("FarmHere",detail,.025f,.095f,.975f,.295f),"World/button_gold_wide.png");p.farmGuard=p.farm.GetComponent<ResetPurchaseGuard>();
            p.farmText=Label("Caption",(RectTransform)p.farm.transform,39,c.shared.ink,.035f,.08f,.965f,.92f);p.farmText.font=c.shared.font;p.farmText.alignment=TextAlignmentOptions.Center;
            p.message=Label("ActionReason",detail,26,c.shared.ink,.04f,.01f,.96f,.10f);p.message.alignment=TextAlignmentOptions.Center;
            p.previewNote=Label("PreviewNote",root,27,c.shared.ink,.04f,.006f,.96f,.05f);p.previewNote.alignment=TextAlignmentOptions.Center;
            p.back.gameObject.SetActive(false);sp.gameObject.SetActive(false);
            PrefabUtility.SaveAsPrefabAssetAndConnect(lp.gameObject,Folder+"WorldLocations.prefab",InteractionMode.AutomatedAction);
            PrefabUtility.SaveAsPrefabAssetAndConnect(sp.gameObject,Folder+"WorldStages.prefab",InteractionMode.AutomatedAction);
            root.gameObject.SetActive(false);var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+"WorldPanel.prefab");Object.DestroyImmediate(root.gameObject);
            var old=hero.transform.Find("World");int index=old!=null?old.GetSiblingIndex():hero.transform.childCount;
            if(old!=null)Object.DestroyImmediate(old.gameObject);
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,hero.transform);instance.name="World";instance.transform.SetSiblingIndex(index);instance.SetActive(false);hero.world=instance.GetComponent<WorldScreenPresenter>();
            EditorUtility.SetDirty(hero);EditorUtility.SetDirty(c);AssetDatabase.SaveAssetIfDirty(c);
        }
        static WorldRowView StageRow()
        {
            var root=Node("WorldStageRow",null);root.sizeDelta=new Vector2(1120,126);root.gameObject.AddComponent<LayoutElement>().preferredHeight=126;
            var row=root.gameObject.AddComponent<WorldRowView>();
            row.selection=Round(Node("SelectionOutline",root),new Color(.13f,.55f,.88f),24);row.selection.gameObject.SetActive(false);
            row.background=Skin(Inset("Body",root,3),"World/stage_row.png");
            var mask=Node("ThumbnailMask",root,.025f,.14f,.25f,.86f);Round(mask,Color.white,16);mask.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            row.illustration=Skin(Node("Image",mask),"LocationThumbnails/location_01_stage_thumbnail.png");row.illustration.type=Image.Type.Simple;
            row.thumbnailFit=row.illustration.gameObject.AddComponent<AspectRatioFitter>();row.thumbnailFit.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;row.thumbnailFit.aspectRatio=1.5f;
            row.marker=Skin(Node("AccessOrBoss",root,.10f,.28f,.17f,.76f),"ResetScreen/Owner/reset_lock_icon.png");row.marker.type=Image.Type.Simple;row.marker.preserveAspect=true;
            var pin=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(WorldR08PrefabBuilder.Folder+"WorldCurrentLocationMarker.prefab"),root);
            Bounds((RectTransform)pin.transform,.27f,.36f,.303f,.83f);row.currentMarker=pin.GetComponent<WorldNavigationSymbol>();pin.SetActive(false);
            row.title=Label("Title",root,39,c.shared.ink,.315f,.44f,.59f,.91f);row.title.font=c.shared.font;
            row.description=Label("Progress",root,25,c.shared.ink,.315f,.08f,.61f,.42f);
            var capsule=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(WorldR08PrefabBuilder.Folder+"WorldStatusCapsule.prefab"),root);
            Bounds((RectTransform)capsule.transform,.63f,.27f,.92f,.76f);row.statusBadge=capsule;row.badgeText=capsule.GetComponentInChildren<TMP_Text>(true);capsule.SetActive(false);
            row.status=Label("Status",root,30,c.shared.ink,.68f,.23f,.92f,.83f);row.status.font=c.shared.font;row.status.alignment=TextAlignmentOptions.MidlineLeft;
            var check=Skin(Node("CompletedCheck",root,.62f,.36f,.665f,.77f),"Settings/Owner/settings_connected_check.png");check.type=Image.Type.Simple;check.preserveAspect=true;row.completedMark=check.gameObject;check.gameObject.SetActive(false);
            row.action=Button(Node("Browse",root),null);row.action.image.color=Color.clear;row.guard=row.action.GetComponent<ResetPurchaseGuard>();
            row.actionText=Label("Chevron",(RectTransform)row.action.transform,52,c.shared.ink,.94f,.18f,.98f,.85f);row.actionText.text="›";row.actionText.alignment=TextAlignmentOptions.Center;
            var asset=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+"WorldStageRow.prefab");Object.DestroyImmediate(root.gameObject);return asset.GetComponent<WorldRowView>();
        }
        static void Bounds(RectTransform r,float x,float y,float x1,float y1){r.anchorMin=new Vector2(x,y);r.anchorMax=new Vector2(x1,y1);r.offsetMin=r.offsetMax=Vector2.zero;}
        static RectTransform Node(string name,Transform parent,float x=0,float y=0,float x1=1,float y1=1){var go=new GameObject(name,typeof(RectTransform));if(parent!=null)go.transform.SetParent(parent,false);else SceneManager.MoveGameObjectToScene(go,preview);var r=(RectTransform)go.transform;Bounds(r,x,y,x1,y1);return r;}
        static RectTransform Inset(string name,RectTransform parent,float n){var r=Node(name,parent);r.offsetMin=Vector2.one*n;r.offsetMax=-Vector2.one*n;return r;}
        static Image Skin(RectTransform r,string file){var i=r.gameObject.AddComponent<Image>();i.sprite=file==null?null:AssetDatabase.LoadAssetAtPath<Sprite>(Art+file);i.type=Image.Type.Sliced;i.pixelsPerUnitMultiplier=.72f;i.raycastTarget=false;return i;}
        static UiRoundedPanel Round(RectTransform r,Color color,float radius){var i=r.gameObject.AddComponent<UiRoundedPanel>();i.palette=UiPanelPalette.Custom;i.color=color;i.radius=radius;i.raycastTarget=false;return i;}
        static Button Button(RectTransform r,string file){var i=Skin(r,file);i.raycastTarget=true;var b=r.gameObject.AddComponent<Button>();b.targetGraphic=i;r.gameObject.AddComponent<ResetPurchaseGuard>();return b;}
        static TMP_Text Label(string name,RectTransform parent,float size,Color color,float x=0,float y=0,float x1=1,float y1=1){var t=Node(name,parent,x,y,x1,y1).gameObject.AddComponent<TextMeshProUGUI>();t.font=c.shared.bodyFont??c.shared.font;t.fontSize=size;t.color=color;t.textWrappingMode=TextWrappingModes.Normal;t.overflowMode=TextOverflowModes.Overflow;t.raycastTarget=false;return t;}
        static void Horizontal(RectTransform r){var g=r.gameObject.AddComponent<HorizontalLayoutGroup>();g.spacing=12;g.childAlignment=TextAnchor.UpperCenter;g.childControlWidth=g.childControlHeight=true;g.childForceExpandWidth=false;g.childForceExpandHeight=true;}
        static void Vertical(RectTransform r,float spacing,int padding){var g=r.gameObject.AddComponent<VerticalLayoutGroup>();g.padding=new RectOffset(padding,padding,padding,padding);g.spacing=spacing;g.childControlWidth=g.childControlHeight=true;g.childForceExpandWidth=true;g.childForceExpandHeight=false;r.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;}
        static ScrollRect Scroll(string name,Transform parent)
        {
            var r=Node(name,parent);var s=r.gameObject.AddComponent<ScrollRect>();s.horizontal=false;s.vertical=true;s.movementType=ScrollRect.MovementType.Clamped;s.scrollSensitivity=45;
            var viewport=Node("Viewport",r,0,0,.975f,1);viewport.gameObject.AddComponent<RectMask2D>();var hit=Skin(viewport,null);hit.color=Color.clear;hit.raycastTarget=true;
            var content=Node("Content",viewport,0,1,1,1);content.pivot=new Vector2(.5f,1);s.viewport=viewport;s.content=content;
            var track=Node("Scrollbar",r,.98f,0,.993f,1);var back=Round(track,new Color(.5f,.45f,.4f,.15f),6);back.raycastTarget=true;
            var bar=track.gameObject.AddComponent<Scrollbar>();bar.direction=Scrollbar.Direction.BottomToTop;var handle=Node("Handle",track);var fill=Round(handle,new Color(.5f,.45f,.4f,.8f),6);fill.raycastTarget=true;bar.handleRect=handle;bar.targetGraphic=fill;s.verticalScrollbar=bar;s.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.Permanent;return s;
        }
    }
}
