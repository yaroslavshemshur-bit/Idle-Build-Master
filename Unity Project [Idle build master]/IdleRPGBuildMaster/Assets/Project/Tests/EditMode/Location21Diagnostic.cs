using System;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    public sealed class Location21Diagnostic
    {
        [Test]
        public void ReadLiveCatalogAndReproduceFarmSelfHit()
        {
            var fixture=new CE12Fixture();
            var stageId=new ContentId("location-02.stage-01");
            var stats=new CatalogEnemyStatsProvider(fixture.Catalog,fixture.Balance);
            foreach(string key in new[]{"location-01.stage-10","location-01.boss","location-02.stage-01","location-02.stage-02"})
            {
                var stage=fixture.Catalog.Stages[new ContentId(key)];
                foreach(var encounterId in stage.EncounterIds)
                {
                    if(key!="location-02.stage-01"&&encounterId!=stage.EncounterIds.Last())continue;
                    foreach(var id in fixture.Catalog.Encounters[encounterId].EnemyIds)
                    {
                        var actor=new ActorState{DefinitionId=id};
                        var s=stats.Resolve(actor);
                        string F(GameNumber n)=>n.ToBoundedDouble().ToString("F2",System.Globalization.CultureInfo.InvariantCulture);
                        TestContext.WriteLine(FormattableString.Invariant($"STATS {key} {id} hp={F(s.MaxHp)} damage={F(s.MinDamage)}–{F(s.MaxDamage)} aps={s.AttacksPerSecond:F3} block={F(s.Block)} accuracy={F(s.Accuracy)} evasion={F(s.Evasion)} regen={F(s.RegenPerSecond)}"));
                    }
                }
            }
            for(ulong seed=1;seed<=80;seed++)
            {
                var state=fixture.State(2);
                state.Run.CompletedStages.Add(stageId);
                state.Run.CompletedStageOrder.Add(stageId);
                state.Run.StageRequiredClears[stageId]=10;
                state.Run.StageEncounterRequirements[stageId]=10;
                state.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Strength)]=10000;
                state.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Dexterity)]=10000;
                state.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Agility)]=10000;
                var session=fixture.Binding.CreateSession(new GameState(state.Account,state.Run,state.Combat,state.Versions,
                    SessionRandomState.Create(seed),state.Offline));
                var cmd=new FarmStageCommand("farm",session.ReadView().Revision,state.Run.RunId,stageId.Value,stageId);
                Assert.That(session.Execute(cmd,purchaseBalance:fixture.Balance).Status,Is.EqualTo(CommandStatus.Applied));
                var before=session.CaptureAtSafePoint();
                Assert.That(before.Run.AutoPush,Is.False);
                Assert.That(before.Combat.EncounterId.Value,Is.EqualTo("location-02.encounter-010"));
                var result=fixture.Loop(session).Advance(SimDuration.FromSeconds(.49));
                if(result==null||!result.HeroWasDowned)continue;
                var hit=result.Attacks.FirstOrDefault(a=>a.AttackerId==1&&a.TargetId==1&&a.Result.Hit);
                if(hit.AttackerId!=1)continue;
                TestContext.WriteLine(FormattableString.Invariant($"REPRO seed={seed} encounter={before.Combat.EncounterId} hp={before.Combat.Actors[0].Hp.ToBoundedDouble():F2} firstEnemyAt={before.Combat.Actors.Skip(1).Min(a=>a.NextAttackAt.Microseconds)/1e6:F6} selfHitAt={hit.Time.Microseconds/1e6:F6} selfDamage={hit.Result.Damage.ResolvedDamage.ToBoundedDouble():F2}"));
                return;
            }
            Assert.Fail("No downing from first reflected attack in the deterministic sample.");
        }
    }
}
