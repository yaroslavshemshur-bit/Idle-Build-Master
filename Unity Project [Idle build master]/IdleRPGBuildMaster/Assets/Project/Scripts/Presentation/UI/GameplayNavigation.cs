using System;
using IBM.Application;

namespace IBM.Presentation.UI
{
    public interface IUiAnalyticsPort { void ViewShown(string current,string previous); }
    public enum GameplayPanel { Hero, Equipment, Powers, Reset, Collections, Shop }

    // Optional production adapter implemented by integration task 3. Absence means
    // unavailable, not an empty queue. UI never infers a queue from legacy inventory.
    public interface IEquipmentQueueScreenPort
    {
        EquipmentQueueData ReadEquipmentQueue();
    }
    public interface IEquipmentDecisionPort:IEquipmentQueueScreenPort
    {CommandResult DecideEquipment(string contextId,ulong candidateId,bool sell);}
    public interface IEquipmentInspectionPort
    {void SetEquipmentInspection(string contextId,ulong candidateId);}

    public sealed class EquipmentQueueData
    {
        public string ContextId { get; }
        public int Count { get; }
        public EquipmentSwapData Candidate { get; }
        // Context changes with run/candidate/comparison/price, but not with HP ticks.
        public EquipmentQueueData(string contextId, int count, EquipmentSwapData candidate)
        {
            if(string.IsNullOrEmpty(contextId))throw new ArgumentException("Queue context is required.",nameof(contextId));
            if(count<0||(count==0)!=(candidate==null))throw new ArgumentException("Queue count and candidate disagree.");
            ContextId=contextId;Count=count;Candidate=candidate;
        }
    }
}
