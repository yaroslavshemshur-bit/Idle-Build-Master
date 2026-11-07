using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public enum UiGlyph { Sword, Heart, Shield, Cross, Target, Wing, Boot, Chart, Lightning, Boss, Info, Chevron, Play, Sparkle }
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class UiGlyphGraphic : MaskableGraphic
    {
        public UiGlyph glyph;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            switch(glyph)
            {
                case UiGlyph.Sword: Poly(vh,color,new Vector2(.13f,.08f),new Vector2(.22f,.04f),new Vector2(.42f,.28f),new Vector2(.57f,.15f),new Vector2(.65f,.24f),new Vector2(.52f,.38f),new Vector2(.89f,.79f),new Vector2(.93f,.98f),new Vector2(.74f,.91f),new Vector2(.38f,.50f),new Vector2(.23f,.62f),new Vector2(.15f,.53f),new Vector2(.29f,.39f));break;
                case UiGlyph.Shield: Poly(vh,color,new Vector2(.5f,.02f),new Vector2(.88f,.30f),new Vector2(.91f,.83f),new Vector2(.5f,.98f),new Vector2(.09f,.83f),new Vector2(.12f,.30f));Poly(vh,new Color(1,1,1,.7f),new Vector2(.5f,.25f),new Vector2(.7f,.41f),new Vector2(.72f,.69f),new Vector2(.5f,.77f),new Vector2(.28f,.69f),new Vector2(.3f,.41f));break;
                case UiGlyph.Cross: Box(vh,.38f,.05f,.24f,.9f);Box(vh,.05f,.38f,.9f,.24f);break;
                case UiGlyph.Chart: Box(vh,.06f,.05f,.22f,.46f);Box(vh,.39f,.05f,.22f,.68f);Box(vh,.72f,.05f,.22f,.90f);break;
                case UiGlyph.Boot: Poly(vh,color,new Vector2(.12f,.08f),new Vector2(.86f,.08f),new Vector2(.8f,.31f),new Vector2(.75f,.93f),new Vector2(.36f,.93f),new Vector2(.39f,.39f),new Vector2(.12f,.23f));break;
                case UiGlyph.Wing: Poly(vh,color,new Vector2(.08f,.35f),new Vector2(.25f,.08f),new Vector2(.51f,.15f),new Vector2(.94f,.49f),new Vector2(.45f,.40f),new Vector2(.95f,.75f),new Vector2(.37f,.57f),new Vector2(.95f,.98f),new Vector2(.2f,.65f));break;
                case UiGlyph.Lightning: Poly(vh,new Color(.12f,.07f,.2f),new Vector2(.46f,.99f),new Vector2(.91f,.99f),new Vector2(.68f,.61f),new Vector2(.93f,.61f),new Vector2(.28f,.01f),new Vector2(.38f,.42f),new Vector2(.12f,.42f));Poly(vh,color,new Vector2(.51f,.92f),new Vector2(.78f,.92f),new Vector2(.55f,.55f),new Vector2(.76f,.55f),new Vector2(.39f,.18f),new Vector2(.47f,.49f),new Vector2(.24f,.49f));break;
                case UiGlyph.Play: Poly(vh,color,new Vector2(.16f,.07f),new Vector2(.94f,.5f),new Vector2(.16f,.93f));break;
                case UiGlyph.Sparkle:
                    Poly(vh, color, new Vector2(.5f,.5f), new Vector2(.5f,0), new Vector2(.63f,.36f),
                        new Vector2(1,.5f), new Vector2(.63f,.64f), new Vector2(.5f,1), new Vector2(.37f,.64f),
                        new Vector2(0,.5f), new Vector2(.37f,.36f), new Vector2(.5f,0));
                    break;
                case UiGlyph.Chevron: Poly(vh,color,new Vector2(.08f,.73f),new Vector2(.92f,.73f),new Vector2(.5f,.22f));break;
                case UiGlyph.Info: Ring(vh,.5f,.5f,.46f,.34f);Box(vh,.43f,.22f,.14f,.34f);Box(vh,.43f,.67f,.14f,.13f);break;
                case UiGlyph.Target: Ring(vh,.5f,.5f,.36f,.26f);Ring(vh,.5f,.5f,.10f,0);Box(vh,.46f,0,.08f,1);Box(vh,0,.46f,1,.08f);break;
                case UiGlyph.Heart: Ring(vh,.28f,.68f,.24f,0);Ring(vh,.72f,.68f,.24f,0);Poly(vh,color,new Vector2(.04f,.64f),new Vector2(.96f,.64f),new Vector2(.5f,.04f));break;
                case UiGlyph.Boss: Ring(vh,.5f,.45f,.38f,0);Poly(vh,color,new Vector2(.2f,.55f),new Vector2(.03f,.98f),new Vector2(.42f,.71f));Poly(vh,color,new Vector2(.8f,.55f),new Vector2(.97f,.98f),new Vector2(.58f,.71f));Eye(vh,.24f);Eye(vh,.59f);break;
            }
        }
        void Eye(VertexHelper vh,float x)=>Poly(vh,Color.white,new Vector2(x,.57f),new Vector2(x+.20f,.49f),new Vector2(x+.15f,.32f),new Vector2(x-.03f,.40f));
        void Box(VertexHelper vh,float x,float y,float w,float h)=>Poly(vh,color,new Vector2(x,y),new Vector2(x+w,y),new Vector2(x+w,y+h),new Vector2(x,y+h));
        void Ring(VertexHelper vh,float x,float y,float outer,float inner)
        {
            for(int i=0;i<32;i++){float a=i*Mathf.PI/16,b=(i+1)*Mathf.PI/16;Poly(vh,color,new Vector2(x+Mathf.Cos(a)*outer,y+Mathf.Sin(a)*outer),new Vector2(x+Mathf.Cos(b)*outer,y+Mathf.Sin(b)*outer),new Vector2(x+Mathf.Cos(b)*inner,y+Mathf.Sin(b)*inner),new Vector2(x+Mathf.Cos(a)*inner,y+Mathf.Sin(a)*inner));}
        }
        void Poly(VertexHelper vh,Color tint,params Vector2[] points)
        {
            var r=GetPixelAdjustedRect();int start=vh.currentVertCount;
            foreach(var p in points)vh.AddVert(new Vector2(r.x+p.x*r.width,r.y+p.y*r.height),tint,Vector2.zero);
            for(int i=1;i<points.Length-1;i++)vh.AddTriangle(start,start+i,start+i+1);
        }
    }
}
