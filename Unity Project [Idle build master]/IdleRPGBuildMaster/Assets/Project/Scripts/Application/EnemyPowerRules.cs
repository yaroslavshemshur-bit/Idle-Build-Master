using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Domain;
namespace IBM.Application
{
    public static class EnemyPowerRules
    {
        internal static bool HasActivePower(ContentCatalog catalog, ActorState actor, ContentId id) =>
            actor.SealedPassive != id && (actor.ExtraPowers.Contains(id) ||
                (!EndlessProgression.HasRolledPowers(actor) && catalog.Enemies[actor.DefinitionId].PowerIds.Contains(id)));

        public static IReadOnlyList<ContentId> Powers(ContentCatalog catalog, ActorState actor)
        {
            var authored = EndlessProgression.HasRolledPowers(actor)
                ? Array.Empty<ContentId>() : catalog.Enemies[actor.DefinitionId].PowerIds;
            return authored.Concat(actor.ExtraPowers).Distinct().OrderBy(id => id).ToArray();
        }

        public static IReadOnlyList<ContentId> ActivePowers(ContentCatalog catalog, ActorState actor) =>
            Powers(catalog, actor).Where(power => power != actor.SealedPassive).ToArray();

        internal static IReadOnlyList<ContentId> BlockablePowers(ContentCatalog catalog, ActorState actor) =>
            ActivePowers(catalog, actor).Where(power =>
                catalog.Powers[power].EffectIds.Any(id => catalog.Effects[id].Trigger != EffectTrigger.Passive) ||
                power.Value is "A02" or "A03" or "N11" or "N12" or "N13" or "N15" or "N16" or "N17" or
                    "N19" or "N20" or "N21" or "N28" or "N30" or "N40" or "N42" or "N44" or "N48" or
                    "N55" or "N58" or "N59" or "N60" or "N64").ToArray();

        internal static IReadOnlyList<ContentId> TriggerPowers(ContentCatalog catalog, ActorState actor, SimTime now)
        {
            var powers = ActivePowers(catalog,actor);
            return ReviewPowers.HasPowerLocks(actor,now)
                ? powers.Where(power => !ReviewPowers.IsPowerBlocked(actor,power,now)).ToArray()
                : powers;
        }

        public static ContentId[] Roll(ContentCatalog catalog, EnemyDefinition enemy, IRandomStream random) =>
            RollDistinct(catalog, enemy.PowerIds, enemy.BossRollCount, random);

        internal static ContentId[] RollEndless(ContentCatalog catalog, int level, IRandomStream random) =>
            RollDistinct(catalog, Array.Empty<ContentId>(), EndlessProgression.RollPowerCount(level, random), random);

        private static ContentId[] RollDistinct(ContentCatalog catalog, IReadOnlyList<ContentId> excluded, int count, IRandomStream random)
        {
            var pool = catalog.Powers.Keys.Where(id => !ReviewPowers.IsHeroOnly(id) && !excluded.Contains(id)).OrderBy(id => id).ToList();
            if (count > pool.Count) throw new InvalidOperationException("Not enough eligible enemy powers.");
            var result = new ContentId[count];
            for (int i = 0; i < result.Length; i++)
            {
                int index = (int)random.NextBounded((uint)pool.Count);
                result[i] = pool[index];
                pool.RemoveAt(index);
            }
            return result;
        }

        internal static void ValidateEndlessRoll(ContentCatalog catalog, ActorState actor)
        {
            int minimum = EndlessProgression.GuaranteedPowers(actor.EndlessLevel);
            int maximum = minimum + (actor.EndlessLevel >= 500 ? 3 : 0);
            var powers = actor.ExtraPowers;
            if (powers.Length < minimum || powers.Length > maximum || powers.Distinct().Count() != powers.Length ||
                powers.Any(id => !catalog.Powers.ContainsKey(id) || ReviewPowers.IsHeroOnly(id)))
                throw new InvalidOperationException("Invalid saved Endless power roll.");
        }
        public static void ValidateRoll(ContentCatalog catalog, ContentId enemy, IReadOnlyList<ContentId> powers)
        {
            if (!catalog.Enemies.TryGetValue(enemy, out var definition) || powers == null ||
                powers.Count != definition.BossRollCount || powers.Distinct().Count() != powers.Count ||
                powers.Any(p => !catalog.Powers.ContainsKey(p) || ReviewPowers.IsHeroOnly(p) || definition.PowerIds.Contains(p)))
                throw new InvalidOperationException("Invalid saved boss Power roll.");
        }
        public static void Record(ContentCatalog catalog,RunState run,CombatState combat)
        {
            foreach (var actor in combat.Actors)
            {
                if (actor.IsHero || actor.ExtraPowers.Length == 0 || EndlessProgression.HasRolledPowers(actor)) continue;
                ValidateRoll(catalog, actor.DefinitionId, actor.ExtraPowers);
                if (run.BossPowerRolls.TryGetValue(actor.DefinitionId, out var fixedRoll) && !fixedRoll.SequenceEqual(actor.ExtraPowers))
                    throw new InvalidOperationException("Boss powers changed within a run.");
                run.BossPowerRolls[actor.DefinitionId] = (ContentId[])actor.ExtraPowers.Clone();
            }
        }
        internal static IReadOnlyList<ContentId> AuthoredHitEffects(EnemyDefinition enemy, ActorState actor) =>
            EndlessProgression.HasRolledPowers(actor) ? Array.Empty<ContentId>() : enemy.OnHitEffects;

        internal static IReadOnlyList<ContentId> AuthoredPassives(EnemyDefinition enemy, ActorState actor) =>
            EndlessProgression.HasRolledPowers(actor) ? Array.Empty<ContentId>() : enemy.PassiveEffects;

        public static IReadOnlyList<ContentId> HitEffects(ContentCatalog catalog,ActorState actor)=>AuthoredHitEffects(catalog.Enemies[actor.DefinitionId], actor).Concat(ActivePowers(catalog,actor).SelectMany(p=>catalog.Powers[p].EffectIds).Where(e=>catalog.Effects[e].Trigger==EffectTrigger.OnHit)).Distinct().ToArray();
        internal static IReadOnlyList<ContentId> TriggerHitEffects(ContentCatalog catalog, ActorState actor, SimTime now) =>
            AuthoredHitEffects(catalog.Enemies[actor.DefinitionId], actor)
                .Concat(TriggerPowers(catalog, actor, now).SelectMany(p => catalog.Powers[p].EffectIds)
                    .Where(e => catalog.Effects[e].Trigger == EffectTrigger.OnHit)).Distinct().ToArray();

        public static IReadOnlyList<ContentId> Passives(ContentCatalog catalog,ActorState actor)=>AuthoredPassives(catalog.Enemies[actor.DefinitionId], actor).Concat(ActivePowers(catalog,actor).SelectMany(p=>catalog.Powers[p].EffectIds).Where(e=>catalog.Effects[e].Trigger==EffectTrigger.Passive&&catalog.Effects[e].Operation==EffectOperation.ModifyStat)).Distinct().ToArray();
    }
}
