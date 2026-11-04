using System;
using IBM.Domain;

namespace IBM.Application
{
    // Account-scoped wall-time deadline; never baked into equipment, purchases or a run.
    public static class CombatBoostRules
    {
        public const string Placement="combat.boost";
        public const long DurationTicks=15*TimeSpan.TicksPerMinute;
        public static readonly GameNumber Multiplier=GameNumber.FromInt64(3).Divide(GameNumber.FromInt64(2));
        public static bool Active(AccountState account)=>account?.Advertisements.CombatBoostExpiresUtcTicks>0;
        public static bool ValidStart(long utc)=>utc>0&&utc<=DateTime.MaxValue.Ticks-DurationTicks;
        public static GameNumber Factor(AccountState account)=>Active(account)?Multiplier:GameNumber.One;
    }

    public sealed class ExpireCombatBoostCommand:GameCommand
    {
        public long UtcTicks {get;}
        public ExpireCombatBoostCommand(string op,long revision,long utc):base(op,revision)=>UtcTicks=utc;
    }

    public sealed partial class GameSession
    {
        public long CombatBoostExpiresUtcTicks=>_state.Account.Advertisements.CombatBoostExpiresUtcTicks;
        string ExpireCombatBoost(GameState draft,ExpireCombatBoostCommand command)
        {
            if(command.UtcTicks<=0||command.UtcTicks>DateTime.MaxValue.Ticks)return "InvalidBoostTime";
            long end=draft.Account.Advertisements.CombatBoostExpiresUtcTicks;
            if(end==0||command.UtcTicks<end)return "CombatBoostNotExpired";
            draft.Account.Advertisements.CombatBoostExpiresUtcTicks=0;
            return null;
        }
    }
}
