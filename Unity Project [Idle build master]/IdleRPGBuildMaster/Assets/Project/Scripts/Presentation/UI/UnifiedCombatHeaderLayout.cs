using UnityEngine;
namespace IBM.Presentation.UI
{
    [ExecuteAlways]
    public sealed class UnifiedCombatHeaderLayout : MonoBehaviour
    {
        public const float LowerInset=0;
        public RectTransform plaque,settings,collections,reward,chest,auto;
        public RectTransform wardrobe, pets, season;
        public static float ButtonSide(float width,float height)=>.8f*Mathf.Min(width*.155f,(height*.218f-42*width/1206)/3);
        public void Apply()
        {
            var shell=(RectTransform)transform;float w=shell.rect.width,h=shell.rect.height,s=w/1206;
            if(w<=0||h<=0)return;
            if (wardrobe)
            {
                ApplyMainHeader(w, h);
            }
            else
            {
                ApplyLegacyHeader(w, h, s);
            }
            // AUTO belongs to the existing lower panel.
            Place(auto,.72f*w,(1-LowerWindowLayout.Top)*h+(LowerInset-92)*s,.28f*w,94*s);
        }

        void ApplyMainHeader(float width, float height)
        {
            float edge = width * .024f;
            float gap = width * .010f;
            float sideWidth = Mathf.Clamp((height * .245f - width * .100f) / (4 * (325f / 414f)), width * .095f, width * .142f);
            float sideHeight = sideWidth * (325f / 414f);
            float step = sideHeight + gap;
            float right = width - edge - sideWidth;
            float rightTop = width * .080f;
            Place(settings, right, rightTop, sideWidth, sideHeight);
            Place(collections, right, rightTop + step, sideWidth, sideHeight);
            Place(wardrobe, right, rightTop + 2 * step, sideWidth, sideHeight);
            Place(pets, right, rightTop + 3 * step, sideWidth, sideHeight);

            float eventTop = width * .016f;
            // The compact hero health bar rises on short screens as the battle area shrinks.
            float leftStackDepth = (1 - LowerWindowLayout.Top) * height - .53f * width;
            float eventHeightLimit = Mathf.Max(.08f * width, leftStackDepth - eventTop - 2 * (sideHeight + gap));
            float eventWidth = Mathf.Min(.184f * width, 1.36f * sideWidth);
            float eventHeight = Mathf.Min(eventWidth * 1.25f, eventHeightLimit);
            Place(season, edge + (sideWidth - eventWidth) * .5f, eventTop, eventWidth, eventHeight);
            if (season && season.TryGetComponent<SeasonHudButton>(out var eventButton))
            {
                // Match the caption to the aspect-fitted emblem while keeping the full timer width.
                float halfTitle = Mathf.Min(.42f, .34f * eventHeight / eventWidth);
                LowerWindowLayout.Bounds(eventButton.title.rectTransform, .5f - halfTitle, .25f, .5f + halfTitle, .53f);
            }
            Place(reward, edge, eventTop + eventHeight + gap, sideWidth, sideHeight);
            Place(chest, edge, eventTop + eventHeight + gap + step, sideWidth, sideHeight);
            Place(plaque, .208f * width, .031f * width, .584f * width, .216f * width);
        }

        void ApplyLegacyHeader(float w, float h, float s)
        {
            float side=ButtonSide(w,h),top=18*s,gap=12*s;
            Place(plaque,.20f*w,top,.60f*w,.60f*w*435/1536);
            Place(settings,.98f*w-side,top,side,side);
            Place(collections,.98f*w-side,top+side+gap,side,side);
            Place(reward,.98f*w-side,top+2*(side+gap),side,side);
            Place(chest,.98f*w-side,top+3*(side+gap),side,side);
        }

        void OnEnable() => Apply();
        void OnRectTransformDimensionsChange() => Apply();
        public static void Place(RectTransform r,float x,float y,float w,float h)
        {if(r==null)return;r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);r.localScale=Vector3.one;}
    }
}
