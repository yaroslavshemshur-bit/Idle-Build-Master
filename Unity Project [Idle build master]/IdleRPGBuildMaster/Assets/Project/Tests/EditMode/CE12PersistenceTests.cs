using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class CE12PersistenceTests
    {
        CE12Fixture f;
        string directory;
        static ContentId Id(string s)=>CE12Fixture.Id(s);
        [SetUp] public void Setup(){f=new CE12Fixture();directory=Path.GetFullPath(Path.Combine(Path.GetTempPath(),"ibm-ce12-"+Guid.NewGuid().ToString("N")));}
        [TearDown] public void Cleanup(){if(Directory.Exists(directory)&&Path.GetFileName(directory).StartsWith("ibm-ce12-",StringComparison.Ordinal))Directory.Delete(directory,true);}
        sealed class Spy : ISaveCompatibilityHandler
        {public int Calls;public bool CanTransform(GameSnapshotDto s,VersionStamp v,string h){Calls++;return true;}public GameSnapshotDto Transform(GameSnapshotDto s,VersionStamp v,string h){Calls++;throw new Exception("Strict production must never transform");}}
        [Serializable] sealed class Envelope {public string formatId,payloadChecksum,payloadJson;public int schemaVersion;}
        byte[] Mutate(byte[] bytes,Action<GameSnapshotDto> change,string format=null)
        {
            var e=JsonUtility.FromJson<Envelope>(Encoding.UTF8.GetString(bytes));var dto=JsonUtility.FromJson<GameSnapshotDto>(e.payloadJson);change(dto);e.schemaVersion=dto.schemaVersion;e.payloadJson=JsonUtility.ToJson(dto);e.payloadChecksum=CE12PublicationTests.Sha(e.payloadJson);if(format!=null)e.formatId=format;return Encoding.UTF8.GetBytes(JsonUtility.ToJson(e));
        }
        byte[] Fault(string field)
        {
            return Mutate(f.Encode(f.State()),d=>{
                switch(field){case "schema":d.schemaVersion=6;break;case "rules":d.rulesVersion=3;break;case "numeric":d.numericVersion=1;break;case "rng":d.rngVersion=2;break;case "content":d.contentVersion="first-location-v1";break;case "hash":d.mechanicalHash="wrong";break;case "collections":d.collectionRulesVersion=1;break;case "reset":d.resetTuningHash="wrong";break;}
            },field=="format"?"IBM.LocalSave.JSON.v2":null);
        }
        [TestCase("schema")][TestCase("rules")][TestCase("numeric")][TestCase("rng")][TestCase("content")]
        [TestCase("hash")][TestCase("collections")][TestCase("reset")][TestCase("format")]
        public void StrictProductionRejectsEachIncompatibilityWithoutTransformOrFileMutation(string field)
        {
            Directory.CreateDirectory(directory);var bytes=Fault(field);var file=Path.Combine(directory,"save-00000000000000000002.bin");File.WriteAllBytes(file,bytes);File.WriteAllBytes(Path.Combine(directory,"save-00000000000000000001.bin"),f.Encode(f.State()));
            var before=Files();var spy=new Spy();Assert.Throws<IncompatibleSaveException>(()=>new UnityJsonSaveCodec(spy,f.Binding.ResetTuning.Hash).Decode(bytes,f.Catalog,f.Versions));Assert.That(spy.Calls,Is.Zero);
            var saves=f.Binding.CreateSaves(new FileSaveStore(directory));Assert.That(saves.HasExistingProfile,Is.True);Assert.Throws<IncompatibleSaveException>(()=>saves.RestoreOrThrow());Assert.That(saves.RecoveryRequired,Is.True);Assert.That(Files(),Is.EqualTo(before));
        }
        Dictionary<string,string> Files()=>Directory.GetFiles(directory).ToDictionary(Path.GetFileName,p=>Convert.ToBase64String(File.ReadAllBytes(p)));
        [Test]
        public void AgilityPowersUpdatePreservesThePreviousActiveSave()
        {
            var saved = f.Prepare(f.State(2, "N03", "N72"));
            var bytes = Mutate(f.Encode(saved), dto =>
                dto.mechanicalHash = "0aaea3d4adba3f012c030bca7e59ff3191566feca07d806d0d096133491fb98b");
            var restored = f.Binding.Codec.Decode(bytes, f.Catalog, f.Versions);
            Assert.That(restored.RequiresVerifiedMigration, Is.True);
            Assert.That(restored.Combat.Active, Is.True);
            Assert.That(restored.Run.OwnedPowers, Is.EquivalentTo(saved.Run.OwnedPowers));
            Assert.That(f.Encode(restored), Is.EqualTo(f.Encode(saved)));
        }

        [Test]
        public void RetiringAPowerRejectsThePreviousCatalogWithoutMigration()
        {
            var saved=f.Prepare(f.State(1,"A01","N17","N67"));
            var bytes=Mutate(f.Encode(saved),dto=>dto.mechanicalHash="3348bd326b1e1b99bb8435fe5615b91e0ef650959731b2c80cd072192b438e2d");
            Assert.Throws<IncompatibleSaveException>(()=>f.Binding.Codec.Decode(bytes,f.Catalog,f.Versions));
        }
        [TestCase("b3539afd9ae0d614ac2e0b6d70a2142b92be324e5f1a03ae6ef083085a8095f5", TestName = "EarlyBalanceLoadsDeftHandCatalog")]
        [TestCase("4dfc30ca506f1b5b6bc14a26dad0913c2a71d91f62f95c00b2ff566a12597564", TestName = "EarlyBalanceLoadsKineticCatalog")]
        [TestCase("252aac296ef70421ab4d100eab0176c6125e0f316cf247230a281f0d6d9e55a1", TestName = "EarlyBalanceLoadsCatalogBeforeAgilityDamage")]
        public void EarlyBalanceLoadsAnActiveSaveWithAnEarlierCatalog(string previousHash)
        {
            var saved = f.Prepare(f.State(2, "N52"));
            var bytes = Mutate(f.Encode(saved), dto => dto.mechanicalHash = previousHash);
            var restored = f.Binding.Codec.Decode(bytes, f.Catalog, f.Versions);

            Assert.That(restored.RequiresVerifiedMigration, Is.True);
            Assert.That(restored.Run.OwnedPowers.Contains(Id("N52")), Is.True);
            Assert.That(restored.Combat.Effects.Any(e => e.DefinitionId.Value == EffectDefinition.KineticStrikeBuff), Is.False);
            Assert.That(f.Encode(restored), Is.EqualTo(f.Encode(saved)));
        }

        [Test]
        public void DeftHandUpdatePreservesAnActiveSaveAndTheOwnedPower()
        {
            var saved = f.Prepare(f.State(2, "N68"));
            var bytes = Mutate(f.Encode(saved), dto =>
                dto.mechanicalHash = "12d96eaa2278969a1a95e2dfbc0018feae4eda1ded25a9b23b22fc7e88472ee9");
            var restored = f.Binding.Codec.Decode(bytes, f.Catalog, f.Versions);

            Assert.That(restored.RequiresVerifiedMigration, Is.True);
            Assert.That(restored.Combat.Active, Is.True);
            Assert.That(restored.Combat.Time, Is.EqualTo(saved.Combat.Time));
            Assert.That(restored.Run.OwnedPowers.Contains(Id("N68")), Is.True);
            Assert.That(restored.Combat.Effects.Any(e => e.DefinitionId == Id("N68.focus")), Is.False);
            Assert.That(f.Encode(restored), Is.EqualTo(f.Encode(saved)));
        }

        [TestCase("missing")][TestCase("negative")]
        public void Schema7RequiresNonnegativeCumulativeDamageField(string kind)
        {
            var bytes=Mutate(f.Encode(f.State()),d=>d.cumulativeDamageTaken=kind=="missing"?null:new NumberDto{coefficient="-1",exponent="0"});
            Assert.That(()=>f.Binding.Codec.Decode(bytes,f.Catalog,f.Versions),Throws.InstanceOf<Exception>().And.Matches<Exception>(e=>e is InvalidOperationException||e is FormatException));
            var s=f.State();CE12Fixture.Set(s.Account,"CumulativeDamageTaken",CE12Fixture.N(12345));s=f.Reload(s);Assert.That(s.Account.CumulativeDamageTaken,Is.EqualTo(CE12Fixture.N(12345)));
            var session=new GameSession(f.Cleared(f.Prepare(f.BossReady(4))),f.Catalog);session.ResolveEncounterClear(f.Rewards);var after=session.CaptureAtSafePoint();CE12Fixture.Set(after.Account,"CumulativeDamageTaken",s.Account.CumulativeDamageTaken);session=new GameSession(after,f.Catalog);Assert.That(session.Execute(f.Reset(session),purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));Assert.That(f.Reload(session.CaptureAtSafePoint()).Account.CumulativeDamageTaken,Is.EqualTo(s.Account.CumulativeDamageTaken));
        }
        [Test] public void ActualStorePublishesThreeVerifiedGenerationsAndRecoversOnlyFromCorruption()
        {
            var store=new FileSaveStore(directory);var saves=f.Binding.CreateSaves(store);Assert.That(saves.HasExistingProfile,Is.False);var s=f.Prepare(f.State(2,"P013"));
            for(int i=0;i<4;i++){CE12Fixture.Set(s,"Revision",(long)i);saves.SaveSnapshot(s);}
            Assert.That(Directory.GetFiles(directory,"save-*.bin").Length,Is.EqualTo(3));Assert.That(f.Encode(f.Binding.CreateSaves(store).RestoreOrThrow()),Is.EqualTo(f.Encode(s)));
            string newest=Directory.GetFiles(directory,"save-*.bin").OrderByDescending(x=>x,StringComparer.Ordinal).First();File.WriteAllText(newest,"corrupt");var before=Files();var restored=f.Binding.CreateSaves(store).RestoreOrThrow();Assert.That(restored.Revision,Is.EqualTo(2));Assert.That(Files(),Is.EqualTo(before));
        }
        [Test] public void CorruptNewestCannotFallThroughAnIncompatibleMiddleGeneration()
        {
            Directory.CreateDirectory(directory);File.WriteAllBytes(Path.Combine(directory,"save-00000000000000000001.bin"),f.Encode(f.State()));File.WriteAllBytes(Path.Combine(directory,"save-00000000000000000002.bin"),Fault("hash"));File.WriteAllText(Path.Combine(directory,"save-00000000000000000003.bin"),"corrupt");var before=Files();Assert.Throws<IncompatibleSaveException>(()=>f.Binding.CreateSaves(new FileSaveStore(directory)).RestoreOrThrow());Assert.That(Files(),Is.EqualTo(before));
        }
        [TestCase("temporary")][TestCase("corrupt")][TestCase("mixed-profiles")]
        public void ExistingArtifactsNeverBecomeANewProfile(string kind)
        {
            Directory.CreateDirectory(directory);var s=f.State();string path=Path.Combine(directory,"save-00000000000000000001.bin");
            if(kind=="temporary")File.WriteAllText(path+".tmp-witness","unpublished");else if(kind=="corrupt")File.WriteAllText(path,"corrupt");else{
                File.WriteAllBytes(path,f.Encode(s));var account=new AccountState("other-profile");CE12Fixture.Set(account,"ResetTuningHash",f.Binding.ResetTuning.Hash);var other=new GameState(account,s.Run,s.Combat,s.Versions,s.Random,s.Offline);File.WriteAllBytes(Path.Combine(directory,"save-00000000000000000002.bin"),f.Encode(other));}
            var before=Files();var saves=f.Binding.CreateSaves(new FileSaveStore(directory));Assert.That(saves.HasExistingProfile,Is.True);Assert.Throws<SaveRecoveryRequiredException>(()=>saves.RestoreOrThrow());Assert.That(Files(),Is.EqualTo(before));
        }
        [TestCase(false)][TestCase(true)]
        public void CompletedEncounterEquipOrClaimRetainsAbsoluteHpAndRoundtripsIntoNextEncounter(bool collection)
        {
            var s=f.State(4);var stage=Id("location-04.stage-05");CE12Fixture.Set(s.Run,"SelectedStageId",stage);s.Run.StageRequiredClears[stage]=9;s.Run.StageEncounterRequirements[stage]=10;s=f.Cleared(f.Prepare(s));
            for(ulong seed=1;seed<8192;seed++){var random=SessionRandomState.Create(seed);var plan=f.Rewards.Resolve(f.Catalog.Encounters[s.Combat.EncounterId],s,Pcg32.Restore(random.Loot.State,random.Loot.Increment));if(plan.Items.Count==2){CE12Fixture.Set(s,"Random",random);break;}}
            var hero=s.Combat.Actors.Single(a=>a.IsHero);hero.Hp=hero.MaxHp.Divide(CE12Fixture.N(4));hero.RegenAnchorHp=hero.Hp;var session=new GameSession(s,f.Catalog);Assert.That(session.ResolveEncounterClear(f.Rewards).ItemsGranted.Count,Is.EqualTo(2));
            var before=f.Reload(session.CaptureAtSafePoint());var item=before.Run.Inventory.Single(i=>i.DefinitionId==Id("warden-heart"));
            if(!collection&&before.Run.PendingEquipment[0]!=item.InstanceId){var first=before.Run.PendingEquipment[0];Assert.That(session.Execute(new ResolveEquipmentCommand("resolve-first",before.Revision,before.Run.RunId,first,true),purchaseBalance:f.Balance,equipmentTransition:f.Transition).Status,Is.EqualTo(CommandStatus.Applied));before=f.Reload(session.CaptureAtSafePoint());}
            GameCommand command=collection?(GameCommand)new ClaimCollectionCommand("claim",before.Revision,"C008",1):new ResolveEquipmentCommand("equip",before.Revision,before.Run.RunId,item.InstanceId,false);
            var decision=session.Execute(command,purchaseBalance:f.Balance,equipmentTransition:f.Transition,primaryStatTransition:f.Transition);Assert.That(decision.Status,Is.EqualTo(CommandStatus.Applied),decision.Reason);var after=f.Reload(session.CaptureAtSafePoint());hero=after.Combat.Actors.Single(a=>a.IsHero);
            Assert.That(after.Combat.Active,Is.False);Assert.That(after.Combat.EncounterRewardClaimed,Is.True);Assert.That(after.Combat.Actors.Count,Is.EqualTo(before.Combat.Actors.Count));Assert.That(hero.MaxHp,Is.EqualTo(f.Hero.Resolve(after).MaxHp));Assert.That(hero.Hp,Is.EqualTo(before.Combat.Actors[0].Hp));Assert.That(hero.MaxHp.CompareTo(before.Combat.Actors[0].MaxHp),Is.GreaterThan(0));
            Assert.That(after.Combat.NextScheduleSequence,Is.EqualTo(before.Combat.NextScheduleSequence));Assert.That(after.Combat.PendingEvents,Is.EqualTo(before.Combat.PendingEvents));Assert.That(after.Combat.PausedEvents,Is.EqualTo(before.Combat.PausedEvents));Assert.That(after.Random.Combat.State,Is.EqualTo(before.Random.Combat.State));
            session=new GameSession(after,f.Catalog);var bytes=f.Encode(after);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.False);Assert.That(session.Execute(command,purchaseBalance:f.Balance,equipmentTransition:f.Transition,primaryStatTransition:f.Transition).Status,Is.EqualTo(CommandStatus.AlreadyApplied));Assert.That(f.Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
            session.BeginEncounter(new CatalogEncounterFactory(f.Catalog,f.Balance,0,3).Prepare(after).Combat);var next=f.Reload(session.CaptureAtSafePoint());Assert.That(next.Combat.Active,Is.True);Assert.That(next.Combat.Actors.Single(a=>a.IsHero).Hp,Is.EqualTo(hero.Hp));Assert.That(next.Run.NextItemSequence,Is.EqualTo(after.Run.NextItemSequence));
        }
    }
}
