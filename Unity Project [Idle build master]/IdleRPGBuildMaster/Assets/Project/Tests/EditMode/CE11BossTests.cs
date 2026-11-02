using System;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
namespace IBM.Tests.EditMode
{
    public sealed class CE11BossTests
    {
        private CE11Fixture f;
        private static ContentId Id(string s)=>CE11Fixture.Id(s);
        private static GameNumber N(long n)=>CE11Fixture.N(n);
        [SetUp] public void Setup()=>f=new CE11Fixture();
        [TearDown] public void Cleanup()=>f.Dispose();
        private byte[] Encode(GameState s)=>new UnityJsonSaveCodec().Encode(s,f.Catalog);
        private GameState Reload(GameState s){var b=Encode(s);var loaded=new UnityJsonSaveCodec().Decode(b,f.Catalog,f.Versions);Assert.That(Encode(loaded),Is.EqualTo(b));return loaded;}
        private GameState Fortified(params string[] powers)
        {
            var s=f.BossReady(f.State(10,powers));CE06Fixture.Primary(s,PrimaryStatKind.Vitality,10000000);s=f.Prepare(s);s.Combat.PendingEvents.RemoveAll(e=>e.Kind==ScheduledEventKind.Attack);return f.With(s,f.Advance(s,new SimTime(6000000)));
        }
        [Test] public void TwentyRealDirectHitsBreakFortifyAfterPreBreakDamageThenEightSecondExposure()
        {
            var s=Fortified();var cycle=f.Cycle;Assert.That(s.Combat.Boss.PhaseId,Is.EqualTo(Id("location-04.boss.fortify")));var baseBlock=f.Stats(s).Resolve(s.Combat.Actors[1],s.Combat).Block;Assert.That(cycle.EffectiveBlock(s.Combat,s.Combat.Actors[1],baseBlock),Is.EqualTo(baseBlock.Multiply(N(4))));
            for(int hit=1;hit<=20;hit++)
            {
                s=f.Seed(s,1,r=>r.Attacks[0].Result.Hit);var random=Pcg32.Restore(s.Random.Combat.State,s.Random.Combat.Increment);random.NextUnitDouble();var expected=CombatMath.ApplyBlock(CombatMath.RollDamage(f.Stats(s).Resolve(s.Combat.Actors[0],s.Combat),random),baseBlock.Multiply(N(4)),f.Balance);
                var r=f.Advance(s,s.Combat.Time,1);Assert.That(r.Attacks.Single().Result.Damage.ResolvedDamage,Is.EqualTo(expected));s=Reload(f.With(s,r));
                Assert.That(s.Combat.Boss.Counter,Is.EqualTo(hit==20?0:hit));Assert.That(s.Combat.Boss.PhaseId,Is.EqualTo(Id(hit==20?"location-04.boss.exposed":"location-04.boss.fortify")));
            }
            Assert.That(cycle.EffectiveBlock(s.Combat,s.Combat.Actors[1],baseBlock),Is.EqualTo(baseBlock.Multiply(GameNumber.Parse("2","-1"))));
            s=f.Seed(s,1,r=>r.Attacks[0].Result.Hit);var rng=Pcg32.Restore(s.Random.Combat.State,s.Random.Combat.Increment);rng.NextUnitDouble();var exposed=CombatMath.ApplyBlock(CombatMath.RollDamage(f.Stats(s).Resolve(s.Combat.Actors[0],s.Combat),rng),baseBlock.Multiply(GameNumber.Parse("2","-1")),f.Balance);var next=f.Advance(s,s.Combat.Time,1);Assert.That(next.Attacks[0].Result.Damage.ResolvedDamage,Is.EqualTo(exposed));s=f.With(s,next);
            s.Combat.PendingEvents.RemoveAll(e=>e.Kind==ScheduledEventKind.Attack);s=f.With(s,f.Advance(s,new SimTime(14000000)));Assert.That(s.Combat.Boss.PhaseId,Is.EqualTo(Id("location-04.boss.normal")));Assert.That(cycle.EffectiveBlock(s.Combat,s.Combat.Actors[1],baseBlock),Is.EqualTo(baseBlock));
            s=f.With(s,f.Advance(s,new SimTime(20000000)));Assert.That(s.Combat.Boss.PhaseId,Is.EqualTo(Id("location-04.boss.fortify")));Assert.That(s.Combat.Boss.Counter,Is.Zero);Reload(s);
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
            Assert.That(Encode(a),Is.EqualTo(Encode(b)));Assert.That(a.Combat.Actors[1].Hp,Is.EqualTo(bossHp));Assert.That(a.Combat.Boss.PhaseId,Is.EqualTo(Id("location-04.boss.normal")));Assert.That(a.Combat.Boss.Counter,Is.Zero);Assert.That(a.Combat.Actors[0].Life,Is.EqualTo(ActorLifeState.Downed));
        }
        [Test] public void BossRewardAndFourAmplifierAccessAreOnceOnlyWithoutFreeLevels()
        {
            var session=new GameSession(f.Cleared(f.Prepare(f.BossReady())),f.Catalog);var before=session.CaptureAtSafePoint();string[] ids={"amp.str","amp.vit","amp.agi","amp.dex"};
            foreach(var id in ids){Assert.That(ResetRules.Accessible(before.Account,ResetRules.Find(id)),Is.False);Assert.That(ResetRules.Level(before.Account,id),Is.Zero);}
            var clear=session.ResolveEncounterClear(f.Rewards);Assert.That(clear.Applied,Is.True);Assert.That(clear.ExpGranted,Is.EqualTo(N(78400)));Assert.That(clear.ItemsGranted.Count,Is.EqualTo(1));Assert.That(clear.ItemsGranted.Single().ItemLevel,Is.EqualTo(280));Assert.That(clear.ItemsGranted.Single().Rarity,Is.GreaterThanOrEqualTo(ItemRarity.Rare));
            var after=Reload(session.CaptureAtSafePoint());foreach(var id in ids){Assert.That(ResetRules.Accessible(after.Account,ResetRules.Find(id)),Is.True);Assert.That(ResetRules.Level(after.Account,id),Is.Zero);}Assert.That(CollectionRules.Counter(after.Account,"C003"),Is.EqualTo(CollectionRules.Counter(before.Account,"C003")));Assert.That(after.Account.ResetPoints,Is.EqualTo(before.Account.ResetPoints));
            session=new GameSession(after,f.Catalog);var bytes=Encode(after);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.False);Assert.That(Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
            var p=session.ReadResetPreparation(f.Balance);var command=new ConfirmResetCommand("boss4-reset",after.Revision,p.RunId,p.ContextId,Array.Empty<ContentId>(),"ce11-next",1101,new DateTime(2026,11,2,0,0,0,DateTimeKind.Utc));Assert.That(session.Execute(command,purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));after=Reload(session.CaptureAtSafePoint());
            foreach(var id in ids){Assert.That(ResetRules.Accessible(after.Account,ResetRules.Find(id)),Is.True);Assert.That(ResetRules.Level(after.Account,id),Is.Zero);}Assert.That(after.Run.CompletedStages.Contains(Id("location-04.boss")),Is.False);Assert.That(after.Run.Inventory,Is.Empty);Assert.That(after.Run.SelectedStageId,Is.EqualTo(f.Catalog.StartingStageId));
        }
    }
}
