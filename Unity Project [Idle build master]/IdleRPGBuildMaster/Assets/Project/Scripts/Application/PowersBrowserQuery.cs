using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Domain;

namespace IBM.Application
{
    public sealed class PowerLibraryEntryData
    {
        public PowerDescriptionData Power {get;}
        public bool Unlocked {get;}
        public (GameNumber current, GameNumber required)? Progress {get;}
        public bool? OverseerDefeated {get;}
        internal PowerLibraryEntryData(PowerDescriptionData power, bool unlocked, (GameNumber, GameNumber)? progress = null, bool? overseerDefeated = null)
        {Power=power;Unlocked=unlocked;Progress=progress;OverseerDefeated=overseerDefeated;}
    }
    public sealed class PowersBrowserScreenData
    {
        public string RunId {get;}
        public string ContextId {get;}
        public IReadOnlyList<PowerDescriptionData> Current {get;}
        public IReadOnlyList<PowerLibraryEntryData> Library {get;}
        public (int location,int stage,int battle)? NextChoice {get;}
        public int? NextEndlessChoice {get;}
        public bool ChoiceReady {get;}
        internal PowersBrowserScreenData(string runId,string context,List<PowerDescriptionData> current,List<PowerLibraryEntryData> library,
            (int location,int stage,int battle)? nextChoice,int? nextEndlessChoice,bool choiceReady)
        {RunId=runId;ContextId=context;Current=current.AsReadOnly();Library=library.AsReadOnly();NextChoice=nextChoice;NextEndlessChoice=nextEndlessChoice;ChoiceReady=choiceReady;}
    }
    public sealed partial class GameSession
    {
        PowersBrowserScreenData cachedBrowser;
        GameState browserProgressState;
        readonly HashSet<IBM.Domain.ContentId> cachedOwnedPowers=new HashSet<IBM.Domain.ContentId>();
        readonly HashSet<IBM.Domain.ContentId> cachedUnlockedPowers=new HashSet<IBM.Domain.ContentId>();

        // Membership/content identity excludes combat time, HP, currency and revision.
        // This is a read-only projection, not a new unlock or ownership policy.
        public PowersBrowserScreenData ReadPowersBrowser()
        {
            bool choiceReady=_state.Run.PendingPowerOffer.Count>0;
            var nextChoice=choiceReady||EndlessContent.IsStage(_state.Run.SelectedStageId)?null:NextPowerChoice();
            var endlessChoice=EndlessProgression.PowerChoice;
            int? nextEndlessChoice=!choiceReady && !nextChoice.HasValue && _state.Run.SeasonId == null && EndlessProgression.Accessible(_state.Run) &&
                _catalog.Stages.ContainsKey(EndlessContent.StageId) && !_state.Run.TriggeredMilestones.Contains(endlessChoice.Id)
                ? endlessChoice.Point : (int?)null;
            if(cachedBrowser!=null && (_achievements == null || ReferenceEquals(browserProgressState,_state)) && cachedBrowser.RunId==_state.Run.RunId &&
                cachedBrowser.ChoiceReady==choiceReady&&Nullable.Equals(cachedBrowser.NextChoice,nextChoice)&&
                cachedBrowser.NextEndlessChoice==nextEndlessChoice&&
                cachedOwnedPowers.SetEquals(_state.Run.OwnedPowers) && cachedUnlockedPowers.SetEquals(_state.Account.UnlockedPowers))
                return cachedBrowser;
            var current=new List<PowerDescriptionData>();var library=new List<PowerLibraryEntryData>();
            var ids=new List<IBM.Domain.ContentId>(_catalog.Powers.Keys);ids.Sort();
            var progress = _achievements?.ReadLockedProgress(_state);
            browserProgressState = _state;
            var context=new System.Text.StringBuilder();
            Action<string> append=value=>context.Append(value.Length).Append(':').Append(value);
            append(_state.Run.RunId);append(_catalog.MechanicalHash);
            append(choiceReady?"ready":nextChoice?.ToString()??(nextEndlessChoice.HasValue?"e-"+nextEndlessChoice.Value:"none"));
            foreach(var id in ids)
            {
                var power=ReadPowerDescription(id.Value);
                bool owned=_state.Run.OwnedPowers.Contains(id),unlocked=owned || _state.Account.UnlockedPowers.Contains(id) && ReviewPowers.CanOffer(_state.Account, id);
                if(owned)current.Add(power);
                if (progress != null && progress.TryGetValue(id, out var metric))
                {
                    bool? overseer = id.Value == "N69" ? (bool?)_state.Account.DefeatedBosses.Contains(new ContentId("location-02.boss")) : null;
                    library.Add(new PowerLibraryEntryData(power, unlocked, metric, overseer));
                    if (overseer.HasValue) append(overseer.Value ? "cleared" : "pending");
                    append(metric.current.ToString());
                }
                else library.Add(new PowerLibraryEntryData(power, unlocked));
                append(id.Value);append(owned?"owned":"absent");append(unlocked?"unlocked":"locked");
            }
            if (cachedBrowser != null && cachedBrowser.ContextId == context.ToString()) return cachedBrowser;
            cachedOwnedPowers.Clear();cachedOwnedPowers.UnionWith(_state.Run.OwnedPowers);
            cachedUnlockedPowers.Clear();cachedUnlockedPowers.UnionWith(_state.Account.UnlockedPowers);
            return cachedBrowser=new PowersBrowserScreenData(_state.Run.RunId,context.ToString(),current,library,nextChoice,nextEndlessChoice,choiceReady);
        }

        (int location,int stage,int battle)? NextPowerChoice()
        {
            int number=0;
            var run = _state.Run;
            var rules = ActiveRuleset(run);
            if (rules.SeasonId != null && !rules.UseLocationMilestones) return null;
            bool firstRun = rules.SeasonId == null && _state.Account.CompletedRunCount == 0;
            foreach(var location in _catalog.Locations.Values.Where(location => rules.SeasonId == null
                ? !location.SeasonOnly : rules.IndexOf(location.StageIds[0]) >= 0).OrderBy(l=>l.Id))
            {
                number++;
                foreach (var milestone in location.Milestones.Where(m=>m.Kind==ProgressMilestoneKind.PowerChoice&&
                    (firstRun||!m.FirstRunOnly)&&!_state.Run.TriggeredMilestones.Contains(m.Id))
                    .OrderBy(m=>m.Point))
                {

                    long position=(long)milestone.Point*location.ProgressStageCount;
                    int index=(int)((position-1)/location.ProgressUnits);
                    var stage=_catalog.Stages[location.StageIds[index]];
                    int required=StageTraversal.Required(run,stage,_state.Account);
                    int sourceCount=stage.EncounterIds.Count==stage.BaseRequiredEncounters?stage.EncounterIds.Count:required;
                    long progressWithinStage=position-(long)index*location.ProgressUnits;
                    long sourceSlot=(progressWithinStage*sourceCount+location.ProgressUnits-1)/location.ProgressUnits;
                    int battle=(int)((sourceSlot-1)*required/sourceCount)+1;
                    if (run.CompletedStages.Contains(stage.Id) ||
                        run.StageRequiredClears.TryGetValue(stage.Id, out long cleared) && cleared >= battle) continue;
                    return (number,index+1,battle);
                }
            }
            return null;
        }
    }
}
