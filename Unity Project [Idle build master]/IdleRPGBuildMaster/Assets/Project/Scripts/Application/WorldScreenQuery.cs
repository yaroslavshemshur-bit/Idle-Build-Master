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
        public WorldScreenData ReadWorldScreen()
        {
            var locations=new List<WorldLocationData>();int number=0;
            foreach(var location in _catalog.Locations.Values.OrderBy(x=>x.Id))
            {
                var stages=new List<WorldStageData>();int ordinary=0;
                foreach(var id in location.StageIds)
                {
                    var stage=_catalog.Stages[id];if(!stage.IsBossStage)ordinary++;
                    var enemies=new HashSet<string>();var known=new HashSet<string>();bool unknown=false;
                    foreach(var encounterId in stage.EncounterIds)
                    {
                        foreach(var enemy in _catalog.Encounters[encounterId].EnemyIds)enemies.Add(enemy.Value);
                        if(!_catalog.RewardProfiles.TryGetValue(encounterId,out var profile))continue;
                        foreach(var roll in profile.Rolls)
                        {
                            if(roll.Chance<=0)continue;
                            foreach(var entry in _catalog.LootTables[roll.LootTableId].Entries)
                            {
                                if(_catalog.Items[entry.ItemId].EffectIds.Count==0)continue;
                                bool discovered=CollectionRules.All.Any(c=>c.ItemId==entry.ItemId.Value&&CollectionRules.Counter(_state.Account,c.Id)>0)||
                                    _state.Run.Inventory.Any(x=>x.DefinitionId==entry.ItemId);
                                if(discovered)known.Add(entry.ItemId.Value);else unknown=true;
                            }
                        }
                    }
                    string reason=WorldStageReason(id);int index=IndexOf(location.StageIds,id);
                    _state.Run.StageRequiredClears.TryGetValue(id,out long clears);
                    stages.Add(new WorldStageData{Id=id.Value,LocationId=location.Id.Value,Number=stage.IsBossStage?ordinary+1:ordinary,
                        Boss=stage.IsBossStage,Current=id==_state.Run.SelectedStageId,Completed=_state.Run.CompletedStages.Contains(id),
                        Accessible=reason==null,Reason=reason,RequiredStageId=index>0?location.StageIds[index-1].Value:null,
                        Required=StageTraversal.Required(_state.Run,stage,_state.Account),Clears=clears,
                        Enemies=enemies.OrderBy(x=>x).ToArray(),KnownFinds=known.OrderBy(x=>x).ToArray(),UnknownFinds=unknown});
                }
                locations.Add(new WorldLocationData{Id=location.Id.Value,Number=++number,Total=ordinary,
                    Completed=stages.Count(x=>!x.Boss&&x.Completed),Current=stages.Any(x=>x.Current),
                    BossDefeated=stages.Any(x=>x.Boss&&x.Completed),Accessible=stages.Any(x=>x.Accessible||x.Completed),Stages=stages.AsReadOnly()});
            }
            return new WorldScreenData{RunId=_state.Run.RunId,CurrentStageId=_state.Run.SelectedStageId.Value,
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
            if(command.RunId!=draft.Run.RunId||command.ExpectedCurrentStage!=draft.Run.SelectedStageId.Value)return "StaleWorldTarget";
            if(draft.Run.PendingPowerOffer.Count>0)return "PowerChoiceRequired";
            string reason=WorldStageReason(command.StageId);if(reason!=null)return reason;
            if(balance==null)return "BalanceRequired";
            draft.Run.SelectedStageId=command.StageId;draft.Run.AutoPush=false;
            draft.Account.DiscoveredStages.Add(command.StageId);
            GameNumber? retainedHp=null;
            foreach(var actor in draft.Combat.Actors)
                if(actor.IsHero && actor.Life==ActorLifeState.Alive)retainedHp=actor.Hp;
            draft.Combat=new CombatState{Time=draft.Combat.Time};
            var stage=_catalog.Stages[command.StageId];
            if(!stage.IsBossStage&&!draft.Run.StageEncounterRequirements.ContainsKey(stage.Id))
                draft.Run.StageEncounterRequirements[stage.Id]=StageTraversal.Required(draft.Run,stage,draft.Account);
            int Priority(string key)=>checked((int)balance.Require(new ContentId(key),BalanceValueKind.Integer).Number.ToBoundedDouble());
            draft.Combat=new CatalogEncounterFactory(_catalog,balance,Priority("gameplay.priority.attack"),Priority("gameplay.priority.boss")).Prepare(draft).Combat;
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
