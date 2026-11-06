using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class LootShopRecoveryTests
    {
        BalanceCatalog balance; ContentCatalog content;
        [SetUp] public void Setup(){balance=R10Fixture.Balance();content=R10Fixture.Content(balance);}
        GameState State(){var s=R10Fixture.State(content,GameNumber.Zero);s.Account.Rewards.Balance=300;return s;}
        GameSession Bought()
        {
            var s=new GameSession(State(),content);
            Assert.That(s.Execute(new PurchaseShopCommand("buy",s.ReadView().Revision,s.QuoteShop("auto-sell"))).Status,Is.EqualTo(CommandStatus.Applied));
            return s;
        }
        sealed class Draw:IRandomStream
        {
            readonly uint index;readonly double value;
            public Draw(uint index=0,double value=.999999){this.index=index;this.value=value;}
            public uint NextUInt32()=>index;
            public uint NextBounded(uint bound)=>index%bound;
            public double NextUnitDouble()=>value;
        }
        ItemInstanceState Unique(int level,uint index=0)=>new ProceduralGearGenerator(content,balance).Generate(new ContentId("procedural-head"),
            new RewardRollDefinition(new ContentId("location-01.procedural"),1,1,level,true,new double[]{0,0,0,0,0,0,1}),new Draw(index));
        [Test] public void PurchaseThresholdRollbackReloadAndReset()
        {
            var s=Bought();Assert.That(s.ReadRewards().Balance,Is.Zero);
            Assert.That(s.Execute(new PurchaseShopCommand("buy-again",s.ReadView().Revision,s.QuoteShop("auto-sell"))).Status,Is.EqualTo(CommandStatus.Rejected));
            var set=new SetAutoSellLevelCommand("threshold",s.ReadView().Revision,10);
            Assert.Throws<IOException>(()=>s.ExecutePersisted(set,_=>throw new IOException(),balance));
            Assert.That(s.ReadShop().AutoSellBelowLevel,Is.Zero);
            Assert.That(s.Execute(set).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(s.Execute(set).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            Assert.That(s.Execute(new SetAutoSellLevelCommand("negative",s.ReadView().Revision,-1)).Status,Is.EqualTo(CommandStatus.Rejected));
            var codec=new UnityJsonSaveCodec();var state=codec.Decode(codec.Encode(s.CaptureAtSafePoint(),content),content,R10Fixture.Versions);
            R10Fixture.Set(state.Account,"ResetUnlocked",true);R10Fixture.Set(state.Run,"HighestResetDepth",50);
            s=new GameSession(state,content);var q=s.ReadResetPreparation(balance);
            Assert.That(s.Execute(new ConfirmResetCommand("reset",s.ReadView().Revision,q.RunId,q.ContextId,Array.Empty<ContentId>(),"next",42,DateTime.UtcNow),purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.Applied));
            state=codec.Decode(codec.Encode(s.CaptureAtSafePoint(),content),content,R10Fixture.Versions);
            Assert.That(state.Account.Shop.AutoSell,Is.EqualTo(1));Assert.That(state.Account.Shop.AutoSellBelowLevel,Is.EqualTo(10));
        }
        [Test] public void UnownedUpgradeAndInsufficientCrystalsCannotEnableSales()
        {
            var state=State();state.Account.Rewards.Balance=299;var s=new GameSession(state,content);
            Assert.That(s.Execute(new SetAutoSellLevelCommand("set",0,10)).Status,Is.EqualTo(CommandStatus.Rejected));
            Assert.That(s.Execute(new PurchaseShopCommand("buy",0,s.QuoteShop("auto-sell"))).Reason,Is.EqualTo("InsufficientCrystals"));
            Assert.That(s.ReadRewards().Balance,Is.EqualTo(299));Assert.That(s.ReadShop().AutoSell,Is.Zero);
        }
        sealed class Rewards:IEncounterRewardPolicy
        {
            readonly ItemInstanceState[] items;public Rewards(params ItemInstanceState[] items){this.items=items;}
            public EncounterRewardPlan Resolve(EncounterDefinition e,GameState s,IRandomStream random)=>new EncounterRewardPlan(GameNumber.One,items);
        }
        [Test] public void OnlineSaleIncludesUniqueCreditsDiscoveryAndKeepsBoundary()
        {
            var state=Bought().CaptureAtSafePoint();state.Account.Shop.AutoSellBelowLevel=10;
            var combat=new CatalogEncounterFactory(content,balance,0,1).Prepare(state).Combat;
            foreach(var a in combat.Actors)if(!a.IsHero){a.Hp=GameNumber.Zero;a.Life=ActorLifeState.Dead;}
            R10Fixture.Set(combat,"Active",false);
            state=new GameState(state.Account,state.Run,combat,state.Versions,state.Random,state.Offline);
            var sold=Unique(9);var s=new GameSession(state,content);var reward=new Rewards(sold,Unique(10),Unique(11));
            Assert.That(s.ResolveEncounterClear(reward).Applied,Is.True);
            var after=s.CaptureAtSafePoint();Assert.That(after.Run.Exp,Is.EqualTo(GameNumber.FromInt64(10)));
            Assert.That(after.Run.Inventory.Select(i=>i.ItemLevel),Is.EqualTo(new[]{10,11}));Assert.That(after.Run.PendingEquipment.Count,Is.EqualTo(2));
            var track=CollectionRules.All.Single(c=>c.Unique&&c.ItemId==sold.DefinitionId.Value);
            Assert.That(CollectionRules.Counter(after.Account,track.Id),Is.EqualTo(1));
            Assert.That(s.ResolveEncounterClear(reward).Applied,Is.False);
            new UnityJsonSaveCodec().Decode(new UnityJsonSaveCodec().Encode(after,content),content,R10Fixture.Versions);
        }
        [Test] public void OfflineSalePaysOnceAndZeroDisablesIt()
        {
            var state=Bought().CaptureAtSafePoint();state.Account.Shop.AutoSellBelowLevel=10;
            var offer=new OfflineRewardOffer{Sequence=1,SettlementId="offer",RunId=state.Run.RunId,AppliedCapSeconds=10800,Exp=GameNumber.FromInt64(50)};
            var batch=new OfflineRewardBatch{StageId=content.StartingStageId,Clears=1};batch.Items.Add(Unique(9));batch.Items.Add(Unique(10));offer.Batches.Add(batch);
            state.Account.Advertisements.SettlementSequence=1;state.Account.Advertisements.Offer=offer;
            var s=new GameSession(state,content);var claim=new ClaimOfflineRewardCommand("claim",s.ReadView().Revision,1);
            Assert.That(s.Execute(claim).Status,Is.EqualTo(CommandStatus.Applied));Assert.That(s.Execute(claim).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            Assert.That(s.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.FromInt64(59)));Assert.That(s.CaptureAtSafePoint().Run.Inventory.Count,Is.EqualTo(1));
            Assert.That(s.Execute(new SetAutoSellLevelCommand("off",s.ReadView().Revision,0)).Status,Is.EqualTo(CommandStatus.Applied));
            state=s.CaptureAtSafePoint();offer.Sequence=2;offer.SettlementId="second";state.Account.Advertisements.SettlementSequence=2;state.Account.Advertisements.Offer=offer;
            s=new GameSession(state,content);Assert.That(s.Execute(new ClaimOfflineRewardCommand("claim2",s.ReadView().Revision,2)).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(s.CaptureAtSafePoint().Run.Inventory.Count,Is.EqualTo(3));Assert.That(s.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.FromInt64(109)));
        }
        [Test] public void EveryEncounterOffersUniqueAtRedWeightAndEveryUniqueIsReachable()
        {
            foreach(var encounter in content.Encounters.Values)
            {
                Assert.That(content.RewardProfiles.ContainsKey(encounter.Id),Is.True,encounter.Id.Value);
                var rolls=content.RewardProfiles[encounter.Id].Rolls;
                Assert.That(rolls.Count,Is.EqualTo(1),encounter.Id.Value);
                var roll=rolls[0];Assert.That(roll.Chance,Is.GreaterThan(0));Assert.That(roll.RarityWeights.Count,Is.EqualTo(7));
                Assert.That(roll.RarityWeights[6],Is.EqualTo(roll.RarityWeights[5]).And.GreaterThan(0));
                Assert.That(content.LootTables[roll.LootTableId].Entries.All(e=>!CollectionRules.IsNamedItem(e.ItemId)),Is.True);
            }
            var pool=content.Items.Keys.Where(CollectionRules.IsNamedItem).OrderBy(x=>x).ToArray();Assert.That(pool.Length,Is.EqualTo(16));
            for(uint i=0;i<pool.Length;i++){var item=Unique(1,i);Assert.That(item.DefinitionId,Is.EqualTo(pool[i]));Assert.That(item.Rarity,Is.EqualTo(ItemRarity.Unique));Assert.That(item.AffixIds.Length,Is.EqualTo(3));}
            var normal=new ProceduralGearGenerator(content,balance).Generate(new ContentId("procedural-head"),new RewardRollDefinition(new ContentId("location-01.procedural"),1,1,1,true,new double[]{0,0,0,0,0,1,1}),new Draw(value:.25));
            Assert.That(normal.Rarity,Is.EqualTo(ItemRarity.Godlike));
        }
        [Test] public void StartingReviveIsUnderTenSecondsButVitalityCanMakeItLonger()
        {
            var state=State();var provider=new CatalogHeroStatSnapshotProvider(content,balance);var stats=provider.Resolve(state);
            Assert.That(balance.Require(new ContentId("combat.hero.regen.base"),BalanceValueKind.Number).Number,Is.EqualTo(GameNumber.FromInt64(2)));
            Assert.That(stats.MaxHp.Divide(CombatMath.DeathRegenerationPerSecond(stats,balance)).ToBoundedDouble(),Is.LessThanOrEqualTo(10));
            state.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Vitality)]=100;
            stats=provider.Resolve(state);Assert.That(stats.MaxHp.Divide(CombatMath.DeathRegenerationPerSecond(stats,balance)).ToBoundedDouble(),Is.GreaterThan(10));
        }
        [Serializable] sealed class Envelope{public string formatId;public int schemaVersion;public string payloadChecksum,payloadJson;}
        [Test] public void ExactPredecessorRetainsProgressAndOtherHashesAreRejected()
        {
            var codec=new UnityJsonSaveCodec();var state=State();state.Run.Inventory.Add(Unique(20));state.Run.Inventory[0].Rarity=ItemRarity.Godlike;state.Run.Inventory[0].InstanceId=1;state.Run.NextItemSequence=2;
            var envelope=JsonUtility.FromJson<Envelope>(Encoding.UTF8.GetString(codec.Encode(state,content)));
            var dto=JsonUtility.FromJson<GameSnapshotDto>(envelope.payloadJson);
            byte[] Bytes(string hash)
            {
                dto.mechanicalHash=hash;envelope.payloadJson=JsonUtility.ToJson(dto);
                using(var sha=SHA256.Create())envelope.payloadChecksum=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(envelope.payloadJson))).Replace("-","").ToLowerInvariant();
                return Encoding.UTF8.GetBytes(JsonUtility.ToJson(envelope));
            }
            var restored=codec.Decode(Bytes("c464c305b8d063a61fd881bac7a520a6e0ba452ecd31456a58c72c860f74a327"),content,R10Fixture.Versions);
            Assert.That(restored.Account.Rewards.Balance,Is.EqualTo(300));Assert.That(restored.Run.Inventory.Count,Is.EqualTo(1));
            Assert.Throws<IncompatibleSaveException>(()=>codec.Decode(Bytes(new string('0',64)),content,R10Fixture.Versions));
        }
    }
}
