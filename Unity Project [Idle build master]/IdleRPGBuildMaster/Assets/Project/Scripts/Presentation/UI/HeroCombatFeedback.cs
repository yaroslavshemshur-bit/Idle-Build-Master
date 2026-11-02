using System;
using System.Collections.Generic;
using IBM.Application;
using IBM.Domain;
using TMPro;
using UnityEngine;

namespace IBM.Presentation.UI
{
    [DefaultExecutionOrder(100)]
    public sealed class HeroCombatFeedback:MonoBehaviour
    {
        sealed class Emission{public ulong actor;public GameNumber amount;public bool healing,incoming;public Vector3? position;}
        sealed class Floating{public ulong actor;public TMP_Text text;public Vector2 origin;public float born,drift;public bool healing;}
        public SettingsRuntime runtime;
        public Action VibrateForTests;
        public int VibrationCount{get;private set;}public int ShakeCount{get;private set;}
        public int EmittedCount{get;private set;}
        public event Action<ulong,GameNumber,bool> NumberShown;
        HeroScreenPresenter hero;ICombatFeedbackPort port;DamageNumberAccumulator numbers;
        readonly List<Emission> queue=new List<Emission>();readonly List<Floating> active=new List<Floating>();
        readonly Stack<TMP_Text> pool=new Stack<TMP_Text>();
        Camera camera;Vector3 cameraOrigin;float lastHit=float.NegativeInfinity,shakeUntil;bool reduced;
        bool listening;
        SettingsScreenCatalog C=>runtime.catalog;
        public bool HasEventPort=>port!=null;
        public void Bind(HeroScreenPresenter owner,ICombatFeedbackPort source)
        {
            Detach();ClearPresentation();
            hero=owner;port=source;camera=hero.worldCamera;cameraOrigin=camera.transform.localPosition;
            numbers=new DamageNumberAccumulator(C.numberWindow);numbers.Shown+=Enqueue;
            runtime.Initialize();reduced=runtime.Preferences.Current.reducedNumbers;
            if(isActiveAndEnabled)Attach();
        }
        void Attach()
        {
            if(listening||numbers==null)return;
            listening=true;reduced=runtime.Preferences.Current.reducedNumbers;
            runtime.Preferences.Changed+=PreferencesChanged;
            if(port!=null)port.CombatAdvanced+=Committed;
        }
        void Detach()
        {
            if(!listening)return;listening=false;
            if(port!=null)port.CombatAdvanced-=Committed;
            if(runtime!=null&&runtime.Preferences!=null)runtime.Preferences.Changed-=PreferencesChanged;
        }
        // Presentation state must not cross a load/reset boundary where actor IDs are reused.
        public void ClearPresentation()
        {
            RestoreCamera();shakeUntil=0;lastHit=float.NegativeInfinity;
            numbers?.Clear();queue.Clear();while(active.Count>0)Recycle(0);
        }
        void PreferencesChanged()
        {
            var s=runtime.Preferences.Current;
            if(reduced!=s.reducedNumbers){numbers.FlushAll();reduced=s.reducedNumbers;}
            if(!s.shake){shakeUntil=0;RestoreCamera();}
        }
        void Committed(CombatTimelineResult result)
        {
            foreach(var fact in result.Vitals)Observe(fact.ActorId,fact.Amount,fact.Healing,fact.Hero);
            foreach(var actor in result.Combat.Actors)
                if(actor.Life==ActorLifeState.Dead||actor.Life==ActorLifeState.Downed)numbers.Flush(actor.InstanceId);
        }
        public void Observe(ulong actor,GameNumber amount,bool healing,bool isHero)
        {
            if(numbers==null||amount.CompareTo(GameNumber.Zero)<=0)return;
            numbers.Add(actor,amount,healing,Time.unscaledTime,healing||runtime.Preferences.Current.reducedNumbers);
            if(!healing){hero.PulseActor(actor,C.flashSeconds);if(isHero)HeroHit(Time.unscaledTime);else runtime.audioManager.Play("hit");}
        }
        public void HeroHit(float now)
        {
            if(now-lastHit<C.feedbackCooldown)return;lastHit=now;
            var s=runtime.Preferences.Current;runtime.audioManager.Play("hero.hit");
            if(s.shake){shakeUntil=now+C.shakeSeconds;ShakeCount++;}
            if(s.vibration)
            {
                VibrationCount++;
                if(VibrateForTests!=null)VibrateForTests();
#if UNITY_ANDROID && !UNITY_EDITOR
                else AndroidHaptics.Pulse();
#endif
            }
        }
        public void FlushActor(ulong id)=>numbers?.Flush(id);
        public void RestoreCamera(){if(camera!=null)camera.transform.localPosition=cameraOrigin;}
        void Enqueue(ulong actor,GameNumber amount,bool healing)
        {
            Vector3? position=null;if(hero.TryDamageAnchor(actor,out var p))position=p;
            queue.Add(new Emission{actor=actor,amount=amount,healing=healing,incoming=hero.IsHeroActor(actor),position=position});
        }
        void LateUpdate()
        {
            if(hero==null||numbers==null)return;
            numbers.Tick(Time.unscaledTime);
            foreach(var e in queue)
            {
                Vector3 p;if(e.position.HasValue)p=e.position.Value;else if(!hero.TryDamageAnchor(e.actor,out p))continue;
                // Keep at most three readable labels at one actor, including ungrouped hits.
                int count=0;
                for(int i=active.Count-1;i>=0;i--)
                {
                    var previous=active[i];
                    if(previous.actor!=e.actor||previous.healing!=e.healing)continue;
                    if(e.healing||++count>=2)Recycle(i);
                    else previous.origin+=Vector2.up*30;
                }
                var text=pool.Count>0?pool.Pop():Instantiate(C.numberPrefab,hero.view.actorHudLayer);
                if(active.Count>=Mathf.Max(1,C.numberBudget))Recycle(0);
                var rect=(RectTransform)text.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.pivot=new Vector2(.5f,.5f);rect.sizeDelta=new Vector2(300,90);rect.localScale=Vector3.one;
                rect.position=p;var origin=rect.anchoredPosition;
                float side=e.incoming?-1:1;
                origin.x+=(e.healing?-side:side)*(e.healing?34:24);
                if(e.healing)origin.y-=14;
                text.enableAutoSizing=false;text.fontSize=e.healing?38:51;
                text.fontStyle=FontStyles.Bold|FontStyles.Italic;text.alignment=TextAlignmentOptions.Center;
                text.outlineWidth=.24f;text.outlineColor=new Color32(48,25,34,255);
                text.text=(e.healing?"+":"−")+UiNumber.Format(e.amount);text.color=e.healing?new Color32(154,255,144,255):e.incoming?new Color32(255,133,116,255):new Color32(255,222,119,255);
                text.gameObject.SetActive(true);active.Add(new Floating{actor=e.actor,text=text,origin=origin,born=Time.unscaledTime,drift=(e.healing?-side:side)*(e.healing?26:43),healing=e.healing});
                EmittedCount++;NumberShown?.Invoke(e.actor,e.amount,e.healing);
            }
            queue.Clear();
            for(int i=active.Count-1;i>=0;i--)
            {var f=active[i];float t=(Time.unscaledTime-f.born)/C.numberLifetime;if(t>=1){Recycle(i);continue;}
             var rect=f.text.rectTransform;
             float rise=1-(1-t)*(1-t);
             rect.anchoredPosition=f.origin+new Vector2(f.drift*rise,C.numberRise*1.4f*rise);
             rect.localScale=Vector3.one*(t<.16f?Mathf.Lerp(.82f,1.15f,t/.16f):Mathf.Lerp(1.15f,1,Mathf.Clamp01((t-.16f)/.26f)));
             f.text.alpha=1-Mathf.SmoothStep(0,1,(t-.55f)/.45f);}
            if(camera!=null&&runtime.Preferences.Current.shake&&Time.unscaledTime<shakeUntil)
            {
                float fade=(shakeUntil-Time.unscaledTime)/C.shakeSeconds;
                float units=C.shakePixels/camera.pixelHeight*camera.orthographicSize*2;
                camera.transform.localPosition=cameraOrigin+new Vector3(Mathf.Sin(Time.unscaledTime*95),Mathf.Cos(Time.unscaledTime*123),0)*units*fade;
            }
            else RestoreCamera();
        }
        void Recycle(int i){var f=active[i];f.text.gameObject.SetActive(false);pool.Push(f.text);active.RemoveAt(i);}
        void OnEnable()=>Attach();
        void OnDisable(){Detach();ClearPresentation();}
        void OnDestroy()=>Detach();
    }
}
