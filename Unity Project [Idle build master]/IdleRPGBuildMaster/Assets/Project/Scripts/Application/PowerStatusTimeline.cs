using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    internal static class MoltWard
    {
        internal const string Counter = "molt.wards";

        internal static bool Consume(ActorState actor)
        {
            if (!actor.PowerCounters.TryGetValue(Counter, out var count) || count <= 0) return false;
            actor.PowerCounters[Counter] = count - 1;
            return true;
        }
    }

    public static partial class CombatTimeline
    {
        private sealed partial class OrdinaryAttackHandler
        {
            private const string DeftHandCharge = EffectDefinition.DeftHandBuff;

            private void UpdateDeftHand(ActorState attacker, bool hit)
            {
                if (!_combat.Active || attacker.Life != ActorLifeState.Alive || !OwnerHas(attacker, "N68")) return;
                EffectInstanceState nextToExpire = null;
                int charges = 0;
                foreach (var effect in _combat.Effects)
                {
                    if (effect.OwnerActorId != attacker.InstanceId || effect.DefinitionId.Value != DeftHandCharge) continue;
                    charges += effect.Stacks;
                    int order = nextToExpire == null ? -1 : effect.ExpiresAt.CompareTo(nextToExpire.ExpiresAt);
                    if (order < 0 || (order == 0 && effect.InstanceId < nextToExpire.InstanceId))
                        nextToExpire = effect;
                }
                if (hit && charges < EffectDefinition.DeftHandStackLimit)
                {
                    ApplyStat(new ContentId(DeftHandCharge), attacker, attacker);
                    return;
                }
                if (nextToExpire == null) return;
                var before = ResolveStats(_stats, attacker, _combat);
                RemoveTimed(nextToExpire);
                Transition(attacker, before, ResolveStats(_stats, attacker, _combat));
                if (hit && charges <= EffectDefinition.DeftHandStackLimit)
                    ApplyStat(new ContentId(DeftHandCharge), attacker, attacker);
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
                if (!Has("N67")) return;
                EffectInstanceState oldest = null;
                int count = 0;
                foreach (var active in _combat.Effects)
                {
                    if (active.OwnerActorId != attacker.InstanceId || active.DefinitionId.Value != EffectDefinition.BattleFuryBuff) continue;
                    count++;
                    if (oldest == null || active.InstanceId < oldest.InstanceId) oldest = active;
                }
                if (count == 10) RemoveTimed(oldest);
                ApplyStat(new ContentId(EffectDefinition.BattleFuryBuff),attacker,attacker);
            }

            private ContentCatalog Abilities => (_attackModifiers as CatalogAttackModifierPolicy)?.Content;
            private bool EnemyTrait(ActorState actor,string tag) => !actor.IsHero && Abilities != null &&
                Abilities.Enemies.TryGetValue(actor.DefinitionId,out var enemy) && GameSession.EnemyHasTag(enemy,tag);

            private bool Positive(EffectInstanceState active) => Positive(Abilities?.Effects[active.DefinitionId]);

            private static bool Positive(EffectDefinition definition)
            {
                return definition != null && definition.Operation == EffectOperation.ModifyStat && definition.Basis != EffectBasis.IncomingDamage &&
                    (definition.StatKind == StatModifierKind.Multiplier ? definition.Magnitude.CompareTo(GameNumber.One) > 0 :
                     definition.Magnitude.CompareTo(GameNumber.Zero) > 0);
            }

            private bool WardBlocks(ActorState source, ActorState target, ContentId effect) =>
                source.IsHero != target.IsHero && Abilities != null && !Positive(Abilities.Effects[effect]) &&
                (PetDebuffImmune(source, target) || MoltWard.Consume(target));

            private void AddMoltWard(ActorState actor, ScheduledEvent tick)
            {
                actor.PowerCounters[MoltWard.Counter] = Math.Min(3, EC(actor, MoltWard.Counter) + 1);
                ScheduleTick(actor.IsHero ? "N17" : "enemy.N17", actor, tick.Due.Add(SimDuration.FromSeconds(5)));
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
                duration = PetEffectDuration(duration, definition, source, owner);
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
                if (!Positive(applied)) ScheduleDebuffEcho(source,owner,applied.DefinitionId.Value);
                if (owner.IsHero) ObserveBuffStack(owner);else ObserveEnemyBuffs(owner);
            }

            private bool ObserveBuffStack(ActorState owner)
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
                int harvest = HarvestBonus(owner).IsZero ? 0 : 1;
                if (buffs.Count + _combat.FeastExpiries.Count + harvest < 5 || !Has("N16")) return false;
                _combat.FeastExpiries.Clear();
                owner.PowerCounters.Remove("harvest.until");
                owner.PowerAmounts.Remove("harvest");
                foreach (var buff in buffs) RemoveTimed(buff);
                foreach (var actor in _combat.Actors)
                    if (!actor.IsHero && actor.Life == ActorLifeState.Alive)
                        StunActor(actor,SimDuration.FromSeconds(3),source:owner);
                return true;
            }

            private bool replayingDebuff;

            private void ScheduleDebuffEcho(ActorState source, ActorState target, string effect, GameNumber amount = default)
            {
                if (replayingDebuff || source.IsHero == target.IsHero || !OwnerHas(source,"N19") ||
                    target.Life != ActorLifeState.Alive || target.Hp.IsZero) return;
                var owner = source.IsHero ? target : source;
                var tick = _scheduler.Schedule(_scheduler.Now.Add(SimDuration.FromSeconds(2)),_attackPriority,
                    ScheduledEventKind.PeriodicTick,new InstanceId(owner.InstanceId),1,
                    new ContentId((source.IsHero ? "N19." : "enemy.N19.") + effect));
                if (!amount.IsZero) owner.PowerAmounts["echo.packet." + tick.Sequence] = amount;
            }

            private void ReplayDebuff(ActorState source, ActorState target, string effect, ScheduledEvent tick)
            {
                var owner = source.IsHero ? target : source;
                var key = "echo.packet." + tick.Sequence;
                var packet = EA(owner,key);
                owner.PowerAmounts.Remove(key);
                if (source.Life != ActorLifeState.Alive || target.Life != ActorLifeState.Alive ||
                    !OwnerHas(source,"N19") || source.SilencedUntil.CompareTo(_scheduler.Now)>0) return;
                replayingDebuff = true;
                try
                {
                    if (effect == "silence") ApplySilence(source,target);
                    else if (effect == "bleed") ApplyBleed(source,target,packet);
                    else if (Abilities.Effects.TryGetValue(new ContentId(effect),out var definition))
                    {
                        if (definition.Basis == EffectBasis.IncomingDamage) RefreshStat(effect,source,target);
                        else if (definition.Operation == EffectOperation.ModifyStat && !Positive(definition)) ApplyStat(definition.Id,source,target);
                        else if (definition.Operation == EffectOperation.ApplyStatus)
                        {
                            var duration = definition.Duration;
                            if (!target.IsHero)
                                duration = new SimDuration(checked((long)Math.Round(duration.Microseconds *
                                    Abilities.Enemies[target.DefinitionId].StunDurationMultiplier,MidpointRounding.AwayFromZero)));
                            StunActor(target,duration,source:source);
                        }
                    }
                }
                finally { replayingDebuff = false; }
            }

            private void ApplySilence(ActorState source, ActorState target)
            {
                if (PetDebuffImmune(source, target) || MoltWard.Consume(target)) return;
                target.SilencedUntil = _scheduler.Now.Add(new SimDuration(ExtendPetDebuff(10_000_000, source, target)));
                ScheduleDebuffEcho(source,target,"silence");
            }

            private void ApplyBleed(ActorState source, ActorState target, GameNumber packet)
            {
                if (packet.IsZero || PetDebuffImmune(source, target) || MoltWard.Consume(target)) return;
                var due = _scheduler.Now.Add(SimDuration.FromSeconds(1));
                if (source.IsHero)
                {
                    target.BleedPacket = packet;
                    target.BleedTicks = 3;
                    ReplaceTick("N40",target,due);
                }
                else
                {
                    source.PowerAmounts["bleed"] = packet;
                    source.PowerCounters["bleed.left"] = 3;
                    ReplaceTick("enemy.N40",source,due);
                }
                ScheduleDebuffEcho(source,target,"bleed",packet);
            }

            private void CutEnemyBuff(ActorState target)
            {
                EffectInstanceState longest = null;
                foreach (var effect in _combat.Effects)
                    if (effect.OwnerActorId == target.InstanceId &&
                        effect.DefinitionId.Value != EffectDefinition.ReturningFuryBuff && Positive(effect) && (longest == null ||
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
                    (enemy.SilencedUntil.CompareTo(_scheduler.Now)>0 ? 1 : 0) + (enemy.BleedTicks>0 ? 1 : 0);
                if (statusCount >= 3) _combat.MarkedDeaths = Math.Min(2,_combat.MarkedDeaths + 1);
                if (!enemy.MarkedByHero || !Has("N18") || statusCount == 0 || !_combat.Actors.Exists(a => !a.IsHero && a.Life == ActorLifeState.Alive)) return;
                var next = Find(_targets.ChooseTarget(hero,_combat.Actors));
                var before = ResolveStats(_stats,next,_combat);
                foreach (var debuff in debuffs)
                {
                    if (debuff.DefinitionId.Value == EffectDefinition.AcidShellDebuff ||
                        Abilities.Effects[debuff.DefinitionId].Basis == EffectBasis.IncomingDamage)
                    {
                        var existing = _combat.Effects.Find(e => e.OwnerActorId == next.InstanceId && e.DefinitionId == debuff.DefinitionId);
                        if (existing != null)
                        {
                            if (existing.ExpiresAt.CompareTo(debuff.ExpiresAt) >= 0) { RemoveTimed(debuff); continue; }
                            RemoveTimed(existing);
                        }
                    }
                    debuff.OwnerActorId = next.InstanceId;
                }
                if (enemy.SilencedUntil.CompareTo(next.SilencedUntil)>0) next.SilencedUntil = enemy.SilencedUntil;
                if (enemy.StunnedUntil.CompareTo(_scheduler.Now)>0) StunActor(next,new SimDuration(enemy.StunnedUntil.Microseconds-_scheduler.Now.Microseconds),source:hero);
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
                long oldRevision = enemy.AttackClockRevision;
                long remaining = Math.Max(0,enemy.NextAttackAt.Microseconds-_scheduler.Now.Microseconds);
                _onHitControl.OnHeroHit(_combat,_scheduler,enemy,enemyStats,_random,_attackPriority);
                if (enemy.AttackClockRevision == oldRevision) return;
                _combat.StunnedBoss = true;
                if (remaining > 0 && _combat.Effects.Exists(e => e.OwnerActorId == enemy.InstanceId && Positive(e))) enemy.InterruptedBuff = true;
                if (Has("N08")) RefreshStat("N08.vulnerable",hero,enemy);
                ScheduleDebuffEcho(hero,enemy,"P005.stun");
            }

            private void StunActor(ActorState actor,SimDuration duration, bool wardChecked = false, ActorState source = null)
            {
                if (PetDebuffImmune(source, actor)) return;
                var until = _scheduler.Now.Add(duration);
                if (actor.StunnedUntil.CompareTo(until) >= 0) return;
                if (!wardChecked && MoltWard.Consume(actor)) return;
                until = _scheduler.Now.Add(new SimDuration(ExtendPetDebuff(duration.Microseconds, source, actor)));
                actor.StunnedUntil = until;
                if (source != null && OwnerHas(source,"N08")) RefreshStat("N08.vulnerable",source,actor);
                _scheduler.SuspendPending(e => e.Kind == ScheduledEventKind.Attack && e.Owner.Value == actor.InstanceId);
                actor.AttackClockRevision++;
                actor.NextAttackAt = until.Add(CombatMath.AttackInterval(ResolveStats(_stats,actor,_combat)));
                _scheduler.Schedule(actor.NextAttackAt,_attackPriority,ScheduledEventKind.Attack,new InstanceId(actor.InstanceId),actor.AttackClockRevision,actor.DefinitionId);
            }

            private void TryEnemyStun(ActorState source,ActorState hero)
            {
                if (source.StunSpent || !EnemyTrait(source,"stun-on-hit")) return;
                source.StunSpent = true;
                if (MoltWard.Consume(hero)) return;
                _combat.HeroStunned = true;
                StunActor(hero,SimDuration.FromSeconds(1),wardChecked:true,source:source);
            }

            private void OnRealRevival(ActorState hero)
            {
                var hostile = _combat.Effects.Find(e => e.OwnerActorId == hero.InstanceId && e.SourceActorId != hero.InstanceId && !Positive(e));
                if (hostile != null) _combat.RevivedWeakened = true;
                if (Has("N17"))
                    ReplaceTick("N17",hero,_scheduler.Now.Add(SimDuration.FromSeconds(5)));
            }

            private void ApplyEnemyMirror(ActorState hero,ActorState enemy,DamageResolution hit)
            {
                if (!EnemyTrait(enemy,"thorns") || hero.Life != ActorLifeState.Alive) return;
                var ratio = Has("N58") ? GameNumber.Create(25,-3) : GameNumber.Create(1,-1);
                var damage = Mitigate(enemy,hero,hit.ResolvedDamage.Multiply(ratio),false);
                var previous = hero.Hp;
                var proposed = GameNumber.Max(GameNumber.Zero, hero.Hp.Subtract(damage));
                bool usesBarriers = HasAnyBarrier(hero) && (Has("N72") || Has("N73"));
                hero.Hp = usesBarriers
                    ? ProtectHero(hero, new BasicAttackResult(true, 1, new DamageResolution(damage, proposed, proposed,
                        GameNumber.Min(previous, damage), false), damage),source:enemy).Damage.FinalHp
                    : PreventDeath(hero, proposed);
                if (!usesBarriers) ObserveWinterDamage(enemy,previous.CompareTo(hero.Hp)>0,false);
                hero.RegenAnchorAt = _scheduler.Now; hero.RegenAnchorHp = hero.Hp;
                if (previous.CompareTo(hero.Hp) > 0)
                    RecordVital(new CombatVitalFact(hero.InstanceId,previous.Subtract(hero.Hp),false,true,CombatEventOrigin.Reactive));
                if (hero.Hp.IsZero) { hero.Life=ActorLifeState.Downed; ResolveDowning(hero,_scheduler); }
                else if (!damage.IsZero) _combat.ReflectedSurvived = true;
            }
        }
    }
}
