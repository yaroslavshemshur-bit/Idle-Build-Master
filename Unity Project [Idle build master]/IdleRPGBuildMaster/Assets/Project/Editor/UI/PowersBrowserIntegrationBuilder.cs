using System;
using IBM.Presentation.UI;
using UnityEditor;
using UnityEngine;

namespace IBM.Editor.UI
{
    public static class PowersBrowserIntegrationBuilder
    {
        const string Content="Assets/Project/Content/Authoring/Presentation/";
        [MenuItem("IBM/UI/Integrate Powers Browser")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play first.");
            var style=AssetDatabase.LoadAssetAtPath<PowerChoiceCatalog>(Content+"PowersBrowserCardStyle.asset");
            EnsurePresentation(style);AssetDatabase.SaveAssetIfDirty(style);
            PowerChoiceIntegrationBuilder.Edit("Assets/Project/Prefabs/UI/PowersBrowser/PowerListCard.prefab",root=>
            {
                var view=root.GetComponent<PowerChoiceCardView>();view.browseMode=true;
                view.Bind(style,null);view.selection.enabled=false;
                view.title.text=view.description.text=view.level.text="";
                view.icon.sprite=style.presentation.fallbackIcon;view.icon.enabled=true;
            });
        }
        public static void EnsurePresentation(PowerChoiceCatalog style)
        {
            if(style.presentation!=null){style.presentation.Validate();return;}
            const string path=Content+"PowersBrowserPresentation.asset";
            var presentation=AssetDatabase.LoadAssetAtPath<PowerPresentationCatalog>(path);
            if(presentation==null)
            {
                var choice=AssetDatabase.LoadAssetAtPath<PowerChoiceCatalog>(Content+"PowerChoiceCatalog.asset");
                presentation=UnityEngine.Object.Instantiate(choice.presentation);presentation.name="PowersBrowserPresentation";
                AssetDatabase.CreateAsset(presentation,path);
            }
            presentation.Validate();style.presentation=presentation;EditorUtility.SetDirty(style);
        }
    }
}
