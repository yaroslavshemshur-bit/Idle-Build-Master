using System;
using System.Linq;
using System.Reflection;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using IBM.Presentation;
using IBM.Presentation.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

namespace IBM.Editor.UI
{
    public static class EquipmentQueueChecks
    {
        [MenuItem("IBM/UI/Equipment Queue QA/1 Start isolated game")]
        public static void Start()=>HeroIntegrationChecks.StartIsolated();
        [MenuItem("IBM/UI/Equipment Queue QA/3 Stop and restore project")]
        public static void Stop()=>HeroIntegrationChecks.StopAndRestore();
        static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        sealed class Port:IHeroScreenPort,IEquipmentScreenPort,IEquipmentDecisionPort
        {
            public GameSession session;public GameRoot root;public byte[] saved;
            public HeroScreenData Read(int mode)=>session.ReadHeroScreen(root.Balance,mode);
            public System.Collections.Generic.IReadOnlyList<EquippedItemData> ReadEquipment()=>session.ReadEquipmentScreen(root.Balance);
            public EquipmentQueueData ReadEquipmentQueue()
            {var d=session.ReadPendingEquipment(root.Balance);return new EquipmentQueueData(d.ContextId,d.Count,d.Candidate==null?null:new EquipmentSwapData(d.Current,d.Candidate,d.SaleExp));}
            public CommandResult DecideEquipment(string contextId,ulong id,bool sell)
            {
                var d=session.ReadPendingEquipment(root.Balance);
                if(contextId!=d.ContextId||d.Candidate?.InstanceId!=id)return new CommandResult(CommandStatus.Rejected,session.ReadView().Revision,"StaleCandidate");
                var result=session.Execute(new ResolveEquipmentCommand(Guid.NewGuid().ToString(),session.ReadView().Revision,d.RunId,id,sell));
                if(result.Status==CommandStatus.Applied)saved=new UnityJsonSaveCodec().Encode(session.CaptureAtSafePoint(),root.Content);
                return result;
            }
            public CommandResult Buy(PrimaryStatKind stat,long count)=>throw new InvalidOperationException("No stat purchases in this check.");
            public CommandResult AutoPush(bool value)=>throw new InvalidOperationException("No Auto Push change in this check.");
            public CommandResult Choose(string id)=>throw new InvalidOperationException("No Power choice in this check.");
            public void Drop(ulong id,int level)
            {
                var state=session.CaptureAtSafePoint();state.Run.Inventory.Add(new ItemInstanceState{InstanceId=id,ItemLevel=level,DefinitionId=new ContentId("procedural-head"),Procedural=true,Rarity=ItemRarity.Common,
                    AffixIds=new[]{new ContentId("affix.vitality")},SourceLocationId=root.Content.Stages[root.Content.StartingStageId].LocationId});
                state.Run.PendingEquipment.Add(id);state.Run.NextItemSequence=id+1;session=new GameSession(state,root.Content);
            }
        }
        [MenuItem("IBM/UI/Equipment Queue QA/2 Check decisions on a separate session")]
        public static void Run()
        {
            Require(EditorApplication.isPlaying,"Start isolated game first.");
            var root=UnityEngine.Object.FindAnyObjectByType<GameRoot>();var hero=UnityEngine.Object.FindAnyObjectByType<HeroScreenPresenter>();
            Require(root!=null&&root.enabled&&hero!=null,"Real enabled bootstrap required.");
            var production=(IHeroScreenPort)typeof(HeroScreenPresenter).GetField("port",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(hero);
            var codec=new UnityJsonSaveCodec();var original=codec.Encode(root.Session.CaptureAtSafePoint(),root.Content);
            try
            {
                var state=new GameState(new AccountState("queue-ui"),new RunState("queue-ui",root.Content.StartingStageId),new CombatState(),root.Session.CaptureAtSafePoint().Versions,SessionRandomState.Create(99),new OfflineAccountingState());
                state.Account.DiscoveredStages.Add(root.Content.StartingStageId);
                var port=new Port{root=root,session=new GameSession(state,root.Content)};port.Drop(1,10);port.Drop(2,20);
                hero.Bind(port);hero.SelectTab((int)GameplayPanel.Equipment);var swap=hero.view.equipmentSwap;
                Require(swap.Data.Candidate.InstanceId==2&&hero.PendingEquipmentCount==2,"Newest-first or count failed.");
                swap.equipment.onClick.Invoke();hero.view.equipment.cards[1].inspect.onClick.Invoke();hero.view.dialogClose.onClick.Invoke();
                hero.SelectTab((int)GameplayPanel.Equipment);Require(swap.Data.Candidate.InstanceId==2,"Browsing lost candidate.");
                swap.equip.onClick.Invoke();Require(port.session.ReadEquipmentScreen(root.Balance).Single().InstanceId==2&&swap.Data.Candidate.InstanceId==1,"Equip did not advance to next candidate.");
                Require(hero.PendingEquipmentCount==1&&port.session.ReadHeroScreen(root.Balance,1).Purchases[1].Value.CompareTo(GameNumber.One)>0,"Equipped stats/count failed.");
                swap.sell.onClick.Invoke();Require(hero.PendingEquipmentCount==0&&hero.view.equipment.gameObject.activeSelf&&!hero.view.navigationBadges[1].activeSelf,"Last sale did not reveal gear/hide badge.");
                Require(port.session.ReadHeroScreen(root.Balance,1).Exp==GameNumber.FromInt64(10)&&port.session.ReadEquipmentScreen(root.Balance).Single().InstanceId==2,"Wrong sale payment or equipped item.");
                port.session=new GameSession(codec.Decode(port.saved,root.Content,state.Versions),root.Content);
                Require(port.session.ReadPendingEquipment(root.Balance).Count==0,"Decision did not survive codec round trip.");
                port.Drop(3,30);hero.SelectTab((int)GameplayPanel.Equipment);
                var guard=swap.sell.GetComponent<EquipmentDecisionGuard>();guard.OnPointerDown(new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left});
                port.Drop(4,40);hero.SelectTab((int)GameplayPanel.Equipment);swap.sell.onClick.Invoke();
                Require(hero.PendingEquipmentCount==2&&port.session.ReadHeroScreen(root.Balance,1).Exp==GameNumber.FromInt64(10),"Rebind accepted another card on pointer-up.");
                swap.sell.onClick.Invoke();Require(hero.PendingEquipmentCount==1&&port.session.ReadHeroScreen(root.Balance,1).Exp==GameNumber.FromInt64(50),"Fresh click did not sell newest candidate.");
                hero.view.modes[1].onClick.Invoke();var viewState=hero.CaptureView();hero.SelectTab(0);hero.RestoreView(viewState);
                Require(hero.SelectedTab==(int)GameplayPanel.Equipment&&swap.gameObject.activeSelf&&swap.Data.Candidate.InstanceId==3&&hero.CaptureView().mode==10,"View restore lost panel/candidate/mode.");
                Require(codec.Encode(root.Session.CaptureAtSafePoint(),root.Content).SequenceEqual(original),"Real session was mutated.");
                Debug.Log("EQUIPMENT_QUEUE_UI_SNAPSHOTS_PASSED: newest-first; browse/return; equip; sale; next/empty; stats; save codec; pointer race; view restore. Not a real production drop/device test.");
            }
            finally{hero.Bind(production);hero.SelectTab((int)GameplayPanel.Hero);}
        }
    }
}
