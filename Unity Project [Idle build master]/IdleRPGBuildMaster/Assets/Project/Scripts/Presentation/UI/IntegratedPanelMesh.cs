using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    // Extend only the top nine-slice row. Content and hit rectangles keep their original bounds.
    [ExecuteAlways,RequireComponent(typeof(Image))]
    public sealed class IntegratedPanelMesh:BaseMeshEffect
    {
        public const string SpriteName="Bottom_Back_Auto_Joined";
        public override void ModifyMesh(VertexHelper mesh)
        {
            var image=graphic as Image;
            if(!IsActive()||image==null||image.overrideSprite==null||image.overrideSprite.name!=SpriteName)return;
            float pixels=image.pixelsPerUnit*image.pixelsPerUnitMultiplier;
            float threshold=image.GetPixelAdjustedRect().yMax-image.overrideSprite.border.w/pixels;
            float extension=65/pixels;
            var vertex=new UIVertex();
            for(int i=0;i<mesh.currentVertCount;i++)
            {mesh.PopulateUIVertex(ref vertex,i);if(vertex.position.y>=threshold-.01f){vertex.position.y+=extension;mesh.SetUIVertex(vertex,i);}}
        }
    }
}
