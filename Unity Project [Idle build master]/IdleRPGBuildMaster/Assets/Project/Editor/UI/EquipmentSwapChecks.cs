using System;
using System.Collections.Generic;
using IBM.Application;
using IBM.Domain;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace IBM.Editor.UI
{
    // Isolated visual fixture: no real session, price formula, inventory or player save.
    public static class EquipmentSwapChecks
    {
        static HeroScreenPresenter Hero=>UnityEngine.Object.FindAnyObjectByType<HeroScreenPresenter>();
        static EquipmentSwapPresenter Screen=>Hero.view.equipmentSwap;
        static int sold,equipped;
        static bool bound;
        [InitializeOnLoadMethod]
        static void WatchPreview()
        {
            EditorApplication.playModeStateChanged+=state=>
            {
                if(!SessionState.GetBool("SwapQA.AutoPreview",false))return;
                if(state==PlayModeStateChange.EnteredPlayMode)EditorApplication.delayCall+=Bind;
                if(state==PlayModeStateChange.EnteredEditMode){SessionState.SetBool("SwapQA.AutoPreview",false);Restore();}
            };
        }
        [MenuItem("IBM/UI/Preview Equipment Swap")]
        public static void Preview()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before starting the isolated preview.");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/Scenes/HeroScreen.unity"||scene.isDirty)throw new InvalidOperationException("Open a saved HeroScreen first.");
            Prepare();SessionState.SetBool("SwapQA.AutoPreview",true);EditorApplication.isPlaying=true;
        }
        [MenuItem("IBM/UI/Swap Preview/1 Prepare (before Play)")]
        public static void Prepare(){EquipmentScreenChecks.Prepare();}
        [MenuItem("IBM/UI/Swap Preview/2 Show sample (in Play)")]
        public static void Bind()
        {
            if(!EditorApplication.isPlaying)throw new InvalidOperationException("Prepare, then enter Play first.");
            EquipmentScreenChecks.Bind();
            if(!bound){Screen.SellRequested+=OnSell;Screen.EquipRequested+=OnEquip;bound=true;}
            Sample();
        }
        static void OnSell(ulong id){if(id!=Screen.Data.Candidate.InstanceId)throw new InvalidOperationException("Wrong sale candidate.");sold++;}
        static void OnEquip(ulong id){if(id!=Screen.Data.Candidate.InstanceId)throw new InvalidOperationException("Wrong equip candidate.");equipped++;}
        public static void Sample()
        {
            Screen.Bind(null); // Clear deliberate visual stress overrides as well as the snapshot.
            var current=new EquippedItemData("Head","procedural-head",100,8,ItemRarity.Uncommon,true,
                new[]{new EquipmentStatData(CombatStat.Vitality,GameNumber.FromInt64(12))},Array.Empty<string>());
            var candidate=new EquippedItemData("Head","procedural-head",101,12,ItemRarity.Epic,true,
                new[]{new EquipmentStatData(CombatStat.Vitality,GameNumber.FromInt64(18)),new EquipmentStatData(CombatStat.Block,GameNumber.FromInt64(24))},Array.Empty<string>());
            if(!Hero.ShowEquipmentSwap(new EquipmentSwapData(current,candidate,GameNumber.FromInt64(400))))throw new InvalidOperationException("Swap did not open.");
        }
        public static void Empty()
        {var data=Screen.Data;Hero.ShowEquipmentSwap(new EquipmentSwapData(null,data.Candidate,data.SaleExp));}
        public static void Named()
        {
            Hero.ShowEquipmentSwap(new EquipmentSwapData(null,new EquippedItemData("Accessory","hobgoblin-bulwark",102,70,ItemRarity.None,false,
                Array.Empty<EquipmentStatData>(),new[]{"item.hobgoblin-bulwark"}),null));
        }
        public static void Stress()
        {
            Sample();Screen.newCard.itemName.text="Очень длинное название нового предмета для проверки переноса";
            Screen.newCard.special.text="Особое свойство: максимальный урон увеличивается на 50% от текущего значения Блока. Дополнительная строка для проверки многострочного варианта.";
            Screen.newCard.statValues[0].text="+9.99e120";Screen.Invalidate();Screen.Reflow();
        }
        public static object LayoutReport()
        {
            Canvas.ForceUpdateCanvases();Screen.Reflow();Canvas.ForceUpdateCanvases();
            var problems=new List<string>();
            if(!Screen.gameObject.activeInHierarchy||Hero.view.equipment.gameObject.activeSelf||Hero.view.panel.gameObject.activeSelf)problems.Add("Shell panels overlap");
            foreach(var card in new[]{Screen.currentCard,Screen.newCard})
            {
                Check(card.itemName,problems);if(card.specialBack.gameObject.activeSelf)Check(card.special,problems);
                if(card.rarity.gameObject.activeInHierarchy)Check(card.rarity,problems);
                foreach(var t in card.statNames)if(t.gameObject.activeInHierarchy)Check(t,problems);
                foreach(var t in card.statValues)if(t.gameObject.activeInHierarchy)Check(t,problems);
                float bottom=-card.statsRect.anchoredPosition.y+card.statsRect.rect.height;
                if(bottom>-card.specialRect.anchoredPosition.y+.1f)problems.Add("Stats overlap special");
            }
            foreach(var t in new[]{Screen.title,Screen.currentLabel,Screen.newLabel,Screen.sellText,Screen.equipmentText,Screen.equipText})Check(t,problems);
            var viewport=Bounds(Screen.scroll.viewport);var actions=Bounds(Screen.actions);
            var navigation=Bounds(Hero.view.navigation);
            if(viewport.yMin<actions.yMax-1)problems.Add("Actions overlap comparison viewport");
            if(actions.yMin<navigation.yMax-1)problems.Add("Actions overlap navigation");
            return new { success=problems.Count==0,problems=string.Join("; ",problems),language=GameLocalization.Language,columns=Screen.Columns,
                content=Screen.scroll.content.rect.height,viewport=Screen.scroll.viewport.rect.height,
                cardWidth=((RectTransform)Screen.newCard.transform).rect.width,cardHeight=((RectTransform)Screen.newCard.transform).rect.height,
                cardScale=Screen.newCard.transform.localScale.x,sellEnabled=Screen.sell.interactable,frame=Time.frameCount };
        }
        static void Check(TMP_Text text,List<string> errors)
        {
            text.ForceMeshUpdate();
            if(text.textBounds.size.x>text.rectTransform.rect.width+2||text.preferredHeight>text.rectTransform.rect.height+2)errors.Add(text.name+": text overflow");
        }
        static Rect Bounds(RectTransform rect)
        {var corners=new Vector3[4];rect.GetWorldCorners(corners);return new Rect(corners[0],corners[2]-corners[0]);}
        public static object Interactions()
        {
            Sample();Screen.currentCard.inspect.onClick.Invoke();bool current=Hero.view.dialog.activeSelf;
            Hero.view.dialogClose.onClick.Invoke();Screen.newCard.inspect.onClick.Invoke();bool candidate=Hero.view.dialog.activeSelf;
            Hero.view.dialogClose.onClick.Invoke();ulong id=Screen.Data.Candidate.InstanceId;
            Screen.equipment.onClick.Invoke();bool browse=Hero.view.equipment.gameObject.activeSelf&&!Hero.view.swapResume.gameObject.activeSelf&&!Screen.gameObject.activeSelf;
            Hero.view.tabs[(int)GameplayPanel.Equipment].onClick.Invoke();bool resume=Screen.gameObject.activeSelf&&Screen.Data.Candidate.InstanceId==id;
            sold=equipped=0;Screen.sell.onClick.Invoke();Screen.sell.onClick.Invoke();
            bool once=sold==1&&!Screen.sell.interactable&&!Screen.equip.interactable;
            Screen.equipment.onClick.Invoke();Hero.view.tabs[(int)GameplayPanel.Equipment].onClick.Invoke();
            bool busyPreserved=!Screen.equip.interactable;
            Screen.SetBusy(false);Screen.equip.onClick.Invoke();Screen.equip.onClick.Invoke();bool equipOnce=equipped==1;
            Named();bool unknownPrice=!Screen.sell.interactable;
            Screen.sell.onClick.Invoke();unknownPrice&=sold==1;
            Hero.ClearEquipmentSwap();bool cleared=Screen.Data==null&&!Hero.view.swapResume.gameObject.activeSelf&&Hero.view.equipment.gameObject.activeSelf;
            Sample();
            if(!current||!candidate||!browse||!resume||!once||!busyPreserved||!equipOnce||!unknownPrice||!cleared)throw new InvalidOperationException("Swap callback or lifecycle check failed.");
            return new { success=true,currentInspection=current,newInspection=candidate,browse,resume,saleOnce=once,equipOnce,busyPreserved,unknownPriceDisabled=unknownPrice,cleared,
                actualGameplayCommands=0,fixtureSaleEvents=sold,fixtureEquipEvents=equipped };
        }
        [MenuItem("IBM/UI/Swap Preview/3 Restore (after stopping Play)")]
        public static void Restore(){bound=false;EquipmentScreenChecks.Restore();}
    }
}
