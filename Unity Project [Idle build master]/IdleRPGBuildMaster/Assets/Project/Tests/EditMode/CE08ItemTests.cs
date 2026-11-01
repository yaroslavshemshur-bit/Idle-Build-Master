using System;
using System.IO;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
using UnityEngine;
namespace IBM.Tests.EditMode
{
    public sealed class CE08ItemTests
    {
        private CE08Fixture f;
        private static ContentId Id(string s)=>CE08Fixture.Id(s);
        private static GameNumber N(long n)=>CE08Fixture.N(n);
        [SetUp] public void Setup()=>f=new CE08Fixture();
        [TearDown] public void Cleanup()=>f.Dispose();
        private byte[] Encode(GameState s)=>new UnityJsonSaveCodec().Encode(s,f.Catalog);
        private GameState Reload(GameState s){var bytes=Encode(s);var loaded=new UnityJsonSaveCodec().Decode(bytes,f.Catalog,f.Versions);Assert.That(Encode(loaded),Is.EqualTo(bytes));return loaded;}
        private CommandResult Equip(GameSession session,ulong id,string op="equip")=>session.Execute(CE08Fixture.Decide(session,id,false,op),equipmentTransition:f.Transition,purchaseBalance:f.Balance);
        [TestCase("I002","quarry-sigil","Accessory")][TestCase("I003","scout-charm","Accessory")][TestCase("I004","warden-heart","Chest")]
        public void StagedDefinitionCompilesByApprovedIdAndCarriesRuEnText(string id,string runtime,string slot)
        {
            var fragment=f.Fragments.Single(x=>x.approvedId==id);Assert.That(fragment.contentId,Is.EqualTo(runtime));Assert.That(fragment.section,Is.EqualTo(id));Assert.That(fragment.sourceContract,Is.EqualTo("Docs/Content/Items.md"));
            var item=f.Catalog.Items[Id(runtime)];Assert.That(item.Slot,Is.EqualTo(slot));Assert.That(item.EffectIds.Select(x=>x.Value),Is.EqualTo(fragment.item.effectIds));
            Assert.That(fragment.source.proceduralAffixes,Is.False);Assert.That(fragment.source.independentFromProcedural,Is.True);Assert.That(fragment.source.chance,Is.EqualTo(.05));
            Assert.That(fragment.localization.ru.name,Is.Not.Empty);Assert.That(fragment.localization.en.name,Is.Not.Empty);Assert.That(fragment.localization.ru.description,Is.Not.Empty);Assert.That(fragment.localization.en.description,Is.Not.Empty);
            foreach(var effect in item.EffectIds)EffectCapabilities.Validate(f.Catalog.Effects[effect]);
        }
        [TestCase("P008",10)][TestCase("P015",5)]
        public void I002ConvertsFullyResolvedDexterityBeforeReceivingMaxDamageMultipliers(string power,long factor)
        {
            var s=f.State("P003",power);CE08Fixture.Set(s.Run,"Exp",N(100000));CE06Fixture.Primary(s,PrimaryStatKind.Dexterity,10);
            s.Run.Inventory.Add(new ItemInstanceState{InstanceId=1,DefinitionId=Id("procedural-weapon"),ItemLevel=50,Procedural=true,Rarity=ItemRarity.Common,AffixIds=new[]{Id("affix.dexterity")},SourceLocationId=Id("location-02")});s.Run.EquippedItems["Weapon"]=1;s.Run.NextItemSequence=2;
            var baseline=f.Hero.Resolve(s);var dex=f.Hero.ResolvePrimary(s.Run,s.Combat,PrimaryStatKind.Dexterity);Assert.That(dex,Is.EqualTo(N(200)));
            CE08Fixture.Pending(s,"quarry-sigil",2,1);var session=new GameSession(s,f.Catalog);Assert.That(Equip(session,2).Status,Is.EqualTo(CommandStatus.Applied));s=Reload(session.CaptureAtSafePoint());
            Assert.That(f.Hero.Resolve(s).MaxDamage,Is.EqualTo(baseline.MaxDamage.Add(dex.Multiply(N(2*factor)))));
            s.Run.Inventory.Single(x=>x.InstanceId==2).ItemLevel=999;Assert.That(f.Hero.Resolve(s).MaxDamage,Is.EqualTo(baseline.MaxDamage.Add(dex.Multiply(N(2*factor)))));
            CE06Fixture.Primary(s,PrimaryStatKind.Dexterity,20);Assert.That(f.Hero.ResolvePrimary(s.Run,s.Combat,PrimaryStatKind.Dexterity),Is.EqualTo(N(300)));Assert.That(f.Hero.Resolve(s).MaxDamage.CompareTo(baseline.MaxDamage.Add(dex.Multiply(N(2*factor)))),Is.GreaterThan(0));
        }
        [Test] public void I003ResolvedAccuracyFeedsP017ConversionAndEvasionMultiplier()
        {
            var s=f.State("P017");var baseline=f.Hero.Resolve(s);CE08Fixture.Pending(s,"scout-charm",1,200,"location-03");var session=new GameSession(s,f.Catalog);Assert.That(Equip(session,1).Status,Is.EqualTo(CommandStatus.Applied));s=Reload(session.CaptureAtSafePoint());var stats=f.Hero.Resolve(s);
            Assert.That(stats.Accuracy,Is.EqualTo(baseline.Accuracy.Multiply(N(2))));Assert.That(stats.Evasion,Is.EqualTo(baseline.Evasion.Multiply(N(2))));Assert.That(stats.MinDamage,Is.EqualTo(GameNumber.Parse("55","-1").Add(stats.Accuracy.Multiply(GameNumber.Parse("2","-1")))));
        }
        [TestCase("quarry-sigil","scout-charm")][TestCase("scout-charm","quarry-sigil")][TestCase("hobgoblin-bulwark","quarry-sigil")]
        public void AccessoryReplacementDestroysOldInstanceWithoutSaleAndCannotStack(string old,string next)
        {
            var s=f.State();CE08Fixture.Pending(s,old,1);var session=new GameSession(s,f.Catalog);Assert.That(Equip(session,1,"first").Status,Is.EqualTo(CommandStatus.Applied));s=session.CaptureAtSafePoint();CE08Fixture.Pending(s,next,2,190,"location-03");session=new GameSession(s,f.Catalog);var exp=s.Run.Exp;
            Assert.That(Equip(session,2,"replace").Status,Is.EqualTo(CommandStatus.Applied));s=Reload(session.CaptureAtSafePoint());Assert.That(s.Run.EquippedItems["Accessory"],Is.EqualTo(2));Assert.That(s.Run.Inventory.Any(x=>x.InstanceId==1),Is.False);Assert.That(s.Run.Exp,Is.EqualTo(exp));
            Assert.That(s.Run.EquippedItems.Count,Is.EqualTo(1));Assert.That(s.Run.PendingEquipment,Is.Empty);
            var baseline=f.Hero.Resolve(f.State());var stats=f.Hero.Resolve(s);Assert.That(stats.Accuracy,Is.EqualTo(next=="scout-charm"?baseline.Accuracy.Multiply(N(2)):baseline.Accuracy));
            Assert.That(stats.MaxDamage,Is.EqualTo(next=="quarry-sigil"?baseline.MaxDamage.Add(N(2)):baseline.MaxDamage));
        }
        [Test] public void I004EquipAndReplacePreserveLiveHpPercentageAndRegenAnchors()
        {
            var s=f.Stage8(4);var hero=s.Combat.Actors.Single(x=>x.IsHero);hero.Hp=hero.MaxHp.Divide(N(4));hero.RegenAnchorHp=hero.Hp;var baseline=f.Hero.Resolve(s);var time=s.Combat.Time;var nextAttack=hero.NextAttackAt;
            CE08Fixture.Pending(s,"warden-heart",1,260,"location-04");var session=new GameSession(s,f.Catalog);Assert.That(Equip(session,1).Status,Is.EqualTo(CommandStatus.Applied));s=Reload(session.CaptureAtSafePoint());hero=s.Combat.Actors.Single(x=>x.IsHero);
            Assert.That(hero.MaxHp,Is.EqualTo(baseline.MaxHp.Multiply(GameNumber.Parse("15","-1"))));Assert.That(hero.Hp,Is.EqualTo(hero.MaxHp.Divide(N(4))));Assert.That(f.Hero.Resolve(s).RegenPerSecond,Is.EqualTo(baseline.RegenPerSecond.Multiply(N(2))));Assert.That(hero.RegenAnchorHp,Is.EqualTo(hero.Hp));Assert.That(hero.RegenAnchorAt,Is.EqualTo(time));Assert.That(hero.NextAttackAt,Is.EqualTo(nextAttack));
            CE08Fixture.Pending(s,"procedural-chest",2,10,"location-04");var replacement=s.Run.Inventory.Single(x=>x.InstanceId==2);replacement.Procedural=true;replacement.Rarity=ItemRarity.Common;replacement.AffixIds=new[]{Id("affix.strength")};session=new GameSession(s,f.Catalog);
            Assert.That(Equip(session,2,"remove-heart").Status,Is.EqualTo(CommandStatus.Applied));s=Reload(session.CaptureAtSafePoint());hero=s.Combat.Actors.Single(x=>x.IsHero);Assert.That(hero.MaxHp,Is.EqualTo(baseline.MaxHp));Assert.That(hero.Hp,Is.EqualTo(baseline.MaxHp.Divide(N(4))));Assert.That(f.Hero.Resolve(s).RegenPerSecond,Is.EqualTo(baseline.RegenPerSecond));Assert.That(s.Run.Inventory.Any(x=>x.InstanceId==1),Is.False);
        }
        [TestCase("quarry-sigil")][TestCase("scout-charm")][TestCase("warden-heart")]
        public void CollectionDiscoveryDoesNotEquipOrActivatePhysicalFixedEffects(string item)
        {
            var s=f.State();var fragment=f.Fragments.Single(x=>x.contentId==item);s.Account.CollectionCounters[Id(fragment.source.collectionId)]=1;var before=f.Hero.Resolve(s);CE08Fixture.Pending(s,item,1);var after=f.Hero.Resolve(s);
            Assert.That(after.MaxDamage,Is.EqualTo(before.MaxDamage));Assert.That(after.MaxHp,Is.EqualTo(before.MaxHp));Assert.That(after.Accuracy,Is.EqualTo(before.Accuracy));Assert.That(s.Run.EquippedItems,Is.Empty);Reload(s);
        }
        [Test] public void I001DefinitionAndBlockConversionRemainUnchanged()
        {
            var s=f.State("P018");var baseline=f.Hero.Resolve(s);CE08Fixture.Pending(s,"hobgoblin-bulwark",1,99,"location-01");var session=new GameSession(s,f.Catalog);Assert.That(Equip(session,1).Status,Is.EqualTo(CommandStatus.Applied));var stats=f.Hero.Resolve(Reload(session.CaptureAtSafePoint()));
            Assert.That(stats.MaxDamage,Is.EqualTo(baseline.MaxDamage.Add(baseline.Block.Multiply(GameNumber.Parse("5","-1")))));Assert.That(f.Catalog.Items[Id("hobgoblin-bulwark")].Slot,Is.EqualTo("Accessory"));
        }
        [Test] public void ActualCompilerRecordsHashWithFourNamedDefinitions()
        {
            Assert.That(f.Catalog.Locations.Count,Is.EqualTo(4));Assert.That(f.Catalog.Powers.Count,Is.EqualTo(25));Assert.That(f.Catalog.Effects.Count,Is.EqualTo(55));Assert.That(f.Catalog.Items.Count,Is.EqualTo(10));
            var folder=Path.Combine(CE05Fixture.Repository,"Docs/ContentExpansion/Evidence/CE08");Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"compiled-fixture.json"),JsonUtility.ToJson(new Evidence{mechanicalHash=f.Catalog.MechanicalHash,balanceHash=f.Balance.MechanicalHash,ce04Feature="97f25db1dc7b9b0d969605a2cf01cb852092e34b",ce07Feature="92d4125361985339b936ca159d7e3b8bee95d8ab",locations=f.Catalog.Locations.Count,items=f.Catalog.Items.Count,effects=f.Catalog.Effects.Count,rewardProfiles=f.Catalog.RewardProfiles.Count},true));
        }
        [Serializable] public sealed class Evidence{public string mechanicalHash,balanceHash,ce04Feature,ce07Feature;public int locations,items,effects,rewardProfiles;}
    }
}
