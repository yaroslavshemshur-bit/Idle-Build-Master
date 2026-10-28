using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    [ExecuteAlways,RequireComponent(typeof(GridLayoutGroup))]
    public sealed class ResponsiveEquipmentGrid : MonoBehaviour
    {
        public EquipmentScreenCatalog catalog;
        public EquipmentCardView[] cards;
        private float previousWidth=-1;
        private bool dirty=true;
        public void Invalidate()=>dirty=true;
        private void OnEnable()=>dirty=true;
        private void OnRectTransformDimensionsChange()=>dirty=true;
        private void LateUpdate()=>Reflow();
        public void Reflow()
        {
            float width=((RectTransform)transform).rect.width;
            if(catalog==null||cards==null||width<=0||(!dirty&&Mathf.Abs(width-previousWidth)<.1f))return;
            dirty=false;previousWidth=width;
            var grid=GetComponent<GridLayoutGroup>();
            int columns=Mathf.Clamp(Mathf.FloorToInt((width+catalog.spacing)/(catalog.minimumColumnWidth+catalog.spacing)),1,3);
            float cellWidth=(width-catalog.spacing*(columns-1))/columns;
            float height=catalog.minimumCardHeight;
            foreach(var card in cards)if(card!=null)height=Mathf.Max(height,card.MeasureHeight(cellWidth));
            grid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;grid.constraintCount=columns;
            grid.spacing=Vector2.one*catalog.spacing;grid.cellSize=new Vector2(cellWidth,height);
            foreach(var card in cards)if(card!=null)card.Arrange(cellWidth,height);
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
        }
    }
}
