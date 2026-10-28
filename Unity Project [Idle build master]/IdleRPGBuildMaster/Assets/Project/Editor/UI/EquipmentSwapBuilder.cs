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
    public static class EquipmentSwapBuilder
    {
        const string Root="Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab";
        const string Folder="Assets/Project/Prefabs/UI/EquipmentSwap/";
        const string Art="Assets/Project/Art/UI/EquipmentSwap/Owner/";
        static EquipmentSwapCatalog catalog;
        static HeroScreenCatalog Shared=>catalog.equipment.shared;

        [MenuItem("IBM/UI/Build Equipment Swap Screen")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before building assets.");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.isDirty)throw new InvalidOperationException("Save the scene before building Swap.");
            var root=PrefabUtility.LoadPrefabContents(Root);
            try{Attach(root.GetComponentInChildren<HeroScreenView>(true));PrefabUtility.SaveAsPrefabAsset(root,Root);}
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();
            if(scene.path=="Assets/Scenes/HeroScreen.unity")EditorSceneManager.OpenScene(scene.path);
            Debug.Log("EQUIPMENT_SWAP_BUILD_COMPLETE");
        }
        public static void Attach(HeroScreenView hero)
        {
            Directory.CreateDirectory(Folder);
            const string path="Assets/Project/Content/Authoring/Presentation/EquipmentSwapCatalog.asset";
            catalog=AssetDatabase.LoadAssetAtPath<EquipmentSwapCatalog>(path);
            if(catalog==null){catalog=ScriptableObject.CreateInstance<EquipmentSwapCatalog>();AssetDatabase.CreateAsset(catalog,path);}
            catalog.equipment=AssetDatabase.LoadAssetAtPath<EquipmentScreenCatalog>("Assets/Project/Content/Authoring/Presentation/EquipmentScreenCatalog.asset");
            if(catalog.equipment==null)throw new InvalidOperationException("Build Equipment first.");
            catalog.sellButton=Import("sell");catalog.equipmentButton=Import("equipment");catalog.equipButton=Import("equip");
            EditorUtility.SetDirty(catalog);
            var card=AssetDatabase.LoadAssetAtPath<EquipmentCardView>("Assets/Project/Prefabs/UI/EquipmentScreen/EquipmentCard.prefab");
            var root=Node("EquipmentSwapPanel",null,0,.097f,1,Shared.panelTop);
            var screen=root.gameObject.AddComponent<EquipmentSwapPresenter>();screen.catalog=catalog;
            Skin(root,Shared.Sprite("owner.cream"));
            screen.heading=Node("Header",root);Skin(screen.heading,Shared.Sprite("owner.header"));
            Icon("Item",screen.heading,Shared.Sprite("helmet"),.025f,.10f,.18f,.90f);
            screen.title=Text("Title",screen.heading,.21f,.08f,.97f,.92f,48,Color.white);
            var viewport=Node("Viewport",root);viewport.gameObject.AddComponent<RectMask2D>();
            var hit=Skin(viewport,null);hit.color=Color.clear;hit.raycastTarget=true;
            var content=Node("Comparison",viewport,0,1,1,1);content.pivot=new Vector2(.5f,1);
            screen.currentLabel=Text("CurrentLabel",content,0,0,1,1,29,Shared.ink);
            screen.newLabel=Text("NewLabel",content,0,0,1,1,29,new Color(.40f,.13f,.55f));
            screen.currentLabel.alignment=screen.newLabel.alignment=TextAlignmentOptions.Center;
            screen.currentCard=Card("CurrentItem",content,card);screen.newCard=Card("NewItem",content,card);
            screen.scroll=viewport.gameObject.AddComponent<ScrollRect>();screen.scroll.viewport=viewport;screen.scroll.content=content;
            screen.scroll.horizontal=false;screen.scroll.movementType=ScrollRect.MovementType.Clamped;screen.scroll.scrollSensitivity=36;
            screen.actions=Node("Actions",root);screen.actionRects=new RectTransform[3];
            screen.sell=Action(screen,"Sell",0,catalog.sellButton,"owner.exp",Color.white,out screen.sellText);
            screen.equipment=Action(screen,"MyEquipment",1,catalog.equipmentButton,"armor",new Color(.26f,.14f,.04f),out screen.equipmentText);
            screen.equip=Action(screen,"Equip",2,catalog.equipButton,"helmet",Color.white,out screen.equipText);
            screen.Bind(null);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+"EquipmentSwapPanel.prefab");UnityEngine.Object.DestroyImmediate(root.gameObject);
            var old=hero.transform.Find("EquipmentSwapPanel");if(old!=null)UnityEngine.Object.DestroyImmediate(old.gameObject);
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,hero.transform);instance.name="EquipmentSwapPanel";
            hero.equipmentSwap=instance.GetComponent<EquipmentSwapPresenter>();instance.SetActive(false);
            var oldReturn=hero.equipment.transform.Find("ReturnToComparison");if(oldReturn!=null)UnityEngine.Object.DestroyImmediate(oldReturn.gameObject);
            var resume=Node("ReturnToComparison",hero.equipment.transform,.55f,.881f,.895f,.988f);
            var image=Skin(resume,catalog.equipmentButton);hero.swapResume=resume.gameObject.AddComponent<Button>();hero.swapResume.targetGraphic=image;image.raycastTarget=true;
            var caption=Text("Caption",resume,.06f,.1f,.94f,.9f,26,new Color(.26f,.14f,.04f));
            var label=caption.gameObject.AddComponent<UiCatalogLabel>();label.catalog=Shared;label.key="swap.resume";
            caption.text=Shared.Text(label.key);resume.gameObject.SetActive(false);
        }
        static Sprite Import(string name)
        {
            string path=Art+"swap_button_"+name+".png";AssetDatabase.ImportAsset(path);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
            importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.spritePixelsPerUnit=100;importer.spriteBorder=new Vector4(94,88,94,88);
            importer.wrapMode=TextureWrapMode.Clamp;importer.filterMode=FilterMode.Bilinear;
            var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);settings.spriteMeshType=SpriteMeshType.FullRect;importer.SetTextureSettings(settings);
            importer.SaveAndReimport();return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        static EquipmentCardView Card(string name,Transform parent,EquipmentCardView source)
        {var instance=(GameObject)PrefabUtility.InstantiatePrefab(source.gameObject,parent);instance.name=name;return instance.GetComponent<EquipmentCardView>();}
        static Button Action(EquipmentSwapPresenter screen,string name,int index,Sprite sprite,string icon,Color ink,out TMP_Text text)
        {
            var rect=Node(name,screen.actions);screen.actionRects[index]=rect;var image=Skin(rect,sprite);image.raycastTarget=true;
            // Borders are in source pixels; use a smaller logical border at this UI scale.
            image.pixelsPerUnitMultiplier=2;
            var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=image;
            Icon("Icon",rect,Shared.Sprite(icon),.05f,.20f,.27f,.80f);
            text=Text("Label",rect,.29f,.12f,.94f,.88f,29,ink);text.alignment=TextAlignmentOptions.Center;
            text.enableAutoSizing=true;text.fontSizeMin=24;text.fontSizeMax=29;return button;
        }
        static RectTransform Node(string name,Transform parent,float x0=0,float y0=0,float x1=1,float y1=1)
        {var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);var r=(RectTransform)go.transform;r.anchorMin=new Vector2(x0,y0);r.anchorMax=new Vector2(x1,y1);r.offsetMin=r.offsetMax=Vector2.zero;return r;}
        static Image Skin(RectTransform rect,Sprite sprite)
        {var image=rect.gameObject.AddComponent<Image>();image.sprite=sprite;image.type=Image.Type.Sliced;image.raycastTarget=false;return image;}
        static void Icon(string name,Transform parent,Sprite sprite,float x0,float y0,float x1,float y1)
        {var image=Skin(Node(name,parent,x0,y0,x1,y1),sprite);image.type=Image.Type.Simple;image.preserveAspect=true;}
        static TMP_Text Text(string name,Transform parent,float x0,float y0,float x1,float y1,float size,Color color)
        {var text=Node(name,parent,x0,y0,x1,y1).gameObject.AddComponent<TextMeshProUGUI>();text.font=Shared.bodyFont??Shared.font;text.fontSize=size;text.color=color;text.textWrappingMode=TextWrappingModes.Normal;text.overflowMode=TextOverflowModes.Overflow;text.raycastTarget=false;text.alignment=TextAlignmentOptions.MidlineLeft;return text;}
    }
}
