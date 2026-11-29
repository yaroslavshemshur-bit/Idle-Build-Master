using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed class SeasonMilestoneItem : MonoBehaviour
    {
        public RectTransform cards;
        public SeasonRewardCard standardCard, premiumCard;
        public Image marker, connector;
        public Sprite incomplete, completed;
        public TMP_Text threshold;
        readonly List<SeasonRewardCard> instances = new();

        public void Bind(SeasonMilestone milestone)
        {
            threshold.text = milestone.Threshold.ToString();
            marker.sprite = milestone.Processed ? completed : incomplete;
            if (connector) connector.enabled = milestone.Rewards.Count > 0;
            foreach (var card in instances) card.gameObject.SetActive(false);
            int active = 0;
            foreach (var reward in milestone.Rewards)
            {
                SeasonRewardCard card = null;
                foreach (var candidate in instances)
                    if (!candidate.gameObject.activeSelf && candidate.premium == reward.Premium)
                    {
                        card = candidate;
                        break;
                    }
                if (card == null)
                {
                    card = Instantiate(reward.Premium ? premiumCard : standardCard, cards);
                    instances.Add(card);
                }
                card.transform.SetSiblingIndex(active++);
                card.gameObject.SetActive(true);
                card.Bind(reward);
            }
        }
    }
}
