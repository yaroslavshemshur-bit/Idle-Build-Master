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
        public static IReadOnlyList<ContentId> Passives(ContentCatalog catalog,ActorState actor)=>AuthoredPassives(catalog.Enemies[actor.DefinitionId], actor).Concat(ActivePowers(catalog,actor).SelectMany(p=>catalog.Powers[p].EffectIds).Where(e=>catalog.Effects[e].Trigger==EffectTrigger.Passive&&catalog.Effects[e].Operation==EffectOperation.ModifyStat)).Distinct().ToArray();
    }
}
