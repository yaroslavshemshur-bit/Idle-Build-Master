using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class CE05PowerTests
    {
        private CE05Fixture f;
        private EncounterClearResult lastClear;
        private static ContentId Id(string id) => CE05Fixture.Id(id);
        private static GameNumber N(long n) => GameNumber.FromInt64(n);
        [SetUp] public void Setup() => f=new CE05Fixture();
        [TearDown] public void Cleanup() => f.Dispose();
        private byte[] Encode(GameState state) => new UnityJsonSaveCodec().Encode(state,f.Catalog);
        private GameState Reload(GameState state)
        {
            var bytes=Encode(state);var loaded=new UnityJsonSaveCodec().Decode(bytes,f.Catalog,f.Versions);
            Assert.That(Encode(loaded),Is.EqualTo(bytes));return loaded;
        }
        private GameState Randomize(GameState state,SessionRandomState random) =>
            new GameState(state.Account,state.Run,state.Combat,state.Versions,random,state.Offline);
        private sealed class Rolls : IRandomStream
        {
            private readonly Queue<double> values;
            public int Count;
            public Rolls(params double[] values) {this.values=new Queue<double>(values);}
            public double NextUnitDouble() {Count++;return values.Dequeue();}
            public uint NextUInt32() => throw new InvalidOperationException("Unexpected damage draw");
            public uint NextBounded(uint bound) => throw new InvalidOperationException("Unexpected bounded draw");
        }
        [TestCase("P011",80,14)][TestCase("P012",90,28)][TestCase("P013",100,43)]
        public void DeliveredFragmentCompilesWithExactWorldMilestoneAndFullRuEn(string power,int depth,int point)
        {
            var fragment=f.Fragments.Single(x=>x.contentId==power);
            var compiled=f.Catalog.Effects[Id(fragment.power.effectIds.Single())];
            Assert.That(fragment.sourceContract,Is.EqualTo("Docs/Content/Powers.md"));
            Assert.That(fragment.section,Is.EqualTo(power));Assert.That(fragment.power.id,Is.EqualTo(power));
            Assert.That(fragment.unlock.depth,Is.EqualTo(depth));Assert.That(fragment.unlock.milestone.point,Is.EqualTo(point));
            Assert.That(fragment.unlock.grantsOwnership,Is.False);Assert.That(fragment.unlock.mutatesExistingOffer,Is.False);
            var world=f.WorldData.location.milestones.Single(m=>m.rewardId==power);
            Assert.That(JsonUtility.ToJson(fragment.unlock.milestone),Is.EqualTo(JsonUtility.ToJson(world)));
            var milestone=f.Catalog.Locations[Id("location-02")].Milestones.Single(m=>m.RewardId==Id(power));
            Assert.That(milestone.Point,Is.EqualTo(point));Assert.That(milestone.Kind,Is.EqualTo(ProgressMilestoneKind.UnlockPower));
            Assert.That(compiled.Duration.Microseconds,Is.EqualTo(power=="P013"?5000000:0));
            EffectCapabilities.Validate(compiled);
            Assert.That(fragment.localization.ru.name,Is.Not.Empty);Assert.That(fragment.localization.en.name,Is.Not.Empty);
            Assert.That(fragment.localization.ru.description.Length,Is.GreaterThan(50));Assert.That(fragment.localization.en.description.Length,Is.GreaterThan(50));
            Assert.That(f.Balance.Require(Id("power.offer.weight."+power),BalanceValueKind.Number).Number,Is.EqualTo(GameNumber.One));
        }
        [Test] public void CompilerRejectsWrongNewTupleRatherThanSilentlySkippingIt()
        {
            f.Asset.effects.Single(e=>e.id=="P011.bypass").recipient=EffectRecipient.Hero;
            Assert.Throws<NotSupportedException>(()=>f.Compile());
        }
        [TestCase(.499999,30)][TestCase(.5,100)]
        public void P011UsesIndependentHalfChanceAndIgnoresSeventyPercentOfBlock(double roll,int remaining)
        {
            var state=f.Battle("P011");var random=new Rolls(roll);
            var result=new CatalogAttackModifierPolicy(f.Catalog,state.Run).ModifyBlock(state.Combat.Actors[0],state.Combat.Actors[1],N(100),random);
            Assert.That(result,Is.EqualTo(N(remaining)));Assert.That(random.Count,Is.EqualTo(1));
        }
        [Test] public void P011ComposesWithP005AndP007ByIdWithoutExtraGuaranteedDraw()
        {
            var state=f.Battle("P011","P007","P005");var random=new Rolls(.2,.4);
            var result=new CatalogAttackModifierPolicy(f.Catalog,state.Run).ModifyBlock(state.Combat.Actors[0],state.Combat.Actors[1],N(100),random);
            Assert.That(result,Is.EqualTo(N(12)));Assert.That(random.Count,Is.EqualTo(2));
        }
        [Test] public void P011RealTimelineUsesReducedRecipientBlockAndSameRngDrawOrder()
        {
            var state=f.Battle("P011");state=Randomize(state,f.Seed(state,1,true,.5));
            f.Schedule(state.Combat,state.Combat.Time,1);
            var random=Pcg32.Restore(state.Random.Combat.State,state.Random.Combat.Increment);
            Assert.That(random.NextUnitDouble(),Is.LessThan(.5));random.NextUnitDouble();
            var stats=f.Stats(state.Run,state.Account);
            var damage=CombatMath.RollDamage(stats.Resolve(state.Combat.Actors[0],state.Combat),random);
            var expected=CombatMath.ApplyBlock(damage,stats.Resolve(state.Combat.Actors[1],state.Combat).Block.Multiply(GameNumber.Parse("3","-1")),f.Balance);
            var result=f.Advance(state,state.Combat.Time,1);
            Assert.That(result.Attacks.Single().Result.Damage.ResolvedDamage,Is.EqualTo(expected));
            Assert.That(result.Random.Combat.State,Is.EqualTo(random.State));
        }
        [TestCase(.299999,true)][TestCase(.3,false)]
        public void P012RedirectsOnlyIncomingSourceWithThirtyPercentChance(double roll,bool redirect)
        {
            var state=f.Battle("P012");var random=new Rolls(roll);var source=state.Combat.Actors[2];
            var target=new CatalogAttackModifierPolicy(f.Catalog,state.Run).ReplaceTarget(source,1,random);
            Assert.That(target,Is.EqualTo(redirect?source.InstanceId:1));Assert.That(random.Count,Is.EqualTo(1));
        }
        [TestCase(.05,1)][TestCase(.2,2)]
        public void P012FirstSuccessCompositionWithP010StopsLaterDraws(double first,int draws)
        {
            var state=f.Battle("P012","P010");var random=new Rolls(first,.2);
            Assert.That(new CatalogAttackModifierPolicy(f.Catalog,state.Run).ReplaceTarget(state.Combat.Actors[2],1,random),Is.EqualTo(3));
            Assert.That(random.Count,Is.EqualTo(draws));
        }
        [Test] public void P012RealSelfHitUsesIncomingActorAndDoesNotTriggerP013()
        {
            var state=f.Battle("P012","P013");state=Randomize(state,f.Seed(state,1,false,.3,2));
            f.Schedule(state.Combat,state.Combat.Time,3);
            var result=f.Advance(state,state.Combat.Time,1);
            Assert.That(result.Attacks.Single().AttackerId,Is.EqualTo(3));Assert.That(result.Attacks.Single().TargetId,Is.EqualTo(3));
            Assert.That(result.Attacks.Single().Result.Hit,Is.True);
            Assert.That(result.Combat.Actors[0].Hp,Is.EqualTo(state.Combat.Actors[0].Hp));
            Assert.That(result.Combat.Actors[1].Hp,Is.EqualTo(state.Combat.Actors[1].Hp));
            Assert.That(result.Combat.Effects,Is.Empty);Assert.That(result.HitTakenActions,Is.Empty);
            Assert.That(result.Random.Loot.State,Is.EqualTo(state.Random.Loot.State));
            var repeated=f.Advance(state,state.Combat.Time,1);
            Assert.That(Encode(f.WithCombat(state,result)),Is.EqualTo(Encode(f.WithCombat(state,repeated))));
        }
        [TestCase(false,false,1)][TestCase(true,false,1)][TestCase(true,true,10)]
        public void P012ExpRequiresOwnershipAndUsesSeparateCatalogRewardModifier(bool unlocked,bool owned,int factor)
        {
            var state=owned?f.State(10,"P012"):f.State();
            if(unlocked)state.Account.UnlockedPowers.Add(Id("P012"));
            var encounter=f.Catalog.Encounters[Id("location-02.encounter-001")];var random=new Rolls();
            var plan=new CatalogEncounterRewardPolicy(f.Catalog).Resolve(encounter,state,random);
            Assert.That(plan.ExpGranted,Is.EqualTo(encounter.ExpBudget.Multiply(N(factor))));Assert.That(random.Count,Is.Zero);
        }
        [Test] public void P013GroupHitsCreateThreeIndependentMultipliersAndNoProcDraws()
        {
            var state=f.Battle("P013");state=Randomize(state,f.Seed(state,3));
            f.Schedule(state.Combat,state.Combat.Time,2,3,4);
            var random=Pcg32.Restore(state.Random.Combat.State,state.Random.Combat.Increment);
            for(int i=0;i<3;i++){random.NextUnitDouble();random.NextUInt32();}
            var result=f.Advance(state,state.Combat.Time,3);
            Assert.That(result.Attacks.Count,Is.EqualTo(3));Assert.That(result.Attacks.All(a=>a.Result.Hit),Is.True);
            Assert.That(result.Combat.Effects.Count,Is.EqualTo(3));
            Assert.That(result.Combat.Effects.All(e=>e.DefinitionId==Id("P013.str")&&e.SourceActorId==1&&e.OwnerActorId==1&&e.Stacks==1),Is.True);
            Assert.That(result.Combat.Effects.Select(e=>e.InstanceId).Distinct().Count(),Is.EqualTo(3));
            var provider=new CatalogHeroStatSnapshotProvider(f.Catalog,f.Balance);
            Assert.That(provider.ResolvePrimary(state.Run,result.Combat,PrimaryStatKind.Strength),Is.EqualTo(provider.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Strength).Multiply(GameNumber.Parse("1331","-3"))));
            Assert.That(result.Random.Combat.State,Is.EqualTo(random.State));
            Reload(f.WithCombat(state,result));
        }
        [Test] public void P013MissDoesNotCreateTimedInstance()
        {
            var state=f.Battle("P013");var stats=f.Stats(state.Run,state.Account);
            var chance=CombatMath.HitChance(stats.Resolve(state.Combat.Actors[1],state.Combat),stats.Resolve(state.Combat.Actors[0],state.Combat),f.Balance);
            for(ulong seed=1;seed<=1024;seed++)
            {
                var rng=SessionRandomState.Create(seed);var r=Pcg32.Restore(rng.Combat.State,rng.Combat.Increment);
                if(r.NextUnitDouble()<chance)continue;
                state=Randomize(state,rng);f.Schedule(state.Combat,state.Combat.Time,2);
                var result=f.Advance(state,state.Combat.Time,1);
                Assert.That(result.Attacks.Single().Result.Hit,Is.False);Assert.That(result.Combat.Effects,Is.Empty);
                Assert.That(result.Random.Combat.State,Is.EqualTo(r.State));return;
            }
            Assert.Fail("No bounded miss seed");
        }
        [Test] public void P013StaggeredStacksExpireAtFiveAndSixSecondsAfterSaveWithoutReroll()
        {
            var state=f.Battle("P013");state=Randomize(state,f.Seed(state,2));
            f.Schedule(state.Combat,new SimTime(0),2);state=f.WithCombat(state,f.Advance(state,new SimTime(0),1));
            f.Schedule(state.Combat,new SimTime(1000000),3);state=f.WithCombat(state,f.Advance(state,new SimTime(1000000),1));
            Assert.That(state.Combat.Effects.Count,Is.EqualTo(2));
            Assert.That(state.Combat.Effects.Select(e=>e.ExpiresAt.Microseconds),Is.EqualTo(new long[]{5000000,6000000}));
            state.Combat.PendingEvents.RemoveAll(e=>e.Kind==ScheduledEventKind.Attack);
            var loaded=Reload(state);var rng=state.Random.Combat.State;
            var boundary=f.WithCombat(loaded,f.Advance(loaded,new SimTime(5000000)));
            Assert.That(boundary.Combat.Effects.Count,Is.EqualTo(1));Assert.That(boundary.Combat.Effects[0].ExpiresAt.Microseconds,Is.EqualTo(6000000));
            var done=f.WithCombat(boundary,f.Advance(boundary,new SimTime(6000000)));
            var uninterrupted=f.WithCombat(state,f.Advance(state,new SimTime(6000000)));
            Assert.That(done.Combat.Effects,Is.Empty);Assert.That(done.Random.Combat.State,Is.EqualTo(rng));
            Assert.That(Encode(done),Is.EqualTo(Encode(uninterrupted)));
        }

        // The fixture supplies completed combat inputs to the real clear command; it is not a campaign simulation.
        private int ClearNext(ref GameSession session)
        {
            var before=session.CaptureAtSafePoint();
            var prepared=new CatalogEncounterFactory(f.Catalog,f.Balance,0,3).Prepare(before);
            int progress=f.WorldData.profiles.Single(p=>p.encounterId==prepared.Combat.EncounterId.Value).progress;
            session.BeginEncounter(prepared.Combat,new EffectLifetimeController(f.Catalog,2));
            var cleared=session.CaptureAtSafePoint();
            foreach(var actor in cleared.Combat.Actors)if(!actor.IsHero){actor.Hp=GameNumber.Zero;actor.RegenAnchorHp=GameNumber.Zero;actor.Life=ActorLifeState.Dead;}
            CE05Fixture.Set(cleared.Combat,"Active",false);
            session=new GameSession(cleared,f.Catalog);
            lastClear=session.ResolveEncounterClear(new CatalogEncounterRewardPolicy(f.Catalog));
            Assert.That(lastClear.Applied,Is.True);
            return progress;
        }
        [TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)][TestCase(5)][TestCase(6)][TestCase(7)][TestCase(8)][TestCase(9)][TestCase(10)]
        public void EveryCompressionRequirementUnlocksAtSelectedSourceThresholdWithoutGrantingOwnership(int required)
        {
            var session=new GameSession(f.State(required),f.Catalog);var expectedExp=GameNumber.Zero;
            for(int stage=1;stage<=5;stage++)for(int clear=1;clear<=required;clear++)
            {
                var world=f.WorldData.stages.Single(s=>s.id=="location-02.stage-"+stage.ToString("00"));
                var slot=world.compressionCases.Single(c=>c.required==required).sourceSlots[clear-1];
                var expectedEncounter=Id(world.encounterIds[slot-1]);
                expectedExp=expectedExp.Add(f.Catalog.Encounters[expectedEncounter].ExpBudget);
                int progress=ClearNext(ref session);Assert.That(progress,Is.EqualTo((stage-1)*10+slot));
                var state=session.CaptureAtSafePoint();
                var profile=f.WorldData.profiles.Single(p=>p.encounterId==expectedEncounter.Value);
                Assert.That(state.Run.HighestResetDepth,Is.EqualTo((int)Math.Floor(profile.sourceDepth)),"Credited depth must be the actually fought source depth");
                foreach(var fragment in f.Fragments)
                    Assert.That(state.Account.UnlockedPowers.Contains(Id(fragment.contentId)),Is.EqualTo(progress>=fragment.unlock.milestone.point),fragment.contentId+" R="+required+" source P="+progress);
                Assert.That(state.Run.OwnedPowers,Is.Empty);Assert.That(state.Run.Exp,Is.EqualTo(expectedExp));
            }
            var loaded=Reload(session.CaptureAtSafePoint());
            Assert.That(loaded.Account.UnlockedPowers.IsSupersetOf(f.Fragments.Select(x=>Id(x.contentId))),Is.True);
            Assert.That(loaded.Run.OwnedPowers,Is.Empty);
        }
        [Test] public void ExistingGeneratedOfferSurvivesAllUnlocksCompressionAndReloadUnchanged()
        {
            var state=f.State(3);var credit=Id("location-01.normal-choice");
            state.Run.TriggeredMilestones.Add(credit);state.Run.PendingPowerChoiceMilestones.Add(credit);
            var session=new GameSession(state,f.Catalog);var policy=new WeightedPowerOfferPolicy(f.Catalog,f.Balance);
            session.GenerateNextPowerOffer(policy);state=session.CaptureAtSafePoint();
            var offer=state.Run.PendingPowerOffer.ToArray();var random=state.Random.Offers.State;
            for(int i=0;i<15;i++)
            {
                ClearNext(ref session);session.GenerateNextPowerOffer(policy);
                var loaded=Reload(session.CaptureAtSafePoint());
                Assert.That(loaded.Run.PendingPowerOffer,Is.EqualTo(offer));Assert.That(loaded.Run.ActivePowerOfferMilestoneId,Is.EqualTo(credit));
                Assert.That(loaded.Random.Offers.State,Is.EqualTo(random));Assert.That(loaded.Run.OwnedPowers,Is.Empty);
                session=new GameSession(loaded,f.Catalog);
            }
            state=session.CaptureAtSafePoint();Assert.That(state.Account.UnlockedPowers.IsSupersetOf(f.Fragments.Select(x=>Id(x.contentId))),Is.True);
            var choice=new ChoosePowerCommand("old-offer-choice",state.Revision,offer[0]);
            var transition=new CombatBuildTransition(new CatalogHeroStatSnapshotProvider(f.Catalog,f.Balance),new RelativeCombatClockAdjustment(f.Balance,0,1));
            Assert.That(session.Execute(choice,equipmentTransition:transition).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.Execute(choice).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            session.GenerateNextPowerOffer(policy);state=Reload(session.CaptureAtSafePoint());
            Assert.That(state.Run.ActivePowerOfferMilestoneId,Is.EqualTo(Id("location-02.choice-depth-101")));
            Assert.That(state.Run.PendingPowerOffer.Count,Is.EqualTo(3));
            Assert.That(state.Run.PendingPowerOffer.Any(p=>f.Fragments.Any(x=>Id(x.contentId)==p)),Is.True);
            Assert.That(state.Run.OwnedPowers,Is.EquivalentTo(new[]{offer[0]}));
        }
        [TestCase("P011")][TestCase("P012")][TestCase("P013")]
        public void FutureOfferCanGrantEachUnlockedPowerExactlyOnce(string id)
        {
            var state=f.State();state.Account.UnlockedPowers.Add(Id(id));
            state.Run.OwnedPowers.UnionWith(new[]{Id("P001"),Id("P002"),Id("P003")});
            var credit=Id("location-02.choice-depth-101");state.Run.TriggeredMilestones.Add(credit);state.Run.PendingPowerChoiceMilestones.Add(credit);
            var session=new GameSession(Reload(state),f.Catalog);session.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(f.Catalog,f.Balance));
            state=Reload(session.CaptureAtSafePoint());Assert.That(state.Run.PendingPowerOffer,Is.EqualTo(new[]{Id(id)}));
            Assert.That(state.Run.OwnedPowers.Contains(Id(id)),Is.False);
            var command=new ChoosePowerCommand("choose-new",state.Revision,Id(id));
            Assert.That(session.Execute(command).Status,Is.EqualTo(CommandStatus.Applied));Assert.That(session.Execute(command).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            Assert.That(Reload(session.CaptureAtSafePoint()).Run.OwnedPowers.Contains(Id(id)),Is.True);
        }
        [TestCase(false)][TestCase(true)]
        public void ConfirmResetKeepsUnlocksAndOnlyExplicitCarriedOwnershipAcrossReload(bool carry)
        {
            var state=f.State(10,"P011","P012","P013");
            CE05Fixture.Set(state.Account,"ResetUnlocked",true);state.Account.ResetUpgrades[Id("powers")]=3;
            CE05Fixture.Set(state.Run,"HighestResetDepth",100);
            var session=new GameSession(state,f.Catalog);var preparation=session.ReadResetPreparation(f.Balance);
            var selected=carry?f.Fragments.Select(x=>Id(x.contentId)).ToArray():Array.Empty<ContentId>();
            var command=new ConfirmResetCommand("ce05-reset",state.Revision,state.Run.RunId,preparation.ContextId,selected,"ce05-next",1005,new DateTime(2026,11,1,0,0,0,DateTimeKind.Utc));
            var result=session.Execute(command,purchaseBalance:f.Balance);
            Assert.That(result.Status,Is.EqualTo(CommandStatus.Applied),result.Reason);
            var loaded=Reload(session.CaptureAtSafePoint());
            Assert.That(loaded.Account.UnlockedPowers.IsSupersetOf(f.Fragments.Select(x=>Id(x.contentId))),Is.True);
            Assert.That(loaded.Run.OwnedPowers,Is.EquivalentTo(selected));Assert.That(loaded.Run.PendingPowerOffer,Is.Empty);
            Assert.That(loaded.Run.PendingPowerChoiceMilestones,Is.Empty);
            var rolls=new Rolls(.1);var hero=new ActorState{InstanceId=1,IsHero=true};var enemy=new ActorState{InstanceId=2};
            Assert.That(new CatalogAttackModifierPolicy(f.Catalog,loaded.Run).ModifyBlock(hero,enemy,N(100),rolls),Is.EqualTo(N(carry?30:100)));
            Assert.That(rolls.Count,Is.EqualTo(carry?1:0));
        }
        [TestCase("P011")][TestCase("P012")][TestCase("P013")]
        public void UnlockAloneActivatesNeitherAttackModifiersNorHitTakenActions(string power)
        {
            var state=f.Battle();state.Account.UnlockedPowers.Add(Id(power));
            var random=new Rolls();var attack=new CatalogAttackModifierPolicy(f.Catalog,state.Run);
            Assert.That(attack.ModifyBlock(state.Combat.Actors[0],state.Combat.Actors[1],N(100),random),Is.EqualTo(N(100)));
            Assert.That(attack.ReplaceTarget(state.Combat.Actors[2],1,random),Is.EqualTo(1));
            var damage=new DamageResolution(N(10),N(1),N(1),N(10),false);
            Assert.That(new CatalogHitTakenActionPolicy(f.Catalog,state.Run).Resolve(state.Combat.Actors[1],state.Combat.Actors[0],damage,random),Is.Empty);
            Assert.That(random.Count,Is.Zero);Assert.That(state.Run.OwnedPowers,Is.Empty);
        }
        [Test] public void CompressedUnlockPrecedesChoiceInSameClearAndNewOfferSeesP013()
        {
            var session=new GameSession(f.State(1,"P001","P002","P003"),f.Catalog);
            for(int i=0;i<5;i++)ClearNext(ref session);
            Assert.That(lastClear.Milestones.Select(m=>m.Id.Value),Is.EqualTo(new[]{"location-02.unlock-P013","location-02.choice-depth-101"}));
            session.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(f.Catalog,f.Balance));
            var state=Reload(session.CaptureAtSafePoint());
            Assert.That(state.Run.PendingPowerOffer,Is.EquivalentTo(new[]{Id("P011"),Id("P012"),Id("P013")}));
            Assert.That(state.Run.OwnedPowers,Is.EquivalentTo(new[]{Id("P001"),Id("P002"),Id("P003")}));
        }
        [Test] public void SavedCompressionSnapshotRemainsUntilStageEndAndNewLevelAppliesNextStage()
        {
            var session=new GameSession(f.State(3),f.Catalog);
            for(int i=0;i<4;i++)ClearNext(ref session);
            var state=session.CaptureAtSafePoint();var stage=Id("location-02.stage-02");
            Assert.That(state.Run.StageEncounterRequirements[stage],Is.EqualTo(3));
            state.Account.ResetUpgrades[Id("compression")]=9; // isolated post-purchase input, not a shop simulation
            session=new GameSession(Reload(state),f.Catalog);
            Assert.That(ClearNext(ref session),Is.EqualTo(17));Assert.That(ClearNext(ref session),Is.EqualTo(20));
            Assert.That(ClearNext(ref session),Is.EqualTo(30));
            state=Reload(session.CaptureAtSafePoint());
            Assert.That(state.Run.StageEncounterRequirements[stage],Is.EqualTo(3));
            Assert.That(state.Run.StageEncounterRequirements[Id("location-02.stage-03")],Is.EqualTo(1));
        }
        [Test] public void RepeatFarmAndDuplicateClearDoNotRepeatUnlocksOrPowerCredits()
        {
            var session=new GameSession(f.State(1),f.Catalog);
            for(int i=0;i<5;i++)ClearNext(ref session);
            var before=session.CaptureAtSafePoint();
            Assert.That(session.Execute(new SelectStageCommand("farm-stage",before.Revision,Id("location-02.stage-02"))).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(ClearNext(ref session),Is.EqualTo(20));Assert.That(lastClear.Milestones,Is.Empty);
            var after=Reload(session.CaptureAtSafePoint());
            Assert.That(after.Account.UnlockedPowers,Is.EquivalentTo(before.Account.UnlockedPowers));
            Assert.That(after.Run.TriggeredMilestones,Is.EquivalentTo(before.Run.TriggeredMilestones));
            Assert.That(after.Run.PendingPowerChoiceMilestones,Is.EqualTo(before.Run.PendingPowerChoiceMilestones));
            Assert.That(session.ResolveEncounterClear(new CatalogEncounterRewardPolicy(f.Catalog)).Applied,Is.False);
        }
        [Test] public void CompiledFixtureIsDeterministicAndRecordsRealMechanicalHash()
        {
            Assert.That(f.Compile().MechanicalHash,Is.EqualTo(f.Catalog.MechanicalHash));
            var evidence=Path.Combine(CE05Fixture.Repository,"Docs/ContentExpansion/Evidence/CE05");Directory.CreateDirectory(evidence);
            File.WriteAllText(Path.Combine(evidence,"compiled-fixture.json"),JsonUtility.ToJson(new CompiledEvidence {
                mechanicalHash=f.Catalog.MechanicalHash,balanceHash=f.Balance.MechanicalHash,locations=f.Catalog.Locations.Count,
                stages=f.Catalog.Stages.Count,encounters=f.Catalog.Encounters.Count,enemies=f.Catalog.Enemies.Count,powers=f.Catalog.Powers.Count,effects=f.Catalog.Effects.Count },true));
        }
        [Serializable] public sealed class CompiledEvidence {public string mechanicalHash,balanceHash;public int locations,stages,encounters,enemies,powers,effects;}
    }
}
