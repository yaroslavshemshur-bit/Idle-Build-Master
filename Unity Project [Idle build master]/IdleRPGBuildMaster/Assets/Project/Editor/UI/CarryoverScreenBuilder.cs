using System;
using IBM.Presentation.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Editor.UI
{
    public static class CarryoverScreenBuilder
    {
        [MenuItem("IBM/UI/Apply R14 Carry Controls")]
        public static void Apply()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before authoring.");
            const string path="Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab";var root=PrefabUtility.LoadPrefabContents(path);
            try{var flow=root.GetComponentInChildren<ResetPreparationPresenter>(true);flow.EnsureCarryControls();foreach(var slot in flow.equipmentSlots){var button=slot.chance.GetComponent<Button>()??slot.chance.gameObject.AddComponent<Button>();button.targetGraphic=slot.chance;slot.chance.raycastTarget=true;}PrefabUtility.SaveAsPrefabAsset(root,path);}
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
    }
}
