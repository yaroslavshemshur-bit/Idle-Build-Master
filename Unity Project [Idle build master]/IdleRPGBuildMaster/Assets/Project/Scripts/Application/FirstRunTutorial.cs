using System;
using System.Linq;
using IBM.Domain;

namespace IBM.Application
{
    [Flags]
    public enum TutorialProgress
    {
        None = 0, Enabled = 1, Stats = 2, Equipment = 4, Power = 8,
        FarmStarted = 16, Farm = 32, Reset = 64, PointsReady = 128, Points = 256,
        StrengthShopReady = 512, StrengthShop = 1024
    }

    public readonly struct TutorialFacts
    {
        public readonly TutorialProgress Progress;
        public readonly bool Stats, Equipment, Power, Farm, ResumeFarm, Reset, Points, StrengthShop;

        internal TutorialFacts(GameState state, ContentId firstStage)
        {
            var account = state.Account;
            var run = state.Run;
            var fight = state.Combat;
            var progress = account.Tutorial;
            bool Done(TutorialProgress step) => (progress & step) != 0;
            Progress = progress;
            bool first = Done(TutorialProgress.Enabled) && account.CompletedRunCount == 0;
            Stats = first && !Done(TutorialProgress.Stats) && !run.Exp.IsZero &&
                (!fight.ExpGrantedForKills.IsZero || run.StageRequiredClears.Values.Any(n => n > 0));
            Equipment = first && !Done(TutorialProgress.Equipment) && run.PendingEquipment.Count > 0;
            Power = GameSession.RequiresTutorialPower(state, run.ActivePowerOfferMilestoneId) &&
                run.PendingPowerOffer.Contains(GameSession.TutorialPower);
            Farm = first && !Done(TutorialProgress.Farm) && run.PendingPowerOffer.Count == 0 &&
                run.CompletedStages.Contains(firstStage) && GameSession.HasTutorialStageWins(run, 1);
            ResumeFarm = first && Done(TutorialProgress.FarmStarted) && !Done(TutorialProgress.Farm) && !run.AutoPush;
            StrengthShop = Done(TutorialProgress.StrengthShopReady) && !Done(TutorialProgress.StrengthShop);
            Reset = first && !Done(TutorialProgress.Reset) && account.ResetUnlocked;
            Points = Done(TutorialProgress.PointsReady) && !Done(TutorialProgress.Points);
        }

        public bool Has(TutorialProgress flag) => (Progress & flag) == flag;
    }

    public sealed class AcknowledgeTutorialCommand : GameCommand
    {
        public TutorialProgress Step { get; }
        public AcknowledgeTutorialCommand(string operation, long revision, TutorialProgress step)
            : base(operation, revision) => Step = step;
    }

    public sealed partial class GameSession
    {
        public static readonly ContentId TutorialPower = new ContentId("P001");
        static readonly ContentId TutorialRouteStage = new ContentId("location-01.stage-04");
        const long TutorialCrystalReward = 50;
        internal static bool HasTutorialStageWins(RunState run, int wins) =>
            run.StageRequiredClears.TryGetValue(TutorialRouteStage, out long clears) && clears >= wins;

        private static void UnlockStrengthShopTutorial(GameState state, ContentId stage, long wins)
        {
            var account = state.Account;
            if (stage != TutorialRouteStage || wins != 5 || account.CompletedRunCount != 0 ||
                (account.Tutorial & (TutorialProgress.Enabled | TutorialProgress.StrengthShopReady)) != TutorialProgress.Enabled)
                return;
            account.Rewards.Balance = AccountRewards.Credit(account.Rewards.Balance, TutorialCrystalReward);
            account.Tutorial |= TutorialProgress.StrengthShopReady;
            if (account.Shop.Strength > 0) account.Tutorial |= TutorialProgress.StrengthShop;
        }

        internal static bool RequiresTutorialPower(GameState state, ContentId milestone) =>
            state.Account.CompletedRunCount == 0 && milestone.Value == "location-01.starter-choice" &&
            (state.Account.Tutorial & (TutorialProgress.Enabled | TutorialProgress.Power)) == TutorialProgress.Enabled;
        public TutorialFacts ReadTutorial() => new TutorialFacts(_state, _catalog.StartingStageId);

        private TutorialProgress TutorialCompletion(GameCommand command)
        {
            var account = _state.Account;
            var run = _state.Run;
            var progress = account.Tutorial;
            if ((progress & TutorialProgress.Enabled) == 0) return TutorialProgress.None;
            if (command is AcknowledgeResetResultCommand && account.CompletedRunCount == 1)
                return TutorialProgress.PointsReady & ~progress;
            if (command is AcknowledgeTutorialCommand acknowledgement)
                return acknowledgement.Step & ~progress;
            if (command is PurchaseShopCommand purchase && purchase.Quote.Product == "str" &&
                (progress & TutorialProgress.StrengthShopReady) != 0)
                return TutorialProgress.StrengthShop & ~progress;
            if (account.CompletedRunCount != 0) return TutorialProgress.None;
            var completed = TutorialProgress.None;
            if (command is BuyStatUpgradeCommand) completed = TutorialProgress.Stats;
            else if (command is ResolveEquipmentCommand) completed = TutorialProgress.Equipment;
            else if (command is ChoosePowerCommand choice && choice.PowerId == TutorialPower)
                completed = TutorialProgress.Power;
            else if (command is FarmStageCommand farm && farm.Tutorial && farm.StageId == _catalog.StartingStageId &&
                run.CompletedStages.Contains(farm.StageId) && (progress & TutorialProgress.Farm) == 0)
                completed = TutorialProgress.FarmStarted;
            else if (command is SetAutoPushCommand auto && auto.Enabled &&
                (progress & (TutorialProgress.FarmStarted | TutorialProgress.Farm)) == TutorialProgress.FarmStarted)
                completed = TutorialProgress.Farm;
            else if (command is ConfirmResetCommand) completed = TutorialProgress.Reset;
            return completed & ~progress;
        }

        public bool AdvancesTutorial(GameCommand command) => TutorialCompletion(command) != TutorialProgress.None;

        private void ApplyTutorialProgress(GameState draft, GameCommand command) =>
            draft.Account.Tutorial |= TutorialCompletion(command);

        private string AcknowledgeTutorial(GameState draft, AcknowledgeTutorialCommand command)
        {
            var progress = draft.Account.Tutorial;
            if ((progress & TutorialProgress.Enabled) == 0) return "TutorialUnavailable";
            if (command.Step == TutorialProgress.Points && (progress & TutorialProgress.PointsReady) != 0)
                return null;
            if (command.Step == TutorialProgress.Reset && draft.Account.CompletedRunCount == 0 && draft.Account.ResetUnlocked)
                return null;
            return "TutorialUnavailable";
        }
    }
}
