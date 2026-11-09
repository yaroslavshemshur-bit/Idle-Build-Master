using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    public interface IOnHitControlPolicy
    {
        void OnHeroHit(CombatState combat, SimulationScheduler scheduler,
            ActorState target, DerivedStats targetStats, IRandomStream random, int attackPriority);
    }

    // P005 and later authored OnHit stuns share the same durable Power cooldown map.
    public sealed class CatalogOnHitStunPolicy : IOnHitControlPolicy
    {
        private readonly ContentCatalog _content;
        private readonly List<EffectDefinition> _stuns = new List<EffectDefinition>();

        public CatalogOnHitStunPolicy(ContentCatalog content, RunState run)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            if (run == null) throw new ArgumentNullException(nameof(run));
            var powers = new List<ContentId>(run.OwnedPowers);
            powers.Sort();
            foreach (var id in powers)
                foreach (var effectId in content.Powers[id].EffectIds)
                {
                    var effect = content.Effects[effectId];
                    if (effect.Trigger != EffectTrigger.OnHit || effect.Operation != EffectOperation.ApplyStatus)
                        continue;
                    if (effect.Duration.Microseconds <= 0 || effect.Cooldown.Microseconds <= 0)
                        throw new NotSupportedException("Stun needs positive authored duration and cooldown: " + effect.Id);
                    _stuns.Add(effect);
                }
        }

        public void OnHeroHit(CombatState combat, SimulationScheduler scheduler,
            ActorState target, DerivedStats targetStats, IRandomStream random, int attackPriority)
        {
            if (combat == null || scheduler == null || target == null || random == null || target.IsHero)
                throw new ArgumentException("Stun requires a living enemy target and combat context.");
            if (target.Life != ActorLifeState.Alive || combat.Actors.Exists(a=>a.IsHero&&a.SilencedUntil.CompareTo(scheduler.Now)>0)) return;
            foreach (var effect in _stuns)
            {
                if (combat.PowerCooldowns.TryGetValue(effect.Id, out var ready) &&
                    ready.CompareTo(scheduler.Now) > 0) continue;
                if (effect.Probability < 1d &&
                    (effect.Probability <= 0d || random.NextUnitDouble() >= effect.Probability)) continue;
                var enemy = _content.Enemies[target.DefinitionId];
                long duration = checked((long)Math.Round(effect.Duration.Microseconds *
                    enemy.StunDurationMultiplier, MidpointRounding.AwayFromZero));
                if (duration <= 0) continue;
                combat.PowerCooldowns[effect.Id] = scheduler.Now.Add(effect.Cooldown);
                if (MoltWard.Consume(target)) continue;
                var stunnedUntil = new SimTime(checked(scheduler.Now.Microseconds + duration));
                if (target.StunnedUntil.CompareTo(stunnedUntil) < 0) target.StunnedUntil = stunnedUntil;
                scheduler.SuspendPending(e => e.Kind == ScheduledEventKind.Attack &&
                    e.Owner.Value == target.InstanceId);
                target.AttackClockRevision = checked(target.AttackClockRevision + 1);
                target.NextAttackAt = target.StunnedUntil.Add(CombatMath.AttackInterval(targetStats));
                scheduler.Schedule(target.NextAttackAt, attackPriority, ScheduledEventKind.Attack,
                    new InstanceId(target.InstanceId), target.AttackClockRevision, target.DefinitionId);
            }
        }
    }
}
