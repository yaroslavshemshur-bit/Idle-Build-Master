using System;
using IBM.Domain;

namespace IBM.Application
{
    public sealed partial class GameSession
    {
        private static bool IsPreviousWinterEggRuleset(RunState run, RunRulesetDefinition current) =>
            current.Id == "run.event.winter.2026" && current.Revision == "4" &&
            current.MechanicalHash == "7497fa7816d54eb818b83cb2163680af74cd798700a4a6cdc71f11f02f545790" &&
            run.RulesetHash == "b007f411f9b21aa7af6dae0cfacd9f19a55cce313de49a62735211b438f0d038";

        private RunRulesetDefinition ActiveRuleset(RunState run)
        {
            if(!_runRulesets.TryResolve(run.RulesetId,run.RulesetRevision,out var definition)||
                !string.IsNullOrEmpty(run.RulesetHash)&&run.RulesetHash!=definition.MechanicalHash)
                throw new IncompatibleSaveException("Active run ruleset is unavailable.");
            return definition;
        }

        private void CreditScopedProgress(GameState draft,StageDefinition stage,int required,long cleared)
        {
            if(draft.Run.ProgressScopeId==RunRulesetDefinition.StandardScope)
            {
                ResetProgress.Credit(draft,_catalog,stage,required,cleared);
                return;
            }
            var ruleset=ActiveRuleset(draft.Run);
            int depth=ruleset.DepthAt(_catalog,stage,required,cleared);
            draft.Run.HighestResetDepth=Math.Max(draft.Run.HighestResetDepth,depth);
            if(ruleset.SeasonId==null)return;
            if(draft.Account.Seasons.TryGetValue(ruleset.SeasonId,out var season))
                season.RecordOnlineSource(stage.Id,stage.IsBossStage?1:StageTraversal.SourceIndex(stage,required,cleared-1)+1L);
            if(!_seasonRewards.TryGetValue(ruleset.SeasonId,out var rewards)||rewards.RulesetRevision!=ruleset.Revision)
                throw new IncompatibleSaveException("Season reward catalog is unavailable.");
            // Campaign-style seasonal rewards are granted only for boss wins.
            if (ruleset.BossMilestoneInterval > 0 && !stage.IsBossStage)
            {
                season?.RecordOnlineDepth(depth);
                return;
            }
            var before=draft.Copy();
            if(SeasonRewardProcessor.ApplyOnlineDepth(draft,rewards,depth))ReconcileSkinBuild(before,draft);
        }
    }
}
