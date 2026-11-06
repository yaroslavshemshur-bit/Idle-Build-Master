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
        public bool Boss,Completed,Current,Accessible;
        public IReadOnlyList<string> Enemies,KnownFinds;
        public bool UnknownFinds;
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
        public FarmStageCommand(string operation,long revision,string run,string current,ContentId stage):base(operation,revision)
        {RunId=run;ExpectedCurrentStage=current;StageId=stage;}
    }
    public sealed partial class GameSession
    {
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
            foreach(var location in _catalog.Locations.Values.OrderBy(x=>x.Id))
            {
                if(location.Id==EndlessContent.LocationId)
                {
                    int frontier=Math.Min(EndlessContent.MaxLevel,_state.Run.EndlessCleared+1);
                    var levels=new SortedSet<int>{1,frontier};
                    if(_state.Run.EndlessCleared>0)levels.Add(_state.Run.EndlessCleared);
                    for(int e=Math.Max(1,_state.Run.EndlessLevel-4);e<=Math.Min(frontier,_state.Run.EndlessLevel+5);e++)levels.Add(e);
                    var endless=new List<WorldStageData>();
                    foreach(int e in levels)endless.Add(new WorldStageData{Id=EndlessProgression.Address(e),LocationId=location.Id.Value,Number=e,Required=1,Clears=e<=_state.Run.EndlessCleared?1:0,Completed=e<=_state.Run.EndlessCleared,Current=EndlessContent.IsStage(_state.Run.SelectedStageId)&&e==_state.Run.EndlessLevel,Accessible=EndlessProgression.Accessible(_state.Run),Reason=EndlessProgression.Accessible(_state.Run)?null:"StageNotAccessible",Enemies=Array.Empty<string>(),KnownFinds=Array.Empty<string>()});
                    locations.Add(new WorldLocationData{Id=location.Id.Value,Number=++number,Total=frontier,Completed=_state.Run.EndlessCleared,Current=EndlessContent.IsStage(_state.Run.SelectedStageId),Accessible=EndlessProgression.Accessible(_state.Run),Stages=endless.AsReadOnly()});
                    continue;
                }
                var stages=new List<WorldStageData>();int ordinary=0;
                foreach(var id in location.StageIds)
                {
                    var stage=_catalog.Stages[id];if(!stage.IsBossStage)ordinary++;
                    var facts = StageFacts(stage);
                    var known = new List<string>();
                    foreach (var item in facts.finds)
                        if (discoveredItems.Contains(item)) known.Add(item);
                    bool unknown = known.Count != facts.finds.Count;
                    string reason=WorldStageReason(id);int index=IndexOf(location.StageIds,id);
                    _state.Run.StageRequiredClears.TryGetValue(id,out long clears);
                    stages.Add(new WorldStageData{Id=id.Value,LocationId=location.Id.Value,Number=stage.IsBossStage?ordinary+1:ordinary,
                        Boss=stage.IsBossStage,Current=id==_state.Run.SelectedStageId,Completed=_state.Run.CompletedStages.Contains(id),
                        Accessible=reason==null,Reason=reason,RequiredStageId=index>0?location.StageIds[index-1].Value:null,
                        Required=StageTraversal.Required(_state.Run,stage,_state.Account),Clears=clears,
                        Enemies=facts.enemies,KnownFinds=known.AsReadOnly(),UnknownFinds=unknown});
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
            draft.Run.SelectedStageId=targetId;draft.Run.AutoPush=false;
            draft.Account.DiscoveredStages.Add(targetId);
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
            draft.Combat=new CombatState{Time=draft.Combat.Time};
            var stage=_catalog.Stages[targetId];
            if(!stage.IsBossStage&&!draft.Run.StageEncounterRequirements.ContainsKey(stage.Id))
                draft.Run.StageEncounterRequirements[stage.Id]=StageTraversal.Required(draft.Run,stage,draft.Account);
            int Priority(string key)=>checked((int)balance.Require(new ContentId(key),BalanceValueKind.Integer).Number.ToBoundedDouble());
            var prepared=new CatalogEncounterFactory(_catalog,balance,Priority("gameplay.priority.attack"),Priority("gameplay.priority.boss")).Prepare(draft);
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
                return null;
            }
            if(retainedHp.HasValue)
            {
                var hero=draft.Combat.Actors[0];
                hero.Hp=GameNumber.Min(retainedHp.Value,hero.MaxHp);
                hero.RegenAnchorHp=hero.Hp;
                hero.RegenAnchorAt=draft.Combat.Time;
            }
            return null;
        }
    }
}
