using System;
using UnityEngine;
namespace IBM.Presentation.UI
{
    [Serializable] public sealed class GameplayViewState
    {
        public string runId,candidateContext,powerContext,selectedPower,inspectionSlot,powerInfoId;
        public string dialogTitle,dialogBody;
        public bool dialog;
        public int tab,mode,collectionFilter;
        public bool comparison,settings;
        public float heroScroll=1,equipmentScroll=1,comparisonScroll=1,collectionScroll=1,settingsScroll=1;
        public float powerScroll=1,powerBuildScroll=1;
        public PowersBrowserViewState powers;
        public int powersReturnTab;
        public bool powersReturnSwap,choiceVisible;
        public int resetMode;
        public float resetScroll=1;
        public ResetFlowViewState resetFlow;
        public WorldViewState world;
    }
    // Presentation state is independent of the authoritative run snapshot.
    // Run identity prevents a view from the discarded test save/new run being reused.
    public sealed class GameplayViewPersistence:MonoBehaviour
    {
        string key="IBM.GameplayView.v1";
        HeroScreenPresenter presenter;GameRoot root;float next;bool ready;
        public void Initialize(HeroScreenPresenter value,GameRoot game)
        {
            presenter=value;root=game;
#if UNITY_EDITOR || DEBUG
            // Isolated profiles have independent navigation. A smoke run must not replace the active view.
            string profile=LocalSaveLocation.Resolve(UnityEngine.Application.persistentDataPath);
            if(profile!=System.IO.Path.Combine(UnityEngine.Application.persistentDataPath,"saves"))
                key+="."+Hash128.Compute(profile).ToString();
#endif
            string json=PlayerPrefs.GetString(key,"");
            if(!string.IsNullOrEmpty(json))
            {
                try{presenter.RestoreView(JsonUtility.FromJson<GameplayViewState>(json));}
                catch(ArgumentException e){Debug.LogWarning("Discarding invalid view preference: "+e.Message);}
            }
            ready=true;root.Saving+=Save;
        }
        void Update(){if(ready&&Time.unscaledTime>=next){next=Time.unscaledTime+1;Save();}}
        void Save()
        {
            if(!ready||presenter==null||root==null||root.Session==null)return;
            var state=presenter.CaptureView();
            if(state==null||state.runId!=root.Session.ReadHeroScreen(root.Balance,1).RunId)return;
            string json=JsonUtility.ToJson(state);
            if(PlayerPrefs.GetString(key,"")==json)return;
            PlayerPrefs.SetString(key,json);PlayerPrefs.Save();
        }
        void OnApplicationPause(bool pause){if(pause)Save();}
        void OnApplicationQuit()=>Save();
        void OnDestroy(){Save();if(root!=null)root.Saving-=Save;}
    }
}
