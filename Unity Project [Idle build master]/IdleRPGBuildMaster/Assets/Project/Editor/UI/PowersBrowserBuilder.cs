using System;
using System.IO;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Editor.UI
{
    public static class PowersBrowserBuilder
    {
        const string Root="Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab";
        const string Folder="Assets/Project/Prefabs/UI/PowersBrowser/";
        const string Content="Assets/Project/Content/Authoring/Presentation/";
        static PowersBrowserCatalog catalog;
        static HeroScreenCatalog Shared=>catalog.cardStyle.shared;
        [MenuItem("IBM/UI/Build Powers Browser")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before building Powers browser.");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.isDirty)throw new InvalidOperationException("Save the scene before building Powers browser.");
            var root=PrefabUtility.LoadPrefabContents(Root);
            try{Attach(root.GetComponentInChildren<HeroScreenView>(true));PrefabUtility.SaveAsPrefabAsset(root,Root);}
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();
            if(scene.path=="Assets/Scenes/HeroScreen.unity")EditorSceneManager.OpenScene(scene.path);
            Debug.Log("POWERS_BROWSER_BUILD_COMPLETE");
        }
        public static void Attach(HeroScreenView hero)
        {
            EnsureCatalog();Directory.CreateDirectory(Folder);
            catalog.cardPrefab=BuildCard();EditorUtility.SetDirty(catalog);
            var root=Node("PowersBrowserPanel",null,0,.097f,1,catalog.panelTop);
            var screen=root.gameObject.AddComponent<PowersBrowserPanelPresenter>();screen.catalog=catalog;
            Skin(root,Shared.Sprite("owner.cream"),.72f);
            screen.heading=Node("Header",root);Skin(screen.heading,Shared.Sprite("owner.header"),.72f);
            Icon("Lightning",screen.heading,Shared.Sprite("hud.lightning"),.025f,.07f,.23f,.93f);
            screen.title=Text("Title",screen.heading,.26f,.08f,.97f,.92f,50,Color.white);
            screen.close=Close(Node("Close",root));
            screen.tabs=Node("Tabs",root);
            screen.currentTab=Tab("CurrentRun",screen.tabs,out screen.currentText);
            screen.libraryTab=Tab("PowerDex",screen.tabs,out screen.libraryText);
            screen.listArea=Node("ListArea",root);Skin(screen.listArea,Shared.Sprite("owner.inset"),1.2f);
            screen.scroll=screen.listArea.gameObject.AddComponent<ScrollRect>();
            var viewport=Node("Viewport",screen.listArea);viewport.gameObject.AddComponent<RectMask2D>();
            var hit=Skin(viewport,null);hit.color=Color.clear;hit.raycastTarget=true;
            var content=Node("Content",viewport,0,1,1,1);content.pivot=new Vector2(.5f,1);
            screen.scroll.viewport=viewport;screen.scroll.content=content;screen.scroll.horizontal=false;screen.scroll.vertical=true;
            screen.scroll.movementType=ScrollRect.MovementType.Clamped;screen.scroll.scrollSensitivity=38;
            // Keep the artwork thin, but give both track and handle a real 48-unit hit rectangle.
            // Raycast padding alone does not expand Scrollbar's internal handle drag test.
            var track=Node("Scrollbar",screen.listArea);var back=Skin(track,null);back.color=Color.clear;
            Round(Node("TrackVisual",track,19f/48,0,29f/48,1),UiPanelPalette.Custom,new Color(.4f,.3f,.22f,.22f),5);
            var bar=track.gameObject.AddComponent<Scrollbar>();bar.direction=Scrollbar.Direction.BottomToTop;
            var handle=Node("Handle",track);var hitHandle=Skin(handle,null);hitHandle.color=Color.clear;hitHandle.raycastTarget=true;
            var knob=Round(Node("HandleVisual",handle,19f/48,0,29f/48,1),UiPanelPalette.Custom,new Color(.27f,.49f,.77f,.9f),5);
            bar.handleRect=handle;bar.targetGraphic=knob;back.raycastTarget=true;
            screen.scroll.verticalScrollbar=bar;screen.scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.Permanent;
            screen.empty=Text("Empty",viewport,.06f,.3f,.94f,.9f,34,catalog.cardStyle.ink);screen.empty.alignment=TextAlignmentOptions.Center;
            screen.Bind(null);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+"PowersBrowserPanel.prefab");UnityEngine.Object.DestroyImmediate(root.gameObject);
            var old=hero.transform.Find("PowersBrowserPanel");if(old!=null)UnityEngine.Object.DestroyImmediate(old.gameObject);
            var panel=(GameObject)PrefabUtility.InstantiatePrefab(prefab,hero.transform);panel.name="PowersBrowserPanel";
            hero.powersBrowser=panel.GetComponent<PowersBrowserPanelPresenter>();panel.SetActive(false);
        }
        static void EnsureCatalog()
        {
            var source=AssetDatabase.LoadAssetAtPath<PowerChoiceCatalog>(Content+"PowerChoiceCatalog.asset");
            if(source==null)throw new InvalidOperationException("Build Power Choice before Powers browser.");
            string path=Content+"PowersBrowserCatalog.asset";
            catalog=AssetDatabase.LoadAssetAtPath<PowersBrowserCatalog>(path);
            if(catalog==null){catalog=ScriptableObject.CreateInstance<PowersBrowserCatalog>();AssetDatabase.CreateAsset(catalog,path);}
            string stylePath=Content+"PowersBrowserCardStyle.asset";
            var style=AssetDatabase.LoadAssetAtPath<PowerChoiceCatalog>(stylePath);
            if(style==null){style=ScriptableObject.CreateInstance<PowerChoiceCatalog>();AssetDatabase.CreateAsset(style,stylePath);}
            style.shared=source.shared;style.ink=source.ink;
            style.skins=new PowerChoiceCatalog.Skin[source.skins.Length];
            for(int i=0;i<source.skins.Length;i++)
            {
                var skin=source.skins[i];style.skins[i]=new PowerChoiceCatalog.Skin{tier=skin.tier,cardBase=skin.cardBase,
                    iconSocket=skin.iconSocket,nameplate=skin.nameplate,description=skin.description,levelBadge=skin.levelBadge};
            }
            style.minimumCardHeight=220;style.cardPadding=14;style.cardGap=10;style.titleFontSize=38;style.bodyFontSize=32;style.levelFontSize=30;
            style.icons=new PowerChoiceCatalog.Icon[source.icons.Length+6];
            for(int i=0;i<source.icons.Length;i++)style.icons[i]=new PowerChoiceCatalog.Icon{id=source.icons[i].id,sprite=source.icons[i].sprite};
            string[] ids={"crystal","sword","heart","shield","boot","fire"};string[] sprites={"crystal","effect.Sword","effect.Heart","effect.Shield","effect.Boot","effect.Fire"};
            for(int i=0;i<ids.Length;i++)style.icons[source.icons.Length+i]=new PowerChoiceCatalog.Icon{id=ids[i],sprite=style.shared.Sprite(sprites[i])};
            PowersBrowserIntegrationBuilder.EnsurePresentation(style);
            catalog.cardStyle=style;ConfigureTabStyle(catalog);EditorUtility.SetDirty(style);EditorUtility.SetDirty(catalog);
        }
        static void ConfigureTabStyle(PowersBrowserCatalog target)
        {
            const string art="Assets/Project/Art/UI/Settings/Owner/";
            target.selectedTab=AssetDatabase.LoadAssetAtPath<Sprite>(art+"settings_segment_selected.png");
            target.unselectedTab=AssetDatabase.LoadAssetAtPath<Sprite>(art+"settings_segment_unselected.png");
            if(target.selectedTab==null||target.unselectedTab==null)throw new InvalidOperationException("Missing Settings segment artwork.");
            target.tabHeight=96;target.tabSpacing=18;
        }
        [MenuItem("IBM/UI/Apply R04 Powers Tabs")]
        public static void ApplyR04Tabs()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play first.");
            var target=AssetDatabase.LoadAssetAtPath<PowersBrowserCatalog>(Content+"PowersBrowserCatalog.asset");
            ConfigureTabStyle(target);EditorUtility.SetDirty(target);
            var root=PrefabUtility.LoadPrefabContents(Folder+"PowersBrowserPanel.prefab");
            try
            {
                var panel=root.GetComponent<PowersBrowserPanelPresenter>();panel.Refresh();
                PrefabUtility.SaveAsPrefabAsset(root,Folder+"PowersBrowserPanel.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssetIfDirty(target);
        }
        static PowerChoiceCardView BuildCard()
        {
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/PowerChoice/PowerChoiceCard.prefab");
            if(source==null)throw new InvalidOperationException("Missing reusable Power card prefab.");
            var root=(GameObject)PrefabUtility.InstantiatePrefab(source);root.name="PowerListCard";
            var view=root.GetComponent<PowerChoiceCardView>();view.browseMode=true;
            view.Bind(catalog.cardStyle,null);view.title.text=view.description.text=view.level.text="";
            view.icon.sprite=catalog.cardStyle.presentation.fallbackIcon;view.icon.enabled=true;
            float h=view.MeasureHeight(1124);((RectTransform)root.transform).sizeDelta=new Vector2(1124,h);view.Arrange(1124,h);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root,Folder+"PowerListCard.prefab");UnityEngine.Object.DestroyImmediate(root);
            return prefab.GetComponent<PowerChoiceCardView>();
        }
        static Button Tab(string name,Transform parent,out TMP_Text caption)
        {
            var r=Node(name,parent);var image=Skin(r,Shared.Sprite("owner.mode"),1);
            image.raycastTarget=true;var button=r.gameObject.AddComponent<Button>();button.targetGraphic=image;
            caption=Text("Caption",r,.025f,.08f,.975f,.92f,34,catalog.cardStyle.ink);caption.alignment=TextAlignmentOptions.Center;
            caption.enableAutoSizing=true;caption.fontSizeMin=22;caption.fontSizeMax=34;caption.textWrappingMode=TextWrappingModes.NoWrap;return button;
        }
        static Button Close(RectTransform rect)
        {
            var image=Round(rect,UiPanelPalette.Red,Color.white,18);image.raycastTarget=true;
            var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=image;
            var text=Text("Cross",rect,.1f,.04f,.9f,.96f,52,Color.white);text.text="×";text.alignment=TextAlignmentOptions.Center;return button;
        }
        static RectTransform Node(string name,Transform parent,float x0=0,float y0=0,float x1=1,float y1=1)
        {var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);var r=(RectTransform)go.transform;r.anchorMin=new Vector2(x0,y0);r.anchorMax=new Vector2(x1,y1);r.offsetMin=r.offsetMax=Vector2.zero;return r;}
        static Image Skin(RectTransform rect,Sprite sprite,float multiplier=1.4f)
        {var image=rect.gameObject.AddComponent<Image>();image.sprite=sprite;image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=multiplier;image.raycastTarget=false;return image;}
        static UiRoundedPanel Round(RectTransform rect,UiPanelPalette palette,Color color,float radius)
        {var image=rect.gameObject.AddComponent<UiRoundedPanel>();image.SetPalette(palette);image.color=color;image.radius=radius;image.raycastTarget=false;return image;}
        static void Icon(string name,Transform parent,Sprite sprite,float x0,float y0,float x1,float y1)
        {var image=Skin(Node(name,parent,x0,y0,x1,y1),sprite);image.type=Image.Type.Simple;image.preserveAspect=true;}
        static TMP_Text Text(string name,Transform parent,float x0,float y0,float x1,float y1,float size,Color color)
        {var text=Node(name,parent,x0,y0,x1,y1).gameObject.AddComponent<TextMeshProUGUI>();text.font=Shared.font;text.fontSize=size;text.color=color;text.textWrappingMode=TextWrappingModes.Normal;text.overflowMode=TextOverflowModes.Overflow;text.raycastTarget=false;text.alignment=TextAlignmentOptions.MidlineLeft;return text;}
    }
}
