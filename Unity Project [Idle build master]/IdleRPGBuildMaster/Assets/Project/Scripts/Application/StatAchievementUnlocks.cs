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
            if (includeCe07)
            {
                foreach (var rule in new[] {
                    new StatAchievementDefinition("N01", CombatStat.Block, 2500),
                    new StatAchievementDefinition("N04", CombatStat.RegenPerSecond, 500),
                    new StatAchievementDefinition("N10", CombatStat.Accuracy, 10000) })
                    if (catalog.Powers.ContainsKey(rule.PowerId)) _rules.Add(rule);
            }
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
            _stats=new CatalogHeroStatSnapshotProvider(catalog,balance);
        }
        private static long FewestPrimaryPurchases(RunState run)
        {
            long minimum = long.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                run.PurchasedStats.TryGetValue(PrimaryStatProgression.Id((PrimaryStatKind)i), out long bought);
                minimum = Math.Min(minimum, bought);
            }
            return minimum;
        }

        private static long CompletedNamedCollections(AccountState account)
        {
            long completed = 0;
            foreach (var track in CollectionRules.All)
                if (track.Unique && CollectionRules.Earned(account, track) > 0) completed++;
            return completed;
        }

        private void ObserveBuildGates(GameState state, Action<ContentId, long, long> observe)
        {
            var breach = new ContentId("N02");
            if (Catalog.Powers.ContainsKey(breach) && !state.Account.UnlockedPowers.Contains(breach))
                observe(breach, CollectionRules.Counter(state.Account, "C003"), 1);
            var equilibrium = new ContentId("N31");
            if (Catalog.Powers.ContainsKey(equilibrium) && !state.Account.UnlockedPowers.Contains(equilibrium))
                observe(equilibrium, FewestPrimaryPurchases(state.Run), 100);
            var relics = new ContentId("N66");
            if (Catalog.Powers.ContainsKey(relics) && !state.Account.UnlockedPowers.Contains(relics))
                observe(relics, CompletedNamedCollections(state.Account), 8);
        }

        internal Dictionary<ContentId, (GameNumber current, GameNumber required)> ReadLockedProgress(GameState state)
        {
            var progress = new Dictionary<ContentId, (GameNumber, GameNumber)>();
            CombatStatResolver resolver = null;
            foreach (var rule in _rules)
            {
                if (state.Account.UnlockedPowers.Contains(rule.PowerId)) continue;
                resolver ??= _stats.CreateResolver(state);
                progress.Add(rule.PowerId, (resolver.Resolve(rule.Stat), rule.Threshold));
            }
            var radiation = new ContentId("P025");
            if (IncludesCe07 && !state.Account.UnlockedPowers.Contains(radiation))
                progress.Add(radiation, (state.Account.CumulativeDamageTaken, GameNumber.FromInt64(10000)));
            foreach (var gate in new[] {
                (id: new ContentId("N59"), current: state.Run.DefeatedDualPassiveEnemies.Count, required: 2),
                (id: new ContentId("N07"), current: state.Combat.BestHitStreak, required: 12),
                (id: new ContentId("A02"), current: state.Combat.OpeningAttacks, required: 6),
                (id: new ContentId("A03"), current: state.Combat.Actors.Exists(a => a.MissedThreeTimes) ? 3 : state.Combat.AimMisses, required: 3) })
                if (Catalog.Powers.ContainsKey(gate.id) && !state.Account.UnlockedPowers.Contains(gate.id))
                    progress.Add(gate.id, (GameNumber.FromInt64(gate.current), GameNumber.FromInt64(gate.required)));
            ObserveBuildGates(state, (id, value, threshold) => progress.Add(id, (GameNumber.FromInt64(value), GameNumber.FromInt64(threshold))));
            return progress;
        }

        public IReadOnlyList<ContentId> NewlyEligible(GameState committed)
            => NewlyEligible(committed,false);

        // Only the dispatcher observes causal boundaries within an unpublished combat draft.
        internal Func<CombatState, CombatStatResolver> BindCombatBuild(GameState draft) => _stats.BindCombatBuild(draft.Run, draft.Account);

        internal IReadOnlyList<ContentId> NewlyEligible(GameState committed,bool actionBoundary, Func<CombatState, CombatStatResolver> combatStats = null)
        {
            if(committed==null)throw new ArgumentNullException(nameof(committed));
            if(committed.Combat.IsResolving&&!actionBoundary)throw new InvalidOperationException("Cannot observe uncommitted combat stats.");
            CombatStatResolver resolver = null;
            var result=new List<ContentId>();
            foreach(var rule in _rules)
            {
                if(committed.Account.UnlockedPowers.Contains(rule.PowerId) ||
                    rule.Stage.HasValue && !committed.Account.DiscoveredStages.Contains(rule.Stage.Value)) continue;
                resolver ??= combatStats == null ? _stats.CreateResolver(committed) : combatStats(committed.Combat);
                if(resolver.Resolve(rule.Stat).CompareTo(rule.Threshold)>=0)result.Add(rule.PowerId);
            }
            var radiation=new ContentId("P025");
            if(IncludesCe07 && !committed.Account.UnlockedPowers.Contains(radiation) &&
                committed.Account.CumulativeDamageTaken.CompareTo(GameNumber.FromInt64(10000))>=0)result.Add(radiation);
            if (!actionBoundary) ObserveBuildGates(committed, (id, value, threshold) => { if (value >= threshold) result.Add(id); });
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
