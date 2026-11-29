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
        public CombatMotionSettings combatMotion = new CombatMotionSettings();
        [Serializable] public struct ActorBounds { public Sprite sprite; public Rect local; }
        public ActorBounds[] actorBounds=Array.Empty<ActorBounds>();
        public Rect VisibleBounds(Sprite sprite)
        {foreach(var item in actorBounds)if(item.sprite==sprite)return item.local;return new Rect(sprite.bounds.min,sprite.bounds.size);}
        [Serializable] public struct ActorWidth { public Sprite sprite; public float multiplier; }
        public ActorWidth[] actorWidths=Array.Empty<ActorWidth>();
        public float ActorWidthMultiplier(Sprite sprite)
        {
            foreach(var item in actorWidths)
                if(item.sprite==sprite && item.multiplier>0f)return item.multiplier;
            return 1f;
        }
        [Serializable] public struct ActorPalette { public string locationId; public Color tint; }
        public ActorPalette[] actorPalettes=Array.Empty<ActorPalette>();
        public Color ActorTint(string definitionId)
        {
            if(string.IsNullOrEmpty(definitionId)||!definitionId.Contains(".slot-"))return Color.white;
            foreach(var entry in actorPalettes)
                if(definitionId.StartsWith(entry.locationId+".",StringComparison.Ordinal)&&entry.tint.a>0)return entry.tint;
            return Color.white;
        }
        public TMP_FontAsset font;
        [Serializable] public struct LocationBackdrop { public string locationId; public Sprite sprite; }
        public LocationBackdrop[] locationBackdrops=Array.Empty<LocationBackdrop>();
        public Sprite Backdrop(string locationId)
        {foreach(var item in locationBackdrops)if(item.locationId==locationId&&item.sprite!=null)return item.sprite;return backdrop;}
        public TMP_FontAsset bodyFont;
        public Sprite panel, button, backdrop;
        public Color ink=new Color(.17f,.12f,.23f), blue=new Color(.16f,.34f,.67f), cream=new Color(.91f,.83f,.70f);
        public Vector2 referenceResolution=new Vector2(1206,2622);
        [Range(0,1)] public float panelTop=.525f;
        [Range(0,1)] public float navigationHeight=.095f;
        [Range(0,0.03f)] public float enemyJitter=0f;
        public float refreshSeconds=.1f, holdDelay=.45f, holdInterval=.12f;
        public string Text(string id)
        {
            id = PresentationId(id);
            foreach (var e in entries) if (e.id == id) return GameLocalization.Text(id, e.text);
            return GameLocalization.Text(id);
        }
        public Sprite Sprite(string id)
        {
            id = PresentationId(id);
            foreach (var e in entries) if (e.id == id) return e.sprite;
            return null;
        }

        internal static string PresentationId(string id)
        {
            if (id == null) return null;
            int separator = id.IndexOf(':');
            return separator > 0 && id.IndexOf(IBM.Authoring.WinterCampaign.ActorPrefix, StringComparison.Ordinal) >= 0
                ? id.Substring(0, separator) : id;
        }
    }
}
