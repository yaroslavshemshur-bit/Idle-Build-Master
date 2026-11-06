using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    // Keep the artwork at full width and reveal it through a clip; never squash its end caps.
    public sealed class SlicedBarFill : MonoBehaviour
    {
        Image fill,frame;
        RectTransform clip,track;
        Vector2 minimum,maximum,originalMin,originalMax,minAnchor,maxAnchor;
        public static void Ensure(Image value)
        {
            if(value==null||value.GetComponent<SlicedBarFill>()!=null)return;
            value.gameObject.AddComponent<SlicedBarFill>().Initialize(value);
        }
        public static void SetTrackVisible(Image value,bool visible)
        {
            Ensure(value);
            if(value!=null)value.GetComponent<SlicedBarFill>().track.gameObject.SetActive(visible);
        }
        void Initialize(Image value)
        {
            fill=value;track=(RectTransform)value.transform.parent;frame=track.GetComponent<Image>();
            var rect=value.rectTransform;originalMin=rect.offsetMin;originalMax=rect.offsetMax;minAnchor=rect.anchorMin;maxAnchor=rect.anchorMax;
            minimum=originalMin;maximum=originalMax;
            clip=new GameObject("FillClip",typeof(RectTransform),typeof(RectMask2D)).GetComponent<RectTransform>();
            clip.SetParent(track,false);clip.SetSiblingIndex(value.transform.GetSiblingIndex());
            clip.anchorMin=Vector2.zero;clip.anchorMax=Vector2.one;clip.offsetMin=minimum;clip.offsetMax=maximum;
            rect.SetParent(clip,false);rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,.5f);rect.anchoredPosition=Vector2.zero;
            fill.type=Image.Type.Sliced;fill.preserveAspect=false;
            if(frame!=null){frame.type=Image.Type.Sliced;frame.preserveAspect=false;}
            Refresh();
        }
        void LateUpdate()=>Refresh();
        void Refresh()
        {
            if(fill==null||clip==null)return;
            minimum=Vector2.Scale(minAnchor,track.rect.size)+originalMin;
            maximum=Vector2.Scale(maxAnchor-Vector2.one,track.rect.size)+originalMax;
            float height=Mathf.Max(0,track.rect.height+maximum.y-minimum.y);
            float width=Mathf.Max(0,track.rect.width+maximum.x-minimum.x);
            clip.anchorMin=clip.anchorMax=Vector2.zero;clip.pivot=Vector2.zero;
            clip.anchoredPosition=minimum;clip.sizeDelta=new Vector2(width*Mathf.Clamp01(fill.fillAmount),height);
            fill.rectTransform.sizeDelta=new Vector2(width,height);
            fill.enabled=fill.fillAmount>0;
            if(fill.sprite!=null&&height>0)fill.pixelsPerUnitMultiplier=fill.sprite.rect.height/height;
            if(frame!=null&&frame.sprite!=null&&track.rect.height>0)frame.pixelsPerUnitMultiplier=frame.sprite.rect.height/track.rect.height;
        }
    }
}
