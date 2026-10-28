using System;
using UnityEngine;
using TMPro;

namespace IBM.Presentation.UI
{
    [CreateAssetMenu(menuName="IBM/Presentation/Hero Screen Catalog")]
    public sealed class HeroScreenCatalog : ScriptableObject
    {
        [Serializable] public struct Entry { public string id; public string text; public Sprite sprite; }
        public Entry[] entries=Array.Empty<Entry>();
        public TMP_FontAsset font;
        public TMP_FontAsset bodyFont;
        public Sprite panel, button, backdrop;
        public Color ink=new Color(.17f,.12f,.23f), blue=new Color(.16f,.34f,.67f), cream=new Color(.91f,.83f,.70f);
        public Vector2 referenceResolution=new Vector2(1206,2622);
        [Range(0,1)] public float panelTop=.525f;
        [Range(0,1)] public float navigationHeight=.095f;
        [Range(0,0.03f)] public float enemyJitter=0f;
        public float refreshSeconds=.1f, holdDelay=.45f, holdInterval=.12f;
        public string Text(string id) { foreach(var e in entries) if(e.id==id) return GameLocalization.Text(id,e.text); return GameLocalization.Text(id); }
        public Sprite Sprite(string id) { foreach(var e in entries) if(e.id==id) return e.sprite; return null; }
    }
}
