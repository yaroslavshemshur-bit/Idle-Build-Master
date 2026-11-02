using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IBM.Editor.UI
{
    // Isolated presentation fixture. Prices/levels are sample strings, never balance formulas.
    public static class ResetScreenChecks
    {
        static HeroScreenPresenter Hero=>UnityEngine.Object.FindAnyObjectByType<HeroScreenPresenter>();
        static ResetPanelPresenter Screen=>Hero.view.reset;
        static readonly List<LayoutResult> layouts=new List<LayoutResult>();
        static InteractionResult interactions;
        static ScrollResult scrollInput;
        static int purchases,preparations,lastBatch;
        static string lastId;
        static bool bound;
        [InitializeOnLoadMethod] static void Watch()
        {
            EditorApplication.playModeStateChanged+=state=>
            {
                if(!SessionState.GetBool("ResetQA.Auto",false))return;
                if(state==PlayModeStateChange.EnteredPlayMode)EditorApplication.delayCall+=Bind;
                if(state==PlayModeStateChange.EnteredEditMode)
                {SessionState.SetBool("ResetQA.Auto",false);bound=false;EquipmentScreenChecks.Restore();}
            };
        }
        [MenuItem("IBM/UI/Preview Reset Screen")]
        public static void Preview()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before isolated Reset preview.");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/Scenes/HeroScreen.unity"||scene.isDirty)throw new InvalidOperationException("Open a saved HeroScreen first.");
            if(Hero.view.reset==null)throw new InvalidOperationException("Build Reset Screen first.");
            EquipmentScreenChecks.Prepare();SessionState.SetBool("ResetQA.Auto",true);EditorApplication.isPlaying=true;
        }
        public static void Bind()
        {
            EquipmentScreenChecks.Bind();
            if(!bound){Screen.PurchaseRequested+=Buy;Screen.PrepareRequested+=Prepare;bound=true;}
            layouts.Clear();interactions=null;scrollInput=null;purchases=preparations=0;Sample();
        }
        static void Buy(string id,int batch){purchases++;lastId=id;lastBatch=batch;Message();}
        static void Prepare(){preparations++;Message();}
        static void Message()
        {
            var v=Hero.view;v.dialog.SetActive(true);v.dialogTitle.text=GameLocalization.Text("reset.preview.title");
            v.dialogBody.text=GameLocalization.Text("reset.preview.action");v.dialogConfirm.gameObject.SetActive(false);v.dialogClose.gameObject.SetActive(true);
        }
        public static ResetPanelData SampleData(bool stress=false,bool locked=false)
        {
            string[] ids={"exp","str","vit","agi","dex","choices","powers","compression","equipment","regen","overkill","limit","amp.str","amp.vit","amp.agi","amp.dex"};
            string[] icons={"exp","str","vit","agi","dex","powers","lock","stage","equipment","regen","overkill","limit","str","vit","agi","dex"};
            int[] levels={5,3,0,2,1,1,0,0,0,0,0,5,0,0,0,0};
            string[] current={"x2.0","x1.6","x1.0","x1.4","x1.2","+1","+0","+0","0%","0%","0%","100%","x1.0","x1.0","x1.0","x1.0"};
            string[] next={"x2.2","x1.8","x1.2","x1.6","x1.4","+2","+1","+1","5%","10%","10%","100%","x1.1","x1.1","x1.1","x1.1"};
            string[] price={"3","2","1","2","2","3","3","2","4","3","4","—","2","2","2","2"};
            var rows=new List<ResetUpgradeData>();
            for(int i=0;i<ids.Length;i++)
            {
                var quotes=new[]{new ResetQuoteData(next[i],price[i],i!=14),new ResetQuoteData(i<5?"x3.8":"+10","30"),new ResetQuoteData(i<5?"x10.0":"+20","90")};
                if(stress&&i==0)quotes=new[]{new ResetQuoteData("x9.99e120","9.99e120"),new ResetQuoteData("x9.99e120","9.99e120"),new ResetQuoteData("x9.99e120","9.99e120")};
                rows.Add(new ResetUpgradeData("reset.preview."+ids[i],stress&&i==0?"reset.preview.stress.name":"reset.upgrade."+ids[i]+".name",
                    stress&&i==0?"reset.preview.stress.description":"reset.upgrade."+ids[i]+".description",icons[i],stress&&i==0?123456:levels[i],stress&&i==0?999999:i==5?20:i==11?5:50,
                    stress&&i==0?"x9.99e120":current[i],quotes,i==6?"reset.preview.unlock":null,i==11));
            }
            return new ResetPanelData(stress?"9.99e120":"12",stress?"+9.99e120":"+25",rows,!locked);
        }
        [MenuItem("IBM/UI/Reset Preview/Sample (Play)")]
        public static void Sample()
        {
            var rect=(RectTransform)Screen.transform;rect.offsetMin=rect.offsetMax=Vector2.zero;
            if(!Hero.ShowResetPreview(SampleData()))throw new InvalidOperationException("Reset preview did not open.");
        }
        public static void Stress(){Hero.ShowResetPreview(SampleData(true));}
        public static void Unavailable(){Hero.ShowResetPreview(SampleData(false,true));}
        public static void Empty(){Hero.ShowResetPreview(new ResetPanelData("0","+0",Array.Empty<ResetUpgradeData>(),false));}
        public static void Narrow()
        {Sample();var r=(RectTransform)Screen.transform;r.offsetMax=new Vector2(-Mathf.Max(0,r.rect.width-680),0);Screen.Invalidate();}
        public static void Capture(string file)
        {
            var game=EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView"));game.Focus();game.Repaint();
            string directory=Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,"../../../Docs/UI/Verification/Screenshots"));
            Directory.CreateDirectory(directory);
            Screen.StartCoroutine(CaptureFrame(Path.Combine(directory,Path.GetFileName(file))));
        }
        static IEnumerator CaptureFrame(string path)
        {
            yield return null;yield return new WaitForEndOfFrame();var image=ScreenCapture.CaptureScreenshotAsTexture();
            try{File.WriteAllBytes(path,image.EncodeToPNG());}finally{UnityEngine.Object.Destroy(image);}
        }
        static void Settle(){Canvas.ForceUpdateCanvases();Screen.Reflow();Canvas.ForceUpdateCanvases();}
        [Serializable] public sealed class LayoutResult
        {
            public string label,language;
            public bool success;
            public int rows;
            public float width,height,content,viewport,rowHeight;
            public List<string> problems=new List<string>();
        }
        public static LayoutResult LayoutReport(string label)
        {
            Settle();var r=new LayoutResult{label=label,language=GameLocalization.Language,rows=Screen.Data.Upgrades.Count,
                width=((RectTransform)Screen.transform).rect.width,height=((RectTransform)Screen.transform).rect.height,
                content=Screen.scroll.content.rect.height,viewport=Screen.scroll.viewport.rect.height,rowHeight=Screen.Data.Upgrades.Count>0?((RectTransform)Screen.Rows[0].transform).rect.height:0};
            if(!Screen.gameObject.activeInHierarchy||Hero.SelectedTab!=3||Hero.view.panel.gameObject.activeSelf||Hero.view.equipment.gameObject.activeSelf||Hero.view.powersBrowser.gameObject.activeSelf||Hero.view.powerChoice.gameObject.activeSelf||Hero.view.equipmentSwap.gameObject.activeSelf)r.problems.Add("Shell panels overlap");
            foreach(var t in new[]{Screen.title,Screen.balanceLabel,Screen.balance,Screen.rewardLabel,Screen.reward,Screen.prepareText})Check(t,r.problems);
            float bottom=0;
            foreach(var row in Screen.Rows)
            {
                if(!row.gameObject.activeSelf)continue;
                foreach(var t in new[]{row.title,row.description,row.level,row.effect,row.price})Check(t,r.problems);
                if(row.icon.sprite==null||row.priceIcon.sprite==null||row.priceLock.sprite==null)r.problems.Add("Missing row art");
                float top=-((RectTransform)row.transform).anchoredPosition.y;
                if(top<bottom-1)r.problems.Add("Rows overlap");bottom=top+((RectTransform)row.transform).rect.height;
                if(Bounds(row.effectBack.rectTransform).xMax>Bounds((RectTransform)row.buy.transform).xMin+1)r.problems.Add("Effect overlaps purchase");
            }
            if(Bounds(Screen.scroll.viewport).yMin<Bounds(Screen.footer).yMax-1)r.problems.Add("Footer overlaps list");
            if(Bounds(Screen.footer).yMin<Bounds(Hero.view.navigation).yMax-1)r.problems.Add("Footer overlaps navigation");
            if(!Screen.scroll.vertical||Screen.scroll.verticalScrollbarVisibility!=ScrollRect.ScrollbarVisibility.Permanent)r.problems.Add("Missing list scroll");
            r.success=r.problems.Count==0;layouts.Add(r);Save();return r;
        }
        static void Check(TMP_Text text,List<string> errors)
        {
            if(!text.gameObject.activeInHierarchy)return;text.ForceMeshUpdate();
            // preferredHeight measures the configured maximum font size, not the actual autosized mesh.
            float height=text.enableAutoSizing?text.textBounds.size.y:text.preferredHeight;
            if(text.textBounds.size.x>text.rectTransform.rect.width+2||height>text.rectTransform.rect.height+2)errors.Add(text.name+": text overflow");
        }
        static Rect Bounds(RectTransform rect)
        {var c=new Vector3[4];rect.GetWorldCorners(c);return new Rect(c[0],c[2]-c[0]);}
        [Serializable] public sealed class InteractionResult
        {
            public bool success,modes,stableIds,lockedSuppressed,maxSuppressed,unaffordableSuppressed,info,prepare,unchangedBalance,tabReopen,positionsRemembered,powersReturn,sourceCopied,heroEquipment;
            public int gameplayCommands;
        }
        public static InteractionResult Interactions()
        {
            Sample();Settle();var r=new InteractionResult();int before=purchases;string balance=Screen.Data.Balance;
            Screen.modeButtons[1].onClick.Invoke();Screen.Rows[0].buy.onClick.Invoke();r.modes=Screen.ModeIndex==1&&lastBatch==10;
            r.stableIds=lastId=="reset.preview.exp";Hero.view.dialogClose.onClick.Invoke();
            Screen.modeButtons[2].onClick.Invoke();Screen.Rows[1].buy.onClick.Invoke();r.modes&=lastBatch==0&&Screen.Rows[0].price.text=="90";Hero.view.dialogClose.onClick.Invoke();
            Screen.modeButtons[0].onClick.Invoke();r.modes&=Screen.Rows[0].price.text=="3";
            before=purchases;Screen.Rows[6].buy.onClick.Invoke();r.lockedSuppressed=purchases==before&&!Screen.Rows[6].buy.interactable;
            Screen.Rows[11].buy.onClick.Invoke();r.maxSuppressed=purchases==before&&!Screen.Rows[11].buy.interactable;
            Screen.Rows[14].buy.onClick.Invoke();r.unaffordableSuppressed=purchases==before&&!Screen.Rows[14].buy.interactable;
            Screen.Rows[6].info.onClick.Invoke();r.info=Hero.view.dialog.activeSelf&&Hero.view.dialogBody.text.Contains(GameLocalization.Text("reset.preview.unlock"));Hero.view.dialogClose.onClick.Invoke();
            Screen.balanceInfo.onClick.Invoke();r.info&=Hero.view.dialogTitle.text==GameLocalization.Text("reset.points");Hero.view.dialogClose.onClick.Invoke();
            Screen.rewardInfo.onClick.Invoke();r.info&=Hero.view.dialogTitle.text==GameLocalization.Text("reset.reward");Hero.view.dialogClose.onClick.Invoke();
            int prep=preparations;Screen.prepare.onClick.Invoke();r.prepare=preparations==prep+1;Hero.view.dialogClose.onClick.Invoke();
            r.unchangedBalance=Screen.Data.Balance==balance&&Screen.Data.Reward=="+25";
            Screen.scroll.verticalNormalizedPosition=.32f;Hero.SelectTab(0);bool hero=Hero.view.panel.gameObject.activeSelf&&!Screen.gameObject.activeSelf;
            Hero.SelectTab(1);bool equip=Hero.view.equipment.gameObject.activeSelf&&!Screen.gameObject.activeSelf;
            Hero.SelectTab(3);Settle();r.tabReopen=Screen.gameObject.activeSelf&&Hero.SelectedTab==3;r.positionsRemembered=Mathf.Abs(Screen.scroll.verticalNormalizedPosition-.32f)<.01f;r.heroEquipment=hero&&equip;
            var cards=new[]{new PowerChoiceCardData("reset.power","P001","P001.description","sword",1,1)};
            Hero.ShowPowersBrowserPreview(new PowersBrowserData(cards,cards));Hero.ClosePowersBrowser();r.powersReturn=Screen.gameObject.activeSelf&&Hero.SelectedTab==3;
            var list=new List<ResetUpgradeData>(SampleData().Upgrades);var snapshot=new ResetPanelData("12","+25",list);list.Clear();r.sourceCopied=snapshot.Upgrades.Count==16;
            Unavailable();Screen.prepare.onClick.Invoke();r.prepare&=preparations==prep+1&&!Screen.prepare.interactable;
            r.gameplayCommands=Commands();r.success=r.modes&&r.stableIds&&r.lockedSuppressed&&r.maxSuppressed&&r.unaffordableSuppressed&&r.info&&r.prepare&&r.unchangedBalance&&r.tabReopen&&r.positionsRemembered&&r.powersReturn&&r.sourceCopied&&r.heroEquipment&&r.gameplayCommands==0;
            interactions=r;Sample();Save();if(!r.success)throw new InvalidOperationException("Reset interaction check failed: "+JsonUtility.ToJson(r));return r;
        }
        static int Commands()
        {var f=typeof(EquipmentScreenChecks).GetField("fixture",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);return (int)f.GetType().GetField("Commands").GetValue(f);}
        [Serializable] public sealed class ScrollResult
        {public bool success,titleSwipe,iconSwipe,wideHandleDrag,wheelToEnd,lastRowVisible;public int gameplayCommands;}
        static PointerEventData Pointer(RectTransform rect,float x=0)
        {var position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center+Vector2.right*x));return new PointerEventData(EventSystem.current){position=position,pressPosition=position,button=PointerEventData.InputButton.Left};}
        static GameObject Hit(PointerEventData p)
        {var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(p,hits);if(hits.Count==0)throw new InvalidOperationException("No UI hit");p.pointerCurrentRaycast=p.pointerPressRaycast=hits[0];return hits[0].gameObject;}
        public static ScrollResult ScrollInput()
        {
            Sample();Settle();var r=new ScrollResult();var row=Screen.Rows[0];
            foreach(var rect in new[]{row.title.rectTransform,row.icon.rectTransform})
            {
                Screen.scroll.verticalNormalizedPosition=1;Canvas.ForceUpdateCanvases();var p=Pointer(rect);var hit=Hit(p);
                ExecuteEvents.ExecuteHierarchy(hit,p,ExecuteEvents.initializePotentialDrag);ExecuteEvents.ExecuteHierarchy(hit,p,ExecuteEvents.beginDragHandler);
                p.position+=Vector2.up*180;ExecuteEvents.ExecuteHierarchy(hit,p,ExecuteEvents.dragHandler);ExecuteEvents.ExecuteHierarchy(hit,p,ExecuteEvents.endDragHandler);Screen.scroll.StopMovement();
                bool moved=Screen.scroll.verticalNormalizedPosition<.99f;if(rect==row.title.rectTransform)r.titleSwipe=moved;else r.iconSwipe=moved;
            }
            Screen.scroll.verticalNormalizedPosition=.5f;Canvas.ForceUpdateCanvases();var bar=Screen.scroll.verticalScrollbar;var grab=Pointer(bar.handleRect,17);var target=Hit(grab);float before=bar.value;
            ExecuteEvents.ExecuteHierarchy(target,grab,ExecuteEvents.initializePotentialDrag);ExecuteEvents.ExecuteHierarchy(target,grab,ExecuteEvents.pointerDownHandler);ExecuteEvents.ExecuteHierarchy(target,grab,ExecuteEvents.beginDragHandler);
            grab.position+=Vector2.down*180;ExecuteEvents.ExecuteHierarchy(target,grab,ExecuteEvents.dragHandler);ExecuteEvents.ExecuteHierarchy(target,grab,ExecuteEvents.endDragHandler);ExecuteEvents.ExecuteHierarchy(target,grab,ExecuteEvents.pointerUpHandler);
            r.wideHandleDrag=bar.value<before-.01f&&bar.handleRect.rect.width>=48;
            Screen.scroll.StopMovement();var wheel=Pointer(Screen.scroll.viewport);wheel.scrollDelta=new Vector2(0,-100000);ExecuteEvents.ExecuteHierarchy(Hit(wheel),wheel,ExecuteEvents.scrollHandler);Canvas.ForceUpdateCanvases();
            r.wheelToEnd=Screen.scroll.verticalNormalizedPosition<.001f;var last=Bounds((RectTransform)Screen.Rows[15].transform);var viewport=Bounds(Screen.scroll.viewport);
            r.lastRowVisible=last.yMin>=viewport.yMin-1&&last.yMax<=viewport.yMax+1;r.gameplayCommands=Commands();
            r.success=r.titleSwipe&&r.iconSwipe&&r.wideHandleDrag&&r.wheelToEnd&&r.lastRowVisible&&r.gameplayCommands==0;scrollInput=r;Save();
            if(!r.success)throw new InvalidOperationException("Reset scroll input failed: "+JsonUtility.ToJson(r));return r;
        }
        [Serializable] sealed class Report
        {public string scope="Reset screen layout with immutable test data; no gameplay, purchases, saves or reset execution";public string unityVersion;public List<LayoutResult> layouts;public InteractionResult interactions;public ScrollResult scrollInput;}
        static void Save()
        {
            var path=Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,"../../../Docs/UI/Verification/Reset-Screen-Checks.json"));
            File.WriteAllText(path,JsonUtility.ToJson(new Report{unityVersion=UnityEngine.Application.unityVersion,layouts=layouts,interactions=interactions,scrollInput=scrollInput},true));
        }
    }
}
