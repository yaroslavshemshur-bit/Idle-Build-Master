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
    public static class CollectionsScreenBuilder
    {
        const string Root="Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab";
        const string Folder="Assets/Project/Prefabs/UI/Collections/";
        static CollectionsCatalog c;
        static HeroScreenCatalog Shared=>c.shared;
        [MenuItem("IBM/UI/Build Collections Screen")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before building.");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.isDirty)throw new InvalidOperationException("Save the scene first.");
            var root=PrefabUtility.LoadPrefabContents(Root);
            try{Attach(root.GetComponentInChildren<HeroScreenView>(true));PrefabUtility.SaveAsPrefabAsset(root,Root);}finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();if(scene.path=="Assets/Scenes/HeroScreen.unity")EditorSceneManager.OpenScene(scene.path);
        }
        public static void Attach(HeroScreenView hero)
        {
            Directory.CreateDirectory(Folder);const string path="Assets/Project/Content/Authoring/Presentation/CollectionsCatalog.asset";
            c=AssetDatabase.LoadAssetAtPath<CollectionsCatalog>(path);if(c==null){c=ScriptableObject.CreateInstance<CollectionsCatalog>();AssetDatabase.CreateAsset(c,path);}
            c.shared=AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>("Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset");
            string[] icons={"goblin","guard","guard","equipment","armor","dex","agi","vit"};
            var entries=new CollectionsCatalog.Entry[8];
            for(int i=0;i<8;i++){var id="C00"+(i+1);entries[i]=new CollectionsCatalog.Entry{id=id,icon=c.Icon(id)??Shared.Sprite(icons[i])};}
            c.entries=entries;
            var card=BuildCard();
            var root=Node("CollectionsPanel",null,0,.097f,1,Shared.panelTop);Skin(root,"owner.cream");
            var p=root.gameObject.AddComponent<CollectionsPanelPresenter>();p.catalog=c;p.cardPrefab=card;
            p.listRoot=Node("List",root);
            var header=Node("Header",p.listRoot,.025f,.885f,.54f,.998f);Skin(header,"owner.header");
            Icon("Icon",header,"collection",.015f,.04f,.23f,.96f);p.title=Text("Title",header,.24f,.04f,.98f,.96f,48,Color.white);
            p.completed=Text("Completed",p.listRoot,.57f,.895f,.98f,.985f,30,Shared.ink);p.completed.alignment=TextAlignmentOptions.Center;
            var summary=Node("ClaimedBonuses",p.listRoot,.025f,.704f,.975f,.88f);Skin(summary,"owner.gain");
            p.summaryTitle=Text("Title",summary,.025f,.56f,.62f,.98f,34,Shared.ink);
            p.summaryTitle.enableAutoSizing=true;p.summaryTitle.fontSizeMin=28;p.summaryTitle.fontSizeMax=34;
            p.allBonuses=Button("AllBonuses",summary,.65f,.56f,.985f,.98f,null);p.allBonuses.image.color=Color.clear;
            p.allBonusesText=Text("Caption",p.allBonuses.transform,.01f,0,.99f,1,30,new Color(.03f,.28f,.66f));p.allBonusesText.alignment=TextAlignmentOptions.Center;
            p.summary=Text("OnlyClaimedBonuses",summary,.025f,.03f,.975f,.57f,32,Shared.ink);p.summary.alignment=TextAlignmentOptions.Center;
            var filters=Node("Filters",p.listRoot,.03f,.625f,.97f,.69f);var group=filters.gameObject.AddComponent<HorizontalLayoutGroup>();group.spacing=12;group.childForceExpandWidth=true;group.childControlWidth=true;group.childControlHeight=true;
            p.filters=new Button[3];p.filterTexts=new TMP_Text[3];
            for(int i=0;i<3;i++){p.filters[i]=Button("Filter_"+i,filters,0,0,1,1,"owner.mode");p.filters[i].gameObject.AddComponent<LayoutElement>().flexibleWidth=1;p.filterTexts[i]=Text("Caption",p.filters[i].transform,.02f,.02f,.98f,.98f,34,Shared.ink);p.filterTexts[i].alignment=TextAlignmentOptions.Center;}
            p.scroll=Scroll("CollectionsList",p.listRoot,.025f,.115f,.98f,.612f,out var content);
            var layout=content.gameObject.AddComponent<VerticalLayoutGroup>();layout.spacing=c.rowSpacing;layout.childControlWidth=true;layout.childControlHeight=true;layout.childForceExpandWidth=true;layout.childForceExpandHeight=false;layout.padding=new RectOffset(0,0,3,8);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            p.empty=Text("Empty",p.scroll.viewport,.04f,.45f,.96f,.8f,34,Shared.ink);
            p.clearFilter=Button("ClearFilter",p.scroll.viewport,.22f,.22f,.78f,.4f,"owner.mode");Text("Caption",p.clearFilter.transform,.02f,0,.98f,1,32,Shared.ink).alignment=TextAlignmentOptions.Center;
            p.footer=Text("PersistenceNote",p.listRoot,.035f,.005f,.56f,.105f,26,Shared.ink);
            p.claimAll=Button("ClaimAll",p.listRoot,.58f,.012f,.975f,.10f,"owner.gold");p.claimAllText=Text("Caption",p.claimAll.transform,.025f,.02f,.975f,.98f,38,Shared.ink);p.claimAllText.alignment=TextAlignmentOptions.Center;
            p.detailRoot=Node("Details",root);
            p.back=Button("Back",p.detailRoot,.025f,.895f,.23f,.985f,"owner.mode");p.backText=Text("Caption",p.back.transform,.02f,0,.98f,1,32,Shared.ink);p.backText.alignment=TextAlignmentOptions.Center;
            p.detailTitle=Text("DetailTitle",p.detailRoot,.25f,.88f,.97f,.99f,40,Shared.ink);
            p.detailTitle.enableAutoSizing=true;p.detailTitle.fontSizeMin=30;p.detailTitle.fontSizeMax=40;
            p.detailScroll=Scroll("DetailScroll",p.detailRoot,.035f,.125f,.98f,.87f,out var detailContent);
            var details=detailContent.gameObject.AddComponent<VerticalLayoutGroup>();details.childControlWidth=true;details.childControlHeight=true;details.childForceExpandHeight=false;details.childForceExpandWidth=true;
            detailContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            p.detailBody=Text("Body",detailContent,0,0,1,1,32,Shared.ink);p.detailBody.alignment=TextAlignmentOptions.TopLeft;
            p.source=Button("Source",p.detailRoot,.035f,.015f,.48f,.105f,"owner.mode");p.sourceText=Text("Caption",p.source.transform,.02f,0,.98f,1,32,Shared.ink);p.sourceText.alignment=TextAlignmentOptions.Center;
            p.detailAction=Button("Claim",p.detailRoot,.51f,.015f,.975f,.105f,"owner.gold");p.detailActionText=Text("Caption",p.detailAction.transform,.02f,0,.98f,1,32,Shared.ink);p.detailActionText.alignment=TextAlignmentOptions.Center;
            p.detailRoot.gameObject.SetActive(false);EditorUtility.SetDirty(c);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+"CollectionsPanel.prefab");UnityEngine.Object.DestroyImmediate(root.gameObject);
            var old=hero.transform.Find("CollectionsPanel");if(old!=null)UnityEngine.Object.DestroyImmediate(old.gameObject);
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,hero.transform);instance.name="CollectionsPanel";hero.collections=instance.GetComponent<CollectionsPanelPresenter>();instance.SetActive(false);
        }
        static CollectionCardView BuildCard()
        {
            var root=Node("CollectionCard",null);root.sizeDelta=new Vector2(1124,c.rowHeight);Skin(root,"owner.gain");root.gameObject.AddComponent<LayoutElement>().preferredHeight=c.rowHeight;
            var row=root.gameObject.AddComponent<CollectionCardView>();
            row.inspect=Button("Inspect",root,0,0,1,1,null);row.inspect.image.color=Color.clear;
            var socket=Node("IconSocket",root,.012f,.10f,.155f,.9f);Skin(socket,"owner.mode");row.icon=Icon("Icon",socket,"goblin",.06f,.05f,.94f,.95f);
            row.title=Text("Title",root,.174f,.68f,.755f,.975f,38,Shared.ink);
            row.state=Text("EarnedAndClaimed",root,.174f,.30f,.60f,.69f,28,new Color(.29f,.28f,.4f));
            var bar=Node("Progress",root,.174f,.09f,.59f,.27f);var background=Skin(bar,null);background.color=new Color(.12f,.16f,.22f);
            background.sprite=Shared.button;
            row.fill=Skin(Node("Fill",bar),null);row.fill.sprite=Shared.button;row.fill.type=Image.Type.Filled;row.fill.fillMethod=Image.FillMethod.Horizontal;row.fill.fillOrigin=0;
            row.progress=Text("Counter",bar,.02f,0,.98f,1,27,Color.white);row.progress.alignment=TextAlignmentOptions.Center;
            row.reward=Text("Reward",root,.62f,.06f,.985f,.69f,29,Shared.ink);row.reward.alignment=TextAlignmentOptions.MidlineLeft;
            row.claim=Button("Claim",root,.77f,.70f,.985f,.97f,"owner.gold");row.claimText=Text("Caption",row.claim.transform,.02f,0,.98f,1,32,Shared.ink);row.claimText.alignment=TextAlignmentOptions.Center;
            var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+"CollectionCard.prefab");UnityEngine.Object.DestroyImmediate(root.gameObject);return prefab.GetComponent<CollectionCardView>();
        }
        static ScrollRect Scroll(string name,Transform parent,float x0,float y0,float x1,float y1,out RectTransform content)
        {
            var root=Node(name,parent,x0,y0,x1,y1);var scroll=root.gameObject.AddComponent<ScrollRect>();
            var viewport=Node("Viewport",root,0,0,1,1);viewport.offsetMax=new Vector2(-34,0);viewport.gameObject.AddComponent<RectMask2D>();var hit=Skin(viewport,null);hit.color=Color.clear;hit.raycastTarget=true;
            content=Node("Content",viewport,0,1,1,1);content.pivot=new Vector2(.5f,1);scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=38;
            var track=Node("Scrollbar",root,1,0,1,1);track.pivot=new Vector2(1,.5f);track.sizeDelta=new Vector2(48,0);var trackHit=Skin(track,null);trackHit.color=Color.clear;trackHit.raycastTarget=true;
            var visual=Skin(Node("Track",track,.4f,0,.6f,1),null);visual.color=new Color(.35f,.26f,.19f,.22f);
            var bar=track.gameObject.AddComponent<Scrollbar>();bar.direction=Scrollbar.Direction.BottomToTop;
            var handle=Node("Handle",track);var handleHit=Skin(handle,null);handleHit.color=Color.clear;handleHit.raycastTarget=true;
            var knob=Skin(Node("Visual",handle,.4f,0,.6f,1),null);knob.color=new Color(.24f,.45f,.7f,.9f);bar.targetGraphic=knob;bar.handleRect=handle;
            scroll.verticalScrollbar=bar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.Permanent;return scroll;
        }
        static RectTransform Node(string name,Transform parent,float x0=0,float y0=0,float x1=1,float y1=1)
        {var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);var r=(RectTransform)go.transform;r.anchorMin=new Vector2(x0,y0);r.anchorMax=new Vector2(x1,y1);r.offsetMin=r.offsetMax=Vector2.zero;return r;}
        static Image Skin(RectTransform rect,string id)
        {var image=rect.gameObject.AddComponent<Image>();image.sprite=id==null?null:Shared.Sprite(id);image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=.72f;image.raycastTarget=false;return image;}
        static Image Icon(string name,Transform parent,string id,float x0,float y0,float x1,float y1)
        {var image=Skin(Node(name,parent,x0,y0,x1,y1),id);image.type=Image.Type.Simple;image.preserveAspect=true;return image;}
        static Button Button(string name,Transform parent,float x0,float y0,float x1,float y1,string id)
        {var r=Node(name,parent,x0,y0,x1,y1);var image=Skin(r,id);image.raycastTarget=true;var b=r.gameObject.AddComponent<Button>();b.targetGraphic=image;return b;}
        static TMP_Text Text(string name,Transform parent,float x0,float y0,float x1,float y1,float size,Color color)
        {var t=Node(name,parent,x0,y0,x1,y1).gameObject.AddComponent<TextMeshProUGUI>();t.font=Shared.bodyFont??Shared.font;t.fontSize=size;t.color=color;t.textWrappingMode=TextWrappingModes.Normal;t.overflowMode=TextOverflowModes.Overflow;t.raycastTarget=false;t.alignment=TextAlignmentOptions.MidlineLeft;return t;}
    }
}
