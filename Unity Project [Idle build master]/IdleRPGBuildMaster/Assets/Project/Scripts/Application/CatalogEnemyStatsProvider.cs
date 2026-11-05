using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    // Enemy primary attributes are authored per encounter profile, then resolved by the same
    // balance graph as the hero. Old synthetic content can still use its direct stat snapshot.
    public sealed class CatalogEnemyStatsProvider : ICombatStatsProvider, ICombatStateStatsProvider
    {
        private readonly ContentCatalog _content;
        private readonly BalanceCatalog _balance;
        private readonly Dictionary<ContentId, DerivedStats> baseline = new Dictionary<ContentId, DerivedStats>();

        public CatalogEnemyStatsProvider(ContentCatalog content, BalanceCatalog balance)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _balance = balance ?? throw new ArgumentNullException(nameof(balance));
        }

        public DerivedStats Resolve(ActorState actor, CombatState combat)
        {
            double frequency = 1;
            var modifiers = new List<StatModifier>();
            foreach (var active in combat.Effects)
                if (active.OwnerActorId == actor.InstanceId)
                {
                    var effect = _content.Effects[active.DefinitionId];
                    // Stun and other timed actions may be active on an enemy without
                    // changing its derived stats. Their handlers own those effects.
                    if (effect.Operation != EffectOperation.ModifyStat) continue;
                    if (effect.Basis == EffectBasis.AttackFrequency) { frequency *= effect.Magnitude.ToBoundedDouble(); continue; }
                    for (int i = 0; i < active.Stacks; i++) modifiers.Add(new StatModifier(effect.StatTarget,
                        effect.StatKind, effect.Magnitude, effect.SourceStat));
                }
            if (frequency == 1 && modifiers.Count == 0 && string.IsNullOrEmpty(actor.SealedPassive.Value)) return Resolve(actor);
            foreach (var passive in _content.Enemies[actor.DefinitionId].PassiveEffects)
                if (passive != actor.SealedPassive) modifiers.Add(_content.Effects[passive].AuthoredModifier);
            if (!_content.Enemies[actor.DefinitionId].Primary.HasValue)
                throw new NotSupportedException("Timed enemy stats require authored primary attributes.");
            return new CombatStatResolver(_content.Enemies[actor.DefinitionId].Primary.Value, _balance, modifiers, attackRateFactor: frequency).ResolveDerived();
        }

        public DerivedStats Resolve(ActorState actor)
        {
            if (actor == null || actor.IsHero) throw new ArgumentException("An enemy actor is required.", nameof(actor));
            if (!_content.Enemies.TryGetValue(actor.DefinitionId, out var enemy))
                throw new InvalidOperationException("Unknown enemy: " + actor.DefinitionId);
            if (enemy.Primary.HasValue)
            {
                if (!baseline.TryGetValue(enemy.Id, out var stats))
                {
                    var passives = new List<StatModifier>();
                    foreach (var id in enemy.PassiveEffects) passives.Add(_content.Effects[id].AuthoredModifier);
                    baseline[enemy.Id] = stats = new CombatStatResolver(enemy.Primary.Value, _balance, passives).ResolveDerived();
                }
                return stats;
            }
            return new DerivedStats(enemy.MinDamage, enemy.MaxDamage, enemy.MaxHp,
                GameNumber.Zero, GameNumber.One, GameNumber.One, GameNumber.Zero,
                1000000d / enemy.AttackInterval.Microseconds);
        }
    }
}
