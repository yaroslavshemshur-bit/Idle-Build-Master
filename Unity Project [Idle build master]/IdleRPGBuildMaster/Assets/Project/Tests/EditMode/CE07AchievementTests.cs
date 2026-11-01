using System;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
namespace IBM.Tests.EditMode
{
    public sealed class CE07AchievementTests
    {
        private CE07Fixture f;
        private static ContentId Id(string s)=>CE07Fixture.Id(s);
        private static GameNumber N(long n)=>CE07Fixture.N(n);
        [SetUp] public void Setup()=>f=new CE07Fixture();
        [TearDown] public void Cleanup()=>f.Dispose();
        private byte[] Encode(GameState s)=>new UnityJsonSaveCodec().Encode(s,f.Catalog);
        private GameState Reload(GameState s){var bytes=Encode(s);var loaded=new UnityJsonSaveCodec().Decode(bytes,f.Catalog,f.Versions);Assert.That(Encode(loaded),Is.EqualTo(bytes));return loaded;}
        [TestCase("P020",-1)][TestCase("P020",0)][TestCase("P020",1)]
        [TestCase("P021",-1)][TestCase("P021",0)][TestCase("P021",1)]
        [TestCase("P022",-1)][TestCase("P022",0)][TestCase("P022",1)]
        [TestCase("P023",-1)][TestCase("P023",0)][TestCase("P023",1)]
        [TestCase("P024",-1)][TestCase("P024",0)][TestCase("P024",1)]
        [TestCase("P025",-1)][TestCase("P025",0)][TestCase("P025",1)]
        public void ExactThresholdBoundaryUnlocksOnceWithoutOwnershipOrExperience(string id,int delta)
        {
            var s=f.State();f.Boundary(s,id,delta);Assert.That(Math.Sign(f.Metric(s,id).CompareTo(N(CE07Fixture.Threshold(id)))),Is.EqualTo(Math.Sign(delta)));
            var before=Encode(s);var eligible=f.Achievements.NewlyEligible(s);Assert.That(eligible.Contains(Id(id)),Is.EqualTo(delta>=0));Assert.That(Encode(s),Is.EqualTo(before));
            var session=new GameSession(s,f.Catalog);session.ObserveStatAchievements(f.Achievements);var state=Reload(session.CaptureAtSafePoint());
            Assert.That(state.Account.UnlockedPowers.Contains(Id(id)),Is.EqualTo(delta>=0));Assert.That(state.Run.OwnedPowers,Is.Empty);Assert.That(state.Run.Exp,Is.EqualTo(s.Run.Exp));
            Assert.That(state.Random.Combat.State,Is.EqualTo(s.Random.Combat.State));Assert.That(state.Random.Offers.State,Is.EqualTo(s.Random.Offers.State));
            var bytes=Encode(state);Assert.That(session.ObserveStatAchievements(f.Achievements).NewlyUnlocked,Is.Empty);Assert.That(Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
        }
        [TestCase("P020",CombatStat.Vitality)][TestCase("P021",CombatStat.Vitality)][TestCase("P022",CombatStat.RegenPerSecond)][TestCase("P023",CombatStat.Dexterity)][TestCase("P024",CombatStat.Evasion)]
        public void TemporaryPeakCommitsBeforeExpiryAndNeverReplaysAfterReload(string id,CombatStat metric)
        {
            f.Dispose();f=new CE07Fixture(metric);var s=f.State(f.Probe);f.Boundary(s,id,-1);if(id=="P023"||id=="P024")CE07Fixture.Primary(s,PrimaryStatKind.Vitality,10000);s=f.BattleFrom(s);s=f.Seeded(s,2);
            var session=new GameSession(s,f.Catalog);var r=f.Advance(session,s.Combat.Time,1);
            Assert.That(r.Combat.Effects.Count,Is.EqualTo(1));s=Reload(session.CaptureAtSafePoint());Assert.That(f.Metric(s,id).CompareTo(N(CE07Fixture.Threshold(id))),Is.GreaterThan(0));Assert.That(s.Account.UnlockedPowers.Contains(Id(id)),Is.True);
            f.Schedule(s.Combat,new SimTime(100000000));session=new GameSession(s,f.Catalog);f.Advance(session,new SimTime(1000000));s=Reload(session.CaptureAtSafePoint());
            Assert.That(s.Combat.Effects,Is.Empty);Assert.That(f.Metric(s,id).CompareTo(N(CE07Fixture.Threshold(id))),Is.LessThan(0));Assert.That(s.Account.UnlockedPowers.Contains(Id(id)),Is.True);
            var before=Encode(s);Assert.That(session.ObserveStatAchievements(f.Achievements).NewlyUnlocked,Is.Empty);Assert.That(Encode(session.CaptureAtSafePoint()),Is.EqualTo(before));Assert.That(s.Run.OwnedPowers.Contains(Id(id)),Is.False);
        }
        [TestCase("P020","P004",100)][TestCase("P021","P004",1000)][TestCase("P022","P023",10000)][TestCase("P023","P003",100000)][TestCase("P024","P002",10000)]
        public void ResolvedPassiveSourcesCountWhileRawPrimaryDoesNot(string target,string owned,long raw)
        {
            var s=target=="P022"?f.State(owned,"P004"):f.State(owned);var kind=target=="P023"?PrimaryStatKind.Dexterity:target=="P024"?PrimaryStatKind.Agility:PrimaryStatKind.Vitality;CE07Fixture.Primary(s,kind,raw);
            Assert.That(raw,Is.LessThan(CE07Fixture.Threshold(target)));Assert.That(f.Achievements.NewlyEligible(s),Does.Contain(Id(target)));
        }
        [TestCase("P020")][TestCase("P021")][TestCase("P022")][TestCase("P023")][TestCase("P024")][TestCase("P025")]
        public void UnlockSaveResetIsPermanentAndDoesNotGrantOrReplay(string id)
        {
            var s=f.State();f.Boundary(s,id);CE07Fixture.Set(s.Account,"ResetUnlocked",true);CE07Fixture.Set(s.Run,"HighestResetDepth",100);
            var session=new GameSession(s,f.Catalog);session.ObserveStatAchievements(f.Achievements);s=Reload(session.CaptureAtSafePoint());session=new GameSession(s,f.Catalog);
            var context=session.ReadResetPreparation(f.Balance);var cmd=new ConfirmResetCommand("ce07-reset",s.Revision,s.Run.RunId,context.ContextId,Array.Empty<ContentId>(),"ce07-next",707,new DateTime(2026,11,1,0,0,0,DateTimeKind.Utc));
            Assert.That(session.Execute(cmd,purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));Assert.That(session.Execute(cmd,purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            var after=Reload(session.CaptureAtSafePoint());Assert.That(after.Account.UnlockedPowers.Contains(Id(id)),Is.True);Assert.That(after.Run.OwnedPowers,Is.Empty);Assert.That(after.Account.CumulativeDamageTaken,Is.EqualTo(s.Account.CumulativeDamageTaken));
            var bytes=Encode(after);Assert.That(session.ObserveStatAchievements(f.Achievements).NewlyUnlocked,Is.Empty);Assert.That(Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
        }
        [TestCase("P020")][TestCase("P021")][TestCase("P022")][TestCase("P023")][TestCase("P024")][TestCase("P025")]
        public void ExistingOfferRemainsByteStableAcrossUnlockAndLoad(string id)
        {
            var s=f.State();var credit=Id("location-01.normal-choice");s.Run.TriggeredMilestones.Add(credit);s.Run.PendingPowerChoiceMilestones.Add(credit);
            var session=new GameSession(s,f.Catalog);var offers=new WeightedPowerOfferPolicy(f.Catalog,f.Balance);session.GenerateNextPowerOffer(offers);s=session.CaptureAtSafePoint();
            var offer=s.Run.PendingPowerOffer.ToArray();var random=s.Random.Offers.State;f.Boundary(s,id);session=new GameSession(s,f.Catalog);session.ObserveStatAchievements(f.Achievements);
            s=Reload(session.CaptureAtSafePoint());Assert.That(s.Run.PendingPowerOffer,Is.EqualTo(offer));Assert.That(s.Run.ActivePowerOfferMilestoneId,Is.EqualTo(credit));Assert.That(s.Random.Offers.State,Is.EqualTo(random));Assert.That(s.Run.OwnedPowers,Is.Empty);
            session=new GameSession(s,f.Catalog);var before=Encode(s);session.GenerateNextPowerOffer(offers);session.ObserveStatAchievements(f.Achievements);Assert.That(Encode(session.CaptureAtSafePoint()),Is.EqualTo(before));
        }
        [Test] public void DamageTakenCommitsResolvedIncomingDamageWithSchedulerAndNeverReplaysOnLoad()
        {
            var s=f.Battle();CE07Fixture.Set(s.Account,"CumulativeDamageTaken",N(9999));s.Combat.Actors[0].Hp=GameNumber.Parse("1","-9");s.Combat.Actors[0].RegenAnchorHp=s.Combat.Actors[0].Hp;s=f.Seeded(s,3);
            var session=new GameSession(s,f.Catalog);var r=f.Advance(session,s.Combat.Time,1);var damage=r.Attacks.Single().Result.Damage;
            Assert.That(damage.ResolvedDamage.CompareTo(damage.ActualHpLost),Is.GreaterThan(0));var expected=N(9999).Add(damage.ResolvedDamage);
            var after=Reload(session.CaptureAtSafePoint());Assert.That(after.Account.CumulativeDamageTaken,Is.EqualTo(expected));Assert.That(after.Account.UnlockedPowers.Contains(Id("P025")),Is.True);Assert.That(after.Run.OwnedPowers,Is.Empty);
            session=new GameSession(after,f.Catalog);f.Advance(session,after.Combat.Time,1);session.ObserveStatAchievements(f.Achievements);after=Reload(session.CaptureAtSafePoint());Assert.That(after.Account.CumulativeDamageTaken,Is.EqualTo(expected));
        }
        [Test] public void PartialDamageAccumulationSurvivesLoadAndAddsOnlyNewConnectedIncomingActions()
        {
            var s=f.Battle();CE07Fixture.Primary(s,PrimaryStatKind.Vitality,10000);s=f.BattleFrom(s);s=f.Seeded(s,2);var session=new GameSession(s,f.Catalog);var r=f.Advance(session,s.Combat.Time,1);var first=r.Attacks.Single().Result.Damage.ResolvedDamage;
            s=Reload(session.CaptureAtSafePoint());Assert.That(s.Account.CumulativeDamageTaken,Is.EqualTo(first));Assert.That(s.Account.UnlockedPowers.Contains(Id("P025")),Is.False);
            s=f.Seeded(s,3);session=new GameSession(s,f.Catalog);r=f.Advance(session,s.Combat.Time,1);s=Reload(session.CaptureAtSafePoint());Assert.That(s.Account.CumulativeDamageTaken,Is.EqualTo(first.Add(r.Attacks.Single().Result.Damage.ResolvedDamage)));
            s=f.Seeded(s,1);session=new GameSession(s,f.Catalog);var before=s.Account.CumulativeDamageTaken;f.Advance(session,s.Combat.Time,1);Assert.That(session.CaptureAtSafePoint().Account.CumulativeDamageTaken,Is.EqualTo(before));
        }
        [Test] public void RedirectedSelfHitsAndMissesDoNotCreditDamageTaken()
        {
            var s=f.Battle("P024");s=f.Seeded(s,3,r=>r.Attacks[0].TargetId==3);var session=new GameSession(s,f.Catalog);f.Advance(session,s.Combat.Time,1);Assert.That(session.CaptureAtSafePoint().Account.CumulativeDamageTaken,Is.EqualTo(GameNumber.Zero));
            s=f.Battle();f.Schedule(s.Combat,s.Combat.Time,3);
            for(ulong seed=1;seed<=8192;seed++){var c=f.Randomize(s,SessionRandomState.Create(seed));var r=f.Advance(c,c.Combat.Time,1);if(r.Attacks[0].Result.Hit)continue;session=new GameSession(c,f.Catalog);f.Advance(session,c.Combat.Time,1);Assert.That(session.CaptureAtSafePoint().Account.CumulativeDamageTaken,Is.EqualTo(GameNumber.Zero));return;}Assert.Fail("No bounded miss seed");
        }
        [TestCase("missing")][TestCase("negative")]
        public void Schema7RejectsInvalidCumulativeDamage(string fault)
        {
            var dto=GameSnapshotDto.FromState(f.State(),f.Catalog.MechanicalHash);dto.cumulativeDamageTaken=fault=="missing"?null:new NumberDto{coefficient="-1",exponent="0"};Assert.Throws<InvalidOperationException>(()=>dto.ToState(f.Catalog,f.Versions));
        }
        [TestCase("P020","stat")][TestCase("P023","threshold")][TestCase("P025","metric")]
        public void GateParametersChangeHashAndRejectUnapprovedValues(string id,string field)
        {
            var fragments=f.Fragments;var key="power.achievement."+field+"."+id;
            var balance=f.Balance;
            // Rebuild all original parameters through the real authored tuning plus staged fragments.
            var original=fragments.Single(x=>x.contentId==id).balanceParameters.Single(x=>x.id==key);
            var parameters=new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<ContentId,BalanceValue>>();
            using(var prior=new CE06Fixture())parameters.AddRange(prior.Parameters);
            foreach(var p in fragments.SelectMany(x=>x.balanceParameters))parameters.Add(new System.Collections.Generic.KeyValuePair<ContentId,BalanceValue>(Id(p.id),
                new BalanceValue(CE05Fixture.EnumValue<BalanceValueKind>(p.kind),GameNumber.Parse(p.coefficient,p.exponent).Add(p.id==key?GameNumber.One:GameNumber.Zero))));
            var changed=new BalanceCatalog(balance.Revision,parameters);var catalog=f.Asset.Compile(new System.Collections.Generic.HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),changed);
            Assert.That(catalog.MechanicalHash,Is.Not.EqualTo(f.Catalog.MechanicalHash));Assert.Throws<InvalidOperationException>(()=>new StatAchievementUnlockPolicy(catalog,changed,true));
        }
        [Test] public void ResetWithExistingOfferRejectsWithoutRerollAfterUnlockAndReload()
        {
            var s=f.State();CE07Fixture.Set(s.Account,"ResetUnlocked",true);CE07Fixture.Set(s.Run,"HighestResetDepth",100);f.Boundary(s,"P025");
            var credit=Id("location-01.normal-choice");s.Run.TriggeredMilestones.Add(credit);s.Run.PendingPowerChoiceMilestones.Add(credit);var session=new GameSession(s,f.Catalog);
            session.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(f.Catalog,f.Balance));session.ObserveStatAchievements(f.Achievements);s=Reload(session.CaptureAtSafePoint());session=new GameSession(s,f.Catalog);
            var before=Encode(s);var context=session.ReadResetPreparation(f.Balance);var cmd=new ConfirmResetCommand("ce07-blocked",s.Revision,s.Run.RunId,context.ContextId,Array.Empty<ContentId>(),"no-reset",709,new DateTime(2026,11,1,0,0,0,DateTimeKind.Utc));
            var result=session.Execute(cmd,purchaseBalance:f.Balance);Assert.That(result.Status,Is.EqualTo(CommandStatus.Rejected));Assert.That(result.Reason,Is.EqualTo("PendingPowerChoice"));Assert.That(Encode(session.CaptureAtSafePoint()),Is.EqualTo(before));
        }
        [Test] public void WriterRejectsNegativeAggregateRatherThanPublishingIt()
        {
            var s=f.State();CE07Fixture.Set(s.Account,"CumulativeDamageTaken",N(-1));Assert.Throws<InvalidOperationException>(()=>Encode(s));
        }
        [Test] public void UnlockThenRealCarryRestoresOwnershipOnlyWhenChosen()
        {
            var s=f.State("P025");CE07Fixture.Set(s.Account,"ResetUnlocked",true);CE07Fixture.Set(s.Run,"HighestResetDepth",100);s.Account.ResetUpgrades[Id("powers")]=1;
            var session=new GameSession(s,f.Catalog);var context=session.ReadResetPreparation(f.Balance);
            var cmd=new ConfirmResetCommand("ce07-carry",s.Revision,s.Run.RunId,context.ContextId,new[]{Id("P025")},"ce07-carried",708,new DateTime(2026,11,1,0,0,0,DateTimeKind.Utc));
            Assert.That(session.Execute(cmd,purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));Assert.That(Reload(session.CaptureAtSafePoint()).Run.OwnedPowers,Does.Contain(Id("P025")));
        }
    }
}
