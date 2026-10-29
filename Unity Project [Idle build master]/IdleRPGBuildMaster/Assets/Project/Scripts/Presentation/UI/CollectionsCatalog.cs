using System;
using UnityEngine;
namespace IBM.Presentation.UI
{
    [CreateAssetMenu(menuName="IBM/Presentation/Collections")]
    public sealed class CollectionsCatalog : ScriptableObject
    {
        [Serializable] public struct Entry {public string id;public Sprite icon;}
        public HeroScreenCatalog shared;
        public Entry[] entries=Array.Empty<Entry>();
        public float rowHeight=210,rowSpacing=10;
        public Sprite Icon(string id){foreach(var e in entries)if(e.id==id)return e.icon;return null;}
    }
}
