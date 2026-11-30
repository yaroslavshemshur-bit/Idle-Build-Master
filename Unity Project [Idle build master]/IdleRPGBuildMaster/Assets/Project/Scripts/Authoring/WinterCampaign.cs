using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using IBM.Application;
using IBM.Domain;

namespace IBM.Authoring
{
    // Appends the winter route to the compiled campaign without changing its definitions.
    public static class WinterCampaign
    {
        public const string EventId = "event.winter";
        public const int LocationCount = 8;
        public const int BossMilestoneInterval = 10;
        public const string LocationPrefix = EventId + ".location-";
        public const string ActorPrefix = EventId + ".actor.";

        static readonly string[][] Families =
        {
            new[] { "goblin", "hare", "gingerbread" },
            new[] { "tree", "hare", "ice_golem" },
            new[] { "snow_guard", "ice_golem", "goblin" },
            new[] { "trial_warden", "snow_guard", "tree" },
            new[] { "bound_frost_spirit", "chainbreaker_imp", "ice_golem" },
            new[] { "forged_swordling", "bound_frost_spirit", "trial_warden" },
            new[] { "gift_mimic", "chainbreaker_imp", "forged_swordling" },
            new[] { "royal_star_sentinel", "snow_guard", "gift_mimic" }
        };

        public static ContentCatalog AddRewardPowers(ContentCatalog winter)
        {
            var ice = new ContentId(ReviewPowers.IceShield);
            var fire = new ContentId(ReviewPowers.ScorchingBarrier);
            EffectDefinition Passive(ContentId power, string suffix, CombatStat stat, GameNumber factor) =>
                new(new ContentId(power.Value + "." + suffix), EffectTrigger.Passive, EffectOperation.ModifyStat, factor,
                    1, System.Array.Empty<ContentId>(), stat, StatModifierKind.Multiplier);
            var iceVitality = Passive(ice, "vit", CombatStat.Vitality, GameNumber.FromInt64(2));
            var fireEvasion = Passive(fire, "evasion", CombatStat.Evasion, GameNumber.Create(5, -1));
            var fireStrength = Passive(fire, "str", CombatStat.Strength, GameNumber.FromInt64(2));
            var fireVitality = Passive(fire, "vit", CombatStat.Vitality, GameNumber.FromInt64(3));
            var iceSlow = new EffectDefinition(new ContentId(ReviewPowers.IceSlow), EffectTrigger.CombatCondition,
                EffectOperation.ModifyStat, GameNumber.Create(5, -1), 1, System.Array.Empty<ContentId>(),
                CombatStat.AttackFrequency, StatModifierKind.Multiplier, duration: SimDuration.FromSeconds(3),
                recipient: EffectRecipient.HitTarget, basis: EffectBasis.AttackFrequency);
            var effects = new[] { iceVitality, iceSlow, fireEvasion, fireStrength, fireVitality };
            var powers = new[]
            {
                new PowerDefinition(ice, new[] { iceVitality.Id, iceSlow.Id }),
                new PowerDefinition(fire, new[] { fireEvasion.Id, fireStrength.Id, fireVitality.Id })
            };
            var balance = winter.Balance.WithAdditionalValues(powers.Select(power =>
                new KeyValuePair<ContentId, BalanceValue>(new ContentId("power.offer.weight." + power.Id.Value),
                    new BalanceValue(BalanceValueKind.Number, GameNumber.One))));
            return new ContentCatalog(winter.Locations.Values, winter.Stages.Values, winter.Encounters.Values,
                winter.Enemies.Values, winter.Effects.Values.Concat(effects), winter.Powers.Values.Concat(powers),
                winter.Items.Values, winter.LootTables.Values, winter.StartingStageId, balance, winter.BossCycles.Values,
                winter.RewardProfiles.Values, winter.PowerExpModifiers.Values, winter.Affixes.Values, winter.AffixRepeatPolicy);
        }

        public static string LocationId(int number) => LocationPrefix + number.ToString("00", CultureInfo.InvariantCulture);

        public static ContentCatalog Extend(ContentCatalog campaign, out IReadOnlyList<ContentId> route)
        {
            var locations = new List<LocationDefinition>();
            var stages = new List<StageDefinition>();
            var encounters = new Dictionary<ContentId, EncounterDefinition>();
            var enemies = new Dictionary<ContentId, EnemyDefinition>();
            var profiles = new List<EncounterRewardProfileDefinition>();
            var seasonRoute = new List<ContentId>();

            for (int number = 1; number <= LocationCount; number++)
            {
                var source = campaign.Locations[new ContentId("location-" + number.ToString("00", CultureInfo.InvariantCulture))];
                var location = new ContentId(LocationId(number));
                int multiplier = number <= 4 ? 2 : 4;
                var family = Families[number - 1];
                var stageIds = new List<ContentId>();
                int encounterOrdinal = 0;
                StageDefinition lastNormal = null;
                foreach (var stageId in source.StageIds)
                {
                    var original = campaign.Stages[stageId];
                    var snowStageId = new ContentId(location.Value + stageId.Value.Substring(source.Id.Value.Length));
                    var battleIds = new List<ContentId>();
                    foreach (var encounterId in original.EncounterIds)
                    {
                        var winterEncounterId = new ContentId(location.Value + ".battle-" + (++encounterOrdinal).ToString("D3", CultureInfo.InvariantCulture));
                        var encounter = campaign.Encounters[encounterId];
                        var actors = new List<ContentId>();
                        for (int slot = 0; slot < encounter.EnemyIds.Count; slot++)
                        {
                            var enemy = campaign.Enemies[encounter.EnemyIds[slot]];
                            string art = original.IsBossStage ? "boss_" + number.ToString("00", CultureInfo.InvariantCulture) :
                                family[(encounterOrdinal - 1 + slot) % family.Length];
                            var actorId = new ContentId(ActorPrefix + art + ":" + location.Value + ":" + enemy.Id.Value);
                            if (!enemies.ContainsKey(actorId))
                            {
                                int rollCount = original.IsBossStage ? (number == LocationCount ? 5 : 3) : 0;
                                enemies.Add(actorId, new EnemyDefinition(actorId, enemy.MaxHp, enemy.MinDamage, enemy.MaxDamage,
                                    enemy.AttackInterval, enemy.Tags, enemy.BehaviorId, enemy.Primary, enemy.DistanceFromHero,
                                    enemy.StunDurationMultiplier, enemy.PassiveEffects, enemy.OnHitEffects, enemy.PowerIds,
                                    seasonalSource: enemy.Id, combatMultiplier: multiplier, bossRollCount: rollCount));
                            }
                            actors.Add(actorId);
                        }
                        encounters.Add(winterEncounterId, new EncounterDefinition(winterEncounterId, actors,
                            encounter.ExpBudget, encounter.LootTableId));
                        if (campaign.RewardProfiles.TryGetValue(encounterId, out var profile))
                            profiles.Add(new EncounterRewardProfileDefinition(winterEncounterId, profile.Rolls));
                        battleIds.Add(winterEncounterId);
                    }
                    var winterStage = new StageDefinition(snowStageId, location, battleIds, original.BaseRequiredEncounters, original.IsBossStage);
                    stages.Add(winterStage);
                    stageIds.Add(snowStageId);
                    if (!original.IsBossStage) lastNormal = winterStage;
                }
                if (number == LocationCount)
                {
                    var farmId = new ContentId(location.Value + ".farm");
                    stages.Add(new StageDefinition(farmId, location, new[] { lastNormal.EncounterIds.Last() }, 1, false));
                    stageIds.Add(farmId);
                }
                var milestones = source.Milestones.Where(m => m.Kind == ProgressMilestoneKind.PowerChoice && !m.FirstRunOnly)
                    .Select(m => new ProgressMilestone(new ContentId(location.Value + m.Id.Value.Substring(source.Id.Value.Length)),
                        m.Point, m.Kind, m.RewardId, false, m.FixedOfferOptions)).ToArray();
                locations.Add(new LocationDefinition(location, stageIds, source.ProgressUnits, milestones,
                    source.ProgressStageCount, seasonOnly: true));
                seasonRoute.AddRange(stageIds);
            }
            route = seasonRoute.AsReadOnly();
            return new ContentCatalog(campaign.Locations.Values.Concat(locations), campaign.Stages.Values.Concat(stages),
                campaign.Encounters.Values.Concat(encounters.Values), campaign.Enemies.Values.Concat(enemies.Values),
                campaign.Effects.Values, campaign.Powers.Values, campaign.Items.Values, campaign.LootTables.Values,
                campaign.StartingStageId, campaign.Balance, campaign.BossCycles.Values, campaign.RewardProfiles.Values.Concat(profiles),
                campaign.PowerExpModifiers.Values, campaign.Affixes.Values, campaign.AffixRepeatPolicy);
        }
    }
}
