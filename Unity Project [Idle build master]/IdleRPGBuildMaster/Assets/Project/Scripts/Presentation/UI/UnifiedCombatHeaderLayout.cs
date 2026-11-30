using UnityEngine;
namespace IBM.Presentation.UI
{
    [ExecuteAlways]
    public sealed class UnifiedCombatHeaderLayout : MonoBehaviour
    {
        public const float LowerInset=0;
        public RectTransform plaque,settings,collections,reward,chest,auto;
        public RectTransform wardrobe, pets, season;
        [SerializeField] bool allowWrappedRightRail;
        bool crowded;

        internal void SetCrowded(bool value)
        {
            if (crowded == value) return;
            crowded = value;
            if (wardrobe) Apply();
        }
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
            const float widthBudgetAspect = 325f / 414f;
            float room = Mathf.InverseLerp(16f / 9f, 19.5f / 9f, height / width);
            float gap = width * Mathf.Lerp(.004f, .010f, room);
            float eventTop = width * Mathf.Lerp(.006f, .016f, room);
            float rightGap = width * Mathf.Lerp(.012f, .018f, room);
            float rightTop = rightGap;
            bool wrapRightRail = allowWrappedRightRail && crowded;

            // The compact hero health bar rises as the battle area shrinks.
            float leftDepth = (1 - LowerWindowLayout.Top) * height - .515f * width;
            float leftSpace = leftDepth - eventTop - 2 * gap;
            float eventReserve = width * Mathf.Lerp(.132f, .202f, room);
            float rightSpace = height * .25f - rightTop - 3 * rightGap;
            float sideWidth = Mathf.Clamp(
                Mathf.Min(width * (wrapRightRail ? .105f : Mathf.Lerp(.114f, .142f, room)),
                    (leftSpace - eventReserve) / (2 * widthBudgetAspect), rightSpace / (4 * widthBudgetAspect)),
                width * .08f, width * .142f);
            float sideHeight = sideWidth * .87f;
            float step = sideHeight + gap;
            float rightStep = sideHeight + rightGap;
            float right = width - edge - sideWidth;
            Place(settings, right, rightTop, sideWidth, sideHeight);
            if (wrapRightRail)
            {
                // Keep the right rail above the upper enemy in multi-enemy encounters.
                float inner = right - sideWidth - gap;
                Place(settings, inner, rightTop, sideWidth, sideHeight);
                Place(collections, right, rightTop, sideWidth, sideHeight);
                Place(wardrobe, inner, rightTop + rightStep, sideWidth, sideHeight);
                Place(pets, right, rightTop + rightStep, sideWidth, sideHeight);
            }
            else
            {
                Place(collections, right, rightTop + rightStep, sideWidth, sideHeight);
                Place(wardrobe, right, rightTop + 2 * rightStep, sideWidth, sideHeight);
                Place(pets, right, rightTop + 3 * rightStep, sideWidth, sideHeight);
            }

            float eventWidth = width * Mathf.Lerp(.175f, .184f, room);
            float eventHeight = Mathf.Min(eventWidth * 1.25f, Mathf.Max(.08f * width, leftSpace - 2 * sideHeight));
            Place(season, Mathf.Max(width * .010f, edge + (sideWidth - eventWidth) * .5f), eventTop, eventWidth, eventHeight);
            if (season && season.TryGetComponent<SeasonHudButton>(out var eventButton))
            {
                // Match the caption to the aspect-fitted emblem while keeping the full timer width.
                float halfTitle = Mathf.Min(.42f, .34f * eventHeight / eventWidth);
                LowerWindowLayout.Bounds(eventButton.title.rectTransform, .5f - halfTitle, .255f, .5f + halfTitle, .49f);
            }
            Place(reward, edge, eventTop + eventHeight + gap, sideWidth, sideHeight);
            Place(chest, edge, eventTop + eventHeight + gap + step, sideWidth, sideHeight);
            float centerScale = wrapRightRail ? .85f : Mathf.Lerp(.90f, 1f, room);
            float centerWidth = .584f * width * centerScale;
            Place(plaque, (width - centerWidth) * .5f, Mathf.Lerp(.022f, .031f, room) * width,
                centerWidth, centerWidth * (435f / 1536f));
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
