using System.Linq;
using IBM.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEditor;
namespace IBM.Editor.UI
{
    public static class R17UnifiedHeaderAuthoring
    {
        const string Art="Assets/Project/Art/UI/CombatR17Unified/";
        const string Prefab="Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab";
        static Sprite Sprite(string name)=>AssetDatabase.LoadAssetAtPath<Sprite>(Art+name+".png");
        public static bool Available=>Sprite("location_01_plaque")!=null;
        [MenuItem("IBM/R16 R17/Apply unified header")]
        public static void Apply()
        {
            AssetDatabase.Refresh();
            foreach(string name in new[]{"location_01_plaque","button_beige","auto_tab","pip_complete","pip_pending","icon_clock","icon_crystal","icon_exp","Bottom_Back_Auto_Joined"})
            {
                var imp=(TextureImporter)AssetImporter.GetAtPath(Art+name+".png");imp.textureType=TextureImporterType.Sprite;imp.spriteImportMode=SpriteImportMode.Single;
                imp.alphaIsTransparency=true;imp.mipmapEnabled=false;imp.maxTextureSize=2048;imp.textureCompression=TextureImporterCompression.Uncompressed;
                imp.spriteBorder=name=="Bottom_Back_Auto_Joined"?new Vector4(30,30,238,95):name=="button_beige"?Vector4.one*96:name=="auto_tab"?new Vector4(52,0,52,52):Vector4.zero;imp.SaveAndReimport();
            }
            var root=PrefabUtility.LoadPrefabContents(Prefab);
            try{Configure(root.GetComponentInChildren<HeroScreenView>(true));PrefabUtility.SaveAsPrefabAsset(root,Prefab);}finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();Debug.Log("R17 unified header authored; existing gameplay and popup retained.");
        }
        static RectTransform Node(string name,Transform parent)
        {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);return r;}
        static void Bounds(RectTransform r,float x0,float y0,float x1,float y1)
        {r.anchorMin=new Vector2(x0,y0);r.anchorMax=new Vector2(x1,y1);r.offsetMin=r.offsetMax=Vector2.zero;r.localScale=Vector3.one;}
        static void Skin(Button button,string name,bool sliced=true)
        {
            var im=button.GetComponent<Image>();var sprite=Sprite(name);im.sprite=sprite;im.overrideSprite=sprite;im.color=Color.white;im.type=sliced?Image.Type.Sliced:Image.Type.Simple;im.preserveAspect=!sliced;if(name=="auto_tab")im.pixelsPerUnitMultiplier=1;
            if(im is UiRoundedPanel rounded){rounded.palette=UiPanelPalette.Custom;rounded.paletteSprites=new[]{sprite};}
            var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=Color.white;colors.pressedColor=new Color(.87f,.82f,.72f);colors.disabledColor=new Color(.59f,.59f,.59f,.55f);button.colors=colors;
        }
        static TMP_Text Label(string name,Transform parent,TMP_Text template)
        {var t=Object.Instantiate(template,parent);t.name=name;t.gameObject.SetActive(true);var loc=t.GetComponent<UiCatalogLabel>();if(loc!=null)Object.DestroyImmediate(loc);t.text="";t.alignment=TextAlignmentOptions.Center;t.raycastTarget=false;t.enableAutoSizing=true;t.fontSizeMin=14;t.fontSizeMax=40;return t;}
        public static void Configure(HeroScreenView v)
        {
            var h=v.combatHeader; if(h==null)throw new System.InvalidOperationException("Apply base R16/R17 composition first.");
            var layout=v.GetComponent<UnifiedCombatHeaderLayout>()??v.gameObject.AddComponent<UnifiedCombatHeaderLayout>();
            layout.plaque=(RectTransform)v.locationButton.transform;layout.settings=(RectTransform)v.settingsButton.transform;layout.collections=(RectTransform)h.collections.transform;layout.auto=(RectTransform)v.autoPushButton.transform;
            Skin(v.locationButton,"location_01_plaque",false);
            foreach(var graphic in v.locationButton.GetComponentsInChildren<Graphic>(true))if(graphic.gameObject!=v.locationButton.gameObject)graphic.gameObject.SetActive(false);
            v.location.gameObject.SetActive(true);Bounds(v.location.rectTransform,.08f,.48f,.92f,.90f);v.location.alignment=TextAlignmentOptions.Center;v.location.enableAutoSizing=true;v.location.fontSizeMax=64;v.location.fontSizeMin=40;
            v.stage.transform.SetParent(v.locationButton.transform,false);v.stage.gameObject.SetActive(true);Bounds(v.stage.rectTransform,.1f,.27f,.9f,.53f);v.stage.enableAutoSizing=false;v.stage.fontSize=44;v.stage.alignment=TextAlignmentOptions.Center;
            v.stage.overflowMode=TextOverflowModes.Overflow;v.stage.textWrappingMode=TextWrappingModes.NoWrap;v.stage.color=Color.white;
            var stageBinding=v.stage.GetComponent<UiCatalogLabel>();if(stageBinding!=null)Object.DestroyImmediate(stageBinding);
            v.stage.text="\u042d\u0442\u0430\u043f 1-1";
            h.dotsRoot.SetParent(v.locationButton.transform,false);h.dotsRoot.gameObject.SetActive(true);Bounds(h.dotsRoot,.12f,.08f,.88f,.27f);h.complete=Sprite("pip_complete");h.pending=Sprite("pip_pending");
            v.stageButton.gameObject.SetActive(false);v.worldButton.gameObject.SetActive(false);
            Skin(v.settingsButton,"button_beige");Skin(h.collections,"button_beige");
            foreach(var duplicate in v.GetComponentsInChildren<Button>(true))
                if(duplicate.name=="TopCollections"&&duplicate!=h.collections)duplicate.gameObject.SetActive(false);
            var shop=v.GetComponent<ShopPanel>();if(shop!=null){shop.collections=h.collections;shop.collectionsLabel=h.collectionsLabel;}
            var rewards=v.GetComponent<HeaderRewardView>()??v.gameObject.AddComponent<HeaderRewardView>();
            if(rewards.button==null)
            {
                rewards.button=Object.Instantiate(v.settingsButton,v.transform);rewards.button.name="TimedReward";rewards.button.onClick=new Button.ButtonClickedEvent();
                foreach(Transform child in rewards.button.transform.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
                rewards.icon=Node("Icon",rewards.button.transform).gameObject.AddComponent<Image>();rewards.icon.preserveAspect=true;rewards.icon.raycastTarget=false;
                rewards.label=Label("Countdown",rewards.button.transform,v.stage);
            }
            Skin(rewards.button,"button_beige");rewards.clock=Sprite("icon_clock");rewards.crystal=Sprite("icon_crystal");rewards.icon.sprite=rewards.clock;
            Bounds(rewards.icon.rectTransform,.32f,.40f,.68f,.88f);Bounds(rewards.label.rectTransform,0,.05f,1,.36f);rewards.label.text="15:00";rewards.label.color=new Color(.09f,.11f,.22f);
            rewards.EnsureCompletionIcon(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Project/Art/UI/R21_Shop/icon_check.png"));
            layout.reward=(RectTransform)rewards.button.transform;
            rewards.icon.rectTransform.localScale=Vector3.one*.8f;
            foreach(var button in new[]{v.settingsButton,h.collections}){var icon=button.transform.Find("R17Icon");if(icon!=null)icon.localScale=Vector3.one*.8f;}
            var panel=v.panel.GetComponent<UiRoundedPanel>();var joined=Sprite("Bottom_Back_Auto_Joined");
            panel.sprite=joined;panel.overrideSprite=joined;panel.palette=UiPanelPalette.Custom;panel.paletteSprites=new[]{joined};panel.type=Image.Type.Sliced;panel.color=Color.white;
            Skin(v.autoPushButton,"auto_tab");h.autoIcon.gameObject.SetActive(false);
            v.autoPush.gameObject.SetActive(true);v.autoPushState.gameObject.SetActive(true);Bounds(v.autoPush.rectTransform,.06f,.05f,.64f,.95f);Bounds(v.autoPushState.rectTransform,.64f,.05f,.96f,.95f);
            foreach(var t in new[]{v.autoPush,v.autoPushState}){t.enableAutoSizing=true;t.fontSizeMin=40;t.fontSizeMax=48;t.alignment=TextAlignmentOptions.Center;var loc=t.GetComponent<UiCatalogLabel>();if(loc!=null)Object.DestroyImmediate(loc);}
            v.autoPush.text="AUTO";v.autoPush.color=new Color(.09f,.11f,.22f);v.autoPushState.text="ON";v.autoPushState.color=new Color(.09f,.62f,.15f);
            v.autoPushButton.transform.SetParent(v.transform,false);v.autoPushButton.transform.SetAsLastSibling();
            foreach(var t in new[]{v.autoPush,v.autoPushState}){t.overflowMode=TextOverflowModes.Overflow;t.textWrappingMode=TextWrappingModes.NoWrap;}
            var autoBackground=v.autoPushButton.GetComponent<UiRoundedPanel>();autoBackground.sprite=null;autoBackground.overrideSprite=null;autoBackground.paletteSprites=null;autoBackground.palette=UiPanelPalette.Custom;autoBackground.color=Color.clear;
            var seam=v.autoPushButton.transform.Find("PanelSeam");if(seam!=null)seam.gameObject.SetActive(false);
            var purchase=v.panel.Find("Viewport/Content/PurchasePanel");v.expButton.transform.SetParent(purchase,false);Bounds((RectTransform)v.expButton.transform,.32f,.82f,.54f,.985f);
            foreach(var graphic in v.expButton.GetComponentsInChildren<Graphic>(true))if(graphic.gameObject!=v.expButton.gameObject)graphic.gameObject.SetActive(false);
            var expImage=v.expButton.GetComponent<Image>();expImage.color=Color.clear;
            if(expImage is UiRoundedPanel expRounded){expRounded.palette=UiPanelPalette.Custom;expRounded.paletteSprites=null;}
            v.multiplier.gameObject.SetActive(true);Bounds(v.multiplier.rectTransform,.36f,0,1,1);v.multiplier.color=new Color(.09f,.11f,.22f);v.multiplier.enableAutoSizing=true;v.multiplier.fontSizeMin=40;v.multiplier.fontSizeMax=48;
            var expIcon=v.expButton.transform.Find("CompactExpIcon") as RectTransform;if(expIcon==null)expIcon=Node("CompactExpIcon",v.expButton.transform);
            var ei=expIcon.GetComponent<Image>()??expIcon.gameObject.AddComponent<Image>();ei.sprite=Sprite("icon_exp");ei.preserveAspect=true;ei.raycastTarget=false;expIcon.gameObject.SetActive(true);Bounds(expIcon,0,.08f,.36f,.92f);
            layout.Apply();LowerWindowLayout.Apply(v);
        }
    }
}
