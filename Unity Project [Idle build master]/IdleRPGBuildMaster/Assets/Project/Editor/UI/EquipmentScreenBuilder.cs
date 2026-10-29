using System;
using System.IO;
using System.Collections.Generic;
using IBM.Application;
using IBM.Domain;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Editor.UI
{
    public static class EquipmentScreenBuilder
    {
        const string Art="Assets/Project/Art/UI/EquipmentScreen/Owner/";
        const string Prefabs="Assets/Project/Prefabs/UI/EquipmentScreen/";
        const string Catalog="Assets/Project/Content/Authoring/Presentation/EquipmentScreenCatalog.asset";
        const string UiRoot="Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab";
        static EquipmentScreenCatalog catalog;
        static readonly Color Ink=new Color(.12f,.14f,.21f);

        [MenuItem("IBM/UI/Build Equipment Screen")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before building assets.");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.isDirty)throw new InvalidOperationException("Save the open scene before building Equipment.");
            var root=PrefabUtility.LoadPrefabContents(UiRoot);
            try { Attach(root.GetComponentInChildren<HeroScreenView>(true)); PrefabUtility.SaveAsPrefabAsset(root,UiRoot); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            if(scene.path=="Assets/Scenes/HeroScreen.unity")
            {
                // Reopen only a previously clean scene so new inherited prefab references are resolved.
                var reopened=EditorSceneManager.OpenScene(scene.path);
                EditorSceneManager.SaveScene(reopened);
            }
            Debug.Log("EQUIPMENT_SCREEN_BUILD_COMPLETE");
        }

        public static void Attach(HeroScreenView hero)
        {
            if(hero==null)throw new ArgumentNullException(nameof(hero));
            Directory.CreateDirectory(Prefabs);
            EnsureCatalog();
            var card=BuildCard();
            var panel=BuildPanel(card);
            var old=hero.transform.Find("EquipmentPanel");
            if(old!=null)UnityEngine.Object.DestroyImmediate(old.gameObject);
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(panel,hero.transform);
            instance.name="EquipmentPanel";
            hero.equipment=instance.GetComponent<EquipmentScreenPresenter>();
            instance.SetActive(false);
            EquipmentSwapBuilder.Attach(hero);
        }

        static void EnsureCatalog()
        {
            catalog=AssetDatabase.LoadAssetAtPath<EquipmentScreenCatalog>(Catalog);
            if(catalog==null){catalog=ScriptableObject.CreateInstance<EquipmentScreenCatalog>();AssetDatabase.CreateAsset(catalog,Catalog);}
            catalog.shared=AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>("Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset");
            if(catalog.shared==null)throw new InvalidOperationException("Build Hero first.");
            var skins=new List<EquipmentScreenCatalog.Skin>();
            foreach(var rarity in new[]{ItemRarity.Common,ItemRarity.Uncommon,ItemRarity.Rare,ItemRarity.Epic,ItemRarity.Legendary,ItemRarity.Godlike})
            {
                string suffix=rarity.ToString().ToLowerInvariant();
                skins.Add(new EquipmentScreenCatalog.Skin{rarity=rarity,card=Sprite("card",suffix,18),
                    header=Sprite("header",suffix,12),iconBack=Sprite("icon_back",suffix,12),
                    badge=Sprite("rarity",suffix,12),statsBack=Sprite("stats_back",suffix,12),specialBack=Sprite("special_back",suffix,12)});
            }
            catalog.skins=skins.ToArray();
            string[] slots={"Weapon","Head","Chest","Gloves","Boots","Accessory"};
            string[] placeholders={"derived.icon.Sword","helmet","armor","str","derived.icon.AttackSpeed","collection"};
            catalog.slots=new EquipmentScreenCatalog.Slot[6];
            for(int i=0;i<6;i++)catalog.slots[i]=new EquipmentScreenCatalog.Slot{id=slots[i],
                placeholder=catalog.ItemSprite("procedural-"+slots[i].ToLowerInvariant())??catalog.shared.Sprite(placeholders[i])};
            string[] icons={"str","vit","agi","dex","derived.icon.Sword","derived.icon.Sword","derived.icon.Heart","derived.icon.Shield","derived.icon.Accuracy","derived.icon.Evasion","derived.icon.AttackSpeed","derived.icon.Regen"};
            catalog.statIcons=new EquipmentScreenCatalog.StatIcon[12];
            for(int i=0;i<12;i++)catalog.statIcons[i]=new EquipmentScreenCatalog.StatIcon{stat=(CombatStat)i,sprite=catalog.shared.Sprite(icons[i])};
            EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssets();
        }

        static Sprite Sprite(string part,string rarity,int border)
        {
            string path=Art+"equipment_"+part+"_"+rarity+".png";
            if(!File.Exists(path))throw new FileNotFoundException("Missing Equipment sprite",path);
            AssetDatabase.ImportAsset(path);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
            importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.isReadable=false;
            importer.textureCompression=TextureImporterCompression.Uncompressed;importer.spritePixelsPerUnit=100;
            importer.spriteBorder=Vector4.one*border;importer.filterMode=FilterMode.Bilinear;importer.wrapMode=TextureWrapMode.Clamp;
            var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);settings.spriteMeshType=SpriteMeshType.FullRect;importer.SetTextureSettings(settings);
            importer.SaveAndReimport();return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static EquipmentCardView BuildCard()
        {
            var root=Node("EquipmentCard",null);root.sizeDelta=new Vector2(370,444);
            var card=root.gameObject.AddComponent<EquipmentCardView>();
            card.background=Image(root,catalog.skins[0].card);
            card.background.raycastTarget=true;card.inspect=root.gameObject.AddComponent<Button>();card.inspect.targetGraphic=card.background;
            var colors=card.inspect.colors;colors.highlightedColor=Color.white;colors.pressedColor=new Color(.9f,.9f,.9f);card.inspect.colors=colors;
            card.headerRect=Node("Header",root);card.header=Image(card.headerRect,catalog.skins[0].header);
            card.slotIcon=Icon("SlotIcon",card.headerRect,catalog.slots[0].placeholder,.02f,.12f,.15f,.88f);
            card.itemName=Text("ItemName",card.headerRect,.17f,.05f,.98f,.95f,26,Color.white);
            card.bodyRect=Node("Item",root);
            card.iconBack=Image(Node("IconBackground",card.bodyRect,0,0,.44f,1),catalog.skins[0].iconBack);
            card.itemIcon=Icon("ItemIcon",card.bodyRect,catalog.slots[0].placeholder,.02f,.04f,.42f,.96f);
            card.level=Text("Level",card.bodyRect,.50f,.58f,.99f,.92f,25,Ink);
            var rarity=Node("RarityBadge",card.bodyRect,.49f,.13f,.99f,.50f);card.badge=Image(rarity,catalog.skins[0].badge);
            card.rarity=Text("Rarity",rarity,.02f,.03f,.98f,.97f,22,Color.white,TextAlignmentOptions.Center);
            card.statsRect=Node("Stats",root);card.statsBack=Image(card.statsRect,catalog.skins[0].statsBack);
            card.statIcons=new Image[3];card.statNames=new TMP_Text[3];card.statValues=new TMP_Text[3];
            for(int i=0;i<3;i++)
            {
                var row=Node("Stat"+i,card.statsRect,.02f,1-(i+1)/3f,.98f,1-i/3f);
                card.statIcons[i]=Icon("Icon",row,catalog.shared.Sprite("str"),.01f,.12f,.12f,.88f);
                card.statNames[i]=Text("Name",row,.15f,.01f,.68f,.99f,21,Ink);
                card.statNames[i].enableAutoSizing=true;card.statNames[i].fontSizeMin=18;card.statNames[i].fontSizeMax=21;
                card.statNames[i].textWrappingMode=TextWrappingModes.NoWrap;
                card.statValues[i]=Text("Value",row,.68f,.01f,.98f,.99f,24,Ink,TextAlignmentOptions.MidlineRight);
                card.statValues[i].enableAutoSizing=true;card.statValues[i].fontSizeMin=18;card.statValues[i].fontSizeMax=24;
                card.statValues[i].textWrappingMode=TextWrappingModes.NoWrap;
            }
            card.specialRect=Node("Special",root);card.specialBack=Image(card.specialRect,catalog.skins[0].specialBack);
            card.special=Text("SpecialText",card.specialRect,.04f,.04f,.96f,.96f,22,Color.white);
            card.specialIcon=Icon("SpecialIcon",card.specialRect,null,.03f,.12f,.17f,.88f);
            card.specialIcon.gameObject.SetActive(false);
            card.empty=Text("Empty",root,.08f,.25f,.92f,.47f,32,new Color(.16f,.20f,.25f,.6f),TextAlignmentOptions.Center);
            card.overflow=Text("LegacyMore",root,.48f,.245f,.94f,.29f,18,Ink,TextAlignmentOptions.MidlineRight);
            card.Bind(catalog,catalog.slots[0],null);card.Arrange(370,444);
            var asset=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Prefabs+"EquipmentCard.prefab").GetComponent<EquipmentCardView>();
            UnityEngine.Object.DestroyImmediate(root.gameObject);return asset;
        }

        static GameObject BuildPanel(EquipmentCardView card)
        {
            var root=Node("EquipmentPanel",null,0,.097f,1,catalog.shared.panelTop);
            Image(root,catalog.shared.Sprite("owner.cream"));
            var presenter=root.gameObject.AddComponent<EquipmentScreenPresenter>();presenter.catalog=catalog;
            var heading=Node("EquipmentHeader",root,.03f,.875f,.52f,1);Image(heading,catalog.shared.Sprite("owner.header"));
            Icon("Armor",heading,catalog.shared.Sprite("armor"),.04f,.12f,.22f,.88f);
            var title=Text("Title",heading,.25f,.1f,.97f,.9f,50,Color.white);Label(title,"tab.1");
            var info=Node("Info",root,.91f,.904f,.967f,.966f);
            var glyph=info.gameObject.AddComponent<UiGlyphGraphic>();glyph.glyph=UiGlyph.Info;glyph.color=new Color(.12f,.22f,.4f);glyph.raycastTarget=true;
            presenter.info=info.gameObject.AddComponent<Button>();presenter.info.targetGraphic=glyph;
            var viewport=Node("Viewport",root,.02f,.018f,.98f,.86f);viewport.gameObject.AddComponent<RectMask2D>();
            var hit=viewport.gameObject.AddComponent<Image>();hit.color=Color.clear;
            var content=Node("Content",viewport,0,1,1,1);content.pivot=new Vector2(.5f,1);
            var grid=content.gameObject.AddComponent<GridLayoutGroup>();grid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount=3;grid.cellSize=new Vector2(370,444);grid.spacing=Vector2.one*catalog.spacing;
            var fit=content.gameObject.AddComponent<ContentSizeFitter>();fit.horizontalFit=ContentSizeFitter.FitMode.Unconstrained;fit.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            var responsive=content.gameObject.AddComponent<ResponsiveEquipmentGrid>();responsive.catalog=catalog;
            presenter.grid=responsive;presenter.cards=new EquipmentCardView[6];
            for(int i=0;i<6;i++)
            {
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(card.gameObject,content);instance.name="Slot_"+catalog.slots[i].id;
                presenter.cards[i]=instance.GetComponent<EquipmentCardView>();presenter.cards[i].Bind(catalog,catalog.slots[i],null);
            }
            responsive.cards=presenter.cards;
            var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;
            scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity=36;presenter.scroll=scroll;
            var asset=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Prefabs+"EquipmentPanel.prefab");
            UnityEngine.Object.DestroyImmediate(root.gameObject);return asset;
        }

        static RectTransform Node(string name,Transform parent,float x0=0,float y0=0,float x1=1,float y1=1)
        {
            var node=new GameObject(name,typeof(RectTransform));node.transform.SetParent(parent,false);
            var rect=(RectTransform)node.transform;rect.anchorMin=new Vector2(x0,y0);rect.anchorMax=new Vector2(x1,y1);
            rect.offsetMin=rect.offsetMax=Vector2.zero;return rect;
        }
        static Image Image(RectTransform rect,Sprite sprite)
        {var image=rect.gameObject.AddComponent<Image>();image.sprite=sprite;image.type=UnityEngine.UI.Image.Type.Sliced;image.raycastTarget=false;return image;}
        static Image Icon(string name,Transform parent,Sprite sprite,float x0,float y0,float x1,float y1)
        {var image=Image(Node(name,parent,x0,y0,x1,y1),sprite);image.type=UnityEngine.UI.Image.Type.Simple;image.preserveAspect=true;return image;}
        static TMP_Text Text(string name,Transform parent,float x0,float y0,float x1,float y1,float size,Color color,TextAlignmentOptions align=TextAlignmentOptions.MidlineLeft)
        {
            var text=Node(name,parent,x0,y0,x1,y1).gameObject.AddComponent<TextMeshProUGUI>();
            text.font=catalog.shared.bodyFont??catalog.shared.font;text.fontSize=size;text.color=color;text.alignment=align;
            text.textWrappingMode=TextWrappingModes.Normal;text.overflowMode=TextOverflowModes.Overflow;
            text.raycastTarget=false;return text;
        }
        static void Label(TMP_Text text,string key)
        {var label=text.gameObject.AddComponent<UiCatalogLabel>();label.catalog=catalog.shared;label.key=key;text.text=catalog.Text(key);}
    }
}
