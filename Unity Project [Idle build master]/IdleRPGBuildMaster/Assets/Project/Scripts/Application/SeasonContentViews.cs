using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    public sealed class SkinContentView
    {
        public ContentId Id { get; }
        public IReadOnlyDictionary<CombatStat,GameNumber> Bonuses { get; }
        public bool Owned { get; }
        public bool Unseen { get; }
        internal SkinContentView(SkinBonusDefinition definition,SkinOwnershipState state)
        {
            Id=definition.Id;Bonuses=definition.PercentByStat;
            Owned=state.Owns(Id);Unseen=state.Unseen.Contains(Id);
        }
    }

    public sealed class SeasonContentView
    {
        public RunOptionView Entry { get; }
        public string RulesetHash { get; }
        public int HighestOnlineDepth { get; }
        public IReadOnlyList<ContentId> RouteStageIds { get; }
        public IReadOnlyList<SeasonRewardDefinition> Rewards { get; }
        public IReadOnlyDictionary<string,SeasonRewardOutcome> ProcessedRewards { get; }
        public bool CurrentRun { get; }
        public int CurrentStage { get; }
        public int LocationCount { get; }
        public int GoalDepth { get; }
        public IReadOnlyList<int> StageMilestones { get; }
        public DateTime? OpensUtc { get; }
        public DateTime? ClosesUtc { get; }
        internal SeasonContentView(RunRulesetDefinition rules,RunOptionView entry,SeasonRewardCatalog rewards,
            SeasonProgressState progress,RunState run,ContentCatalog catalog)
        {
            Entry=entry;RulesetHash=rules.MechanicalHash;RouteStageIds=rules.RouteStageIds;
            Rewards=rewards.Rewards;HighestOnlineDepth=progress?.HighestOnlineDepth??0;
            ProcessedRewards=progress==null
                ?new Dictionary<string,SeasonRewardOutcome>()
                :new Dictionary<string,SeasonRewardOutcome>(progress.ProcessedRewards);
            OpensUtc = rules.EntryOpensUtc;
            ClosesUtc = rules.EntryClosesUtc;
            CurrentRun = run.SeasonId == entry.SeasonId;
            var locations = new List<ContentId>();
            var milestones = new List<int>();
            foreach (var stageId in RouteStageIds)
            {
                var stage = catalog.Stages[stageId];
                var location = stage.LocationId;
                if (rules.BossMilestoneInterval > 0 && stage.IsBossStage) milestones.Add(rules.DepthAt(catalog,stage,1,1));
                if (locations.Count == 0 || locations[locations.Count - 1] != location) locations.Add(location);
                if (CurrentRun && stageId == run.SelectedStageId) CurrentStage = locations.Count;
            }
            LocationCount = locations.Count;
            StageMilestones = milestones.AsReadOnly();
            GoalDepth = rules.DepthAt(catalog, catalog.Stages[RouteStageIds[RouteStageIds.Count - 1]], 1, 1);
        }
    }

    public sealed partial class GameSession
    {
        public IReadOnlyList<SkinContentView> ReadSkinContent()
        {
            var result=new List<SkinContentView>();
            foreach(var definition in _state.Account.SkinBonuses.All)result.Add(new SkinContentView(definition,_state.Account.Skins));
            return result.AsReadOnly();
        }

        public IReadOnlyList<SeasonContentView> ReadSeasonContent()
        {
            var result=new List<SeasonContentView>();
            foreach(var option in ReadRunOptions())
            {
                if(option.SeasonId==null||!_runRulesets.TryResolve(option.RulesetId,option.Revision,out var rules))continue;
                if(!_seasonRewards.TryGetValue(option.SeasonId,out var rewards))continue;
                _state.Account.Seasons.TryGetValue(option.SeasonId,out var progress);
                result.Add(new SeasonContentView(rules,option,rewards,progress,
                    _state.Run,_catalog));
            }
            return result.AsReadOnly();
        }
    }
}
