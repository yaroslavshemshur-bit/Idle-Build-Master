using System;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
namespace IBM.Tests.EditMode
{
    public sealed class CE11GateTerminalTests
    {
        private CE11Fixture f;
        private static ContentId Id(string s)=>CE11Fixture.Id(s);
        [SetUp] public void Setup()=>f=new CE11Fixture();
        [TearDown] public void Cleanup()=>f.Dispose();
        private byte[] Encode(GameState s)=>new UnityJsonSaveCodec().Encode(s,f.Catalog);
        private GameState Reload(GameState s){var b=Encode(s);var loaded=new UnityJsonSaveCodec().Decode(b,f.Catalog,f.Versions);Assert.That(Encode(loaded),Is.EqualTo(b));return loaded;}
        private bool Accessible(GameSession session,string id)=>session.ReadWorldScreen().Locations.SelectMany(l=>l.Stages).Single(s=>s.Id==id).Accessible;
        private CatalogGameplayLoop Loop(GameSession s)=>new CatalogGameplayLoop(s,f.Catalog,f.Balance,new NearestCombatTargetPolicy(),new WeightedPowerOfferPolicy(f.Catalog,f.Balance),f.Rewards,HeroDownedAttackClockPolicy.PauseRemaining,0,1,3,2,1000);
        private ConfirmResetCommand Reset(GameSession s,string op)
        {var p=s.ReadResetPreparation(f.Balance);return new ConfirmResetCommand(op,s.ReadView().Revision,p.RunId,p.ContextId,Array.Empty<ContentId>(),"ce11-reset",1102,new DateTime(2026,11,2,0,0,0,DateTimeKind.Utc));}
        [TestCase(false)][TestCase(true)]
        public void Boss3OpensLocation04WithAutoPushOnOrOffAndReload(bool autoPush)
        {
            var s=f.State();s.Run.CompletedStages.Remove(Id("location-03.boss"));s.Run.CompletedStageOrder.Remove(Id("location-03.boss"));CE11Fixture.Set(s.Run,"SelectedStageId",Id("location-03.boss"));CE11Fixture.Set(s.Run,"AutoPush",autoPush);
            var session=new GameSession(s,f.Catalog);Assert.That(Accessible(session,"location-04.stage-01"),Is.False);Assert.That(session.Execute(new SelectStageCommand("before",s.Revision,Id("location-04.stage-01"))).Status,Is.EqualTo(CommandStatus.Rejected));
            s=f.Cleared(f.Prepare(session.CaptureAtSafePoint()));session=new GameSession(s,f.Catalog);session.ResolveEncounterClear(f.Rewards);s=Reload(session.CaptureAtSafePoint());session=new GameSession(s,f.Catalog);
            Assert.That(s.Run.SelectedStageId,Is.EqualTo(Id(autoPush?"location-04.stage-01":"location-03.stage-10")));Assert.That(s.Combat.Active,Is.False);Assert.That(Accessible(session,"location-04.stage-01"),Is.True);var b=Encode(s);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.False);Assert.That(Encode(session.CaptureAtSafePoint()),Is.EqualTo(b));
            Assert.That(session.Execute(new FarmStageCommand("enter",s.Revision,s.Run.RunId,s.Run.SelectedStageId.Value,Id("location-04.stage-01")),purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));s=Reload(session.CaptureAtSafePoint());Assert.That(s.Run.SelectedStageId,Is.EqualTo(Id("location-04.stage-01")));Assert.That(s.Combat.Active,Is.True);Assert.That(s.Run.AutoPush,Is.False);
        }
        [Test] public void ResetKeepsAmplifierRightsAndDiscoveryButRequiresNewRunBoss3()
        {
            var session=new GameSession(f.Cleared(f.Prepare(f.BossReady())),f.Catalog);session.ResolveEncounterClear(f.Rewards);Assert.That(session.Execute(Reset(session,"reset-gates"),purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));var s=Reload(session.CaptureAtSafePoint());session=new GameSession(s,f.Catalog);
            Assert.That(s.Run.SelectedStageId,Is.EqualTo(f.Catalog.StartingStageId));Assert.That(s.Account.DefeatedBosses.Contains(Id("location-04.boss")),Is.True);Assert.That(s.Account.DiscoveredStages.Contains(Id("location-04.boss")),Is.True);Assert.That(Accessible(session,"location-04.stage-01"),Is.False);
            foreach(var id in new[]{"amp.str","amp.vit","amp.agi","amp.dex"}){Assert.That(ResetRules.Accessible(s.Account,ResetRules.Find(id)),Is.True);Assert.That(ResetRules.Level(s.Account,id),Is.Zero);}
            var bytes=Encode(s);Assert.That(session.Execute(new SelectStageCommand("skip",s.Revision,Id("location-04.stage-01"))).Status,Is.EqualTo(CommandStatus.Rejected));Assert.That(session.Execute(new FarmStageCommand("farm-skip",s.Revision,s.Run.RunId,s.Run.SelectedStageId.Value,Id("location-04.stage-01")),purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Rejected));Assert.That(session.Execute(new SelectOfflineTargetCommand("offline-skip",s.Revision,Id("location-04.stage-01"))).Status,Is.EqualTo(CommandStatus.Rejected));Assert.That(Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
            // Explicit prerequisites for a real next-run Boss3 clear, not a campaign.
            foreach(var id in f.Catalog.Locations.Values.Where(l=>l.Id.CompareTo(Id("location-04"))<0).SelectMany(l=>l.StageIds))
            {if(id==Id("location-03.boss"))continue;var stage=f.Catalog.Stages[id];s.Run.CompletedStages.Add(id);s.Run.CompletedStageOrder.Add(id);if(!stage.IsBossStage){s.Run.StageRequiredClears[id]=10;s.Run.StageEncounterRequirements[id]=10;}}
            CE11Fixture.Set(s.Run,"SelectedStageId",Id("location-03.boss"));s=f.Cleared(f.Prepare(s));session=new GameSession(s,f.Catalog);session.ResolveEncounterClear(f.Rewards);session=new GameSession(Reload(session.CaptureAtSafePoint()),f.Catalog);Assert.That(Accessible(session,"location-04.stage-01"),Is.True);Assert.That(Accessible(session,"location-04.boss"),Is.False);
        }
        [TestCase(false)][TestCase(true)]
        public void RealBoss4KillStartsPreviousFarmWithoutBossReplayOrFifthLocation(bool autoPush)
        {
            var s=f.BossReady();CE11Fixture.Set(s.Run,"AutoPush",autoPush);CE06Fixture.Primary(s,PrimaryStatKind.Strength,1000000000000000000L);CE06Fixture.Primary(s,PrimaryStatKind.Vitality,1000000000000000L);CE06Fixture.Primary(s,PrimaryStatKind.Dexterity,1000000000000L);
            var session=new GameSession(s,f.Catalog);var loop=Loop(session);for(int i=0;i<15&&!session.CaptureAtSafePoint().Run.CompletedStages.Contains(Id("location-04.boss"));i++)
            {
                loop.Advance(SimDuration.FromSeconds(1));
                var battle=session.CaptureAtSafePoint().Combat;
                if(!battle.Active && !battle.EncounterRewardClaimed)session.ResolveEncounterClear(f.Rewards);
            }
            s=Reload(session.CaptureAtSafePoint());Assert.That(s.Run.CompletedStages.Contains(Id("location-04.boss")),Is.True);Assert.That(s.Run.SelectedStageId,Is.EqualTo(Id("location-04.stage-10")));Assert.That(s.Combat.Active,Is.False);Assert.That(s.Combat.EncounterRewardClaimed,Is.True);Assert.That(s.Combat.Actors.Single(a=>!a.IsHero).DefinitionId,Is.EqualTo(Id("location-04.citadel-warden")));Assert.That(s.Combat.Actors.Single(a=>!a.IsHero).Life,Is.EqualTo(ActorLifeState.Dead));Assert.That(s.Run.Exp,Is.EqualTo(CE11Fixture.N(78400)));Assert.That(s.Run.Inventory.Count,Is.EqualTo(1));Assert.That(f.Catalog.Locations.Count,Is.EqualTo(4));
            Assert.That(s.Run.AutoPush,Is.False,"Terminal Boss clear stops Auto Push before repeatable farming");
            session=new GameSession(s,f.Catalog);var bytes=Encode(s);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.False);Assert.That(Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
            loop=Loop(session);Assert.That(loop.Advance(SimDuration.FromSeconds(0)),Is.Not.Null);
            s=Reload(session.CaptureAtSafePoint());Assert.That(s.Combat.Active,Is.True);Assert.That(s.Combat.EncounterId,Is.EqualTo(Id("location-04.encounter-100")));Assert.That(s.Run.CompletedStages.Contains(Id("location-04.boss")),Is.True);Assert.That(s.Run.AutoPush,Is.False);Assert.That(f.Catalog.Locations.Count,Is.EqualTo(4));
        }
        [Test] public void CompletedBoss4AllowsManualOrdinaryFarmAndResetWithoutReplay()
        {
            var s=f.BossReady();CE11Fixture.Set(s.Run,"AutoPush",false);var session=new GameSession(f.Cleared(f.Prepare(s)),f.Catalog);session.ResolveEncounterClear(f.Rewards);s=Reload(session.CaptureAtSafePoint());session=new GameSession(s,f.Catalog);Assert.That(Accessible(session,"location-04.stage-08"),Is.True);
            var initialExp=s.Run.Exp;var finds=CollectionRules.Counter(s.Account,"C004");Assert.That(session.Execute(new FarmStageCommand("terminal-farm",s.Revision,s.Run.RunId,s.Run.SelectedStageId.Value,Id("location-04.stage-08")),purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));s=Reload(session.CaptureAtSafePoint());Assert.That(s.Combat.EncounterId,Is.EqualTo(Id("location-04.encounter-080")));Assert.That(s.Run.AutoPush,Is.False);s=f.Cleared(s);session=new GameSession(s,f.Catalog);var farm=session.ResolveEncounterClear(f.Rewards);Assert.That(farm.Applied,Is.True);Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(initialExp.Add(f.Catalog.Encounters[Id("location-04.encounter-080")].ExpBudget)));Assert.That(CollectionRules.Counter(session.CaptureAtSafePoint().Account,"C004"),Is.EqualTo(finds+farm.ItemsGranted.Count));Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.False);
            Assert.That(session.Execute(Reset(session,"terminal-reset"),purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));s=Reload(session.CaptureAtSafePoint());Assert.That(s.Run.SelectedStageId,Is.EqualTo(f.Catalog.StartingStageId));Assert.That(s.Run.CompletedStages,Is.Empty);Assert.That(s.Account.DefeatedBosses.Contains(Id("location-04.boss")),Is.True);Assert.That(f.Catalog.Locations.ContainsKey(Id("location-05")),Is.False);
        }
    }
}
