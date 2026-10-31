using System;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Editor.UI
{
    public static class ShopScreenBuilder
    {
        [MenuItem("IBM/UI/Apply R13 Shop")]
        public static void Apply()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before authoring.");
            const string path="Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var view=root.GetComponentInChildren<HeroScreenView>(true);var presenter=root.GetComponentInChildren<HeroScreenPresenter>(true);
                var shop=ShopPanel.Ensure(view,presenter.catalog);shop.RefreshView(false);shop.CloseOverlays();shop.SetVisible(false);
                var crystal=view.crystals.gameObject.GetComponent<Button>()??view.crystals.gameObject.AddComponent<Button>();crystal.targetGraphic=view.crystals;view.crystals.raycastTarget=true;
                foreach(var label in view.tabs[4].GetComponentsInChildren<TMP_Text>(true))
                {var localized=label.GetComponent<UiCatalogLabel>();if(localized!=null)UnityEngine.Object.DestroyImmediate(localized);label.text=ShopPanel.T("Магазин","Shop");}
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
    }
}
