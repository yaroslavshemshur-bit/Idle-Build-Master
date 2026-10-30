using System;
using System.Collections.Generic;
using System.IO;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Editor.UI
{
    public static class WorldScreenBuilder
    {
        const string Root="Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab";
        const string Folder="Assets/Project/Prefabs/UI/World/",Art="Assets/Project/Art/UI/World/";
        static WorldScreenCatalog c;
        [Serializable] sealed class Manifest{public Entry[] sprites;}
        [Serializable] sealed class Entry{public string file;public int width,height;public float[] unityBorderLeftBottomRightTop;}
        [MenuItem("IBM/UI/Build World Screen")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before building World.");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.isDirty)throw new InvalidOperationException("Save scene first.");
            var root=PrefabUtility.LoadPrefabContents(Root);
            try{Attach(root.GetComponentInChildren<HeroScreenView>(true));PrefabUtility.SaveAsPrefabAsset(root,Root);}
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();if(scene.path=="Assets/Scenes/HeroScreen.unity")EditorSceneManager.OpenScene(scene.path);
            Debug.Log("WORLD_BUILD_COMPLETE");
        }
        public static void Attach(HeroScreenView hero)
        {
            Directory.CreateDirectory(Folder);Directory.CreateDirectory(Art);AssetDatabase.Refresh();
            const string path="Assets/Project/Content/Authoring/Presentation/WorldScreenCatalog.asset";
            c=AssetDatabase.LoadAssetAtPath<WorldScreenCatalog>(path);
            if(c==null){c=ScriptableObject.CreateInstance<WorldScreenCatalog>();AssetDatabase.CreateAsset(c,path);}
            c.shared=hero.GetComponent<HeroScreenPresenter>().catalog;
            var art=new List<WorldScreenCatalog.Art>();
            foreach(var e in JsonUtility.FromJson<Manifest>(File.ReadAllText(Art+"sprites.json")).sprites)
            {
                string png=Art+e.file;AssetDatabase.ImportAsset(png);
                var importer=(TextureImporter)AssetImporter.GetAtPath(png);var b=e.unityBorderLeftBottomRightTop;
                if(b.Length!=4||b[0]+b[2]>=e.width||b[1]+b[3]>=e.height)throw new InvalidOperationException("Invalid nine-slice: "+png);
                importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
                importer.spritePixelsPerUnit=100;importer.spriteBorder=new Vector4(b[0],b[1],b[2],b[3]);
                importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.filterMode=FilterMode.Bilinear;importer.wrapMode=TextureWrapMode.Clamp;importer.maxTextureSize=2048;
                var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);settings.spriteMeshType=SpriteMeshType.FullRect;importer.SetTextureSettings(settings);importer.SaveAndReimport();
                art.Add(new WorldScreenCatalog.Art{id=Path.GetFileNameWithoutExtension(e.file),sprite=AssetDatabase.LoadAssetAtPath<Sprite>(png)});
            }
            // Reuse the existing real Location 1 battlefield illustration, never a full UI mockup.
            art.Add(new WorldScreenCatalog.Art{id="location-01",sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Project/Art/UI/HeroScreen/GreenFields.png")});
            foreach(var iconEntry in hero.equipment.catalog.itemIcons)if(iconEntry.sprite!=null)art.Add(new WorldScreenCatalog.Art{id=iconEntry.id,sprite=iconEntry.sprite});
            art.Add(new WorldScreenCatalog.Art{id="world.lock",sprite=hero.reset.catalog.IconFor("lock")});
            foreach(var entry in c.shared.entries)if(entry.sprite!=null)art.Add(new WorldScreenCatalog.Art{id=entry.id,sprite=entry.sprite});
            // UI portraits and landscape crops are independent of shared battle art.
            foreach(var entry in c.art)
                if(entry.id!=null&&(entry.id.StartsWith("portrait.",StringComparison.Ordinal)||entry.id.StartsWith("location.thumbnail.",StringComparison.Ordinal)||entry.id.StartsWith("location.stage.",StringComparison.Ordinal)))
                {
                    art.RemoveAll(e=>e.id==entry.id);
                    art.Add(entry);
                }
            c.art=art.ToArray();EditorUtility.SetDirty(c);
            var location=BuildRow(false);var stage=BuildRow(true);var icon=BuildIcon();
            var root=Node("World",null,0,.097f,1,c.shared.panelTop);Skin(root,"panel_cream").raycastTarget=true;
            var p=root.gameObject.AddComponent<WorldScreenPresenter>();p.catalog=c;p.locationPrefab=location;p.stagePrefab=stage;p.iconPrefab=icon;
            var header=Node("Header",root,0,.875f,1,1);Skin(header,"owner.header");
            p.back=Button(Node("Back",header,.02f,.12f,.14f,.88f),"owner.mode");Caption(p.back.transform,"‹",46,Color.white);
            p.title=Label("Title",header,38,Color.white,.17f,.39f,.86f,.96f);p.title.font=c.shared.font;
            p.subtitle=Label("Subtitle",header,28,new Color(.65f,.88f,1),.17f,.02f,.86f,.42f);
            p.close=Button(Node("Close",header,.875f,.12f,.98f,.88f),"owner.red");Caption(p.close.transform,"×",48,Color.white);
            var lp=Node("LocationsPage",root,0,.055f,1,.87f);p.locationsPage=lp.gameObject;
            p.locationsScroll=Scroll("Locations",lp,.02f,.02f,.99f,.99f);Vertical(p.locationsScroll.content,10,12);
            var sp=Node("StagesPage",root,0,.055f,1,.87f);p.stagesPage=sp.gameObject;
            p.detailsScroll=Scroll("StagesAndDetails",sp,.015f,0,.995f,1);var content=p.detailsScroll.content;Vertical(content,8,10);
            p.summary=Block("CurrentAndAccess",content,29,52);
            p.stagesScroll=Scroll("StageList",content,0,0,1,1);p.stagesScroll.gameObject.AddComponent<LayoutElement>().preferredHeight=c.stageHeight*3+c.spacing*2;
            Vertical(p.stagesScroll.content,c.spacing,0);
            var detail=Node("SelectedStage",content);Skin(detail,"panel_cream");Vertical(detail,6,12);
            var heading=Node("Heading",detail);Skin(heading,"header_blue");heading.gameObject.AddComponent<LayoutElement>().preferredHeight=54;
            p.detailsTitle=Label("Title",heading,32,Color.white,.02f,.02f,.98f,.98f);
            var columns=Node("EnemiesAndFinds",detail);columns.gameObject.AddComponent<LayoutElement>().preferredHeight=180;
            var enemy=Node("Enemies",columns,0,0,.49f,1);var finds=Node("Finds",columns,.51f,0,1,1);
            Skin(Node("Divider",columns,.497f,.04f,.503f,.97f),"divider_vertical");
            p.enemiesTitle=Label("Title",enemy,29,c.shared.ink,0,.76f,1,1);p.findsTitle=Label("Title",finds,29,c.shared.ink,0,.76f,1,1);
            p.enemiesRoot=Node("Icons",enemy,0,0,1,.75f);Horizontal(p.enemiesRoot);
            p.findsRoot=Node("Icons",finds,0,0,1,.75f);Horizontal(p.findsRoot);
            p.farm=Button(Node("FarmHere",content),"button_gold_wide");p.farm.gameObject.AddComponent<LayoutElement>().preferredHeight=90;p.farmGuard=p.farm.GetComponent<ResetPurchaseGuard>();
            p.farmText=Caption(p.farm.transform,"",37,c.shared.ink);
            p.message=Block("ActionReason",content,28,84);
            p.previewNote=Label("PreviewNote",root,26,c.shared.ink,.04f,.006f,.96f,.05f);p.previewNote.alignment=TextAlignmentOptions.Center;
            p.back.gameObject.SetActive(false);sp.gameObject.SetActive(false);
            PrefabUtility.SaveAsPrefabAssetAndConnect(lp.gameObject,Folder+"WorldLocations.prefab",InteractionMode.AutomatedAction);
            PrefabUtility.SaveAsPrefabAssetAndConnect(sp.gameObject,Folder+"WorldStages.prefab",InteractionMode.AutomatedAction);
            root.gameObject.SetActive(false);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+"WorldPanel.prefab");UnityEngine.Object.DestroyImmediate(root.gameObject);
            var old=hero.transform.Find("World");if(old!=null)UnityEngine.Object.DestroyImmediate(old.gameObject);
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,hero.transform);instance.name="World";instance.SetActive(false);hero.world=instance.GetComponent<WorldScreenPresenter>();
            EditorUtility.SetDirty(hero);
        }
        static WorldRowView BuildRow(bool stage)
        {
            var root=Node(stage?"WorldStageRow":"WorldLocationCard",null);root.sizeDelta=new Vector2(1100,stage?c.stageHeight:c.locationHeight);
            root.gameObject.AddComponent<LayoutElement>().preferredHeight=stage?c.stageHeight:c.locationHeight;
            var row=root.gameObject.AddComponent<WorldRowView>();row.background=Skin(root,stage?"stage_row":"location_row");
            row.selection=Skin(Node("Selection",root),"stage_row");row.selection.color=c.selected;row.selection.gameObject.SetActive(false);
            // A narrow colored outline sits behind the inner content rather than covering text.
            var inset=Node("Inner",root,.006f,.035f,.994f,.965f);row.background=Skin(inset,stage?"stage_row":"location_row");
            var socket=Node("Thumbnail",inset,.015f,.09f,.27f,.91f);Skin(socket,stage?"stage_thumbnail_socket":"location_thumbnail_socket");
            row.illustration=Skin(Node("Image",socket,.06f,.08f,.94f,.92f),null);row.illustration.type=Image.Type.Simple;row.illustration.preserveAspect=true;
            row.marker=Skin(Node("AccessOrBoss",socket,.32f,.15f,.68f,.85f),"world.lock");row.marker.type=Image.Type.Simple;row.marker.preserveAspect=true;
            row.title=Label("Title",inset,stage?34:36,c.shared.ink,.29f,.57f,.78f,.96f);row.title.font=c.shared.font;
            row.status=Label("Status",inset,28,c.shared.ink,.29f,.30f,.97f,.59f);
            row.description=Label("Progress",inset,27,c.shared.ink,.29f,stage?.03f:.14f,stage?.85f:.72f,stage?.32f:.36f);
            row.action=Button(Node("Action",inset,stage?.86f:.75f,stage?.08f:.04f,.985f,stage?.92f:.35f),stage?null:"button_gold");
            if(stage)row.action.image.color=Color.clear;
            row.actionText=Caption(row.action.transform,stage?"›":"",stage?23:30,c.shared.ink);row.guard=row.action.GetComponent<ResetPurchaseGuard>();
            if(stage)
            {
                // Whole row is a browse target; it never issues a gameplay command.
                var r=(RectTransform)row.action.transform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
                row.actionText.rectTransform.anchorMin=new Vector2(.84f,.08f);row.actionText.rectTransform.anchorMax=new Vector2(.98f,.92f);
            }
            else
            {
                var track=Node("ProgressTrack",inset,.29f,.025f,.72f,.09f);Skin(track,"button_disabled");
                row.progress=Skin(Node("Fill",track),"button_gold");row.progress.type=Image.Type.Filled;row.progress.fillMethod=Image.FillMethod.Horizontal;
            }
            var asset=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+(stage?"WorldStageRow.prefab":"WorldLocationCard.prefab"));UnityEngine.Object.DestroyImmediate(root.gameObject);return asset.GetComponent<WorldRowView>();
        }
        static WorldDetailIcon BuildIcon()
        {
            var root=Node("WorldDetailIcon",null);root.sizeDelta=new Vector2(150,132);var layout=root.gameObject.AddComponent<LayoutElement>();layout.flexibleWidth=1;layout.minWidth=100;
            var view=root.gameObject.AddComponent<WorldDetailIcon>();var socket=Node("Socket",root,.23f,.33f,.77f,1);Skin(socket,"item_socket");
            view.icon=Skin(Node("Icon",socket,.10f,.1f,.90f,.9f),null);view.icon.type=Image.Type.Simple;view.icon.preserveAspect=true;
            view.caption=Label("Caption",root,24,c.shared.ink,.01f,0,.99f,.33f);view.caption.alignment=TextAlignmentOptions.Center;
            var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+"WorldDetailIcon.prefab");UnityEngine.Object.DestroyImmediate(root.gameObject);return prefab.GetComponent<WorldDetailIcon>();
        }
        static ScrollRect Scroll(string name,Transform parent,float x,float y,float x1,float y1)
        {
            var node=Node(name,parent,x,y,x1,y1);var scroll=node.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.vertical=true;
            scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=40;
            var viewport=Node("Viewport",node,0,0,.96f,1);viewport.gameObject.AddComponent<RectMask2D>();var hit=Skin(viewport,null);hit.color=Color.clear;hit.raycastTarget=true;
            var content=Node("Content",viewport,0,1,1,1);content.pivot=new Vector2(.5f,1);scroll.content=content;scroll.viewport=viewport;
            var track=Node("Scrollbar",node,.96f,0,1,1);var image=Skin(track,"button_disabled");image.color=new Color(.5f,.48f,.44f,.4f);image.raycastTarget=true;
            var bar=track.gameObject.AddComponent<Scrollbar>();bar.direction=Scrollbar.Direction.BottomToTop;
            var handle=Node("Handle",track);var knob=Skin(handle,"button_disabled");knob.raycastTarget=true;
            bar.handleRect=handle;bar.targetGraphic=knob;scroll.verticalScrollbar=bar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.Permanent;return scroll;
        }
        static void Vertical(RectTransform r,float spacing,int padding)
        {var g=r.gameObject.AddComponent<VerticalLayoutGroup>();g.spacing=spacing;g.padding=new RectOffset(padding,padding,padding,padding);g.childControlWidth=g.childControlHeight=true;g.childForceExpandWidth=true;g.childForceExpandHeight=false;r.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;}
        static void Horizontal(RectTransform r)
        {var g=r.gameObject.AddComponent<HorizontalLayoutGroup>();g.spacing=8;g.childControlWidth=g.childControlHeight=true;g.childForceExpandWidth=g.childForceExpandHeight=true;}
        static TMP_Text Block(string name,Transform parent,float size,float height)
        {var text=Label(name,parent,size,c.shared.ink);text.gameObject.AddComponent<LayoutElement>().preferredHeight=height;return text;}
        static TMP_Text Caption(Transform parent,string text,float size,Color color)
        {var label=Label("Caption",parent,size,color,.03f,.03f,.97f,.97f);label.text=text;label.alignment=TextAlignmentOptions.Center;return label;}
        static TMP_Text Label(string name,Transform parent,float size,Color color,float x=0,float y=0,float x1=1,float y1=1)
        {var text=Node(name,parent,x,y,x1,y1).gameObject.AddComponent<TextMeshProUGUI>();text.font=c.shared.bodyFont??c.shared.font;text.fontSize=size;text.color=color;text.textWrappingMode=TextWrappingModes.Normal;text.overflowMode=TextOverflowModes.Overflow;text.raycastTarget=false;return text;}
        static Button Button(RectTransform rect,string sprite)
        {var image=Skin(rect,sprite);image.raycastTarget=true;var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=image;rect.gameObject.AddComponent<ResetPurchaseGuard>();return button;}
        static Image Skin(RectTransform rect,string sprite)
        {var image=rect.gameObject.AddComponent<Image>();image.sprite=sprite==null?null:c.Sprite(sprite);image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=.72f;image.raycastTarget=false;return image;}
        static RectTransform Node(string name,Transform parent,float x=0,float y=0,float x1=1,float y1=1)
        {var obj=new GameObject(name,typeof(RectTransform));obj.transform.SetParent(parent,false);var r=(RectTransform)obj.transform;r.anchorMin=new Vector2(x,y);r.anchorMax=new Vector2(x1,y1);r.offsetMin=r.offsetMax=Vector2.zero;return r;}
    }
}
