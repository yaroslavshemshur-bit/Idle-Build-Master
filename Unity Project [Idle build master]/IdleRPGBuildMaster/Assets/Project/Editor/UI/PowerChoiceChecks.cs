using System;
using System.Collections.Generic;
using System.IO;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace IBM.Editor.UI
{
    // Isolated layout fixtures. The existing real Power-offer modal is unchanged.
    public static class PowerChoiceChecks
    {
        static HeroScreenPresenter Hero=>UnityEngine.Object.FindAnyObjectByType<HeroScreenPresenter>();
        static PowerChoicePanelPresenter Screen=>Hero.view.powerChoice;
        static bool bound;
        static int selections;
        static string lastId;
        static readonly List<LayoutResult> layouts=new List<LayoutResult>();
        static InteractionResult interactions;
        [InitializeOnLoadMethod]
        static void WatchPreview()
        {
            EditorApplication.playModeStateChanged+=state=>
            {
                if(!SessionState.GetBool("PowerChoiceQA.AutoPreview",false))return;
                if(state==PlayModeStateChange.EnteredPlayMode)EditorApplication.delayCall+=Bind;
                if(state==PlayModeStateChange.EnteredEditMode)
                {SessionState.SetBool("PowerChoiceQA.AutoPreview",false);bound=false;EquipmentScreenChecks.Restore();}
            };
        }
        [MenuItem("IBM/UI/Preview Power Choice")]
        public static void Preview()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before starting the isolated Power preview.");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/Scenes/HeroScreen.unity"||scene.isDirty)throw new InvalidOperationException("Open a saved HeroScreen first.");
            if(Hero.view.powerChoice==null)throw new InvalidOperationException("Build Power Choice Screen first.");
            EquipmentScreenChecks.Prepare();SessionState.SetBool("PowerChoiceQA.AutoPreview",true);EditorApplication.isPlaying=true;
        }
        public static void Bind()
        {
            EquipmentScreenChecks.Bind();
            if(!bound){Screen.SelectionChanged+=OnSelection;bound=true;}
            layouts.Clear();interactions=null;selections=0;Low();
        }
        static void OnSelection(string id){selections++;lastId=id;}
        static PowerChoiceCardData Card(string id,int tier,int level=1,bool stress=false)
        {return new PowerChoiceCardData("preview."+id,"power.preview."+(stress?"stress":id)+".name",
            "power.preview."+(stress?"stress":id)+".description",id,tier,level);}
        [MenuItem("IBM/UI/Power Choice Preview/Gray Green Blue (Play)")]
        public static void Low(){Sample(false);}
        [MenuItem("IBM/UI/Power Choice Preview/Purple Gold Red (Play)")]
        public static void High(){Sample(true);}
        static void Sample(bool high)
        {
            if(!EditorApplication.isPlaying)throw new InvalidOperationException("Start isolated preview first.");
            var rect=(RectTransform)Screen.transform;rect.offsetMin=rect.offsetMax=Vector2.zero;
            int first=high?4:1;
            if(!Hero.ShowPowerChoicePreview(new[]{Card("whirlwind",first),Card("vigor",first+1),Card("blades",first+2)}))
                throw new InvalidOperationException("Power choice preview could not open.");
        }
        public static void Stress()
        {Hero.ShowPowerChoicePreview(new[]{Card("whirlwind",4,123456789,true),Card("vigor",5),Card("blades",6)});}
        public static void Narrow()
        {Low();var r=(RectTransform)Screen.transform;r.offsetMax=new Vector2(-Mathf.Max(0,r.rect.width-560),0);Screen.Invalidate();}
        [Serializable] public sealed class LayoutResult
        {
            public string label,language;
            public bool success;
            public int cards;
            public float width,height,content,viewport;
            public List<string> problems=new List<string>();
        }
        public static LayoutResult LayoutReport(string label)
        {
            Canvas.ForceUpdateCanvases();Screen.Reflow();Canvas.ForceUpdateCanvases();
            var report=new LayoutResult{label=label,language=GameLocalization.Language,cards=Screen.Data?.Count??0,
                width=((RectTransform)Screen.transform).rect.width,height=((RectTransform)Screen.transform).rect.height,
                content=Screen.scroll.content.rect.height,viewport=Screen.scroll.viewport.rect.height};
            if(!Screen.gameObject.activeInHierarchy||Hero.view.panel.gameObject.activeSelf||Hero.view.equipment.gameObject.activeSelf||Hero.view.equipmentSwap.gameObject.activeSelf)
                report.problems.Add("Shell panels overlap");
            Check(Screen.title,report.problems);
            float previousBottom=0;
            foreach(var card in Screen.cards)
            {
                if(!card.gameObject.activeInHierarchy)continue;
                foreach(var text in new[]{card.title,card.description,card.level})Check(text,report.problems);
                var socket=card.iconSocket.rectTransform.rect;
                if(Mathf.Abs(socket.width-socket.height)>1)report.problems.Add("Icon socket is not square");
                var name=Bounds(card.nameplate.rectTransform);var body=Bounds(card.descriptionBack.rectTransform);var level=Bounds(card.levelBadge.rectTransform);
                if(body.yMax>name.yMin+1)report.problems.Add("Description overlaps name");
                if(name.Overlaps(level))report.problems.Add("Name overlaps level badge");
                float top=-((RectTransform)card.transform).anchoredPosition.y;
                if(top<previousBottom-1)report.problems.Add("Cards overlap");
                previousBottom=top+((RectTransform)card.transform).rect.height;
                if(card.icon.sprite==null||card.background.sprite==null)report.problems.Add("Missing artwork");
            }
            if(Bounds(Screen.scroll.viewport).yMin<Bounds(Hero.view.navigation).yMax-1)report.problems.Add("List overlaps navigation");
            report.success=report.problems.Count==0;layouts.Add(report);SaveReport();return report;
        }
        static void Check(TMP_Text text,List<string> problems)
        {
            text.ForceMeshUpdate();
            if(text.textBounds.size.x>text.rectTransform.rect.width+2||text.preferredHeight>text.rectTransform.rect.height+2)
                problems.Add(text.name+": text overflow");
        }
        static Rect Bounds(RectTransform rect)
        {var corners=new Vector3[4];rect.GetWorldCorners(corners);return new Rect(corners[0],corners[2]-corners[0]);}
        [Serializable] public sealed class InteractionResult
        {
            public bool success,stableId,singleEvent,languagePreservesSelection,tabs,reopen,oneAndTwoCards,immutableSnapshot,invalidRejected;
            public int gameplayCommands=0;
        }
        public static InteractionResult Interactions()
        {
            Low();selections=0;Screen.cards[1].button.onClick.Invoke();Screen.cards[1].button.onClick.Invoke();
            string chosen=Screen.Data[1].Id;
            var result=new InteractionResult{stableId=lastId==chosen&&Screen.SelectedId==chosen,singleEvent=selections==1};
            string language=GameLocalization.Language;GameLocalization.SetLanguage(language=="ru"?"en":"ru");
            result.languagePreservesSelection=Screen.SelectedId==chosen;GameLocalization.SetLanguage(language);
            Hero.view.tabs[1].onClick.Invoke();result.tabs=!Screen.gameObject.activeSelf&&Hero.view.equipment.gameObject.activeSelf;
            Low();Screen.cards[2].button.onClick.Invoke();result.reopen=selections==2&&lastId=="preview.blades";
            var list=new List<PowerChoiceCardData>{Card("whirlwind",1)};Hero.ShowPowerChoicePreview(list);list[0]=Card("vigor",2);
            result.immutableSnapshot=Screen.Data[0].Id=="preview.whirlwind";
            bool one=Screen.cards[0].gameObject.activeSelf&&!Screen.cards[1].gameObject.activeSelf&&!Screen.cards[2].gameObject.activeSelf;
            Hero.ShowPowerChoicePreview(new[]{Card("whirlwind",1),Card("vigor",2)});
            result.oneAndTwoCards=one&&Screen.cards[1].gameObject.activeSelf&&!Screen.cards[2].gameObject.activeSelf;
            try{Screen.Bind(new[]{Card("whirlwind",1),Card("whirlwind",2)});}
            catch(ArgumentException){result.invalidRejected=true;}
            result.success=result.stableId&&result.singleEvent&&result.languagePreservesSelection&&result.tabs&&result.reopen&&result.oneAndTwoCards&&result.immutableSnapshot&&result.invalidRejected;
            interactions=result;Low();SaveReport();
            if(!result.success)throw new InvalidOperationException("Power preview callback/lifecycle check failed.");
            return result;
        }
        [Serializable] sealed class Verification
        {
            public string scope="Presentation-only Power choice preview; no production offer adapter or gameplay command";
            public string unityVersion;
            public InteractionResult interactions;
            public List<LayoutResult> layouts;
        }
        static void SaveReport()
        {
            string folder=Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,"../../../Docs/UI/Verification"));
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder,"Power-Choice-Checks.json"),JsonUtility.ToJson(new Verification
                {unityVersion=UnityEngine.Application.unityVersion,interactions=interactions,layouts=layouts},true));
        }
    }
}
