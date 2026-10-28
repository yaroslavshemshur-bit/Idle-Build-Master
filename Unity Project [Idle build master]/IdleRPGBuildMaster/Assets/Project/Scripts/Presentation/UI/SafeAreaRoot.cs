using UnityEngine;
namespace IBM.Presentation.UI
{
    [ExecuteAlways, RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaRoot : MonoBehaviour
    {
        private Rect previous; private Vector2 size;
#if UNITY_EDITOR
        public bool previewInsets;
        public Rect normalizedPreview = new Rect(0,.03f,1,.93f);
#endif
        private void OnEnable() { previous=default; Apply(); }
        private void Update() => Apply();
        private void Apply()
        {
            var r=Screen.safeArea; var s=new Vector2(Screen.width,Screen.height);
            if(s.x<=0||s.y<=0)return;
            // Editor resize/capture may briefly report the previous display's safe rectangle.
            if(r.width<=0||r.height<=0||r.xMin<0||r.yMin<0||r.xMax>s.x||r.yMax>s.y)r=new Rect(Vector2.zero,s);
#if UNITY_EDITOR
            if(previewInsets)r=new Rect(Vector2.Scale(normalizedPreview.position,s),Vector2.Scale(normalizedPreview.size,s));
#endif
            var viewport=DesktopPortraitWindow.Viewport;
            var area=new Rect(viewport.x*s.x,viewport.y*s.y,viewport.width*s.x,viewport.height*s.y);
            r=Rect.MinMaxRect(Mathf.Max(r.xMin,area.xMin),Mathf.Max(r.yMin,area.yMin),Mathf.Min(r.xMax,area.xMax),Mathf.Min(r.yMax,area.yMax));
            if(r==previous&&s==size)return;
            previous=r;size=s;var rect=(RectTransform)transform;
            rect.anchorMin=r.min/s;rect.anchorMax=r.max/s;rect.offsetMin=rect.offsetMax=Vector2.zero;
        }
    }
}
