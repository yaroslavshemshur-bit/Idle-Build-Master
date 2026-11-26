using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    public sealed class OfflineEncounterCandidate
    {
        public ContentId StageId { get; }
        public IReadOnlyList<ContentId> EnemyIds { get; }
        public bool IsMandatoryBoss { get; }
        public bool IsWithinOnlineFrontier { get; }
        public bool CompletesStage { get; }
        public int EndlessLevel { get; }
        public OfflineEncounterCandidate(ContentId stageId,IReadOnlyList<ContentId> enemyIds,
            bool isMandatoryBoss,bool isWithinOnlineFrontier,bool completesStage,int endlessLevel=0)
        {
            if(string.IsNullOrWhiteSpace(stageId.Value)||enemyIds==null||enemyIds.Count<1||enemyIds.Count>3)
                throw new ArgumentException("Offline candidate needs a stage and one to three enemies.");
            StageId=stageId;EnemyIds=new List<ContentId>(enemyIds).AsReadOnly();
            IsMandatoryBoss=isMandatoryBoss;IsWithinOnlineFrontier=isWithinOnlineFrontier;CompletesStage=completesStage;
            EndlessLevel=endlessLevel;
        }
    }

    public sealed class OfflineTraversalPlan
    {
        public int CompletedEncounters { get; }
        public int ConsumedEnemySeconds { get; }
        public ContentId LastCompletedNormalStageId { get; }
        public IReadOnlyList<ContentId> CompletedEncounterStages { get; }
        public IReadOnlyList<OfflineEncounterCandidate> CompletedCandidates { get; }
        internal OfflineTraversalPlan(List<OfflineEncounterCandidate> candidates,int enemySeconds,ContentId lastStage)
        {
            CompletedEncounters=candidates.Count;ConsumedEnemySeconds=enemySeconds;
            LastCompletedNormalStageId=lastStage;CompletedCandidates=candidates.AsReadOnly();
            var stages=new List<ContentId>();foreach(var candidate in candidates)stages.Add(candidate.StageId);
            CompletedEncounterStages=stages.AsReadOnly();
        }
    }

    // Pure bounded step over a route supplied by the run's traversal rules. The evaluator
    // receives frozen passive/current stat snapshots; it must not consume combat RNG.
    public static class OfflineTraversalPlanner
    {
        public static OfflineTraversalPlan Plan(decimal eligibleSeconds,bool autoPush,
            IEnumerable<OfflineEncounterCandidate> route,Func<ContentId,bool> canDefeatWithinTwoSeconds)
        {
            if(canDefeatWithinTwoSeconds==null)throw new ArgumentNullException(nameof(canDefeatWithinTwoSeconds));
            return Plan(eligibleSeconds,autoPush,route,(candidate,id)=>canDefeatWithinTwoSeconds(id));
        }

        public static OfflineTraversalPlan Plan(decimal eligibleSeconds,bool autoPush,
            IEnumerable<OfflineEncounterCandidate> route,Func<OfflineEncounterCandidate,ContentId,bool> canDefeatWithinTwoSeconds)
        {
            if(eligibleSeconds<0)throw new ArgumentOutOfRangeException(nameof(eligibleSeconds));
            if(route==null||canDefeatWithinTwoSeconds==null)throw new ArgumentNullException();
            var completed=new List<OfflineEncounterCandidate>();
            ContentId lastStage=default;
            int remaining=checked((int)Math.Min(int.MaxValue,decimal.Floor(eligibleSeconds/2m)));
            int spent=0;
            if(autoPush)
                foreach(var encounter in route)
                {
                    if(encounter==null)throw new ArgumentException("Null route encounter.",nameof(route));
                    if(encounter.IsMandatoryBoss||!encounter.IsWithinOnlineFrontier||encounter.EnemyIds.Count>remaining)break;
                    bool pass=true;
                    foreach(var enemy in encounter.EnemyIds)
                        if(!canDefeatWithinTwoSeconds(encounter,enemy)){pass=false;break;}
                    if(!pass)break;
                    completed.Add(encounter);
                    remaining-=encounter.EnemyIds.Count;
                    spent=checked(spent+2*encounter.EnemyIds.Count);
                    if(encounter.CompletesStage)lastStage=encounter.StageId;
                }
            return new OfflineTraversalPlan(completed,spent,lastStage);
        }
    }

    public static class OfflineOnlineFrontier
    {
        // Historical aggregate depth is deliberately not used here: it cannot prove
        // which source encounter was cleared in an earlier run.
        public static bool AllowsNextOrdinaryEncounter(AccountState account,RunState run,
            StageDefinition stage,long alreadyClearedInThisRun)
        {
            if(account==null||run==null||stage==null)throw new ArgumentNullException();
            if(run.ProgressScopeId!=RunRulesetDefinition.StandardScope||stage.IsBossStage||alreadyClearedInThisRun<0)
                return false;
            int required=StageTraversal.Required(run,stage,account);
            if(alreadyClearedInThisRun>=required)return false;
            long sourceSlot=StageTraversal.SourceIndex(stage,required,alreadyClearedInThisRun)+1L;
            return account.OnlineStageSourceFrontier.TryGetValue(stage.Id,out var frontier) && sourceSlot<=frontier;
        }
    }
}
