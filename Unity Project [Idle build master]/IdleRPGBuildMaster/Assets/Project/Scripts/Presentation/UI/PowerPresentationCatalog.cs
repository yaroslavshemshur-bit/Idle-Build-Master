using System;
using IBM.Application;
using UnityEngine;

namespace IBM.Presentation.UI
{
    [CreateAssetMenu(menuName="IBM/Presentation/Power Presentation Catalog")]
    public sealed class PowerPresentationCatalog:ScriptableObject
    {
        [Serializable] public sealed class Entry
        {
            public string powerId;
            public Sprite icon;
            [Range(1,6)] public int style=1;
            [Min(1)] public int displayedLevel=1;
        }
        public Sprite fallbackIcon;
        [Range(1,6)] public int defaultStyle=1;
        [Min(1)] public int defaultDisplayedLevel=1;
        public Entry[] entries=Array.Empty<Entry>();
        public Entry Find(string id)
        {foreach(var entry in entries)if(entry!=null&&entry.powerId==id)return entry;return null;}
        public Sprite IconFor(string id)
        {var icon=Find(id)?.icon;return icon!=null?icon:fallbackIcon;}
        public PowerChoiceCardData Project(PowerDescriptionData power,string statusKey=null, (IBM.Domain.GameNumber, IBM.Domain.GameNumber)? progress=null,bool? overseerDefeated=null)
        {
            var entry=Find(power.Id);
            return new PowerChoiceCardData(power.Id,power.Id,power.Id+".description",power.Id,
                entry?.style??defaultStyle,entry?.displayedLevel??defaultDisplayedLevel,power,statusKey,progress,overseerDefeated);
        }
        public void Validate()
        {
            if(fallbackIcon==null)throw new InvalidOperationException("Power fallback icon is required.");
            if(defaultStyle<1||defaultStyle>6||defaultDisplayedLevel<1)throw new InvalidOperationException("Invalid default Power presentation.");
            var ids=new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            foreach(var entry in entries)
                if(entry==null||string.IsNullOrWhiteSpace(entry.powerId)||!ids.Add(entry.powerId)||entry.style<1||entry.style>6||entry.displayedLevel<1)
                    throw new InvalidOperationException("Invalid or duplicate Power presentation ID.");
        }
    }
}
