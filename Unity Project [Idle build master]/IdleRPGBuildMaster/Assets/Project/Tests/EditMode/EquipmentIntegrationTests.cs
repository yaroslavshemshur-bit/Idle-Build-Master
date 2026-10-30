using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
using UnityEditor;

namespace IBM.Tests.EditMode
{
    public sealed class EquipmentIntegrationTests
    {
        ContentCatalog content;
        BalanceCatalog balance;
        VersionStamp versions;
        static readonly string[] Slots={"Weapon","Head","Chest","Gloves","Boots","Accessory"};

        [SetUp]
        public void LoadCatalogs()
        {
            balance=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
            var authored=AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
            content=authored.Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),balance);
            versions=new VersionStamp(GameSnapshotDto.CurrentSchemaVersion,1,1,Pcg32.AlgorithmVersion,authored.contentVersion);
        }
        GameSession Session(bool legacy=false)
        {
            var run=new RunState("equipment-test",content.StartingStageId);
            for(int i=0;i<Slots.Length;i++)
            {
                run.Inventory.Add(new ItemInstanceState{InstanceId=(ulong)i+1,DefinitionId=new ContentId("procedural-"+Slots[i].ToLowerInvariant()),ItemLevel=70,Procedural=true,Rarity=legacy&&i==5?ItemRarity.Godlike:ItemRarity.Common,
                    AffixIds=Enumerable.Repeat(new ContentId("affix.strength"),legacy&&i==5?3:1).ToArray()});
                run.EquippedItems[Slots[i]]=(ulong)i+1;
            }
            run.Inventory.Add(new ItemInstanceState{InstanceId=100,DefinitionId=new ContentId("procedural-weapon"),ItemLevel=140,Procedural=true,Rarity=ItemRarity.Common,AffixIds=new[]{new ContentId("affix.strength")}});
            run.Inventory.Add(new ItemInstanceState{InstanceId=101,DefinitionId=new ContentId("hobgoblin-bulwark"),ItemLevel=70});
            run.NextItemSequence=102;
            var account=new AccountState("equipment-profile");account.DiscoveredStages.Add(content.StartingStageId);
            return new GameSession(new GameState(account,run,new CombatState(),versions,SessionRandomState.Create(19),new OfflineAccountingState()),content);
        }
        [Test]
        public void ProjectionIsEquippedOnlyImmutableAndPreservesAllAffixes()
        {
            var session=Session(true);var codec=new UnityJsonSaveCodec();var before=codec.Encode(session.CaptureAtSafePoint(),content);
            var data=session.ReadEquipmentScreen(balance);
            Assert.That(data.Select(x=>x.Slot),Is.EquivalentTo(Slots));
            Assert.That(data.Select(x=>x.InstanceId),Is.EquivalentTo(new ulong[]{1,2,3,4,5,6}));
            Assert.That(data.Single(x=>x.Slot=="Accessory").Stats.Count,Is.EqualTo(3));
            Assert.That(data.SelectMany(x=>x.Stats).All(x=>x.Value==GameNumber.FromInt64(14)),Is.True);
            Assert.Throws<NotSupportedException>(()=>((IList<EquippedItemData>)data).Clear());
            Assert.Throws<NotSupportedException>(()=>((IList<EquipmentStatData>)data[0].Stats).Clear());
            Assert.That(codec.Encode(session.CaptureAtSafePoint(),content),Is.EqualTo(before),"Reading must not mutate gameplay, RNG, claims or stored gear.");
        }
        [Test]
        public void EquipmentCommandUpdatesSlotAndHeroStatsAndSurvivesSaveLoad()
        {
            var session=Session();var earlier=session.ReadEquipmentScreen(balance);var before=session.ReadHeroScreen(balance,1);
            Assert.That(session.Execute(new EquipItemCommand("replace",session.ReadView().Revision,100)).Status,Is.EqualTo(CommandStatus.Applied));
            var after=session.ReadEquipmentScreen(balance);
            Assert.That(after.Single(x=>x.Slot=="Weapon").InstanceId,Is.EqualTo(100));
            Assert.That(after.Any(x=>x.InstanceId==1),Is.False);
            Assert.That(session.ReadHeroScreen(balance,1).PrimaryParameters[0].Value,Is.EqualTo(before.PrimaryParameters[0].Value.Add(GameNumber.FromInt64(14))));
            Assert.That(earlier.Single(x=>x.Slot=="Weapon").InstanceId,Is.EqualTo(1),"Earlier snapshots must stay frozen.");
            var codec=new UnityJsonSaveCodec();var loaded=new GameSession(codec.Decode(codec.Encode(session.CaptureAtSafePoint(),content),content,versions),content);
            Assert.That(loaded.ReadEquipmentScreen(balance).Single(x=>x.Slot=="Weapon").InstanceId,Is.EqualTo(100));
            Assert.That(loaded.ReadHeroScreen(balance,1).PrimaryParameters[0].Value,Is.EqualTo(session.ReadHeroScreen(balance,1).PrimaryParameters[0].Value));
            // This tests the existing internal equip command only. Task 3 owns removal
            // of the displaced instance and the production candidate decision flow.
        }
        [Test]
        public void NamedItemUsesAuthoredEffectSeparatelyFromProceduralStats()
        {
            var session=Session();Assert.That(session.Execute(new EquipItemCommand("named",0,101)).Status,Is.EqualTo(CommandStatus.Applied));
            var named=session.ReadEquipmentScreen(balance).Single(x=>x.Slot=="Accessory");
            Assert.That(named.DefinitionId,Is.EqualTo("hobgoblin-bulwark"));
            Assert.That(named.Procedural,Is.False);Assert.That(named.Stats,Is.Empty);
            Assert.That(named.EffectIds,Is.EquivalentTo(new[]{"item.hobgoblin-bulwark"}));
        }
        [Test]
        public void CurrentNewRunCommandClearsSlotsWithoutChangingOldProjection()
        {
            var session=Session();var earlier=session.ReadEquipmentScreen(balance);
            Assert.That(session.Execute(new StartNewRunCommand("new-run",0,"equipment-test-2",44,new DateTime(2026,10,29,0,0,0,DateTimeKind.Utc))).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.ReadEquipmentScreen(balance),Is.Empty);Assert.That(earlier.Count,Is.EqualTo(6));
            var codec=new UnityJsonSaveCodec();var loaded=new GameSession(codec.Decode(codec.Encode(session.CaptureAtSafePoint(),content),content,versions),content);
            Assert.That(loaded.ReadEquipmentScreen(balance),Is.Empty);
            // Full retention/reset economy is task 7, not introduced by this check.
        }
    }
}
