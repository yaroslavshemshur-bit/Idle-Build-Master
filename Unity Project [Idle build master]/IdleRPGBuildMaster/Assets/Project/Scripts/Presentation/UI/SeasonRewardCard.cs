using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed class SeasonRewardCard : MonoBehaviour
    {
        public bool premium;
        public Image icon, check;
        public TMP_Text label;

        public void Bind(SeasonRewardCardData data)
        {
            icon.sprite = data.Icon;
            icon.enabled = data.Icon != null;
            label.text = data.Label;
            check.enabled = data.Processed;
        }
    }
}
