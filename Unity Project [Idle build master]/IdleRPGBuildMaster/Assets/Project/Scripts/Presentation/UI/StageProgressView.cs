using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed class StageProgressView : MonoBehaviour
    {
        public Image panel, markerTemplate, connectorTemplate;
        public RectTransform markersRoot, connectorsRoot;
        public Sprite standard, inactive, completed, boss, inactiveConnector, completedConnector;

        readonly List<Image> markers = new();
        int count;
        long clears;
        bool isBoss;

        public void Render(int required, long cleared, bool bossStage, Sprite theme)
        {
            var background = theme ? theme : standard;
            if (panel.sprite != background)
            {
                panel.sprite = background;
                panel.type = background && background.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            }

            required = bossStage ? 1 : Mathf.Max(0, required);
            cleared = System.Math.Clamp(cleared, 0L, required);
            if (required == count && cleared == clears && bossStage == isBoss) return;
            bool geometryChanged = count != required;
            count = required;
            clears = cleared;
            isBoss = bossStage;
            FillPool(markers, markerTemplate, markersRoot, count);
            if (connectorsRoot && connectorsRoot.gameObject.activeSelf) connectorsRoot.gameObject.SetActive(false);

            for (int i = 0; i < count; i++)
            {
                var sprite = isBoss ? boss : i < clears ? completed : inactive;
                if (markers[i].sprite != sprite) markers[i].sprite = sprite;
                var color = isBoss && clears > 0 ? new Color(.66f, 1f, .66f) : Color.white;
                if (markers[i].color != color) markers[i].color = color;
            }

            if (geometryChanged) Layout();
        }

        static void FillPool(List<Image> pool, Image template, RectTransform root, int needed)
        {
            while (pool.Count < needed) pool.Add(Instantiate(template, root));
            for (int i = 0; i < pool.Count; i++)
                if (pool[i].gameObject.activeSelf != (i < needed)) pool[i].gameObject.SetActive(i < needed);
        }

        void OnRectTransformDimensionsChange() => Layout();

        void Layout()
        {
            if (count == 0 || !markersRoot) return;
            float step = markersRoot.rect.width / count;
            float size = Mathf.Max(0, Mathf.Min(markersRoot.rect.height, step * .77f));
            for (int i = 0; i < count; i++)
            {
                Place(markers[i].rectTransform, (i + .5f) / count, size, size);
            }
        }

        static void Place(RectTransform rect, float x, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(x, .5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
