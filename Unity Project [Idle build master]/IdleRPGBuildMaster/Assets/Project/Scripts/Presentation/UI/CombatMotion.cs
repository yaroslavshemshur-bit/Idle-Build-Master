using System;
using UnityEngine;

namespace IBM.Presentation.UI
{
    [Serializable]
    public sealed class CombatMotionSettings
    {
        public bool enabled = true;
        [Range(.02f,.2f)] public float duration = .085f;
        [Range(0,.04f)] public float squash = .032f;
        [Range(0,3)] public float leanDegrees = 1.8f;
        [Range(0,8)] public float shiftPixels = 6f;
        [Range(.5f,.75f)] public float heroAdvanceWidths = .5f;
        [Range(.02f,.15f)] public float slashSeconds = .065f;
        [Range(0,12)] public float slashJitterPixels = 6;
        [Range(0,30)] public float slashJitterDegrees = 18;
        [Range(1,5)] public int effectBudget = 5;
        [Range(48,200)] public float slashLengthPixels = 144;
        [Range(2,24)] public float slashThicknessPixels = 14;
        public Sprite slashSprite;
        public Sprite impactSprite;
        [Range(80,240)] public float impactSizePixels = 180;
        [Range(0,1)] public float impactOpacity = .95f;
        [Range(.1f,.5f)] public float impactSeconds = .3f;
        [Range(0,.15f)] public float impactHoldSeconds = .08f;
        public Color slashColor = new Color(1,.94f,.73f,.8f);
        public AnimationCurve returnCurve = AnimationCurve.EaseInOut(0,1,1,0);
    }

    // One bounded state per actor. No delayed attacks, coroutine or event queue.
    public sealed class CombatMotionPulse
    {
        float last = float.NegativeInfinity, until, duration, epoch;
        float cadence = .1f;
        bool rapid;
        public int Count { get; private set; }
        public float Cadence => cadence;
        public void Trigger(float now,float configuredDuration)
        {
            float gap = now-last;
            if(gap>0 && gap<.5f)cadence=gap;
            bool wasActive=now<until;
            rapid=wasActive || gap<.07f;
            // Preserve phase across frame-sized gaps too: a short pulse can expire between
            // two rendered frames even though the attack train is continuous.
            if(!wasActive && gap>=.07f)epoch=now;
            duration=Mathf.Clamp(Mathf.Min(configuredDuration,cadence*.65f),.018f,.2f);
            last=now;until=now+duration;Count++;
        }
        public float Sample(float now,AnimationCurve curve)
        {
            if(now>=until || Count==0)return 0;
            // Do not reset phase during overlapping impulses: sustained fire must keep moving.
            if(rapid)return .5f+.5f*Mathf.Cos((now-epoch)*Mathf.PI*2*Mathf.Min(12,1/Mathf.Max(.001f,cadence)));
            return Mathf.Clamp01(curve.Evaluate(Mathf.Clamp01((now-last)/duration)));
        }
        public void Clear(){last=float.NegativeInfinity;until=0;Count=0;rapid=false;cadence=.1f;}
    }

    public sealed class CombatMotionGate
    {
        string run;object encounter;long sequence;
        public void Context(string nextRun,object nextEncounter)
        {if(run==nextRun && ReferenceEquals(encounter,nextEncounter))return;run=nextRun;encounter=nextEncounter;sequence=0;}
        public bool Accept(string sourceRun,object sourceEncounter,long nextSequence)
        {
            if(sourceRun!=run || !ReferenceEquals(sourceEncounter,encounter) || nextSequence<=sequence)return false;
            sequence=nextSequence;return true;
        }
    }

    public static class CombatMotionGeometry
    {
        // Foot-relative deformation, limited to a small envelope. HUD stays in layout space.
        public static Vector3 Offset(Rect visible,float amount,CombatMotionSettings settings,float pixelsPerUnit,bool hero)
        {
            float direction=hero?1:-1;
            var pivot=new Vector3(visible.center.x,visible.yMin,0);
            var scale=new Vector3(1+Mathf.Abs(amount)*Mathf.Min(.04f,settings.squash),1-Mathf.Abs(amount)*Mathf.Min(.04f,settings.squash),1);
            var rotation=Quaternion.Euler(0,0,-direction*amount*Mathf.Min(3,settings.leanDegrees));
            float advance=hero?visible.width*Mathf.Clamp(settings.heroAdvanceWidths,.5f,.75f):Mathf.Min(8,settings.shiftPixels)/Mathf.Max(1,pixelsPerUnit);
            return pivot-rotation*Vector3.Scale(pivot,scale)+Vector3.right*(direction*amount*advance);
        }
        public static float Variation(int serial,int salt)
        {unchecked{uint x=(uint)(serial*747796405+salt*2891336453L);x=(x^(x>>16))*2246822519u;return (x&65535)/32767.5f-1;}}
    }
}
