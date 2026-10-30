using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    [ExecuteAlways,RequireComponent(typeof(GridLayoutGroup))]
    public sealed class ResponsiveStatGrid:MonoBehaviour
    {
        public int rows=4;
        private void OnRectTransformDimensionsChange(){var g=GetComponent<GridLayoutGroup>();if(g==null)return;var r=(RectTransform)transform;int count=Mathf.Max(1,rows);g.cellSize=new Vector2(Mathf.Max(1,(r.rect.width-g.spacing.x)/2),Mathf.Max(1,(r.rect.height-g.spacing.y*(count-1))/count));}
        private void OnEnable()=>OnRectTransformDimensionsChange();
    }
}
