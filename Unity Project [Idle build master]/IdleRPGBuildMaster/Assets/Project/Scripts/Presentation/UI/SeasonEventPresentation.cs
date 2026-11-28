using System;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    [CreateAssetMenu(menuName = "Reborn Stronger/Seasons/Event Presentation")]
    public sealed class SeasonEventPresentation : ScriptableObject
    {
        [Serializable]
        public sealed class RewardArt
        {
            public string contentId;
            public Sprite icon;
        }

        public string eventId, localizationPrefix;
        public SeasonEventWindow window;
        public Button entry;
        public Sprite crystals, fallbackReward, hudEntryIcon;
        public RewardArt[] rewardArt = Array.Empty<RewardArt>();
    }
}
