using System;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
namespace IBM.Tests.EditMode
{
    public sealed class CE10OverkillTests
    {
        [TestCase(2)][TestCase(3)]
        public void RealOverkillStopsBeforeMandatoryBossEvenWithPermanentRights(int location)
        {
            using(var f=new CE10Fixture())
            {
                var s=f.State();string loc="location-0"+location;var stageId=CE10Fixture.Id(loc+".stage-10");var bossId=CE10Fixture.Id(loc+".boss");
                s.Account.DefeatedBosses.Add(CE10Fixture.Id("location-03.boss"));s.Account.ResetUpgrades[CE10Fixture.Id("overkill")]=299;s.Account.ResetUpgrades[CE10Fixture.Id("limit")]=98;
                CE06Fixture.Primary(s,PrimaryStatKind.Strength,1000000000000000000L);CE06Fixture.Primary(s,PrimaryStatKind.Vitality,1000000000000000L);CE06Fixture.Primary(s,PrimaryStatKind.Dexterity,1000000000000L);
                foreach(var id in f.Catalog.Locations[CE10Fixture.Id(loc)].StageIds)
                {
                    s.Run.CompletedStages.Remove(id);s.Run.CompletedStageOrder.Remove(id);
                    var stage=f.Catalog.Stages[id];if(stage.IsBossStage||id==stageId)continue;s.Run.CompletedStages.Add(id);s.Run.CompletedStageOrder.Add(id);s.Run.StageRequiredClears[id]=10;s.Run.StageEncounterRequirements[id]=10;
                }
                CE10Fixture.Set(s.Run,"SelectedStageId",stageId);s.Run.StageRequiredClears[stageId]=9;s.Run.StageEncounterRequirements[stageId]=10;
                var selected=f.Catalog.Stages[stageId].EncounterIds.Last();var rng=Pcg32.Restore(s.Random.Loot.State,s.Random.Loot.Increment);var expected=f.Rewards.Resolve(f.Catalog.Encounters[selected],s,rng);
                var session=new GameSession(s,f.Catalog);var loop=new CatalogGameplayLoop(session,f.Catalog,f.Balance,new NearestCombatTargetPolicy(),new WeightedPowerOfferPolicy(f.Catalog,f.Balance),f.Rewards,HeroDownedAttackClockPolicy.PauseRemaining,0,1,3,2,1000);CombatTimelineResult result=null;
                for(int i=0;i<15;i++){result=loop.Advance(SimDuration.FromSeconds(1));if(session.ReadView().SelectedStageId==bossId)break;}
                var after=session.CaptureAtSafePoint();Assert.That(after.Run.SelectedStageId,Is.EqualTo(bossId));Assert.That(after.Run.CompletedStages.Contains(bossId),Is.False);Assert.That(after.Combat.Active,Is.False);Assert.That(after.Combat.EncounterId,Is.EqualTo(selected));
                Assert.That(after.Run.Exp,Is.EqualTo(f.Catalog.Encounters[selected].ExpBudget));Assert.That(CollectionRules.Counter(after.Account,"C003"),Is.Zero);Assert.That(CollectionRules.Counter(after.Account,"C004"),Is.EqualTo(expected.Items.Count));Assert.That(after.Random.Loot.State,Is.EqualTo(rng.State));
                Assert.That(result.OverkillPacket,Is.EqualTo(GameNumber.Zero));Assert.That(after.Combat.Actors.All(a=>a.DefinitionId!=CE10Fixture.Id(location==2?"location-02.quarry-overseer":"location-03.raider-captain")),Is.True);
                Assert.That(after.Account.DefeatedBosses.Contains(CE10Fixture.Id("location-03.boss")),Is.True);var codec=new UnityJsonSaveCodec();var bytes=codec.Encode(after,f.Catalog);var loaded=codec.Decode(bytes,f.Catalog,f.Versions);Assert.That(codec.Encode(loaded,f.Catalog),Is.EqualTo(bytes));session=new GameSession(loaded,f.Catalog);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.False);Assert.That(codec.Encode(session.CaptureAtSafePoint(),f.Catalog),Is.EqualTo(bytes));
            }
        }
    }
}
