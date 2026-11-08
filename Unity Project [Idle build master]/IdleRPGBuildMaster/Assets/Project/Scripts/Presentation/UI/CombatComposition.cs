using System.Collections.Generic;
using UnityEngine;
namespace IBM.Presentation.UI
{
    public static class CombatComposition
    {
        // All inputs and outputs are screen pixels. Y in the specification grows downward.
        public static bool UpperRow(int slot,int initialCount)=>initialCount<=3?slot==1:slot>=0&&slot%2==1;
        public static float BodyPixelsPerUnit(float screenWidth, Rect visible, float maxHeight, bool hero, bool boss,
            int enemyCount, float widthMultiplier)
        {
            float widthFraction = boss ? .38f : !hero && enemyCount <= 3 ? .2125f : .17f;
            return Mathf.Min(screenWidth * widthFraction * widthMultiplier / visible.width, maxHeight / visible.height)
                * (hero ? 1.5f : .9f);
        }
        public static Vector2 Foot(Rect safe,int slot,bool boss,out float maxHeight,int initialCount=6)
        {
            float s=safe.width/1206f,g=8*safe.width/360f,c=58*s;
            float lower=.475f*safe.height-10*s;
            maxHeight=Mathf.Min(.085f*safe.height,(lower-.218f*safe.height-16*s-2*c-g)/2);
            // Keep the established body size; move feet above the Auto tab and separate rows by the complete HUD.
            lower=.475f*safe.height-(92+12)*s;
            float upper=lower-maxHeight-(62+12)*s;
            if(initialCount<=3)
            {
                // Keep the approved wedge near 0.125W. Twelve scaled pixels
                // clear the lower rear bar from the moving upper silhouette;
                // the lower foot stays at its established AUTO clearance.
                float step=.125f*safe.width+12*s;
                float middle=lower-step;
                float yWedge=middle+(slot==1&&!boss?-step:slot==2&&!boss?step:0);
                float xWedge=slot<0?.17f:boss?.66f:slot==0?.63f:.81f;
                if(slot>=0&&!boss)maxHeight*=1.25f;
                if(boss)maxHeight=.16f*safe.height;
                return new Vector2(safe.x+xWedge*safe.width,safe.yMax-yWedge);
            }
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
        public static float HudOffset(Rect safe,int slot,int initialCount)
        {
            if(initialCount>3)return 0;
            float s=safe.width/1206f;
            // The upper rear sprite can brush the front health bar during an
            // attack. A small left shift clears its actual opaque pixels.
            if(slot==0&&initialCount>=2)return -14*s;
            if(slot!=1)return 0;
            // The upper rear bar must end before the fixed chest column.
            return Mathf.Min(0,.86f*safe.width-8*s-(.81f*safe.width+205*s/2));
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
