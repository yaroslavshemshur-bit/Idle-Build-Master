using System;
using System.Linq;
using IBM.Domain;

namespace IBM.Application
{
    public static class EndlessProgression
    {
        // Depth-based milestone; keep the existing catalog stamp for saves already in progress.
        internal static readonly ProgressMilestone PowerChoice = new ProgressMilestone(
            new ContentId("location-09.endless-500-choice"), 500, ProgressMilestoneKind.PowerChoice, default, false);

        // Prefer the saved encounter depth, never the new AutoPush frontier.
        public static int RewardDepth(EncounterDefinition encounter, GameState state)
        {
            if (!encounter.Id.Value.StartsWith("endless.encounter.", StringComparison.Ordinal)) return 0;
            int depth = 0;
            if (state.Combat.EncounterId == encounter.Id)
                foreach (var actor in state.Combat.Actors)
                    if (!actor.IsHero)
                    {
                        if (depth != 0 && depth != actor.EndlessLevel) throw new InvalidOperationException("Mixed endless reward depths.");
                        depth = actor.EndlessLevel;
                    }
            if (depth == 0 && EndlessContent.IsStage(state.Run.SelectedStageId)) depth = state.Run.EndlessLevel;
            if (depth < 1 || depth > EndlessContent.MaxLevel) throw new InvalidOperationException("Missing endless reward depth.");
            return depth;
        }
        public static string Address(int level) => EndlessContent.StageId.Value + "@" + level.ToString(System.Globalization.CultureInfo.InvariantCulture);
        public static bool TryLevel(string address, out int level)
        { level=0;return address!=null&&address.StartsWith(EndlessContent.StageId.Value+"@",StringComparison.Ordinal)&&int.TryParse(address.Substring(address.IndexOf('@')+1),out level)&&level>=1&&level<=EndlessContent.MaxLevel; }
        public static string Current(RunState run) => EndlessContent.IsStage(run.SelectedStageId)?Address(run.EndlessLevel):run.SelectedStageId.Value;
        public static bool Unlocked(AccountState account) => account.DefeatedBosses.Contains(EndlessContent.GateId);
        public static bool Accessible(RunState run) => run.CompletedStages.Contains(EndlessContent.GateId);
        public static bool IsBossFloor(int level) => level > 0 && level % 50 == 0;
        // Older active battles have no rolled powers and finish with their original definitions.
        public static bool HasRolledPowers(ActorState actor) =>
            EndlessContent.IsEnemy(actor.DefinitionId) && actor.ExtraPowers.Length > 0;
        public static bool IsBoss(ActorState actor) => HasRolledPowers(actor) && IsBossFloor(actor.EndlessLevel);

        internal static int GuaranteedPowers(int level) =>
            (level < 200 ? 2 : level < 500 ? 3 : 4) + (IsBossFloor(level) ? 1 : 0);

        internal static int RollPowerCount(int level, IRandomStream random)
        {
            int count = GuaranteedPowers(level);
            if (level < 500 || random.NextBounded(100) >= 50) return count;
            if (random.NextBounded(100) >= 30) return count + 1;
            return random.NextBounded(100) < 10 ? count + 3 : count + 2;
        }

        public static ContentId Encounter(GameState state, ContentCatalog catalog, IRandomStream random)
        {
            int level = state.Run.EndlessLevel;
            if (level < 1 || level > EndlessContent.MaxLevel) throw new InvalidOperationException("Invalid endless level.");
            int maximum = level <= 10 || IsBossFloor(level) ? 1 : level <= 30 ? 2 : 3;
            var candidates = catalog.Stages[EndlessContent.StageId].EncounterIds
                .Where(id => catalog.Encounters[id].EnemyIds.Count <= maximum)
                .ToArray();
            return candidates[(int)random.NextBounded((uint)candidates.Length)];
        }
        public static void Credit(GameState state)
        {
            state.Run.EndlessCleared = Math.Max(state.Run.EndlessCleared, state.Run.EndlessLevel);
            if(state.Run.ProgressScopeId==RunRulesetDefinition.StandardScope)
                state.Account.EndlessBest = Math.Max(state.Account.EndlessBest, state.Run.EndlessCleared);
            if (state.Run.AutoPush)
            {
                if (state.Run.EndlessCleared == EndlessContent.MaxLevel) state.Run.AutoPush = false;
                else state.Run.EndlessLevel = state.Run.EndlessCleared + 1;
            }
        }
        public static void Validate(GameState state)
        {
            if (state.Run.EndlessLevel < 1 || state.Run.EndlessLevel > EndlessContent.MaxLevel || state.Run.EndlessCleared < 0 ||
                state.Run.EndlessCleared > state.Account.EndlessBest || state.Account.EndlessBest > EndlessContent.MaxLevel ||
                state.Run.EndlessLevel > Math.Min(EndlessContent.MaxLevel, state.Run.EndlessCleared + 1))
                throw new InvalidOperationException("Invalid endless progression.");
            if ((EndlessContent.IsStage(state.Run.SelectedStageId) || state.Run.EndlessCleared > 0) && !Accessible(state.Run)) throw new InvalidOperationException("Endless gate not defeated in this run.");
            if (state.Account.EndlessBest > 0 && !Unlocked(state.Account)) throw new InvalidOperationException("Endless record requires account unlock.");
        }
        public static long RepeatEarned(int best) => Math.Max(0, (best - 300) / 100);
        public static GameNumber Reward(GameState state)
        {
            if (state.Run.ProgressScopeId==RunRulesetDefinition.StandardScope && Accessible(state.Run)) return ResetRules.RoundInteger(GameNumber.FromInt64(1200000000)
                .Multiply(EndlessContent.Power(EndlessContent.Tune(state.Account.ResetTuning.BalanceSource, "reward.step", 135, -2), state.Run.EndlessCleared / 10)), false);
            int depth = state.Run.HighestResetDepth;
            if (depth < 50)
                return ResetRules.RoundInteger(GameNumber.FromInt64(state.Run.ProgressScopeId==RunRulesetDefinition.StandardScope?
                    ResetProgress.EarlyRewardPoints(state.Run):Math.Max(1,1+9*(Math.Max(1,depth)-1)/48))
                    .Multiply(CollectionRules.FactorNumber(state.Account, CollectionBonus.Reset)), false);
            if (depth <= 280) return ResetRules.RoundInteger(GameNumber.FromInt64(10).Multiply(ResetRules.FromDouble(Math.Pow(10, (depth - 50) % 50 / 50d))).Multiply(GameNumber.Create(1, (depth - 50) / 50)).Multiply(CollectionRules.FactorNumber(state.Account, CollectionBonus.Reset)), false);
            int[] boundaries = {280,350,420,490,560};
            double[] amounts = {Math.Pow(10,5.6),3000000,20000000,150000000,900000000};
            int segment = Math.Min(3, (Math.Min(depth, 560) - 280) / 70);
            double t = (Math.Min(depth, 560) - boundaries[segment]) / 70d;
            return ResetRules.RoundInteger(ResetRules.FromDouble(amounts[segment] * Math.Pow(amounts[segment+1] / amounts[segment], t)), false);
        }
    }
}
