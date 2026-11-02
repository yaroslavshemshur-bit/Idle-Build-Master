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
        public ContentId? Stage { get; }
        public StatAchievementDefinition(string power, CombatStat stat, long threshold)
        { PowerId=new ContentId(power);Stat=stat;Threshold=GameNumber.FromInt64(threshold); Stage=null; }
        public StatAchievementDefinition(ContentId power, CombatStat stat, GameNumber threshold, ContentId stage)
        { PowerId=power; Stat=stat; Threshold=threshold; Stage=stage; }
    }

    // Approved CE06/CE07 gates, bound by the production composition root.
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
        public static IReadOnlyList<StatAchievementDefinition> Ce07 { get; } = Array.AsReadOnly(new[] {
            new StatAchievementDefinition("P020",CombatStat.Vitality,1000),
            new StatAchievementDefinition("P021",CombatStat.Vitality,10000),
            new StatAchievementDefinition("P022",CombatStat.RegenPerSecond,100000),
            new StatAchievementDefinition("P023",CombatStat.Dexterity,1000000),
            new StatAchievementDefinition("P024",CombatStat.Evasion,100000)
        });
    }

    public sealed class StatAchievementUnlockPolicy
    {
        internal ContentCatalog Catalog { get; }
        private readonly CatalogHeroStatSnapshotProvider _stats;
        private readonly List<StatAchievementDefinition> _rules;
        public bool IncludesCe07 { get; }
        public StatAchievementUnlockPolicy(ContentCatalog catalog, BalanceCatalog balance, bool includeCe07 = false)
        {
            Catalog=catalog??throw new ArgumentNullException(nameof(catalog));
            if(balance==null || !ReferenceEquals(catalog.Balance,balance))
                throw new ArgumentException("Achievement evaluation requires the catalog's compiled balance.");
            IncludesCe07=includeCe07;
            _rules=new List<StatAchievementDefinition>(PowerStatAchievementRules.Ce06);
            if(includeCe07)_rules.AddRange(PowerStatAchievementRules.Ce07);
            foreach(var rule in _rules)
            {
                if(!catalog.Powers.ContainsKey(rule.PowerId))
                    throw new InvalidOperationException("Achievement Power is absent from this catalog: "+rule.PowerId);
                // These fields are also BalanceHash inputs, so a gate cannot change under an unchanged save hash.
                var selector=balance.Require(new ContentId("power.achievement.stat."+rule.PowerId.Value),BalanceValueKind.Integer).Number;
                var threshold=balance.Require(new ContentId("power.achievement.threshold."+rule.PowerId.Value),BalanceValueKind.Number).Number;
                if(selector!=GameNumber.FromInt64((int)rule.Stat) || threshold!=rule.Threshold)
                    throw new InvalidOperationException("Achievement gate differs from the approved CE06/CE07 contract: "+rule.PowerId);
            }
            if(includeCe07 && (!catalog.Powers.ContainsKey(new ContentId("P025")) ||
                balance.Require(new ContentId("power.achievement.metric.P025"),BalanceValueKind.Integer).Number!=GameNumber.One ||
                balance.Require(new ContentId("power.achievement.threshold.P025"),BalanceValueKind.Number).Number!=GameNumber.FromInt64(10000)))
                throw new InvalidOperationException("Invalid approved cumulative ResolvedDamage gate P025.");
            if(includeCe07)
            {
                // Historical scoped catalogs contain only the original Powers.
                for(int index=26;index<=100;index++)
                {
                    var power=new ContentId("P"+index.ToString("000", System.Globalization.CultureInfo.InvariantCulture));
                    if(!catalog.Powers.ContainsKey(power)) continue;
                    var stat=(CombatStat)checked((int)balance.Require(new ContentId("power.achievement.stat."+power.Value),BalanceValueKind.Integer).Number.ToBoundedDouble());
                    var threshold=balance.Require(new ContentId("power.achievement.threshold."+power.Value),BalanceValueKind.Number).Number;
                    int stageNumber=checked((int)balance.Require(new ContentId("power.achievement.stage."+power.Value),BalanceValueKind.Integer).Number.ToBoundedDouble());
                    var stage=new ContentId(string.Format(System.Globalization.CultureInfo.InvariantCulture,"location-{0:00}.stage-{1:00}",stageNumber/100,stageNumber%100));
                    if(!catalog.Stages.ContainsKey(stage) || threshold.CompareTo(GameNumber.Zero)<=0)
                        throw new InvalidOperationException("Invalid Power achievement: "+power);
                    _rules.Add(new StatAchievementDefinition(power,stat,threshold,stage));
                }
            }
            _stats=new CatalogHeroStatSnapshotProvider(catalog,balance);
        }
        public IReadOnlyList<ContentId> NewlyEligible(GameState committed)
            => NewlyEligible(committed,false);

        // Only the dispatcher observes causal boundaries within an unpublished combat draft.
        internal IReadOnlyList<ContentId> NewlyEligible(GameState committed,bool actionBoundary)
        {
            if(committed==null)throw new ArgumentNullException(nameof(committed));
            if(committed.Combat.IsResolving&&!actionBoundary)throw new InvalidOperationException("Cannot observe uncommitted combat stats.");
            var derived=_stats.Resolve(committed);
            var strength=_stats.ResolvePrimary(committed.Run,committed.Combat,PrimaryStatKind.Strength,committed.Account);
            var agility=_stats.ResolvePrimary(committed.Run,committed.Combat,PrimaryStatKind.Agility,committed.Account);
            GameNumber? vitality=null, dexterity=null;
            var result=new List<ContentId>();
            foreach(var rule in _rules)
            {
                if(committed.Account.UnlockedPowers.Contains(rule.PowerId) ||
                    rule.Stage.HasValue && !committed.Account.DiscoveredStages.Contains(rule.Stage.Value)) continue;
                GameNumber value;
                switch(rule.Stat)
                {
                    case CombatStat.Strength:value=strength;break;
                    case CombatStat.Agility:value=agility;break;
                    case CombatStat.Accuracy:value=derived.Accuracy;break;
                    case CombatStat.Block:value=derived.Block;break;
                    case CombatStat.Vitality:
                        if(!vitality.HasValue)vitality=_stats.ResolvePrimary(committed.Run,committed.Combat,PrimaryStatKind.Vitality,committed.Account);
                        value=vitality.Value;break;
                    case CombatStat.Dexterity:
                        if(!dexterity.HasValue)dexterity=_stats.ResolvePrimary(committed.Run,committed.Combat,PrimaryStatKind.Dexterity,committed.Account);
                        value=dexterity.Value;break;
                    case CombatStat.RegenPerSecond:value=derived.RegenPerSecond;break;
                    case CombatStat.Evasion:value=derived.Evasion;break;
                    default:throw new NotSupportedException("No approved achievement metric: "+rule.Stat);
                }
                if(value.CompareTo(rule.Threshold)>=0)result.Add(rule.PowerId);
            }
            var radiation=new ContentId("P025");
            if(IncludesCe07 && !committed.Account.UnlockedPowers.Contains(radiation) &&
                committed.Account.CumulativeDamageTaken.CompareTo(GameNumber.FromInt64(10000))>=0)result.Add(radiation);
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
        private void ObserveDraft(GameState draft)
        {
            if(_achievements==null)return;
            foreach(var id in _achievements.NewlyEligible(draft))draft.Account.UnlockedPowers.Add(id);
        }
        // Explicit safe-point API for other callers. Production observes unpublished drafts at
        // causal action/build boundaries; decode never scans or replays historical achievements.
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
