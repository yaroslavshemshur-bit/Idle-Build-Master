using System;
using IBM.Domain;

namespace IBM.Application
{
    // The combat draft, not the caller's pre-advance snapshot, owns active timed modifiers.
    public sealed class CatalogCombatStatsProvider : ICombatStatsProvider, ICombatStateStatsProvider
    {
        private readonly RunState _run;
        private readonly AccountState _account;
        private readonly CatalogHeroStatSnapshotProvider _hero;
        private readonly ICombatStatsProvider _enemy;

        public CatalogCombatStatsProvider(RunState run, ContentCatalog catalog, BalanceCatalog balance,
            ICombatStatsProvider enemy,AccountState account=null)
        {
            _run = run?.Copy() ?? throw new ArgumentNullException(nameof(run));
            _account=account?.Copy();
            _hero = new CatalogHeroStatSnapshotProvider(catalog, balance);
            _enemy = enemy ?? throw new ArgumentNullException(nameof(enemy));
        }

        public DerivedStats Resolve(ActorState actor)
        {
            if (actor == null) throw new ArgumentNullException(nameof(actor));
            if (actor.IsHero) throw new InvalidOperationException("Hero stats require the current combat draft.");
            return _enemy.Resolve(actor);
        }

        public DerivedStats Resolve(ActorState actor, CombatState combat)
        {
            if (actor == null || combat == null) throw new ArgumentNullException();
            return actor.IsHero ? _hero.Resolve(_run, combat,_account) : _enemy is ICombatStateStatsProvider live ? live.Resolve(actor, combat) : _enemy.Resolve(actor);
        }
    }
}
