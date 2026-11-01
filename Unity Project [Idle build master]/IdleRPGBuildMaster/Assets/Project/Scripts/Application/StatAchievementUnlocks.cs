using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    public readonly struct StatAchievementDefinition
    {
        public ContentId PowerId { get; }
        public CombatStat Stat { get; }
        public GameNumber Threshold { get; }
        public StatAchievementDefinition(string power, CombatStat stat, long threshold)
        { PowerId=new ContentId(power);Stat=stat;Threshold=GameNumber.FromInt64(threshold); }
    }

    // Approved CE06 subset only. No production binding until CE12/CE13 publishes these Powers.
    public static class PowerStatAchievementRules
    {
        public static IReadOnlyList<StatAchievementDefinition> Ce06 { get; } = Array.AsReadOnly(new[] {
            new StatAchievementDefinition("P014",CombatStat.Strength,1000),
            new StatAchievementDefinition("P015",CombatStat.Agility,10000),
            new StatAchievementDefinition("P016",CombatStat.Agility,1000),
            new StatAchievementDefinition("P017",CombatStat.Accuracy,1000),
            new StatAchievementDefinition("P018",CombatStat.Block,1000),
            new StatAchievementDefinition("P019",CombatStat.Block,10000)
        });
    }

    public sealed class StatAchievementUnlockPolicy
    {
        internal ContentCatalog Catalog { get; }
        private readonly CatalogHeroStatSnapshotProvider _stats;
        public StatAchievementUnlockPolicy(ContentCatalog catalog, BalanceCatalog balance)
        {
            Catalog=catalog??throw new ArgumentNullException(nameof(catalog));
            if(balance==null || !ReferenceEquals(catalog.Balance,balance))
                throw new ArgumentException("Achievement evaluation requires the catalog's compiled balance.");
            foreach(var rule in PowerStatAchievementRules.Ce06)
            {
                if(!catalog.Powers.ContainsKey(rule.PowerId))
                    throw new InvalidOperationException("Achievement Power is absent from this catalog: "+rule.PowerId);
                // These fields are also BalanceHash inputs, so a gate cannot change under an unchanged save hash.
                var selector=balance.Require(new ContentId("power.achievement.stat."+rule.PowerId.Value),BalanceValueKind.Integer).Number;
                var threshold=balance.Require(new ContentId("power.achievement.threshold."+rule.PowerId.Value),BalanceValueKind.Number).Number;
                if(selector!=GameNumber.FromInt64((int)rule.Stat) || threshold!=rule.Threshold)
                    throw new InvalidOperationException("Achievement gate differs from the approved CE06 contract: "+rule.PowerId);
            }
            _stats=new CatalogHeroStatSnapshotProvider(catalog,balance);
        }
        public IReadOnlyList<ContentId> NewlyEligible(GameState committed)
        {
            if(committed==null)throw new ArgumentNullException(nameof(committed));
            if(committed.Combat.IsResolving)throw new InvalidOperationException("Cannot observe uncommitted combat stats.");
            var derived=_stats.Resolve(committed);
            var strength=_stats.ResolvePrimary(committed.Run,committed.Combat,PrimaryStatKind.Strength,committed.Account);
            var agility=_stats.ResolvePrimary(committed.Run,committed.Combat,PrimaryStatKind.Agility,committed.Account);
            var result=new List<ContentId>();
            foreach(var rule in PowerStatAchievementRules.Ce06)
            {
                if(committed.Account.UnlockedPowers.Contains(rule.PowerId))continue;
                GameNumber value;
                switch(rule.Stat)
                {
                    case CombatStat.Strength:value=strength;break;
                    case CombatStat.Agility:value=agility;break;
                    case CombatStat.Accuracy:value=derived.Accuracy;break;
                    case CombatStat.Block:value=derived.Block;break;
                    default:throw new NotSupportedException("No approved CE06 achievement metric: "+rule.Stat);
                }
                if(value.CompareTo(rule.Threshold)>=0)result.Add(rule.PowerId);
            }
            return result.AsReadOnly();
        }
    }

    public readonly struct StatAchievementUnlockResult
    {
        public long Revision { get; }
        public IReadOnlyList<ContentId> NewlyUnlocked { get; }
        public StatAchievementUnlockResult(long revision,IReadOnlyList<ContentId> unlocked)
        { Revision=revision;NewlyUnlocked=unlocked; }
    }

    public sealed partial class GameSession
    {
        // Explicit safe-point API. CE13 must call after each committed action/build transition,
        // before temporary peaks expire; decode/reset do not scan or replay historical achievements.
        public StatAchievementUnlockResult ObserveStatAchievements(StatAchievementUnlockPolicy policy)
        {
            if(policy==null)throw new ArgumentNullException(nameof(policy));
            if(PersistenceRecoveryRequired)throw new SaveRecoveryRequiredException("Restore the session before observing achievements.");
            if(_state.Combat.IsResolving)throw new InvalidOperationException("Cannot observe a resolving combat action.");
            if(!ReferenceEquals(policy.Catalog,_catalog))throw new InvalidOperationException("Achievement policy belongs to another catalog.");
            var eligible=policy.NewlyEligible(_state);
            if(eligible.Count==0)return new StatAchievementUnlockResult(_state.Revision,eligible);
            var draft=_state.Copy();
            foreach(var id in eligible)draft.Account.UnlockedPowers.Add(id);
            draft.Revision=checked(draft.Revision+1);
            _state=draft;
            return new StatAchievementUnlockResult(draft.Revision,eligible);
        }
    }
}
