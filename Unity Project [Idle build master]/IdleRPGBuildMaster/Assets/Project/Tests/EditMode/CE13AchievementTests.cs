using System;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    public sealed class CE13AchievementTests
    {
        CE12Fixture f;
        static ContentId Id(string s)=>CE12Fixture.Id(s);
        [SetUp] public void Setup()=>f=new CE12Fixture();
        void Boundary(GameState s,string id,int delta)
        {
            long threshold=id=="P015"||id=="P019"||id=="P021"||id=="P025"?10000:id=="P022"||id=="P024"?100000:id=="P023"?1000000:1000;
            switch(id){
                case "P014":CE06Fixture.Primary(s,PrimaryStatKind.Strength,threshold+delta);break;
                case "P015":case "P016":CE06Fixture.Primary(s,PrimaryStatKind.Agility,threshold+delta);break;
                case "P017":CE06Fixture.Primary(s,PrimaryStatKind.Dexterity,900+delta);break;
                case "P018":case "P019":CE06Fixture.Primary(s,PrimaryStatKind.Strength,5);CE06Fixture.Primary(s,PrimaryStatKind.Vitality,2*threshold-1+delta);break;
                case "P020":case "P021":CE06Fixture.Primary(s,PrimaryStatKind.Vitality,threshold+delta);break;
                case "P022":CE06Fixture.Primary(s,PrimaryStatKind.Vitality,999990+10*delta);break;
                case "P023":CE06Fixture.Primary(s,PrimaryStatKind.Dexterity,threshold+delta);break;
                case "P024":CE06Fixture.Primary(s,PrimaryStatKind.Agility,99900+delta);break;
                case "P025":CE12Fixture.Set(s.Account,"CumulativeDamageTaken",CE12Fixture.N(threshold+delta));break;
            }
        }
        [TestCaseSource(nameof(Boundaries))]
        public void ProductionCommittedCommandObservesAllTwelveBoundaries(string id,int delta)
        {
            var s=f.State();Boundary(s,id,delta);var session=f.Binding.CreateSession(s);
            Assert.That(session.CaptureAtSafePoint().Account.UnlockedPowers.Contains(Id(id)),Is.False,"Construction/load does not award");
            var command=new SetAutoPushCommand("boundary",s.Revision,false);
            Assert.That(session.Execute(command).Status,Is.EqualTo(CommandStatus.Applied));
            var loaded=f.Reload(session.CaptureAtSafePoint());
            Assert.That(loaded.Account.UnlockedPowers.Contains(Id(id)),Is.EqualTo(delta>=0));
            Assert.That(loaded.Run.OwnedPowers,Is.Empty);Assert.That(loaded.Run.Exp,Is.EqualTo(s.Run.Exp));
            var bytes=f.Encode(loaded);Assert.That(session.Execute(command).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            Assert.That(f.Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
        }
        static System.Collections.IEnumerable Boundaries(){for(int i=14;i<=25;i++)foreach(int d in new[]{-1,0,1})yield return new TestCaseData("P"+i.ToString("000"),d);}

        [TestCase(29,false,false)][TestCase(30,false,false)][TestCase(29,true,false)][TestCase(30,true,true)]
        public void WolfThunderRequiresBothTheDiscoveredStageAndStrength(int strength,bool discovered,bool expected)
        {
            var state=f.State();
            var startingStage=f.Catalog.StartingStageId;
            if(!discovered)state.Account.DiscoveredStages.Remove(startingStage);
            CE06Fixture.Primary(state,PrimaryStatKind.Strength,strength);
            var eligible=new StatAchievementUnlockPolicy(f.Catalog,f.Balance,true).NewlyEligible(state);
            Assert.That(eligible.Contains(Id("P026")),Is.EqualTo(expected));
        }

        void Schedule(GameState s)
        {
            s.Combat.PendingEvents.Clear();
            var scheduler=new SimulationScheduler(s.Combat.Time,s.Combat.NextScheduleSequence);
            foreach(var a in s.Combat.Actors){a.AttackClockRevision++;a.NextAttackAt=new SimTime(20000000);}
            var enemy=s.Combat.Actors.First(a=>!a.IsHero);enemy.NextAttackAt=s.Combat.Time;
            scheduler.Schedule(enemy.NextAttackAt,0,ScheduledEventKind.Attack,new InstanceId(enemy.InstanceId),enemy.AttackClockRevision,enemy.DefinitionId);
            var hero=s.Combat.Actors.Single(a=>a.IsHero);hero.NextAttackAt=new SimTime(1);
            scheduler.Schedule(hero.NextAttackAt,0,ScheduledEventKind.Attack,new InstanceId(hero.InstanceId),hero.AttackClockRevision,hero.DefinitionId);
            s.Combat.PendingEvents.AddRange(scheduler.CapturePending());CE12Fixture.Set(s.Combat,"NextScheduleSequence",scheduler.NextSequence);
        }
        GameState PeakState()
        {
            var s=f.State(1,"P013");CE06Fixture.Primary(s,PrimaryStatKind.Strength,999);CE06Fixture.Primary(s,PrimaryStatKind.Vitality,1000000);
            var credit=Id("location-01.normal-choice");s.Run.TriggeredMilestones.Add(credit);s.Run.PendingPowerChoiceMilestones.Add(credit);
            var offer=f.Binding.CreateSession(s);offer.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(f.Catalog,f.Balance));s=f.Prepare(offer.CaptureAtSafePoint());Schedule(s);
            // Deterministic hit using actual production stats and policies; no altered effects/catalog.
            for(ulong seed=1;seed<=100;seed++){
                var candidate=new GameState(s.Account,s.Run,s.Combat,s.Versions,SessionRandomState.Create(seed),s.Offline);
                var session=f.Binding.CreateSession(candidate);var r=f.Loop(session).Advance(SimDuration.FromSeconds(0));
                if(!r.Attacks.Any(a=>a.Result.Hit))continue;
                var whole=f.Binding.CreateSession(candidate);var all=f.Loop(whole).Advance(SimDuration.FromSeconds(5));
                if(!all.Combat.Active && all.Combat.Effects.Count==0)return candidate;
            }
            throw new InvalidOperationException("No connected-hit seed");
        }
        [Test] public void ProductionLongBatchAndSplitRetainAppliedThenExpiredPeakAndExistingOffer()
        {
            var s=PeakState();var longSession=f.Binding.CreateSession(s);var split=f.Binding.CreateSession(s);
            var original=s.Run.PendingPowerOffer.ToArray();var offerRng=s.Random.Offers.State;
            f.Loop(longSession).Advance(SimDuration.FromSeconds(5));
            f.Loop(split).Advance(SimDuration.FromSeconds(0));
            Assert.That(split.CaptureAtSafePoint().Combat.Effects.Any(e=>e.DefinitionId==Id("P013.str")),Is.True);
            Assert.That(split.CaptureAtSafePoint().Account.UnlockedPowers.Contains(Id("P014")),Is.True);
            split=f.Binding.CreateSession(f.Reload(split.CaptureAtSafePoint()));f.Loop(split).Advance(SimDuration.FromSeconds(5));
            foreach(var session in new[]{longSession,split}){
                var after=f.Reload(session.CaptureAtSafePoint());
                Assert.That(after.Combat.Effects,Is.Empty);Assert.That(after.Account.UnlockedPowers.Contains(Id("P014")),Is.True);
                Assert.That(f.Hero.ResolvePrimary(after.Run,after.Combat,PrimaryStatKind.Strength,after.Account),Is.EqualTo(CE12Fixture.N(999)));
                Assert.That(after.Run.PendingPowerOffer,Is.EqualTo(original));Assert.That(after.Random.Offers.State,Is.EqualTo(offerRng));
                var bytes=f.Encode(after);session.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(f.Catalog,f.Balance));Assert.That(f.Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
            }
            var a=longSession.CaptureAtSafePoint();var b=split.CaptureAtSafePoint();
            Assert.That(a.Account.UnlockedPowers,Is.EquivalentTo(b.Account.UnlockedPowers));Assert.That(a.Account.CumulativeDamageTaken,Is.EqualTo(b.Account.CumulativeDamageTaken));
            Assert.That(a.Random.Combat.State,Is.EqualTo(b.Random.Combat.State));Assert.That(a.Combat.PendingEvents,Is.EqualTo(b.Combat.PendingEvents));
        }

        [Test] public void DamageCheckpointPublishesOnlyAfterVerifiedWriteAndCanRetryTheSameAttack()
        {
            var initial = PeakState();
            var session = f.Binding.CreateSession(initial);
            var reference = f.Binding.CreateSession(initial);
            var before = f.Encode(session.CaptureAtSafePoint());
            f.Loop(reference).Advance(SimDuration.FromSeconds(0));
            var expected = f.Encode(reference.CaptureAtSafePoint());
            f.Loop(session).AdvanceForPresentation(SimDuration.FromSeconds(0), out var checkpoint);
            Assert.That(checkpoint, Is.Not.Null);
            string directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ibm-damage-" + Guid.NewGuid().ToString("N"));
            bool fail = false;
            var store = new IBM.Infrastructure.FileSaveStore(directory, (stage, path) =>
            {
                if (fail && stage == IBM.Infrastructure.SaveWriteStage.BeforePublish)
                    throw new System.IO.IOException("Injected interruption before publication");
            });
            try
            {
                var saves = f.Binding.CreateSaves(store);
                saves.Save(session);
                fail = true;
                Assert.Throws<System.IO.IOException>(() => System.Threading.Tasks.Task.Run(() => checkpoint.Persist(saves)).GetAwaiter().GetResult());
                Assert.Throws<InvalidOperationException>(() => checkpoint.Publish());
                CollectionAssert.AreEqual(before, f.Encode(f.Binding.CreateSaves(store).RestoreOrThrow()));
                fail = false;
                System.Threading.Tasks.Task.Run(() => checkpoint.Persist(saves)).GetAwaiter().GetResult();
                CollectionAssert.AreEqual(before, f.Encode(session.CaptureAtSafePoint()));
                checkpoint.Publish();
                CollectionAssert.AreEqual(expected, f.Encode(session.CaptureAtSafePoint()));
                CollectionAssert.AreEqual(expected, f.Encode(f.Binding.CreateSaves(store).RestoreOrThrow()));
            }
            finally
            {
                if (System.IO.Directory.Exists(directory))
                {
                    foreach (var path in System.IO.Directory.GetFiles(directory)) System.IO.File.Delete(path);
                    System.IO.Directory.Delete(directory);
                }
            }
        }

        [Test] public void IncomingDamageCommitsOnceAndFailureRollsBackWholeBatch()
        {
            var s=PeakState();var prior=GameNumber.Parse("9999999999","-6");CE12Fixture.Set(s.Account,"CumulativeDamageTaken",prior);
            s.Combat.Actors.Single(a=>a.IsHero).Hp=GameNumber.Parse("1","-9");s.Combat.Actors.Single(a=>a.IsHero).RegenAnchorHp=GameNumber.Parse("1","-9");
            var session=f.Binding.CreateSession(s);var r=f.Loop(session).Advance(SimDuration.FromSeconds(0));var damage=r.Attacks.Single().Result.Damage;
            Assert.That(damage.ResolvedDamage.CompareTo(damage.ActualHpLost),Is.GreaterThan(0));var after=f.Reload(session.CaptureAtSafePoint());
            Assert.That(after.Account.CumulativeDamageTaken,Is.EqualTo(prior.Add(damage.ResolvedDamage)));
            Assert.That(after.Account.UnlockedPowers.Contains(Id("P025")),Is.True);
            session=f.Binding.CreateSession(after);f.Loop(session).Advance(SimDuration.FromSeconds(0));Assert.That(session.CaptureAtSafePoint().Account.CumulativeDamageTaken,Is.EqualTo(after.Account.CumulativeDamageTaken));
            // Fault after the first successful action; neither damage nor unlock/RNG/scheduler escapes.
            s=PeakState();var scheduler=SimulationScheduler.Restore(s.Combat.Time,s.Combat.NextScheduleSequence,s.Combat.PendingEvents);
            scheduler.Schedule(new SimTime(0),10,ScheduledEventKind.PeriodicTick,new InstanceId(1),0,default);
            s.Combat.PendingEvents.Clear();s.Combat.PendingEvents.AddRange(scheduler.CapturePending());CE12Fixture.Set(s.Combat,"NextScheduleSequence",scheduler.NextSequence);
            session=f.Binding.CreateSession(s);var before=f.Encode(session.CaptureAtSafePoint());
            Assert.Throws<NotSupportedException>(()=>f.Loop(session).Advance(SimDuration.FromSeconds(1)));
            Assert.That(f.Encode(session.CaptureAtSafePoint()),Is.EqualTo(before));
        }

        [TestCase("miss")][TestCase("self-redirect")][TestCase("multiple")]
        public void ProductionDamageUsesOnlyConnectedIncomingResolvedDamageAndSurvivesReset(string scenario)
        {
            var s=f.State(1,scenario=="self-redirect"?new[]{"P010"}:Array.Empty<string>());
            CE06Fixture.Primary(s,PrimaryStatKind.Vitality,1000000);s=f.Prepare(s);Schedule(s);
            s.Combat.PendingEvents.RemoveAll(e=>e.Owner.Value==1);
            GameState selected=null;CombatTimelineResult result=null;GameSession session=null;
            for(ulong seed=1;seed<=8192;seed++){
                var candidate=new GameState(s.Account,s.Run,s.Combat,s.Versions,SessionRandomState.Create(seed),s.Offline);
                var trial=f.Binding.CreateSession(candidate);var r=f.Loop(trial).Advance(SimDuration.FromSeconds(scenario=="multiple"?3:0));
                bool match=scenario=="miss"?r.Attacks.Any(a=>!a.Result.Hit):scenario=="self-redirect"?r.Attacks.Any(a=>a.TargetId==a.AttackerId):r.Attacks.Count(a=>a.TargetId==1&&a.Result.Hit)>=2;
                if(match){selected=candidate;session=trial;result=r;break;}
            }
            Assert.That(selected,Is.Not.Null,"bounded real combat seed");var expected=GameNumber.Zero;
            foreach(var attack in result.Attacks)if(attack.TargetId==1&&attack.Result.Hit)expected=expected.Add(attack.Result.Damage.ResolvedDamage);
            var after=f.Reload(session.CaptureAtSafePoint());Assert.That(after.Account.CumulativeDamageTaken,Is.EqualTo(expected));
            if(scenario!="multiple")Assert.That(expected,Is.EqualTo(GameNumber.Zero));
            else{
                var split=f.Binding.CreateSession(selected);f.Loop(split).Advance(SimDuration.FromSeconds(1));split=f.Binding.CreateSession(f.Reload(split.CaptureAtSafePoint()));f.Loop(split).Advance(SimDuration.FromSeconds(2));
                Assert.That(split.CaptureAtSafePoint().Account.CumulativeDamageTaken,Is.EqualTo(expected));Assert.That(split.CaptureAtSafePoint().Random.Combat.State,Is.EqualTo(after.Random.Combat.State));
            }
            CE12Fixture.Set(after.Account,"ResetUnlocked",true);CE12Fixture.Set(after.Run,"HighestResetDepth",50);session=f.Binding.CreateSession(after);
            var reset=f.Reset(session);Assert.That(session.Execute(reset,purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));Assert.That(session.Execute(reset,purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            after=f.Reload(session.CaptureAtSafePoint());Assert.That(after.Account.CumulativeDamageTaken,Is.EqualTo(expected));
        }

        [Test] public void FailedOfferDoesNotPublishUnlockAndNextOfferUsesCommittedPurchase()
        {
            var s=f.State();CE06Fixture.Primary(s,PrimaryStatKind.Strength,1000);var credit=Id("location-01.normal-choice");
            s.Run.TriggeredMilestones.Add(credit);s.Run.PendingPowerChoiceMilestones.Add(credit);var session=f.Binding.CreateSession(s);var before=f.Encode(s);
            Assert.Throws<InvalidOperationException>(()=>session.GenerateNextPowerOffer());Assert.That(f.Encode(session.CaptureAtSafePoint()),Is.EqualTo(before));
            var recorder=new RecordingOffer();session.GenerateNextPowerOffer(recorder);s=f.Reload(session.CaptureAtSafePoint());
            Assert.That(recorder.Eligible,Does.Contain(Id("P014")));Assert.That(s.Account.UnlockedPowers.Contains(Id("P014")),Is.True);Assert.That(s.Run.OwnedPowers,Is.Empty);
            s=f.State();CE06Fixture.Primary(s,PrimaryStatKind.Strength,999);CE12Fixture.Set(s.Run,"Exp",CE12Fixture.N(100000000));session=f.Binding.CreateSession(s);
            var buy=new BuyStatUpgradeCommand("cross",s.Revision,PrimaryStatKind.Strength,1);
            Assert.That(session.Execute(buy,purchaseBalance:f.Balance,primaryStatTransition:f.Transition).Status,Is.EqualTo(CommandStatus.Applied));s=f.Reload(session.CaptureAtSafePoint());Assert.That(s.Account.UnlockedPowers.Contains(Id("P014")),Is.True);
        }
        sealed class RecordingOffer:IPowerOfferPolicy
        {
            public System.Collections.Generic.IReadOnlyList<ContentId> Eligible;
            public System.Collections.Generic.IReadOnlyList<ContentId> CreateOffer(ProgressMilestone milestone,System.Collections.Generic.IReadOnlyList<ContentId> eligible,IRandomStream rng)
            {Eligible=eligible;return new[]{Id("P014")};}
        }

        [Test] public void PeakUnlockSurvivesRealResetWithoutOwnershipOrReroll()
        {
            var session=f.Binding.CreateSession(PeakState());f.Loop(session).Advance(SimDuration.FromSeconds(5));
            var s=session.CaptureAtSafePoint();var option=s.Run.PendingPowerOffer.First(x=>x!=Id("P014"));
            Assert.That(session.Execute(new ChoosePowerCommand("resolve-old",s.Revision,option),equipmentTransition:f.Transition,purchaseBalance:f.Balance,primaryStatTransition:f.Transition).Status,Is.EqualTo(CommandStatus.Applied));
            s=session.CaptureAtSafePoint();CE12Fixture.Set(s.Account,"ResetUnlocked",true);CE12Fixture.Set(s.Run,"HighestResetDepth",50);session=f.Binding.CreateSession(s);
            Assert.That(session.Execute(f.Reset(session),purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));s=f.Reload(session.CaptureAtSafePoint());Assert.That(s.Account.UnlockedPowers.Contains(Id("P014")),Is.True);Assert.That(s.Run.OwnedPowers.Contains(Id("P014")),Is.False);Assert.That(s.Combat.Effects,Is.Empty);
        }
    }
}
