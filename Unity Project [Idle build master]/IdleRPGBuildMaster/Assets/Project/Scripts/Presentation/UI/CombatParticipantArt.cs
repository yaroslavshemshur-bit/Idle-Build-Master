using System;
using UnityEngine;
namespace IBM.Presentation.UI
{
    // Alpha bounds only: portraits and icons still reference their original catalog sprites.
    public sealed class CombatParticipantArt:ScriptableObject
    {
        [Serializable] public struct Entry { public Sprite sprite; public Rect bounds; }
        public Entry[] entries=Array.Empty<Entry>();
        public Rect Bounds(Sprite sprite)
        {foreach(var e in entries)if(e.sprite==sprite)return e.bounds;return new Rect(0,0,1,1);}
    }
}
