using System;
using System.Collections.Generic;
using UnityEngine;

namespace IBM.Presentation.UI
{
    [CreateAssetMenu(menuName="IBM/Presentation/Powers Browser Catalog")]
    public sealed class PowersBrowserCatalog : ScriptableObject
    {
        public PowerChoiceCatalog cardStyle;
        public PowerChoiceCardView cardPrefab;
        public float panelTop=.55f,padding=22,headerHeight=112,tabHeight=78,spacing=12;
    }

    // Display snapshots only. Levels/skin assignments do not define gameplay rules.
    public sealed class PowersBrowserData
    {
        public IReadOnlyList<PowerChoiceCardData> Current { get; }
        public IReadOnlyList<PowerChoiceCardData> Library { get; }
        public PowersBrowserData(IReadOnlyList<PowerChoiceCardData> current,IReadOnlyList<PowerChoiceCardData> library)
        {Current=Copy(current);Library=Copy(library);}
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
