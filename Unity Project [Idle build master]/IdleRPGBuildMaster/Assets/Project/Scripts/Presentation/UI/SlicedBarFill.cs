using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    // Keep the artwork at full width and reveal it through a clip; never squash its end caps.
    public sealed class SlicedBarFill : MonoBehaviour
    {
        Image fill,frame;
        RectTransform clip,track;
        Image barrier;
        float barrierFraction;
        public static void SetBarrier(Image value,float fraction)
        {
            Ensure(value);
            if(value==null)return;
            var bar=value.GetComponent<SlicedBarFill>();
            bar.barrierFraction=Mathf.Clamp01(fraction);
            if(bar.barrier==null&&bar.barrierFraction>0)
            {
                bar.barrier=new GameObject("BarrierOverlay",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image)).GetComponent<Image>();
                bar.barrier.transform.SetParent(bar.track,false);
                bar.barrier.transform.SetSiblingIndex(bar.clip.GetSiblingIndex()+1);
                bar.barrier.color=new Color(.12f,.88f,.8f,1);
                bar.barrier.raycastTarget=false;
            }
            bar.Refresh();
        }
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
            if(barrier!=null)
            {
                barrier.enabled=barrierFraction>0;
                var r=barrier.rectTransform;
                r.anchorMin=r.anchorMax=Vector2.zero;r.pivot=new Vector2(1,0);
                r.anchoredPosition=minimum+new Vector2(width,0);
                r.sizeDelta=new Vector2(width*barrierFraction,height);
            }
            if(fill.sprite!=null&&height>0)fill.pixelsPerUnitMultiplier=fill.sprite.rect.height/height;
            if(frame!=null&&frame.sprite!=null&&track.rect.height>0)frame.pixelsPerUnitMultiplier=frame.sprite.rect.height/track.rect.height;
        }
    }
}
