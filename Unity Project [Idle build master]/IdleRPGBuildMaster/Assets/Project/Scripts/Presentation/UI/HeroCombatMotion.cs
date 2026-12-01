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
        float heroFall;
        sealed class FallingEnemy
        {
            public SpriteRenderer sprite;
            public Vector3 origin;
            public Rect bounds;
            public Color tint;
            public float born;
        }
        readonly System.Collections.Generic.List<FallingEnemy> fallingEnemies=new System.Collections.Generic.List<FallingEnemy>(6);
        static Vector3 GroundedOffset(Rect bounds,float angle)
        {
            // Rotate around the silhouette centre, then keep the lower edge on the ground.
            float radians=angle*Mathf.Deg2Rad;
            float halfHeight=(Mathf.Abs(Mathf.Sin(radians))*bounds.width+Mathf.Abs(Mathf.Cos(radians))*bounds.height)*.5f;
            Vector3 rotated=Quaternion.Euler(0,0,angle)*(Vector3)bounds.center;
            return new Vector3(bounds.center.x,bounds.yMin+halfHeight,0)-rotated;
        }
        void Fall(ActorBinding actor)
        {
            if(actor.deathShown||actor.visual.body.sprite==null)return;
            actor.deathShown=true;
            FallingEnemy effect=null;
            foreach(var entry in fallingEnemies)if(!entry.sprite.gameObject.activeSelf){effect=entry;break;}
            if(effect==null&&fallingEnemies.Count<6)
            {
                var renderer=new GameObject("Falling enemy").AddComponent<SpriteRenderer>();
                renderer.transform.SetParent(worldRoot,false);
                effect=new FallingEnemy{sprite=renderer};fallingEnemies.Add(effect);
            }
            if(effect==null){effect=fallingEnemies[0];foreach(var entry in fallingEnemies)if(entry.born<effect.born)effect=entry;}
            effect.sprite.sprite=actor.visual.body.sprite;
            effect.bounds=catalog.VisibleBounds(effect.sprite.sprite);
            effect.sprite.sortingOrder=actor.visual.body.sortingOrder-1;
            effect.origin=actor.visual.transform.localPosition;
            effect.sprite.transform.localScale=actor.visual.transform.localScale;
            effect.sprite.transform.localPosition=effect.origin;
            effect.sprite.transform.localRotation=Quaternion.identity;
            effect.tint=catalog.ActorTint(actor.data.DefinitionId);
            effect.sprite.color=effect.tint;
            effect.born=Time.unscaledTime;
            effect.sprite.gameObject.SetActive(true);
            actor.visual.gameObject.SetActive(false);
        }
        void TickFalls()
        {
            foreach(var effect in fallingEnemies)
            {
                if(!effect.sprite.gameObject.activeSelf)continue;
                float age=(Time.unscaledTime-effect.born)/.42f;
                if(age>=1){effect.sprite.gameObject.SetActive(false);continue;}
                float angle=-82*Mathf.SmoothStep(0,1,age/.72f);
                var body=effect.sprite.transform;
                body.localRotation=Quaternion.Euler(0,0,angle);
                body.localPosition=effect.origin+Vector3.Scale(GroundedOffset(effect.bounds,angle),body.localScale);
                var tint=effect.tint;tint.a*=1-Mathf.SmoothStep(0,1,(age-.48f)/.52f);
                effect.sprite.color=tint;
            }
        }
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
            heroFall=0;
            foreach(var enemy in fallingEnemies)if(enemy.sprite!=null)enemy.sprite.gameObject.SetActive(false);
            foreach(var actor in actors.Values)ResetMotion(actor);
            foreach(var slash in slashes)Retire(slash);
            if(context){motionRun=null;motionEncounter=null;motionGate.Context(null,null);}
        }
        static void ResetMotion(ActorBinding actor)
        {actor.motion.Clear();actor.hitMotion.Clear();if(actor.visual!=null && actor.visual.body!=null){var t=actor.visual.body.transform;t.localPosition=Vector3.zero;t.localRotation=Quaternion.identity;t.localScale=Vector3.one;}}
        void SyncMotionContext()
        {
            bool changed=motionRun!=model.RunId || !ReferenceEquals(motionEncounter,model.EncounterToken);
            if(!changed)return;
            if(motionRun!=model.RunId)
            {
                heroFall=0;
                foreach(var enemy in fallingEnemies)if(enemy.sprite!=null)enemy.sprite.gameObject.SetActive(false);
            }
            foreach(var actor in actors.Values){ResetMotion(actor);actor.deathShown=false;}
            foreach(var slash in slashes)
                if(motionRun!=model.RunId || !slash.terminal)Retire(slash);
            motionRun=model.RunId;motionEncounter=model.EncounterToken;
            motionGate.Context(motionRun,motionEncounter);
        }
        void MotionCommitted(CombatTimelineResult result)
        {
            if(model==null || !isActiveAndEnabled)return;
            // The current session publishes each committed slice once, including chained clears.
            combatPets?.Pulse(result.PetAbilityActivations);
            if(!Motion.enabled)return;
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
                if(data.Life!=ActorLifeState.Alive && actors.TryGetValue(data.InstanceId,out var actor))
                {
                    if(!data.IsHero&&data.Life==ActorLifeState.Dead)Fall(actor);
                    ResetMotion(actor);
                }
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
            if(actor.data.Hero)
            {
                bool down=actor.data.Life==ActorLifeState.Downed||actor.data.Life==ActorLifeState.Reviving;
                heroFall=Mathf.MoveTowards(heroFall,down?1:0,Time.unscaledDeltaTime/(down?.28f:.36f));
                if(heroFall>0)
                {
                    float angle=83*Mathf.SmoothStep(0,1,heroFall);
                    var body=actor.visual.body.transform;
                    // The cloak extends below the body silhouette when lying down.
                    // Settle the whole pose slightly lower as the fall completes.
                    body.localPosition=GroundedOffset(visible,angle)+Vector3.down*(visible.height*.035f*Mathf.SmoothStep(0,1,heroFall));
                    body.localRotation=Quaternion.Euler(0,0,angle);
                    body.localScale=Vector3.one;
                    return;
                }
            }
            if(!Motion.enabled || actor.data.Life!=ActorLifeState.Alive){ResetMotion(actor);return;}
            float value=actor.motion.Sample(Time.unscaledTime,Motion.returnCurve);
            if(Mathf.Abs(value)<.001f && !actor.data.Hero)value=-.35f*actor.hitMotion.Sample(Time.unscaledTime,Motion.returnCurve);
            var t=actor.visual.body.transform;
            t.localPosition=CombatMotionGeometry.Offset(visible,value,Motion,pixelsPerUnit,actor.data.Hero);
            t.localScale=new Vector3(1+Mathf.Abs(value)*Mathf.Min(.04f,Motion.squash),1-Mathf.Abs(value)*Mathf.Min(.04f,Motion.squash),1);
            t.localRotation=Quaternion.Euler(0,0,(actor.data.Hero?-1:1)*value*Mathf.Min(3,Motion.leanDegrees));
        }
        void DestroyMotion()
        {UnsubscribeMotion();foreach(var enemy in fallingEnemies)if(enemy.sprite!=null)Destroy(enemy.sprite.gameObject);fallingEnemies.Clear();foreach(var s in slashes)if(s.renderer!=null)Destroy(s.renderer.gameObject);slashes.Clear();}
    }
}
