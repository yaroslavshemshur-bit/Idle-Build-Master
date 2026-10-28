using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    [ExecuteAlways,RequireComponent(typeof(GridLayoutGroup))]
    public sealed class ResponsiveStatGrid:MonoBehaviour
    {
        private void OnRectTransformDimensionsChange(){var g=GetComponent<GridLayoutGroup>();if(g==null)return;var r=(RectTransform)transform;g.cellSize=new Vector2(Mathf.Max(1,(r.rect.width-g.spacing.x)/2),Mathf.Max(1,(r.rect.height-g.spacing.y*3)/4));}
        private void OnEnable()=>OnRectTransformDimensionsChange();
    }
}
