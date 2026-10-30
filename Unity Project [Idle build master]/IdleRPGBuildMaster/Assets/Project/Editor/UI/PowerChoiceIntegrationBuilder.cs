using System;
using IBM.Authoring;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Editor.UI
{
    // Add only missing choice controls; retain the approved cards, skins, fonts and shell.
    public static class PowerChoiceIntegrationBuilder
    {
        const string Folder="Assets/Project/Prefabs/UI/PowerChoice/";
        [MenuItem("IBM/UI/Integrate Power Choice")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play first.");
            Edit(Folder+"PowerChoiceCard.prefab",root=>EnsureInfo(root.GetComponent<PowerChoiceCardView>()));
            Edit(Folder+"PowerChoicePanel.prefab",root=>ApplyPanel(root.GetComponent<PowerChoicePanelPresenter>()));
            Edit("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab",root=>ApplyHero(root.GetComponentInChildren<HeroScreenView>(true)));
            // Save only owned assets; do not save unrelated dirty font caches or the owner's scene.
            AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadAssetAtPath<PowerChoiceCatalog>("Assets/Project/Content/Authoring/Presentation/PowerChoiceCatalog.asset"));
        }
        [MenuItem("IBM/UI/Apply R19 Power Choice")]
        public static void ApplyR19()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play first.");
            Edit(Folder+"PowerChoicePanel.prefab",root=>ApplyPanel(root.GetComponent<PowerChoicePanelPresenter>()));
        }
        internal static void Edit(string path,Action<GameObject> action)
        {
            string original=System.IO.File.ReadAllText(path);
            var root=PrefabUtility.LoadPrefabContents(path);
            try{action(root);PrefabUtility.SaveAsPrefabAsset(root,path);}
            finally{PrefabUtility.UnloadPrefabContents(root);}
            // Preserve untouched YAML lines verbatim; trim only newly serialized values.
            // Existing scenes contain mixed empty-value whitespace, which is not this migration's scope.
            var blocks=new System.Collections.Generic.Dictionary<string,System.Collections.Generic.Dictionary<string,string>>();
            string block="";
            foreach(var line in original.Split('\n'))
            {
                var raw=line.TrimEnd('\r');var key=raw.TrimEnd();if(key.StartsWith("--- !u!"))block=key;
                if(!blocks.ContainsKey(block))blocks[block]=new System.Collections.Generic.Dictionary<string,string>();
                if(!blocks[block].ContainsKey(key))blocks[block][key]=raw;
            }
            var lines=System.IO.File.ReadAllText(path).Split('\n');block="";
            for(int i=0;i<lines.Length;i++)
            {
                var key=lines[i].TrimEnd();if(key.StartsWith("--- !u!"))block=key;
                lines[i]=blocks.TryGetValue(block,out var old)&&old.TryGetValue(key,out var raw)?raw:key;
            }
            System.IO.File.WriteAllText(path,string.Join("\n",lines),new System.Text.UTF8Encoding(false));
            AssetDatabase.ImportAsset(path);
        }
        public static void EnsureInfo(PowerChoiceCardView card)
        {
            if(card.info!=null)return;
            var shared=AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>("Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset");
            card.info=Button("Information",card.transform,shared,out var label);label.text="i";label.fontSize=34;
        }
        public static void ApplyHero(HeroScreenView hero)
        {
            if(hero.powerInfo!=null)return;
            var viewport=Node("PowerCandidateInformation",hero.dialogBody.transform.parent);
            viewport.anchorMin=new Vector2(.06f,.16f);viewport.anchorMax=new Vector2(.94f,.86f);
            viewport.gameObject.AddComponent<RectMask2D>();var hit=viewport.gameObject.AddComponent<Image>();hit.color=Color.clear;
            var view=viewport.gameObject.AddComponent<PowerChoiceInfoView>();
            var content=Node("Content",viewport);content.anchorMin=new Vector2(0,1);content.anchorMax=Vector2.one;content.pivot=new Vector2(.5f,1);
            var layout=content.gameObject.AddComponent<VerticalLayoutGroup>();layout.spacing=16;layout.padding=new RectOffset(12,12,8,8);
            layout.childControlHeight=true;layout.childControlWidth=true;layout.childForceExpandHeight=false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            view.icon=Node("PowerIcon",content).gameObject.AddComponent<Image>();view.icon.preserveAspect=true;view.icon.raycastTarget=false;
            view.icon.gameObject.AddComponent<LayoutElement>().preferredHeight=112;
            view.body=Text("Description",content,hero.powerChoice.catalog.shared,32);view.body.gameObject.AddComponent<LayoutElement>();
            view.scroll=viewport.gameObject.AddComponent<ScrollRect>();view.scroll.viewport=viewport;view.scroll.content=content;view.scroll.horizontal=false;
            view.scroll.movementType=ScrollRect.MovementType.Clamped;view.scroll.scrollSensitivity=36;
            hero.powerInfo=view;view.gameObject.SetActive(false);EditorUtility.SetDirty(hero);
        }
        public static void ApplyPanel(PowerChoicePanelPresenter panel)
        {
            EnsurePresentation(panel.catalog);
            var shared=panel.catalog.shared;
            var cards=new System.Collections.Generic.List<PowerChoiceCardView>(panel.cards);
            while(cards.Count<7)
            {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"PowerChoiceCard.prefab");
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,panel.scroll.content);
                instance.name="PowerOption_"+cards.Count;cards.Add(instance.GetComponent<PowerChoiceCardView>());
            }
            panel.cards=cards.ToArray();foreach(var card in panel.cards)EnsureInfo(card);
            if(panel.context==null)panel.context=Text("OfferContext",panel.transform,shared,28);
            if(panel.ownedScroll==null)
            {
                var viewport=Node("CurrentBuild",panel.transform);viewport.gameObject.AddComponent<RectMask2D>();
                var image=viewport.gameObject.AddComponent<Image>();image.color=Color.clear;
                panel.owned=Text("BuildText",viewport,shared,28);
                panel.owned.rectTransform.anchorMin=new Vector2(0,1);panel.owned.rectTransform.anchorMax=Vector2.one;
                panel.owned.rectTransform.pivot=new Vector2(.5f,1);
                panel.ownedScroll=viewport.gameObject.AddComponent<ScrollRect>();panel.ownedScroll.viewport=viewport;
                panel.ownedScroll.content=panel.owned.rectTransform;panel.ownedScroll.horizontal=false;
                panel.ownedScroll.movementType=ScrollRect.MovementType.Clamped;panel.ownedScroll.scrollSensitivity=36;
            }
            if(panel.confirm==null)panel.confirm=Button("ConfirmPower",panel.transform,shared,out panel.confirmText);
            if(panel.myPowers==null)panel.myPowers=Button("MyPowers",panel.transform,shared,out panel.myPowersText);
            if(panel.error==null)panel.error=Text("ChoiceError",panel.transform,shared,28);
            panel.Bind(null);EditorUtility.SetDirty(panel);
        }
        static void EnsurePresentation(PowerChoiceCatalog choice)
        {
            if(choice.presentation==null)
            {
                const string path="Assets/Project/Content/Authoring/Presentation/PowerChoicePresentation.asset";
                var presentation=AssetDatabase.LoadAssetAtPath<PowerPresentationCatalog>(path);
                if(presentation==null)
                {
                    presentation=ScriptableObject.CreateInstance<PowerPresentationCatalog>();
                    presentation.fallbackIcon=choice.shared.Sprite("hud.lightning");
                    var content=AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
                    presentation.entries=new PowerPresentationCatalog.Entry[content.powers.Length];
                    for(int i=0;i<content.powers.Length;i++)presentation.entries[i]=new PowerPresentationCatalog.Entry{powerId=content.powers[i].id};
                    AssetDatabase.CreateAsset(presentation,path);
                }
                choice.presentation=presentation;EditorUtility.SetDirty(choice);
            }
            choice.presentation.Validate();
        }
        static RectTransform Node(string name,Transform parent)
        {
            var node=new GameObject(name,typeof(RectTransform));node.transform.SetParent(parent,false);
            var rect=(RectTransform)node.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
            rect.offsetMin=rect.offsetMax=Vector2.zero;return rect;
        }
        static TMP_Text Text(string name,Transform parent,HeroScreenCatalog shared,float size)
        {
            var text=Node(name,parent).gameObject.AddComponent<TextMeshProUGUI>();text.font=shared.bodyFont??shared.font;
            text.fontSize=size;text.color=shared.ink;text.textWrappingMode=TextWrappingModes.Normal;
            text.overflowMode=TextOverflowModes.Overflow;text.raycastTarget=false;return text;
        }
        static Button Button(string name,Transform parent,HeroScreenCatalog shared,out TMP_Text label)
        {
            var node=Node(name,parent);var image=node.gameObject.AddComponent<Image>();
            image.sprite=shared.Sprite("owner.mode");image.type=Image.Type.Sliced;
            var button=node.gameObject.AddComponent<Button>();button.targetGraphic=image;
            label=Text("Label",node,shared,34);label.font=shared.font;label.alignment=TextAlignmentOptions.Center;
            label.rectTransform.offsetMin=new Vector2(16,6);label.rectTransform.offsetMax=new Vector2(-16,-6);
            return button;
        }
    }
}
