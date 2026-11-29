using System;
using IBM.Domain;
namespace IBM.Application
{
    public static class StageTraversal
    {
        internal const int FirstRunItemMinimum=2;
        internal static bool UsesFirstRunLootMinimum(ContentId stage) =>
            stage.Value=="location-01.stage-01"||stage.Value=="location-01.stage-02"||stage.Value=="location-01.stage-03"||
            stage.Value=="location-01.stage-04"||stage.Value=="location-01.stage-05";
        public static int Required(RunState run,StageDefinition stage,AccountState account=null)=>EndlessContent.IsStage(stage.Id)?1:stage.IsBossStage?stage.BaseRequiredEncounters:
            run.StageEncounterRequirements.TryGetValue(stage.Id,out long saved)?checked((int)saved):
            run.StageRequiredClears.ContainsKey(stage.Id)?stage.BaseRequiredEncounters:
            Math.Max(1,stage.BaseRequiredEncounters-ResetRules.Level(account,"compression"));
        public static int SourceIndex(StageDefinition stage,int required,long completed)=>stage.EncounterIds.Count==1?0:
            checked((int)(((completed+1)*stage.EncounterIds.Count+required-1)/required-1));
    }
    internal static class ResetProgress
    {
        private const int EarlyFightsPerStage = 10;
        private static readonly ContentId[] EarlyRewardStages =
        {
            new ContentId("location-01.stage-02"), new ContentId("location-01.stage-03"),
            new ContentId("location-01.stage-04"), new ContentId("location-01.stage-05"),
            new ContentId("location-01.stage-06"), new ContentId("location-01.stage-07")
        };

        internal static int EarlyRewardPoints(RunState run)
        {
            // Use the furthest credited fight. A compressed stage maps to its original fight positions.
            for (int i = EarlyRewardStages.Length - 1; i >= 0; i--)
            {
                var stage = EarlyRewardStages[i];
                if (run.CompletedStages.Contains(stage))
                    return EarlyRewardAtFight((i + 1) * EarlyFightsPerStage);
                if (!run.StageRequiredClears.TryGetValue(stage, out long clears) || clears <= 0) continue;

                long required = run.StageEncounterRequirements.TryGetValue(stage, out long saved) ? saved : EarlyFightsPerStage;
                int position = checked((int)((clears * EarlyFightsPerStage + required - 1) / required));
                return EarlyRewardAtFight(i * EarlyFightsPerStage + position);
            }
            return 0;
        }

        private static int EarlyRewardAtFight(int fight) =>
            1 + 9 * (fight - 1) / (EarlyRewardStages.Length * EarlyFightsPerStage - 1);
        internal static void InitializeCurrentFacts(GameState s,ContentCatalog catalog)
        {
            if(s.Account.CompletedRunCount>0)s.Account.ResetUnlocked=true;
            foreach(var id in s.Run.CompletedStages)
                if(catalog.Stages.TryGetValue(id,out var stage)&&stage.IsBossStage)
                {if(s.Run.ProgressScopeId==RunRulesetDefinition.StandardScope)s.Account.DefeatedBosses.Add(id);Credit(s,catalog,stage,1,1);}
            foreach(var p in s.Run.StageRequiredClears)
                if(p.Value>0&&catalog.Stages.TryGetValue(p.Key,out var stage)&&!stage.IsBossStage)
                    Credit(s,catalog,stage,StageTraversal.Required(s.Run,stage,s.Account),p.Value);
            foreach(var actor in s.Combat.Actors)if(actor.IsHero&&actor.Life==ActorLifeState.Downed)s.Account.HeroWasDowned=true;
            if(s.Run.ProgressScopeId==RunRulesetDefinition.StandardScope)
                s.Account.HighestResetDepth=Math.Max(s.Account.HighestResetDepth,s.Run.HighestResetDepth);
        }
        internal static void Credit(GameState s,ContentCatalog catalog,StageDefinition stage,int required,long cleared)
        {
            if(s.Run.ProgressScopeId!=RunRulesetDefinition.StandardScope)return;
            var location=catalog.Locations[stage.LocationId];
            int locationIndex=0;
            // World content uses explicit stable location-01..08 IDs; absence is not a free unlock.
            string id=stage.LocationId.Value;
            if(!id.StartsWith("location-",StringComparison.Ordinal)||!int.TryParse(id.Substring(9),out locationIndex)||locationIndex<1)return;
            int index=0;for(int i=0;i<location.StageIds.Count;i++)if(location.StageIds[i]==stage.Id)index=i;
            double fraction=(double)cleared/required;
            if(!stage.IsBossStage && cleared>0 && stage.EncounterIds.Count==stage.BaseRequiredEncounters)
                fraction=(StageTraversal.SourceIndex(stage,required,cleared-1)+1d)/stage.EncounterIds.Count;
            double progress=100d*(index+fraction)/location.ProgressStageCount;
            int depth=70*(locationIndex-1)+(int)Math.Floor(1+69*Math.Min(100,progress)/100);
            s.Run.HighestResetDepth=Math.Max(s.Run.HighestResetDepth,depth);
            if(s.Run.ProgressScopeId==RunRulesetDefinition.StandardScope)
            {
                s.Account.HighestResetDepth=Math.Max(s.Account.HighestResetDepth,s.Run.HighestResetDepth);
                if(locationIndex==1&&progress>=70)s.Account.ResetUnlocked=true;
            }
        }
    }
}
