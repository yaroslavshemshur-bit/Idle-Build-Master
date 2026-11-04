using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    // Only the backdrop leaves Safe Area. Its owner remains the content/input coordinate space.
    [DisallowMultipleComponent,RequireComponent(typeof(RectTransform),typeof(Image))]
    public sealed class CanvasDimmer:MonoBehaviour
    {
        static readonly Vector3[] corners=new Vector3[4];

        public static CanvasDimmer Ensure(Image owner)
        {
            var child=owner.transform.Find("CanvasDimmer");
            CanvasDimmer dimmer;
            if(child==null)
            {
                var go=new GameObject("CanvasDimmer",typeof(RectTransform),typeof(Image),typeof(CanvasDimmer));
                go.transform.SetParent(owner.transform,false);
                dimmer=go.GetComponent<CanvasDimmer>();
            }
            else dimmer=child.GetComponent<CanvasDimmer>();
            var image=dimmer.GetComponent<Image>();
            image.color=owner.color;image.material=owner.material;image.raycastTarget=owner.raycastTarget;
            // Raycasts on the child still bubble to the existing outside-click handler on its owner.
            dimmer.transform.SetAsFirstSibling();owner.enabled=false;
            dimmer.Refresh();return dimmer;
        }

        public static void Fit(RectTransform shade,RectTransform lowerBoundary=null)
        {
            var canvas=shade.GetComponentInParent<Canvas>();
            var parent=shade.parent as RectTransform;
            if(canvas==null||parent==null)return;
            ((RectTransform)canvas.rootCanvas.transform).GetWorldCorners(corners);
            Vector2 min=parent.InverseTransformPoint(corners[0]),max=parent.InverseTransformPoint(corners[2]);
            if(lowerBoundary!=null)
                min.y=parent.InverseTransformPoint(lowerBoundary.TransformPoint(lowerBoundary.rect.min)).y;
            shade.anchorMin=shade.anchorMax=shade.pivot=Vector2.zero;
            shade.anchoredPosition=min-parent.rect.min;shade.sizeDelta=max-min;
        }
        public void Refresh()=>Fit((RectTransform)transform);
        void OnEnable()=>Refresh();
        void LateUpdate()=>Refresh();
    }
}
