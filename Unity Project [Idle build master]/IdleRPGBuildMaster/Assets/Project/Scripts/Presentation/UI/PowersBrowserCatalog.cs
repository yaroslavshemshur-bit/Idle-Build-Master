using System;
using System.Collections.Generic;
using UnityEngine;

namespace IBM.Presentation.UI
{
    [Serializable] public sealed class PowersBrowserViewState
    {
        public int tab;
        public float current=1,library=1,currentOffset,libraryOffset;
        public string currentAnchor,libraryAnchor;
    }
    [CreateAssetMenu(menuName="IBM/Presentation/Powers Browser Catalog")]
    public sealed class PowersBrowserCatalog : ScriptableObject
    {
        public PowerChoiceCatalog cardStyle;
        public PowerChoiceCardView cardPrefab;
        public Sprite selectedTab,unselectedTab;
        public float panelTop=.55f,padding=22,headerHeight=112,tabHeight=96,tabSpacing=18,spacing=12;
    }

    // Display snapshots only. Levels/skin assignments do not define gameplay rules.
    public sealed class PowersBrowserData
    {
        public IReadOnlyList<PowerChoiceCardData> Current { get; }
        public IReadOnlyList<PowerChoiceCardData> Library { get; }
        public (int location,int stage,int battle)? NextChoice {get;}
        public int? NextEndlessChoice {get;}
        public bool ChoiceReady {get;}
        public PowersBrowserData(IReadOnlyList<PowerChoiceCardData> current,IReadOnlyList<PowerChoiceCardData> library,
            (int location,int stage,int battle)? nextChoice=null,bool choiceReady=false,int? nextEndlessChoice=null)
        {Current=Copy(current);Library=Copy(library);NextChoice=nextChoice;NextEndlessChoice=nextEndlessChoice;ChoiceReady=choiceReady;}
        public static PowersBrowserData Project(IBM.Application.PowersBrowserScreenData model,PowerPresentationCatalog presentation)
        {
            presentation.Validate();
            var current=new List<PowerChoiceCardData>();var library=new List<PowerChoiceCardData>();
            foreach(var power in model.Current)current.Add(presentation.Project(power));
            foreach(var entry in model.Library)library.Add(presentation.Project(entry.Power,entry.Unlocked?"powers.browser.unlocked":"powers.browser.locked",entry.Progress,entry.OverseerDefeated));
            return new PowersBrowserData(current,library,model.NextChoice,model.ChoiceReady,model.NextEndlessChoice);
        }
        static IReadOnlyList<PowerChoiceCardData> Copy(IReadOnlyList<PowerChoiceCardData> input)
        {
            if(input==null)throw new ArgumentNullException(nameof(input));
            var copy=new PowerChoiceCardData[input.Count];var ids=new HashSet<string>(StringComparer.Ordinal);
            for(int i=0;i<copy.Length;i++)
            {if(input[i]==null||!ids.Add(input[i].Id))throw new ArgumentException("Browser card IDs must be unique per list.");copy[i]=input[i];}
            return Array.AsReadOnly(copy);
        }
    }
}
