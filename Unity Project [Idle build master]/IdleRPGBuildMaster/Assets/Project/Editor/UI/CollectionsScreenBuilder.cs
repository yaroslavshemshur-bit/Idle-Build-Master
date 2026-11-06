using System;
using System.IO;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Editor.UI
{
    public static class CollectionsScreenBuilder
    {
        const string Root="Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab";
        const string Folder="Assets/Project/Prefabs/UI/Collections/";
        const string Art="Assets/Project/Art/UI/";
        static CollectionsCatalog c;
        static HeroScreenCatalog Shared=>c.shared;
        [MenuItem("IBM/UI/Build Collections Screen")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before building Collections.");
            // Work only in prefab contents; never save or reload the owner's active scene.
            var root=PrefabUtility.LoadPrefabContents(Root);
            try{Attach(root.GetComponentInChildren<HeroScreenView>(true));PrefabUtility.SaveAsPrefabAsset(root,Root);}finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssetIfDirty(c);Debug.Log("R07_COLLECTIONS_BUILD_COMPLETE");
        }
        public static void Attach(HeroScreenView hero)
        {
            Directory.CreateDirectory(Folder);const string path="Assets/Project/Content/Authoring/Presentation/CollectionsCatalog.asset";
            c=AssetDatabase.LoadAssetAtPath<CollectionsCatalog>(path);if(c==null){c=ScriptableObject.CreateInstance<CollectionsCatalog>();AssetDatabase.CreateAsset(c,path);}
            c.shared=AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>("Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset");
            PrepareVisuals();
            string[] icons={"goblin","guard","guard","equipment","armor","dex","agi","vit"};
            var entries=new CollectionsCatalog.Entry[8];
            for(int i=0;i<8;i++){var id="C00"+(i+1);var icon=c.Icon(id)??Shared.Sprite(icons[i]);entries[i]=new CollectionsCatalog.Entry{id=id,icon=icon,visiblePixels=VisiblePixels(icon)};}
            c.entries=entries;
            var card=BuildCard();var bonus=BuildBonus();var tier=BuildTier();
            var root=Node("CollectionsPanel",null);Skin(root,Shared.Sprite("owner.cream"),.72f);LowerWindowLayout.Window(root);
            var p=root.gameObject.AddComponent<CollectionsPanelPresenter>();p.catalog=c;p.cardPrefab=card;p.bonusPrefab=bonus;p.tierPrefab=tier;
            p.listRoot=Node("List",root);
            var header=Node("Header",p.listRoot,.03f,.875f,.55f,1);Skin(header,Shared.Sprite("owner.header"),.72f);
            Picture("Icon",header,Shared.Sprite("collection"),.015f,.04f,.23f,.96f);p.title=Text("Title",header,.24f,.04f,.98f,.96f,55,Color.white,true);
            var completed=Node("CompletedPlate",p.listRoot,.68f,.905f,.975f,.975f);Skin(completed,Shared.Sprite("owner.wallet"));
            p.completed=Text("Completed",completed,.03f,0,.97f,1,30,Color.white);p.completed.alignment=TextAlignmentOptions.Center;
            var summary=Node("ClaimedBonuses",p.listRoot);Skin(summary,c.panel,3);
            p.summaryTitle=Text("Title",summary,.02f,.72f,.98f,.99f,40,Shared.ink,true);
            p.bonusSubtitle=Text("ClaimedCaption",summary,.02f,.55f,.98f,.74f,30,Muted);
            p.bonusScroll=Horizontal("BonusScroll",summary,.015f,.055f,.985f,.555f,out p.bonusContent);
            p.bonusEmpty=Text("EmptyBonuses",p.bonusScroll.viewport,.02f,0,.98f,1,30,Muted);
            // Keep the existing detailed-bonus route serialized, outside the requested visual scope.
            p.allBonuses=Button("AllBonuses",summary,null);p.allBonusesText=Text("Caption",p.allBonuses.transform,0,0,1,1,30,Shared.ink);p.allBonuses.gameObject.SetActive(false);
            p.summary=Text("OnlyClaimedBonuses",summary,0,0,1,1,32,Shared.ink);p.summary.gameObject.SetActive(false);
            var filters=Node("Filters",p.listRoot);var filterLayout=filters.gameObject.AddComponent<HorizontalLayoutGroup>();filterLayout.spacing=14;filterLayout.childForceExpandWidth=true;filterLayout.childControlWidth=filterLayout.childControlHeight=true;
            filters.gameObject.SetActive(false);
            p.filters=new Button[3];p.filterTexts=new TMP_Text[3];
            for(int i=0;i<3;i++){p.filters[i]=Button("Filter_"+i,filters,c.normal);p.filters[i].gameObject.AddComponent<LayoutElement>().flexibleWidth=1;p.filterTexts[i]=Text("Caption",p.filters[i].transform,.03f,.04f,.97f,.96f,35,Shared.ink,true);p.filterTexts[i].alignment=TextAlignmentOptions.Center;}
            p.scroll=Scroll("CollectionsList",p.listRoot,out var content);Vertical(content,c.rowSpacing);
            p.empty=Text("Empty",p.scroll.viewport,.04f,.45f,.96f,.8f,34,Shared.ink);
            p.clearFilter=Button("ClearFilter",p.scroll.viewport,c.normal);LowerWindowLayout.Bounds((RectTransform)p.clearFilter.transform,.22f,.22f,.78f,.4f);Text("Caption",p.clearFilter.transform,.02f,0,.98f,1,32,Shared.ink).alignment=TextAlignmentOptions.Center;
            p.footer=Text("PersistenceNote",p.listRoot,0,0,1,1,30,Muted);
            p.footerInfo=Picture("FooterInfo",p.listRoot,c.info,0,0,1,1);
            p.claimAll=Button("ClaimAll",p.listRoot,Shared.Sprite("owner.gold"));p.claimAllText=Text("Caption",p.claimAll.transform,.025f,.02f,.975f,.98f,38,Shared.ink,true);p.claimAllText.alignment=TextAlignmentOptions.Center;
            p.detailRoot=Node("Details",root);
            var detailHeading=Node("R01Header",p.detailRoot,.03f,.875f,.78f,1);Skin(detailHeading,Shared.Sprite("owner.header"),.72f);
            Picture("R01Icon",detailHeading,Shared.Sprite("collection"),.02f,.04f,.18f,.96f);p.detailTitle=Text("DetailTitle",detailHeading,.20f,.04f,.98f,.96f,48,Color.white,true);
            p.back=Button("Back",p.detailRoot,c.normal);LowerWindowLayout.Bounds((RectTransform)p.back.transform,.8f,.895f,.975f,.985f);p.backText=Text("Caption",p.back.transform,.02f,0,.98f,1,36,Shared.ink,true);p.backText.alignment=TextAlignmentOptions.Center;
            p.detailScroll=Scroll("DetailScroll",p.detailRoot,out var detailContent);Skin(detailContent,c.panel,3);Vertical(detailContent,12,16);
            p.detailHeader=Node("Overview",detailContent);p.detailHeader.gameObject.AddComponent<LayoutElement>().preferredHeight=460;
            var socket=Node("IconSocket",p.detailHeader);Skin(socket,c.brown);p.detailIcon=Picture("Icon",socket,null,.045f,.045f,.955f,.955f);
            p.detailDescription=Text("Rule",p.detailHeader,0,0,1,1,38,Shared.ink);
            p.detailCounters=Text("LifetimeAndStages",p.detailHeader,0,0,1,1,32,Muted);
            p.detailProgress=Progress("Progress",p.detailHeader,out p.detailProgressText);
            p.detailReceivedTitle=Text("ReceivedHeading",p.detailHeader,0,0,1,1,38,Shared.ink,true);
            p.detailBonuses=Node("ReceivedBonuses",p.detailHeader);
            p.detailTierTitle=Text("TierHeading",detailContent,0,0,1,1,38,Shared.ink,true);p.detailTierTitle.gameObject.AddComponent<LayoutElement>().preferredHeight=56;
            p.detailTiers=Node("Tiers",detailContent);Vertical(p.detailTiers,0);
            p.detailNotes=Text("SourceAndNotes",detailContent,0,0,1,1,34,Muted);p.detailNotes.alignment=TextAlignmentOptions.TopLeft;
            p.detailBody=Text("BonusExplanation",detailContent,0,0,1,1,32,Shared.ink);p.detailBody.alignment=TextAlignmentOptions.TopLeft;p.detailBody.gameObject.SetActive(false);
            p.source=Button("Source",p.detailRoot,c.normal);p.sourceText=Text("Caption",p.source.transform,.02f,0,.98f,1,36,Shared.ink,true);p.sourceText.alignment=TextAlignmentOptions.Center;
            p.detailAction=Button("Claim",p.detailRoot,Shared.Sprite("owner.gold"));p.detailActionText=Text("Caption",p.detailAction.transform,.02f,0,.98f,1,36,Shared.ink,true);p.detailActionText.alignment=TextAlignmentOptions.Center;
            p.detailRoot.gameObject.SetActive(false);EditorUtility.SetDirty(c);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+"CollectionsPanel.prefab");UnityEngine.Object.DestroyImmediate(root.gameObject);
            var old=hero.transform.Find("CollectionsPanel");int sibling=old!=null?old.GetSiblingIndex():hero.transform.childCount;if(old!=null)UnityEngine.Object.DestroyImmediate(old.gameObject);
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,hero.transform);instance.name="CollectionsPanel";instance.transform.SetSiblingIndex(sibling);hero.collections=instance.GetComponent<CollectionsPanelPresenter>();instance.SetActive(false);
        }
        static readonly Color Muted=new Color(.31f,.33f,.46f);
        static CollectionCardView BuildCard()
        {
            var root=Node("CollectionCard",null);root.sizeDelta=new Vector2(1124,c.rowHeight);Skin(root,c.panel,3);root.gameObject.AddComponent<LayoutElement>().preferredHeight=c.rowHeight;
            var row=root.gameObject.AddComponent<CollectionCardView>();row.inspect=Button("Inspect",root,null);row.inspect.image.color=Color.clear;
            row.socket=Node("IconSocket",root);Skin(row.socket,c.brown);row.icon=Picture("Icon",row.socket,null,.045f,.045f,.955f,.955f);
            row.title=Text("Title",root,0,0,1,1,40,Shared.ink,true);row.state=Text("EarnedAndClaimed",root,0,0,1,1,32,Muted);
            row.check=Picture("Check",root,c.check,0,0,1,1);
            row.bar=Progress("Progress",root,out row.progress);
            row.rewardPanel=Node("RewardInset",root);var inset=Skin(row.rewardPanel,c.inset,1.8f);inset.color=new Color(.94f,.92f,.90f);
            row.rewardTitle=Text("RewardHeading",row.rewardPanel,0,0,1,1,32,Muted);
            row.rewardIcon=Picture("RewardIcon",row.rewardPanel,null,0,0,1,1);row.reward=Text("Reward",row.rewardPanel,0,0,1,1,36,Shared.ink,true);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+"CollectionCard.prefab");UnityEngine.Object.DestroyImmediate(root.gameObject);return prefab.GetComponent<CollectionCardView>();
        }
        static CollectionBonusView BuildBonus()
        {
            var root=Node("CollectionBonus",null);root.sizeDelta=new Vector2(340,104);Skin(root,c.inset,1.8f);var view=root.gameObject.AddComponent<CollectionBonusView>();view.layout=root.gameObject.AddComponent<LayoutElement>();view.layout.preferredHeight=104;view.layout.preferredWidth=340;
            view.icon=Picture("Icon",root,null,0,0,0,0);Fixed(view.icon.rectTransform,18,22,60,60);
            view.label=Text("Value",root,0,0,1,1,34,Shared.ink,true);view.label.textWrappingMode=TextWrappingModes.NoWrap;view.label.rectTransform.offsetMin=new Vector2(90,12);view.label.rectTransform.offsetMax=new Vector2(-18,-12);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+"CollectionBonus.prefab");UnityEngine.Object.DestroyImmediate(root.gameObject);return prefab.GetComponent<CollectionBonusView>();
        }
        static CollectionTierView BuildTier()
        {
            var root=Node("CollectionTier",null);root.sizeDelta=new Vector2(1100,104);var view=root.gameObject.AddComponent<CollectionTierView>();view.layout=root.gameObject.AddComponent<LayoutElement>();view.layout.preferredHeight=104;
            var divider=Skin(Node("Divider",root,0,.985f,1,1),null);divider.color=new Color(.49f,.40f,.35f,.18f);
            view.title=Text("Title",root,0,0,1,1,34,Shared.ink,true);view.reward=Text("Reward",root,0,0,1,1,32,Muted);view.state=Text("State",root,0,0,1,1,30,Muted);view.check=Picture("Check",root,c.check,0,0,1,1);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+"CollectionTier.prefab");UnityEngine.Object.DestroyImmediate(root.gameObject);return prefab.GetComponent<CollectionTierView>();
        }
        static CollectionProgressView Progress(string name,Transform parent,out TMP_Text counter)
        {
            var rect=Node(name,parent);Skin(rect,c.progressBack,.6f);var view=rect.gameObject.AddComponent<CollectionProgressView>();
            var inner=Node("Inner",rect);inner.offsetMin=new Vector2(6,6);inner.offsetMax=new Vector2(-6,-6);
            view.fill=Skin(Node("Fill",inner),c.progressBlue,.625f);
            counter=Text("Counter",rect,.02f,0,.98f,1,30,Color.white,true);counter.alignment=TextAlignmentOptions.Center;
            return view;
        }
        static void Vertical(RectTransform content,float spacing,int padding=0)
        {var g=content.gameObject.AddComponent<VerticalLayoutGroup>();g.spacing=spacing;g.padding=new RectOffset(padding,padding,padding,padding);g.childControlWidth=g.childControlHeight=true;g.childForceExpandWidth=true;g.childForceExpandHeight=false;content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;}
        static ScrollRect Horizontal(string name,Transform parent,float x0,float y0,float x1,float y1,out RectTransform content)
        {
            var root=Node(name,parent,x0,y0,x1,y1);var scroll=root.gameObject.AddComponent<ScrollRect>();scroll.horizontal=true;scroll.vertical=false;scroll.movementType=ScrollRect.MovementType.Clamped;
            var viewport=Node("Viewport",root);viewport.gameObject.AddComponent<RectMask2D>();var hit=Skin(viewport,null);hit.color=Color.clear;hit.raycastTarget=true;
            content=Node("Content",viewport,0,0,0,1);content.pivot=new Vector2(0,.5f);var g=content.gameObject.AddComponent<HorizontalLayoutGroup>();g.spacing=14;g.childControlWidth=g.childControlHeight=true;g.childForceExpandWidth=g.childForceExpandHeight=false;g.childAlignment=TextAnchor.MiddleLeft;
            content.gameObject.AddComponent<ContentSizeFitter>().horizontalFit=ContentSizeFitter.FitMode.PreferredSize;scroll.content=content;scroll.viewport=viewport;return scroll;
        }
        static ScrollRect Scroll(string name,Transform parent,out RectTransform content)
        {
            var root=Node(name,parent);var scroll=root.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=38;
            var viewport=Node("Viewport",root);viewport.offsetMax=new Vector2(-34,0);viewport.gameObject.AddComponent<RectMask2D>();var hit=Skin(viewport,null);hit.color=Color.clear;hit.raycastTarget=true;
            content=Node("Content",viewport,0,1,1,1);content.pivot=new Vector2(.5f,1);scroll.viewport=viewport;scroll.content=content;
            var track=Node("Scrollbar",root,1,0,1,1);track.pivot=new Vector2(1,.5f);track.sizeDelta=new Vector2(48,0);var trackHit=Skin(track,null);trackHit.color=Color.clear;trackHit.raycastTarget=true;
            var visual=Skin(Node("Track",track,.4f,0,.6f,1),null);visual.color=new Color(.35f,.26f,.19f,.22f);
            var bar=track.gameObject.AddComponent<Scrollbar>();bar.direction=Scrollbar.Direction.BottomToTop;
            var handle=Node("Handle",track);var handleHit=Skin(handle,null);handleHit.color=Color.clear;handleHit.raycastTarget=true;
            var knob=Skin(Node("Visual",handle,.4f,0,.6f,1),null);knob.color=new Color(.39f,.43f,.61f,.9f);bar.targetGraphic=knob;bar.handleRect=handle;
            scroll.verticalScrollbar=bar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.Permanent;return scroll;
        }
        static RectTransform Node(string name,Transform parent,float x0=0,float y0=0,float x1=1,float y1=1)
        {var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);var r=(RectTransform)go.transform;r.anchorMin=new Vector2(x0,y0);r.anchorMax=new Vector2(x1,y1);r.offsetMin=r.offsetMax=Vector2.zero;return r;}
        static void Fixed(RectTransform r,float x,float y,float w,float h){r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
        static Image Skin(RectTransform rect,Sprite sprite,float multiplier=1)
        {var image=rect.gameObject.AddComponent<Image>();image.sprite=sprite;image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=multiplier;image.raycastTarget=false;return image;}
        static Image Picture(string name,Transform parent,Sprite sprite,float x0,float y0,float x1,float y1)
        {var image=Skin(Node(name,parent,x0,y0,x1,y1),sprite);image.type=Image.Type.Simple;image.preserveAspect=true;return image;}
        static Button Button(string name,Transform parent,Sprite sprite)
        {var r=Node(name,parent);var image=Skin(r,sprite);image.raycastTarget=true;var b=r.gameObject.AddComponent<Button>();b.targetGraphic=image;return b;}
        static TMP_Text Text(string name,Transform parent,float x0,float y0,float x1,float y1,float size,Color color,bool heading=false)
        {var t=Node(name,parent,x0,y0,x1,y1).gameObject.AddComponent<TextMeshProUGUI>();t.font=heading?Shared.font:Shared.bodyFont??Shared.font;t.fontSize=size;t.color=color;t.textWrappingMode=TextWrappingModes.Normal;t.overflowMode=TextOverflowModes.Overflow;t.raycastTarget=false;t.alignment=TextAlignmentOptions.MidlineLeft;return t;}
        static Sprite Load(string path)=>AssetDatabase.LoadAssetAtPath<Sprite>(Art+path+".png");
        static void PrepareVisuals()
        {
            string target=Art+"Collections/Owner/Brown_Panel.png";Directory.CreateDirectory(Path.GetDirectoryName(target));
            string source=Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,"../../..","MAterials/UI Screens/Collections/Assets/Brown_Panel.png"));
            var bytes=File.ReadAllBytes(source);var previous=File.Exists(target)?File.ReadAllBytes(target):Array.Empty<byte>();
            if(Convert.ToBase64String(bytes)!=Convert.ToBase64String(previous))File.WriteAllBytes(target,bytes);
            AssetDatabase.ImportAsset(target,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(target);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.spriteBorder=new Vector4(12,12,12,12);importer.spritePixelsPerUnit=100;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
            c.brown=AssetDatabase.LoadAssetAtPath<Sprite>(target);c.panel=Load("Settings/Owner/settings_section_panel");c.inset=Load("Settings/Owner/settings_row_inset");c.selected=Load("Settings/Owner/settings_segment_selected");c.normal=Load("Settings/Owner/settings_segment_unselected");
            c.progressBack=Load("HeroScreen/Owner/Combat_Bar_Back");c.progressBlue=Load("HeroScreen/Owner/Combat_Readiness_Fill");c.progressGreen=Load("HeroScreen/Owner/Combat_HP_Fill");c.check=Load("Settings/Owner/settings_connected_check");c.info=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Project/Resources/InfoPopup/icon_info.png");
            c.exp=Load("HeroScreen/Owner/Exp_icon");c.vit=Load("HeroScreen/Owner/Effect_Heart");c.reset=Load("ResetScreen/Owner/reset_points_icon");c.portable=Load("HeroScreen/Owner/Armor_icon");
        }
        public static Rect VisiblePixels(Sprite sprite)
        {
            if(sprite==null)return default;
            var texture=new Texture2D(2,2);try
            {
                if(!texture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite.texture))))return sprite.rect;
                var pixels=texture.GetPixels32();var r=sprite.rect;int minX=(int)r.xMax,minY=(int)r.yMax,maxX=-1,maxY=-1;
                for(int y=(int)r.yMin;y<(int)r.yMax;y++)for(int x=(int)r.xMin;x<(int)r.xMax;x++)if(pixels[y*texture.width+x].a>0){minX=Math.Min(minX,x);minY=Math.Min(minY,y);maxX=Math.Max(maxX,x);maxY=Math.Max(maxY,y);}
                if(maxX<minX)return r;
                minX=Math.Max((int)r.xMin,minX-1);minY=Math.Max((int)r.yMin,minY-1);maxX=Math.Min((int)r.xMax-1,maxX+1);maxY=Math.Min((int)r.yMax-1,maxY+1);
                return new Rect(minX,minY,maxX-minX+1,maxY-minY+1);
            }
            finally{UnityEngine.Object.DestroyImmediate(texture);}
        }
    }
}
