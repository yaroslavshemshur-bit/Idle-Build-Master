using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    public enum SeasonRewardOutcome
    {
        SkinGranted=1, SkinCompensated=2, PowerUnlocked=3,
        PowerAlreadyUnlocked=4, CrystalsCredited=5, EggGranted=6, PetGranted=7, PetCompensated=8
    }
    public sealed class EquipSkinCommand : GameCommand
    {
        public ContentId SkinId { get; }
        public EquipSkinCommand(string operationId,long expectedRevision,ContentId skinId):base(operationId,expectedRevision)
        { SkinId=skinId; }
    }
    public sealed class MarkSkinViewedCommand : GameCommand
    {
        public ContentId SkinId { get; }
        public MarkSkinViewedCommand(string operationId,long expectedRevision,ContentId skinId):base(operationId,expectedRevision)
        { SkinId=skinId; }
    }
    public sealed class SkinOwnershipView
    {
        public ContentId Equipped { get; }
        public IReadOnlyList<ContentId> Owned { get; }
        public IReadOnlyList<ContentId> Unseen { get; }
        internal SkinOwnershipView(SkinOwnershipState state)
        {
            Equipped=state.Equipped;
            var owned=new HashSet<ContentId>(state.Gameplay);owned.UnionWith(state.Paid);
            var sorted=new List<ContentId>(owned);sorted.Sort();Owned=sorted.AsReadOnly();
            sorted=new List<ContentId>(state.Unseen);sorted.Sort();Unseen=sorted.AsReadOnly();
        }
    }
    public sealed partial class GameSession
    {
        public SkinOwnershipView ReadSkins() => new SkinOwnershipView(_state.Account.Skins);
    }
    // Ownership sources are separate so a full reset can retain confirmed paid rights.
    public sealed class SkinOwnershipState
    {
        internal readonly HashSet<ContentId> Gameplay = new HashSet<ContentId>();
        internal readonly HashSet<ContentId> Paid = new HashSet<ContentId>();
        internal readonly HashSet<ContentId> Unseen = new HashSet<ContentId>();
        internal SkinBonusCatalog CachedCatalog;
        internal Dictionary<CombatStat, GameNumber> CachedFactors;
        public ContentId Equipped { get; private set; }

        public bool Owns(ContentId id) => Gameplay.Contains(id) || Paid.Contains(id);
        public bool GrantGameplay(ContentId id)
        {
            if (string.IsNullOrWhiteSpace(id.Value)) throw new ArgumentException("Skin ID is required.", nameof(id));
            bool newlyOwned = !Owns(id);
            Gameplay.Add(id);
            CachedCatalog=null;
            if (newlyOwned) Unseen.Add(id);
            return newlyOwned;
        }
        public bool GrantPaid(ContentId id)
        {
            if (string.IsNullOrWhiteSpace(id.Value)) throw new ArgumentException("Skin ID is required.", nameof(id));
            bool newlyOwned = !Owns(id);
            Paid.Add(id);
            CachedCatalog=null;
            if (newlyOwned) Unseen.Add(id);
            return newlyOwned;
        }
        public bool Equip(ContentId id)
        {
            if (!string.IsNullOrEmpty(id.Value) && !Owns(id)) return false;
            Equipped = id; return true;
        }
        public bool MarkViewed(ContentId id) => Unseen.Remove(id);
        public void ClearGameplay()
        {
            Gameplay.Clear();
            CachedCatalog=null;
            Unseen.RemoveWhere(id => !Paid.Contains(id));
            if (!string.IsNullOrEmpty(Equipped.Value) && !Paid.Contains(Equipped)) Equipped = default;
        }
        public SkinOwnershipState Copy()
        {
            var copy = new SkinOwnershipState { Equipped = Equipped };
            copy.Gameplay.UnionWith(Gameplay); copy.Paid.UnionWith(Paid); copy.Unseen.UnionWith(Unseen);
            return copy;
        }
        public void Validate()
        {
            if (!string.IsNullOrEmpty(Equipped.Value) && !Owns(Equipped)) throw new InvalidOperationException("Equipped skin is not owned.");
            foreach (var id in Unseen) if (!Owns(id)) throw new InvalidOperationException("Unseen skin is not owned.");
        }
    }

    public sealed class SeasonProgressState
    {
        public string SeasonId { get; }
        public string RulesetRevision { get; }
        public int HighestOnlineDepth { get; private set; }
        public readonly Dictionary<ContentId,long> OnlineSourceFrontier = new Dictionary<ContentId,long>();
        public readonly Dictionary<string,SeasonRewardOutcome> ProcessedRewards =
            new Dictionary<string,SeasonRewardOutcome>(StringComparer.Ordinal);
        public SeasonProgressState(string seasonId, string revision)
        {
            if (string.IsNullOrWhiteSpace(seasonId) || string.IsNullOrWhiteSpace(revision))
                throw new ArgumentException("Season and ruleset revision are required.");
            SeasonId = seasonId; RulesetRevision = revision;
        }
        public void RecordOnlineDepth(int depth)
        {
            if (depth < 0) throw new ArgumentOutOfRangeException(nameof(depth));
            HighestOnlineDepth = Math.Max(HighestOnlineDepth, depth);
        }
        public void RecordOnlineSource(ContentId stage,long sourceSlot)
        {
            if(string.IsNullOrWhiteSpace(stage.Value)||sourceSlot<1)throw new ArgumentOutOfRangeException(nameof(sourceSlot));
            if(!OnlineSourceFrontier.TryGetValue(stage,out var prior)||sourceSlot>prior)
                OnlineSourceFrontier[stage]=sourceSlot;
        }
        public static string RewardKey(string milestoneId,string rewardId)
        {
            if (string.IsNullOrWhiteSpace(milestoneId) || string.IsNullOrWhiteSpace(rewardId) ||
                milestoneId.Contains("\n") || rewardId.Contains("\n"))
                throw new ArgumentException("Milestone and reward IDs are required.");
            return milestoneId + "\n" + rewardId;
        }
        public bool RecordReward(string milestoneId, string rewardId,SeasonRewardOutcome outcome)
        {
            var key=RewardKey(milestoneId,rewardId);
            if(ProcessedRewards.ContainsKey(key))return false;
            if(!Enum.IsDefined(typeof(SeasonRewardOutcome),outcome))throw new ArgumentOutOfRangeException(nameof(outcome));
            ProcessedRewards.Add(key,outcome);return true;
        }
        public SeasonProgressState Copy()
        {
            var copy = new SeasonProgressState(SeasonId, RulesetRevision) { HighestOnlineDepth = HighestOnlineDepth };
            foreach(var receipt in ProcessedRewards)copy.ProcessedRewards.Add(receipt.Key,receipt.Value);
            foreach(var source in OnlineSourceFrontier)copy.OnlineSourceFrontier.Add(source.Key,source.Value);
            return copy;
        }
        internal void RestoreOnlineDepth(int depth) => RecordOnlineDepth(depth);
        internal void RestoreReward(string key,SeasonRewardOutcome outcome)
        {
            if(string.IsNullOrWhiteSpace(key)||!key.Contains("\n")||!Enum.IsDefined(typeof(SeasonRewardOutcome),outcome)||
                ProcessedRewards.ContainsKey(key))throw new InvalidOperationException("Invalid season reward receipt.");
            ProcessedRewards.Add(key,outcome);
        }
    }
}
