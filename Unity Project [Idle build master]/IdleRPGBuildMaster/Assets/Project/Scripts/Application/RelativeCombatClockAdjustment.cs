using System;
using IBM.Domain;

namespace IBM.Application
{
    // Recomputes live hero clocks from the remaining fraction of the old attack interval.
    // Downed recovery is recomputed from current HP and the newly resolved death-regen rate.
    public sealed class RelativeCombatClockAdjustment : ICombatClockAdjustment
    {
        private readonly BalanceCatalog _balance;
        private readonly int _attackPriority;
        private readonly int _revivePriority;

        public RelativeCombatClockAdjustment(BalanceCatalog balance, int attackPriority, int revivePriority)
        { _balance = balance ?? throw new ArgumentNullException(nameof(balance));
          _attackPriority = attackPriority; _revivePriority = revivePriority; }

        public void Apply(GameState before, GameState after, DerivedStats previous, DerivedStats current)
        {
            ActorState hero = null;
            foreach (var actor in after.Combat.Actors) if (actor.IsHero) hero = actor;
            if (hero == null) throw new InvalidOperationException("Combat hero is absent.");
            // Stats/HP were reconciled, but completed living actors have no live clocks to service.
            if(!after.Combat.Active && hero.Life != ActorLifeState.Downed)return;
            var scheduler = SimulationScheduler.Restore(after.Combat.Time,
                after.Combat.NextScheduleSequence, after.Combat.PendingEvents);
            if (hero.Life == ActorLifeState.Downed)
            {
                scheduler.SuspendPending(e => e.Kind == ScheduledEventKind.Revive &&
                    e.Owner.Value == hero.InstanceId);
                var remaining = hero.MaxHp.Subtract(hero.Hp);
                var rate = CombatMath.DeathRegenerationPerSecond(current, _balance).Multiply(ResetRules.DeathFactor(after.Account));
                long delay = FullHpDelay(remaining, rate, scheduler.Now);
                scheduler.Schedule(new SimTime(checked(scheduler.Now.Microseconds + delay)),
                    _revivePriority, ScheduledEventKind.Revive,
                    new InstanceId(hero.InstanceId), hero.AttackClockRevision, hero.DefinitionId);
            }
            else if (hero.Life == ActorLifeState.Alive &&
                previous.AttacksPerSecond != current.AttacksPerSecond)
            {
                RescaleAttack(hero, scheduler, previous, current, _attackPriority);
            }
            after.Combat.NextScheduleSequence = scheduler.NextSequence;
            after.Combat.PendingEvents.Clear();
            after.Combat.PendingEvents.AddRange(scheduler.CapturePending());
        }

        public static void RescaleAttack(ActorState actor, SimulationScheduler scheduler,
            DerivedStats previous, DerivedStats current, int priority)
        {
            if (actor.Life != ActorLifeState.Alive || previous.AttacksPerSecond == current.AttacksPerSecond) return;
            scheduler.SuspendPending(e => e.Kind == ScheduledEventKind.Attack && e.Owner.Value == actor.InstanceId);
            actor.AttackClockRevision = checked(actor.AttackClockRevision + 1);
            if (current.AttacksPerSecond <= 0) return;
            long next;
            if (actor.StunnedUntil.CompareTo(scheduler.Now) > 0)
                next = checked(actor.StunnedUntil.Microseconds - scheduler.Now.Microseconds + CombatMath.AttackInterval(current).Microseconds);
            else
            {
                long remaining = Math.Max(0, actor.NextAttackAt.Microseconds - scheduler.Now.Microseconds);
                next = previous.AttacksPerSecond <= 0 ? CombatMath.AttackInterval(current).Microseconds :
                    checked((long)Math.Round(remaining * previous.AttacksPerSecond / current.AttacksPerSecond, MidpointRounding.AwayFromZero));
            }
            actor.NextAttackAt = new SimTime(checked(scheduler.Now.Microseconds + next));
            scheduler.Schedule(actor.NextAttackAt, priority, ScheduledEventKind.Attack,
                new InstanceId(actor.InstanceId), actor.AttackClockRevision, actor.DefinitionId);
        }

        private static long FullHpDelay(GameNumber remaining, GameNumber rate, SimTime now)
        {
            if (remaining.CompareTo(GameNumber.Zero) <= 0) return 0;
            if (rate.CompareTo(GameNumber.Zero) <= 0) throw new InvalidOperationException("Death regeneration must be positive.");
            if(rate.Divide(GameNumber.FromInt64(1000000)).CompareTo(remaining)>0)
                throw new NotSupportedException("Sub-microsecond recovery needs an exact sub-unit timeline; purchase was not committed.");
            long limit = long.MaxValue - now.Microseconds;
            long upper = 1;
            while (!Recovered(upper, remaining, rate))
            {
                if (upper == limit) throw new OverflowException("Revive time exceeds the simulation range.");
                upper = upper > limit / 2 ? limit : upper * 2;
            }
            long lower = 0;
            while (lower + 1 < upper)
            {
                long midpoint = lower + (upper - lower) / 2;
                if (Recovered(midpoint, remaining, rate)) upper = midpoint;
                else lower = midpoint;
            }
            return upper;
        }

        private static bool Recovered(long microseconds, GameNumber remaining, GameNumber rate) =>
            rate.Multiply(GameNumber.FromInt64(microseconds).Divide(GameNumber.FromInt64(1000000)))
                .CompareTo(remaining) >= 0;
    }
}
