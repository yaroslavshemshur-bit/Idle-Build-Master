using System;
using IBM.Domain;

namespace IBM.Application
{
    public sealed partial class GameSession
    {
        PurchaseResetUpgradeCommand pendingResetCommand;
        ResetQuoteCalculation pendingResetCalculation;
        ResetPurchaseQuote? readyResetQuote;
        public string PendingResetUpgradeId => pendingResetCommand?.Id;
        public bool HasPendingResetPurchase => pendingResetCommand!=null;

        string ValidateResetRequest(PurchaseResetUpgradeCommand command)
        {
            var d=_state.Account.ResetTuning.Find(command.Id);
            if(d==null)return "UnknownResetUpgrade";
            if(_state.Run.RunId!=command.RunId||ResetRules.Level(_state.Account,d.Id)!=command.ExpectedLevel)return "StaleResetUpgrade";
            if(_state.Offline.Suspended)return "OfflineSettlementRequired";
            if(_state.Account.Advertisements.PendingFor(RefundResetUpgradesCommand.AdPlacement))return "AdPending";
            if(!ResetRules.Accessible(_state.Account,d))return "ResetUpgradeLocked";
            if(command.Batch!=0&&command.Batch!=1&&command.Batch!=10)return "InvalidResetBatch";
            return null;
        }
        CommandResult BeginResetPurchase(PurchaseResetUpgradeCommand command,IEquipmentTransitionPolicy equipment,
            BalanceCatalog balance,IPrimaryStatTransitionPolicy primary)
        {
            var reason=ValidateResetRequest(command);
            if(reason!=null)return new CommandResult(CommandStatus.Rejected,_state.Revision,reason);
            if(pendingResetCommand!=null)return new CommandResult(CommandStatus.Pending,_state.Revision,"ResetCalculationPending");
            pendingResetCommand=command;
            pendingResetCalculation=ResetRules.BeginQuote(_state.Account,_state.Account.ResetTuning.Find(command.Id),command.Batch);
            resetSnapshot=null;
            return AdvanceResetPurchaseCalculation(16,null,balance,equipment,primary)
                ?? new CommandResult(CommandStatus.Pending,_state.Revision,"ResetCalculationPending");
        }
        public CommandResult? AdvanceResetPurchaseCalculation(int priceBudget,Action<GameState> persist,
            BalanceCatalog balance,IEquipmentTransitionPolicy equipment=null,IPrimaryStatTransitionPolicy primary=null)
        {
            if(pendingResetCommand==null)return null;
            var reason=ValidateResetRequest(pendingResetCommand);
            if(reason!=null)
            {ClearResetCalculation();return new CommandResult(CommandStatus.Rejected,_state.Revision,reason);}
            try { pendingResetCalculation.Advance(priceBudget); }
            catch(ArithmeticException)
            {ClearResetCalculation();return new CommandResult(CommandStatus.Rejected,_state.Revision,"PriceOutOfRange");}
            if(!pendingResetCalculation.IsComplete)return null;
            // Only rebase the revision of the authorized intent. Keep the original
            // run, upgrade and expected level; Apply checks these against current state.
            var original=pendingResetCommand;
            var command=new PurchaseResetUpgradeCommand(original.OperationId,_state.Revision,original.RunId,original.Id,original.Batch,original.ExpectedLevel);
            readyResetQuote=pendingResetCalculation.Result;
            ClearResetCalculation();
            try
            {
                return persist==null?Execute(command,equipment,balance,primary)
                    :ExecutePersisted(command,persist,balance,equipment,primary);
            }
            finally {readyResetQuote=null;}
        }
        void ClearResetCalculation()
        {pendingResetCommand=null;pendingResetCalculation=null;resetSnapshot=null;}
    }
}
