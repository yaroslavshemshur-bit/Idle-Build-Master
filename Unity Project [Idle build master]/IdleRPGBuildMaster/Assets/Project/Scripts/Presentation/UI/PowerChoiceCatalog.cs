using System;
using UnityEngine;

namespace IBM.Presentation.UI
{
    [CreateAssetMenu(menuName="IBM/Presentation/Power Choice Catalog")]
    public sealed class PowerChoiceCatalog : ScriptableObject
    {
        [Serializable] public sealed class Skin
        {
            [Range(1,6)] public int tier;
            public Sprite cardBase,iconSocket,nameplate,description,levelBadge;
        }
        [Serializable] public sealed class Icon { public string id; public Sprite sprite; }
        public HeroScreenCatalog shared;
        public PowerPresentationCatalog presentation;
        public Skin[] skins=Array.Empty<Skin>();
        public Icon[] icons=Array.Empty<Icon>();
        public Color ink=new Color(.025f,.12f,.24f);
        public float panelPadding=24,headerHeight=112,spacing=18;
        public float cardPadding=18,cardGap=12,minimumCardHeight=280;
        public float titleFontSize=42,bodyFontSize=34,levelFontSize=34;
        public Skin Tier(int tier)
        {foreach(var skin in skins)if(skin.tier==tier)return skin;throw new ArgumentOutOfRangeException(nameof(tier));}
        public Sprite IconFor(string id,bool production=false)
        {if(production)return presentation.IconFor(id);foreach(var icon in icons)if(icon.id==id)return icon.sprite;return null;}
    }

    // Presentation-only sample/adapter data. No gameplay rule or mutable game state.
    public sealed class PowerChoiceCardData
    {
        public string Id { get; }
        public string NameKey { get; }
        public string DescriptionKey { get; }
        public string IconId { get; }
        public int Tier { get; }
        public int Level { get; }
        public IBM.Application.PowerDescriptionData Power { get; }
        public string StatusKey {get;}
        public (IBM.Domain.GameNumber current, IBM.Domain.GameNumber required)? Progress {get;}
        public bool? OverseerDefeated {get;}
        public bool Locked => StatusKey == "powers.browser.locked";
        public string Summary
        {
            get
            {
                if (Locked) return UnlockHint();
                var text = GameLocalization.Text(DescriptionKey);
                return StatusKey == null ? text : GameLocalization.Text(StatusKey) + "\n" + text;
            }
        }
        public string Description
        {
            get
            {
                string header=StatusKey==null?"":GameLocalization.Text(StatusKey)+"\n";
                if(StatusKey=="powers.browser.locked")
                {
                    return UnlockHint() + "\n" + (Power == null ? GameLocalization.Text(DescriptionKey) : PowerDescriptionText.Format(Power));
                }
                return header+(Power==null?GameLocalization.Text(DescriptionKey):PowerDescriptionText.Format(Power));
            }
        }
        string UnlockHint()
        {
            string condition=GameLocalization.Text(Id+".unlock","");
            if (Progress.HasValue)
                condition += "\n" + UiNumber.Format(Progress.Value.current) + " / " + UiNumber.Format(Progress.Value.required);
            if (OverseerDefeated.HasValue)
                condition += "\n" + GameLocalization.Text("N69.bossProgress").Replace("{count}",OverseerDefeated.Value ? "1" : "0");
            return condition.Length>0?GameLocalization.Text("power.unlock.format").Replace("{condition}",condition):GameLocalization.Text(StatusKey);
        }
        public PowerChoiceCardData(string id,string nameKey,string descriptionKey,string iconId,int tier,int level,IBM.Application.PowerDescriptionData power=null,string statusKey=null, (IBM.Domain.GameNumber, IBM.Domain.GameNumber)? progress=null,bool? overseerDefeated=null)
        {
            if(string.IsNullOrWhiteSpace(id)||string.IsNullOrWhiteSpace(nameKey)||string.IsNullOrWhiteSpace(descriptionKey))
                throw new ArgumentException("Power card requires stable presentation and text IDs.");
            if(tier<1||tier>6)throw new ArgumentOutOfRangeException(nameof(tier));
            if(level<1)throw new ArgumentOutOfRangeException(nameof(level));
            Id=id;NameKey=nameKey;DescriptionKey=descriptionKey;IconId=iconId;Tier=tier;Level=level;Power=power;StatusKey=statusKey;Progress=progress;OverseerDefeated=overseerDefeated;
        }
    }
}
