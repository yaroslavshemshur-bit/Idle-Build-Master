using System;
using IBM.Application;
using IBM.Domain;
namespace IBM.Presentation.UI
{
    public interface IHeroScreenPort
    {
        HeroScreenData Read(int mode);
        CommandResult Buy(PrimaryStatKind stat,long count);
        CommandResult AutoPush(bool value);
        CommandResult Choose(string id);
    }
    // Only this adapter knows the composition root; Views never receive GameSession.
    public interface ICombatFeedbackPort{event Action<CombatTimelineResult> CombatAdvanced;}
    internal sealed class HeroScreenPort : IHeroScreenPort, IEquipmentScreenPort,ICollectionsScreenPort,ICombatFeedbackPort
    {
        private readonly GameRoot root;
        public HeroScreenPort(GameRoot value) { root=value; }
        public event Action<CombatTimelineResult> CombatAdvanced{add{root.CombatPresented+=value;}remove{root.CombatPresented-=value;}}
        public HeroScreenData Read(int mode)=>root.Session.ReadHeroScreen(root.Balance,mode);
        public CollectionsData ReadCollections()=>root.Session.ReadCollections();
        public CommandResult ClaimCollection(string id,int tier)=>Execute(new ClaimCollectionCommand(Guid.NewGuid().ToString("N"),root.Session.ReadView().Revision,id,tier));
        public CommandResult ClaimAllCollections()=>Execute(new ClaimCollectionCommand(Guid.NewGuid().ToString("N"),root.Session.ReadView().Revision));
        public System.Collections.Generic.IReadOnlyList<EquippedItemData> ReadEquipment()=>root.Session.ReadEquipmentScreen(root.Balance);
        public CommandResult Buy(PrimaryStatKind stat,long count)=>Execute(new BuyStatUpgradeCommand(Guid.NewGuid().ToString("N"),root.Session.ReadView().Revision,stat,count));
        public CommandResult AutoPush(bool value)=>Execute(new SetAutoPushCommand(Guid.NewGuid().ToString("N"),root.Session.ReadView().Revision,value));
        public CommandResult Choose(string id)=>Execute(new ChoosePowerCommand(Guid.NewGuid().ToString("N"),root.Session.ReadView().Revision,new ContentId(id)));
        private CommandResult Execute(GameCommand command) { var result=root.Execute(command);if(result.Status==CommandStatus.Applied)root.Save();return result; }
    }
}
