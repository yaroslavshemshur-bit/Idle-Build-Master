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

                    new StatAchievementDefinition("N68", CombatStat.Dexterity, 2500),
                    new StatAchievementDefinition("N04", CombatStat.RegenPerSecond, 500),
                    new StatAchievementDefinition("N10", CombatStat.Accuracy, 10000) })
                    if (catalog.Powers.ContainsKey(rule.PowerId)) _rules.Add(rule);
                if (catalog.Powers.ContainsKey(new ContentId("N01")))
                    _rules.Add(new StatAchievementDefinition("N01",CombatStat.Block,checked((long)balance.Require(new ContentId("power.achievement.threshold.N01"),BalanceValueKind.Number).Number.ToBoundedDouble())));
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
            return account.CollectionHistory.NamedItems.Count;
        }

        private void ObserveBuildGates(GameState state, Action<ContentId, long, long> observe)
        {
            var stance = new ContentId("N09");
            if (Catalog.Powers.ContainsKey(stance) && !state.Account.UnlockedPowers.Contains(stance))
            {
                var instances = new HashSet<ulong>(state.Run.EquippedItems.Values);
                long count = 0;
                foreach (var item in state.Run.Inventory) if (instances.Contains(item.InstanceId) && item.Rarity >= ItemRarity.Legendary) count++;
                observe(stance, count, 4);
            }
            var armor = new ContentId("N32");
            if (Catalog.Powers.ContainsKey(armor) && !state.Account.UnlockedPowers.Contains(armor))
            {
                long count = 0;
                var equipped = new HashSet<ulong>(state.Run.EquippedItems.Values);
                foreach (var item in state.Run.Inventory)
                {
                    if (!equipped.Contains(item.InstanceId)) continue;
                    bool Defensive(CombatStat stat) => stat == CombatStat.Vitality || stat == CombatStat.MaxHp || stat == CombatStat.Block;
                    bool defensive = Array.Exists(item.AffixIds, id => Defensive(Catalog.Affixes[id].Target));
                    foreach (var id in Catalog.Items[item.DefinitionId].EffectIds)
                        if (Defensive(Catalog.Effects[id].StatTarget)) defensive = true;
                    if (defensive) count++;
                }
                observe(armor,count,4);
            }
            var breach = new ContentId("N02");
            if (Catalog.Powers.ContainsKey(breach) && !state.Account.UnlockedPowers.Contains(breach))
                observe(breach, CollectionRules.Counter(state.Account, "B1"), 1);
            var equilibrium = new ContentId("N31");
            if (Catalog.Powers.ContainsKey(equilibrium) && !state.Account.UnlockedPowers.Contains(equilibrium))
                observe(equilibrium, FewestPrimaryPurchases(state.Run), 100);
            var echo = new ContentId("N19");
            if (Catalog.Powers.ContainsKey(echo) && !state.Account.UnlockedPowers.Contains(echo)) observe(echo,CompletedNamedCollections(state.Account),3);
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
            var hearts = new ContentId("N47");
            if (Catalog.Powers.ContainsKey(hearts) && !state.Account.UnlockedPowers.Contains(hearts)) progress.Add(hearts, (state.Account.TotalHpLost, GameNumber.FromInt64(100000)));
            var radiation = new ContentId("P025");
            if (IncludesCe07 && !state.Account.UnlockedPowers.Contains(radiation))
                progress.Add(radiation, (state.Account.CumulativeDamageTaken, GameNumber.FromInt64(10000)));
            foreach (var gate in new[] {
                (id: new ContentId("N28"), current: state.Run.LowHealthKills, required: 5),
                (id: new ContentId("N30"), current: state.Account.DebuffVictories, required: 10),
                (id: new ContentId("N49"), current: state.Account.DoubleHitEncounters, required: 20),
                (id: new ContentId("N51"), current: state.Combat.Actors.FindAll(a => a.ConnectedHits > 0).Count, required: 3),
                (id: new ContentId("N44"), current: state.Account.AccuracyBosses.Count, required: 2),
                (id: new ContentId("N60"), current: state.Account.AccuracyBosses.Count, required: 3),
                (id: new ContentId("N56"), current: state.Combat.Actors.FindAll(a => a.WasDodged).Count, required: 3),
                (id: new ContentId("N59"), current: state.Run.DefeatedDualPassiveEnemies.Count, required: 2),
                (id: new ContentId("N07"), current: state.Combat.BestHitStreak, required: 12),
                (id: new ContentId("A02"), current: state.Combat.OpeningAttacks, required: 6),
                (id: new ContentId("A03"), current: state.Combat.Actors.Exists(a => a.MissedThreeTimes) ? 3 : state.Combat.AimMisses, required: 3) })
                if (Catalog.Powers.ContainsKey(gate.id) && !state.Account.UnlockedPowers.Contains(gate.id))
                    progress.Add(gate.id, (GameNumber.FromInt64(gate.current), GameNumber.FromInt64(gate.required)));
            ObserveBuildGates(state, (id, value, threshold) => progress.Add(id, (GameNumber.FromInt64(value), GameNumber.FromInt64(threshold))));
            void Metric(string key, GameNumber value, GameNumber goal)
            {
                var id = new ContentId(key);
                if (Catalog.Powers.ContainsKey(id) && !state.Account.UnlockedPowers.Contains(id))
                    progress[id] = (GameNumber.Min(value,goal),goal);
            }
            void Count(string key,long value,long goal) => Metric(key,GameNumber.FromInt64(value),GameNumber.FromInt64(goal));
            var combat = state.Combat;
            var hundred = GameNumber.FromInt64(100);
            foreach (var location in Catalog.Locations.Values)
            {
                double point = 0;
                for (int i=0; i<location.ProgressStageCount; i++)
                {
                    var stage = Catalog.Stages[location.StageIds[i]];
                    if (state.Run.CompletedStages.Contains(stage.Id)) point = 100d*(i+1)/location.ProgressStageCount;
                    else if (state.Run.StageRequiredClears.TryGetValue(stage.Id,out var cleared) && cleared > 0)
                    {
                        int required = StageTraversal.Required(state.Run,stage,state.Account);
                        double portion = stage.EncounterIds.Count == stage.BaseRequiredEncounters ?
                            (StageTraversal.SourceIndex(stage,required,cleared-1)+1d)/stage.EncounterIds.Count : (double)cleared/required;
                        point = 100d*(i+portion)/location.ProgressStageCount;
                    }
                }
                foreach (var milestone in location.Milestones)
                    if (milestone.Kind == ProgressMilestoneKind.UnlockPower)
                        Count(milestone.RewardId.Value,(long)Math.Floor(point),milestone.Point);
            }
            Count("N67",combat.FuryEligibleAttacks,20);
            resolver ??= _stats.CreateResolver(state);
            var accuracyThreshold = GameNumber.FromInt64(10000);
            Metric("N69",state.Account.UnlockedPowers.Contains(new ContentId("N10")) ? accuracyThreshold : resolver.Resolve(CombatStat.Accuracy),accuracyThreshold);
            Count("P004",state.Account.CompletedRunCount,1);
            Count("P101",state.Account.CompletedRunCount,3);
            Metric("A01",combat.LargestHeroHitShare.Multiply(hundred),GameNumber.FromInt64(50));
            Metric("N03",combat.LargestSurvivedHitShare.Multiply(hundred),GameNumber.FromInt64(50));
            Count("N08",state.Account.StunnedBosses.Count,3);
            if (!combat.StartHp.IsZero) Metric("N11",combat.Overheal,combat.StartHp);
            Count("N12",combat.Actors.Exists(a=>a.DodgedThree)?3:MaxActor(a=>a.DodgesByHero),3);
            Count("N13",combat.Revived?1:0,1);
            Count("N15",string.IsNullOrEmpty(state.Account.FirstArmoredWeapon.Value)?0:1,2);
            var buffTypes = new HashSet<(CombatStat,EffectBasis)>();
            foreach (var effect in combat.Effects)
            {
                var def = Catalog.Effects[effect.DefinitionId];
                if (combat.Actors.Exists(a=>a.IsHero && a.InstanceId==effect.OwnerActorId) && def.Magnitude.CompareTo(GameNumber.One)>0)
                    buffTypes.Add((def.StatTarget,def.Basis));
            }
            if (combat.FeastExpiries.Count>0) buffTypes.Add((CombatStat.Vitality,EffectBasis.Authored));
            Count("N16",buffTypes.Count,3);
            Count("N17",combat.RevivedWeakened?1:0,1);
            Count("N18",combat.MarkedDeaths,2);
            Metric("N20",state.Run.HealedBars,GameNumber.FromInt64(10));
            Count("N25",state.Account.CleanVictories,3);
            Count("N35",state.Run.BossWeaponInstance==0?0:1,2);
            Count("N37",combat.HeroStunned?1:0,1);
            long affordable=0;
            if (!state.Account.UnlockedPowers.Contains(new ContentId("N39")) || !state.Account.UnlockedPowers.Contains(new ContentId("N53")))
                foreach (PrimaryStatKind primary in Enum.GetValues(typeof(PrimaryStatKind)))
                {
                    state.Run.PurchasedStats.TryGetValue(PrimaryStatProgression.Id(primary),out long bought);
                    affordable=Math.Max(affordable,StatPurchaseQuote.Affordable(primary,bought,state.Run.Exp,Catalog.Balance));
                }
            Count("N39",affordable,100);
            Count("N40",state.Run.BlockedStrikes,10);
            Count("N48",(combat.SurvivedBelowHalf?12000000:combat.BelowHalfTime)/1000000,12);
            resolver ??= _stats.CreateResolver(state);
            var speed = ResetRules.FromDouble(resolver.ResolveDerived().AttacksPerSecond);
            Metric("N52",speed,GameNumber.FromInt64(8));
            Metric("N85",speed,GameNumber.FromInt64(10));
            var hero = combat.Actors.Find(actor => actor.IsHero);
            Count("N86",ReviewPowers.Counter(hero,ReviewPowers.AgileStreak),40);
            Metric("N87",GameNumber.Create(ReviewPowers.Counter(hero,ReviewPowers.QuietMicros),-6),GameNumber.FromInt64(10));
            Count("N53",affordable,20);
            Count("N54",Catalog.Stages[state.Run.SelectedStageId].IsBossStage?buffTypes.Count:0,3);
            Count("N55",state.Account.InterruptedEnemies.Count,2);
            Count("N57",combat.Actors.Exists(a=>a.HitThree)?3:MaxActor(a=>a.HitsAgainstHero),3);
            Count("N58",combat.ReflectedSurvived?1:0,1);
            Count("N61",combat.Revived && combat.Time.Microseconds-combat.LastRevive.Microseconds<=10000000?1:0,1);
            Count("N63",MaxActor(a=>a.ConnectedHits),10);
            Count("N64",state.Run.RecentKills.FindAll(t=>combat.Time.Microseconds-t<=30000000).Count,10);
            foreach (var id in Catalog.Powers.Keys)
                if (!state.Account.UnlockedPowers.Contains(id) && !progress.ContainsKey(id)) Count(id.Value,0,1);
            return progress;
            int MaxActor(Func<ActorState,int> metric)
            {
                int value=0;
                foreach(var actor in combat.Actors) if(!actor.IsHero) value=Math.Max(value,metric(actor));
                return value;
            }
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
            var fury = new ContentId("N67");
            if (Catalog.Powers.ContainsKey(fury) && !committed.Account.UnlockedPowers.Contains(fury) && committed.Combat.FuryEligibleAttacks == 20)
                result.Add(fury);
            var strike = new ContentId("N69");
            var accuracyGate = new ContentId("N10");
            if (Catalog.Powers.ContainsKey(strike) && !committed.Account.UnlockedPowers.Contains(strike) &&
                committed.Account.DefeatedBosses.Contains(new ContentId("location-02.boss")) &&
                (committed.Account.UnlockedPowers.Contains(accuracyGate) || result.Contains(accuracyGate)))
                result.Add(strike);
            foreach (var requirement in new[] { ("N52", 8), ("N85", 10) })
            {
                var id = new ContentId(requirement.Item1);
                if (!Catalog.Powers.ContainsKey(id) || committed.Account.UnlockedPowers.Contains(id)) continue;
                resolver ??= combatStats == null ? _stats.CreateResolver(committed) : combatStats(committed.Combat);
                if (resolver.ResolveDerived().AttacksPerSecond >= requirement.Item2) result.Add(id);
            }
            var radiation=new ContentId("P025");
            if(IncludesCe07 && !committed.Account.UnlockedPowers.Contains(radiation) &&
                committed.Account.CumulativeDamageTaken.CompareTo(GameNumber.FromInt64(10000))>=0)result.Add(radiation);
            var bullseye = new ContentId("P101");
            if (Catalog.Powers.ContainsKey(bullseye) && !committed.Account.UnlockedPowers.Contains(bullseye) &&
                committed.Account.CompletedRunCount >= 3) result.Add(bullseye);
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
            CollectionRules.Observe(draft);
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
            var telemetryBefore=_state;
            _state=draft;
            PublishTelemetry(telemetryBefore,draft,IBM.Application.Telemetry.GameFactKind.Eligibility);
            return new StatAchievementUnlockResult(draft.Revision,eligible);
        }
    }
}
