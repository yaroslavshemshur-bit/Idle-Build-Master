using System;
using IBM.Domain;

namespace IBM.Application
{
    // Enemy primary attributes are authored per encounter profile, then resolved by the same
    // balance graph as the hero. Old synthetic content can still use its direct stat snapshot.
    public sealed class CatalogEnemyStatsProvider : ICombatStatsProvider
    {
        private readonly ContentCatalog _content;
        private readonly BalanceCatalog _balance;

        public CatalogEnemyStatsProvider(ContentCatalog content, BalanceCatalog balance)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _balance = balance ?? throw new ArgumentNullException(nameof(balance));
        }

        public DerivedStats Resolve(ActorState actor)
        {
            if (actor == null || actor.IsHero) throw new ArgumentException("An enemy actor is required.", nameof(actor));
            if (!_content.Enemies.TryGetValue(actor.DefinitionId, out var enemy))
                throw new InvalidOperationException("Unknown enemy: " + actor.DefinitionId);
            if (enemy.Primary.HasValue) return CombatMath.Baseline(enemy.Primary.Value, _balance);
            return new DerivedStats(enemy.MinDamage, enemy.MaxDamage, enemy.MaxHp,
                GameNumber.Zero, GameNumber.One, GameNumber.One, GameNumber.Zero,
                1000000d / enemy.AttackInterval.Microseconds);
        }
    }
}
