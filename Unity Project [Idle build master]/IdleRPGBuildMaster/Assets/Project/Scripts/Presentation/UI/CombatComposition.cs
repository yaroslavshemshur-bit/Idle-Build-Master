using System.Collections.Generic;
using UnityEngine;
namespace IBM.Presentation.UI
{
    public static class CombatComposition
    {
        // All inputs and outputs are screen pixels. Y in the specification grows downward.
        public static Vector2 Foot(Rect safe,int slot,bool boss,out float maxHeight)
        {
            float s=safe.width/1206f,g=8*safe.width/360f,c=58*s;
            float lower=.475f*safe.height-10*s;
            maxHeight=Mathf.Min(.085f*safe.height,(lower-.218f*safe.height-16*s-2*c-g)/2);
            // Keep the established body size; move feet above the Auto tab and separate rows by the complete HUD.
            lower=.475f*safe.height-(92+12)*s;
            float upper=lower-maxHeight-(62+12)*s;
            float y=slot<0||boss?(upper+lower)/2:slot<3?lower:upper;
            float x=slot<0?.20f:boss?.66f:slot%3==0?.45f:slot%3==1?.66f:.86f;
            if(boss)maxHeight=.16f*safe.height;
            return new Vector2(safe.x+x*safe.width,safe.yMax-y);
        }
        public static Rect Cover(Rect viewport,float bottom,float aspect)
        {
            float h=viewport.yMax-bottom,w=Mathf.Max(viewport.width,h*aspect);h=w/aspect;
            return new Rect(viewport.center.x-w/2,bottom,w,h);
        }
    }
    public sealed class CombatSlots
    {
        readonly Dictionary<ulong,int> slots=new Dictionary<ulong,int>();
        object encounter;string run;int next;
        public void Begin(string runId,object token)
        {if(run==runId&&ReferenceEquals(encounter,token))return;run=runId;encounter=token;slots.Clear();next=0;}
        public int Get(ulong id){if(!slots.TryGetValue(id,out int slot)){slot=next++;slots.Add(id,slot);}return slot;}
    }
}
