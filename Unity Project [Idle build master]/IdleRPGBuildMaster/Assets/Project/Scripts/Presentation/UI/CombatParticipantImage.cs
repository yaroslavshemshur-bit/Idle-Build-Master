using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    // Fit visible artwork, rather than transparent source margins, into a layout slot.
    public sealed class CombatParticipantImage:Image
    {
        public CombatParticipantArt art;
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            if(sprite==null){base.OnPopulateMesh(mesh);return;}
            var crop=art!=null?art.Bounds(sprite):new Rect(0,0,1,1);
            var r=GetPixelAdjustedRect();float aspect=sprite.rect.width*crop.width/(sprite.rect.height*crop.height);
            if(r.width/r.height>aspect){float w=r.height*aspect;r.x+=(r.width-w)/2;r.width=w;}
            else {float h=r.width/aspect;r.y+=(r.height-h)/2;r.height=h;}
            var uv=DataUtility.GetOuterUV(sprite);
            float l=Mathf.Lerp(uv.x,uv.z,crop.xMin),b=Mathf.Lerp(uv.y,uv.w,crop.yMin),
                right=Mathf.Lerp(uv.x,uv.z,crop.xMax),top=Mathf.Lerp(uv.y,uv.w,crop.yMax);
            mesh.Clear();mesh.AddVert(new Vector3(r.xMin,r.yMin,0),color,new Vector2(l,b));
            mesh.AddVert(new Vector3(r.xMin,r.yMax,0),color,new Vector2(l,top));
            mesh.AddVert(new Vector3(r.xMax,r.yMax,0),color,new Vector2(right,top));
            mesh.AddVert(new Vector3(r.xMax,r.yMin,0),color,new Vector2(right,b));
            mesh.AddTriangle(0,1,2);mesh.AddTriangle(2,3,0);
        }
    }
}
