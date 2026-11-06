using System;
using System.Collections.Generic;
using System.Linq;

namespace IBM.Domain
{
    // A bounded catalog of combat templates. Stage depth belongs to saved run/actor state.
    // Powers reference the player's definitions: no duplicate magnitudes or proc chances.
    public static class EndlessContent
    {
        public static readonly ContentId LocationId = new ContentId("location-09");
        public static readonly ContentId StageId = new ContentId("location-09.endless");
        public static readonly ContentId GateId = new ContentId("location-08.boss");
        public const int MaxLevel = 1000000;
        public const int CampaignItemLevel = 560;
        // Continue campaign reward formulas in ten-level bands, with an authored step.
        public static int EconomyLevel(int depth, BalanceCatalog balance)
        {
            if (depth < 1 || depth > MaxLevel) throw new ArgumentOutOfRangeException(nameof(depth));
            double step = Tune(balance, "economy.level_step", 10).ToBoundedDouble();
            if (step < 1 || step != Math.Truncate(step) || step > (int.MaxValue - CampaignItemLevel) / ((MaxLevel + 9) / 10))
                throw new InvalidOperationException("Invalid endless economy level step.");
            return checked(CampaignItemLevel + ((depth - 1) / 10 + 1) * (int)step);
        }
        public static bool IsStage(ContentId id) => id == StageId;
        public static bool IsEnemy(ContentId id) => id.Value != null && id.Value.StartsWith("endless.", StringComparison.Ordinal);
        public static GameNumber Power(GameNumber value, int exponent)
        {
            if (exponent < 0) throw new ArgumentOutOfRangeException(nameof(exponent));
            var result = GameNumber.One;
            while (exponent > 0) { if ((exponent & 1) != 0) result = result.Multiply(value); exponent >>= 1; if (exponent != 0) value = value.Multiply(value); }
            return result;
        }
        public static GameNumber Tune(BalanceCatalog balance, string name, long coefficient, int exponent = 0)
        {
            var id = new ContentId("endless." + name);
            return balance != null && balance.Contains(id) ? balance.Require(id, BalanceValueKind.Number).Number : GameNumber.Create(coefficient, exponent);
        }
        public static DerivedStats Scale(DerivedStats s, GameNumber hp, GameNumber damage) =>
            new DerivedStats(s.MinDamage.Multiply(damage), s.MaxDamage.Multiply(damage), s.MaxHp.Multiply(hp),
                s.Block, s.Accuracy, s.Evasion, s.RegenPerSecond, s.AttacksPerSecond);
        public static DerivedStats Campaign(ContentId id, DerivedStats s, BalanceCatalog balance)
        {
            if (id.Value == null || !id.Value.StartsWith("location-", StringComparison.Ordinal) || id.Value.Length < 11 ||
                !int.TryParse(id.Value.Substring(9, 2), out int location) || location < 5 || location > 8) return s;
            return Scale(s, Tune(balance, "campaign." + location + ".hp", 1 << (location - 4)),
                Tune(balance, "campaign." + location + ".damage", new long[] { 15, 20, 30, 40 }[location - 5], -1));
        }
        public static ContentCatalog Extend(ContentCatalog source)
        {
            if (source.Balance == null || !source.Stages.ContainsKey(GateId) || source.Locations.ContainsKey(LocationId)) return source;
            var enemies = source.Enemies.Values.ToList();
            var encounters = source.Encounters.Values.ToList();
            var rewards = source.RewardProfiles.Values.ToList();
            var stage = source.Stages[GateId];
            var bossEncounter = source.Encounters[stage.EncounterIds[0]];
            var boss = source.Enemies[bossEncounter.EnemyIds[0]];
            var bossModifiers = boss.PassiveEffects.Select(id => source.Effects[id].AuthoredModifier).ToArray();
            var reference = Campaign(boss.Id, new CombatStatResolver(boss.Primary.Value, source.Balance, bossModifiers).ResolveDerived(), source.Balance);
            // Curated, fully supported whole powers. Future additions must support every effect.
            string[][] powers = { new[] { "P004", "P007" }, new[] { "P002", "P009" }, new[] { "P001", "P013" }, new[] { "P003", "P011" }, new[] { "P015", "P004" } };
            string[] roles = { "armored", "fast", "grunt", "scout", "elite-armored" };
            var ids = new List<ContentId>();
            var lootSource = source.RewardProfiles.Values.FirstOrDefault(r => r.EncounterId.Value == "location-08.encounter-100");
            for (int count = 1; count <= 3; count++)
                for (int family = 0; family < powers.Length; family++)
                {
                    var actors = new List<ContentId>();
                    for (int slot = 0; slot < count; slot++)
                    {
                        int f = (family + slot * 2) % powers.Length;
                        var id = new ContentId("endless." + count + "." + family + "." + slot);
                        var powerIds = powers[f].Select(p => new ContentId(p)).ToArray();
                        var passives = powerIds.SelectMany(p => source.Powers[p].EffectIds)
                            .Where(e => source.Effects[e].Trigger == EffectTrigger.Passive && source.Effects[e].Operation == EffectOperation.ModifyStat).ToArray();
                        var primary = boss.Primary.Value;
                        var stats = new CombatStatResolver(primary, source.Balance, passives.Select(p => source.Effects[p].AuthoredModifier)).ResolveDerived();
                        var share = GameNumber.One.Divide(GameNumber.FromInt64(count));
                        var hp = reference.MaxHp.Multiply(Tune(source.Balance, "entry.hp", 15, -1)).Multiply(share).Divide(stats.MaxHp);
                        // Same attack-rate baseline per template; direct damage normalized after passive powers.
                        var damage = reference.MinDamage.Add(reference.MaxDamage).Multiply(Tune(source.Balance, "entry.damage", 125, -2)).Multiply(share)
                            .Divide(stats.MinDamage.Add(stats.MaxDamage));
                        damage = damage.Multiply(Decimal(reference.AttacksPerSecond / stats.AttacksPerSecond));
                        enemies.Add(new EnemyDefinition(id, boss.MaxHp, boss.MinDamage, boss.MaxDamage, boss.AttackInterval,
                            new[] { roles[f], "endless" }, default, primary, slot + 1, 1, passives, null, powerIds, hp, damage));
                        actors.Add(id);
                    }
                    var encounterId = new ContentId("endless.encounter." + count + "." + family);
                    ids.Add(encounterId);
                    encounters.Add(new EncounterDefinition(encounterId, actors, source.Encounters[new ContentId("location-08.encounter-100")].ExpBudget, default));
                    if (lootSource != null) rewards.Add(new EncounterRewardProfileDefinition(encounterId, lootSource.Rolls));
                }
            var stages = source.Stages.Values.Concat(new[] { new StageDefinition(StageId, LocationId, ids, 1, false) });
            var locations = source.Locations.Values.Concat(new[] { new LocationDefinition(LocationId, new[] { StageId }, 100, null, 1) });
            return new ContentCatalog(locations, stages, encounters, enemies, source.Effects.Values, source.Powers.Values,
                source.Items.Values, source.LootTables.Values, source.StartingStageId, source.Balance, source.BossCycles.Values,
                rewards, source.PowerExpModifiers.Values, source.Affixes.Values, source.AffixRepeatPolicy);
        }
        static GameNumber Decimal(double number)
        {
            string text = number.ToString("E16", System.Globalization.CultureInfo.InvariantCulture);
            int e = text.IndexOf('E');
            return GameNumber.Parse(text.Substring(0, e).Replace(".", ""), (int.Parse(text.Substring(e + 1), System.Globalization.CultureInfo.InvariantCulture) - 16).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}
