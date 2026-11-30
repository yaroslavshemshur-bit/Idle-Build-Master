using System;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Editor.UI
{
    public static class ResetPreparationBuilder
    {
        const string Root="Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab";
        const string Folder="Assets/Project/Prefabs/UI/ResetScreen/";
        static ResetScreenCatalog style;
        [MenuItem("IBM/UI/Build Reset Preparation")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before building Reset preparation.");
            if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Save the scene first.");
            var root=PrefabUtility.LoadPrefabContents(Root);
            try{Attach(root.GetComponentInChildren<HeroScreenView>(true));PrefabUtility.SaveAsPrefabAsset(root,Root);}
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        [MenuItem("IBM/UI/Update Seasonal Reset Footer")]
        public static void UpdateSeasonFooter()
        {
            const string path=Folder+"ResetPreparation.prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var flow=root.GetComponent<ResetPreparationPresenter>();
                style=flow.catalog;
                AddSeasonFooter(flow);
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        public static void Attach(HeroScreenView hero)
        {
            style=AssetDatabase.LoadAssetAtPath<ResetScreenCatalog>("Assets/Project/Content/Authoring/Presentation/ResetScreenCatalog.asset");
            if(style==null)throw new InvalidOperationException("Build ResetScreenCatalog before Reset preparation.");
            var row=BuildRow();var root=Node("ResetPreparation",null);
            var flow=root.gameObject.AddComponent<ResetPreparationPresenter>();flow.catalog=style;flow.rowPrefab=row;
            flow.powers=AssetDatabase.LoadAssetAtPath<PowerChoiceCatalog>("Assets/Project/Content/Authoring/Presentation/PowerChoiceCatalog.asset");
            flow.gear=hero.equipment.catalog;
            flow.card=Node("Card",root,0,.097f,1,style.shared.panelTop);var background=Skin(flow.card,style.shared.Sprite("owner.cream"));background.raycastTarget=true;
            flow.heading=Node("Header",flow.card);Skin(flow.heading,style.shared.Sprite("owner.header"));
            flow.title=Label("Title",flow.heading,42,Color.white);Fill(flow.title.rectTransform,.04f,.06f,.96f,.94f);flow.title.font=style.shared.font;
            var list=Node("Scroll",flow.card);flow.scroll=list.gameObject.AddComponent<ScrollRect>();flow.scroll.horizontal=false;flow.scroll.vertical=true;
            flow.scroll.movementType=ScrollRect.MovementType.Clamped;flow.scroll.scrollSensitivity=38;
            var viewport=Node("Viewport",list);viewport.gameObject.AddComponent<RectMask2D>();var hit=Skin(viewport,null);hit.color=Color.clear;hit.raycastTarget=true;
            var content=Node("Content",viewport,0,1,1,1);content.pivot=new Vector2(.5f,1);
            var group=content.gameObject.AddComponent<VerticalLayoutGroup>();group.padding=new RectOffset(14,14,14,14);group.spacing=12;
            group.childControlWidth=true;group.childControlHeight=true;group.childForceExpandWidth=true;group.childForceExpandHeight=false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            flow.scroll.viewport=viewport;flow.scroll.content=content;
            flow.rewardsRoot=RewardRow("ResetPointsReward",content,style.points,out flow.summary);
            flow.unlockRewardRoot=RewardRow("LibraryUnlockReward",content,flow.powers.IconFor("P004",true),out flow.unlockReward);
            flow.powersHeading=Block("PowersHeading",content,42);flow.powersHeading.fontStyle=FontStyles.Bold;
            flow.selectionHint=Block("SelectionHint",content,36);
            flow.powersRoot=Node("PortablePowers",content);var powerGroup=flow.powersRoot.gameObject.AddComponent<VerticalLayoutGroup>();powerGroup.spacing=10;
            powerGroup.childControlWidth=true;powerGroup.childControlHeight=true;powerGroup.childForceExpandWidth=true;powerGroup.childForceExpandHeight=false;
            flow.equipmentHeading=Block("EquipmentHeading",content,42);flow.equipmentHeading.fontStyle=FontStyles.Bold;
            flow.equipmentRoot=Node("SixEquippedSlots",content);flow.equipmentRoot.gameObject.AddComponent<LayoutElement>();
            var equipmentGroup=flow.equipmentRoot.gameObject.AddComponent<VerticalLayoutGroup>();equipmentGroup.spacing=10;
            equipmentGroup.childControlWidth=true;equipmentGroup.childControlHeight=true;
            equipmentGroup.childForceExpandWidth=true;equipmentGroup.childForceExpandHeight=false;
            flow.equipmentSlots=new ResetPreparationPresenter.EquipmentPreview[flow.gear.slots.Length];
            for(int i=0;i<flow.equipmentSlots.Length;i++)
            {
                var tile=Node(flow.gear.slots[i].id,flow.equipmentRoot);Skin(tile,style.rowBackground);
                tile.gameObject.AddComponent<LayoutElement>().preferredHeight=136;
                var icon=Skin(Node("ItemIcon",tile),flow.gear.slots[i].placeholder);icon.type=Image.Type.Simple;icon.preserveAspect=true;
                var name=Label("Name",tile,36,style.ink);name.alignment=TextAlignmentOptions.MidlineLeft;
                var chance=Label("RetentionChance",tile,34,style.ink);chance.alignment=TextAlignmentOptions.MidlineRight;
                flow.equipmentSlots[i]=new ResetPreparationPresenter.EquipmentPreview{root=tile,icon=icon,name=name,chance=chance};
            }
            flow.equipmentBody=Block("ResultEquipmentDetails",content,36);
            flow.help=InformationButton(Node("PreparationInformation",flow.card),out flow.helpText);
            flow.error=Block("Status",content,36);flow.error.color=new Color(.7f,.07f,.05f);
            var track=Node("Scrollbar",list);var trackHit=Skin(track,null);trackHit.color=Color.clear;trackHit.raycastTarget=true;
            var bar=track.gameObject.AddComponent<Scrollbar>();bar.direction=Scrollbar.Direction.BottomToTop;
            var handle=Node("Handle",track);var handleHit=Skin(handle,null);handleHit.color=Color.clear;handleHit.raycastTarget=true;
            var visual=Node("Visual",handle,19f/48,0,29f/48,1);var knob=Skin(visual,style.shared.Sprite("owner.mode"));knob.color=new Color(.27f,.49f,.77f,.9f);
            bar.handleRect=handle;bar.targetGraphic=knob;flow.scroll.verticalScrollbar=bar;flow.scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.Permanent;
            flow.footer=Node("Footer",flow.card);
            var backSprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Project/Art/UI/Settings/Owner/settings_close_red_base.png");
            flow.back=Button(Node("Back",flow.footer),backSprite);
            flow.back.image.pixelsPerUnitMultiplier=1.6f;
            flow.consequences=Label("ResetWarning",flow.footer,36,style.ink);
            flow.primaryButtonSprite=style.shared.button;
            flow.action=Button(Node("ResetAction",flow.footer),flow.primaryButtonSprite);flow.action.image.color=new Color(.58f,.26f,.85f);
            flow.backText=Caption(flow.back.transform);flow.actionText=Caption(flow.action.transform);
            flow.actionCurrency=Skin(Node("ResetPointsIcon",flow.action.transform,.84f,.16f,.97f,.84f),style.points);
            flow.actionCurrency.type=Image.Type.Simple;flow.actionCurrency.preserveAspect=true;
            AddSeasonFooter(flow);
            root.gameObject.SetActive(false);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+"ResetPreparation.prefab");UnityEngine.Object.DestroyImmediate(root.gameObject);
            var previous=hero.transform.Find("ResetPreparation");int sibling=previous!=null?previous.GetSiblingIndex():hero.transform.childCount;
            if(previous!=null)UnityEngine.Object.DestroyImmediate(previous.gameObject);
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,hero.transform);instance.name="ResetPreparation";instance.SetActive(false);
            instance.transform.SetSiblingIndex(sibling);
            hero.resetFlow=instance.GetComponent<ResetPreparationPresenter>();
        }
        static void AddSeasonFooter(ResetPreparationPresenter flow)
        {
            if(flow.eventToggle)return;
            var row=Node("Reset In Event",flow.footer);
            var background=Skin(row,style.rowBackground);
            background.raycastTarget=true;
            var box=Node("Check Box",row,0,.13f,.068f,.87f);
            box.offsetMin=new Vector2(16,0);
            var boxArt=Skin(box,style.shared.button);
            boxArt.color=new Color(.37f,.24f,.60f);
            var check=Skin(Node("Check Mark",box,.06f,.06f,.94f,.94f),
                AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Project/Art/UI/Settings/Owner/settings_connected_check.png"));
            check.type=Image.Type.Simple;
            check.preserveAspect=true;
            flow.eventToggle=row.gameObject.AddComponent<Toggle>();
            flow.eventToggle.targetGraphic=background;
            flow.eventToggle.graphic=check;
            flow.eventToggle.SetIsOnWithoutNotify(false);
            flow.eventLabel=Label("Event Name",row,42,style.ink);
            Fill(flow.eventLabel.rectTransform,.094f,.08f,.974f,.92f);
            flow.eventLabel.alignment=TextAlignmentOptions.MidlineLeft;
            flow.eventLabel.enableAutoSizing=true;
            flow.eventLabel.fontSizeMin=26;
            flow.eventLabel.fontSizeMax=42;
            flow.eventLabel.textWrappingMode=TextWrappingModes.NoWrap;
            row.gameObject.SetActive(false);
            flow.actionText.textWrappingMode=TextWrappingModes.NoWrap;
            flow.actionText.overflowMode=TextOverflowModes.Ellipsis;
            flow.actionEvent=Skin(Node("Event Mini Icon",flow.action.transform),null);
            flow.actionEvent.type=Image.Type.Simple;
            flow.actionEvent.preserveAspect=true;
            flow.actionEvent.gameObject.SetActive(false);
        }
        static ResetPortablePowerRow BuildRow()
        {
            var root=Node("ResetPortablePowerRow",null);root.sizeDelta=new Vector2(1000,136);
            var layout=root.gameObject.AddComponent<LayoutElement>();layout.preferredHeight=136;
            var row=root.gameObject.AddComponent<ResetPortablePowerRow>();row.background=Skin(root,style.rowBackground);
            row.toggle=Button(Node("Select",root,0,0,.86f,1),null);row.toggle.image.color=Color.clear;
            row.icon=Skin(Node("Icon",root,.015f,.10f,.12f,.9f),null);row.icon.type=Image.Type.Simple;row.icon.preserveAspect=true;
            row.title=Label("PowerName",root,42,style.ink);row.title.alignment=TextAlignmentOptions.MidlineLeft;
            var checkBox=Node("CheckBox",root);row.selectionBox=Skin(checkBox,style.shared.button);
            row.checkmark=Skin(Node("Checkmark",checkBox,.08f,.08f,.92f,.92f),AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Project/Art/UI/Settings/Owner/settings_connected_check.png"));
            row.checkmark.type=Image.Type.Simple;row.checkmark.preserveAspect=true;
            row.info=InformationButton(Node("Information",root),out _);row.Arrange(1000);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+"ResetPortablePowerRow.prefab");UnityEngine.Object.DestroyImmediate(root.gameObject);
            return prefab.GetComponent<ResetPortablePowerRow>();
        }
        static RectTransform RewardRow(string name,Transform parent,Sprite icon,out TMP_Text text)
        {
            var rect=Node(name,parent);rect.gameObject.AddComponent<LayoutElement>().preferredHeight=110;Skin(rect,style.rewardBackground);
            var image=Skin(Node("RewardIcon",rect,.025f,.1f,.17f,.9f),icon);image.type=Image.Type.Simple;image.preserveAspect=true;
            text=Label("Reward",rect,42,style.ink);text.alignment=TextAlignmentOptions.MidlineLeft;Fill(text.rectTransform,.20f,.08f,.98f,.92f);return rect;
        }
        static TMP_Text Block(string name,Transform parent,float size)
        {var text=Label(name,parent,size,style.ink);text.gameObject.AddComponent<LayoutElement>().preferredHeight=70;return text;}
        static TMP_Text Caption(Transform parent)
        {var text=Label("Caption",parent,48,Color.white);Fill(text.rectTransform,.04f,.06f,.96f,.94f);text.alignment=TextAlignmentOptions.Center;text.enableAutoSizing=true;text.fontSizeMin=40;text.fontSizeMax=48;return text;}
        static Button InformationButton(RectTransform rect,out TMP_Text caption)
        {
            var button=Button(rect,style.shared.button);button.image.color=new Color(.14f,.32f,.68f);
            caption=Caption(rect);caption.font=style.shared.font;caption.text="i";
            caption.fontSize=caption.fontSizeMin=caption.fontSizeMax=64;caption.enableAutoSizing=false;
            return button;
        }
        static TMP_Text Label(string name,Transform parent,float size,Color color)
        {var text=Node(name,parent).gameObject.AddComponent<TextMeshProUGUI>();text.font=style.shared.bodyFont??style.shared.font;text.fontSize=size;text.color=color;text.textWrappingMode=TextWrappingModes.Normal;text.raycastTarget=false;text.overflowMode=TextOverflowModes.Overflow;return text;}
        static Button Button(RectTransform rect,Sprite sprite)
        {var image=Skin(rect,sprite);image.raycastTarget=true;var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=image;rect.gameObject.AddComponent<ResetPurchaseGuard>();return button;}
        static Image Skin(RectTransform rect,Sprite sprite)
        {var image=rect.gameObject.AddComponent<Image>();image.sprite=sprite;image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=.72f;image.raycastTarget=false;return image;}
        static RectTransform Node(string name,Transform parent,float x0=0,float y0=0,float x1=1,float y1=1)
        {var obj=new GameObject(name,typeof(RectTransform));obj.transform.SetParent(parent,false);var rect=(RectTransform)obj.transform;Fill(rect,x0,y0,x1,y1);return rect;}
        static void Fill(RectTransform rect,float x0,float y0,float x1,float y1)
        {rect.anchorMin=new Vector2(x0,y0);rect.anchorMax=new Vector2(x1,y1);rect.offsetMin=rect.offsetMax=Vector2.zero;}
    }
}
