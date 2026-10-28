using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public enum UiPanelPalette { Custom, Cream, Inset, Navy, Blue, Gold, Glass, Wallet, Red }

    // Native uGUI geometry: rounded panels remain editable and do not stretch atlas highlights.
    [AddComponentMenu("IBM/UI/Rounded Panel")]
    public sealed class UiRoundedPanel : Image
    {
        public UiPanelPalette palette;
        public float radius=20;
        public Sprite[] paletteSprites;
        bool HasSkin => paletteSprites!=null&&(int)palette<paletteSprites.Length&&paletteSprites[(int)palette]!=null;
        public override Texture mainTexture=>HasSkin?base.mainTexture:Texture2D.whiteTexture;
        public void SetPalette(UiPanelPalette value){palette=value;if(HasSkin)sprite=paletteSprites[(int)palette];SetAllDirty();}
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            if(HasSkin){base.OnPopulateMesh(vh);return;}
            vh.Clear();var r=GetPixelAdjustedRect();
            Color face=color, rim=color, edge=color;float border=0, bevel=0;
            switch(palette)
            {
                case UiPanelPalette.Cream: face=Hex(0xE8D6BE);rim=Hex(0xC7AC8C);edge=Hex(0x574537);border=3;bevel=8;break;
                case UiPanelPalette.Inset: face=Hex(0xF0E3D0);rim=Hex(0xF8EEDC);edge=rim;border=0;bevel=3;break;
                case UiPanelPalette.Navy: face=Hex(0x252D42);rim=Hex(0x39445E);edge=Hex(0x151D30);border=4;bevel=7;break;
                case UiPanelPalette.Blue: face=Hex(0x286BD0);rim=Hex(0x31AEFF);edge=Hex(0x172B50);border=4;bevel=7;break;
                case UiPanelPalette.Gold: face=Hex(0xFFCA43);rim=Hex(0xFFF090);edge=Hex(0x876226);border=3;bevel=7;break;
                case UiPanelPalette.Glass: face=new Color(.07f,.16f,.25f,.77f);rim=face;edge=face;break;
                case UiPanelPalette.Wallet: face=Hex(0x22232C);rim=Hex(0x3A3638);edge=Hex(0x171722);border=2;bevel=2;break;
                case UiPanelPalette.Red: face=Hex(0xEF302E);rim=Hex(0xFF7470);edge=Hex(0x181C28);border=3;bevel=2;break;
            }
            if(palette!=UiPanelPalette.Custom){face*=color;rim*=color;edge*=color;}
            if(palette==UiPanelPalette.Custom||palette==UiPanelPalette.Glass)
            {Round(vh,r,radius,face,face);return;}

            // All depths are in reference-resolution units: consistent bevels at every scale.
            bool raised=palette==UiPanelPalette.Blue||palette==UiPanelPalette.Gold||palette==UiPanelPalette.Navy;
            float depth=raised?9:palette==UiPanelPalette.Cream?10:3;
            float rad=radius;
            Round(vh,r,rad,edge,Shade(edge,.13f));
            r=Inset(r,border);rad=Mathf.Max(0,rad-border);
            Round(vh,r,rad,Shade(rim,-.36f),Shade(rim,.22f));
            // Face sits above the bottom lip; the broad darker lip supplies the button volume.
            r=new Rect(r.x,r.y+depth,r.width,Mathf.Max(0,r.height-depth-1));
            Round(vh,r,rad,Shade(rim,-.12f),Shade(rim,palette==UiPanelPalette.Navy?.10f:.24f));
            float bevelWidth=raised?7:bevel;
            r=Inset(r,bevelWidth);rad=Mathf.Max(0,rad-bevelWidth);
            Round(vh,r,rad,palette==UiPanelPalette.Gold?Hex(0xFFB728)*color:Shade(face,raised?-.16f:-.055f),palette==UiPanelPalette.Gold?Hex(0xFFE775)*color:Shade(face,raised?.12f:.07f));
            // Narrow upper rim plus a soft face highlight, clipped to the rounded silhouette.
            if(raised)
            {
                var gloss=new Rect(r.x+2,r.yMax-r.height*.48f,Mathf.Max(0,r.width-4),r.height*.48f);
                Round(vh,gloss,Mathf.Min(rad,gloss.height*.3f),new Color(1,1,1,0),new Color(1,1,1,.12f*color.a));
            }
        }
        static Color Shade(Color value,float amount)
        {var result=Color.Lerp(value,amount<0?Color.black:Color.white,Mathf.Abs(amount));result.a=value.a;return result;}

        static Color Hex(uint v)=>new Color((v>>16&255)/255f,(v>>8&255)/255f,(v&255)/255f,1);
        static Rect Inset(Rect r,float n)=>new Rect(r.x+n,r.y+n,Mathf.Max(0,r.width-2*n),Mathf.Max(0,r.height-2*n));
        static void Round(VertexHelper vh,Rect r,float radius,Color bottom,Color top)
        {
            if(r.width<=0||r.height<=0)return;
            radius=Mathf.Min(radius,Mathf.Min(r.width,r.height)*.5f);
            int start=vh.currentVertCount;vh.AddVert(r.center,Color.Lerp(bottom,top,.5f),Vector2.zero);
            for(int corner=0;corner<4;corner++)
            {
                var center=new Vector2(corner==0||corner==3?r.xMax-radius:r.xMin+radius,corner<2?r.yMax-radius:r.yMin+radius);
                for(int step=0;step<=8;step++)
                {
                    float angle=(corner*90+step*90f/8)*Mathf.Deg2Rad;
                    var p=center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
                    vh.AddVert(p,Color.Lerp(bottom,top,Mathf.InverseLerp(r.yMin,r.yMax,p.y)),Vector2.zero);
                }
            }
            for(int i=0;i<36;i++)vh.AddTriangle(start,start+1+i,start+1+(i+1)%36);
        }
    }
}
