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
    public static class PowersBrowserChecks
    {
        static HeroScreenPresenter Hero=>UnityEngine.Object.FindAnyObjectByType<HeroScreenPresenter>();
        static PowersBrowserPanelPresenter Screen=>Hero.view.powersBrowser;
        static readonly List<LayoutResult> layouts=new List<LayoutResult>();
        static InteractionResult interactions;
        static ScrollInputResult scrollInput;
        static bool review;
        [InitializeOnLoadMethod] static void Watch()
        {
            EditorApplication.playModeStateChanged+=state=>
            {
                if(!SessionState.GetBool("PowersBrowserQA.Auto",false))return;
                if(state==PlayModeStateChange.EnteredPlayMode)EditorApplication.delayCall+=Bind;
                if(state==PlayModeStateChange.EnteredEditMode)
                {SessionState.SetBool("PowersBrowserQA.Auto",false);EquipmentScreenChecks.Restore();}
            };
        }
        [MenuItem("IBM/UI/Preview Powers Browser")]
        public static void Preview()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before isolated browser preview.");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/Scenes/HeroScreen.unity"||scene.isDirty)throw new InvalidOperationException("Open a saved HeroScreen first.");
            if(Hero.view.powersBrowser==null)throw new InvalidOperationException("Build Powers Browser first.");
            EquipmentScreenChecks.Prepare();SessionState.SetBool("PowersBrowserQA.Auto",true);EditorApplication.isPlaying=true;
        }
        public static void Bind()
        {EquipmentScreenChecks.Bind();layouts.Clear();interactions=null;scrollInput=null;review=false;Sample();}
        public static void BeginReview(){review=true;layouts.Clear();interactions=null;scrollInput=null;}
        static PowerChoiceCardData Item(int index,string id=null,bool stress=false)
        {
            string power="P"+(index+1).ToString("000");
            string name=index<10?power:"powers.browser.sample."+power+".name";
            string description=index<10?power+".description":"powers.browser.sample."+power+".description";
            if(stress){name="power.preview.stress.name";description="power.preview.stress.description";}
            string[] icons={"sword","boot","crystal","heart","whirlwind","boot","fire","sword","vigor","shield"};
            return new PowerChoiceCardData(id??"browser.preview."+power,name,description,icons[index%icons.Length],index%6+1,stress?123456789:1+index%4);
        }
        static PowersBrowserData SampleData()
        {
            var library=new List<PowerChoiceCardData>();for(int i=0;i<25;i++)library.Add(Item(i));
            var current=new List<PowerChoiceCardData>();foreach(int i in new[]{4,8,10,15,0,1,2,3,5,6,7,9})current.Add(library[i]);
            return new PowersBrowserData(current,library);
        }
        [MenuItem("IBM/UI/Powers Browser Preview/Sample lists (Play)")]
        public static void Sample()
        {
            if(!EditorApplication.isPlaying)throw new InvalidOperationException("Start isolated browser preview.");
            var r=(RectTransform)Screen.transform;r.offsetMin=r.offsetMax=Vector2.zero;
            Hero.SelectTab(0);if(!Hero.ShowPowersBrowserPreview(SampleData()))throw new InvalidOperationException("Browser did not open.");
        }
        [MenuItem("IBM/UI/Powers Browser Preview/PowerDex (Play)")]
        public static void Library(){Screen.libraryTab.onClick.Invoke();}
        public static void Stress()
        {
            var cards=new List<PowerChoiceCardData>();for(int i=0;i<60;i++)cards.Add(Item(i%25,"browser.stress."+i,i==0));
            Hero.ShowPowersBrowserPreview(new PowersBrowserData(cards,cards));
        }
        public static void Empty()
        {Hero.ShowPowersBrowserPreview(new PowersBrowserData(Array.Empty<PowerChoiceCardData>(),SampleData().Library));}
        public static void Narrow()
        {Sample();var r=(RectTransform)Screen.transform;r.offsetMax=new Vector2(-Mathf.Max(0,r.rect.width-560),0);Screen.Invalidate();}
        public static void Capture(string file)
        {
            if(!EditorApplication.isPlaying)throw new InvalidOperationException("Capture requires Play preview.");
            var gameView=EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView"));gameView.Focus();gameView.Repaint();
            string directory=Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,"../../../Docs/UI/Verification/Screenshots"));
            Directory.CreateDirectory(directory);
            Screen.StartCoroutine(CaptureFrame(Path.Combine(directory,Path.GetFileName(file))));
        }
        static IEnumerator CaptureFrame(string file)
        {
            // Screen Space Overlay UI is absent from camera-only captures.
            yield return null;yield return new WaitForEndOfFrame();
            var image=ScreenCapture.CaptureScreenshotAsTexture();
            try{File.WriteAllBytes(file,image.EncodeToPNG());}
            finally{UnityEngine.Object.Destroy(image);}
        }
        static void Settle(){Canvas.ForceUpdateCanvases();Screen.Reflow();Canvas.ForceUpdateCanvases();}
        [Serializable] public sealed class LayoutResult
        {
            public string label,language;
            public bool success,scrollEnabled,scrollbarPermanent;
            public int tab,count,pooledRows;
            public float width,height,content,viewport;
            public List<string> problems=new List<string>();
        }
        public static LayoutResult LayoutReport(string label)
        {
            Settle();var r=new LayoutResult{label=label,language=GameLocalization.Language,tab=Screen.ActiveTab,count=Screen.VisibleCount,
                pooledRows=Screen.Rows.Count,width=((RectTransform)Screen.transform).rect.width,height=((RectTransform)Screen.transform).rect.height,
                content=Screen.scroll.content.rect.height,viewport=Screen.scroll.viewport.rect.height,scrollEnabled=Screen.scroll.vertical,
                scrollbarPermanent=Screen.scroll.verticalScrollbarVisibility==ScrollRect.ScrollbarVisibility.Permanent&&Screen.scroll.verticalScrollbar.gameObject.activeInHierarchy};
            if(!Screen.gameObject.activeInHierarchy||Hero.view.panel.gameObject.activeSelf||Hero.view.equipment.gameObject.activeSelf||Hero.view.powerChoice.gameObject.activeSelf||Hero.view.equipmentSwap.gameObject.activeSelf)r.problems.Add("Shell panels overlap");
            foreach(var text in new[]{Screen.title,Screen.currentText,Screen.libraryText,Screen.close.GetComponentInChildren<TMP_Text>()})Check(text,r.problems);
            float bottom=0;
            foreach(var row in Screen.Rows)
            {
                if(!row.gameObject.activeSelf)continue;
                foreach(var text in new[]{row.title,row.description,row.level})Check(text,r.problems);
                if(row.button.enabled||row.background.raycastTarget||row.selection.enabled)r.problems.Add("Row accepts selection/details input");
                if(row.nameplate.enabled)r.problems.Add("Compact title plate still visible");
                if(Mathf.Abs(row.iconSocket.rectTransform.rect.width-row.iconSocket.rectTransform.rect.height)>1)r.problems.Add("Icon socket not square");
                float top=-((RectTransform)row.transform).anchoredPosition.y;
                if(top<bottom-1)r.problems.Add("Rows overlap");bottom=top+((RectTransform)row.transform).rect.height;
                if(row.icon.sprite==null)r.problems.Add("Missing preview icon");
            }
            if(!r.scrollEnabled||!r.scrollbarPermanent)r.problems.Add("Scroll area/scrollbar missing");
            if(Bounds(Screen.listArea).yMin<Bounds(Hero.view.navigation).yMax-1)r.problems.Add("List overlaps navigation");
            r.success=r.problems.Count==0;layouts.Add(r);Save();return r;
        }
        static void Check(TMP_Text text,List<string> errors)
        {text.ForceMeshUpdate();if(text.textBounds.size.x>text.rectTransform.rect.width+2||text.preferredHeight>text.rectTransform.rect.height+2)errors.Add(text.name+": text overflow");}
        static Rect Bounds(RectTransform rect)
        {var corners=new Vector3[4];rect.GetWorldCorners(corners);return new Rect(corners[0],corners[2]-corners[0]);}
        [Serializable] public sealed class ScrollInputResult
        {
            public bool success,titleSwipe,descriptionSwipe,iconSwipe,wheelToEnd,lastRowFullyVisible,wideHandleHit,wideHandleDrag;
            public float cardWidth,cardHeight,iconSize,titleFont,bodyFont,levelFont,visibleTrackWidth,handleHitWidth;
        }
        public static ScrollInputResult ScrollInput()
        {
            Sample();Library();Settle();var row=Screen.Rows[0];var bar=Screen.scroll.verticalScrollbar;
            var r=new ScrollInputResult{cardWidth=((RectTransform)row.transform).rect.width,cardHeight=((RectTransform)row.transform).rect.height,
                iconSize=row.iconSocket.rectTransform.rect.width,titleFont=row.title.fontSize,bodyFont=row.description.fontSize,levelFont=row.level.fontSize,
                visibleTrackWidth=((RectTransform)bar.transform.Find("TrackVisual")).rect.width,handleHitWidth=bar.handleRect.rect.width};
            foreach(var rect in new[]{row.title.rectTransform,row.description.rectTransform,row.icon.rectTransform})
            {
                Screen.scroll.StopMovement();Screen.scroll.verticalNormalizedPosition=1;Canvas.ForceUpdateCanvases();
                var pointer=Pointer(rect,0);var hit=Hit(pointer);float before=Screen.scroll.verticalNormalizedPosition;
                bool routes=ExecuteEvents.GetEventHandler<IDragHandler>(hit)==Screen.scroll.gameObject;
                ExecuteEvents.ExecuteHierarchy(hit,pointer,ExecuteEvents.initializePotentialDrag);
                ExecuteEvents.ExecuteHierarchy(hit,pointer,ExecuteEvents.beginDragHandler);
                pointer.position+=Vector2.up*180;
                ExecuteEvents.ExecuteHierarchy(hit,pointer,ExecuteEvents.dragHandler);
                ExecuteEvents.ExecuteHierarchy(hit,pointer,ExecuteEvents.endDragHandler);Screen.scroll.StopMovement();
                bool moved=routes&&Screen.scroll.verticalNormalizedPosition<before-.01f;
                if(rect==row.title.rectTransform)r.titleSwipe=moved;
                else if(rect==row.description.rectTransform)r.descriptionSwipe=moved;else r.iconSwipe=moved;
            }
            Screen.scroll.verticalNormalizedPosition=.5f;Canvas.ForceUpdateCanvases();
            var grab=Pointer(bar.handleRect,17);var grabHit=Hit(grab);
            r.wideHandleHit=ExecuteEvents.GetEventHandler<IDragHandler>(grabHit)==bar.gameObject;
            float previous=bar.value;
            ExecuteEvents.ExecuteHierarchy(grabHit,grab,ExecuteEvents.initializePotentialDrag);
            ExecuteEvents.ExecuteHierarchy(grabHit,grab,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(grabHit,grab,ExecuteEvents.beginDragHandler);
            grab.position+=Vector2.down*180;
            ExecuteEvents.ExecuteHierarchy(grabHit,grab,ExecuteEvents.dragHandler);
            ExecuteEvents.ExecuteHierarchy(grabHit,grab,ExecuteEvents.endDragHandler);
            ExecuteEvents.ExecuteHierarchy(grabHit,grab,ExecuteEvents.pointerUpHandler);
            r.wideHandleDrag=bar.value<previous-.01f;
            Screen.scroll.StopMovement();var wheel=Pointer(Screen.scroll.viewport,0);wheel.scrollDelta=new Vector2(0,-100000);
            ExecuteEvents.ExecuteHierarchy(Hit(wheel),wheel,ExecuteEvents.scrollHandler);Canvas.ForceUpdateCanvases();
            r.wheelToEnd=Screen.scroll.verticalNormalizedPosition<.001f;
            var last=Bounds((RectTransform)Screen.Rows[Screen.VisibleCount-1].transform);var viewport=Bounds(Screen.scroll.viewport);
            r.lastRowFullyVisible=last.yMin>=viewport.yMin-1&&last.yMax<=viewport.yMax+1;
            r.success=r.titleSwipe&&r.descriptionSwipe&&r.iconSwipe&&r.wideHandleHit&&r.wideHandleDrag&&r.wheelToEnd&&r.lastRowFullyVisible&&r.handleHitWidth>=48&&Mathf.Abs(r.visibleTrackWidth-10)<.1f;
            scrollInput=r;Save();if(!r.success)throw new InvalidOperationException("Browser pointer review failed: "+JsonUtility.ToJson(r));return r;
        }
        static PointerEventData Pointer(RectTransform rect,float horizontalOffset)
        {
            var position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center+Vector2.right*horizontalOffset));
            return new PointerEventData(EventSystem.current){position=position,pressPosition=position,button=PointerEventData.InputButton.Left};
        }
        static GameObject Hit(PointerEventData pointer)
        {
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(pointer,hits);
            if(hits.Count==0)throw new InvalidOperationException("No UI raycast hit.");
            pointer.pointerCurrentRaycast=pointer.pointerPressRaycast=hits[0];return hits[0].gameObject;
        }
        [Serializable] public sealed class InteractionResult
        {
            public bool success,tabs,positionsRemembered,rowsReused,closeAndReopen,noDetails,emptyCurrent,largeList,sourceCopied;
            public int gameplayCommands;
        }
        public static InteractionResult Interactions()
        {
            Sample();Settle();Screen.scroll.verticalNormalizedPosition=.32f;
            Library();Settle();int pooled=Screen.Rows.Count;var firstRow=Screen.Rows[0];
            bool library=Screen.ActiveTab==1&&Screen.VisibleCount==25;
            Screen.scroll.verticalNormalizedPosition=.67f;Screen.currentTab.onClick.Invoke();Settle();
            var r=new InteractionResult{tabs=library&&Screen.ActiveTab==0&&Screen.VisibleCount==12,
                positionsRemembered=Mathf.Abs(Screen.scroll.verticalNormalizedPosition-.32f)<.01f};
            Library();Settle();r.positionsRemembered&=Mathf.Abs(Screen.scroll.verticalNormalizedPosition-.67f)<.01f;
            r.rowsReused=Screen.Rows.Count==pooled&&ReferenceEquals(Screen.Rows[0],firstRow);
            Screen.close.onClick.Invoke();bool closed=!Screen.gameObject.activeSelf&&Hero.view.panel.gameObject.activeSelf;
            Hero.view.tabs[(int)GameplayPanel.Powers].onClick.Invoke();Settle();r.closeAndReopen=closed&&Screen.gameObject.activeSelf&&Screen.ActiveTab==1;
            bool dialog=Hero.view.dialog.activeSelf;Screen.Rows[0].button.onClick.Invoke();
            r.noDetails=Hero.view.dialog.activeSelf==dialog&&!Screen.Rows[0].button.enabled&&!Screen.Rows[0].selection.enabled;
            Empty();Settle();r.emptyCurrent=Screen.empty.gameObject.activeSelf&&Screen.VisibleCount==0&&Screen.scroll.vertical&&Screen.scroll.verticalScrollbar.gameObject.activeInHierarchy;
            Stress();Settle();r.largeList=Screen.VisibleCount==60&&Screen.Rows.Count==60&&Screen.scroll.content.rect.height>Screen.scroll.viewport.rect.height;
            var list=new List<PowerChoiceCardData>{Item(0)};var data=new PowersBrowserData(list,list);list[0]=Item(1);
            r.sourceCopied=data.Current[0].Id=="browser.preview.P001";
            var fixture=typeof(EquipmentScreenChecks).GetField("fixture",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
            r.gameplayCommands=(int)fixture.GetType().GetField("Commands").GetValue(fixture);
            r.success=r.tabs&&r.positionsRemembered&&r.rowsReused&&r.closeAndReopen&&r.noDetails&&r.emptyCurrent&&r.largeList&&r.sourceCopied&&r.gameplayCommands==0;
            interactions=r;Sample();Save();if(!r.success)throw new InvalidOperationException("Browser interactions failed.");return r;
        }
        [Serializable] sealed class Report
        {
            public string scope="List layout only; test levels; no power details or gameplay mutations";
            public string unityVersion;
            public InteractionResult interactions;
            public ScrollInputResult scrollInput;
            public List<LayoutResult> layouts;
        }
        static void Save()
        {
            string folder=Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,"../../../Docs/UI/Verification"));Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder,review?"Powers-Browser-Review-Checks.json":"Powers-Browser-Checks.json"),JsonUtility.ToJson(new Report
                {unityVersion=UnityEngine.Application.unityVersion,interactions=interactions,scrollInput=scrollInput,layouts=layouts},true));
        }
    }
}
