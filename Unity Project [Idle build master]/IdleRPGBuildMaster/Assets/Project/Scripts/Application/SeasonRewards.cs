using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using IBM.Domain;

namespace IBM.Application
{
    public enum SeasonRewardKind { Skin=1, Power=2, Crystals=3, Egg=4, DirectPet=5 }

    public sealed class SeasonRewardDefinition
    {
        public string MilestoneId { get; }
        public string RewardId { get; }
        public int RequiredDepth { get; }
        public SeasonRewardKind Kind { get; }
        public ContentId TargetId { get; }
        public long Amount { get; }
        public long DuplicateSkinCrystals { get; }
        public SeasonRewardDefinition(string milestoneId,string rewardId,int requiredDepth,SeasonRewardKind kind,
            ContentId targetId=default,long amount=0,long duplicateSkinCrystals=0)
        {
            SeasonProgressState.RewardKey(milestoneId,rewardId);
            if(requiredDepth<1||!Enum.IsDefined(typeof(SeasonRewardKind),kind)||amount<0||duplicateSkinCrystals<0)
                throw new ArgumentException("Invalid seasonal milestone reward.");
            if(kind==SeasonRewardKind.Crystals && (amount<1||!string.IsNullOrEmpty(targetId.Value)) ||
                kind!=SeasonRewardKind.Crystals && (string.IsNullOrWhiteSpace(targetId.Value)||amount!=0) ||
                kind!=SeasonRewardKind.Skin && duplicateSkinCrystals!=0)
                throw new ArgumentException("Reward payload does not match its kind.");
            MilestoneId=milestoneId;RewardId=rewardId;RequiredDepth=requiredDepth;Kind=kind;
            TargetId=targetId;Amount=amount;DuplicateSkinCrystals=duplicateSkinCrystals;
        }
    }

    public sealed class SeasonRewardCatalog
    {
        public string SeasonId { get; }
        public string RulesetRevision { get; }
        public string MechanicalHash { get; }
        public IReadOnlyList<SeasonRewardDefinition> Rewards { get; }
        public SeasonRewardCatalog(string seasonId,string revision,IEnumerable<SeasonRewardDefinition> rewards,
            ContentCatalog content,SkinBonusCatalog skins,PetCatalog pets=null)
        {
            if(string.IsNullOrWhiteSpace(seasonId)||string.IsNullOrWhiteSpace(revision)||rewards==null||content==null||skins==null)
                throw new ArgumentException("Season reward catalog is incomplete.");
            SeasonId=seasonId;RulesetRevision=revision;
            var keys=new HashSet<string>(StringComparer.Ordinal);
            var sorted=new List<SeasonRewardDefinition>();
            foreach(var reward in rewards)
            {
                if(reward==null||!keys.Add(SeasonProgressState.RewardKey(reward.MilestoneId,reward.RewardId))||
                    reward.Kind==SeasonRewardKind.Power&&!content.Powers.ContainsKey(reward.TargetId)||
                    reward.Kind==SeasonRewardKind.Egg&&(!Enum.TryParse<PetRarity>(reward.TargetId.Value,out var rarity)||
                        rarity.ToString()!=reward.TargetId.Value||!PetAccountState.IsEgg(rarity))||
                    reward.Kind==SeasonRewardKind.DirectPet&&(pets==null||!pets.Pets.TryGetValue(reward.TargetId,out var pet)||
                        pet.Rarity!=PetRarity.Unique)||
                    reward.Kind==SeasonRewardKind.Skin&&!skins.Contains(reward.TargetId))
                    throw new ArgumentException("Duplicate or unresolved season reward.",nameof(rewards));
                sorted.Add(reward);
            }
            sorted.Sort((a,b)=>
            {
                int order=a.RequiredDepth.CompareTo(b.RequiredDepth);
                return order!=0?order:StringComparer.Ordinal.Compare(
                    SeasonProgressState.RewardKey(a.MilestoneId,a.RewardId),
                    SeasonProgressState.RewardKey(b.MilestoneId,b.RewardId));
            });
            Rewards=sorted.AsReadOnly();
            var canonical=new StringBuilder("season.rewards.v1\n").Append(seasonId).Append('\n').Append(revision).Append('\n');
            foreach(var reward in sorted)
                canonical.Append(reward.MilestoneId).Append('|').Append(reward.RewardId).Append('|')
                    .Append(reward.RequiredDepth).Append('|').Append((int)reward.Kind).Append('|')
                    .Append(reward.TargetId.Value).Append('|').Append(reward.Amount).Append('|')
                    .Append(reward.DuplicateSkinCrystals).Append('\n');
            using(var sha=SHA256.Create())MechanicalHash=BitConverter.ToString(sha.ComputeHash(
                Encoding.UTF8.GetBytes(canonical.ToString()))).Replace("-","").ToLowerInvariant();
        }
    }

    // Called only from an authoritative online progress transaction, on its draft state.
    // Receipts are recorded alongside the entitlement, unlock or crystal credit.
    internal static class SeasonRewardProcessor
    {
        internal static bool ApplyOnlineDepth(GameState draft,SeasonRewardCatalog catalog,int depth)
        {
            if(draft==null||catalog==null)throw new ArgumentNullException();
            if(depth<0||draft.Run.SeasonId!=catalog.SeasonId||draft.Run.RulesetRevision!=catalog.RulesetRevision||
                !draft.Account.Seasons.TryGetValue(catalog.SeasonId,out var ledger)||ledger.RulesetRevision!=catalog.RulesetRevision)
                throw new InvalidOperationException("Season progress does not match the active run revision.");
            bool buildChanged=false;
            foreach(var reward in catalog.Rewards)
            {
                if(reward.RequiredDepth>depth)break;
                if(reward.Kind is SeasonRewardKind.Egg or SeasonRewardKind.DirectPet && reward.RequiredDepth!=depth)continue;
                var key=SeasonProgressState.RewardKey(reward.MilestoneId,reward.RewardId);
                if(ledger.ProcessedRewards.ContainsKey(key))continue;
                SeasonRewardOutcome outcome;
                switch(reward.Kind)
                {
                    case SeasonRewardKind.Skin:
                        if(draft.Account.Skins.Owns(reward.TargetId))
                        {
                            draft.Account.Rewards.Balance=AccountRewards.Credit(draft.Account.Rewards.Balance,reward.DuplicateSkinCrystals);
                            outcome=SeasonRewardOutcome.SkinCompensated;
                        }
                        else
                        {
                            draft.Account.Skins.GrantGameplay(reward.TargetId);
                            buildChanged=true;
                            outcome=SeasonRewardOutcome.SkinGranted;
                        }
                        break;
                    case SeasonRewardKind.Power:
                        outcome=draft.Account.UnlockedPowers.Add(reward.TargetId)?
                            SeasonRewardOutcome.PowerUnlocked:SeasonRewardOutcome.PowerAlreadyUnlocked;
                        break;
                    case SeasonRewardKind.Crystals:
                        draft.Account.Rewards.Balance=AccountRewards.Credit(draft.Account.Rewards.Balance,reward.Amount);
                        outcome=SeasonRewardOutcome.CrystalsCredited;
                        break;
                    case SeasonRewardKind.Egg:
                        if (draft.Account.Pets.Catalog == null ||
                            !draft.Account.Pets.GrantEgg(Enum.Parse<PetRarity>(reward.TargetId.Value))) continue;
                        outcome = SeasonRewardOutcome.EggGranted;
                        break;
                    case SeasonRewardKind.DirectPet:
                        if (!draft.Account.Pets.GrantUnique(reward.TargetId, draft.Account.Rewards, out bool compensated)) continue;
                        outcome = compensated ? SeasonRewardOutcome.PetCompensated : SeasonRewardOutcome.PetGranted;
                        buildChanged |= !compensated;
                        break;
                    default:throw new InvalidOperationException("Unsupported season reward kind.");
                }
                ledger.RecordReward(reward.MilestoneId,reward.RewardId,outcome);
            }
            ledger.RecordOnlineDepth(depth);
            return buildChanged;
        }
    }
}
