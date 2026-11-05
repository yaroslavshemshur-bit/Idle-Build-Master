using System.Text.Json;
using IBM.Application;
using IBM.Domain;

namespace Bots;

internal static class PowerTrace
{
    public static int Run(string root)
    {
        var engine = new Engine(root);
        var stats = new CatalogHeroStatSnapshotProvider(engine.Content, engine.Balance);
        var rows = new List<object>();
        foreach (string power in new[] { "P020", "P013" })
        foreach (ulong seed in new ulong[] { 1, 2, 3 })
        {
            var state = CatalogPairProbe.Scenario(engine, seed, new[] { power });
            var session = engine.Restore(state);
            var loop = engine.Loop(session, 1000);
            loop.Advance(new SimDuration(0));
            for (int step = 0; step < 20000; step++)
            {
                var before = session.CaptureAtSafePoint();
                if (!before.Combat.Active || before.Combat.Time.Microseconds >= 12000000) break;
                var enemy = before.Combat.Actors.Single(x => !x.IsHero);
                long due = before.Combat.PendingEvents.Min(x => x.Due.Microseconds);
                var result = loop.Advance(new SimDuration(due - before.Combat.Time.Microseconds));
                var after = session.CaptureAtSafePoint();
                var target = result.Combat.Actors.Single(x => !x.IsHero);
                var attacks = result.Attacks;
                double landed = attacks.Where(x => x.TargetId == enemy.InstanceId && x.Result.Hit)
                    .Sum(x => x.Result.Damage.ActualHpLost.ToBoundedDouble());
                rows.Add(new { power, seed, us = due, hpBefore = enemy.Hp.ToBoundedDouble(), hp = target.Hp.ToBoundedDouble(),
                    maxBefore = enemy.MaxHp.ToBoundedDouble(), max = target.MaxHp.ToBoundedDouble(), directLoss = landed,
                    heroHits = attacks.Count(x => x.TargetId == enemy.InstanceId && x.Result.Hit),
                    incomingHits = attacks.Count(x => x.AttackerId == enemy.InstanceId && x.Result.Hit),
                    stacks = result.Combat.Effects.Count(x => x.DefinitionId.Value.StartsWith(power + ".", StringComparison.Ordinal)),
                    strength = stats.ResolvePrimary(after.Run,result.Combat,PrimaryStatKind.Strength,after.Account).ToBoundedDouble(),
                    dead = target.Life != ActorLifeState.Alive });
            }
        }
        Console.WriteLine(JsonSerializer.Serialize(rows, Program.Compact));
        return 0;
    }
}
