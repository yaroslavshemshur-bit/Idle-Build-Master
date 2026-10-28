using TMPro;
using UnityEngine;

namespace IBM.Presentation.UI
{
    // Follow the rendered label width while retaining the parent layout's right limit.
    [ExecuteAlways, RequireComponent(typeof(RectTransform))]
    public sealed class InlineTextIcon : MonoBehaviour
    {
        public TMP_Text label;
        public float gap=10;
        private void LateUpdate()
        {
            if(label==null)return;
            var icon=(RectTransform)transform;
            var parent=(RectTransform)icon.parent;
            float left=label.rectTransform.anchorMin.x*parent.rect.width+label.rectTransform.offsetMin.x;
            float width=Mathf.Min(label.preferredWidth,label.rectTransform.rect.width);
            float desired=Mathf.Min(left+width+gap,parent.rect.width-icon.rect.width-12);
            float anchorReference=Mathf.Lerp(icon.anchorMin.x,icon.anchorMax.x,icon.pivot.x)*parent.rect.width;
            icon.anchoredPosition=new Vector2(desired+icon.rect.width*icon.pivot.x-anchorReference,icon.anchoredPosition.y);
        }
    }
}
