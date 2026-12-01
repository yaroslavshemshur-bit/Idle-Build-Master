using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Domain;

namespace IBM.Application
{
    public sealed class WorldStageData
    {
        public string Id,LocationId,Reason,RequiredStageId;
        public int Number,Required; public long Clears;
        public bool Boss,Completed,Current,Accessible,EnablesAutoPush;
        public IReadOnlyList<string> Enemies,KnownFinds;
        public bool UnknownFinds;
        public int? MinItemLevel,MaxItemLevel;
        public GameNumber MinBattleExp,MaxBattleExp;
    }
    public sealed class WorldLocationData
    {
        public string Id; public int Number,Completed,Total; public bool Current,BossDefeated,Accessible;
        public IReadOnlyList<WorldStageData> Stages;
    }
    public sealed class WorldScreenData
    {
        public string RunId,CurrentStageId; public bool MandatoryChoice,AutoPush;
        public IReadOnlyList<WorldLocationData> Locations;
    }
    public sealed class FarmStageCommand:GameCommand
    {
        public string RunId,ExpectedCurrentStage; public ContentId StageId;
        public bool Tutorial { get; }
        public FarmStageCommand(string operation,long revision,string run,string current,ContentId stage,bool tutorial=false):base(operation,revision)
        {RunId=run;ExpectedCurrentStage=current;StageId=stage;Tutorial=tutorial;}
    }
    public sealed partial class GameSession
    {
        sealed class WorldRewardFacts
        {
            public EncounterDefinition MinExp,MaxExp;
            public int? MinLevel,MaxLevel;
        }
        readonly Dictionary<(ContentId stage,int required,long clears,bool repeat),WorldRewardFacts> worldRewardFacts=
            new Dictionary<(ContentId,int,long,bool),WorldRewardFacts>();
        WorldRewardFacts RewardFacts(StageDefinition stage,int depth)
        {
            int required=StageTraversal.Required(_state.Run,stage,_state.Account);
            _state.Run.StageRequiredClears.TryGetValue(stage.Id,out long clears);
            bool repeat=_state.Run.CompletedStages.Contains(stage.Id);
            var key=(stage.Id,required,repeat?0:Math.Min(clears,required-1),repeat);
            if(depth==0&&worldRewardFacts.TryGetValue(key,out var cached))return cached;
            var facts=new WorldRewardFacts();int maxEnemies=depth<=10?1:depth<=30?2:3;
            IEnumerable<ContentId> ids=stage.EncounterIds;
            if(depth==0&&!stage.IsBossStage&&stage.EncounterIds.Count>1)
                ids=repeat?new[]{stage.EncounterIds[stage.EncounterIds.Count-1]}:
                    Enumerable.Range((int)Math.Min(clears,required-1),required-(int)Math.Min(clears,required-1))
                        .Select(clear=>stage.EncounterIds[StageTraversal.SourceIndex(stage,required,clear)]).Distinct();
            foreach(var id in ids)
            {
                var encounter=_catalog.Encounters[id];
                if(depth>0&&encounter.EnemyIds.Count>maxEnemies)continue;
                if(facts.MinExp==null||encounter.ExpBudget.CompareTo(facts.MinExp.ExpBudget)<0)facts.MinExp=encounter;
                if(facts.MaxExp==null||encounter.ExpBudget.CompareTo(facts.MaxExp.ExpBudget)>0)facts.MaxExp=encounter;
                if(!_catalog.RewardProfiles.TryGetValue(id,out var profile))continue;
                foreach(var roll in profile.Rolls)
                {
                    if(roll.Chance<=0||roll.RollCount<=0)continue;
                    int level=depth>0?EndlessContent.EconomyLevel(depth,_catalog.Balance):roll.ItemLevel;
                    facts.MinLevel=facts.MinLevel.HasValue?Math.Min(facts.MinLevel.Value,level):level;
                    facts.MaxLevel=facts.MaxLevel.HasValue?Math.Max(facts.MaxLevel.Value,level):level;
                }
            }
            if(depth==0)worldRewardFacts.Add(key,facts);
            return facts;
        }
        WorldStageData WithRewards(WorldStageData data,StageDefinition stage,int depth=0)
        {
            var facts=RewardFacts(stage,depth);
            data.MinItemLevel=facts.MinLevel;data.MaxItemLevel=facts.MaxLevel;
            int? preview=depth>0?depth:(int?)null;
            if(facts.MinExp!=null)data.MinBattleExp=CatalogEncounterRewardPolicy.ComputeExp(facts.MinExp,_state,_catalog,preview);
            if(facts.MaxExp!=null)data.MaxBattleExp=CatalogEncounterRewardPolicy.ComputeExp(facts.MaxExp,_state,_catalog,preview);
            return data;
        }
        private readonly Dictionary<ContentId, (IReadOnlyList<string> enemies, IReadOnlyList<string> finds)> worldFacts = new Dictionary<ContentId, (IReadOnlyList<string>, IReadOnlyList<string>)>();

        private (IReadOnlyList<string> enemies, IReadOnlyList<string> finds) StageFacts(StageDefinition stage)
        {
            if (worldFacts.TryGetValue(stage.Id, out var facts)) return facts;
            var enemies = new HashSet<string>(StringComparer.Ordinal);
            var finds = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var encounterId in stage.EncounterIds)
            {
                foreach (var enemy in _catalog.Encounters[encounterId].EnemyIds) enemies.Add(enemy.Value);
                if (!_catalog.RewardProfiles.TryGetValue(encounterId, out var rewards)) continue;
                foreach (var roll in rewards.Rolls)
                    if (roll.Chance > 0)
                    {
                        if(roll.RarityWeights.Count==7 && roll.RarityWeights[6]>0)
                            foreach(var item in _catalog.Items.Keys)if(CollectionRules.IsNamedItem(item))finds.Add(item.Value);
                        foreach (var entry in _catalog.LootTables[roll.LootTableId].Entries)
                            if (_catalog.Items[entry.ItemId].EffectIds.Count > 0) finds.Add(entry.ItemId.Value);
                    }
            }
            facts = (Array.AsReadOnly(enemies.OrderBy(id => id).ToArray()), Array.AsReadOnly(finds.OrderBy(id => id).ToArray()));
            worldFacts.Add(stage.Id, facts);
            return facts;
        }

        public WorldScreenData ReadWorldScreen()
        {
            var discoveredItems = new HashSet<string>(_state.Run.Inventory.Select(item => item.DefinitionId.Value), StringComparer.Ordinal);
            foreach(var item in _state.Account.CollectionHistory.NamedItems)discoveredItems.Add(item.Value);
            var locations=new List<WorldLocationData>();int number=0;
            var route = _state.Run.SeasonId == null ? null : ActiveRuleset(_state.Run);
            var locationList = route == null ? _catalog.CampaignLocations :
                route.RouteStageIds.Select(id => _catalog.Locations[_catalog.Stages[id].LocationId]).Distinct().ToArray();
            foreach(var location in locationList)
            {
                if(location.Id==EndlessContent.LocationId)
                {
                    int frontier=Math.Min(EndlessContent.MaxLevel,_state.Run.EndlessCleared+1);
                    var levels=new SortedSet<int>{1,frontier};
                    if(_state.Run.EndlessCleared>0)levels.Add(_state.Run.EndlessCleared);
                    for(int e=Math.Max(1,_state.Run.EndlessLevel-4);e<=Math.Min(frontier,_state.Run.EndlessLevel+5);e++)levels.Add(e);
                    var endless=new List<WorldStageData>();
                    foreach(int e in levels)endless.Add(WithRewards(new WorldStageData{Id=EndlessProgression.Address(e),LocationId=location.Id.Value,Number=e,Required=1,Clears=e<=_state.Run.EndlessCleared?1:0,Completed=e<=_state.Run.EndlessCleared,Current=EndlessContent.IsStage(_state.Run.SelectedStageId)&&e==_state.Run.EndlessLevel,Accessible=EndlessProgression.Accessible(_state.Run),EnablesAutoPush=EndlessProgression.Address(e)!=EndlessProgression.Current(_state.Run)&&IsFurthestWorldStage(_state.Run,EndlessContent.StageId,e),Reason=EndlessProgression.Accessible(_state.Run)?null:"StageNotAccessible",Enemies=Array.Empty<string>(),KnownFinds=Array.Empty<string>()},_catalog.Stages[EndlessContent.StageId],e));
                    locations.Add(new WorldLocationData{Id=location.Id.Value,Number=++number,Total=frontier,Completed=_state.Run.EndlessCleared,Current=EndlessContent.IsStage(_state.Run.SelectedStageId),Accessible=EndlessProgression.Accessible(_state.Run),Stages=endless.AsReadOnly()});
                    continue;
                }
                var stages=new List<WorldStageData>();int ordinary=0;
                foreach(var id in location.StageIds)
                {
                    if (route != null && route.IndexOf(id) < 0) continue;
                    var stage=_catalog.Stages[id];if(!stage.IsBossStage)ordinary++;
                    var facts = StageFacts(stage);
                    var known = new List<string>();
                    foreach (var item in facts.finds)
                        if (discoveredItems.Contains(item)) known.Add(item);
                    bool unknown = known.Count != facts.finds.Count;
                    string reason=WorldStageReason(id);
                    int index=route == null ? IndexOf(location.StageIds,id) : route.IndexOf(id);
                    var sequence=route?.RouteStageIds ?? location.StageIds;
                    string previous=index>0 && _catalog.Stages[sequence[index-1]].LocationId==location.Id
                        ? sequence[index-1].Value : null;
                    _state.Run.StageRequiredClears.TryGetValue(id,out long clears);
                    stages.Add(WithRewards(new WorldStageData{Id=id.Value,LocationId=location.Id.Value,Number=stage.IsBossStage?ordinary+1:ordinary,
                        Boss=stage.IsBossStage,Current=id==_state.Run.SelectedStageId,Completed=_state.Run.CompletedStages.Contains(id),
                        EnablesAutoPush=reason==null&&id!=_state.Run.SelectedStageId&&IsFurthestWorldStage(_state.Run,id),
                        Accessible=reason==null,Reason=reason,RequiredStageId=previous,
                        Required=StageTraversal.Required(_state.Run,stage,_state.Account),Clears=clears,
                        Enemies=facts.enemies,KnownFinds=known.AsReadOnly(),UnknownFinds=unknown},stage));
                }
                locations.Add(new WorldLocationData{Id=location.Id.Value,Number=++number,Total=ordinary,
                    Completed=stages.Count(x=>!x.Boss&&x.Completed),Current=stages.Any(x=>x.Current),
                    BossDefeated=stages.Any(x=>x.Boss&&x.Completed),Accessible=stages.Any(x=>x.Accessible||x.Completed),Stages=stages.AsReadOnly()});
            }
            return new WorldScreenData{RunId=_state.Run.RunId,CurrentStageId=EndlessProgression.Current(_state.Run),
                MandatoryChoice=_state.Run.PendingPowerOffer.Count>0,AutoPush=_state.Run.AutoPush,Locations=locations.AsReadOnly()};
        }
        string WorldStageReason(ContentId id)
        {
            if(!_catalog.Stages.TryGetValue(id,out var stage))return "UnknownStage";
            if(stage.IsBossStage&&_state.Run.CompletedStages.Contains(id))return "BossAlreadyCompleted";
            return IsAccessible(_state.Run,id)?null:"StageNotAccessible";
        }
        string FarmStage(GameState draft,FarmStageCommand command,BalanceCatalog balance)
        {
            if(command.RunId!=draft.Run.RunId||command.ExpectedCurrentStage!=EndlessProgression.Current(draft.Run))return "StaleWorldTarget";
            var targetId=command.StageId;
            if(EndlessProgression.TryLevel(command.StageId.Value,out int endlessLevel))
            {
                if(!EndlessProgression.Accessible(draft.Run)||endlessLevel>Math.Min(EndlessContent.MaxLevel,draft.Run.EndlessCleared+1))return "StageNotAccessible";
                targetId=EndlessContent.StageId;draft.Run.EndlessLevel=endlessLevel;
            }
            if(draft.Run.PendingPowerOffer.Count>0)return "PowerChoiceRequired";
            string reason=WorldStageReason(targetId);if(reason!=null)return reason;
            if(balance==null)return "BalanceRequired";
            draft.Run.AutoPush=command.ExpectedCurrentStage!=command.StageId.Value&&IsFurthestWorldStage(draft.Run,targetId,draft.Run.EndlessLevel);
            draft.Account.DiscoveredStages.Add(targetId);
            draft.Run.SelectedStageId=targetId;
            GameNumber? retainedHp=null;
            ActorState downedHero=null;
            ScheduledEvent? recovery=null;
            var downedStartedAt=draft.Combat.DownedStartedAt;
            var downedPolicy=draft.Combat.DownedAttackPolicy;
            foreach(var actor in draft.Combat.Actors)
                if(actor.IsHero)
                {
                    if(actor.Life==ActorLifeState.Alive)retainedHp=actor.Hp;
                    else if(actor.Life==ActorLifeState.Downed)downedHero=actor.Copy();
                }
            if(downedHero!=null)
                foreach(var entry in draft.Combat.PendingEvents)
                    if(entry.Kind==ScheduledEventKind.Revive&&entry.Owner.Value==downedHero.InstanceId)
                    {recovery=entry;break;}
            var previousCombat=draft.Combat;
            draft.Combat=new CombatState{Time=previousCombat.Time,PetBattle=previousCombat.PetBattle?.Carry()};
            var stage=_catalog.Stages[targetId];
            if(!stage.IsBossStage&&!draft.Run.StageEncounterRequirements.ContainsKey(stage.Id))
                draft.Run.StageEncounterRequirements[stage.Id]=StageTraversal.Required(draft.Run,stage,draft.Account);
            int Priority(string key)=>checked((int)balance.Require(new ContentId(key),BalanceValueKind.Integer).Number.ToBoundedDouble());
            var prepared=new CatalogEncounterFactory(_catalog,balance,Priority("gameplay.priority.attack"),Priority("gameplay.priority.boss")).Prepare(draft);
            EnemyPowerRules.Record(_catalog,draft.Run,prepared.Combat);
            draft.Combat=prepared.Combat;draft.Random.Combat=prepared.GenerationRandom.Copy();
            foreach(var actor in draft.Combat.Actors)if(!actor.IsHero&&!EndlessContent.IsEnemy(actor.DefinitionId))draft.Account.SeenEnemyModels.Add(actor.DefinitionId);
            if(downedHero!=null)
            {
                if(!recovery.HasValue)throw new InvalidOperationException("Downed hero has no recovery event.");
                // Travel abandons the old encounter, while recovery remains on its
                // original simulation clock. A fresh encounter starts after revival.
                draft.Combat.Active=false;
                draft.Combat.EncounterRewardClaimed=true;
                draft.Combat.Actors[0]=downedHero;
                draft.Combat.DownedStartedAt=downedStartedAt;
                draft.Combat.DownedAttackPolicy=downedPolicy;
                draft.Combat.PendingEvents.Clear();
                var oldRecovery=recovery.Value;
                draft.Combat.PendingEvents.Add(new ScheduledEvent(oldRecovery.Due,oldRecovery.PhasePriority,1,
                    oldRecovery.Kind,oldRecovery.Owner,oldRecovery.OwnerRevision,oldRecovery.DefinitionId));
                draft.Combat.NextScheduleSequence=2;
            }
            else if(retainedHp.HasValue)
            {
                var hero=draft.Combat.Actors[0];
                var previousHero = previousCombat.Actors.Find(actor => actor.IsHero);
                bool lostHealth = previousHero.PowerCounters.ContainsKey(ReviewPowers.LostHealth);
                bool inspired = previousHero.PowerCounters.TryGetValue(ReviewPowers.Inspiration, out long value) && value == 1;
                hero.Hp = lostHealth || inspired
                    ? CombatMath.RebaseCurrentHp(retainedHp.Value, previousHero.MaxHp, hero.MaxHp)
                    : GameNumber.Min(retainedHp.Value, hero.MaxHp);
                if (hero.Hp != hero.MaxHp) hero.PowerAmounts.Remove(ReviewPowers.Cover);
                hero.RegenAnchorHp=hero.Hp;
                hero.RegenAnchorAt=draft.Combat.Time;
            }
            if(EffectLifetimeController.HasPersistentHeroState(previousCombat))
            {
                var effects=new EffectLifetimeController(_catalog,Priority("gameplay.priority.effect_expiry"));
                draft.Combat=effects.CarryHeroEffects(previousCombat,draft.Combat,draft.Run,draft.Account,onlyPersistent:true);
            }
            return null;
        }

        bool IsFurthestWorldStage(RunState run,ContentId targetId,int endlessLevel=0)
        {
            if (run.SeasonId != null)
            {
                var next = ActiveRuleset(run).NextStage(targetId);
                return string.IsNullOrEmpty(next.Value) || !IsAccessible(run, next);
            }
            if(_catalog.Stages.ContainsKey(EndlessContent.StageId)&&EndlessProgression.Accessible(run))
                return EndlessContent.IsStage(targetId)&&run.EndlessCleared<EndlessContent.MaxLevel&&endlessLevel==run.EndlessCleared+1;
            var location=_catalog.Locations[_catalog.Stages[targetId].LocationId];
            var nextLocation=AdjacentLocation(location.Id,true);
            if(nextLocation!=null&&IsAccessible(run,nextLocation.StageIds[0]))return false;
            int nextStage=IndexOf(location.StageIds,targetId)+1;
            return nextStage==location.StageIds.Count||!IsAccessible(run,location.StageIds[nextStage]);
        }
    }
}
