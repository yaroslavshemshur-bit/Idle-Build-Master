using System;
using UnityEngine;

namespace IBM.Presentation.UI
{
    [CreateAssetMenu(menuName="IBM/Presentation/Settings Screen Catalog")]
    public sealed class SettingsScreenCatalog:ScriptableObject
    {
        [Serializable] public struct ArtEntry{public string id;public Sprite sprite;public float multiplier;}
        [Serializable] public struct AudioCue{public string id;public AudioClip clip;}
        public HeroScreenCatalog shared;
        public TMPro.TMP_Text numberPrefab;
        public ArtEntry[] art=Array.Empty<ArtEntry>();
        public UserSettings defaults=new UserSettings();
        public AudioClip music;
        public AudioCue[] soundCues={new AudioCue{id="ui.click"},new AudioCue{id="hit"},new AudioCue{id="hero.hit"},new AudioCue{id="ui.confirm"},new AudioCue{id="ui.reject"}};
        public Color ink=new Color(.06f,.07f,.27f),secondary=new Color(.36f,.37f,.46f),connected=new Color(.10f,.43f,.17f);
        public float margin=.022f,top=.90f,bottom=.04f,maxWidth=1200,referenceWidth=1206;
        public float headerHeight=160,footerHeight=175,contentPadding=28,sectionGap=20,rowHeight=122,sectionHeaderHeight=90;
        public float titleSize=78,headingSize=52,bodySize=43,smallSize=35;
        public float accountHeight=270;
        public float[] widths={94,260,146,115,210,105,115,200};
        public float numberWindow=.5f,numberLifetime=.7f,numberRise=52,feedbackCooldown=.25f,shakeSeconds=.16f,shakePixels=7,flashSeconds=.18f;
        public int numberBudget=64;
        [Tooltip("Leave false until the official Android plugin and Play Console resources are installed.")]
        public bool googlePlayConfigured;
        [Tooltip("Permanent HTTPS Discord community invitation. Leave empty until available.")]
        public string discordInviteUrl = "";
        public Sprite Sprite(string id){foreach(var a in art)if(a.id==id)return a.sprite;return null;}
        public float Multiplier(string id){foreach(var a in art)if(a.id==id)return a.multiplier;return 1;}
        public AudioClip Sound(string id){foreach(var a in soundCues)if(a.id==id)return a.clip;return null;}
    }
}
