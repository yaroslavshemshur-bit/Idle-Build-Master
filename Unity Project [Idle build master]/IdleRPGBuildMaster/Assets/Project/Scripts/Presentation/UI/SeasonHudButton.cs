using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed class SeasonHudButton : MonoBehaviour
    {
        public Button button;
        public Image emblem;
        public TMP_Text title, countdown;

        public void Render(Sprite sprite, string eventTitle, string remaining, bool visible)
        {
            if (emblem.sprite != sprite) emblem.sprite = sprite;
            if (title.text != eventTitle) title.text = eventTitle;
            if (countdown.text != remaining) countdown.text = remaining;
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        }
    }
}
