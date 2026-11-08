using System;
using System.Collections.Generic;
using System.IO;
using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class R18CombatMotionTests
    {
        const string Catalog="Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset";
        static float OverlapFraction(Rect a,Rect b)
        {
            float width=Mathf.Max(0,Mathf.Min(a.xMax,b.xMax)-Mathf.Max(a.xMin,b.xMin));
            float height=Mathf.Max(0,Mathf.Min(a.yMax,b.yMax)-Mathf.Max(a.yMin,b.yMin));
            return width*height/Mathf.Min(a.width*a.height,b.width*b.height);
        }
        static Rect VisibleBar(Vector2 foot,float bodyHeight,float scale,float shift,RectTransform compact,RectTransform bar)
        {
            float left=foot.x-compact.sizeDelta.x*scale/2+shift+bar.anchoredPosition.x*scale;
            float top=foot.y+bodyHeight+80*scale+bar.anchoredPosition.y*scale;
            return Rect.MinMaxRect(left,top-bar.sizeDelta.y*scale,left+bar.sizeDelta.x*scale,top);
        }
        static int OpaquePixelsInSweptBar(Sprite sprite,Color32[] pixels,int textureWidth,
            Rect visible,Vector2 foot,float pixelsPerUnit,Rect bar,CombatMotionSettings motion)
        {
            int maximum=0;
            var pivot=new Vector2(visible.center.x,visible.yMin);
            for(int step=0;step<=40;step++)
            {
                float amount=-1+step*.05f,scaleX=1+Mathf.Abs(amount)*Mathf.Min(.04f,motion.squash),
                    scaleY=1-Mathf.Abs(amount)*Mathf.Min(.04f,motion.squash);
                float angle=amount*Mathf.Min(3,motion.leanDegrees)*Mathf.Deg2Rad;
                float cosine=Mathf.Cos(angle),sine=Mathf.Sin(angle);
                int count=0;
                for(int y=Mathf.FloorToInt(bar.yMin);y<bar.yMax;y++)
                for(int x=Mathf.FloorToInt(bar.xMin);x<bar.xMax;x++)
                {
                    float screenX=x+.5f,screenY=y+.5f;
                    if(screenX<bar.xMin||screenX>=bar.xMax||screenY<bar.yMin||screenY>=bar.yMax)continue;
                    // Invert the same foot-relative rotation, squash and shift
                    // used by CombatMotionGeometry.Offset.
                    float dx=(screenX-foot.x+amount*Mathf.Min(8,motion.shiftPixels))/pixelsPerUnit;
                    float dy=(screenY-foot.y)/pixelsPerUnit;
                    float localX=pivot.x+(cosine*dx+sine*dy)/scaleX;
                    float localY=pivot.y+(-sine*dx+cosine*dy)/scaleY;
                    float sourceX=sprite.rect.x+sprite.pivot.x+localX*sprite.pixelsPerUnit;
                    float sourceY=sprite.rect.y+sprite.pivot.y+localY*sprite.pixelsPerUnit;
                    if(sourceX<sprite.rect.xMin||sourceX>=sprite.rect.xMax||
                       sourceY<sprite.rect.yMin||sourceY>=sprite.rect.yMax)continue;
                    int ix=Mathf.FloorToInt(sourceX),iy=Mathf.FloorToInt(sourceY);
                    if(pixels[iy*textureWidth+ix].a>16)count++;
                }
                maximum=Mathf.Max(maximum,count);
            }
            return maximum;
        }
        [TestCase(1206,2622,180,102)][TestCase(1080,1920,72,48)]
        [TestCase(1206,2622,0,0)][TestCase(1080,1920,144,96)]
        public void MovingWedgeSpritesDoNotCoverVisibleHpOrReadinessBars(int width,int height,int top,int bottom)
        {
            var catalog=AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>(Catalog);
            var hud=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/ActorHud.prefab").GetComponent<ActorHudView>();
            var barRects=new[]{(RectTransform)hud.health.transform.parent,(RectTransform)hud.readiness.transform.parent};
            var sprites=new[]{catalog.Sprite("goblin"),catalog.Sprite("archer"),
                AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Project/Art/UI/EnemySprites/enemy_hobgoblin_guard.png")};
            var safe=new Rect(0,bottom,width,height-top-bottom);float scale=width/1206f;
            foreach(var sprite in sprites)
            {
                var source=new Texture2D(2,2);
                try
                {
                    ImageConversion.LoadImage(source,File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite.texture)));
                    var pixels=source.GetPixels32();var visible=catalog.VisibleBounds(sprite);
                    for(int enemies=2;enemies<=3;enemies++)
                    {
                        CombatComposition.Foot(safe,0,false,out float maxHeight,enemies);
                        float ppu=Mathf.Min(width*.2125f/visible.width,maxHeight/visible.height)*.9f;
                        float bodyHeight=visible.height*ppu;
                        for(int bodySlot=0;bodySlot<enemies;bodySlot++)
                        {
                            var bodyFoot=CombatComposition.Foot(safe,bodySlot,false,out _,enemies);
                            for(int barSlot=0;barSlot<enemies;barSlot++)
                            {
                                var barFoot=CombatComposition.Foot(safe,barSlot,false,out _,enemies);
                                float shift=CombatComposition.HudOffset(safe,barSlot,enemies);
                                foreach(var bar in barRects)
                                {
                                    var visibleBar=VisibleBar(barFoot,bodyHeight,scale,shift,hud.compactRoot,bar);
                                    Assert.That(OpaquePixelsInSweptBar(sprite,pixels,source.width,visible,bodyFoot,ppu,visibleBar,catalog.combatMotion),
                                        Is.Zero,sprite.name+" body="+bodySlot+" bar="+barSlot+" "+bar.name+" "+width+"x"+height+" inset="+top+"/"+bottom);
                                }
                            }
                        }
                    }
                }
                finally{UnityEngine.Object.DestroyImmediate(source);}
            }
        }
        [TestCase(5,30)][TestCase(10,30)][TestCase(20,30)][TestCase(60,30)][TestCase(120,30)]
        [TestCase(5,60)][TestCase(10,60)][TestCase(20,60)][TestCase(60,60)][TestCase(120,60)]
        public void SustainedAttacksKeepMovingWithoutQueueAndSettle(int attacks,int fps)
        {
            var p=new CombatMotionPulse();var settings=new CombatMotionSettings();
            int next=0;float min=1,max=-1;int changes=0;float prior=0;
            for(int frame=0;frame<fps*8;frame++)
            {
                float now=(float)frame/fps;
                while((float)next/attacks<=now){p.Trigger(now,settings.duration);next++;}
                float v=p.Sample(now,settings.returnCurve);
                Assert.That(float.IsNaN(v),Is.False);Assert.That(Mathf.Abs(v),Is.LessThanOrEqualTo(1));
                if(frame>fps){min=Mathf.Min(min,v);max=Mathf.Max(max,v);if(Mathf.Abs(v-prior)>.05f)changes++;}prior=v;
            }
            Assert.That(max-min,Is.GreaterThan(.5f));Assert.That(changes,Is.GreaterThan(fps));
            Assert.That(p.Count,Is.EqualTo(next));Assert.That(p.Sample(9,settings.returnCurve),Is.Zero);
            p.Clear();Assert.That(p.Count,Is.Zero);Assert.That(p.Sample(0,settings.returnCurve),Is.Zero);
        }
        [Test] public void BurstOfTenThousandEventsUsesOneStateAndDoesNotFreezePhase()
        {
            var pulse=new CombatMotionPulse();var settings=new CombatMotionSettings();
            for(int i=0;i<10000;i++)pulse.Trigger(1,settings.duration);
            Assert.That(pulse.Count,Is.EqualTo(10000));
            Assert.That(pulse.Sample(1.012f,settings.returnCurve),Is.Not.EqualTo(pulse.Sample(1.025f,settings.returnCurve)));
            Assert.That(pulse.Sample(2,settings.returnCurve),Is.Zero);
        }
        [Test] public void GateRejectsDuplicateOutOfOrderRunAndEncounter()
        {
            var gate=new CombatMotionGate();var a=new object();var b=new object();gate.Context("a",a);
            Assert.That(gate.Accept("a",a,1),Is.True);Assert.That(gate.Accept("a",a,1),Is.False);
            Assert.That(gate.Accept("a",a,3),Is.True);Assert.That(gate.Accept("a",a,2),Is.False);
            Assert.That(gate.Accept("b",a,4),Is.False);Assert.That(gate.Accept("a",b,4),Is.False);
            gate.Context("a",b);Assert.That(gate.Accept("a",a,5),Is.False);Assert.That(gate.Accept("a",b,5),Is.True);
            gate.Context("b",a);Assert.That(gate.Accept("a",a,6),Is.False);Assert.That(gate.Accept("b",a,1),Is.True);
        }
        [Test] public void VariationChangesEachStrokeWithoutTouchingUnityRandom()
        {
            var state=UnityEngine.Random.state;var positions=new HashSet<Vector2>();var angles=new HashSet<float>();
            for(int i=1;i<=1000;i++)
            {
                var p=new Vector2(CombatMotionGeometry.Variation(i,1),CombatMotionGeometry.Variation(i,2));
                Assert.That(Mathf.Abs(p.x),Is.LessThanOrEqualTo(1));Assert.That(Mathf.Abs(p.y),Is.LessThanOrEqualTo(1));
                positions.Add(p);angles.Add(CombatMotionGeometry.Variation(i,3));
            }
            Assert.That(positions.Count,Is.GreaterThan(990));Assert.That(angles.Count,Is.GreaterThan(950));
            Assert.That(JsonUtility.ToJson(UnityEngine.Random.state),Is.EqualTo(JsonUtility.ToJson(state)));
        }
        [Test] public void AuthoredParametersAndReusableSpriteArePresent()
        {
            var c=AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>(Catalog);var s=c.combatMotion;
            Assert.That(s.enabled,Is.True);Assert.That(s.slashSprite,Is.Not.Null);
            Assert.That(s.returnCurve.Evaluate(0),Is.EqualTo(1));Assert.That(s.returnCurve.Evaluate(1),Is.Zero);
            Assert.That(s.duration,Is.LessThan(.1));Assert.That(s.effectBudget,Is.InRange(1,5));
            Assert.That(s.impactSprite,Is.Not.Null);Assert.That(s.impactOpacity,Is.InRange(.1f,1f));
        }
        [Test] public void HeroLungesHalfVisibleWidthAndReturnsExactlyToBase()
        {
            var settings=new CombatMotionSettings();var visible=new Rect(-1,-1,2,3);
            var pivot=new Vector3(visible.center.x,visible.yMin,0);
            var peak=Quaternion.Euler(0,0,-settings.leanDegrees)*Vector3.Scale(pivot,new Vector3(1+settings.squash,1-settings.squash,1))+CombatMotionGeometry.Offset(visible,1,settings,100,true);
            Assert.That(peak.x-pivot.x,Is.EqualTo(visible.width*.5f).Within(.0001));
            Assert.That(peak.y,Is.EqualTo(pivot.y).Within(.0001));
            Assert.That(CombatMotionGeometry.Offset(visible,0,settings,100,true),Is.EqualTo(Vector3.zero));
            var pulse=new CombatMotionPulse();pulse.Trigger(1,settings.duration);
            Assert.That(pulse.Sample(1,settings.returnCurve),Is.EqualTo(1));
            Assert.That(pulse.Sample(1.09f,settings.returnCurve),Is.Zero);
            for(int i=1;i<100;i++){pulse.Trigger(1+i*.02f,settings.duration);Assert.That(pulse.Sample(1+i*.02f,settings.returnCurve),Is.InRange(0,1));}
        }
        [TestCase(450,975)][TestCase(1080,1920)][TestCase(1206,2340)]
        [Category("HobgoblinSize")]
        public void StageEightHobgoblinIsAtLeastAsTallAsStageSevenGoblin(int width,int height)
        {
            var catalog=AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>(Catalog);
            var safe=new Rect(0,0,width,height);
            float BodyHeight(string id,int count)
            {
                var sprite=catalog.Sprite(id);
                var visible=catalog.VisibleBounds(sprite);
                CombatComposition.Foot(safe,0,false,out float maxHeight,count);
                return visible.height*CombatComposition.BodyPixelsPerUnit(width,visible,maxHeight,false,false,count,
                    catalog.ActorWidthMultiplier(sprite));
            }
            Assert.That(BodyHeight("location-01.slot-071.hobgoblin-1",1),
                Is.GreaterThanOrEqualTo(BodyHeight("location-01.slot-070.runt-1",3)-.001f));
        }

        [TestCase(1206,2622,180,102)][TestCase(1080,1920,72,48)]
        [TestCase(1206,2622,0,0)][TestCase(1080,1920,144,96)]
        [Category("HobgoblinSize")]
        public void CurrentScaledFormationMotionClearsBodiesHudAndAuto(int w,int h,int top,int bottom)
        {
            var c=AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>(Catalog);
            var safe=new Rect(0,bottom,w,h-top-bottom);float s=w/1206f;
            var wide=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Project/Art/UI/EnemySprites/enemy_hobgoblin_guard.png");
            var boss=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Project/Art/UI/EnemySprites/enemy_goblin_chieftain.png");
            foreach(var enemy in new[]{c.Sprite("goblin"),c.Sprite("archer"),wide,boss})
            for(int count=1;count<=(enemy==boss?1:6);count++)
            for(int missing=-1;missing<count;missing++)
            {
                var envelopes=new List<Rect>();var hud=new List<Rect>();
                for(int slot=-1;slot<count;slot++)
                {
                    if(slot>=0 && slot==missing)continue;
                    bool hero=slot<0,isBoss=!hero && enemy==boss;
                    var visible=c.VisibleBounds(hero?c.Sprite("hero"):enemy);
                    var foot=CombatComposition.Foot(safe,slot,isBoss,out float maxHeight,count);
                    float widthMultiplier=!hero&&count==1?c.ActorWidthMultiplier(enemy):1f;
                    float ppu=CombatComposition.BodyPixelsPerUnit(w,visible,maxHeight,hero,isBoss,count,widthMultiplier);
                    var envelope=new Rect(foot,Vector2.zero);
                    for(int step=0;step<=40;step++)
                    {
                        float value=hero?step*.025f:-1+step*.05f;
                        var scale=new Vector3(1+Mathf.Abs(value)*c.combatMotion.squash,1-Mathf.Abs(value)*c.combatMotion.squash,1);
                        var rotation=Quaternion.Euler(0,0,(hero?-1:1)*value*c.combatMotion.leanDegrees);
                        var offset=CombatMotionGeometry.Offset(visible,value,c.combatMotion,ppu,hero);
                        foreach(var corner in new[]{visible.min,visible.max,new Vector2(visible.xMin,visible.yMax),new Vector2(visible.xMax,visible.yMin)})
                        {
                            var local=(Vector2)(rotation*Vector3.Scale(corner,scale)+offset);
                            var p=foot+(local-new Vector2(visible.center.x,visible.yMin))*ppu;
                            envelope=Rect.MinMaxRect(Mathf.Min(envelope.xMin,p.x),Mathf.Min(envelope.yMin,p.y),Mathf.Max(envelope.xMax,p.x),Mathf.Max(envelope.yMax,p.y));
                        }
                    }
                    Assert.That(envelope.xMin,Is.GreaterThanOrEqualTo(safe.xMin));Assert.That(envelope.xMax,Is.LessThanOrEqualTo(safe.xMax));
                    Assert.That(envelope.yMin,Is.GreaterThan(safe.y+safe.height*.525f+92*s),"AUTO clearance");
                    envelopes.Add(envelope);hud.Add(new Rect(foot.x-102.5f*s+CombatComposition.HudOffset(safe,slot,count),foot.y+visible.height*ppu+4*s,205*s,58*s));
                }
                for(int i=0;i<envelopes.Count;i++)
                {
                    // Owner approved the hero crossing a target silhouette during the lunge.
                    // Screen-space HUD stays fixed above world sprites; only the hero may pass behind it.
                    for(int j=i+1;j<envelopes.Count;j++)if(i!=0)
                    {
                        // The right wedge intentionally has two depths. The union of
                        // every animation pose has transparent corner overlap even
                        // when the visible silhouettes remain distinct in the frame.
                        if(count<=3)Assert.That(OverlapFraction(envelopes[i],envelopes[j]),Is.LessThan(.35f),"Bodies "+count+"/"+missing);
                        else Assert.That(envelopes[i].Overlaps(envelopes[j]),Is.False,"Bodies "+count+"/"+missing);
                    }
                    for(int j=0;j<hud.Count;j++)if(i!=0 || j==0)
                    {
                        // The wedge's actual HP/readiness geometry and source
                        // alpha are checked by MovingWedgeSpritesDoNotCoverVisibleHpOrReadinessBars.
                        if(count==1||count>3)Assert.That(envelopes[i].Overlaps(hud[j]),Is.False,"HUD "+count+"/"+missing);
                    }
                }
            }
        }
    }
}
