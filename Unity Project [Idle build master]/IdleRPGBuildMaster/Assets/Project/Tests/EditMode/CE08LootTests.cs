using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
namespace IBM.Tests.EditMode
{
    public sealed class CE08LootTests
    {
        private CE08Fixture f;
        private static ContentId Id(string s)=>CE08Fixture.Id(s);
        private static GameNumber N(long n)=>CE08Fixture.N(n);
        [SetUp] public void Setup()=>f=new CE08Fixture();
        [TearDown] public void Cleanup()=>f.Dispose();
        private byte[] Encode(GameState s)=>new UnityJsonSaveCodec().Encode(s,f.Catalog);
        private GameState Reload(GameState s){var b=Encode(s);var loaded=new UnityJsonSaveCodec().Decode(b,f.Catalog,f.Versions);Assert.That(Encode(loaded),Is.EqualTo(b));return loaded;}
        private sealed class Rolls:IRandomStream
        {
            private readonly Queue<double> values;public int Units,Bounded;
            public Rolls(IEnumerable<double> v){values=new Queue<double>(v);}
            public double NextUnitDouble(){Units++;return values.Dequeue();}
            public uint NextUInt32()=>throw new InvalidOperationException("Unexpected raw draw");
            public uint NextBounded(uint b){Bounded++;return 0;}
        }
        private Rolls Random(bool procedural,bool named)=>new Rolls(procedural?new[]{.349999,0d,0d,named?.049999:.05}:new[]{.35,named?.049999:.05});
        [TestCase(2,false,false)][TestCase(2,false,true)][TestCase(2,true,false)][TestCase(2,true,true)]
        [TestCase(3,false,false)][TestCase(3,false,true)][TestCase(3,true,false)][TestCase(3,true,true)]
        [TestCase(4,false,false)][TestCase(4,false,true)][TestCase(4,true,false)][TestCase(4,true,true)]
        public void Stage8ChanceBoundariesAreIndependentWithActualProceduralGenerator(int location,bool procedural,bool named)
        {
            var s=f.Cleared(location);var random=Random(procedural,named);var result=f.Rewards.Resolve(f.Catalog.Encounters[s.Combat.EncounterId],s,random);
            Assert.That(result.Items.Count,Is.EqualTo((procedural?1:0)+(named?1:0)));Assert.That(result.Items.Count(i=>i.Procedural),Is.EqualTo(procedural?1:0));
            Assert.That(result.Items.Count(i=>!i.Procedural),Is.EqualTo(named?1:0));Assert.That(random.Units,Is.EqualTo(procedural?4:2));Assert.That(random.Bounded,Is.EqualTo(procedural?3:0),"Primary roll, multiplier chance, then multiplier selection when the scripted draw succeeds.");
            if(named){var item=result.Items.Single(i=>!i.Procedural);Assert.That(item.DefinitionId,Is.EqualTo(Id(f.Fragments[location-2].contentId)));Assert.That(item.AffixIds,Is.Empty);}
            if(procedural)Assert.That(result.Items.Single(i=>i.Procedural).AffixIds.Count,Is.EqualTo(1));
            if(procedural&&named)Assert.That(ReferenceEquals(result.Items[0],result.Items[1]),Is.False);
        }
        [TestCase(2)][TestCase(3)][TestCase(4)]
        public void EveryStage8SourceSnippetUsesExactFloorDepthAndTwoSeparateRolls(int location)
        {
            var fragment=f.Fragments[location-2];var world=f.Worlds[location-2];var stage=f.Catalog.Stages[Id(fragment.source.stageId)];Assert.That(fragment.encounterRewardProfiles.Select(x=>x.encounterId),Is.EqualTo(stage.EncounterIds.Select(x=>x.Value)));Assert.That(stage.EncounterIds.Count,Is.EqualTo(10));
            foreach(var profile in fragment.sourceProfiles)
            {
                var source=world.profiles.Single(x=>x.encounterId==profile.encounterId);Assert.That(profile.sourceDepth,Is.EqualTo(source.sourceDepth));Assert.That(profile.sourceSlot,Is.EqualTo(source.sourceSlot));Assert.That(profile.itemLevel,Is.EqualTo((int)Math.Floor(source.sourceDepth)));
                var rolls=f.Catalog.RewardProfiles[Id(profile.encounterId)].Rolls;Assert.That(rolls.Count,Is.EqualTo(2));Assert.That(rolls[0].Chance,Is.EqualTo(.35));Assert.That(rolls[1].Chance,Is.EqualTo(.05));Assert.That(rolls[0].Procedural,Is.True);Assert.That(rolls[1].Procedural,Is.False);
                var plan=f.Rewards.Resolve(f.Catalog.Encounters[Id(profile.encounterId)],f.State(),Random(true,true));Assert.That(plan.Items.Select(i=>i.ItemLevel),Is.EqualTo(new[]{profile.itemLevel,profile.itemLevel}));
                Assert.That(plan.Items[1].AffixIds,Is.Empty);Assert.That(plan.Items[1].DefinitionId,Is.EqualTo(Id(fragment.contentId)));
            }
            var procedural=f.Catalog.LootTables[Id(fragment.source.locationId+".procedural")];Assert.That(procedural.Entries.Count,Is.EqualTo(6));Assert.That(procedural.Entries.All(x=>x.Weight==1),Is.True);
        }
        [TestCase(2)][TestCase(3)][TestCase(4)]
        public void RealDualGrantCommitsSeparateIdentitiesQueueCollectionsAndRngOnce(int location)
        {
            var s=f.SeededDrop(f.Cleared(location),2);var originalCombat=s.Random.Combat.State;var originalOffers=s.Random.Offers.State;var originalOffline=s.Random.Offline.State;
            var loot=Pcg32.Restore(s.Random.Loot.State,s.Random.Loot.Increment);f.Rewards.Resolve(f.Catalog.Encounters[s.Combat.EncounterId],s,loot);
            var session=new GameSession(s,f.Catalog);var clear=session.ResolveEncounterClear(f.Rewards);Assert.That(clear.Applied,Is.True);Assert.That(clear.ItemsGranted.Select(i=>i.InstanceId),Is.EqualTo(new ulong[]{1,2}));
            s=Reload(session.CaptureAtSafePoint());Assert.That(s.Run.PendingEquipment,Is.EqualTo(new ulong[]{1,2}));Assert.That(s.Run.NextItemSequence,Is.EqualTo(3));Assert.That(s.Run.EquippedItems,Is.Empty);Assert.That(session.ReadPendingEquipment(f.Balance).Candidate.InstanceId,Is.EqualTo(1));
            Assert.That(s.Account.CollectionCounters[Id("C004")],Is.EqualTo(2));var collection=Id(f.Fragments[location-2].source.collectionId);Assert.That(s.Account.CollectionCounters[collection],Is.EqualTo(1));Assert.That(s.Account.CollectionClaims.ContainsKey(collection),Is.False);
            Assert.That(clear.ItemsGranted.All(i=>i.SourceLocationId==Id("location-0"+location)),Is.True);Assert.That(clear.ItemsGranted[1].Procedural,Is.False);Assert.That(clear.ItemsGranted[1].AffixIds,Is.Empty);
            Assert.That(s.Random.Loot.State,Is.EqualTo(loot.State));Assert.That(s.Random.Combat.State,Is.EqualTo(originalCombat));Assert.That(s.Random.Offers.State,Is.EqualTo(originalOffers));Assert.That(s.Random.Offline.State,Is.EqualTo(originalOffline));
            var before=Encode(s);session=new GameSession(s,f.Catalog);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.False);Assert.That(Encode(session.CaptureAtSafePoint()),Is.EqualTo(before));
        }
        [TestCase(2)][TestCase(3)][TestCase(4)]
        public void QueueIsOldestFirstSaleIsItemLevelOnceAndSourceDoesNotFollowNavigation(int location)
        {
            var session=new GameSession(f.SeededDrop(f.Cleared(location),2),f.Catalog);session.ResolveEncounterClear(f.Rewards);var s=Reload(session.CaptureAtSafePoint());session=new GameSession(s,f.Catalog);
            Assert.That(session.Execute(CE08Fixture.Decide(session,2,true,"later-gesture")).Reason,Is.EqualTo("CandidateNoLongerCurrent"));
            var item=s.Run.Inventory.Single(i=>i.InstanceId==1);var exp=s.Run.Exp;var counter=s.Account.CollectionCounters[Id("C004")];
            Assert.That(session.Execute(new SelectStageCommand("navigate",session.ReadView().Revision,Id("location-01.stage-01"))).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.ReadPendingEquipment(f.Balance).SaleExp,Is.EqualTo(N(item.ItemLevel)));var sale=CE08Fixture.Decide(session,1,true,"sell-first");Assert.That(session.Execute(sale).Status,Is.EqualTo(CommandStatus.Applied));Assert.That(session.Execute(sale).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            s=Reload(session.CaptureAtSafePoint());Assert.That(s.Run.Exp,Is.EqualTo(exp.Add(N(item.ItemLevel))));Assert.That(s.Run.Inventory.Any(x=>x.InstanceId==1),Is.False);Assert.That(s.Account.CollectionCounters[Id("C004")],Is.EqualTo(counter));Assert.That(s.Run.Inventory.Single().SourceLocationId,Is.EqualTo(Id("location-0"+location)));Assert.That(new GameSession(s,f.Catalog).ReadPendingEquipment(f.Balance).Candidate.InstanceId,Is.EqualTo(2));
        }
        private ConfirmResetCommand Reset(GameSession session,string operation="reset")
        {var p=session.ReadResetPreparation(f.Balance);return new ConfirmResetCommand(operation,session.ReadView().Revision,p.RunId,p.ContextId,Array.Empty<ContentId>(),"ce08-next",808,new DateTime(2026,11,2,0,0,0,DateTimeKind.Utc));}
        [TestCase(2)][TestCase(3)][TestCase(4)]
        public void GuaranteedCarryKeepsNamedIdentityAndProceduralAffixesWithoutAcquisitionCredit(int location)
        {
            var s=f.State();var item=f.Fragments[location-2];CE08Fixture.Pending(s,item.contentId,1,120+70*(location-2),"location-0"+location);
            var session=new GameSession(s,f.Catalog);Assert.That(session.Execute(CE08Fixture.Decide(session,1,false,"equip")).Status,Is.EqualTo(CommandStatus.Applied));s=session.CaptureAtSafePoint();
            s.Run.Inventory.Add(new ItemInstanceState{InstanceId=2,DefinitionId=Id("procedural-weapon"),ItemLevel=177,SourceLocationId=Id("location-03"),Procedural=true,Rarity=ItemRarity.Rare,AffixIds=new[]{Id("affix.dexterity"),Id("affix.vitality")}});s.Run.EquippedItems["Weapon"]=2;s.Run.NextItemSequence=3;
            CE08Fixture.Pending(s,item.contentId,3,199,"location-0"+location);CE08Fixture.Set(s.Account,"ResetUnlocked",true);CE08Fixture.Set(s.Run,"HighestResetDepth",100);s.Account.Shop.Carry=2;s.Account.CollectionCounters[Id(item.source.collectionId)]=1;s.Account.CollectionCounters[Id("C004")]=3;
            session=new GameSession(Reload(s),f.Catalog);foreach(ulong id in new ulong[]{1,2})Assert.That(session.Execute(new CarrySelectionCommand("select-"+id,session.ReadView().Revision,s.Run.RunId,id,true)).Status,Is.EqualTo(CommandStatus.Applied));
            var before=session.CaptureAtSafePoint();var command=Reset(session);Assert.That(session.Execute(command,purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));Assert.That(session.Execute(command,purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.AlreadyApplied));s=Reload(session.CaptureAtSafePoint());
            Assert.That(s.Run.PendingEquipment,Is.Empty);Assert.That(s.Run.Inventory.Select(i=>i.InstanceId).OrderBy(i=>i),Is.EqualTo(new ulong[]{1,2}));
            foreach(var current in s.Run.Inventory){var old=before.Run.Inventory.Single(i=>i.InstanceId==current.InstanceId);Assert.That(current.DefinitionId,Is.EqualTo(old.DefinitionId));Assert.That(current.ItemLevel,Is.EqualTo(old.ItemLevel));Assert.That(current.AffixIds,Is.EqualTo(old.AffixIds));Assert.That(current.SourceLocationId,Is.EqualTo(old.SourceLocationId));Assert.That(current.Rarity,Is.EqualTo(old.Rarity));Assert.That(current.Procedural,Is.EqualTo(old.Procedural));}
            Assert.That(s.Account.CollectionCounters[Id("C004")],Is.EqualTo(3));Assert.That(s.Account.CollectionCounters[Id(item.source.collectionId)],Is.EqualTo(1));Assert.That(s.Run.EquippedItems[item.item.slot],Is.EqualTo(1));Assert.That(s.Run.NextItemSequence,Is.GreaterThan(2));
        }
        [TestCase(2)][TestCase(3)][TestCase(4)]
        public void DiscoveryAndClaimPersistWhenPhysicalNamedGearIsLostOnReset(int location)
        {
            var session=new GameSession(f.SeededDrop(f.Cleared(location),2),f.Catalog);session.ResolveEncounterClear(f.Rewards);var frag=f.Fragments[location-2];var id=Id(frag.source.collectionId);
            var first=session.CaptureAtSafePoint().Run.PendingEquipment[0];
            if(first!=2)Assert.That(session.Execute(CE08Fixture.Decide(session,first,true,"sell-first"),equipmentTransition:f.Transition).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.Execute(CE08Fixture.Decide(session,2,false,"equip-named"),equipmentTransition:f.Transition).Status,Is.EqualTo(CommandStatus.Applied));
            var claim=new ClaimCollectionCommand("claim-named",session.ReadView().Revision,id.Value,1);Assert.That(session.Execute(claim,purchaseBalance:f.Balance,primaryStatTransition:f.Transition).Status,Is.EqualTo(CommandStatus.Applied));Assert.That(session.Execute(claim,purchaseBalance:f.Balance,primaryStatTransition:f.Transition).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            var s=Reload(session.CaptureAtSafePoint());Assert.That(s.Run.Inventory.Any(i=>i.DefinitionId==Id(frag.contentId)),Is.True);CE08Fixture.Set(s.Account,"ResetUnlocked",true);CE08Fixture.Set(s.Run,"HighestResetDepth",150);session=new GameSession(s,f.Catalog);
            Assert.That(session.Execute(Reset(session),purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));s=Reload(session.CaptureAtSafePoint());Assert.That(s.Run.Inventory,Is.Empty);Assert.That(s.Run.EquippedItems,Is.Empty);Assert.That(s.Account.CollectionCounters[id],Is.EqualTo(1));Assert.That(s.Account.CollectionClaims[id],Is.EqualTo(1));Assert.That(s.Account.CollectionCounters[Id("C004")],Is.EqualTo(2));
            session=new GameSession(s,f.Catalog);var before=Encode(s);Assert.That(session.Execute(new ClaimCollectionCommand("claim-again",s.Revision,id.Value,1),purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Rejected));Assert.That(Encode(session.CaptureAtSafePoint()),Is.EqualTo(before));
        }
        [TestCase(2)][TestCase(3)][TestCase(4)]
        public void CompressionUsesSelectedSourceItemLevelWithoutCompensatingDropRate(int location)
        {
            var s=f.Cleared(location,0,3);var profile=f.Catalog.RewardProfiles[s.Combat.EncounterId];var source=f.Fragments[location-2].sourceProfiles.Single(x=>x.encounterId==s.Combat.EncounterId.Value);Assert.That(source.sourceSlot,Is.EqualTo(4));
            Assert.That(profile.Rolls[0].Chance,Is.EqualTo(.35));Assert.That(profile.Rolls[1].Chance,Is.EqualTo(.05));var plan=f.Rewards.Resolve(f.Catalog.Encounters[s.Combat.EncounterId],s,Random(true,true));Assert.That(plan.Items.All(x=>x.ItemLevel==(int)Math.Floor(source.sourceDepth)),Is.True);
        }
        [TestCase(2)][TestCase(3)][TestCase(4)]
        public void DuplicateNamedDropsAreNewPhysicalCopiesButNotSecondDiscoveries(int location)
        {
            var session=new GameSession(f.SeededDrop(f.Cleared(location),2),f.Catalog);Assert.That(session.ResolveEncounterClear(f.Rewards).ItemsGranted.Count,Is.EqualTo(2));Assert.That(session.Execute(new SelectStageCommand("repeat-farm",session.ReadView().Revision,Id("location-0"+location+".stage-08"))).Status,Is.EqualTo(CommandStatus.Applied));var s=Reload(session.CaptureAtSafePoint());var frag=f.Fragments[location-2];
            var next=new CatalogEncounterFactory(f.Catalog,f.Balance,0,1).Prepare(s).Combat;foreach(var actor in next.Actors)if(!actor.IsHero){actor.Life=ActorLifeState.Dead;actor.Hp=GameNumber.Zero;actor.RegenAnchorHp=GameNumber.Zero;}CE08Fixture.Set(next,"Active",false);CE08Fixture.Set(s,"Combat",next);
            s=f.SeededDrop(s,2);session=new GameSession(s,f.Catalog);Assert.That(session.ResolveEncounterClear(f.Rewards).ItemsGranted.Count,Is.EqualTo(2));s=Reload(session.CaptureAtSafePoint());
            Assert.That(s.Account.CollectionCounters[Id("C004")],Is.EqualTo(4));Assert.That(s.Account.CollectionCounters[Id(frag.source.collectionId)],Is.EqualTo(1));Assert.That(s.Account.CollectionClaims,Is.Empty);
            Assert.That(s.Run.Inventory.Count(x=>x.DefinitionId==Id(frag.contentId)),Is.EqualTo(2));Assert.That(s.Run.Inventory.Select(x=>x.InstanceId),Is.EqualTo(new ulong[]{1,2,3,4}));Assert.That(session.ReadPendingEquipment(f.Balance).Candidate.InstanceId,Is.EqualTo(1));
        }
        [TestCase(false)][TestCase(true)]
        public void CompletedEncounterBuildChangeRoundtripsBeforeStartingNextEncounter(bool collection)
        {
            var input=f.SeededDrop(f.Cleared(4),2);var hero=input.Combat.Actors.Single(a=>a.IsHero);hero.Hp=hero.MaxHp.Divide(N(4));hero.RegenAnchorHp=hero.Hp;
            var session=new GameSession(input,f.Catalog);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.True);
            if(!collection&&session.CaptureAtSafePoint().Run.PendingEquipment[0]!=2)
                Assert.That(session.Execute(CE08Fixture.Decide(session,1,true,"sell-first"),equipmentTransition:f.Transition).Status,Is.EqualTo(CommandStatus.Applied));
            var before=Reload(session.CaptureAtSafePoint());var oldHero=before.Combat.Actors.Single(a=>a.IsHero);var events=before.Combat.PendingEvents.ToArray();var paused=before.Combat.PausedEvents.ToArray();
            GameCommand command=collection?(GameCommand)new ClaimCollectionCommand("completed-claim",before.Revision,"C008",1):CE08Fixture.Decide(session,2,false,"completed-equip");
            var bytes=Encode(before);Assert.That(session.Execute(command,purchaseBalance:f.Balance).Reason,Is.EqualTo(collection?"LiveStatPolicyRequired":"LiveEquipmentPolicyRequired"));Assert.That(Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
            Assert.That(session.Execute(command,equipmentTransition:f.Transition,purchaseBalance:f.Balance,primaryStatTransition:f.Transition).Status,Is.EqualTo(CommandStatus.Applied));
            var after=Reload(session.CaptureAtSafePoint());hero=after.Combat.Actors.Single(a=>a.IsHero);
            Assert.That(after.Combat.Active,Is.False);Assert.That(after.Combat.EncounterRewardClaimed,Is.True);Assert.That(after.Combat.Actors.Count,Is.EqualTo(before.Combat.Actors.Count));Assert.That(hero.Life,Is.EqualTo(ActorLifeState.Alive));
            Assert.That(hero.MaxHp,Is.EqualTo(f.Hero.Resolve(after).MaxHp));Assert.That(hero.Hp,Is.EqualTo(oldHero.Hp));Assert.That(hero.MaxHp.CompareTo(oldHero.MaxHp),Is.GreaterThan(0));Assert.That(hero.RegenAnchorAt,Is.EqualTo(after.Combat.Time));Assert.That(hero.RegenAnchorHp,Is.EqualTo(hero.Hp));
            Assert.That(after.Combat.PendingEvents,Is.EqualTo(events));Assert.That(after.Combat.PausedEvents,Is.EqualTo(paused));Assert.That(after.Combat.NextScheduleSequence,Is.EqualTo(before.Combat.NextScheduleSequence));Assert.That(hero.NextAttackAt,Is.EqualTo(oldHero.NextAttackAt));Assert.That(hero.AttackClockRevision,Is.EqualTo(oldHero.AttackClockRevision));
            Assert.That(after.Combat.Time,Is.EqualTo(before.Combat.Time));Assert.That(after.Run.Exp,Is.EqualTo(before.Run.Exp));Assert.That(after.Run.NextItemSequence,Is.EqualTo(before.Run.NextItemSequence));Assert.That(after.Account.CollectionCounters,Is.EqualTo(before.Account.CollectionCounters));
            Assert.That(after.Random.Combat.State,Is.EqualTo(before.Random.Combat.State));Assert.That(after.Random.Loot.State,Is.EqualTo(before.Random.Loot.State));Assert.That(after.Random.Offers.State,Is.EqualTo(before.Random.Offers.State));Assert.That(after.Random.Offline.State,Is.EqualTo(before.Random.Offline.State));
            session=new GameSession(after,f.Catalog);bytes=Encode(after);Assert.That(session.Execute(command,equipmentTransition:f.Transition,purchaseBalance:f.Balance,primaryStatTransition:f.Transition).Status,Is.EqualTo(CommandStatus.AlreadyApplied));Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.False);Assert.That(Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
            var prepared=new CatalogEncounterFactory(f.Catalog,f.Balance,0,1).Prepare(after);session.BeginEncounter(prepared.Combat);var next=Reload(session.CaptureAtSafePoint());
            Assert.That(next.Combat.Active,Is.True);Assert.That(next.Combat.Actors.Single(a=>a.IsHero).Hp,Is.EqualTo(hero.Hp));Assert.That(next.Combat.Actors.Single(a=>a.IsHero).MaxHp,Is.EqualTo(hero.MaxHp));Assert.That(next.Run.NextItemSequence,Is.EqualTo(after.Run.NextItemSequence));Assert.That(next.Account.CollectionCounters,Is.EqualTo(after.Account.CollectionCounters));Assert.That(next.Account.CollectionClaims,Is.EqualTo(after.Account.CollectionClaims));
        }
        [Test] public void I001StillUsesIndependentStage8NamedAndProceduralGroups()
        {
            var stage=f.Catalog.Stages[Id("location-01.stage-08")];foreach(var encounter in stage.EncounterIds){var rolls=f.Catalog.RewardProfiles[encounter].Rolls;Assert.That(rolls[0].Chance,Is.EqualTo(.35));Assert.That(rolls[1].Chance,Is.EqualTo(.05));Assert.That(f.Catalog.LootTables[rolls[1].LootTableId].Entries.Single().ItemId,Is.EqualTo(Id("hobgoblin-bulwark")));}
        }
    }
}
