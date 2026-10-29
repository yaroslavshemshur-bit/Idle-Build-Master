using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using IBM.Presentation;
using IBM.Presentation.UI;
using UnityEditor;
using UnityEngine;

namespace IBM.Editor.UI
{
    // Owner-invoked checks. All equip/reset commands below target a separate session;
    // the real root stays enabled and its session is restored to the presenter.
    public static class EquipmentIntegrationChecks
    {
        [MenuItem("IBM/UI/Equipment Integration QA/1 Start isolated game")]
        public static void Start()=>HeroIntegrationChecks.StartIsolated();
        [MenuItem("IBM/UI/Equipment Integration QA/3 Stop and restore project")]
        public static void Stop()=>HeroIntegrationChecks.StopAndRestore();
        static void Require(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
        sealed class Port:IHeroScreenPort,IEquipmentScreenPort,IEquipmentQueueScreenPort
        {
            public GameSession session;public BalanceCatalog balance;
            public EquipmentQueueData queue=new EquipmentQueueData("empty",0,null);
            public HeroScreenData Read(int mode)=>session.ReadHeroScreen(balance,mode);
            public IReadOnlyList<EquippedItemData> ReadEquipment()=>session.ReadEquipmentScreen(balance);
            public EquipmentQueueData ReadEquipmentQueue()=>queue;
            public CommandResult Buy(PrimaryStatKind stat,long count)=>throw new InvalidOperationException("No UI mutation in equipment inspection checks.");
            public CommandResult AutoPush(bool value)=>throw new InvalidOperationException("No UI mutation in equipment inspection checks.");
            public CommandResult Choose(string id)=>throw new InvalidOperationException("No Power choices in equipment inspection checks.");
            public void Equip(ulong id)
            {Require(session.Execute(new EquipItemCommand(Guid.NewGuid().ToString(),session.ReadView().Revision,id)).Status==CommandStatus.Applied,"Snapshot equip command failed.");}
        }
        [MenuItem("IBM/UI/Equipment Integration QA/2 Check live inspection on session copies")]
        public static void Run()
        {
            Require(EditorApplication.isPlaying,"Start the isolated game first.");
            var root=UnityEngine.Object.FindAnyObjectByType<GameRoot>();var hero=UnityEngine.Object.FindAnyObjectByType<HeroScreenPresenter>();
            Require(root!=null&&root.enabled&&hero!=null,"Ordinary bootstrap and active root are required.");
            var production=(IHeroScreenPort)typeof(HeroScreenPresenter).GetField("port",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(hero);
            var codec=new UnityJsonSaveCodec();var original=codec.Encode(root.Session.CaptureAtSafePoint(),root.Content);
            string language=GameLocalization.Language;
            var results=new List<string>();
            try
            {
                var run=new RunState("equipment-ui-check",root.Content.StartingStageId);string[] slots={"Weapon","Head","Chest","Gloves","Boots","Accessory"};
                for(int i=0;i<6;i++)
                {
                    run.Inventory.Add(new ItemInstanceState{InstanceId=(ulong)i+1,DefinitionId=new ContentId("procedural-"+slots[i].ToLowerInvariant()),Procedural=true,ItemLevel=70,Rarity=(ItemRarity)(i+1),AffixIds=Enumerable.Repeat(new ContentId("affix.strength"),new[]{1,1,2,2,3,3}[i]).ToArray()});
                    run.EquippedItems[slots[i]]=(ulong)i+1;
                }
                run.Inventory.Add(new ItemInstanceState{InstanceId=100,DefinitionId=new ContentId("procedural-head"),Procedural=true,ItemLevel=140,Rarity=ItemRarity.Godlike,AffixIds=Enumerable.Repeat(new ContentId("affix.vitality"),3).ToArray()});
                run.Inventory.Add(new ItemInstanceState{InstanceId=101,DefinitionId=new ContentId("hobgoblin-bulwark"),ItemLevel=70});run.NextItemSequence=102;
                var account=new AccountState("equipment-ui-check");account.DiscoveredStages.Add(root.Content.StartingStageId);
                var state=new GameState(account,run,new CombatState(),root.Session.CaptureAtSafePoint().Versions,SessionRandomState.Create(55),new OfflineAccountingState());
                var port=new Port{session=new GameSession(state,root.Content),balance=root.Balance};
                hero.Bind(port);hero.SelectTab((int)GameplayPanel.Equipment);var panel=hero.view.equipment;
                Require(panel.cards.Length==6&&panel.cards.All(c=>c.ItemInstanceId.HasValue),"Six equipped slots missing.");
                var head=panel.cards.Single(c=>c.SlotId=="Head");var accessory=panel.cards.Single(c=>c.SlotId=="Accessory");
                head.inspect.onClick.Invoke();Require(hero.view.dialog.activeSelf&&panel.InspectionSlotId=="Head","Equipment inspection did not open.");
                port.Equip(100);panel.Refresh();
                Require(head.ItemInstanceId==100&&hero.view.dialogBody.text==head.InspectionBody()&&hero.view.dialog.activeSelf,"Open inspection kept displaced item.");
                Require(!head.overflow.gameObject.activeSelf&&head.InspectionBody().Split('\n').Length>=6,"Authored affixes missing from inspection.");
                hero.view.modes[0].onClick.Invoke();
                Require(hero.view.dialog.activeSelf&&hero.view.statValues[1].text==UiNumber.Format(port.Read(1).Purchases[1].Value),"Hero refresh lost inspection or gear stats.");
                results.Add("replacement: card, open inspection, all six authored affixes and hero stats");
                var before=codec.Encode(port.session.CaptureAtSafePoint(),root.Content);
                head.inspect.onClick.Invoke();panel.Refresh();
                Require(codec.Encode(port.session.CaptureAtSafePoint(),root.Content).SequenceEqual(before),"Inspection mutated snapshot state.");
                var versions=state.Versions;port.session=new GameSession(codec.Decode(before,root.Content,versions),root.Content);panel.Refresh();
                Require(head.ItemInstanceId==100&&hero.view.dialogBody.text==head.InspectionBody(),"Reload lost equipped instance/inspection.");
                results.Add("read-only inspection and memory save/load");
                GameLocalization.SetLanguage(language=="ru"?"en":"ru");panel.Refresh();
                Require(hero.view.dialog.activeSelf&&hero.view.dialogBody.text==head.InspectionBody(),"Language lost live inspection.");
                port.Equip(101);panel.Refresh();accessory.inspect.onClick.Invoke();
                Require(accessory.ItemInstanceId==101&&accessory.special.text.Contains("50%")&&!accessory.statsBack.gameObject.activeSelf,"Named item effect/ordinary stats incorrect.");
                hero.view.dialogClose.onClick.Invoke();panel.info.onClick.Invoke();var info=hero.view.dialogBody.text;
                port.Equip(2);panel.Refresh();Require(hero.view.dialogBody.text==info,"A card update overwrote equipment help.");
                head.inspect.onClick.Invoke();port.Equip(100);head.inspect.onClick.Invoke();
                Require(head.ItemInstanceId==100&&hero.view.dialogBody.text==head.InspectionBody(),"Click used the stale painted instance.");
                Require(port.session.Execute(new StartNewRunCommand("reset-copy",port.session.ReadView().Revision,"equipment-ui-check-new",56,DateTime.UtcNow)).Status==CommandStatus.Applied,"Snapshot baseline reset failed.");
                panel.Refresh();Require(!head.ItemInstanceId.HasValue&&hero.view.dialog.activeSelf&&hero.view.dialogBody.text==panel.catalog.Text("equipment.empty.info"),"Reset left an old item in the open inspection.");
                results.Add("RU/EN, named effect, help isolation, stale click and emptied slot after baseline reset");
                hero.view.dialogClose.onClick.Invoke();
                var candidate=new EquippedItemData("Head","procedural-head",100,140,ItemRarity.Godlike,true,Array.Empty<EquipmentStatData>(),Array.Empty<string>());
                port.queue=new EquipmentQueueData("candidate-100",2,new EquipmentSwapData(null,candidate,null));
                hero.SelectTab((int)GameplayPanel.Equipment);hero.view.equipmentSwap.equipment.onClick.Invoke();
                Require(panel.gameObject.activeSelf&&port.queue.Count==2,"My Equipment consumed the candidate.");
                head.inspect.onClick.Invoke();hero.view.dialogClose.onClick.Invoke();hero.SelectTab((int)GameplayPanel.Equipment);
                Require(hero.view.equipmentSwap.gameObject.activeSelf&&hero.view.equipmentSwap.Data.Candidate.InstanceId==100&&port.queue.Count==2,"Inspect/return lost the queued candidate.");
                results.Add("My Equipment, read-only inspection, bottom-tab return; queue adapter only");
                Require(codec.Encode(root.Session.CaptureAtSafePoint(),root.Content).SequenceEqual(original),"Player session was changed.");
                Debug.Log("EQUIPMENT_INTEGRATION_SNAPSHOTS_PASSED: "+string.Join("; ",results)+". No real drop/sale/device check claimed.");
            }
            finally{GameLocalization.SetLanguage(language);hero.Bind(production);hero.SelectTab((int)GameplayPanel.Hero);}
        }
    }
}
