using UnityEngine;

namespace IBM.Presentation.UI
{
    // Slider drives the clip width; the sliced artwork keeps its full width.
    // This preserves the left cap even at 1%, without shrinking both borders.
    public sealed class SettingsSliderFill:MonoBehaviour
    {
        public RectTransform area,art;
        float width=-1;
        void LateUpdate()
        {
            if(area==null||art==null||Mathf.Abs(width-area.rect.width)<.01f)return;
            width=area.rect.width;art.anchorMin=Vector2.zero;art.anchorMax=Vector2.up;art.pivot=new Vector2(0,.5f);
            art.anchoredPosition=Vector2.zero;art.sizeDelta=new Vector2(width,0);
        }
    }
}
