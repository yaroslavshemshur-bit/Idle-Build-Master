using System;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Editor.UI
{
    // A scoped migration of the saved shell. Does not rebuild any screen/art/catalog.
    public static class HeroShellIntegrationBuilder
    {
        const string Prefab="Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab";
        [MenuItem("IBM/UI/Integrate Hero Shell")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play first.");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.isDirty)throw new InvalidOperationException("Save scene first.");
            var root=PrefabUtility.LoadPrefabContents(Prefab);
            try{Apply(root.GetComponentInChildren<HeroScreenView>(true));PrefabUtility.SaveAsPrefabAsset(root,Prefab);}
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();
            if(scene.path=="Assets/Scenes/HeroScreen.unity")EditorSceneManager.OpenScene(scene.path);
        }
        public static void Apply(HeroScreenView view)
        {
            var catalog=view.GetComponent<HeroScreenPresenter>()?.catalog;
            if(catalog==null)catalog=view.GetComponentInChildren<UiCatalogLabel>(true).catalog;
            var world=view.worldButton.transform;world.name="World";
            var worldLabel=world.Find("PowersLabel")??world.Find("WorldLabel");
            worldLabel.name="WorldLabel";Key(worldLabel.GetComponent<TMP_Text>(),"world");
            var worldIcon=world.Find("Lightning")??world.Find("WorldIcon");worldIcon.name="WorldIcon";
            worldIcon.GetComponent<Image>().sprite=catalog.Sprite("map");
            view.tabs[(int)GameplayPanel.Powers].transform.Find("Icon").GetComponent<Image>().sprite=catalog.Sprite("hud.lightning");
            Key(view.tabs[(int)GameplayPanel.Powers].transform.Find("Label").GetComponent<TMP_Text>(),"tab.2");
            // Reuse the existing HUD count/New elements on the new Powers tab.
            var count=(RectTransform)view.powerCount.transform.parent;
            count.SetParent(view.tabs[(int)GameplayPanel.Powers].transform,false);
            Bounds(count,.73f,.73f,1.0f,1.0f);count.name="PowerCount";
            view.powerNew.transform.SetParent(view.tabs[(int)GameplayPanel.Powers].transform,false);
            Bounds((RectTransform)view.powerNew.transform,.64f,.02f,1.03f,.26f);
            if(view.navigationBadges[(int)GameplayPanel.Powers]!=null)
                view.navigationBadges[(int)GameplayPanel.Powers].SetActive(false);
            var badge=view.navigationBadges[(int)GameplayPanel.Equipment];
            var image=badge.GetComponent<Image>();image.sprite=catalog.Sprite("owner.red");
            if(image is UiRoundedPanel skin){skin.paletteSprites=new Sprite[10];skin.paletteSprites[(int)skin.palette]=image.sprite;skin.SetPalette(skin.palette);}
            var badgeRect=(RectTransform)badge.transform;Bounds(badgeRect,.73f,.73f,1.0f,1.0f);
            var text=badge.GetComponentInChildren<TMP_Text>(true);text.gameObject.SetActive(true);text.text="";
            var label=text.GetComponent<UiCatalogLabel>();if(label!=null)UnityEngine.Object.DestroyImmediate(label);
            view.pendingEquipmentCount=text;text.enableAutoSizing=true;text.fontSizeMin=12;text.fontSizeMax=24;
            text.textWrappingMode=TextWrappingModes.NoWrap;
            badge.SetActive(false);count.gameObject.SetActive(false);view.powerNew.SetActive(false);
            if(view.swapResume!=null)view.swapResume.gameObject.SetActive(false);
            EditorUtility.SetDirty(view);
        }
        static void Key(TMP_Text text,string key)
        {text.GetComponent<UiCatalogLabel>().key=key;text.text=GameLocalization.ReadTable(GameLocalization.Language)[key];}
        static void Bounds(RectTransform rect,float x,float y,float x2,float y2)
        {rect.anchorMin=new Vector2(x,y);rect.anchorMax=new Vector2(x2,y2);rect.offsetMin=rect.offsetMax=Vector2.zero;rect.localScale=Vector3.one;}
    }
}
