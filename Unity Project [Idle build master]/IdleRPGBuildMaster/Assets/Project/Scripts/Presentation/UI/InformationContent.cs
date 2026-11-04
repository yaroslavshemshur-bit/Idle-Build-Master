using System.Collections.Generic;
using UnityEngine;

namespace IBM.Presentation.UI
{
    // Read-only presentation payload. No game commands or implicit information inferred from labels.
    public sealed class InformationContent
    {
        public string Title, Description, Source;
        public Sprite Icon;
        public float IconScale=1;
        public CombatParticipantPresentation Participant;
        public readonly List<KeyValuePair<string,string>> Parameters=new List<KeyValuePair<string,string>>();
        public InformationContent(string title,string description,Sprite icon=null)
        {Title=title??"";Description=description??"";Icon=icon;}
        public InformationContent Add(string label,string value)
        {if(!string.IsNullOrEmpty(value))Parameters.Add(new KeyValuePair<string,string>(label,value));return this;}
    }
}
