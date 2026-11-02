using UnityEngine;
namespace IBM.Presentation.UI
{
    [ExecuteAlways]
    public sealed class UnifiedCombatHeaderLayout : MonoBehaviour
    {
        public const float LowerInset=0;
        public RectTransform plaque,settings,collections,reward,chest,auto;
        public static float ButtonSide(float width,float height)=>.8f*Mathf.Min(width*.155f,(height*.218f-42*width/1206)/3);
        public void Apply()
        {
            var shell=(RectTransform)transform;float w=shell.rect.width,h=shell.rect.height,s=w/1206;
            if(w<=0||h<=0)return;
            float side=ButtonSide(w,h),top=18*s,gap=12*s;
            Place(plaque,.20f*w,top,.60f*w,.60f*w*435/1536);
            Place(settings,.98f*w-side,top,side,side);
            Place(collections,.98f*w-side,top+side+gap,side,side);
            Place(reward,.98f*w-side,top+2*(side+gap),side,side);
            Place(chest,.98f*w-side,top+3*(side+gap),side,side);
            // Authoring and lower-window builders place AUTO above panels. Never raise it over an opened modal here.
            Place(auto,.72f*w,(1-LowerWindowLayout.Top)*h+(LowerInset-92)*s,.28f*w,94*s);
        }
        void LateUpdate()=>Apply();
        public static void Place(RectTransform r,float x,float y,float w,float h)
        {if(r==null)return;r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);r.localScale=Vector3.one;}
    }
}
