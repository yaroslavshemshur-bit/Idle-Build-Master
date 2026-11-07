using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    public static partial class CombatTimeline
    {
        private sealed partial class OrdinaryAttackHandler
        {
            private const string DeftHandCharge = "N68.focus";

            private void UpdateDeftHand(ActorState attacker, bool hit)
            {
                if (!_combat.Active || attacker.Life != ActorLifeState.Alive || !OwnerHas(attacker, "N68")) return;
                if (hit)
                {
                    ApplyStat(new ContentId(DeftHandCharge), attacker, attacker);
                    return;
                }

                EffectInstanceState nextToExpire = null;
                foreach (var effect in _combat.Effects)
                {
                    if (effect.OwnerActorId != attacker.InstanceId || effect.DefinitionId.Value != DeftHandCharge) continue;
                    int order = nextToExpire == null ? -1 : effect.ExpiresAt.CompareTo(nextToExpire.ExpiresAt);
                    if (order < 0 || (order == 0 && effect.InstanceId < nextToExpire.InstanceId))
                        nextToExpire = effect;
                }
                if (nextToExpire == null) return;
                var before = ResolveStats(_stats, attacker, _combat);
                RemoveTimed(nextToExpire);
                Transition(attacker, before, ResolveStats(_stats, attacker, _combat));
            }

            private void StackKineticStrike(ActorState attacker)
            {
                if (!_combat.Active || attacker.Life != ActorLifeState.Alive ||
                    attacker.SilencedUntil.CompareTo(_scheduler.Now) > 0 || !OwnerHas(attacker, "N52")) return;

                var id = new ContentId(EffectDefinition.KineticStrikeBuff);
                var buff = _combat.Effects.Find(e => e.OwnerActorId == attacker.InstanceId && e.DefinitionId == id);
                if (buff == null || buff.ExpiresAt.CompareTo(_scheduler.Now) <= 0)
                {
                    if (buff != null) RemoveTimed(buff);
                    ApplyStat(id, attacker, attacker);
                }
                else if (buff.Stacks < EffectDefinition.KineticStrikeStackLimit)
                {
                    buff.Stacks++;
                    _observeCommitted?.Invoke(_combat, GameNumber.Zero);
                }
            }

            private void FinishOrdinaryAttack(ActorState attacker)
            {
                StackKineticStrike(attacker);
                if(!attacker.IsHero){FinishEnemyPowerAttack(attacker);return;}
                if (attacker.Life != ActorLifeState.Alive) return;
                if (!_combat.FuryLifeBroken) _combat.FuryEligibleAttacks = Math.Min(20,_combat.FuryEligibleAttacks+1);
                if (!_combat.Active || !Has("N67")) return;
                EffectInstanceState oldest = null;
                int count = 0;
                foreach (var active in _combat.Effects)
                {
                    if (active.DefinitionId.Value != "N67.fury") continue;
                    count++;
                    if (oldest == null || active.InstanceId < oldest.InstanceId) oldest = active;
                }
                if (count == 10) RemoveTimed(oldest);
                ApplyStat(new ContentId("N67.fury"),attacker,attacker);
            }

            private ContentCatalog Abilities => (_attackModifiers as CatalogAttackModifierPolicy)?.Content;
            private bool EnemyTrait(ActorState actor,string tag) => !actor.IsHero && Abilities != null &&
                Abilities.Enemies.TryGetValue(actor.DefinitionId,out var enemy) && GameSession.EnemyHasTag(enemy,tag);

            private bool Positive(EffectInstanceState active)
            {
                if (Abilities == null) return false;
                var definition = Abilities.Effects[active.DefinitionId];
                return definition.Operation == EffectOperation.ModifyStat &&
                    (definition.StatKind == StatModifierKind.Multiplier ? definition.Magnitude.CompareTo(GameNumber.One) > 0 :
                     definition.Magnitude.CompareTo(GameNumber.Zero) > 0);
            }

            private EffectInstanceState ApplyTimed(ContentId id, ActorState source, ActorState owner)
            {
                if (Abilities == null){var result=_effects.ApplyInPlace(_combat,_scheduler,id,source.InstanceId,owner.InstanceId);ObserveTelemetryStackPeaks();return result;}
                var definition = Abilities.Effects[id];
                long duration = definition.Duration.Microseconds;
                if (owner.InstanceId==source.InstanceId && OwnerHas(source,"N54") &&
                    (definition.StatKind != StatModifierKind.Multiplier || definition.Magnitude.CompareTo(GameNumber.One) > 0))
                    duration = checked(duration * 3 / 2);
                if (owner.IsHero!=source.IsHero && OwnerHas(owner,"N25")) duration /= 2;
                var applied=_effects.ApplyInPlace(_combat,_scheduler,id,source.InstanceId,owner.InstanceId,new SimDuration(duration));ObserveTelemetryStackPeaks();return applied;
            }

            private void RemoveTimed(EffectInstanceState effect)
            {
                _scheduler.SuspendPending(e => e.Kind == ScheduledEventKind.EffectExpire && e.Owner.Value == effect.InstanceId);
                _combat.Effects.Remove(effect);
            }

            private void ObserveTimed(ActorState source, ActorState owner, EffectInstanceState applied)
            {
                if (Abilities == null) return;
                if (source.IsHero && Has("N19") && !_combat.EchoSpent && applied.DefinitionId.Value != "N64.charge" && applied.DefinitionId.Value != "N67.fury" &&
                    applied.DefinitionId.Value != DeftHandCharge && applied.DefinitionId.Value != EffectDefinition.KineticStrikeBuff)
                {
                    _combat.EchoSpent = true;
                    _combat.EchoEffect = applied.DefinitionId;
                    _combat.EchoTarget = owner.InstanceId;
                    ScheduleTick("N19",source,_scheduler.Now.Add(SimDuration.FromSeconds(2)));
                }
                if (owner.IsHero) ObserveBuffStack(owner);else ObserveEnemyBuffs(source,owner,applied);
            }

            private void ObserveBuffStack(ActorState owner)
            {
                var buffs = _combat.Effects.FindAll(e => e.OwnerActorId == owner.InstanceId && Positive(e));
                if (buffs.Count + _combat.FeastExpiries.Count >= 3)
                {
                    var kinds = new HashSet<(CombatStat,EffectBasis)>();
                    foreach (var buff in buffs)
                    {
                        var def = Abilities.Effects[buff.DefinitionId];
                        kinds.Add((def.StatTarget,def.Basis));
                    }
                    if (_combat.FeastExpiries.Count > 0) kinds.Add((CombatStat.Vitality,EffectBasis.Authored));
                    if (kinds.Count >= 3) _combat.BuffTrio = true;
                }
                if (buffs.Count + _combat.FeastExpiries.Count < 5 || !Has("N16")) return;
                _combat.FeastExpiries.Clear();
                foreach (var buff in buffs) RemoveTimed(buff);
                foreach (var actor in _combat.Actors)
                    if (!actor.IsHero && actor.Life == ActorLifeState.Alive)
                        StunActor(actor,SimDuration.FromSeconds(3));
            }

            private void ReplayEcho(ActorState hero)
            {
                if (hero.Life != ActorLifeState.Alive || string.IsNullOrEmpty(_combat.EchoEffect.Value)) return;
                var recipient = _combat.Actors.Find(a => a.InstanceId == _combat.EchoTarget && a.Life == ActorLifeState.Alive);
                if (recipient == null) return;
                var effect = Abilities.Effects[_combat.EchoEffect];
                if (effect.Operation == EffectOperation.ApplyStatus) StunActor(recipient,effect.Duration);
                else if (effect.Operation == EffectOperation.ModifyStat) ApplyStat(effect.Id,hero,recipient);
                else if (effect.Operation == EffectOperation.RepeatAttack) ApplyCounterAttack(hero,recipient,_scheduler);
                else if (effect.Operation == EffectOperation.DealDamage) ApplyPacket(effect.Id,hero,recipient,_combat.EchoDamage);
            }

            private void ObserveActionEcho(ContentId effect, ActorState hero, ActorState target, GameNumber damage)
            {
                if(!hero.IsHero){EnemyEcho(effect,hero,target,damage);return;}
                if (!Has("N19") || _combat.EchoSpent) return;
                _combat.EchoSpent = true; _combat.EchoEffect = effect; _combat.EchoTarget = target.InstanceId; _combat.EchoDamage = damage;
                ScheduleTick("N19",hero,_scheduler.Now.Add(SimDuration.FromSeconds(2)));
            }

            private void CutEnemyBuff(ActorState target)
            {
                EffectInstanceState longest = null;
                foreach (var effect in _combat.Effects)
                    if (effect.OwnerActorId == target.InstanceId && Positive(effect) && (longest == null ||
                        effect.ExpiresAt.CompareTo(longest.ExpiresAt) > 0 || effect.ExpiresAt.Equals(longest.ExpiresAt) && effect.InstanceId < longest.InstanceId))
                        longest = effect;
                if (longest == null) return;
                var before = ResolveStats(_stats,target,_combat);
                long remaining = longest.ExpiresAt.Microseconds - _scheduler.Now.Microseconds - 2000000;
                RemoveTimed(longest);
                if (remaining > 0)
                {
                    longest.ExpiresAt = _scheduler.Now.Add(new SimDuration(remaining));
                    longest.Revision++;
                    _combat.Effects.Add(longest);
                    _scheduler.Schedule(longest.ExpiresAt,_effects.ExpiryPriority,ScheduledEventKind.EffectExpire,
                        new InstanceId(longest.InstanceId),longest.Revision,longest.DefinitionId);
                }
                Transition(target,before,ResolveStats(_stats,target,_combat));
            }

            private void ObserveEnemyDeath(ActorState hero,ActorState enemy)
            {
                var debuffs = _combat.Effects.FindAll(e => e.OwnerActorId == enemy.InstanceId && e.SourceActorId == hero.InstanceId &&
                    !Positive(e) && e.ExpiresAt.CompareTo(_scheduler.Now) > 0);
                int statusCount = debuffs.Count + (enemy.StunnedUntil.CompareTo(_scheduler.Now)>0 ? 1 : 0) +
                    (enemy.SilencedUntil.CompareTo(_scheduler.Now)>0 ? 1 : 0) + (enemy.BleedTicks>0 ? 1 : 0) +
                    (enemy.PoisonUntil.CompareTo(_scheduler.Now)>0 ? 1 : 0);
                if (statusCount >= 3) _combat.MarkedDeaths = Math.Min(2,_combat.MarkedDeaths + 1);
                if (!enemy.MarkedByHero || !Has("N18") || statusCount == 0 || !_combat.Actors.Exists(a => !a.IsHero && a.Life == ActorLifeState.Alive)) return;
                var next = Find(_targets.ChooseTarget(hero,_combat.Actors));
                var before = ResolveStats(_stats,next,_combat);
                foreach (var debuff in debuffs) debuff.OwnerActorId = next.InstanceId;
                if (enemy.SilencedUntil.CompareTo(next.SilencedUntil)>0) next.SilencedUntil = enemy.SilencedUntil;
                if (enemy.StunnedUntil.CompareTo(_scheduler.Now)>0) StunActor(next,new SimDuration(enemy.StunnedUntil.Microseconds-_scheduler.Now.Microseconds));
                if (enemy.PoisonUntil.CompareTo(_scheduler.Now)>0 && enemy.PoisonUntil.CompareTo(next.PoisonUntil)>0)
                {
                    next.PoisonUntil = enemy.PoisonUntil; next.RegenAnchorHp = next.Hp; next.RegenAnchorAt = _scheduler.Now;
                    ReplaceTick("N62",next,next.PoisonUntil);
                }
                if (enemy.BleedTicks>0)
                {
                    foreach (var pending in _scheduler.CapturePending())
                        if (pending.Kind == ScheduledEventKind.PeriodicTick && pending.DefinitionId.Value=="N40" && pending.Owner.Value==enemy.InstanceId)
                        {
                            next.BleedTicks=enemy.BleedTicks; next.BleedPacket=enemy.BleedPacket;
                            ReplaceTick("N40",next,pending.Due);
                            break;
                        }
                }
                next.MarkedByHero = true;
                Transition(next,before,ResolveStats(_stats,next,_combat));
            }

            private void ObserveStun(ActorState hero,ActorState enemy,DerivedStats enemyStats)
            {
                var until = enemy.StunnedUntil;
                long remaining = Math.Max(0,enemy.NextAttackAt.Microseconds-_scheduler.Now.Microseconds);
                _onHitControl.OnHeroHit(_combat,_scheduler,enemy,enemyStats,_random,_attackPriority);
                if (enemy.StunnedUntil.CompareTo(until) <= 0) return;
                _combat.StunnedBoss = true;
                if (remaining > 0 && _combat.Effects.Exists(e => e.OwnerActorId == enemy.InstanceId && Positive(e))) enemy.InterruptedBuff = true;
                if (Has("N08")) _combat.InterceptCredit = checked((long)Math.Round(remaining*Tune("N08.intercept").ToBoundedDouble()));
                if (Has("N19") && !_combat.EchoSpent && Abilities.Effects.ContainsKey(new ContentId("P005.stun")))
                    ObserveActionEcho(new ContentId("P005.stun"),hero,enemy,GameNumber.Zero);
            }

            private void StunActor(ActorState actor,SimDuration duration)
            {
                var until = _scheduler.Now.Add(duration);
                if (actor.StunnedUntil.CompareTo(until) >= 0) return;
                if(!actor.IsHero&&OwnerHas(actor,"N37")&&EC(actor,"stun.repaid")==0&&actor.NextAttackAt.CompareTo(until)<=0){actor.PowerCounters["stun.repaid"]=1;long step=CombatMath.AttackInterval(ResolveStats(_stats,actor,_combat)).Microseconds;actor.PowerCounters["repay"]=1+(until.Microseconds-Math.Max(_scheduler.Now.Microseconds,actor.NextAttackAt.Microseconds))/step;EnemyTick(actor,"N37",until);}
                actor.StunnedUntil = until;
                _scheduler.SuspendPending(e => e.Kind == ScheduledEventKind.Attack && e.Owner.Value == actor.InstanceId);
                actor.AttackClockRevision++;
                actor.NextAttackAt = until.Add(CombatMath.AttackInterval(ResolveStats(_stats,actor,_combat)));
                _scheduler.Schedule(actor.NextAttackAt,_attackPriority,ScheduledEventKind.Attack,new InstanceId(actor.InstanceId),actor.AttackClockRevision,actor.DefinitionId);
            }

            private void TryEnemyStun(ActorState source,ActorState hero)
            {
                if (source.StunSpent || !EnemyTrait(source,"stun-on-hit")) return;
                source.StunSpent = true; _combat.HeroStunned = true;
                var duration = SimDuration.FromSeconds(1);
                var until = _scheduler.Now.Add(duration);
                if (Has("N37") && !_combat.RetaliationSpent && hero.NextAttackAt.CompareTo(until) <= 0)
                {
                    _combat.RetaliationSpent = true;
                    long interval = CombatMath.AttackInterval(ResolveStats(_stats,hero,_combat)).Microseconds;
                    _combat.RepayRemaining = checked((int)(1 + (until.Microseconds - Math.Max(hero.NextAttackAt.Microseconds,_scheduler.Now.Microseconds)) / interval));
                    ReplaceTick("N37",hero,until);
                }
                StunActor(hero,duration);
            }

            private void OnRealRevival(ActorState hero)
            {
                var hostile = _combat.Effects.Find(e => e.OwnerActorId == hero.InstanceId && e.SourceActorId != hero.InstanceId && !Positive(e));
                if (hostile != null) _combat.RevivedWeakened = true;
                if (!Has("N17") || _combat.Molts >= 2) return;
                var before = ResolveStats(_stats,hero,_combat);
                _combat.Molts++;
                if (hostile != null) RemoveTimed(hostile);
                Transition(hero,before,ResolveStats(_stats,hero,_combat));
            }

            private void ApplyEnemyMirror(ActorState hero,ActorState enemy,DamageResolution hit)
            {
                if (!EnemyTrait(enemy,"thorns") || hero.Life != ActorLifeState.Alive) return;
                var ratio = Has("N58") ? GameNumber.Create(25,-3) : GameNumber.Create(1,-1);
                var damage = Mitigate(enemy,hero,hit.ResolvedDamage.Multiply(ratio),false);
                var previous = hero.Hp;
                hero.Hp = PreventDeath(hero,GameNumber.Max(GameNumber.Zero,hero.Hp.Subtract(damage)));
                hero.RegenAnchorAt = _scheduler.Now; hero.RegenAnchorHp = hero.Hp;
                if (previous.CompareTo(hero.Hp) > 0)
                    RecordVital(new CombatVitalFact(hero.InstanceId,previous.Subtract(hero.Hp),false,true,CombatEventOrigin.Reactive));
                if (hero.Hp.IsZero) { hero.Life=ActorLifeState.Downed; ResolveDowning(hero,_scheduler); }
                else if (!damage.IsZero) _combat.ReflectedSurvived = true;
            }
        }
    }
}
