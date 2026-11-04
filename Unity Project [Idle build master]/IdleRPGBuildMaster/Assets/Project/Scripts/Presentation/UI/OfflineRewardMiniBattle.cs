using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    // Decorative UI only: no session, RNG, commands, rewards or combat subscriptions.
    public sealed class OfflineRewardMiniBattle:MonoBehaviour
    {
        public const float Period=1.1f,StrikeTime=.24f;
        public int StrikesObserved {get;private set;}
        public Image Hero {get;private set;}
        public Image Goblin {get;private set;}
        public Image Stroke {get;private set;}
        public Image Impact {get;private set;}
        HeroScreenCatalog catalog;
        SettingsRuntime preferences;
        readonly CombatMotionPulse attack=new CombatMotionPulse(),hit=new CombatMotionPulse();
        float opened;
        int lastCycle=-1;
        RectTransform stage;

        public void Initialize(HeroScreenCatalog source,SettingsRuntime settings=null)
        {
            catalog=source;preferences=settings;stage=(RectTransform)transform;
            Hero=Picture("Hero",catalog.Sprite("hero"));Goblin=Picture("FirstGoblin",catalog.Sprite("goblin"));
            Stroke=Picture("AttackStroke",catalog.combatMotion.slashSprite);
            Impact=Picture("HitImpact",catalog.combatMotion.impactSprite);
            ResetLoop();
        }
        Image Picture(string name,Sprite sprite)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
            go.transform.SetParent(transform,false);
            var image=go.GetComponent<Image>();image.sprite=sprite;image.preserveAspect=true;image.raycastTarget=false;
            image.rectTransform.anchorMin=image.rectTransform.anchorMax=Vector2.zero;
            image.rectTransform.pivot=new Vector2(.5f,0);
            return image;
        }
        void ResetLoop()
        {
            opened=Time.unscaledTime;lastCycle=-1;StrikesObserved=0;attack.Clear();hit.Clear();
            if(Hero!=null)RenderAt(0);
        }
        void OnEnable(){ResetLoop();}
        void OnDisable()
        {
            attack.Clear();hit.Clear();lastCycle=-1;
            if(Hero!=null){Pose(Hero,0,true);Pose(Goblin,0,false);Stroke.enabled=Impact.enabled=false;}
        }
        void Update(){if(catalog!=null)RenderAt(Time.unscaledTime-opened);}

        // Explicit elapsed time makes animation/layout verifiable without advancing a game session.
        public void RenderAt(float elapsed)
        {
            if(catalog==null)return;
            elapsed=Mathf.Max(0,elapsed);
            var motion=catalog.combatMotion;
            int cycle=Mathf.FloorToInt(elapsed/Period);
            float strike=cycle*Period+StrikeTime;
            if(motion.enabled&&elapsed>=strike&&cycle!=lastCycle)
            {
                lastCycle=cycle;StrikesObserved++;
                attack.Trigger(strike,motion.duration);hit.Trigger(strike,motion.duration*.65f);
            }
            float value=motion.enabled?attack.Sample(elapsed,motion.returnCurve):0;
            float reaction=motion.enabled?-.35f*hit.Sample(elapsed,motion.returnCurve):0;
            // A short anticipatory lean followed by the same lunge/return pulse as the game.
            float windup=motion.enabled&&elapsed<strike?-.065f*Mathf.Sin((elapsed-cycle*Period)/StrikeTime*Mathf.PI):0;
            Pose(Hero,value+windup,true);Pose(Goblin,reaction,false);
            float age=elapsed-strike;
            bool reduced=preferences?.Preferences?.Current.reduceFlashes==true;
            float fade=1-Mathf.Clamp01((age-motion.impactHoldSeconds)/Mathf.Max(.01f,motion.impactSeconds-motion.impactHoldSeconds));
            float scale=stage.rect.width/960f;
            Stroke.enabled=motion.enabled&&Stroke.sprite!=null&&age>=0&&age<motion.slashSeconds;
            Impact.enabled=motion.enabled&&Impact.sprite!=null&&age>=0&&age<motion.impactSeconds;
            PlaceEffect(Stroke,.57f,.31f,motion.slashLengthPixels*scale,55*scale);
            PlaceEffect(Impact,.635f,.34f,motion.impactSizePixels*.65f*scale,motion.impactSizePixels*.65f*scale);
            var color=motion.slashColor;color.a*=reduced?.4f:1;Stroke.color=color;
            Impact.color=new Color(1,1,1,motion.impactOpacity*fade*(reduced?.4f:1));
        }
        void Pose(Image image,float amount,bool hero)
        {
            if(stage==null||image.sprite==null)return;
            float height=stage.rect.height*(hero?.72f:.61f);
            float width=height*image.sprite.rect.width/image.sprite.rect.height;
            var rect=image.rectTransform;rect.sizeDelta=new Vector2(width,height);
            var bounds=new Rect(-width*.5f,0,width,height);
            var motion=catalog.combatMotion;
            var offset=CombatMotionGeometry.Offset(bounds,amount,motion,960/Mathf.Max(1,stage.rect.width),hero);
            rect.anchoredPosition=new Vector2(stage.rect.width*(hero?.32f:.68f),stage.rect.height*.095f)+(Vector2)offset;
            rect.localRotation=Quaternion.Euler(0,0,(hero?-1:1)*amount*Mathf.Min(3,motion.leanDegrees));
            rect.localScale=new Vector3(1+Mathf.Abs(amount)*Mathf.Min(.04f,motion.squash),1-Mathf.Abs(amount)*Mathf.Min(.04f,motion.squash),1);
        }
        void PlaceEffect(Image image,float x,float y,float width,float height)
        {
            image.rectTransform.pivot=new Vector2(.5f,.5f);
            image.rectTransform.anchoredPosition=new Vector2(stage.rect.width*x,stage.rect.height*y);
            image.rectTransform.sizeDelta=new Vector2(width,height);
        }
    }
}
