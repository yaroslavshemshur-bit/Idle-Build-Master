using System;
using System.IO;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class ThreeEnemyFormationTests
    {
        public static string Publish()
        {
            var asset=UnityEditor.AssetDatabase.LoadAssetAtPath<IBM.Authoring.GameContentAsset>(CE12PublicationTests.AssetPath);
            IBM.Authoring.ThreeEnemyCatalog.Apply(asset);
            var balance=UnityEditor.AssetDatabase.LoadAssetAtPath<IBM.Authoring.BalanceTuningAsset>(CE12PublicationTests.BalancePath).Compile();
            var catalog=asset.Compile(new System.Collections.Generic.HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),balance);
            UnityEditor.EditorUtility.SetDirty(asset);UnityEditor.AssetDatabase.SaveAssets();
            File.WriteAllText(Path.Combine(Evidence,"after-catalog.json"),JsonUtility.ToJson(asset));
            return catalog.MechanicalHash;
        }
        public static string Evidence => Path.Combine(CE05Fixture.Repository,"Docs/ThreeEnemyFormation");
        public static string CaptureBaseline()
        {
            var f=new CE12Fixture();
            Directory.CreateDirectory(Path.Combine(Evidence,"old-saves"));
            File.WriteAllText(Path.Combine(Evidence,"before-catalog.json"),JsonUtility.ToJson(f.Asset));
            foreach(string kind in new[]{"clean","boss","four","five","six","partial-four","partial-five","partial-six","completed"})
            {
                var state=f.State();
                if(kind=="boss") state=f.BossReady(1);
                else if(kind!="clean")
                {
                    int count=kind.Contains("four")?4:kind.Contains("five")?5:6;
                    var e=f.Catalog.Encounters.Values.First(x=>x.EnemyIds.Count==count);
                    var stage=f.Catalog.Stages.Values.First(x=>x.EncounterIds.Contains(e.Id));
                    int location=int.Parse(stage.LocationId.Value.Substring(9));
                    state=f.State(location);
                    CE12Fixture.Set(state.Run,"SelectedStageId",stage.Id);
                    state.Run.StageRequiredClears[stage.Id]=stage.EncounterIds.ToList().IndexOf(e.Id);
                    state.Run.StageEncounterRequirements[stage.Id]=stage.BaseRequiredEncounters;
                }
                if(kind!="clean")
                {
                    f.Strong(state); f.Prepare(state);
                    if(kind.StartsWith("partial-",StringComparison.Ordinal))
                    {
                        var session=f.Binding.CreateSession(state);
                        for(int i=0;i<20&&!state.Combat.Actors.Any(x=>!x.IsHero&&x.Life==ActorLifeState.Dead);i++)
                        {f.Loop(session).Advance(SimDuration.FromSeconds(.1));state=session.CaptureAtSafePoint();}
                        Assert.That(state.Combat.Active,Is.True);
                        Assert.That(state.Combat.Actors.Any(x=>!x.IsHero&&x.Life==ActorLifeState.Dead),Is.True);
                    }
                    if(kind=="completed")f.Cleared(state);
                }
                var bytes=f.Encode(state);f.Binding.Codec.Decode(bytes,f.Catalog,f.Versions);
                File.WriteAllBytes(Path.Combine(Evidence,"old-saves",kind+".bin"),bytes);
            }
            return f.Catalog.MechanicalHash;
        }

        [TestCase(436,944,0,0)][TestCase(436,720,24,20)][TestCase(320,568,0,0)]
        public void WedgeUsesApprovedFractionsAndClearsAuto(int width,int height,int top,int bottom)
        {
            var safe=new Rect(0,bottom,width,height-top-bottom);
            var hero=CombatComposition.Foot(safe,-1,false,out _,3);
            var front=CombatComposition.Foot(safe,0,false,out _,3);
            var upper=CombatComposition.Foot(safe,1,false,out _,3);
            var lower=CombatComposition.Foot(safe,2,false,out _,3);
            Assert.That(hero.x,Is.EqualTo(.17f*width).Within(.01));
            Assert.That(front.x,Is.EqualTo(.63f*width).Within(.01));
            Assert.That(upper.x,Is.EqualTo(.81f*width).Within(.01));Assert.That(lower.x,Is.EqualTo(upper.x));
            Assert.That(front.y,Is.EqualTo(hero.y));Assert.That(upper.y-hero.y,Is.EqualTo(hero.y-lower.y).Within(.01));
            Assert.That(lower.y,Is.GreaterThan(safe.y+.525f*safe.height+92*width/1206f));
            float barRight=upper.x+CombatComposition.HudOffset(safe,1,3)+205*width/1206f/2;
            Assert.That(barRight,Is.LessThan(safe.x+.86f*width));
            for(int count=1;count<=3;count++)for(int slot=0;slot<count;slot++)
                Assert.That(CombatComposition.Foot(safe,slot,false,out _,count),Is.EqualTo(CombatComposition.Foot(safe,slot,false,out _,3)));
        }
        [Test] public void NewCatalogHas404EncountersAndOnlyOneToThreeEnemies()
        {var f=new CE12Fixture();Assert.That(f.Catalog.Encounters.Count,Is.EqualTo(404));Assert.That(f.Catalog.Encounters.Values.All(x=>x.EnemyIds.Count>=1&&x.EnemyIds.Count<=3),Is.True);}
        [Test] public void FourthEnemyFailsAuthoringPublication()
        {
            var f=new CE12Fixture();var copy=UnityEngine.Object.Instantiate(f.Asset);
            try{copy.encounters[0].enemyIds=Enumerable.Repeat(copy.encounters[0].enemyIds[0],4).ToArray();
                Assert.That(()=>copy.Compile(new System.Collections.Generic.HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),f.Balance),Throws.Exception.With.Message.Contains(copy.encounters[0].id).And.Message.Contains("3"));}
            finally{UnityEngine.Object.DestroyImmediate(copy);}
        }
        [TestCase("clean")][TestCase("boss")][TestCase("four")][TestCase("five")][TestCase("six")]
        [TestCase("partial-four")][TestCase("partial-five")][TestCase("partial-six")][TestCase("completed")]
        public void ApprovedOldSaveRetainsEveryFieldAndCanReload(string kind)
        {
            var f=new CE12Fixture();var bytes=File.ReadAllBytes(Path.Combine(Evidence,"old-saves",kind+".bin"));
            var loaded=f.Binding.Codec.Decode(bytes,f.Catalog,f.Versions);
            Assert.That(loaded.RequiresVerifiedMigration,Is.True);
            var old=JsonUtility.FromJson<Envelope>(System.Text.Encoding.UTF8.GetString(bytes));
            var payload=JsonUtility.FromJson<Envelope>(System.Text.Encoding.UTF8.GetString(f.Encode(loaded))).payloadJson;
            Assert.That(payload,Is.EqualTo(old.payloadJson.Replace("479aac5ddf105c13e6d096eec0736d22adea2a70dd0c4aaf40fe414efbbf3f23",f.Catalog.MechanicalHash)));
            f.Reload(loaded);f.Reload(loaded);
            string profile=Path.Combine(Path.GetTempPath(),"IBM-three-save-"+Guid.NewGuid().ToString("N"));
            var store=new FileSaveStore(profile);store.Commit(bytes);store.Commit(f.Encode(loaded));
            var disk=f.Binding.Codec.Decode(store.ReadCandidatesNewestFirst()[0],f.Catalog,f.Versions);
            Assert.That(f.Encode(disk),Is.EqualTo(f.Encode(loaded)));
            Assert.That(File.ReadAllBytes(Path.Combine(Evidence,"old-saves",kind+".bin")),Is.EqualTo(bytes));
            if(loaded.Combat.Active)
            {
                var session=f.Binding.CreateSession(loaded);var encounter=loaded.Combat.EncounterId;
                for(int i=0;i<200&&session.CaptureAtSafePoint().Combat.EncounterId==encounter;i++)
                {f.Loop(session).Advance(SimDuration.FromSeconds(.1));f.Reload(session.CaptureAtSafePoint());}
                var next=session.CaptureAtSafePoint();
                Assert.That(next.Combat.EncounterId!=encounter||!next.Combat.Active,Is.True,"Old battle must complete");
                if(next.Combat.EncounterId!=encounter)Assert.That(next.Combat.Actors.Count(x=>!x.IsHero),Is.LessThanOrEqualTo(3));
            }
        }
        [Serializable] sealed class Envelope{public string payloadJson;}
        [Test] public void CompletedOldBattlePaysExactlyOnceAcrossReload()
        {
            var f=new CE12Fixture();var bytes=File.ReadAllBytes(Path.Combine(Evidence,"old-saves","completed.bin"));
            var state=f.Binding.Codec.Decode(bytes,f.Catalog,f.Versions);var session=f.Binding.CreateSession(state);
            var first=session.ResolveEncounterClear(f.Rewards);Assert.That(first.Applied,Is.True);
            var paid=f.Reload(session.CaptureAtSafePoint());var again=f.Binding.CreateSession(paid);
            var second=again.ResolveEncounterClear(f.Rewards);Assert.That(second.Applied,Is.False);
            Assert.That(f.Encode(again.CaptureAtSafePoint()),Is.EqualTo(f.Encode(paid)));
        }
    }
}
