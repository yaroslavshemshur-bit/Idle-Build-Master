using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public enum WorldNavigationSymbolKind { BackArrow, CurrentLocation }

    // Small editable uGUI symbols; no generated textures or dependency on font glyphs.
    [AddComponentMenu("IBM/UI/World Navigation Symbol")]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class WorldNavigationSymbol : MaskableGraphic
    {
        public WorldNavigationSymbolKind kind;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); var r=GetPixelAdjustedRect();
            if(r.width<=0||r.height<=0)return;
            if(kind==WorldNavigationSymbolKind.BackArrow)
            {
                var points=new[]{new Vector2(.04f,.5f),new Vector2(.45f,.92f),new Vector2(.45f,.70f),
                    new Vector2(.96f,.70f),new Vector2(.96f,.30f),new Vector2(.45f,.30f),new Vector2(.45f,.08f)};
                Polygon(vh,r,points,new Color32(21,48,91,255));
                for(int i=0;i<points.Length;i++)points[i]=new Vector2(.5f,.5f)+(points[i]-new Vector2(.5f,.5f))*.86f;
                Polygon(vh,r,points,Color.white);
            }
            else
            {
                Color edge=new Color32(9,72,151,255),face=new Color32(15,145,255,255);
                Polygon(vh,r,new[]{new Vector2(.06f,.63f),new Vector2(.5f,.02f),new Vector2(.94f,.63f)},edge);
                Circle(vh,r,new Vector2(.5f,.65f),.46f,edge);
                Polygon(vh,r,new[]{new Vector2(.14f,.63f),new Vector2(.5f,.10f),new Vector2(.86f,.63f)},face);
                Circle(vh,r,new Vector2(.5f,.65f),.39f,face);
                Circle(vh,r,new Vector2(.5f,.67f),.20f,new Color32(72,222,255,255));
                Circle(vh,r,new Vector2(.5f,.67f),.13f,new Color32(5,80,181,255));
            }
        }
        void Polygon(VertexHelper vh,Rect rect,Vector2[] points,Color tint)
        {
            int start=vh.currentVertCount;Vector2 center=Vector2.zero;
            foreach(var p in points)center+=p;center/=points.Length;
            Vertex(vh,rect,center,tint);
            foreach(var p in points)Vertex(vh,rect,p,tint);
            for(int i=0;i<points.Length;i++)vh.AddTriangle(start,start+1+i,start+1+(i+1)%points.Length);
        }
        void Circle(VertexHelper vh,Rect rect,Vector2 center,float widthRadius,Color tint)
        {
            var points=new Vector2[32];float yr=widthRadius*rect.width/rect.height;
            for(int i=0;i<points.Length;i++)
            {float a=i*Mathf.PI*2/points.Length;points[i]=center+new Vector2(Mathf.Cos(a)*widthRadius,Mathf.Sin(a)*yr);}
            Polygon(vh,rect,points,tint);
        }
        void Vertex(VertexHelper vh,Rect rect,Vector2 p,Color tint)
        {vh.AddVert(new Vector3(rect.x+p.x*rect.width,rect.y+p.y*rect.height,0),tint*color,Vector2.zero);}
    }
}
