using System.Collections.Generic;
using UnityEngine;
namespace IBM.Presentation.UI
{
    public static class CombatComposition
    {
        // All inputs and outputs are screen pixels. Y in the specification grows downward.
        public static bool UpperRow(int slot,int initialCount)=>initialCount>3&&slot>=0&&slot%2==1;
        public static Vector2 Foot(Rect safe,int slot,bool boss,out float maxHeight,int initialCount=6)
        {
            float s=safe.width/1206f,g=8*safe.width/360f,c=58*s;
            float lower=.475f*safe.height-10*s;
            maxHeight=Mathf.Min(.085f*safe.height,(lower-.218f*safe.height-16*s-2*c-g)/2);
            // Keep the established body size; move feet above the Auto tab and separate rows by the complete HUD.
            lower=.475f*safe.height-(92+12)*s;
            float upper=lower-maxHeight-(62+12)*s;
            float y=slot<0||boss||initialCount<=3?(upper+lower)/2:UpperRow(slot,initialCount)?upper:lower;
            int column=initialCount<=3?slot:slot/2;
            float x=slot<0?.20f:boss?.66f:column==0?.45f:column==1?.66f:.86f;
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
        public int InitialEnemyCount {get;private set;}
        public void Begin(string runId,object token,int initialCount=6)
        {
            if(run==runId&&ReferenceEquals(encounter,token))
            {if(InitialEnemyCount==0&&initialCount>0)InitialEnemyCount=initialCount;return;}
            run=runId;encounter=token;slots.Clear();next=0;InitialEnemyCount=initialCount;
        }
        public int Get(ulong id){if(!slots.TryGetValue(id,out int slot)){slot=next++;slots.Add(id,slot);}return slot;}
    }
}
