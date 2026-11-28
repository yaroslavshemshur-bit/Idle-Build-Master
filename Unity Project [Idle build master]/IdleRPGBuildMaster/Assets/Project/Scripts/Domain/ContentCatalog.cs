using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Linq;
using System.Text;

namespace IBM.Domain
{
    public sealed class LocationDefinition
    {
        public ContentId Id { get; }
        public IReadOnlyList<ContentId> StageIds { get; }
        public bool SeasonOnly { get; }
        public int ProgressUnits { get; }
        public int ProgressStageCount { get; }
        public IReadOnlyList<ProgressMilestone> Milestones { get; }
        public LocationDefinition(ContentId id, IReadOnlyList<ContentId> stageIds, int progressUnits = 100,
            IReadOnlyList<ProgressMilestone> milestones = null, int progressStageCount = 0, bool seasonOnly = false)
        {
            if (progressUnits <= 0) throw new ArgumentOutOfRangeException(nameof(progressUnits));
            Id = id; StageIds = Copy(stageIds); ProgressUnits = progressUnits; SeasonOnly = seasonOnly;
            ProgressStageCount = progressStageCount == 0 ? StageIds.Count : progressStageCount;
            if (ProgressStageCount <= 0 || ProgressStageCount > StageIds.Count)
                throw new ArgumentOutOfRangeException(nameof(progressStageCount));
            Milestones = Copy(milestones ?? Array.Empty<ProgressMilestone>());
            var ids = new HashSet<ContentId>();
            foreach (var milestone in Milestones)
                if (milestone.Point > progressUnits || !ids.Add(milestone.Id))
                    throw new ArgumentException("Invalid or duplicate location milestone: " + milestone.Id);
        }
        internal static IReadOnlyList<T> Copy<T>(IReadOnlyList<T> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var result = new T[source.Count];
            for (int i = 0; i < result.Length; i++) result[i] = source[i];
            return Array.AsReadOnly(result);
        }
    }

    public sealed class StageDefinition
    {
        public ContentId Id { get; }
        public ContentId LocationId { get; }
        public IReadOnlyList<ContentId> EncounterIds { get; }
        public int BaseRequiredEncounters { get; }
        public bool IsBossStage { get; }
        public StageDefinition(ContentId id, ContentId locationId, IReadOnlyList<ContentId> encounterIds, int baseRequiredEncounters, bool isBossStage)
        {
            if (baseRequiredEncounters <= 0) throw new ArgumentOutOfRangeException(nameof(baseRequiredEncounters));
            Id = id; LocationId = locationId; EncounterIds = LocationDefinition.Copy(encounterIds);
            BaseRequiredEncounters = baseRequiredEncounters; IsBossStage = isBossStage;
        }
    }

    public sealed class EnemyDefinition
    {
        public ContentId Id { get; }
        public GameNumber MaxHp { get; }
        public GameNumber MinDamage { get; }
        public GameNumber MaxDamage { get; }
        public SimDuration AttackInterval { get; }
        public IReadOnlyList<string> Tags { get; }
        public ContentId BehaviorId { get; }
        public PrimaryAttributes? Primary { get; }
        public double DistanceFromHero { get; }
        public IReadOnlyList<ContentId> PowerIds { get; }
        public GameNumber HpScale { get; }
        public GameNumber DamageScale { get; }
        public IReadOnlyList<ContentId> OnHitEffects { get; }
        public IReadOnlyList<ContentId> PassiveEffects { get; }
        public double StunDurationMultiplier { get; }
        public ContentId SeasonalSource { get; }
        public int CombatMultiplier { get; }
        public int BossRollCount { get; }
        public EnemyDefinition(ContentId id, GameNumber maxHp, GameNumber minDamage, GameNumber maxDamage,
            SimDuration attackInterval, IReadOnlyList<string> tags, ContentId behaviorId,
            PrimaryAttributes? primary = null, double distanceFromHero = 1d,
            double stunDurationMultiplier = 1d, IReadOnlyList<ContentId> passiveEffects = null, IReadOnlyList<ContentId> onHitEffects = null, IReadOnlyList<ContentId> powerIds = null, GameNumber? hpScale = null, GameNumber? damageScale = null,
            ContentId seasonalSource = default, int combatMultiplier = 1, int bossRollCount = 2)
        {
            if (maxHp.CompareTo(GameNumber.Zero) <= 0 || minDamage.CompareTo(GameNumber.Zero) < 0 ||
                maxDamage.CompareTo(minDamage) < 0 || attackInterval.Microseconds <= 0)
                throw new ArgumentException("Enemy stats or attack interval are invalid.");
            if (double.IsNaN(distanceFromHero) || double.IsInfinity(distanceFromHero) || distanceFromHero < 0d)
                throw new ArgumentOutOfRangeException(nameof(distanceFromHero));
            if (double.IsNaN(stunDurationMultiplier) || double.IsInfinity(stunDurationMultiplier) ||
                stunDurationMultiplier < 0d || stunDurationMultiplier > 1d)
                throw new ArgumentOutOfRangeException(nameof(stunDurationMultiplier));
            Id = id; MaxHp = maxHp; MinDamage = minDamage; MaxDamage = maxDamage;
            AttackInterval = attackInterval; Tags = LocationDefinition.Copy(tags); BehaviorId = behaviorId;
            Primary = primary;
            DistanceFromHero = distanceFromHero;
            StunDurationMultiplier = stunDurationMultiplier;
            OnHitEffects = LocationDefinition.Copy(onHitEffects ?? Array.Empty<ContentId>());
            PassiveEffects = LocationDefinition.Copy(passiveEffects ?? Array.Empty<ContentId>());
            PowerIds = LocationDefinition.Copy(powerIds ?? Array.Empty<ContentId>());
            if (combatMultiplier < 1 || bossRollCount < 0)
                throw new ArgumentOutOfRangeException(nameof(combatMultiplier));
            SeasonalSource = seasonalSource; CombatMultiplier = combatMultiplier; BossRollCount = bossRollCount;
            HpScale = hpScale ?? GameNumber.One; DamageScale = damageScale ?? GameNumber.One;
            if (HpScale.CompareTo(GameNumber.Zero) <= 0 || DamageScale.CompareTo(GameNumber.Zero) <= 0) throw new ArgumentException("Invalid enemy scaling.");
        }
    }

    public sealed class EncounterDefinition
    {
        public ContentId Id { get; }
        public IReadOnlyList<ContentId> EnemyIds { get; }
        public GameNumber ExpBudget { get; }
        public ContentId LootTableId { get; }
        public EncounterDefinition(ContentId id, IReadOnlyList<ContentId> enemyIds, GameNumber expBudget, ContentId lootTableId)
        {
            if (expBudget.CompareTo(GameNumber.Zero) < 0) throw new ArgumentOutOfRangeException(nameof(expBudget));
            Id = id; EnemyIds = LocationDefinition.Copy(enemyIds); ExpBudget = expBudget; LootTableId = lootTableId;
        }
    }

    public enum EffectOperation { ModifyStat, DealDamage, Heal, ApplyStatus, DelayAttack, RepeatAttack, IgnoreBlock, Revive, SpawnEnemy, ModifyReward, RedirectAttack, RollDamageTwice, ChargedRedirect, HeavySwing, BalancePrimaries, Cover, HunterMark, SwitchStance, ReservePrimaries, PeriodicBarrier }
    public enum EffectTrigger { Passive, OnAttack, OnHit, OnMiss, OnCrit, OnKill, OnDamageDealt, OnIncomingAttack, OnHitTaken, OnBlock, OnEvade, OnDamageTaken, OnDeath, OnRevive, OnEncounterStart, OnEnemyDeath, OnEncounterWin, CombatCondition }

    public enum EffectRecipient { Legacy, Hero, HitTarget, IncomingSource, PrimaryEnemy, Caster }
    public enum EffectBasis { Authored, PrimaryMissingHp, ResolvedDamage, RecipientMitigatedDamage, MaxDamage, AttackFrequency, BlockAbsorption, IncomingDamage }

    public sealed class EffectDefinition
    {
        public const string KineticStrikeBuff = "N52.kinetic";
        public const string ReturningFuryBuff = "N61.tempo";
        public const string AcidShellDebuff = "N57.acid";
        public const string DeftHandBuff = "N68.focus";
        public const string BattleFuryBuff = "N67.fury";
        public const int DeftHandStackLimit = 50;
        public const int KineticStrikeStackLimit = 25;

        public StatModifier AuthoredModifier { get; }
        public GameNumber AdditiveMultiplier(int stacks) =>
            GameNumber.One.Add(Magnitude.Subtract(GameNumber.One).Multiply(GameNumber.FromInt64(stacks)));
        public EffectRecipient Recipient { get; }
        public EffectBasis Basis { get; }
        public ContentId Id { get; }
        public EffectTrigger Trigger { get; }
        public EffectOperation Operation { get; }
        public GameNumber Magnitude { get; }
        public double Probability { get; }
        public IReadOnlyList<ContentId> ChildEffectIds { get; }
        public CombatStat StatTarget { get; }
        public StatModifierKind StatKind { get; }
        public CombatStat SourceStat { get; }
        public SimDuration Duration { get; }
        public SimDuration Cooldown { get; }
        public EffectDefinition(ContentId id, EffectTrigger trigger, EffectOperation operation, GameNumber magnitude,
            double probability, IReadOnlyList<ContentId> childEffectIds, CombatStat statTarget = default,
            StatModifierKind statKind = StatModifierKind.Flat, CombatStat sourceStat = default,
            SimDuration duration = default, SimDuration cooldown = default,
            EffectRecipient recipient = EffectRecipient.Legacy, EffectBasis basis = EffectBasis.Authored)
        {
            if (!Enum.IsDefined(typeof(EffectTrigger), trigger) || !Enum.IsDefined(typeof(EffectOperation), operation) ||
                double.IsNaN(probability) || double.IsInfinity(probability) || probability < 0 || probability > 1)
                throw new ArgumentException("Effect trigger, operation or probability is invalid.");
            Id = id; Trigger = trigger; Operation = operation; Magnitude = magnitude; Probability = probability;
            ChildEffectIds = LocationDefinition.Copy(childEffectIds);
            if (!Enum.IsDefined(typeof(CombatStat), statTarget) ||
                !Enum.IsDefined(typeof(StatModifierKind), statKind) ||
                !Enum.IsDefined(typeof(CombatStat), sourceStat))
                throw new ArgumentException("Effect stat expression is invalid.");
            StatTarget = statTarget; StatKind = statKind; SourceStat = sourceStat;
            AuthoredModifier = new StatModifier(statTarget, statKind, magnitude, sourceStat);
            Duration = duration;
            Cooldown = cooldown;
            if (!Enum.IsDefined(typeof(EffectRecipient), recipient) || !Enum.IsDefined(typeof(EffectBasis), basis))
                throw new ArgumentException("Unknown effect recipient or basis.");
            Recipient = recipient; Basis = basis;
        }
    }

    public sealed class PowerDefinition
    {
        public ContentId Id { get; }
        public IReadOnlyList<ContentId> EffectIds { get; }
        public PowerDefinition(ContentId id, IReadOnlyList<ContentId> effectIds) { Id = id; EffectIds = LocationDefinition.Copy(effectIds); }
    }

    public sealed class ItemDefinition
    {
        public ContentId Id { get; }
        public string Slot { get; }
        public IReadOnlyList<ContentId> EffectIds { get; }
        public ItemDefinition(ContentId id, string slot, IReadOnlyList<ContentId> effectIds)
        {
            if (string.IsNullOrWhiteSpace(slot)) throw new ArgumentException("Item slot is required.", nameof(slot));
            Id = id; Slot = slot; EffectIds = LocationDefinition.Copy(effectIds);
        }
    }

    public sealed class LootEntry
    {
        public ContentId ItemId { get; }
        public double Weight { get; }
        public LootEntry(ContentId itemId, double weight)
        {
            if (double.IsNaN(weight) || double.IsInfinity(weight) || weight <= 0) throw new ArgumentOutOfRangeException(nameof(weight));
            ItemId = itemId; Weight = weight;
        }
    }

    public sealed class LootTableDefinition
    {
        public ContentId Id { get; }
        public IReadOnlyList<LootEntry> Entries { get; }
        public LootTableDefinition(ContentId id, IReadOnlyList<LootEntry> entries) { Id = id; Entries = LocationDefinition.Copy(entries); }
    }

    public sealed class ContentCatalog
    {
        public IReadOnlyDictionary<ContentId, LocationDefinition> Locations { get; }
        public IReadOnlyList<LocationDefinition> CampaignLocations { get; }
        public IReadOnlyDictionary<ContentId, StageDefinition> Stages { get; }
        public IReadOnlyDictionary<ContentId, EncounterDefinition> Encounters { get; }
        public IReadOnlyDictionary<ContentId, EnemyDefinition> Enemies { get; }
        public IReadOnlyDictionary<ContentId, EffectDefinition> Effects { get; }
        public IReadOnlyDictionary<ContentId, PowerDefinition> Powers { get; }
        public IReadOnlyDictionary<ContentId, ItemDefinition> Items { get; }
        public IReadOnlyDictionary<ContentId, LootTableDefinition> LootTables { get; }
        public IReadOnlyDictionary<ContentId, BossCycleDefinition> BossCycles { get; }
        public IReadOnlyDictionary<ContentId, EncounterRewardProfileDefinition> RewardProfiles { get; }
        public IReadOnlyDictionary<ContentId, PowerExpModifierDefinition> PowerExpModifiers { get; }
        public IReadOnlyDictionary<ContentId, AffixDefinition> Affixes { get; }
        public AffixRepeatPolicy AffixRepeatPolicy { get; }
        public string MechanicalHash { get; }
        // Exact pre-extension hash, for saves whose only content difference is
        // the newly appended multiplier affix definitions.
        public string LegacyAffixMechanicalHash { get; }
        public string BalanceHash { get; }
        public BalanceCatalog Balance { get; }
        public ContentId StartingStageId { get; }

        public ContentCatalog(IEnumerable<LocationDefinition> locations, IEnumerable<StageDefinition> stages,
            IEnumerable<EncounterDefinition> encounters, IEnumerable<EnemyDefinition> enemies,
            IEnumerable<EffectDefinition> effects, IEnumerable<PowerDefinition> powers,
            IEnumerable<ItemDefinition> items, IEnumerable<LootTableDefinition> lootTables,
            ContentId startingStageId, BalanceCatalog balance = null,
            IEnumerable<BossCycleDefinition> bossCycles = null,
            IEnumerable<EncounterRewardProfileDefinition> rewardProfiles = null,
            IEnumerable<PowerExpModifierDefinition> powerExpModifiers = null,
            IEnumerable<AffixDefinition> affixes = null,
            AffixRepeatPolicy affixRepeatPolicy = AffixRepeatPolicy.Unspecified)
        {
            if (string.IsNullOrEmpty(startingStageId.Value)) throw new ArgumentException("Starting Stage is required.", nameof(startingStageId));
            StartingStageId = startingStageId;
            Balance = balance;
            Locations = Map(locations, x => x.Id, "location"); Stages = Map(stages, x => x.Id, "stage");
            CampaignLocations = Array.AsReadOnly(Locations.Values.Where(location => !location.SeasonOnly).ToArray());
            Encounters = Map(encounters, x => x.Id, "encounter"); Enemies = Map(enemies, x => x.Id, "enemy");
            Effects = Map(effects, x => x.Id, "effect"); Powers = Map(powers, x => x.Id, "power");
            Items = Map(items, x => x.Id, "item"); LootTables = Map(lootTables, x => x.Id, "loot table");
            BossCycles = Map(bossCycles ?? Array.Empty<BossCycleDefinition>(), x => x.Id, "boss cycle");
            RewardProfiles = Map(rewardProfiles ?? Array.Empty<EncounterRewardProfileDefinition>(),
                x => x.EncounterId, "reward profile");
            PowerExpModifiers = Map(powerExpModifiers ?? Array.Empty<PowerExpModifierDefinition>(),
                x => x.PowerId, "Power EXP modifier");
            Affixes = Map(affixes ?? Array.Empty<AffixDefinition>(), x => x.Id, "affix");
            AffixRepeatPolicy = affixRepeatPolicy;
            if (!Enum.IsDefined(typeof(AffixRepeatPolicy), affixRepeatPolicy))
                throw new ArgumentOutOfRangeException(nameof(affixRepeatPolicy));
            ValidateReferences();
            if (!Stages.ContainsKey(StartingStageId)) throw new ArgumentException("Starting Stage is missing: " + StartingStageId);
            BalanceHash = balance?.MechanicalHash;
            MechanicalHash = ComputeHash(BalanceHash, true);
            foreach (var affix in Affixes.Values)
                if (affix.Multiplier) { LegacyAffixMechanicalHash = ComputeHash(BalanceHash, false); break; }
        }

        private static IReadOnlyDictionary<ContentId, T> Map<T>(IEnumerable<T> values, Func<T, ContentId> id, string kind)
        {
            var map = new SortedDictionary<ContentId, T>();
            foreach (var value in values)
            {
                var key = id(value);
                if (string.IsNullOrEmpty(key.Value) || map.ContainsKey(key)) throw new ArgumentException("Missing or duplicate " + kind + " ID: " + key);
                map.Add(key, value);
            }
            return new System.Collections.ObjectModel.ReadOnlyDictionary<ContentId, T>(map);
        }

        private void ValidateReferences()
        {
            foreach (var location in Locations.Values)
                for (int index = 0; index < location.StageIds.Count; index++)
                {
                    var id = location.StageIds[index];
                    if (!Stages.TryGetValue(id, out var stage) || stage.LocationId != location.Id)
                        throw new ArgumentException("Location " + location.Id + " has missing or foreign stage " + id);
                    if (index < location.ProgressStageCount && stage.IsBossStage)
                        throw new ArgumentException("Boss Stage cannot occupy a normalized progress slot: " + id);
                }
            foreach (var enemy in Enemies.Values)
            {
                if (!string.IsNullOrEmpty(enemy.SeasonalSource.Value) &&
                    (!Enemies.TryGetValue(enemy.SeasonalSource, out var source) ||
                     !string.IsNullOrEmpty(source.SeasonalSource.Value)))
                    throw new ArgumentException("Invalid seasonal enemy source: " + enemy.Id);
                foreach (var power in enemy.PowerIds) if (!Powers.ContainsKey(power)) throw new ArgumentException("Unknown enemy power: " + power);
                var unique = new HashSet<ContentId>();
                foreach (var id in enemy.OnHitEffects)
                    if (!unique.Add(id) || !Effects.TryGetValue(id, out var move) || move.Trigger != EffectTrigger.OnHit ||
                        move.Operation != EffectOperation.ModifyStat || move.Duration.Microseconds <= 0)
                        throw new ArgumentException("Invalid enemy on-hit effect: " + enemy.Id + "/" + id);
                foreach (var id in enemy.PassiveEffects)
                    if (!unique.Add(id) || !enemy.Primary.HasValue || !Effects.TryGetValue(id, out var effect) ||
                        effect.Trigger != EffectTrigger.Passive || effect.Operation != EffectOperation.ModifyStat ||
                        effect.Basis != EffectBasis.Authored)
                        throw new ArgumentException("Invalid enemy passive: " + enemy.Id + "/" + id);
            }
            var milestoneIds = new HashSet<ContentId>();
            foreach (var location in Locations.Values)
                foreach (var milestone in location.Milestones)
                {
                    if (!milestoneIds.Add(milestone.Id))
                        throw new ArgumentException("Duplicate milestone ID across Locations: " + milestone.Id);
                    if (milestone.Kind == ProgressMilestoneKind.UnlockPower && !Powers.ContainsKey(milestone.RewardId))
                        throw new ArgumentException("Location " + location.Id + " milestone " + milestone.Id + " has missing Power " + milestone.RewardId);
                    foreach (var option in milestone.FixedOfferOptions)
                        if (!Powers.ContainsKey(option))
                            throw new ArgumentException("Location " + location.Id + " milestone " + milestone.Id + " has missing offer Power " + option);
                }
            foreach (var stage in Stages.Values)
            {
                if (!Locations.ContainsKey(stage.LocationId)) throw new ArgumentException("Stage " + stage.Id + " has missing location " + stage.LocationId);
                if (stage.EncounterIds.Count == 0) throw new ArgumentException("Stage " + stage.Id + " has no encounters.");
                foreach (var id in stage.EncounterIds)
                    if (!Encounters.ContainsKey(id)) throw new ArgumentException("Stage " + stage.Id + " has missing encounter " + id);
            }
            foreach (var encounter in Encounters.Values)
            {
                if (encounter.EnemyIds.Count == 0) throw new ArgumentException("Encounter " + encounter.Id + " has no enemies.");
                foreach (var id in encounter.EnemyIds)
                    if (!Enemies.ContainsKey(id)) throw new ArgumentException("Encounter " + encounter.Id + " has missing enemy " + id);
                if (!string.IsNullOrEmpty(encounter.LootTableId.Value) && !LootTables.ContainsKey(encounter.LootTableId))
                    throw new ArgumentException("Encounter " + encounter.Id + " has missing loot table " + encounter.LootTableId);
            }
            foreach (var cycle in BossCycles.Values)
            {
                bool referenced = false;
                foreach (var enemy in Enemies.Values)
                    if (enemy.BehaviorId == cycle.Id) referenced = true;
                if (!referenced) throw new ArgumentException("Unreferenced Boss cycle: " + cycle.Id);
            }
            foreach (var profile in RewardProfiles.Values)
            {
                if (!Encounters.ContainsKey(profile.EncounterId))
                    throw new ArgumentException("Reward profile has unknown encounter: " + profile.EncounterId);
                foreach (var roll in profile.Rolls)
                    if (roll == null || !LootTables.ContainsKey(roll.LootTableId) ||
                        LootTables[roll.LootTableId].Entries.Count == 0)
                        throw new ArgumentException("Reward roll has missing or empty loot table.");
            }
            foreach (var modifier in PowerExpModifiers.Values)
                if (!Powers.ContainsKey(modifier.PowerId))
                    throw new ArgumentException("EXP modifier has unknown Power: " + modifier.PowerId);
            bool hasProceduralReward = false;
            foreach (var profile in RewardProfiles.Values)
                foreach (var roll in profile.Rolls) if (roll.Procedural) hasProceduralReward = true;
            if (hasProceduralReward && (Affixes.Count == 0 || AffixRepeatPolicy == IBM.Domain.AffixRepeatPolicy.Unspecified))
                throw new ArgumentException("Procedural reward needs authored affixes and repeat policy.");
            foreach (var power in Powers.Values)
                foreach (var id in power.EffectIds)
                    if (!Effects.ContainsKey(id)) throw new ArgumentException("Power " + power.Id + " has missing effect " + id);
            foreach (var item in Items.Values)
                foreach (var id in item.EffectIds)
                    if (!Effects.ContainsKey(id)) throw new ArgumentException("Item " + item.Id + " has missing effect " + id);
            foreach (var table in LootTables.Values)
                foreach (var entry in table.Entries)
                    if (!Items.ContainsKey(entry.ItemId)) throw new ArgumentException("Loot table " + table.Id + " has missing item " + entry.ItemId);
            var marks = new Dictionary<ContentId, int>();
            var path = new List<ContentId>();
            foreach (var effect in Effects.Values) Visit(effect.Id, marks, path);
        }

        private void Visit(ContentId id, Dictionary<ContentId, int> marks, List<ContentId> path)
        {
            if (!Effects.ContainsKey(id)) throw new ArgumentException("Missing child effect " + id);
            if (marks.TryGetValue(id, out int mark))
            {
                if (mark == 1) throw new ArgumentException("Effect dependency cycle: " + string.Join(" -> ", path) + " -> " + id);
                return;
            }
            marks[id] = 1;
            path.Add(id);
            foreach (var child in Effects[id].ChildEffectIds) Visit(child, marks, path);
            path.RemoveAt(path.Count - 1);
            marks[id] = 2;
        }

        private string ComputeHash(string balanceHash, bool includeMultiplierAffixes)
        {
            var text = new StringBuilder();
            if (!string.IsNullOrEmpty(balanceHash)) text.Append("B|").Append(balanceHash).Append('\n');
            text.Append("START|").Append(StartingStageId).Append('\n');
            foreach (var value in Locations.Values)
            {
                text.Append("L|").Append(value.Id).Append('|').Append(value.ProgressUnits).Append('|').Append(value.ProgressStageCount);
                if (value.SeasonOnly) text.Append("|season-only");
                foreach (var id in value.StageIds) text.Append('|').Append(id);
                var milestones = new List<ProgressMilestone>(value.Milestones);
                milestones.Sort((left, right) => left.Id.CompareTo(right.Id));
                foreach (var milestone in milestones)
                {
                    text.Append("|M:").Append(milestone.Id).Append(':').Append(milestone.Point).Append(':')
                        .Append((int)milestone.Kind).Append(':').Append(milestone.RewardId).Append(':').Append(milestone.FirstRunOnly);
                    foreach (var option in milestone.FixedOfferOptions) text.Append(':').Append(option);
                }
                text.Append('\n');
            }
            foreach (var value in Stages.Values) { text.Append("S|").Append(value.Id).Append('|').Append(value.LocationId).Append('|').Append(value.BaseRequiredEncounters).Append('|').Append(value.IsBossStage); foreach (var id in value.EncounterIds) text.Append('|').Append(id); text.Append('\n'); }
            foreach (var value in Encounters.Values) { text.Append("C|").Append(value.Id).Append('|').Append(value.ExpBudget).Append('|').Append(value.LootTableId); foreach (var id in value.EnemyIds) text.Append('|').Append(id); text.Append('\n'); }
            foreach (var value in Enemies.Values) { text.Append("N|").Append(value.Id).Append('|').Append(value.MaxHp).Append('|').Append(value.MinDamage).Append('|').Append(value.MaxDamage).Append('|').Append(value.AttackInterval.Microseconds).Append('|').Append(value.BehaviorId).Append('|').Append(value.DistanceFromHero.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|').Append(value.StunDurationMultiplier.ToString("R", System.Globalization.CultureInfo.InvariantCulture)); foreach (var power in value.PowerIds) text.Append("|power:").Append(power); if (value.PowerIds.Count > 0) text.Append("|scale:").Append(value.HpScale).Append("|").Append(value.DamageScale); foreach (var move in value.OnHitEffects) text.Append("|onhit:").Append(move); foreach (var passive in value.PassiveEffects) text.Append("|passive:").Append(passive); foreach (var tag in value.Tags) text.Append('|').Append(tag); if (value.Primary.HasValue) { var p = value.Primary.Value; text.Append("|P|").Append(p.Strength).Append('|').Append(p.Vitality).Append('|').Append(p.Agility).Append('|').Append(p.Dexterity); } if (!string.IsNullOrEmpty(value.SeasonalSource.Value)) text.Append("|season:").Append(value.SeasonalSource).Append('|').Append(value.CombatMultiplier).Append('|').Append(value.BossRollCount); text.Append('\n'); }
            foreach (var value in Effects.Values) { text.Append("F|").Append(value.Id).Append('|').Append((int)value.Trigger).Append('|').Append((int)value.Operation).Append('|').Append(value.Magnitude).Append('|').Append(value.Probability.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|').Append((int)value.StatTarget).Append('|').Append((int)value.StatKind).Append('|').Append((int)value.SourceStat).Append('|').Append(value.Duration.Microseconds).Append('|').Append(value.Cooldown.Microseconds); if (value.Recipient != EffectRecipient.Legacy || value.Basis != EffectBasis.Authored) text.Append("|context|").Append((int)value.Recipient).Append('|').Append((int)value.Basis); foreach (var id in value.ChildEffectIds) text.Append('|').Append(id); text.Append('\n'); }
            foreach (var value in Powers.Values) { text.Append("P|").Append(value.Id); foreach (var id in value.EffectIds) text.Append('|').Append(id); text.Append('\n'); }
            foreach (var value in Items.Values) { text.Append("I|").Append(value.Id).Append('|').Append(value.Slot); foreach (var id in value.EffectIds) text.Append('|').Append(id); text.Append('\n'); }
            foreach (var value in LootTables.Values) { text.Append("T|").Append(value.Id); foreach (var entry in value.Entries) text.Append('|').Append(entry.ItemId).Append(':').Append(entry.Weight.ToString("R", System.Globalization.CultureInfo.InvariantCulture)); text.Append('\n'); }
            foreach (var value in BossCycles.Values)
                text.Append("BOSS|").Append(value.Id).Append('|').Append(value.NormalPhaseId).Append('|')
                    .Append(value.FortifyPhaseId).Append('|').Append(value.ExposedPhaseId).Append('|')
                    .Append(value.NormalDuration.Microseconds).Append('|').Append(value.ExposedDuration.Microseconds)
                    .Append('|').Append(value.FortifyBreakHits).Append('|').Append(value.NormalBlockMultiplier)
                    .Append('|').Append(value.FortifyBlockMultiplier).Append('|').Append(value.ExposedBlockMultiplier).Append('\n');
            foreach (var value in RewardProfiles.Values)
            {
                text.Append("R|").Append(value.EncounterId);
                foreach (var roll in value.Rolls)
                {
                    text.Append('|').Append(roll.LootTableId).Append(':')
                        .Append(roll.Chance.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(':')
                        .Append(roll.RollCount).Append(':').Append(roll.ItemLevel).Append(':').Append(roll.Procedural);
                    foreach (var weight in roll.RarityWeights)
                        text.Append(':').Append(weight.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
                }
                text.Append('\n');
            }
            foreach (var value in PowerExpModifiers.Values)
                text.Append("X|").Append(value.PowerId).Append('|').Append(value.Multiplier).Append('\n');
            text.Append("AFFIX_REPEAT|").Append((int)AffixRepeatPolicy).Append('\n');
            foreach (var value in Affixes.Values)
            {
                if (!includeMultiplierAffixes && value.Multiplier) continue;
                text.Append("AFFIX|").Append(value.Id).Append('|').Append((int)value.Target).Append('|')
                    .Append(value.MagnitudePerPower).Append('|').Append(value.Primary);
                if (value.Multiplier) text.Append("|Multiplier");
                text.Append('\n');
            }
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()))).Replace("-", "").ToLowerInvariant();
        }
    }
}
