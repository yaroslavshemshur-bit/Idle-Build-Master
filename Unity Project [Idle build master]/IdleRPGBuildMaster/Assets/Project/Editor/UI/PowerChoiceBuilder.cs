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
    public static class PowerChoiceBuilder
    {
        const string Root="Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab";
        const string Prefabs="Assets/Project/Prefabs/UI/PowerChoice/";
        const string Art="Assets/Project/Art/UI/PowerChoice/Owner/";
        static readonly string[] Colors={"grey","green","blue","purple","gold","red"};
        static PowerChoiceCatalog catalog;
        static HeroScreenCatalog Shared=>catalog.shared;

        [MenuItem("IBM/UI/Build Power Choice Screen")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before building Power choice.");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.isDirty)throw new InvalidOperationException("Save the open scene before building Power choice.");
            var root=PrefabUtility.LoadPrefabContents(Root);
            try{Attach(root.GetComponentInChildren<HeroScreenView>(true));PrefabUtility.SaveAsPrefabAsset(root,Root);}
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();
            if(scene.path=="Assets/Scenes/HeroScreen.unity")EditorSceneManager.OpenScene(scene.path);
            Debug.Log("POWER_CHOICE_BUILD_COMPLETE");
        }
        public static void Attach(HeroScreenView hero)
        {
            EnsureCatalog();Directory.CreateDirectory(Prefabs);
            var card=BuildCard();
            var root=Node("PowerChoicePanel",null,0,.097f,1,Shared.panelTop);
            var screen=root.gameObject.AddComponent<PowerChoicePanelPresenter>();screen.catalog=catalog;
            Skin(root,Shared.Sprite("owner.cream"),.72f);
            screen.heading=Node("Header",root);Skin(screen.heading,Shared.Sprite("owner.header"),.72f);
            Icon("Lightning",screen.heading,Shared.Sprite("hud.lightning"),.025f,.07f,.18f,.93f);
            screen.title=Text("Title",screen.heading,.20f,.08f,.97f,.92f,48,Color.white,true);
            screen.title.text=GameLocalization.Text("power.choice.title");screen.title.enableAutoSizing=true;
            screen.title.fontSizeMin=28;screen.title.fontSizeMax=48;screen.title.textWrappingMode=TextWrappingModes.NoWrap;
            var viewport=Node("Viewport",root);viewport.gameObject.AddComponent<RectMask2D>();
            var hit=Skin(viewport,null);hit.color=Color.clear;hit.raycastTarget=true;
            var content=Node("Content",viewport,0,1,1,1);content.pivot=new Vector2(.5f,1);
            screen.scroll=viewport.gameObject.AddComponent<ScrollRect>();screen.scroll.viewport=viewport;screen.scroll.content=content;
            screen.scroll.horizontal=false;screen.scroll.movementType=ScrollRect.MovementType.Clamped;screen.scroll.scrollSensitivity=36;
            screen.cards=new PowerChoiceCardView[3];
            for(int i=0;i<3;i++)
            {var instance=(GameObject)PrefabUtility.InstantiatePrefab(card,content);instance.name="PowerOption_"+i;screen.cards[i]=instance.GetComponent<PowerChoiceCardView>();}
            PowerChoiceIntegrationBuilder.ApplyPanel(screen);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Prefabs+"PowerChoicePanel.prefab");UnityEngine.Object.DestroyImmediate(root.gameObject);
            var old=hero.transform.Find("PowerChoicePanel");if(old!=null)UnityEngine.Object.DestroyImmediate(old.gameObject);
            var panel=(GameObject)PrefabUtility.InstantiatePrefab(prefab,hero.transform);panel.name="PowerChoicePanel";
            hero.powerChoice=panel.GetComponent<PowerChoicePanelPresenter>();panel.SetActive(false);
            PowerChoiceIntegrationBuilder.ApplyHero(hero);
        }
        static void EnsureCatalog()
        {
            Directory.CreateDirectory(Art);
            const string path="Assets/Project/Content/Authoring/Presentation/PowerChoiceCatalog.asset";
            catalog=AssetDatabase.LoadAssetAtPath<PowerChoiceCatalog>(path);
            if(catalog==null){catalog=ScriptableObject.CreateInstance<PowerChoiceCatalog>();AssetDatabase.CreateAsset(catalog,path);}
            catalog.shared=AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>("Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset");
            if(Shared==null)throw new InvalidOperationException("Build the Hero shell first.");
            string sources=Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,"../../../MAterials/UI Screens/Powers/Slots"));
            catalog.skins=new PowerChoiceCatalog.Skin[6];
            for(int i=0;i<6;i++)
            {
                string prefix="power_"+(i+1)+"_"+Colors[i]+"_";
                var skin=new PowerChoiceCatalog.Skin{tier=i+1};
                skin.cardBase=CopyImport(sources,"Sliced_v1",prefix+"card_base.png",56);
                skin.iconSocket=CopyImport(sources,"Sliced_v1",prefix+"icon_socket.png",56);
                skin.nameplate=CopyImport(sources,"Sliced_v1",prefix+"nameplate.png",32);
                skin.description=CopyImport(sources,"Sliced_v1",prefix+"description.png",36);
                skin.levelBadge=CopyImport(sources,"Sliced_v1",prefix+"level_badge.png",36);catalog.skins[i]=skin;
            }
            catalog.icons=new PowerChoiceCatalog.Icon[3];string[] names={"whirlwind","vigor","blades"};
            for(int i=0;i<3;i++)catalog.icons[i]=new PowerChoiceCatalog.Icon{id=names[i],sprite=CopyImport(sources,"Preview_Icons","power_preview_"+names[i]+".png",0)};
            EditorUtility.SetDirty(catalog);
        }
        static Sprite CopyImport(string source,string folder,string file,int border)
        {
            string target=Art+file;
            if(!File.Exists(Path.Combine(source,folder,file)))throw new FileNotFoundException("Missing Power artwork",file);
            if(!File.Exists(target)||!EqualFiles(target,Path.Combine(source,folder,file)))File.Copy(Path.Combine(source,folder,file),target,true);
            AssetDatabase.ImportAsset(target);
            var importer=(TextureImporter)AssetImporter.GetAtPath(target);importer.textureType=TextureImporterType.Sprite;
            importer.spriteImportMode=SpriteImportMode.Single;importer.alphaIsTransparency=true;importer.mipmapEnabled=false;
            importer.textureCompression=TextureImporterCompression.Uncompressed;importer.spritePixelsPerUnit=100;
            importer.spriteBorder=Vector4.one*border;importer.maxTextureSize=2048;importer.wrapMode=TextureWrapMode.Clamp;importer.filterMode=FilterMode.Bilinear;
            var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);settings.spriteMeshType=SpriteMeshType.FullRect;importer.SetTextureSettings(settings);
            importer.SaveAndReimport();return AssetDatabase.LoadAssetAtPath<Sprite>(target);
        }
        static bool EqualFiles(string a,string b)
        {
            var aa=File.ReadAllBytes(a);var bb=File.ReadAllBytes(b);if(aa.Length!=bb.Length)return false;
            for(int i=0;i<aa.Length;i++)if(aa[i]!=bb[i])return false;return true;
        }
        static GameObject BuildCard()
        {
            var skin=catalog.Tier(1);var root=Node("PowerChoiceCard",null);
            var view=root.gameObject.AddComponent<PowerChoiceCardView>();
            view.background=Skin(root,skin.cardBase);view.background.raycastTarget=true;
            view.button=root.gameObject.AddComponent<Button>();view.button.targetGraphic=view.background;
            var colors=view.button.colors;colors.highlightedColor=new Color(1,1,1,.96f);colors.pressedColor=new Color(.84f,.90f,1);colors.selectedColor=Color.white;view.button.colors=colors;
            view.selection=root.gameObject.AddComponent<Outline>();view.selection.effectColor=new Color32(92,158,101,255);view.selection.effectDistance=new Vector2(3,-3);view.selection.enabled=false;
            view.iconSocket=Skin(Node("IconSocket",root),skin.iconSocket);
            view.icon=Icon("PowerIcon",view.iconSocket.transform,catalog.IconFor("whirlwind"),.047f,.047f,.953f,.953f);
            view.nameplate=Skin(Node("Nameplate",root),skin.nameplate);
            view.title=Text("Name",view.nameplate.transform,.04f,.08f,.96f,.92f,42,Color.white,true);
            view.title.text=GameLocalization.Text("power.preview.whirlwind.name");
            view.descriptionBack=Skin(Node("Description",root),skin.description);
            view.description=Text("DescriptionText",view.descriptionBack.transform,.024f,.08f,.976f,.92f,34,catalog.ink);
            view.description.text=GameLocalization.Text("power.preview.whirlwind.description");
            view.levelBadge=Skin(Node("LevelBadge",root),skin.levelBadge);
            view.level=Text("Level",view.levelBadge.transform,.07f,.08f,.93f,.92f,34,catalog.ink,true);view.level.alignment=TextAlignmentOptions.Center;
            view.level.enableAutoSizing=true;view.level.fontSizeMin=14;view.level.fontSizeMax=34;view.level.textWrappingMode=TextWrappingModes.NoWrap;
            view.level.text=GameLocalization.Text("power.choice.level")+" 1";
            PowerChoiceIntegrationBuilder.EnsureInfo(view);
            root.sizeDelta=new Vector2(1158,280);
            view.Bind(catalog,new PowerChoiceCardData("preview.whirlwind","power.preview.whirlwind.name","power.preview.whirlwind.description","whirlwind",1,1));
            float height=view.MeasureHeight(1158);root.sizeDelta=new Vector2(1158,height);view.Arrange(1158,height);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Prefabs+"PowerChoiceCard.prefab");UnityEngine.Object.DestroyImmediate(root.gameObject);return prefab;
        }
        static RectTransform Node(string name,Transform parent,float x0=0,float y0=0,float x1=1,float y1=1)
        {var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);var r=(RectTransform)go.transform;r.anchorMin=new Vector2(x0,y0);r.anchorMax=new Vector2(x1,y1);r.offsetMin=r.offsetMax=Vector2.zero;return r;}
        static Image Skin(RectTransform rect,Sprite sprite,float multiplier=1.4f)
        {var image=rect.gameObject.AddComponent<Image>();image.sprite=sprite;image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=multiplier;image.raycastTarget=false;return image;}
        static Image Icon(string name,Transform parent,Sprite sprite,float x0,float y0,float x1,float y1)
        {var image=Skin(Node(name,parent,x0,y0,x1,y1),sprite);image.type=Image.Type.Simple;image.preserveAspect=true;return image;}
        static TMP_Text Text(string name,Transform parent,float x0,float y0,float x1,float y1,float size,Color color,bool heading=false)
        {var text=Node(name,parent,x0,y0,x1,y1).gameObject.AddComponent<TextMeshProUGUI>();text.font=heading?Shared.font:Shared.bodyFont??Shared.font;text.fontSize=size;text.color=color;text.textWrappingMode=TextWrappingModes.Normal;text.overflowMode=TextOverflowModes.Overflow;text.raycastTarget=false;text.alignment=TextAlignmentOptions.MidlineLeft;return text;}
    }
}
