using System;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
namespace IBM.Tests.EditMode
{
    public sealed class CE09BossTests
    {
        private CE09Fixture f;
        private static ContentId Id(string s)=>CE09Fixture.Id(s);
        private static GameNumber N(long n)=>CE09Fixture.N(n);
        [SetUp] public void Setup()=>f=new CE09Fixture();
        [TearDown] public void Cleanup()=>f.Dispose();
        private byte[] Encode(GameState s)=>new UnityJsonSaveCodec().Encode(s,f.Catalog);
        private GameState Reload(GameState s){var b=Encode(s);var loaded=new UnityJsonSaveCodec().Decode(b,f.Catalog,f.Versions);Assert.That(Encode(loaded),Is.EqualTo(b));return loaded;}
        private GameState Fortified(params string[] powers)
        {
            var s=f.BossReady(f.State(10,powers));CE06Fixture.Primary(s,PrimaryStatKind.Vitality,10000000);s=f.Prepare(s);s.Combat.PendingEvents.RemoveAll(e=>e.Kind==ScheduledEventKind.Attack);return f.With(s,f.Advance(s,new SimTime(6000000)));
        }
        [Test] public void TwelveRealDirectHitsBreakFortifyAfterPreBreakDamageThenSixSecondExposure()
        {
            var s=Fortified();var cycle=f.Cycle;Assert.That(s.Combat.Boss.PhaseId,Is.EqualTo(Id("location-02.boss.fortify")));var baseBlock=f.Stats(s).Resolve(s.Combat.Actors[1],s.Combat).Block;Assert.That(cycle.EffectiveBlock(s.Combat,s.Combat.Actors[1],baseBlock),Is.EqualTo(baseBlock.Multiply(N(3))));
            for(int hit=1;hit<=12;hit++)
            {
                s=f.Seed(s,1,r=>r.Attacks[0].Result.Hit);var random=Pcg32.Restore(s.Random.Combat.State,s.Random.Combat.Increment);random.NextUnitDouble();var expected=CombatMath.ApplyBlock(CombatMath.RollDamage(f.Stats(s).Resolve(s.Combat.Actors[0],s.Combat),random),baseBlock.Multiply(N(3)),f.Balance);
                var r=f.Advance(s,s.Combat.Time,1);Assert.That(r.Attacks.Single().Result.Damage.ResolvedDamage,Is.EqualTo(expected));s=Reload(f.With(s,r));
                Assert.That(s.Combat.Boss.Counter,Is.EqualTo(hit==12?0:hit));Assert.That(s.Combat.Boss.PhaseId,Is.EqualTo(Id(hit==12?"location-02.boss.exposed":"location-02.boss.fortify")));
            }
            Assert.That(cycle.EffectiveBlock(s.Combat,s.Combat.Actors[1],baseBlock),Is.EqualTo(baseBlock.Multiply(GameNumber.Parse("25","-2"))));
            s=f.Seed(s,1,r=>r.Attacks[0].Result.Hit);var rng=Pcg32.Restore(s.Random.Combat.State,s.Random.Combat.Increment);rng.NextUnitDouble();var exposed=CombatMath.ApplyBlock(CombatMath.RollDamage(f.Stats(s).Resolve(s.Combat.Actors[0],s.Combat),rng),baseBlock.Multiply(GameNumber.Parse("25","-2")),f.Balance);var next=f.Advance(s,s.Combat.Time,1);Assert.That(next.Attacks[0].Result.Damage.ResolvedDamage,Is.EqualTo(exposed));s=f.With(s,next);
            s.Combat.PendingEvents.RemoveAll(e=>e.Kind==ScheduledEventKind.Attack);s=f.With(s,f.Advance(s,new SimTime(12000000)));Assert.That(s.Combat.Boss.PhaseId,Is.EqualTo(Id("location-02.boss.normal")));Assert.That(cycle.EffectiveBlock(s.Combat,s.Combat.Actors[1],baseBlock),Is.EqualTo(baseBlock));
            s=f.With(s,f.Advance(s,new SimTime(18000000)));Assert.That(s.Combat.Boss.PhaseId,Is.EqualTo(Id("location-02.boss.fortify")));Assert.That(s.Combat.Boss.Counter,Is.Zero);Reload(s);
        }
        [Test] public void MissDoesNotBreakSegment()
        {
            var s=Fortified();s=f.Seed(s,1,r=>!r.Attacks[0].Result.Hit);var r=f.Advance(s,s.Combat.Time,1);Assert.That(r.Combat.Boss.Counter,Is.Zero);Assert.That(r.Combat.Boss.PhaseId,Is.EqualTo(s.Combat.Boss.PhaseId));
        }
        [Test] public void ReflectionAndEnemySelfHitDoNotBreakButDirectCounterDoes()
        {
            var s=Fortified("P007");s=f.Seed(s,2,r=>r.Attacks[0].Result.Hit);var r=f.Advance(s,s.Combat.Time,1);Assert.That(r.Reactions.Count,Is.EqualTo(1));Assert.That(r.Combat.Boss.Counter,Is.Zero);
            s=Fortified("P010");s=f.Seed(s,2,x=>x.Attacks[0].Result.Hit&&x.Attacks[0].TargetId==2);r=f.Advance(s,s.Combat.Time,1);Assert.That(r.Combat.Boss.Counter,Is.Zero);
            s=Fortified("P006");s=f.Seed(s,2,x=>x.Attacks.Count==2&&x.Attacks[0].Result.Hit&&x.Attacks[1].Result.Hit);r=f.Advance(s,s.Combat.Time,1);Assert.That(r.Combat.Boss.Counter,Is.EqualTo(1));
        }
        [Test] public void DownedPausesBossClockAndRegenAcrossSaveWithoutRestart()
        {
            var s=f.Prepare(f.BossReady());s.Combat.Actors[0].Hp=GameNumber.Parse("1","-9");s.Combat.Actors[0].RegenAnchorHp=s.Combat.Actors[0].Hp;s=f.Seed(s,2,r=>r.HeroWasDowned);s=f.With(s,f.Advance(s,s.Combat.Time,1));var bossHp=s.Combat.Actors[1].Hp;
            Assert.That(s.Combat.PausedEvents.Any(e=>e.Kind==ScheduledEventKind.BossTransition),Is.True);var loaded=Reload(s);var a=f.With(loaded,f.Advance(loaded,new SimTime(1000000)));var b=f.With(s,f.Advance(s,new SimTime(1000000)));
            Assert.That(Encode(a),Is.EqualTo(Encode(b)));Assert.That(a.Combat.Actors[1].Hp,Is.EqualTo(bossHp));Assert.That(a.Combat.Boss.PhaseId,Is.EqualTo(Id("location-02.boss.normal")));Assert.That(a.Combat.Boss.Counter,Is.Zero);Assert.That(a.Combat.Actors[0].Life,Is.EqualTo(ActorLifeState.Downed));
        }
        [Test] public void BossRewardIsOncePerRunAndCompressionUnlockIsPermanentWithoutFreeLevel()
        {
            var s=f.Cleared(f.Prepare(f.BossReady()));var session=new GameSession(s,f.Catalog);var before=session.CaptureAtSafePoint();Assert.That(ResetRules.Accessible(before.Account,ResetRules.Find("compression")),Is.False);
            var clear=session.ResolveEncounterClear(f.Rewards);Assert.That(clear.Applied,Is.True);Assert.That(clear.ExpGranted,Is.EqualTo(N(19600)));Assert.That(clear.ItemsGranted.Count,Is.EqualTo(1));var item=clear.ItemsGranted.Single();Assert.That(item.Procedural,Is.True);Assert.That(item.ItemLevel,Is.EqualTo(140));Assert.That(item.Rarity,Is.GreaterThanOrEqualTo(ItemRarity.Rare));
            var after=Reload(session.CaptureAtSafePoint());Assert.That(CollectionRules.Counter(after.Account,"C003"),Is.EqualTo(CollectionRules.Counter(before.Account,"C003")));Assert.That(CollectionRules.Counter(after.Account,"C004"),Is.EqualTo(1));Assert.That(after.Account.ResetPoints,Is.EqualTo(before.Account.ResetPoints));Assert.That(after.Account.DefeatedBosses.Contains(Id("location-02.boss")),Is.True);Assert.That(ResetRules.Accessible(after.Account,ResetRules.Find("compression")),Is.True);Assert.That(ResetRules.Level(after.Account,"compression"),Is.Zero);
            session=new GameSession(after,f.Catalog);var bytes=Encode(after);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.False);Assert.That(Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
            var preparation=session.ReadResetPreparation(f.Balance);var command=new ConfirmResetCommand("reset",after.Revision,after.Run.RunId,preparation.ContextId,Array.Empty<ContentId>(),"ce09-next",909,new DateTime(2026,11,2,0,0,0,DateTimeKind.Utc));Assert.That(session.Execute(command,purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));after=Reload(session.CaptureAtSafePoint());
            Assert.That(after.Run.CompletedStages.Contains(Id("location-02.boss")),Is.False);Assert.That(after.Account.DefeatedBosses.Contains(Id("location-02.boss")),Is.True);Assert.That(ResetRules.Accessible(after.Account,ResetRules.Find("compression")),Is.True);Assert.That(ResetRules.Level(after.Account,"compression"),Is.Zero);Assert.That(after.Run.Inventory,Is.Empty);
            session=new GameSession(after,f.Catalog);Assert.That(session.Execute(new SelectStageCommand("skip",after.Revision,Id("location-02.boss"))).Status,Is.EqualTo(CommandStatus.Rejected));
            // Explicit next-run clear fixture with prerequisite clears supplied, not a campaign simulation.
            foreach(var stageId in f.Catalog.Locations[Id("location-01")].StageIds){if(after.Run.CompletedStages.Add(stageId))after.Run.CompletedStageOrder.Add(stageId);var stage=f.Catalog.Stages[stageId];if(!stage.IsBossStage){after.Run.StageRequiredClears[stageId]=10;after.Run.StageEncounterRequirements[stageId]=10;}}
            after=f.Cleared(f.Prepare(f.BossReady(after)));session=new GameSession(after,f.Catalog);var second=session.ResolveEncounterClear(f.Rewards);Assert.That(second.Applied,Is.True);Assert.That(second.ItemsGranted.Count,Is.EqualTo(1));Assert.That(second.ItemsGranted[0].InstanceId,Is.GreaterThan(item.InstanceId));Assert.That(CollectionRules.Counter(session.CaptureAtSafePoint().Account,"C003"),Is.Zero);Reload(session.CaptureAtSafePoint());
        }
    }
}
