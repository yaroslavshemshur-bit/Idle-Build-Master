using System;
using IBM.Domain;

namespace IBM.Application
{
    // The combat draft, not the caller's pre-advance snapshot, owns active timed modifiers.
    public sealed class CatalogCombatStatsProvider : ICombatStatsProvider, ICombatStateStatsProvider
    {
        private readonly Lazy<Func<CombatState, CombatStatResolver>> _resolveHero;
        private readonly ICombatStatsProvider _enemy;

        public CatalogCombatStatsProvider(RunState run, ContentCatalog catalog, BalanceCatalog balance,
            ICombatStatsProvider enemy,AccountState account=null)
        {
            if (run == null) throw new ArgumentNullException(nameof(run));
            var hero = new CatalogHeroStatSnapshotProvider(catalog, balance);
            var build = run.Copy();
            var bonuses = account?.Copy();
            _resolveHero = new Lazy<Func<CombatState, CombatStatResolver>>(() => hero.BindCombatBuild(build, bonuses));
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
            return actor.IsHero ? _resolveHero.Value(combat).ResolveDerived() : _enemy is ICombatStateStatsProvider live ? live.Resolve(actor, combat) : _enemy.Resolve(actor);
        }
    }
}
