using IBM.Application;
using IBM.Domain;
using UnityEngine;

namespace IBM.Presentation.UI
{
    public sealed partial class HeroScreenPresenter
    {
        readonly CombatMotionGate motionGate=new CombatMotionGate();
        ICombatFeedbackPort motionPort;
        string motionRun;object motionEncounter;
        int slashSerial;
        sealed class Slash
        {
            public SpriteRenderer renderer;
            public ulong target;
            public object encounter;
            public float born,lifetime;
            public bool terminal;
            public bool impact;
            public int serial;
        }
        readonly System.Collections.Generic.List<Slash> slashes=new System.Collections.Generic.List<Slash>();
        static void Retire(Slash slash)
        {if(slash.renderer!=null)slash.renderer.gameObject.SetActive(false);slash.target=0;slash.encounter=null;slash.terminal=false;slash.born=0;slash.lifetime=0;}
        CombatMotionSettings Motion=>catalog.combatMotion;
        void BindMotion(ICombatFeedbackPort source)
        {
            UnsubscribeMotion();ClearMotion(true);motionPort=source;
            if(isActiveAndEnabled && motionPort!=null)motionPort.CombatAdvanced+=MotionCommitted;
        }
        void UnsubscribeMotion(){if(motionPort!=null)motionPort.CombatAdvanced-=MotionCommitted;}
        void EnableMotion(){if(motionPort!=null){UnsubscribeMotion();motionPort.CombatAdvanced+=MotionCommitted;}}
        void DisableMotion(){UnsubscribeMotion();ClearMotion(false);}
        void ClearMotion(bool context)
        {
            foreach(var actor in actors.Values)ResetMotion(actor);
            foreach(var slash in slashes)Retire(slash);
            if(context){motionRun=null;motionEncounter=null;motionGate.Context(null,null);}
        }
        static void ResetMotion(ActorBinding actor)
        {actor.motion.Clear();actor.hitMotion.Clear();if(actor.visual!=null){var t=actor.visual.body.transform;t.localPosition=Vector3.zero;t.localRotation=Quaternion.identity;t.localScale=Vector3.one;}}
        void SyncMotionContext()
        {
            bool changed=motionRun!=model.RunId || !ReferenceEquals(motionEncounter,model.EncounterToken);
            if(!changed)return;
            foreach(var actor in actors.Values)ResetMotion(actor);
            foreach(var slash in slashes)
                if(motionRun!=model.RunId || !slash.terminal)Retire(slash);
            motionRun=model.RunId;motionEncounter=model.EncounterToken;
            motionGate.Context(motionRun,motionEncounter);
        }
        void MotionCommitted(CombatTimelineResult result)
        {
            if(model==null || !isActiveAndEnabled || !Motion.enabled)return;
            if(result.PresentationRunId!=motionRun || !ReferenceEquals(result.EncounterToken,motionEncounter))
            {
                var current=port?.Read(mode);
                if(current==null || current.RunId!=result.PresentationRunId || !ReferenceEquals(current.EncounterToken,result.EncounterToken))return;
                Refresh();LateUpdate();
            }
            if(!motionGate.Accept(result.PresentationRunId,result.EncounterToken,result.PresentationSequence))return;
            float now=Time.unscaledTime;
            foreach(var attack in result.Attacks)
            {
                if(!actors.TryGetValue(attack.AttackerId,out var actor))continue;
                actor.motion.Trigger(now,Motion.duration);
                if(!actor.data.Hero)continue;
                if(!actors.TryGetValue(attack.TargetId,out var target))continue;
                if(attack.Result.Hit && !target.data.Hero)target.hitMotion.Trigger(now,Motion.duration*.65f);
                EmitSlash(target,attack.TargetId,result.EncounterToken,attack.Result.Hit,!result.Combat.Active,actor.motion.Cadence,now);
            }
            // Downed/dead actors cannot keep a motion from an earlier attack in the slice.
            foreach(var data in result.Combat.Actors)
                if(data.Life!=ActorLifeState.Alive && actors.TryGetValue(data.InstanceId,out var actor))ResetMotion(actor);
        }
        void EmitSlash(ActorBinding target,ulong targetId,object encounter,bool hit,bool terminal,float cadence,float now)
        {
            Slash slot=null;
            int budget=Mathf.Clamp(Motion.effectBudget,1,5);
            if(slot==null)foreach(var s in slashes)if(!s.renderer.gameObject.activeSelf){slot=s;break;}
            if(slot==null && slashes.Count<budget)
            {
                var go=new GameObject("R18 Attack stroke");go.transform.SetParent(worldRoot,false);
                slot=new Slash{renderer=go.AddComponent<SpriteRenderer>()};slashes.Add(slot);
            }
            if(slot==null){slot=slashes[0];foreach(var s in slashes)if(s.serial<slot.serial)slot=s;}
            bool impact=hit && Motion.impactSprite!=null;
            var sprite=impact?Motion.impactSprite:Motion.slashSprite!=null?Motion.slashSprite:Resources.Load<Sprite>("CombatParticipant/Sprites/pixel_white");
            if(sprite==null)return;
            var body=target.visual.body;var bounds=catalog.VisibleBounds(body.sprite);
            // Snapshot before model refresh removes a killed actor or reuses its pooled visual.
            Vector3 center=target.visual.transform.TransformPoint(new Vector3(bounds.center.x,bounds.yMin+bounds.height*.55f,0));
            float units=worldCamera.orthographicSize*2/worldCamera.pixelHeight;
            int serial=++slashSerial;
            slot.serial=serial;
            float jitter=Mathf.Min(12,Motion.slashJitterPixels)*units;
            center+=new Vector3(CombatMotionGeometry.Variation(serial,1),CombatMotionGeometry.Variation(serial,2),0)*jitter;
            slot.renderer.sprite=sprite;slot.renderer.sortingOrder=22;
            slot.renderer.transform.position=center;
            slot.renderer.transform.rotation=Quaternion.Euler(0,0,45+CombatMotionGeometry.Variation(serial,3)*Mathf.Min(30,Motion.slashJitterDegrees));
            float length=Mathf.Min(Mathf.Clamp(Motion.slashLengthPixels,48,200)*units,bounds.height*target.visual.transform.lossyScale.y*.9f);
            slot.renderer.transform.localScale=new Vector3(length/sprite.bounds.size.x,Mathf.Clamp(Motion.slashThicknessPixels,2,24)*(hit?1:.43f)*units/sprite.bounds.size.y,1);
            if(impact)
            {
                float size=Mathf.Min(Mathf.Clamp(Motion.impactSizePixels,80,240)*units,bounds.height*target.visual.transform.lossyScale.y*1.1f);
                slot.renderer.transform.localScale=Vector3.one*(size/Mathf.Max(sprite.bounds.size.x,sprite.bounds.size.y));
                slot.renderer.transform.rotation=Quaternion.Euler(0,0,CombatMotionGeometry.Variation(serial,3)*Mathf.Min(30,Motion.slashJitterDegrees));
            }
            slot.impact=impact;
            slot.target=targetId;slot.encounter=encounter;slot.born=now;slot.terminal=terminal;
            slot.lifetime=impact?Mathf.Clamp(Motion.impactSeconds,.1f,.5f):Mathf.Clamp(Mathf.Min(Motion.slashSeconds,cadence*.55f),.016f,.15f);
            slot.renderer.gameObject.SetActive(true);
        }
        void TickSlashes()
        {
            bool reduced=settingsRuntime!=null && settingsRuntime.Preferences!=null && settingsRuntime.Preferences.Current.reduceFlashes;
            foreach(var s in slashes)
            {
                if(!s.renderer.gameObject.activeSelf)continue;
                float age=(Time.unscaledTime-s.born)/s.lifetime;
                if(!Motion.enabled || age>=1){Retire(s);continue;}
                float hold=s.impact?Mathf.Clamp(Motion.impactHoldSeconds,0,s.lifetime*.8f)/s.lifetime:0;
                float fade=Mathf.Clamp01((1-age)/(1-hold));
                var color=s.impact?new Color(1,1,1,Motion.impactOpacity):Motion.slashColor;color.a*=fade*(reduced?.4f:1);s.renderer.color=color;
            }
        }
        void ApplyMotion(ActorBinding actor,Rect visible,float pixelsPerUnit)
        {
            if(!Motion.enabled || actor.data.Life!=ActorLifeState.Alive){ResetMotion(actor);return;}
            float value=actor.motion.Sample(Time.unscaledTime,Motion.returnCurve);
            if(Mathf.Abs(value)<.001f && !actor.data.Hero)value=-.35f*actor.hitMotion.Sample(Time.unscaledTime,Motion.returnCurve);
            var t=actor.visual.body.transform;
            t.localPosition=CombatMotionGeometry.Offset(visible,value,Motion,pixelsPerUnit,actor.data.Hero);
            t.localScale=new Vector3(1+Mathf.Abs(value)*Mathf.Min(.04f,Motion.squash),1-Mathf.Abs(value)*Mathf.Min(.04f,Motion.squash),1);
            t.localRotation=Quaternion.Euler(0,0,(actor.data.Hero?-1:1)*value*Mathf.Min(3,Motion.leanDegrees));
        }
        void DestroyMotion()
        {UnsubscribeMotion();foreach(var s in slashes)if(s.renderer!=null)Destroy(s.renderer.gameObject);slashes.Clear();}
    }
}
