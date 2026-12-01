using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Domain;

namespace IBM.Application
{
    public sealed partial class GameSession
    {
        private IEnumerable<OfflineEncounterCandidate> OfflineRoute(GameState frozen,int enemyBudget)
        {
            var run=frozen.Run;
            if(EndlessContent.IsStage(run.SelectedStageId))
            {
                int spent=0;
                for(int level=run.EndlessLevel;level<=frozen.Account.EndlessBest&&
                    level<=EndlessContent.MaxLevel&&spent<enemyBudget;level++)
                {
                    if(EndlessProgression.IsBossFloor(level))yield break;
                    int maximum=level<=10?1:level<=30?2:3;
                    EncounterDefinition largest=null;
                    foreach(var id in _catalog.Stages[EndlessContent.StageId].EncounterIds)
                    {
                        var candidate=_catalog.Encounters[id];
                        if(candidate.EnemyIds.Count<=maximum&&
                            (largest==null||candidate.EnemyIds.Count>largest.EnemyIds.Count))largest=candidate;
                    }
                    if(largest==null)yield break;
                    yield return new OfflineEncounterCandidate(EndlessContent.StageId,largest.EnemyIds,
                        false,true,true,level);
                    spent+=largest.EnemyIds.Count;
                }
                yield break;
            }
            IReadOnlyList<ContentId> route=run.SeasonId!=null
                ?ActiveRuleset(run).RouteStageIds
                :_catalog.CampaignLocations.SelectMany(x=>x.StageIds).ToArray();
            int index=-1;
            for(int i=0;i<route.Count;i++)if(route[i]==run.SelectedStageId){index=i;break;}
            if(index<0)yield break;
            if(run.CompletedStages.Contains(route[index]))
            {
                int next=index+1;
                while(next<route.Count&&run.CompletedStages.Contains(route[next]))next++;
                if(next>=route.Count)yield break;
                index=next;
            }
            int slots=0;
            for(;index<route.Count&&slots<enemyBudget;index++)
            {
                var stage=_catalog.Stages[route[index]];
                if(stage.IsBossStage||!IsAccessible(run,stage.Id)&&index==0)yield break;
                if(run.CompletedStages.Contains(stage.Id))continue;
                int required=StageTraversal.Required(run,stage,frozen.Account);
                run.StageRequiredClears.TryGetValue(stage.Id,out long cleared);
                for(;cleared<required&&slots<enemyBudget;cleared++)
                {
                    int source=StageTraversal.SourceIndex(stage,required,cleared);
                    var encounter=_catalog.Encounters[stage.EncounterIds[source]];
                    bool frontier=run.SeasonId==null
                        ?OfflineOnlineFrontier.AllowsNextOrdinaryEncounter(frozen.Account,run,stage,cleared)
                        :frozen.Account.Seasons.TryGetValue(run.SeasonId,out var season)&&
                            season.OnlineSourceFrontier.TryGetValue(stage.Id,out long highest)&&source+1L<=highest;
                    yield return new OfflineEncounterCandidate(stage.Id,encounter.EnemyIds,false,frontier,cleared+1==required);
                    slots+=encounter.EnemyIds.Count;
                }
            }
        }

        private static bool OfflineCanDefeat(DerivedStats hero,DerivedStats enemy,BalanceCatalog balance)
        {
            // Frozen passive build, minimum damage, expected hit rate, no triggered effects.
            // Comparing GameNumbers keeps late-game magnitudes outside floating-point overflow.
            double attacks=Math.Floor(2d*hero.AttacksPerSecond);
            if(attacks<1d)return false;
            long count=attacks>=long.MaxValue?long.MaxValue:(long)attacks;
            double hit=CombatMath.HitChance(hero,enemy,balance);
            long basis=(long)Math.Floor(hit*1000000d);
            var perHit=CombatMath.ApplyBlock(hero.MinDamage.Multiply(CriticalRules.Expected(hero)),enemy.Block,balance);
            var dealt=perHit.Multiply(GameNumber.FromInt64(count)).Multiply(GameNumber.FromInt64(basis))
                .Divide(GameNumber.FromInt64(1000000));
            var needed=enemy.MaxHp.Add(enemy.RegenPerSecond.Multiply(GameNumber.FromInt64(2)));
            if(dealt.CompareTo(needed)<0)return false;
            double enemyAttacks=Math.Ceiling(2d*enemy.AttacksPerSecond);
            if(enemyAttacks>=long.MaxValue)return false;
            var incoming=CombatMath.ApplyBlock(enemy.MaxDamage,hero.Block,balance)
                .Multiply(GameNumber.FromInt64((long)enemyAttacks));
            return incoming.Multiply(PetDamageMultiplier(hero.PetDamageReduction)).CompareTo(hero.MaxHp)<0;
        }

        private OfflineTraversalPlan PlanOfflineTraversal(GameState frozen,BalanceCatalog balance,decimal eligibleSeconds)
        {
            if(!frozen.Run.AutoPush||eligibleSeconds<2m)
                return OfflineTraversalPlanner.Plan(eligibleSeconds,false,Array.Empty<OfflineEncounterCandidate>(),id=>true);
            var passiveAccount=frozen.Account.Copy();
            passiveAccount.Advertisements.CombatBoostExpiresUtcTicks=0;
            var hero=new CatalogHeroStatSnapshotProvider(_catalog,balance)
                .Resolve(frozen.Run,new CombatState(),passiveAccount);
            var enemies=new CatalogEnemyStatsProvider(_catalog,balance);
            var endlessVerdicts=new Dictionary<int,bool>();
            int budget=checked((int)Math.Min(int.MaxValue,decimal.Floor(eligibleSeconds/2m)));
            return OfflineTraversalPlanner.Plan(eligibleSeconds,frozen.Run.AutoPush,OfflineRoute(frozen,budget),(candidate,id)=>
            {
                if(candidate.EndlessLevel>0)
                {
                    if(endlessVerdicts.TryGetValue(candidate.EndlessLevel,out bool known))return known;
                    int maximum=candidate.EndlessLevel<=10?1:candidate.EndlessLevel<=30?2:3;
                    foreach(var encounterId in _catalog.Stages[EndlessContent.StageId].EncounterIds)
                    {
                        var encounter=_catalog.Encounters[encounterId];
                        if(encounter.EnemyIds.Count>maximum)continue;
                        foreach(var possible in encounter.EnemyIds)
                            if(!OfflineCanDefeat(hero,enemies.Resolve(new ActorState
                                {DefinitionId=possible,EndlessLevel=candidate.EndlessLevel}),balance))
                            {endlessVerdicts[candidate.EndlessLevel]=false;return false;}
                    }
                    endlessVerdicts[candidate.EndlessLevel]=true;
                    return true;
                }
                return OfflineCanDefeat(hero,enemies.Resolve(new ActorState{DefinitionId=id}),balance);
            });
        }

        private void ApplyOfflineTraversal(GameState draft,OfflineTraversalPlan plan)
        {
            if(plan.CompletedEncounters==0)return;
            foreach(var candidate in plan.CompletedCandidates)
            {
                if(candidate.EndlessLevel>0)
                {
                    draft.Run.EndlessCleared=candidate.EndlessLevel;
                    draft.Run.EndlessLevel=Math.Min(EndlessContent.MaxLevel,candidate.EndlessLevel+1);
                    continue;
                }
                var stage=_catalog.Stages[candidate.StageId];
                draft.Run.StageRequiredClears.TryGetValue(stage.Id,out long previous);
                long next=checked(previous+1);
                int required=StageTraversal.Required(draft.Run,stage,draft.Account);
                draft.Run.StageRequiredClears[stage.Id]=next;
                if(draft.Run.ProgressScopeId==RunRulesetDefinition.StandardScope)
                {
                    int accountDepth=draft.Account.HighestResetDepth;
                    bool resetUnlocked=draft.Account.ResetUnlocked;
                    ResetProgress.Credit(draft,_catalog,stage,required,next);
                    draft.Account.HighestResetDepth=accountDepth;
                    draft.Account.ResetUnlocked=resetUnlocked;
                }
                else
                {
                    int depth=ActiveRuleset(draft.Run).DepthAt(_catalog,stage,required,next);
                    draft.Run.HighestResetDepth=Math.Max(draft.Run.HighestResetDepth,depth);
                }
                if(next==required)
                {
                    draft.Run.CompletedStages.Add(stage.Id);
                    draft.Run.CompletedStageOrder.Add(stage.Id);
                    if(draft.Run.SeasonId==null)draft.Account.DiscoveredStages.Add(stage.Id);
                }
            }
            var last=plan.CompletedCandidates[plan.CompletedCandidates.Count-1];
            // Replace the encounter while preserving the clock used by run-level power charges.
            draft.Combat=new CombatState { Time=draft.Combat.Time, PetBattle=draft.Combat.PetBattle?.Carry() };
            if(last.EndlessLevel>0)return;
            var completed=_catalog.Stages[last.StageId];
            if(last.CompletesStage)
            {
                if(draft.Run.SeasonId!=null)draft.Run.SelectedStageId=ActiveRuleset(draft.Run).NextStage(completed.Id);
                else
                {
                    var route=_catalog.CampaignLocations.SelectMany(x=>x.StageIds).ToArray();
                    int position=Array.IndexOf(route,completed.Id);
                    draft.Run.SelectedStageId=position>=0&&position+1<route.Length?route[position+1]:completed.Id;
                }
            }
            else draft.Run.SelectedStageId=completed.Id;
            if(string.IsNullOrEmpty(draft.Run.SelectedStageId.Value))draft.Run.SelectedStageId=completed.Id;
            if(draft.Run.SeasonId==null)draft.Account.DiscoveredStages.Add(draft.Run.SelectedStageId);
        }
    }
}
