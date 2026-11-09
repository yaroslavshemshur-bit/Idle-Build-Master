using System;
using System.IO;
using System.Linq;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class CE12ProductionTests
    {
        CE12Fixture f;
        static ContentId Id(string s)=>CE12Fixture.Id(s);
        [SetUp] public void Setup()=>f=new CE12Fixture();
        [Test] public void LoadedProductionCatalogHasCompleteUniqueGraphAndExactStamp()
        {
            Assert.That(AssetDatabase.GetAssetPath(f.Asset),Is.EqualTo(CE12PublicationTests.AssetPath));
            Assert.That(f.Catalog.Locations.Count,Is.EqualTo(8));Assert.That(f.Catalog.Stages.Count,Is.EqualTo(88));Assert.That(f.Catalog.Stages.Values.Count(s=>s.IsBossStage),Is.EqualTo(8));
            Assert.That(f.Catalog.Encounters.Count,Is.EqualTo(808));Assert.That(f.Catalog.RewardProfiles.Count,Is.EqualTo(808));Assert.That(f.Catalog.BossCycles.Count,Is.EqualTo(8));
            Assert.That(f.Catalog.Powers.Keys.Select(x=>x.Value),Is.EquivalentTo("P001 P002 P003 P004 P005 P006 P007 P008 P009 P010 P011 P012 P013 P014 P015 P016 P017 P018 P019 P020 P021 P022 P023 P024 P025 A01 A02 A03 N01 N02 N03 N04 N06 N07 N08 N09 N10 N11 N12 N13 N15 N16 N17 N18 N19 N20 N21 N25 N28 N30 N31 N32 N35 N37 N39 N40 N42 N44 N47 N48 N49 N51 N52 N53 N54 N55 N56 N57 N58 N59 N60 N61 N63 N64 N66 N67 N68 N69".Split(' ')));
            Assert.That(f.Catalog.Items.Keys.Count(x=>!x.Value.StartsWith("procedural-",StringComparison.Ordinal)),Is.EqualTo(16));
            Assert.That(f.Catalog.Effects.Count,Is.EqualTo(f.Asset.effects.Length));Assert.That(f.Catalog.Enemies.Values.All(e=>e.Primary.HasValue),Is.True,"All production enemies support primary debuffs");
            Assert.That(f.Versions,Is.EqualTo(new VersionStamp(GameSnapshotDto.CurrentSchemaVersion,4,2,1,"content-expansion-v1")));Assert.That(f.Asset.schemaVersion,Is.EqualTo(1));Assert.That(CollectionRules.Version,Is.EqualTo(3));
            foreach(var e in f.Catalog.Effects.Values)EffectCapabilities.Validate(e);
            new WeightedPowerOfferPolicy(f.Catalog,f.Balance);new StatAchievementUnlockPolicy(f.Catalog,f.Balance,true);
            Assert.That(f.Catalog.Powers.Keys.Any(x=>x.Value.StartsWith("fixture.",StringComparison.Ordinal)),Is.False);
            CE12PublicationTests.Write("Compiled-Catalog-100.json",new Compiled{mechanicalHash=f.Catalog.MechanicalHash,balanceHash=f.Balance.MechanicalHash,resetTuningHash=f.Binding.ResetTuning.Hash,locations=f.Catalog.Locations.Count,stages=f.Catalog.Stages.Count,encounters=f.Catalog.Encounters.Count,enemies=f.Catalog.Enemies.Count,effects=f.Catalog.Effects.Count,powers=f.Catalog.Powers.Count,items=f.Catalog.Items.Count,rewardProfiles=f.Catalog.RewardProfiles.Count});
        }
        [TestCase("rare",.30,ItemRarity.Rare)][TestCase("epic",.45,ItemRarity.Epic)][TestCase("legendary",.60,ItemRarity.Legendary)]
        public void PurchasedLootWeightChangesTheRealRarityDraw(string id,double draw,ItemRarity expected)
        {
            var state=f.State();state.Account.Rewards.Balance=2000;
            var session=f.Binding.CreateSession(state);var quote=session.QuoteShop(id);
            Assert.That(session.Execute(new PurchaseShopCommand("weight",0,quote)).Status,Is.EqualTo(CommandStatus.Applied));
            var roll=new RewardRollDefinition(Id("test-loot"),1,1,1,true,new[]{1d,1,1,1,1,1});
            var gear=new ProceduralGearGenerator(f.Catalog,f.Balance);
            var baseline=gear.Generate(Id("procedural-weapon"),roll,new FixedDraw(draw));
            var after=gear.Generate(Id("procedural-weapon"),roll,new FixedDraw(draw),f.Reload(session.CaptureAtSafePoint()).Account.Shop);
            Assert.That(after.Rarity,Is.EqualTo(expected));Assert.That(after.Rarity,Is.Not.EqualTo(baseline.Rarity));
        }
        sealed class FixedDraw:IRandomStream
        {
            readonly double unit;
            public FixedDraw(double unit){this.unit=unit;}
            public uint NextUInt32()=>0;
            public uint NextBounded(uint bound)=>0;
            public double NextUnitDouble()=>unit;
        }
        [Test] public void DisabledAppearanceCannotBePurchasedOrAffectTheBattlePaletteAndResetEchoUsesRecordedBest()
        {
            var state=f.State();state.Account.Rewards.Balance=1000;
            var session=f.Binding.CreateSession(state);
            Assert.That(session.QuoteShop("instant-reset").Unlocked,Is.False);
            var dye=session.QuoteShop("appearance");
            Assert.That(dye.Unlocked,Is.False);
            Assert.That(dye.Before,Is.EqualTo("0"));Assert.That(dye.After,Is.EqualTo("0"));
            Assert.That(session.Execute(new PurchaseShopCommand("dye",0,dye)).Reason,Is.EqualTo("ShopDisabled"));
            Assert.That(session.ReadRewards().Balance,Is.EqualTo(1000));
            var rare=session.QuoteShop("rare");
            Assert.That(session.Execute(new PurchaseShopCommand("rare",session.ReadView().Revision,rare)).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.ReadRewards().Balance,Is.EqualTo(900));
            state=f.Reload(session.CaptureAtSafePoint());state.Account.Shop.Appearance=4;
            session=f.Binding.CreateSession(state);
            Assert.That(session.ReadHeroScreen(f.Balance,1).Appearance,Is.Zero);
            state=f.Reload(session.CaptureAtSafePoint());
            state.Account.Shop.BestResetReward=CE12Fixture.N(400);
            session=f.Binding.CreateSession(state);
            var quote=session.QuoteShop("instant-reset");
            Assert.That(quote.Unlocked,Is.True);Assert.That(quote.ResetAward,Is.EqualTo(CE12Fixture.N(400)));
            Assert.That(session.Execute(new PurchaseShopCommand("echo",state.Revision,quote)).Status,Is.EqualTo(CommandStatus.Applied));
            state=f.Reload(session.CaptureAtSafePoint());Assert.That(state.Account.Shop.InstantReset,Is.EqualTo(1));
            Assert.That(state.Account.Shop.Rare,Is.EqualTo(1));
            Assert.That(state.Account.ResetPoints,Is.EqualTo(CE12Fixture.N(400)));Assert.That(state.Account.Rewards.Balance,Is.EqualTo(700));
        }
        [TestCase("P001")][TestCase("P025")]
        public void RecallOnlyConsumesOffersContainingTheLastChosenPower(string previous)
        {
            var state=f.State();state.Account.Shop.AutoPower=1;state.Account.Shop.LastPower=previous;
            state.Account.UnlockedPowers.Add(Id(previous));
            var mark=Id("location-01.starter-choice");
            state.Run.TriggeredMilestones.Add(mark);state.Run.PendingPowerChoiceMilestones.Add(mark);
            var preview=f.Reload(state);preview.Account.Shop.AutoPower=0;
            var previewSession=f.Binding.CreateSession(preview);
            var sampled=previewSession.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(f.Catalog,f.Balance));
            bool repeats=sampled.Options.Contains(Id(previous));
            var session=f.Binding.CreateSession(state);
            f.Loop(session).Advance(SimDuration.FromSeconds(0));
            var result=f.Reload(session.CaptureAtSafePoint());
            Assert.That(result.Run.OwnedPowers.Contains(Id(previous)),Is.EqualTo(repeats));
            Assert.That(result.Run.PendingPowerOffer.Count==0,Is.EqualTo(repeats));
        }

        [Test] public void PriorShopAndCollectionReceiptsSurviveMissingExpansionFields()
        {
            var original=f.State();
            original.Account.CollectionCounters.Add(Id("C001"),10);
            original.Account.CollectionClaims.Add(Id("C001"),1);
            original.Account.Rewards.CollectionTiers=1;original.Account.Rewards.PaidCollections=1;
            original.Account.Rewards.Balance=173;original.Account.Shop.Strength=2;
            var dto=GameSnapshotDto.FromState(original,f.Catalog.MechanicalHash);
            // Old shop payloads lack these fields. Missing optional numeric fields deserialize to zero.
            dto.shop.bestResetCoefficient=null;dto.shop.bestResetExponent=null;dto.shop.lastPower=null;
            var restored=f.Reload(dto.ToState(f.Catalog,f.Versions));
            Assert.That(restored.Account.Shop.Strength,Is.EqualTo(2));
            Assert.That(restored.Account.Shop.AutoPower,Is.Zero);
            Assert.That(restored.Account.Shop.InstantReset,Is.Zero);
            Assert.That(restored.Account.Shop.BestResetReward.IsZero,Is.True);
            Assert.That(restored.Account.Rewards.Balance,Is.EqualTo(173));
            Assert.That(restored.Account.Rewards.CollectionTiers,Is.EqualTo(1));
            Assert.That(CollectionRules.Claimed(restored.Account,"C001"),Is.EqualTo(1));
            Assert.That(CollectionRules.Claimed(restored.Account,"C012"),Is.Zero);
            Assert.That(CollectionRules.Counter(restored.Account,"C012"),Is.EqualTo(3));
        }

        [Test] public void TakingVitalityPowerBetweenBattlesUpdatesRetainedHeroBeforeSaving()
        {
            var state=f.Cleared(f.Prepare(f.State()));
            var offer=Id("location-01.normal-choice");var bearThunder=Id("N03");
            state.Account.UnlockedPowers.Add(bearThunder);
            state.Run.TriggeredMilestones.Add(offer);state.Run.PendingPowerChoiceMilestones.Add(offer);
            CE12Fixture.Set(state.Run,"ActivePowerOfferMilestoneId",offer);state.Run.PendingPowerOffer.Add(bearThunder);
            var session=f.Binding.CreateSession(state);
            var before=state.Combat.Actors.Single(a=>a.IsHero).MaxHp;
            var choice=new ChoosePowerCommand("bear",state.Revision,bearThunder);
            Assert.That(session.Execute(choice,f.Transition).Status,Is.EqualTo(CommandStatus.Applied));
            var restored=f.Reload(session.CaptureAtSafePoint());
            var hp=restored.Combat.Actors.Single(a=>a.IsHero).MaxHp;
            Assert.That(hp,Is.EqualTo(f.Hero.Resolve(restored).MaxHp));
            Assert.That(hp.CompareTo(before),Is.GreaterThan(0));
        }

        [Test] public void Location01StageAndEnemyIdentityAndBothAssetGuidsSurviveExpansion()
        {
            var p=JsonUtility.FromJson<CE12PublicationTests.Publication>(File.ReadAllText(Path.Combine(CE12PublicationTests.Evidence,"Publication.json")));
            Assert.That(p.location01HashBefore,Is.EqualTo(p.location01HashAfter));
            var expected=UnityEngine.Object.Instantiate(f.Asset);
            try{
                JsonUtility.FromJsonOverwrite(File.ReadAllText(Path.Combine(ThreeEnemyFormationTests.Evidence,"before-catalog.json")),expected);
                ThreeEnemyCatalog.Apply(expected);
                Assert.That(f.Asset.locations.Single(x=>x.id=="location-01").stageIds,Is.EqualTo(expected.locations.Single(x=>x.id=="location-01").stageIds));
                Assert.That(f.Asset.stages.Where(x=>x.locationId=="location-01").Select(x=>x.id),Is.EqualTo(expected.stages.Where(x=>x.locationId=="location-01").Select(x=>x.id)));
                Assert.That(f.Asset.enemies.Where(x=>x.id.StartsWith("location-01.",StringComparison.Ordinal)).Select(x=>x.id),Is.EqualTo(expected.enemies.Where(x=>x.id.StartsWith("location-01.",StringComparison.Ordinal)).Select(x=>x.id)));
            }finally{UnityEngine.Object.DestroyImmediate(expected);}
            Assert.That(AssetDatabase.AssetPathToGUID(CE12PublicationTests.AssetPath),Is.EqualTo("593f69cea26ec0b4dad3b06095a51b0c"));Assert.That(AssetDatabase.AssetPathToGUID(CE12PublicationTests.BalancePath),Is.EqualTo("13134ef0f2259f54aac7a8793cc8a8e5"));
        }
        [TestCase(2,240)][TestCase(3,310)][TestCase(4,360)]
        public void ProductionWorldMatchesAcceptedSourceAndRealFallbackResolvers(int location,int actors)
        {
            var world=CE05Fixture.Read<CE05Fixture.World>("Docs/ContentExpansion/Fixtures/CE03/location-0"+location+".json");
            Assert.That(world.profiles.Length,Is.EqualTo(100));Assert.That(world.enemies.Length,Is.EqualTo(actors+1));
            foreach(var e in world.enemies){var actual=f.Asset.enemies.Single(x=>x.id==e.id);var expected=CE12PublicationTests.Enemy(e,f.Balance);if(e.id=="location-02.slot-010.armored-1"){expected.onHitEffectIds=new[]{"enemy.cast.slow","enemy.cast.focus"};expected.passiveEffectIds=new[]{"enemy.passive.focus","enemy.passive.guard"};expected.tags=new[]{"deflect","stun-on-hit"};}
                if(e.id=="location-02.slot-020.armored-1"){expected.onHitEffectIds=new[]{"enemy.cast.slow","enemy.cast.focus","enemy.cast.weaken"};expected.tags=new[]{"thorns"};}
                if(e.id=="location-02.quarry-overseer")expected.tags=new[]{"armored-boss"};Assert.That(JsonUtility.ToJson(actual),Is.EqualTo(JsonUtility.ToJson(expected)),e.id);}
            var source=UnityEngine.Object.Instantiate(f.Asset);
            try{
                source.encounters=world.encounters;ThreeEnemyCatalog.Apply(source);
                foreach(var e in source.encounters)Assert.That(JsonUtility.ToJson(f.Asset.encounters.Single(x=>x.id==e.id)),Is.EqualTo(JsonUtility.ToJson(e)),e.id);
            }finally{UnityEngine.Object.DestroyImmediate(source);}
            foreach(var cycle in world.bossCycles)Assert.That(JsonUtility.ToJson(f.Asset.bossCycles.Single(x=>x.id==cycle.id)),Is.EqualTo(JsonUtility.ToJson(cycle)));
            foreach(var stage in world.stages)Assert.That(f.Catalog.Stages[Id(stage.id)].EncounterIds.Select(x=>x.Value),Is.EqualTo(stage.encounterIds));
        }
        [Test] public void AllStagedPowerEffectsAndApprovedBalanceParametersArePublishedExactly()
        {
            Assert.That(f.Asset.effects.Single(x=>x.id=="P024.redirect").operation,Is.EqualTo(EffectOperation.ChargedRedirect));
            for(int i=11;i<=25;i++){
                var p=CE05Fixture.Read<CE05Fixture.Fragment>("Docs/ContentExpansion/Staging/CE"+(i<=13?"05":i<=19?"06":"07")+"/P"+i.ToString("000")+".json");
                foreach(var e in p.effects.Where(x=>x.id!="P024.redirect"))Assert.That(JsonUtility.ToJson(f.Asset.effects.Single(x=>x.id==e.id)),Is.EqualTo(JsonUtility.ToJson(CE05Fixture.ToEffect(e))));
                foreach(var b in p.balanceParameters)Assert.That(f.Balance.Require(Id(b.id),CE05Fixture.EnumValue<BalanceValueKind>(b.kind)).Number,Is.EqualTo(GameNumber.Parse(b.coefficient,b.exponent)));
            }
        }
        [TestCase("P005","P005.block-bypass",.13)][TestCase("P007","P007.block-bypass",.05)]
        [TestCase("P011","P011.bypass",.18)][TestCase("P025","P025.bypass",.13)]
        public void ProductionBypassActuallyReducesEnemyBlock(string power,string effect,double fraction)
        {
            Assert.That(f.Asset.effects.Single(e=>e.id==effect).operation,Is.EqualTo(EffectOperation.IgnoreBlock));
            var s=f.Prepare(f.State(1,power));var rng=Pcg32.Restore(1,3);var before=rng.State;var block=CE12Fixture.N(100000);
            var after=new CatalogAttackModifierPolicy(f.Catalog,s.Run).ModifyBlock(s.Combat.Actors[0],s.Combat.Actors[1],block,rng);
            var expectedRng=Pcg32.Restore(before,3);if(f.Catalog.Effects[Id(effect)].Probability<1)Assert.That(expectedRng.NextUnitDouble(),Is.LessThan(f.Catalog.Effects[Id(effect)].Probability));
            Assert.That(f.Catalog.Effects[Id(effect)].Basis,Is.EqualTo(EffectBasis.BlockAbsorption));
            Assert.That(CombatMath.PreviewBlockReduction(after,f.Balance),Is.EqualTo(.95*(1-fraction)).Within(1e-10));
            Assert.That(rng.State,Is.EqualTo(expectedRng.State));
        }
        [Test] public void ProductionP009AccuracyFiveFeedsP017ConversionWithoutBlockMultiplier()
        {
            var basic=f.State(1,"P017");var before=f.Hero.Resolve(basic);var boosted=f.State(1,"P017","P009");var after=f.Hero.Resolve(boosted);
            Assert.That(f.Asset.effects.Single(e=>e.id=="P009.accuracy").statTarget,Is.EqualTo(CombatStat.Accuracy));
            Assert.That(after.Accuracy,Is.EqualTo(before.Accuracy.Multiply(CE12Fixture.N(5))));Assert.That(after.Block,Is.EqualTo(before.Block));
            Assert.That(after.MinDamage,Is.EqualTo(before.MinDamage.Add(after.Accuracy.Subtract(before.Accuracy).Multiply(GameNumber.Parse("2","-1")))));
        }
        [TestCase(1,"hobgoblin-bulwark","goblin-warhorn")][TestCase(2,"quarry-sigil","quarry-mail")]
        [TestCase(3,"scout-charm","raider-blade")][TestCase(4,"warden-heart","citadel-greaves")]
        [TestCase(5,"amber-bough","grove-crown")][TestCase(6,"frostguard","winterstep")]
        [TestCase(7,"sunstone-edge","solar-focus")][TestCase(8,"elder-root","ruin-helm")]
        public void EveryStageBandHasIndependentNamedRarityRoll(int location,string first,string second)
        {
            for(int stage=1;stage<=10;stage++)
                foreach(var encounter in f.Catalog.Stages[Id("location-0"+location+".stage-"+stage.ToString("00"))].EncounterIds)
                {
                    var rolls=f.Catalog.RewardProfiles[encounter].Rolls;
                    var named=rolls.Single(r=>f.Catalog.LootTables[r.LootTableId].Entries.Count==1&&f.Catalog.LootTables[r.LootTableId].Entries[0].ItemId==Id(stage<=5?first:second));
                    Assert.That(named.Chance,Is.EqualTo(.05));Assert.That(named.Procedural,Is.True);
                    Assert.That(named.RarityWeights.Count,Is.EqualTo(6));
                }
        }
        [TestCase("quarry-sigil")][TestCase("scout-charm")][TestCase("warden-heart")]
        public void ProductionNamedItemEffectsUseActualEquippedInstance(string item)
        {
            var s=f.State(4,"P003","P008");var before=f.Hero.Resolve(s);var dex=f.Hero.ResolvePrimary(s.Run,s.Combat,PrimaryStatKind.Dexterity);
            CE08Fixture.Pending(s,item,1,280,"location-04");var session=new GameSession(s,f.Catalog);Assert.That(session.Execute(new ResolveEquipmentCommand("equip",s.Revision,s.Run.RunId,1,false),purchaseBalance:f.Balance,equipmentTransition:f.Transition).Status,Is.EqualTo(CommandStatus.Applied));var loaded=f.Reload(session.CaptureAtSafePoint());var after=f.Hero.Resolve(loaded);
            if(item=="quarry-sigil")Assert.That(after.MaxDamage,Is.EqualTo(before.MaxDamage.Add(dex.Multiply(CE12Fixture.N(10)))));
            if(item=="scout-charm"){Assert.That(after.Accuracy,Is.EqualTo(before.Accuracy.Multiply(CE12Fixture.N(2))));Assert.That(after.Evasion,Is.EqualTo(before.Evasion.Multiply(CE12Fixture.N(2))));}
            if(item=="warden-heart"){Assert.That(after.MaxHp,Is.EqualTo(before.MaxHp.Multiply(GameNumber.Parse("15","-1"))));Assert.That(after.RegenPerSecond,Is.EqualTo(before.RegenPerSecond.Multiply(CE12Fixture.N(2))));}
            Assert.That(CollectionRules.Counter(loaded.Account,item=="quarry-sigil"?"C006":item=="scout-charm"?"C007":"C008"),Is.Zero,"Equipping a supplied physical fixture does not manufacture discovery");
        }
        [TestCase("duplicate")][TestCase("missing-reference")][TestCase("negative-chance")][TestCase("nan-chance")][TestCase("unsupported-tuple")]
        public void FinalGraphCompilerRejectsInvalidAuthoring(string fault)
        {
            var copy=UnityEngine.Object.Instantiate(f.Asset);
            try{
                if(fault=="duplicate")copy.powers=copy.powers.Concat(new[]{copy.powers[0]}).ToArray();
                if(fault=="missing-reference")copy.encounters[0].enemyIds=new[]{"missing.enemy"};
                if(fault=="negative-chance")copy.effects[0].probability=-1;
                if(fault=="nan-chance")copy.effects[0].probability=double.NaN;
                if(fault=="unsupported-tuple")copy.effects.Single(e=>e.id=="P020.debuff").recipient=EffectRecipient.Hero;
                Assert.Catch(()=>copy.Compile(new System.Collections.Generic.HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),f.Balance));
            }finally{UnityEngine.Object.DestroyImmediate(copy);}
        }
        [Serializable] public sealed class Compiled {public string mechanicalHash,balanceHash,resetTuningHash;public int locations,stages,encounters,enemies,effects,powers,items,rewardProfiles;}
    }
}
