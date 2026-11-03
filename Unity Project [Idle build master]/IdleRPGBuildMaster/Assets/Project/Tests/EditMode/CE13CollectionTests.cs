using System;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    public sealed class CE13CollectionTests
    {
        CE12Fixture f;
        static ContentId Id(string s)=>CE12Fixture.Id(s);
        [SetUp] public void Setup()=>f=new CE12Fixture();
        GameState FirstItemBand(int location)
        {
            var s=f.BossReady(location);CE12Fixture.Set(s.Run,"SelectedStageId",Id("location-0"+location+".stage-05"));
            return f.Cleared(f.Prepare(s));
        }
        GameState DoubleDrop(GameState s)
        {
            for(ulong seed=1;seed<=8192;seed++){
                var candidate=new GameState(s.Account,s.Run,s.Combat,s.Versions,SessionRandomState.Create(seed),s.Offline);
                var rng=Pcg32.Restore(candidate.Random.Loot.State,candidate.Random.Loot.Increment);
                if(f.Rewards.Resolve(f.Catalog.Encounters[s.Combat.EncounterId],candidate,rng).Items.Count==2)return candidate;
            }
            throw new InvalidOperationException("No dual-drop seed");
        }
        [TestCase(2,"C006","quarry-sigil")][TestCase(3,"C007","scout-charm")][TestCase(4,"C008","warden-heart")]
        public void ActualProductionDualDropDiscoveryManualClaimFarmResetReload(int location,string collection,string item)
        {
            var s=DoubleDrop(FirstItemBand(location));var session=f.Binding.CreateSession(s);
            var first=session.ResolveEncounterClear(f.Rewards);Assert.That(first.ItemsGranted.Count,Is.EqualTo(2));
            s=f.Reload(session.CaptureAtSafePoint());Assert.That(s.Run.Inventory.Any(i=>i.DefinitionId==Id(item)),Is.True);
            Assert.That(CollectionRules.Counter(s.Account,"C004"),Is.EqualTo(2));Assert.That(CollectionRules.Counter(s.Account,collection),Is.EqualTo(1));
            Assert.That(CollectionRules.Claimed(s.Account,collection),Is.Zero);Assert.That(CollectionRules.FactorNumber(s.Account,CollectionBonus.Exp),Is.EqualTo(GameNumber.One));
            Assert.That(CollectionRules.FactorNumber(s.Account,CollectionBonus.Vitality),Is.EqualTo(GameNumber.One));
            var claim=new ClaimCollectionCommand("claim",s.Revision,collection,1);
            Assert.That(session.Execute(claim,purchaseBalance:f.Balance,primaryStatTransition:f.Transition).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.Execute(claim,purchaseBalance:f.Balance,primaryStatTransition:f.Transition).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            s=f.Reload(session.CaptureAtSafePoint());var bonus=location==4?CollectionBonus.Vitality:CollectionBonus.Exp;
            Assert.That(CollectionRules.FactorNumber(s.Account,bonus),Is.EqualTo(GameNumber.Parse("105","-2")));
            Assert.That(s.Run.Exp,Is.EqualTo(first.ExpGranted),"Claim never repays battle");
            session=f.Binding.CreateSession(s);Assert.That(session.Execute(new FarmStageCommand("farm",s.Revision,s.Run.RunId,s.Run.SelectedStageId.Value,Id("location-0"+location+".stage-05")),purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));
            s=DoubleDrop(f.Cleared(session.CaptureAtSafePoint()));session=f.Binding.CreateSession(s);session.ResolveEncounterClear(f.Rewards);s=f.Reload(session.CaptureAtSafePoint());
            Assert.That(CollectionRules.Counter(s.Account,"C004"),Is.EqualTo(4));Assert.That(CollectionRules.Counter(s.Account,collection),Is.EqualTo(1));Assert.That(CollectionRules.Claimed(s.Account,collection),Is.EqualTo(1));
            var before=f.Encode(s);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.False);Assert.That(f.Encode(session.CaptureAtSafePoint()),Is.EqualTo(before));
            Assert.That(session.Execute(f.Reset(session),purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));s=f.Reload(session.CaptureAtSafePoint());
            Assert.That(s.Run.Inventory,Is.Empty);Assert.That(CollectionRules.Counter(s.Account,"C004"),Is.EqualTo(4));Assert.That(CollectionRules.Counter(s.Account,collection),Is.EqualTo(1));Assert.That(CollectionRules.Claimed(s.Account,collection),Is.EqualTo(1));
            session=f.Binding.CreateSession(s);before=f.Encode(s);Assert.That(session.Execute(new ClaimCollectionCommand("again",s.Revision,collection,1),purchaseBalance:f.Balance,primaryStatTransition:f.Transition).Status,Is.EqualTo(CommandStatus.Rejected));Assert.That(f.Encode(session.CaptureAtSafePoint()),Is.EqualTo(before));
        }
        [TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)]
        public void ProductionBossSourceAndResetAccessGrantNoFreeUpgrade(int location)
        {
            var session=f.Binding.CreateSession(f.Cleared(f.Prepare(f.BossReady(location))));session.ResolveEncounterClear(f.Rewards);var s=f.Reload(session.CaptureAtSafePoint());
            Assert.That(CollectionRules.Counter(s.Account,"C003"),Is.EqualTo(location==1?1:0));
            string[] gates=location==1?new[]{"str","vit","agi","dex","choices"}:location==2?new[]{"compression"}:location==3?new[]{"overkill"}:new[]{"amp.str","amp.vit","amp.agi","amp.dex"};
            foreach(var gate in gates){Assert.That(ResetRules.Accessible(s.Account,ResetRules.Find(gate)),Is.True);Assert.That(ResetRules.Level(s.Account,gate),Is.Zero);}
            Assert.That(ResetRules.Accessible(s.Account,ResetRules.Find("limit")),Is.False);
            Assert.That(session.Execute(f.Reset(session),purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));s=f.Reload(session.CaptureAtSafePoint());
            foreach(var gate in gates){Assert.That(ResetRules.Accessible(s.Account,ResetRules.Find(gate)),Is.True);Assert.That(ResetRules.Level(s.Account,gate),Is.Zero);}
        }
        [Test] public void C002ThirdClaimOnlyOpensEquipmentAndHasNoVitalityOrFreeLevel()
        {
            var s=f.State();s.Account.CollectionCounters[Id("C002")]=100;s.Account.CollectionClaims[Id("C002")]=2;
            var before=CollectionRules.FactorNumber(s.Account,CollectionBonus.Vitality);var session=f.Binding.CreateSession(s);
            Assert.That(session.Execute(new ClaimCollectionCommand("third",s.Revision,"C002",3),purchaseBalance:f.Balance,primaryStatTransition:f.Transition).Status,Is.EqualTo(CommandStatus.Applied));
            s=f.Reload(session.CaptureAtSafePoint());Assert.That(CollectionRules.FactorNumber(s.Account,CollectionBonus.Vitality),Is.EqualTo(before));Assert.That(CollectionRules.PortableEquipUnlocked(s.Account),Is.True);
            Assert.That(ResetRules.Level(s.Account,"equipment"),Is.Zero);
        }
    }
}
