using System;
using System.Collections.Generic;
using System.Reflection;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Presentation;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace IBM.Editor.UI
{
    // Visual fixtures run with the real GameRoot inactive: player saves are never loaded or written.
    public static class EquipmentScreenChecks
    {
        static PreviewPort fixture;
        static string previousLanguage;
        static bool hadPreference;
        static string previousPreference;
        static int generation;
        static readonly string[] Slots={"Weapon","Head","Chest","Gloves","Boots","Accessory"};

        public static void Prepare()
        {
            previousLanguage=GameLocalization.Language;
            hadPreference=PlayerPrefs.HasKey(GameLocalization.PreferenceKey);
            previousPreference=PlayerPrefs.GetString(GameLocalization.PreferenceKey);
            SessionState.SetString("EquipmentQA.Language",previousLanguage);
            SessionState.SetBool("EquipmentQA.HadPreference",hadPreference);
            SessionState.SetString("EquipmentQA.Preference",previousPreference);
            IBM.Editor.LocalizationDisplayChecks.Prepare();
            HeroScreenPreview.Size(1206,2622);
        }
        public static void Bind()
        {
            IBM.Editor.LocalizationDisplayChecks.Bind();
            var presenter=UnityEngine.Object.FindAnyObjectByType<HeroScreenPresenter>();
            var model=(HeroScreenData)typeof(HeroScreenPresenter).GetField("model",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(presenter);
            fixture=new PreviewPort(model);presenter.Bind(fixture);
            foreach(var portrait in UnityEngine.Object.FindObjectsByType<DesktopPortraitWindow>(FindObjectsSortMode.None))portrait.editorPreview=false;
            Mixed();
        }
        public static void Mixed()
        {
            if(fixture==null)throw new InvalidOperationException("Bind fixture first.");
            generation++;
            var items=new List<EquippedItemData>();
            for(int i=0;i<6;i++)
            {
                int count=new[]{1,1,2,2,3,3}[i];var stats=new List<EquipmentStatData>();
                stats.Add(new EquipmentStatData((CombatStat)(i%4),GameNumber.FromInt64(14+i)));
                if(count>1)stats.Add(new EquipmentStatData(i%2==0?CombatStat.MaxHp:CombatStat.Block,GameNumber.FromInt64(120+i*20)));
                if(count>2)stats.Add(new EquipmentStatData(CombatStat.AttackSpeedRating,GameNumber.Create(21,-2)));
                items.Add(new EquippedItemData(Slots[i],"procedural-"+Slots[i].ToLowerInvariant(),(ulong)(i+1),5+i*3+generation,
                    (ItemRarity)(i+1),true,stats,Array.Empty<string>()));
            }
            fixture.Items=items.AsReadOnly();
            var presenter=UnityEngine.Object.FindAnyObjectByType<HeroScreenPresenter>();
            presenter.view.tabs[1].onClick.Invoke();presenter.view.equipment.Refresh();
            presenter.view.equipment.scroll.verticalNormalizedPosition=1;
        }
        public static void Empty()
        {fixture.Items=Array.Empty<EquippedItemData>();UnityEngine.Object.FindAnyObjectByType<HeroScreenPresenter>().view.equipment.Refresh();}
        public static void Named()
        {
            Mixed();
            var items=new List<EquippedItemData>(fixture.Items);
            items[5]=new EquippedItemData("Accessory","hobgoblin-bulwark",99,70,ItemRarity.None,false,
                Array.Empty<EquipmentStatData>(),new[]{"item.hobgoblin-bulwark"});
            fixture.Items=items.AsReadOnly();UnityEngine.Object.FindAnyObjectByType<HeroScreenPresenter>().view.equipment.Refresh();
        }
        public static void Stress()
        {
            Mixed();var screen=UnityEngine.Object.FindAnyObjectByType<HeroScreenPresenter>().view.equipment;
            screen.cards[0].itemName.text="Очень длинное название предмета для проверки переноса";
            screen.cards[0].specialBack.gameObject.SetActive(true);
            screen.cards[0].special.text="Особое свойство: максимальный урон увеличивается на 50% от текущего значения Блока. Проверка длинного описания на узком экране.";
            screen.cards[0].statValues[0].text="+9.99e120";
            screen.grid.Invalidate();screen.grid.Reflow();
        }
        public static object LayoutReport()
        {
            var hero=UnityEngine.Object.FindAnyObjectByType<HeroScreenPresenter>();var screen=hero.view.equipment;
            Canvas.ForceUpdateCanvases();screen.grid.Reflow();Canvas.ForceUpdateCanvases();
            var problems=new List<string>();
            if(hero.SelectedTab!=1||hero.view.panel.gameObject.activeSelf||!screen.gameObject.activeSelf)problems.Add("Navigation state");
            if(screen.cards.Length!=6)problems.Add("Six slots");
            foreach(var card in screen.cards)
            {
                card.itemName.ForceMeshUpdate();card.special.ForceMeshUpdate();
                if(card.itemName.preferredHeight>card.itemName.rectTransform.rect.height+2)problems.Add(card.SlotId+": title clipped");
                if(card.specialBack.gameObject.activeSelf&&card.special.preferredHeight>card.special.rectTransform.rect.height+2)problems.Add(card.SlotId+": effect clipped");
                foreach(var value in card.statValues)
                {
                    if(!value.transform.parent.gameObject.activeSelf)continue;
                    value.ForceMeshUpdate();
                    if(value.textBounds.size.x>value.rectTransform.rect.width+2)problems.Add(card.SlotId+": stat value overflow");
                }
                foreach(var label in card.statNames)
                {
                    if(!label.transform.parent.gameObject.activeSelf)continue;
                    label.ForceMeshUpdate();
                    if(label.textBounds.size.y>label.rectTransform.rect.height+2||label.textBounds.size.x>label.rectTransform.rect.width+2)
                        problems.Add(card.SlotId+": stat label clipped");
                }
                if(card.rarity.gameObject.activeInHierarchy&&card.rarity.preferredHeight>card.rarity.rectTransform.rect.height+2)problems.Add(card.SlotId+": rarity clipped");
            }
            var grid=screen.grid.GetComponent<UnityEngine.UI.GridLayoutGroup>();
            return new { success=problems.Count==0,problems=string.Join("; ",problems),frame=Time.frameCount,language=GameLocalization.Language,
                columns=grid.constraintCount,cellWidth=grid.cellSize.x,cellHeight=grid.cellSize.y,content=screen.scroll.content.rect.height,viewport=screen.scroll.viewport.rect.height };
        }
        public static object Interactions()
        {
            var hero=UnityEngine.Object.FindAnyObjectByType<HeroScreenPresenter>();var screen=hero.view.equipment;
            screen.cards[0].inspect.onClick.Invoke();bool inspection=hero.view.dialog.activeSelf;
            hero.view.dialogClose.onClick.Invoke();screen.info.onClick.Invoke();bool info=hero.view.dialog.activeSelf;
            hero.view.dialogClose.onClick.Invoke();hero.view.tabs[0].onClick.Invoke();bool heroTab=hero.view.panel.gameObject.activeSelf&&!screen.gameObject.activeSelf;
            hero.view.tabs[1].onClick.Invoke();bool equipment=screen.gameObject.activeSelf&&!hero.view.panel.gameObject.activeSelf;
            if(!inspection||!info||!heroTab||!equipment)throw new InvalidOperationException("Equipment UI callback failed.");
            return new { inspection,info,heroTab,equipment,gameplayCommands=fixture.Commands };
        }
        public static object Projection()
        {
            var authored=AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
            var balance=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
            var content=authored.Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),balance);
            var versions=new VersionStamp(GameSnapshotDto.CurrentSchemaVersion,1,1,Pcg32.AlgorithmVersion,authored.contentVersion);
            var state=(GameState)typeof(GameRoot).GetMethod("NewGame",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{content,versions});
            var ids=new[]{new ContentId("affix.strength")};
            state.Run.Inventory.Add(new ItemInstanceState{InstanceId=1,DefinitionId=new ContentId("procedural-weapon"),ItemLevel=70,Procedural=true,Rarity=ItemRarity.Common,AffixIds=ids});
            state.Run.Inventory.Add(new ItemInstanceState{InstanceId=2,DefinitionId=new ContentId("hobgoblin-bulwark"),ItemLevel=70});
            state.Run.EquippedItems["Weapon"]=1;state.Run.NextItemSequence=3;
            var session=new GameSession(state,content);var data=session.ReadEquipmentScreen(balance);
            if(data.Count!=1||data[0].InstanceId!=1||data[0].Stats.Count!=1||data[0].Stats[0].Value.CompareTo(GameNumber.FromInt64(14))!=0)
                throw new InvalidOperationException("Equipment projection exposed spare gear or incorrect affix magnitude.");
            long revision=session.ReadView().Revision;
            session.ReadEquipmentScreen(balance);
            if(session.ReadView().Revision!=revision)throw new InvalidOperationException("Reading equipment mutated state.");
            return new { success=true,equippedOnly=true,statValue=14,readOnly=true };
        }
        public static object LegacyCard()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Check saved prefab outside Play.");
            var root=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/EquipmentScreen/EquipmentCard.prefab");
            try
            {
                var card=root.GetComponent<EquipmentCardView>();
                var catalog=AssetDatabase.LoadAssetAtPath<EquipmentScreenCatalog>("Assets/Project/Content/Authoring/Presentation/EquipmentScreenCatalog.asset");
                var stats=new List<EquipmentStatData>();
                for(int i=0;i<6;i++)stats.Add(new EquipmentStatData(CombatStat.Strength,GameNumber.FromInt64(i+1)));
                card.Bind(catalog,catalog.slots[0],new EquippedItemData("Weapon","procedural-weapon",100,70,ItemRarity.Godlike,true,stats,Array.Empty<string>()));
                float height=card.MeasureHeight(370);((RectTransform)card.transform).sizeDelta=new Vector2(370,height);card.Arrange(370,height);
                float statsBottom=-card.statsRect.anchoredPosition.y+card.statsRect.rect.height;
                float moreTop=-card.overflow.rectTransform.anchoredPosition.y;
                float moreBottom=moreTop+card.overflow.rectTransform.rect.height;
                float specialTop=-card.specialRect.anchoredPosition.y;
                if(!card.overflow.gameObject.activeSelf||moreTop<statsBottom||moreBottom>specialTop||card.InspectionBody().Split('\n').Length<8)
                    throw new InvalidOperationException("Legacy affixes lost or overlap the normal stat/effect areas.");
                return new { success=true,legacyAffixes=6,cardHeight=height,statsBottom,moreTop,moreBottom,specialTop };
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        public static void Restore()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before Restore.");
            previousLanguage=SessionState.GetString("EquipmentQA.Language",GameLocalization.DefaultLanguage);
            hadPreference=SessionState.GetBool("EquipmentQA.HadPreference",false);
            previousPreference=SessionState.GetString("EquipmentQA.Preference","");
            if(previousLanguage!=null)GameLocalization.SetLanguage(previousLanguage);
            if(hadPreference)PlayerPrefs.SetString(GameLocalization.PreferenceKey,previousPreference);
            else PlayerPrefs.DeleteKey(GameLocalization.PreferenceKey);
            PlayerPrefs.Save();fixture=null;
            EditorSceneManager.OpenScene("Assets/Scenes/HeroScreen.unity");HeroScreenPreview.Size(1206,2622);
        }
        sealed class PreviewPort:IHeroScreenPort,IEquipmentScreenPort
        {
            readonly HeroScreenData hero;
            public IReadOnlyList<EquippedItemData> Items=Array.Empty<EquippedItemData>();
            public int Commands;
            public PreviewPort(HeroScreenData value){hero=value;}
            public HeroScreenData Read(int mode)=>hero;
            public IReadOnlyList<EquippedItemData> ReadEquipment()=>Items;
            public CommandResult Buy(PrimaryStatKind stat,long count){Commands++;throw new InvalidOperationException("Preview commands disabled.");}
            public CommandResult AutoPush(bool value){Commands++;throw new InvalidOperationException("Preview commands disabled.");}
            public CommandResult Choose(string id){Commands++;throw new InvalidOperationException("Preview commands disabled.");}
        }
    }
}
