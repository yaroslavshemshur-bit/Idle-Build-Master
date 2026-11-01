using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    // Rounded, resolution-independent reward mark: no font or texture glyph dependency.
    public sealed class RewardCompletionCheck : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();var rect=GetPixelAdjustedRect();float scale=Mathf.Min(rect.width,rect.height);
            var center=rect.center;
            Vector2 a=center+new Vector2(-.32f,.01f)*scale;
            Vector2 b=center+new Vector2(-.10f,-.23f)*scale;
            Vector2 c=center+new Vector2(.32f,.27f)*scale;
            var shadow=new Vector2(0,-.035f)*scale;
            Stroke(mesh,a+shadow,b+shadow,c+shadow,.205f*scale,new Color(.12f,.27f,.08f,color.a));
            Stroke(mesh,a,b,c,.185f*scale,new Color(.18f,.46f,.07f,color.a));
            Stroke(mesh,a,b,c,.125f*scale,color);
            // Small pale green shine keeps the chunky mark readable on the purple crystal.
            var shine=new Vector2(0,.025f)*scale;
            Stroke(mesh,a+shine,b+shine,c+shine,.032f*scale,new Color(.68f,1f,.4f,color.a));
        }
        static void Stroke(VertexHelper mesh,Vector2 a,Vector2 b,Vector2 c,float width,Color tint)
        {
            Segment(mesh,a,b,width,tint);Segment(mesh,b,c,width,tint);
            Disc(mesh,a,width*.5f,tint);Disc(mesh,b,width*.5f,tint);Disc(mesh,c,width*.5f,tint);
        }
        static void Segment(VertexHelper mesh,Vector2 a,Vector2 b,float width,Color tint)
        {
            var direction=(b-a).normalized;var normal=new Vector2(-direction.y,direction.x)*width*.5f;
            int index=mesh.currentVertCount;
            mesh.AddVert(a-normal,tint,Vector2.zero);mesh.AddVert(a+normal,tint,Vector2.zero);
            mesh.AddVert(b+normal,tint,Vector2.zero);mesh.AddVert(b-normal,tint,Vector2.zero);
            mesh.AddTriangle(index,index+1,index+2);mesh.AddTriangle(index,index+2,index+3);
        }
        static void Disc(VertexHelper mesh,Vector2 center,float radius,Color tint)
        {
            const int sides=20;int index=mesh.currentVertCount;mesh.AddVert(center,tint,Vector2.zero);
            for(int i=0;i<=sides;i++)
            {
                float angle=i*Mathf.PI*2/sides;
                mesh.AddVert(center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius,tint,Vector2.zero);
                if(i>0)mesh.AddTriangle(index,index+i,index+i+1);
            }
        }
    }
}
