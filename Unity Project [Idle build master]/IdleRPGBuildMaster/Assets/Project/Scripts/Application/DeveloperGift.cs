namespace IBM.Application
{
    public sealed class ClaimDeveloperGiftCommand : GameCommand
    {
        public const long Amount = 200;

        public ClaimDeveloperGiftCommand(string operation, long revision)
            : base(operation, revision) { }
    }

    public sealed partial class GameSession
    {
        static string ClaimDeveloperGift(GameState draft)
        {
            var rewards = draft.Account.Rewards;
            if (rewards.DeveloperGiftClaimed) return "DeveloperGiftAlreadyClaimed";
            rewards.Balance = AccountRewards.Credit(rewards.Balance, ClaimDeveloperGiftCommand.Amount);
            rewards.DeveloperGiftClaimed = true;
            return null;
        }
    }
}
