using System;
using IBM.Domain;

namespace IBM.Application
{
    public static partial class CombatTimeline
    {
        private sealed partial class OrdinaryAttackHandler
        {
            private GameNumber Tune(string key) => _balance.Require(new ContentId("power.tune." + key),BalanceValueKind.Number).Number;
            private bool Has(string power) => (_attackModifiers as CatalogAttackModifierPolicy)?.Owns(power) == true;

            public void EnsurePeriodicTicks()
            {
                if (!_combat.Active) return;
                EnsureEnemyPowers();
                var hero = _combat.Actors.Find(actor => actor.IsHero);
                if (hero == null) return;
                foreach (long deadline in _combat.FeastExpiries)
                    if (!_combat.PendingEvents.Exists(e => e.Kind == ScheduledEventKind.PeriodicTick && e.DefinitionId.Value == "N64" && e.Due.Microseconds == deadline))
                        ScheduleTick("N64",hero,new SimTime(Math.Max(deadline,_scheduler.Now.Microseconds)));
                foreach (var power in new[] {"N06","N48"})
                {
                    if (!Has(power) || _combat.PendingEvents.Exists(e => e.Kind == ScheduledEventKind.PeriodicTick && e.DefinitionId.Value == power)) continue;
                    ScheduleTick(power,hero,_scheduler.Now.Add(SimDuration.FromSeconds(power == "N06" ? 1 : 2)));
                }
            }

            private void ScheduleTick(string power, ActorState actor, SimTime due) =>
                _scheduler.Schedule(due, _attackPriority, ScheduledEventKind.PeriodicTick, new InstanceId(actor.InstanceId), 1, new ContentId(power));

            private void ReplaceTick(string power, ActorState actor, SimTime due)
            {
                _scheduler.SuspendPending(e => e.Kind == ScheduledEventKind.PeriodicTick && e.DefinitionId.Value == power && e.Owner.Value == actor.InstanceId);
                ScheduleTick(power,actor,due);
            }

            private static GameNumber Absorb(ref GameNumber remaining, GameNumber barrier)
            {
                var absorbed = GameNumber.Min(remaining,barrier);
                remaining = remaining.Subtract(absorbed);
                return barrier.Subtract(absorbed);
            }

            private BasicAttackResult ProtectHero(ActorState hero, BasicAttackResult attack)
            {
                var damage = attack.Damage.ResolvedDamage;
                if (_combat.CoverReady && Has("N03"))
                {
                    _combat.CoverReady = false;
                    damage = GameNumber.Min(damage,hero.MaxHp.Multiply(GameNumber.Create(25,-2)));
                }
                _combat.BloodBarrier = Absorb(ref damage,_combat.BloodBarrier);
                _combat.HealBarrier = Absorb(ref damage,_combat.HealBarrier);
                _combat.GuardBarrier = Absorb(ref damage,_combat.GuardBarrier);
                if (Has("N42"))
                {
                    var converted = damage.Multiply(GameNumber.Create(1,-1));
                    damage = damage.Subtract(converted);
                    _combat.GuardBarrier = _combat.GuardBarrier.Add(converted);
                }
                if (Has("N20") && !damage.IsZero)
                {
                    var deferred = damage.Multiply(Tune("N20.debt"));
                    var third = deferred.Divide(GameNumber.FromInt64(3));
                    for (int i = 1; i <= 3; i++)
                    {
                        var due = _scheduler.Now.Add(SimDuration.FromSeconds(i));
                        var amount = i == 3 ? deferred.Subtract(third.Add(third)) : third;
                        if (_combat.DebtTicks.TryGetValue(due.Microseconds,out var previous)) amount = amount.Add(previous);
                        else ScheduleTick("N20",hero,due);
                        _combat.DebtTicks[due.Microseconds] = amount;
                    }
                    damage = damage.Subtract(deferred);
                }
                var proposed = GameNumber.Max(GameNumber.Zero,hero.Hp.Subtract(damage));
                var hp = PreventDeath(hero,proposed);
                return new BasicAttackResult(true,attack.HitChance,new DamageResolution(attack.Damage.ResolvedDamage,proposed,hp,
                    GameNumber.Max(GameNumber.Zero,hero.Hp.Subtract(hp)),proposed.IsZero && !hp.IsZero),attack.RolledDamage);
            }

            private GameNumber PreventDeath(ActorState hero, GameNumber proposed)
            {
                var cutoff = hero.MaxHp.Multiply(GameNumber.Create(2,-1));
                if (Has("N21") && !_combat.DeferralUsed && hero.Hp.CompareTo(cutoff) >= 0 && proposed.CompareTo(cutoff) < 0)
                {
                    _combat.DeferralUsed = true;
                    _combat.DeferralUntil = _scheduler.Now.Add(SimDuration.FromSeconds(Tune("N21.grace_seconds").ToBoundedDouble()));
                    ScheduleTick("N21",hero,_combat.DeferralUntil);
                }
                if (!proposed.IsZero) return proposed;
                if (_combat.DeferralUntil.CompareTo(_scheduler.Now) > 0)
                {
                    _combat.DeferredFatal = true;
                    return GameNumber.Min(hero.Hp,GameNumber.One);
                }
                if (Has("N39") && !_combat.BoughtLife)
                {
                    var price = GameNumber.Max(Tune("N39.minimum"),_combat.HarvestWallet.Multiply(Tune("N39.exp_share")));
                    if (_combat.HarvestWallet.CompareTo(price) >= 0)
                    {
                        _combat.BoughtLife = true;
                        _combat.ExpensePaid = _combat.ExpensePaid.Add(price);
                        _combat.HarvestWallet = _combat.HarvestWallet.Subtract(price);
                        return hero.MaxHp.Multiply(GameNumber.Create(25,-2));
                    }
                }
                return GameNumber.Zero;
            }

            private void ObserveHealing(ActorState hero,GameNumber requested,GameNumber actual)
            {
                if (requested.IsZero) return;
                _combat.HealBars = _combat.HealBars.Add(actual.Divide(hero.MaxHp));
                var excess = GameNumber.Max(GameNumber.Zero,requested.Subtract(actual));
                _combat.Overheal = GameNumber.Min(_combat.StartHp,_combat.Overheal.Add(excess));
                if (Has("N11"))
                    _combat.HealBarrier = GameNumber.Min(hero.MaxHp.Multiply(GameNumber.Create(1,-1)),_combat.HealBarrier.Add(excess));
            }

            private void ApplyHealing(ActorState hero,GameNumber requested)
            {
                var amount = GameNumber.Min(hero.MaxHp.Subtract(hero.Hp),requested);
                hero.Hp = hero.Hp.Add(amount);
                hero.RegenAnchorAt = _scheduler.Now;
                hero.RegenAnchorHp = hero.Hp;
                ObserveHealing(hero,requested,amount);
                if (!amount.IsZero) RecordVital(new CombatVitalFact(hero.InstanceId,amount,true,true,CombatEventOrigin.StateTransition));
            }

            private void ObserveLowHealth(ActorState hero,GameNumber prior,GameNumber rate,SimTime from,SimTime to)
            {
                var half = hero.MaxHp.Multiply(GameNumber.Create(5,-1));
                if (prior.CompareTo(half) < 0)
                {
                    long duration = to.Microseconds - from.Microseconds;
                    if (hero.Hp.CompareTo(half) >= 0 && !rate.IsZero)
                        duration = Math.Min(duration,SimDuration.FromSeconds(half.Subtract(prior).Divide(rate).ToBoundedDouble()).Microseconds);
                    _combat.BelowHalfTime = Math.Min(12000000,_combat.BelowHalfTime + duration);
                    if (_combat.BelowHalfTime >= 12000000) _combat.SurvivedBelowHalf = true;
                }
                if (hero.Hp.CompareTo(half) >= 0) _combat.BelowHalfTime = 0;
            }

            private void FinishEnemy(ActorState target)
            {
                if (target.Life == ActorLifeState.Dead) return;
                target.Life = ActorLifeState.Dead;
                EnemyDeath(target,_combat.Actors.Find(a=>a.IsHero));
                CreditHeroKill(_combat.Actors.Find(a => a.IsHero),target);
                if (!_combat.Actors.Exists(a => !a.IsHero && a.Life == ActorLifeState.Alive)) _combat.Active = false;
            }

            private void HandlePowerTick(ScheduledEvent tick)
            {
                if (!_combat.Active) return;
                if(tick.DefinitionId.Value.StartsWith("enemy.",StringComparison.Ordinal)){EnemyPowerTick(tick);return;}
                var owner = Find(tick.Owner.Value);
                var hero = _combat.Actors.Find(a => a.IsHero);
                switch (tick.DefinitionId.Value)
                {
                    case "N06":
                        if (hero.Life == ActorLifeState.Alive)
                        {
                            var cost = hero.Hp.Multiply(GameNumber.Create(5,-2));
                            hero.Hp = hero.Hp.Subtract(cost);
                            hero.RegenAnchorHp = hero.Hp; hero.RegenAnchorAt = tick.Due;
                            _combat.BloodBarrier = GameNumber.Min(hero.MaxHp.Multiply(GameNumber.Create(25,-2)),
                                _combat.BloodBarrier.Add(hero.MaxHp.Multiply(GameNumber.Create(5,-2))));
                            RecordVital(new CombatVitalFact(hero.InstanceId,cost,false,true,CombatEventOrigin.StateTransition));
                        }
                        ScheduleTick("N06",hero,tick.Due.Add(SimDuration.FromSeconds(1)));
                        break;
                    case "N48":
                        if (hero.Life == ActorLifeState.Alive)
                        {
                            var target = Find(_targets.ChooseTarget(hero,_combat.Actors));
                            ApplyPacket(tick.DefinitionId,hero,target,hero.MaxHp.Subtract(hero.Hp).Multiply(GameNumber.Create(5,-2)),origin:CombatEventOrigin.Periodic);
                        }
                        if (_combat.Active) ScheduleTick("N48",hero,tick.Due.Add(SimDuration.FromSeconds(2)));
                        break;
                    case "N20":
                        if (!_combat.DebtTicks.TryGetValue(tick.Due.Microseconds,out var debt)) break;
                        _combat.DebtTicks.Remove(tick.Due.Microseconds);
                        if (hero.Life == ActorLifeState.Alive)
                        {
                            var before = hero.Hp;
                            hero.Hp = PreventDeath(hero,GameNumber.Max(GameNumber.Zero,before.Subtract(debt)));
                            hero.RegenAnchorHp = hero.Hp; hero.RegenAnchorAt = tick.Due;
                            if (before.CompareTo(hero.Hp) > 0) RecordVital(new CombatVitalFact(hero.InstanceId,before.Subtract(hero.Hp),false,true,CombatEventOrigin.StateTransition));
                            if (hero.Hp.IsZero) { hero.Life = ActorLifeState.Downed; ResolveDowning(hero,_scheduler); }
                        }
                        break;
                    case "N21":
                        if (_combat.DeferredFatal && hero.Life == ActorLifeState.Alive)
                        {
                            _combat.DeferredFatal = false;
                            hero.Hp = PreventDeath(hero,GameNumber.Zero);
                            hero.RegenAnchorHp = hero.Hp; hero.RegenAnchorAt = tick.Due;
                            if (hero.Hp.IsZero) { hero.Life = ActorLifeState.Downed; ResolveDowning(hero,_scheduler); }
                        }
                        break;
                    case "N40":
                        if (owner.Life != ActorLifeState.Alive || owner.BleedTicks == 0) break;
                        ApplyPacket(tick.DefinitionId,hero,owner,owner.BleedPacket,true,CombatEventOrigin.Periodic);
                        if (--owner.BleedTicks > 0 && owner.Life == ActorLifeState.Alive) ScheduleTick("N40",owner,tick.Due.Add(SimDuration.FromSeconds(1)));
                        break;
                    case "N19": ReplayEcho(hero); break;
                    case "N37":
                        if (hero.Life != ActorLifeState.Alive || _combat.RepayRemaining == 0) break;
                        _scheduler.SuspendPending(e => e.Kind == ScheduledEventKind.Attack && e.Owner.Value == hero.InstanceId);
                        hero.AttackClockRevision++; hero.NextAttackAt = tick.Due;
                        _combat.RepayRemaining--;
                        _scheduler.Schedule(tick.Due,_attackPriority,ScheduledEventKind.Attack,new InstanceId(hero.InstanceId),hero.AttackClockRevision,hero.DefinitionId);
                        break;
                    case "N64":
                        var beforeFeast = ResolveStats(_stats,hero,_combat);
                        if (_combat.FeastExpiries.RemoveAll(t => t <= tick.Due.Microseconds) > 0)
                            Transition(hero,beforeFeast,ResolveStats(_stats,hero,_combat));
                        break;
                    case "N62":
                        owner.RegenAnchorHp = owner.Hp; owner.RegenAnchorAt = tick.Due;
                        break;
                    default: throw new NotSupportedException("Unsupported Power tick: " + tick.DefinitionId);
                }
            }
        }
    }
}
