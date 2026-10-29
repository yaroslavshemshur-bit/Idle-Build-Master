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
    public static class ResetScreenBuilder
    {
        const string Root="Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab";
        const string Folder="Assets/Project/Prefabs/UI/ResetScreen/";
        const string Art="Assets/Project/Art/UI/ResetScreen/Owner/";
        static ResetScreenCatalog catalog;
        static HeroScreenCatalog Shared=>catalog.shared;
        [MenuItem("IBM/UI/Build Reset Screen")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before building Reset.");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.isDirty)throw new InvalidOperationException("Save the scene before building Reset.");
            var root=PrefabUtility.LoadPrefabContents(Root);
            try{Attach(root.GetComponentInChildren<HeroScreenView>(true));PrefabUtility.SaveAsPrefabAsset(root,Root);}
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();if(scene.path=="Assets/Scenes/HeroScreen.unity")EditorSceneManager.OpenScene(scene.path);
            Debug.Log("RESET_SCREEN_BUILD_COMPLETE");
        }
        public static void Attach(HeroScreenView hero)
        {
            ResetIntegrationAssets.Ensure();
            Directory.CreateDirectory(Folder);
            const string path="Assets/Project/Content/Authoring/Presentation/ResetScreenCatalog.asset";
            catalog=AssetDatabase.LoadAssetAtPath<ResetScreenCatalog>(path);
            if(catalog==null){catalog=ScriptableObject.CreateInstance<ResetScreenCatalog>();AssetDatabase.CreateAsset(catalog,path);}
            catalog.shared=AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>("Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset");
            catalog.points=Import("reset_points_icon",0);catalog.locked=Import("reset_lock_icon",0);
            catalog.rowBackground=Import("reset_upgrade_row",48);catalog.rewardBackground=Import("reset_reward_panel",48);
            string[] ids={"exp","str","vit","agi","dex","powers","lock","stage","equipment","regen","overkill","limit"};
            string[] sprites={"exp","str","vit","agi","dex","hud.lightning","","derived.icon.Chart","armor","derived.icon.Regen","derived.icon.Sword","derived.icon.Shield"};
            catalog.icons=new ResetScreenCatalog.Icon[ids.Length];
            for(int i=0;i<ids.Length;i++)catalog.icons[i]=new ResetScreenCatalog.Icon{id=ids[i],sprite=i==6?catalog.locked:Shared.Sprite(sprites[i])};
            catalog.rowPrefab=BuildRow();EditorUtility.SetDirty(catalog);
            var root=Node("ResetPanel",null,0,.097f,1,Shared.panelTop);Skin(root,Shared.Sprite("owner.cream"),.72f);
            var screen=root.gameObject.AddComponent<ResetPanelPresenter>();screen.catalog=catalog;
            screen.heading=Node("Header",root);Skin(screen.heading,Shared.Sprite("owner.header"),.72f);
            Icon("ResetIcon",screen.heading,Shared.Sprite("reset"),.025f,.08f,.23f,.92f);
            screen.title=Text("Title",screen.heading,.26f,.08f,.97f,.92f,50,Color.white);screen.title.font=Shared.font;
            screen.wallet=Node("Wallet",root);Skin(screen.wallet,Shared.Sprite("owner.wallet"),.72f);
            Icon("Points",screen.wallet,catalog.points,.025f,.04f,.245f,.96f);
            screen.balanceLabel=Text("BalanceLabel",screen.wallet,.29f,.52f,.88f,.96f,28,Color.white);
            screen.balance=Text("Balance",screen.wallet,.29f,.02f,.79f,.57f,44,Color.white);
            screen.balance.enableAutoSizing=true;screen.balance.fontSizeMin=30;screen.balance.fontSizeMax=44;
            screen.balanceInfo=Info("BalanceInfo",screen.wallet,.86f,.22f,.985f,.80f);
            screen.modes=Node("BatchModes",root);screen.modeButtons=new Button[3];screen.modeTexts=new TMP_Text[3];
            for(int i=0;i<3;i++)
            {
                var rect=Node("Mode_"+i,screen.modes);screen.modeButtons[i]=Button(rect,Shared.Sprite("owner.mode"),1);
                screen.modeTexts[i]=Text("Caption",rect,.04f,.06f,.96f,.94f,32,catalog.ink);screen.modeTexts[i].alignment=TextAlignmentOptions.Center;
            }
            var list=Node("UpgradeList",root);screen.scroll=list.gameObject.AddComponent<ScrollRect>();
            var viewport=Node("Viewport",list);viewport.gameObject.AddComponent<RectMask2D>();var hit=Skin(viewport,null);hit.color=Color.clear;hit.raycastTarget=true;
            var content=Node("Content",viewport,0,1,1,1);content.pivot=new Vector2(.5f,1);
            screen.scroll.viewport=viewport;screen.scroll.content=content;screen.scroll.horizontal=false;screen.scroll.vertical=true;
            screen.scroll.movementType=ScrollRect.MovementType.Clamped;screen.scroll.scrollSensitivity=38;
            var track=Node("Scrollbar",list);var back=Skin(track,null);back.color=Color.clear;back.raycastTarget=true;
            Round(Node("TrackVisual",track,19f/48,0,29f/48,1),new Color(.4f,.3f,.22f,.22f),5);
            var bar=track.gameObject.AddComponent<Scrollbar>();bar.direction=Scrollbar.Direction.BottomToTop;
            var handle=Node("Handle",track);var handleHit=Skin(handle,null);handleHit.color=Color.clear;handleHit.raycastTarget=true;
            var knob=Round(Node("HandleVisual",handle,19f/48,0,29f/48,1),new Color(.27f,.49f,.77f,.9f),5);
            bar.handleRect=handle;bar.targetGraphic=knob;screen.scroll.verticalScrollbar=bar;screen.scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.Permanent;
            screen.empty=Text("Empty",viewport,.05f,.25f,.95f,.85f,32,catalog.ink);screen.empty.alignment=TextAlignmentOptions.Center;
            screen.footer=Node("Footer",root);screen.rewardPanel=Node("RewardPanel",screen.footer);Skin(screen.rewardPanel,catalog.rewardBackground,1.42f);
            Icon("RewardPoints",screen.rewardPanel,catalog.points,.025f,.03f,.25f,.97f);
            screen.rewardLabel=Text("RewardLabel",screen.rewardPanel,.30f,.53f,.98f,.95f,30,catalog.ink);
            screen.reward=Text("Reward",screen.rewardPanel,.30f,.02f,.70f,.58f,50,new Color(.65f,.04f,.85f));screen.reward.font=Shared.font;
            screen.reward.enableAutoSizing=true;screen.reward.fontSizeMin=30;screen.reward.fontSizeMax=50;
            screen.rewardInfo=Info("RewardInfo",screen.rewardPanel,.71f,.10f,.82f,.51f);
            screen.prepare=Button(Node("Prepare",screen.footer),Shared.Sprite("owner.gold"),.72f);
            screen.prepareText=Text("Caption",screen.prepare.transform,.05f,.08f,.95f,.92f,44,Color.white);screen.prepareText.font=Shared.font;
            screen.prepareText.alignment=TextAlignmentOptions.Center;screen.prepareText.enableAutoSizing=true;screen.prepareText.fontSizeMin=30;screen.prepareText.fontSizeMax=44;
            var outline=AssetDatabase.LoadAssetAtPath<Material>("Assets/Project/Art/UI/HeroScreen/Fonts/"+Shared.font.name+"-Outline.mat");
            if(outline!=null)screen.prepareText.fontSharedMaterial=outline;
            screen.Bind(null);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+"ResetPanel.prefab");UnityEngine.Object.DestroyImmediate(root.gameObject);
            var old=hero.transform.Find("ResetPanel");if(old!=null)UnityEngine.Object.DestroyImmediate(old.gameObject);
            var panel=(GameObject)PrefabUtility.InstantiatePrefab(prefab,hero.transform);panel.name="ResetPanel";hero.reset=panel.GetComponent<ResetPanelPresenter>();panel.SetActive(false);
        }
        static ResetUpgradeRowView BuildRow()
        {
            var root=Node("ResetUpgradeRow",null);root.sizeDelta=new Vector2(1128,112);
            var row=root.gameObject.AddComponent<ResetUpgradeRowView>();row.background=Skin(root,catalog.rowBackground,1.42f);
            row.info=Button(Node("Info",root),null);row.info.image.color=Color.clear;
            row.icon=Icon("Icon",root,Shared.Sprite("exp"),0,0,1,1);
            row.title=Text("Name",root,0,0,1,1,34,catalog.ink);row.description=Text("Description",root,0,0,1,1,28,catalog.ink);
            row.level=Text("Level",root,0,0,1,1,28,catalog.ink);
            var effects=Node("Effect",root);row.effectBack=Skin(effects,Shared.Sprite("owner.gain"),1);
            row.effect=Text("CurrentNext",effects,.04f,.08f,.96f,.92f,29,catalog.ink);row.effect.alignment=TextAlignmentOptions.Center;
            row.buy=Button(Node("Buy",root),Shared.Sprite("owner.gold"),.72f);
            row.buy.gameObject.AddComponent<ResetPurchaseGuard>();
            row.priceIcon=Icon("Currency",row.buy.transform,catalog.points,.055f,.10f,.34f,.90f);
            row.priceLock=Icon("Lock",row.buy.transform,catalog.locked,.36f,.04f,.64f,.96f);
            row.price=Text("Price",row.buy.transform,.37f,.06f,.95f,.94f,42,catalog.ink);row.price.alignment=TextAlignmentOptions.Center;
            row.price.enableAutoSizing=true;row.price.fontSizeMin=22;row.price.fontSizeMax=42;row.price.textWrappingMode=TextWrappingModes.NoWrap;
            row.Bind(catalog,null,0,false);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+"ResetUpgradeRow.prefab");UnityEngine.Object.DestroyImmediate(root.gameObject);
            return prefab.GetComponent<ResetUpgradeRowView>();
        }
        static Sprite Import(string name,float border)
        {
            string path=Art+name+".png";AssetDatabase.ImportAsset(path);var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.alphaIsTransparency=true;
            importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=2048;
            importer.spritePixelsPerUnit=100;importer.spriteBorder=Vector4.one*border;importer.filterMode=FilterMode.Bilinear;importer.wrapMode=TextureWrapMode.Clamp;
            var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);settings.spriteMeshType=SpriteMeshType.FullRect;importer.SetTextureSettings(settings);
            importer.SaveAndReimport();return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        static Button Info(string name,Transform parent,float x0,float y0,float x1,float y1)
        {
            var rect=Node(name,parent,x0,y0,x1,y1);var button=Button(rect,null);button.image.color=Color.clear;
            var square=Node("Square",rect,.12f,.12f,.88f,.88f);var fitter=square.gameObject.AddComponent<AspectRatioFitter>();fitter.aspectMode=AspectRatioFitter.AspectMode.FitInParent;fitter.aspectRatio=1;
            var glyph=square.gameObject.AddComponent<UiGlyphGraphic>();glyph.glyph=UiGlyph.Info;glyph.color=new Color(.4f,.65f,1);glyph.raycastTarget=false;return button;
        }
        static Button Button(RectTransform rect,Sprite sprite,float multiplier=1)
        {var image=Skin(rect,sprite,multiplier);image.raycastTarget=true;var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=image;return button;}
        static RectTransform Node(string name,Transform parent,float x0=0,float y0=0,float x1=1,float y1=1)
        {var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);var r=(RectTransform)go.transform;r.anchorMin=new Vector2(x0,y0);r.anchorMax=new Vector2(x1,y1);r.offsetMin=r.offsetMax=Vector2.zero;return r;}
        static Image Skin(RectTransform rect,Sprite sprite,float multiplier=1)
        {var image=rect.gameObject.AddComponent<Image>();image.sprite=sprite;image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=multiplier;image.raycastTarget=false;return image;}
        static Image Icon(string name,Transform parent,Sprite sprite,float x0,float y0,float x1,float y1)
        {var image=Skin(Node(name,parent,x0,y0,x1,y1),sprite);image.type=Image.Type.Simple;image.preserveAspect=true;return image;}
        static Image Round(RectTransform rect,Color color,float radius)
        {var image=rect.gameObject.AddComponent<UiRoundedPanel>();image.SetPalette(UiPanelPalette.Custom);image.color=color;image.radius=radius;image.raycastTarget=false;return image;}
        static TMP_Text Text(string name,Transform parent,float x0,float y0,float x1,float y1,float size,Color color)
        {var text=Node(name,parent,x0,y0,x1,y1).gameObject.AddComponent<TextMeshProUGUI>();text.font=Shared.bodyFont??Shared.font;text.fontSize=size;text.color=color;text.textWrappingMode=TextWrappingModes.Normal;text.overflowMode=TextOverflowModes.Overflow;text.raycastTarget=false;text.alignment=TextAlignmentOptions.MidlineLeft;return text;}
    }
}
