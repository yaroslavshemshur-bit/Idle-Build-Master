using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    // Shade the existing nine-slice mesh so the button keeps a single outline.
    internal sealed class PetsPopupButtonDepth : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive()) return;
            Rect bounds = graphic.GetPixelAdjustedRect();
            var vertex = new UIVertex();
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                float vertical = Mathf.InverseLerp(bounds.yMin, bounds.yMax, vertex.position.y);
                float shade = Mathf.Lerp(.89f, 1f, vertical);
                var color = vertex.color;
                vertex.color = new Color32((byte)(color.r * shade), (byte)(color.g * shade), (byte)(color.b * shade), color.a);
                mesh.SetUIVertex(vertex, i);
            }
        }
    }
}
