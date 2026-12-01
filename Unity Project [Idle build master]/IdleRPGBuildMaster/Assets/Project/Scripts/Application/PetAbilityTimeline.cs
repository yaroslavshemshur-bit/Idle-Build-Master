using System;
using IBM.Domain;

namespace IBM.Application
{
    public static partial class CombatTimeline
    {
        private sealed partial class OrdinaryAttackHandler
        {
            private ulong extraAttackOwner;

            private PetAccountState PetAccount => _account?.Pets;
            private PetBattleState PetBattle => _combat.PetBattle;
            private long PetNow => _scheduler.Now.Microseconds;

            internal void StartPetClock()
            {
                if (PetAccount?.Catalog == null) return;
                PetBattleState.Sync(_combat, PetAccount);
                if (PetBattle.Abilities.Count == 0) return;
                var hero = _combat.Actors.Find(actor => actor.IsHero);
                foreach (var ability in PetBattle.Abilities)
                {
                    if (ability.Active(PetNow)) SchedulePet(ability, ability.Until);
                    if (hero?.Life == ActorLifeState.Alive) ScheduleActivation(ability);
                    if (hero?.Life == ActorLifeState.Alive && ability.Definition.Trigger == PetAbilityTrigger.LowHealth &&
                        ability.ReadyAt <= PetNow && Below(hero, ability.Factor("heroHpThresholdBp")))
                        SchedulePet(ability, PetNow);
                }
            }

            private void SchedulePet(PetAbilityState ability, long at)
            {
                if (at < PetNow || _scheduler.HasPending(entry => entry.Kind == ScheduledEventKind.PetBoundary &&
                    entry.Owner.Value == ability.InstanceId && entry.Due.Microseconds == at)) return;
                _scheduler.Schedule(new SimTime(at), _attackPriority == int.MinValue ? int.MinValue : _attackPriority - 1,
                    ScheduledEventKind.PetBoundary, new InstanceId(ability.InstanceId), 1, ability.Definition.Id);
            }

            private void ScheduleActivation(PetAbilityState ability)
            {
                switch (ability.Definition.Trigger)
                {
                    case PetAbilityTrigger.ReadyInCombat:
                        SchedulePet(ability, Math.Max(PetNow, ability.ReadyAt));
                        break;
                    case PetAbilityTrigger.LowHealth:
                        if (ability.ReadyAt > PetNow) SchedulePet(ability, ability.ReadyAt);
                        break;
                }
            }

            private void PetBoundary(ScheduledEvent scheduled)
            {
                var ability = PetBattle?.Find(scheduled.Owner.Value);
                if (ability == null || ability.Definition.Id != scheduled.DefinitionId || !_combat.Active) return;
                var hero = _combat.Actors.Find(actor => actor.IsHero);
                if (hero == null) return;
                if (ability.Until != 0 && ability.Until <= PetNow) ExpirePet(ability, hero);
                if (!_combat.Active || hero.Life != ActorLifeState.Alive || ability.ReadyAt > PetNow) return;
                if (ability.Definition.Trigger is PetAbilityTrigger.ReadyInCombat or PetAbilityTrigger.LowHealth)
                    ActivatePet(ability, hero);
            }

            private void ExpirePet(PetAbilityState ability, ActorState hero)
            {
                var actor = ability.Target == 0 || ability.Definition.HandlerId.Value != "frozen_armor" ? hero :
                    _combat.Actors.Find(value => value.InstanceId == ability.Target);
                DerivedStats before = default;
                bool affectsStats = actor != null && StatWindow(ability);
                if (affectsStats)
                {
                    var now = _combat.Time;
                    _combat.Time = new SimTime(Math.Max(0, ability.Until - 1));
                    before = ResolveStats(_stats, actor, _combat);
                    _combat.Time = now;
                }
                ability.ClearWindow();
                PetBattle.Changed();
                if (affectsStats && actor.Life != ActorLifeState.Dead)
                    Transition(actor, before, ResolveStats(_stats, actor, _combat), preserveAbsoluteHp: true);
            }

            private static bool StatWindow(PetAbilityState ability) =>
                ability.Definition.HandlerId.Value is "perfect_guard" or "limit_break" or "divine_critical" or
                    "critical_overflow" or "spirit_link" or "frozen_armor";

            private void BeginPetWindow(PetAbilityState ability)
            {
                PetBattleState.Activate(PetAccount, ability, PetNow);
                PetBattle.Changed();
                _scheduler.SuspendPending(entry => entry.Kind == ScheduledEventKind.PetBoundary && entry.Owner.Value == ability.InstanceId);
                if (ability.Until != 0) SchedulePet(ability, ability.Until);
                ScheduleActivation(ability);
            }

            private void ActivatePet(PetAbilityState ability, ActorState hero)
            {
                string id = ability.Definition.HandlerId.Value;
                if (id == "natures_blessing" && !Below(hero, ability.Factor("heroHpThresholdBp"))) return;
                if (id == "spirit_link" && (PetAccount.Equipped[0] == 0 || PetAccount.Equipped[1] == 0)) return;
                if (id == "overcharge" && extraAttackOwner != 0) return;
                var before = StatWindow(ability) || id == "purifying_light" ? ResolveStats(_stats, hero, _combat) : default;
                BeginPetWindow(ability);

                switch (id)
                {
                    case "fire_breath":
                        var attack = ResolveStats(_stats, hero, _combat);
                        var damage = attack.MinDamage.Add(attack.MaxDamage).Multiply(GameNumber.Create(5, -1))
                            .Multiply(PetScale(ability, "damageBp"));
                        foreach (var target in _combat.Actors)
                            if (!target.IsHero && target.Life == ActorLifeState.Alive) PetDamage(ability, hero, target, damage);
                        break;
                    case "assassinate":
                        ScanExecutions(hero, ability);
                        break;
                    case "stone_shield":
                        var amount = hero.MaxHp.Multiply(PetScale(ability, "barrierMaxHpBp"));
                        ability.Barrier = HeroBarrierPool.Grant(_combat, hero, _scheduler.Now, ability.Barrier, amount, amount);
                        break;
                    case "overcharge":
                        PerformOvercharge(ability, hero);
                        break;
                    case "natures_blessing":
                        ApplyHealing(hero, hero.MaxHp.Subtract(hero.Hp).Multiply(PetScale(ability, "missingHpHealingBp")));
                        break;
                    case "ancient_wisdom":
                        ability.Reserve = PetScale(ability, "experienceBonusBp");
                        break;
                    case "purifying_light":
                        Purify(hero, before);
                        break;
                }
                if (StatWindow(ability) && hero.Life != ActorLifeState.Dead)
                    Transition(hero, before, ResolveStats(_stats, hero, _combat), preserveAbsoluteHp: true);
            }

            private GameNumber PetScale(PetAbilityState ability, string parameter) =>
                PetBattleState.Scaled(PetAccount, ability, parameter);

            private static bool Below(ActorState actor, GameNumber fraction) =>
                actor.Hp.CompareTo(actor.MaxHp.Multiply(fraction)) < 0;

            private void PerformOvercharge(PetAbilityState ability, ActorState hero)
            {
                var before = ResolveStats(_stats, hero, _combat);
                long revision = hero.AttackClockRevision;
                extraAttackOwner = ability.InstanceId;
                try
                {
                    for (int i = 0; i < ability.Param("normalAttackCount") && _combat.Active && hero.Life == ActorLifeState.Alive; i++)
                        HandleCore(new ScheduledEvent(_scheduler.Now, _attackPriority, 0, ScheduledEventKind.Attack,
                            new InstanceId(hero.InstanceId), hero.AttackClockRevision, hero.DefinitionId), _scheduler);
                }
                finally { extraAttackOwner = 0; }
                if (_combat.Active && hero.Life == ActorLifeState.Alive && hero.AttackClockRevision == revision)
                    RelativeCombatClockAdjustment.RescaleAttack(hero, _scheduler, before,
                        ResolveStats(_stats, hero, _combat), _attackPriority);
            }

            private void PetDamage(PetAbilityState ability, ActorState hero, ActorState enemy, GameNumber damage, bool execute = false)
            {
                if (enemy.Life != ActorLifeState.Alive || damage.IsZero) return;
                var packet = execute ? enemy.Hp : Mitigate(hero, enemy, damage, false);
                var proposed = GameNumber.Max(GameNumber.Zero, enemy.Hp.Subtract(packet));
                var applied = execute
                    ? new DamageResolution(packet, GameNumber.Zero, GameNumber.Zero, enemy.Hp, false)
                    : ProtectEnemy(enemy, new BasicAttackResult(true, 1,
                        new DamageResolution(packet, proposed, proposed, GameNumber.Min(packet, enemy.Hp), false))).Damage;
                enemy.Hp = applied.FinalHp;
                enemy.RegenAnchorAt = _scheduler.Now;
                enemy.RegenAnchorHp = enemy.Hp;
                Reactions.Add(new ReactiveDamageRecord(ability.Definition.Id, hero.InstanceId, enemy.InstanceId, packet));
                if (!applied.ActualHpLost.IsZero) RecordVital(new CombatVitalFact(enemy.InstanceId, applied.ActualHpLost, false,
                    false, CombatEventOrigin.PetAbility, petInstanceId: ability.InstanceId));
                if (enemy.Hp.IsZero) FinishEnemy(enemy);
            }

            private bool PetBoss(ActorState enemy) => !enemy.IsHero &&
                (EndlessProgression.IsBossFloor(enemy.EndlessLevel) || !_ordinary &&
                    (_combat.Actors.Count == 2 || Abilities != null &&
                     (Abilities.Enemies[enemy.DefinitionId].BossRollCount > 0 ||
                      !string.IsNullOrEmpty(Abilities.Enemies[enemy.DefinitionId].BehaviorId.Value))));

            private void ScanExecutions(ActorState hero, PetAbilityState ability)
            {
                foreach (var enemy in _combat.Actors)
                {
                    if (enemy.IsHero || enemy.Life != ActorLifeState.Alive || !Below(enemy, ability.Factor("targetHpThresholdBp"))) continue;
                    if (PetBoss(enemy))
                    {
                        if (ability.Used) continue;
                        ability.Used = true;
                        var attack = ResolveStats(_stats, hero, _combat);
                        var mean = attack.MinDamage.Add(attack.MaxDamage).Multiply(GameNumber.Create(5, -1));
                        PetDamage(ability, hero, enemy, mean.Multiply(PetScale(ability, "bossDamageBp")));
                    }
                    else PetDamage(ability, hero, enemy, enemy.Hp, execute: true);
                }
            }

            private GameNumber ModifyNormalPetDamage(ActorState target, GameNumber damage)
            {
                if (PetBattle == null || target.IsHero) return damage;
                var basis = damage;
                foreach (var ability in PetBattle.Abilities)
                {
                    if (!ability.Active(PetNow)) continue;
                    switch (ability.Definition.HandlerId.Value)
                    {
                        case "blood_frenzy":
                            damage = damage.Multiply(GameNumber.One.Add(PetScale(ability, "normalDamagePerStackBp")
                                .Multiply(GameNumber.FromInt64(ability.Stacks))));
                            break;
                        case "dragons_fury":
                            damage = damage.Multiply(GameNumber.One.Add(PetScale(ability, "damagePerStackBp")
                                .Multiply(GameNumber.FromInt64(ability.Stacks))));
                            break;
                        case "soul_reaper":
                            var missing = GameNumber.One.Subtract(target.Hp.Divide(target.MaxHp));
                            damage = damage.Multiply(GameNumber.One.Add(GameNumber.Min(ability.Factor("maxDamageBonusBp"),
                                missing.Multiply(PetBattleState.Scale(PetAccount)))));
                            break;
                        case "eternal_flame":
                            damage = damage.Add(GameNumber.Min(ability.Reserve, basis.Multiply(ability.Factor("maxNormalDamageBonusBp"))));
                            ability.Reserve = GameNumber.Zero;
                            break;
                    }
                }
                return damage;
            }

            private void PetSelectTarget(ActorState target)
            {
                if (PetBattle == null || target.IsHero) return;
                foreach (var ability in PetBattle.Abilities)
                    if (ability.Definition.HandlerId.Value == "dragons_fury" && ability.Active(PetNow) && ability.Target != target.InstanceId)
                    {
                        ability.Target = target.InstanceId;
                        ability.Stacks = 0;
                    }
            }

            private void PetAfterAttack(ActorState attacker, ActorState target, BasicAttackResult hit)
            {
                if (PetBattle == null || !hit.Hit || attacker.IsHero == target.IsHero) return;
                if (attacker.IsHero)
                {
                    foreach (var ability in PetBattle.Abilities)
                    {
                        if (!ability.Active(PetNow)) continue;
                        switch (ability.Definition.HandlerId.Value)
                        {
                            case "blood_frenzy" when hit.CriticalLevel > 0:
                                ability.Stacks = Math.Min(ability.Param("maxStacks"), ability.Stacks + 1);
                                break;
                            case "dragons_fury":
                                ability.Stacks = Math.Min(ability.Param("maxStacks"), ability.Stacks + 1);
                                break;
                            case "celestial_echo" when hit.CriticalLevel > 0:
                                PetDamage(ability, attacker, target, hit.Damage.ActualHpLost.Multiply(PetScale(ability, "actualCriticalDamageBp")));
                                break;
                        }
                    }
                }
                else
                {
                    foreach (var ability in PetBattle.Abilities)
                        switch (ability.Definition.HandlerId.Value)
                        {
                            case "adaptive_shell" when ability.Active(PetNow):
                                ability.Stacks = Math.Min(10, ability.Stacks + 1);
                                break;
                            case "frozen_armor" when ability.ReadyAt <= PetNow && attacker.Life == ActorLifeState.Alive:
                                ApplyPetFreeze(ability, attacker);
                                break;
                        }
                    ReflectPetDamage(attacker, target, hit.Damage.ActualHpLost);
                }
            }

            private void ReflectPetDamage(ActorState source, ActorState hero, GameNumber damage)
            {
                if (PetBattle == null || source.IsHero || source.Life != ActorLifeState.Alive || damage.IsZero) return;
                foreach (var ability in PetBattle.Abilities)
                    if (ability.Definition.HandlerId.Value == "mirror_armor" && ability.Active(PetNow))
                        PetDamage(ability, hero, source, damage.Multiply(PetScale(ability, "actualDamageReflectionBp")));
            }

            private void ApplyPetFreeze(PetAbilityState ability, ActorState attacker)
            {
                var previousTarget = ability.Target == 0 ? null : _combat.Actors.Find(actor => actor.InstanceId == ability.Target);
                var previous = previousTarget == null ? default : ResolveStats(_stats, previousTarget, _combat);
                var before = ResolveStats(_stats, attacker, _combat);
                BeginPetWindow(ability);
                ability.Target = attacker.InstanceId;
                ability.Reserve = PetScale(ability, "attackFrequencyReductionBp");
                if (previousTarget != null && previousTarget != attacker && previousTarget.Life == ActorLifeState.Alive)
                    Transition(previousTarget, previous, ResolveStats(_stats, previousTarget, _combat));
                Transition(attacker, before, ResolveStats(_stats, attacker, _combat));
            }

            private void PetPostEvent()
            {
                if (PetBattle == null || PetBattle.Abilities.Count == 0 || !_combat.Active) return;
                var hero = _combat.Actors.Find(actor => actor.IsHero);
                if (hero == null || hero.Life != ActorLifeState.Alive) return;
                foreach (var ability in PetBattle.Abilities)
                {
                    if (ability.Definition.HandlerId.Value == "assassinate" && ability.Active(PetNow)) ScanExecutions(hero, ability);
                    if (ability.Definition.Trigger == PetAbilityTrigger.LowHealth && ability.ReadyAt <= PetNow)
                        ActivatePet(ability, hero);
                }
            }

            private GameNumber ProtectWithPets(ActorState hero, GameNumber damage, bool fromEnemy)
            {
                if (PetBattle?.IsActive("last_stand", PetNow) == true) return GameNumber.Zero;
                if (!fromEnemy || PetBattle == null) return damage;
                var reduction = ResolveStats(_stats, hero, _combat).PetDamageReduction;
                var remaining = GameNumber.One.Subtract(reduction);
                foreach (var ability in PetBattle.Abilities)
                {
                    if (!ability.Active(PetNow)) continue;
                    var layer = ability.Definition.HandlerId.Value switch
                    {
                        "adaptive_shell" => GameNumber.Min(ability.Factor("maxDamageReductionBp"),
                            PetScale(ability, "damageReductionPerStackBp").Multiply(GameNumber.FromInt64(ability.Stacks))),
                        "titans_resolve" => GameNumber.Min(ability.Factor("maxDamageReductionBp"),
                            GameNumber.One.Subtract(hero.Hp.Divide(hero.MaxHp)).Multiply(PetBattleState.Scale(PetAccount))),
                        _ => GameNumber.Zero
                    };
                    remaining = remaining.Multiply(GameNumber.One.Subtract(layer));
                }
                damage = damage.Multiply(GameNumber.Max(GameNumber.Create(5, -2), remaining));
                foreach (var ability in PetBattle.Abilities)
                    if (ability.Active(PetNow) && ability.Definition.HandlerId.Value == "world_barrier")
                        damage = GameNumber.Min(damage, hero.MaxHp.Multiply(ability.Factor("maxHpDamageCapBp")));
                return damage;
            }

            private GameNumber TryPetLastStand(ActorState hero)
            {
                if (PetBattle == null) return GameNumber.Zero;
                if (PetBattle.IsActive("last_stand", PetNow)) return GameNumber.Min(hero.Hp, GameNumber.One);
                foreach (var ability in PetBattle.Abilities)
                    if (ability.Definition.Trigger == PetAbilityTrigger.LethalHit && ability.ReadyAt <= PetNow)
                    {
                        BeginPetWindow(ability);
                        return GameNumber.Min(hero.MaxHp, GameNumber.FromInt64(ability.Param("remainingHp")));
                    }
                return GameNumber.Zero;
            }

            private void StorePetOverheal(GameNumber excess)
            {
                if (PetBattle == null || excess.IsZero) return;
                foreach (var ability in PetBattle.Abilities)
                    if (ability.Active(PetNow) && ability.Definition.HandlerId.Value == "eternal_flame")
                        ability.Reserve = ability.Reserve.Add(excess.Multiply(PetBattleState.Scale(PetAccount)));
            }

            private bool PetDebuffImmune(ActorState source, ActorState target) =>
                target.IsHero && source != null && !source.IsHero && PetBattle?.IsActive("purifying_light", PetNow) == true;

            private void Purify(ActorState hero, DerivedStats before)
            {
                foreach (var effect in _combat.Effects.FindAll(value => value.OwnerActorId == hero.InstanceId &&
                             value.SourceActorId != hero.InstanceId && !Positive(value)))
                    RemoveTimed(effect);
                hero.SilencedUntil = _scheduler.Now;
                if (hero.StunnedUntil.CompareTo(_scheduler.Now) > 0)
                {
                    hero.StunnedUntil = _scheduler.Now;
                    _scheduler.SuspendPending(entry => entry.Kind == ScheduledEventKind.Attack && entry.Owner.Value == hero.InstanceId);
                    hero.AttackClockRevision++;
                    hero.NextAttackAt = _scheduler.Now.Add(CombatMath.AttackInterval(ResolveStats(_stats, hero, _combat)));
                    _scheduler.Schedule(hero.NextAttackAt, _attackPriority, ScheduledEventKind.Attack,
                        new InstanceId(hero.InstanceId), hero.AttackClockRevision, hero.DefinitionId);
                }
                foreach (var enemy in _combat.Actors)
                    if (!enemy.IsHero) { enemy.PowerAmounts.Remove("bleed"); enemy.PowerCounters.Remove("bleed.left"); }
                _scheduler.SuspendPending(entry => entry.Kind == ScheduledEventKind.PeriodicTick && entry.DefinitionId.Value == "enemy.N40");
                Transition(hero, before, ResolveStats(_stats, hero, _combat));
            }

            private long PetEffectDuration(long duration, EffectDefinition effect, ActorState source, ActorState target)
            {
                if (PetBattle == null || !source.IsHero || duration <= 0 || effect.Operation != EffectOperation.ModifyStat)
                    return duration;
                if (source.InstanceId == target.InstanceId && Positive(effect) && PetPowerRules.Extendable(effect))
                {
                    var factor = PetBattleState.Passive(PetAccount, _combat)?.Active(PetStat.PowerDuration) ?? GameNumber.Zero;
                    foreach (var ability in PetBattle.Abilities)
                        if (ability.Active(PetNow) && ability.Definition.HandlerId.Value == "temporal_surge")
                            factor = factor.Add(PetScale(ability, "durationBonusBp"));
                    return checked(duration + (long)Math.Round(duration * factor.ToBoundedDouble(), MidpointRounding.AwayFromZero));
                }
                if (!target.IsHero && !Positive(effect)) duration = ExtendPetDebuff(duration, source, target);
                return duration;
            }

            private long ExtendPetDebuff(long duration, ActorState source, ActorState target)
            {
                if (PetBattle == null || source?.IsHero != true || target.IsHero || replayingDebuff || duration <= 0) return duration;
                long basis = duration;
                foreach (var ability in PetBattle.Abilities)
                    if (ability.Definition.Trigger == PetAbilityTrigger.DebuffApplied && ability.ReadyAt <= PetNow)
                    {
                        BeginPetWindow(ability);
                        duration = checked(duration + Math.Min(ability.Param("maxExtraSeconds") * 1_000_000L,
                            (long)Math.Round(basis * PetScale(ability, "durationBonusBp").ToBoundedDouble(), MidpointRounding.AwayFromZero)));
                    }
                return duration;
            }
        }
    }

    internal static class PetPowerRules
    {
        // Timed stat buffs only. Service timers, stack counters, new abilities and
        // tactical flags (e.g. immunity and guaranteed procs) use their own clocks.
        internal static bool Amplifiable(EffectDefinition effect) => Extendable(effect) && effect.Basis == EffectBasis.Authored;
        internal static bool Extendable(EffectDefinition effect) => effect.Operation == EffectOperation.ModifyStat &&
            (effect.Basis == EffectBasis.Authored || effect.Basis == EffectBasis.AttackFrequency) &&
            (effect.StatKind == StatModifierKind.Flat && effect.Magnitude.CompareTo(GameNumber.Zero) > 0 ||
             effect.StatKind == StatModifierKind.Multiplier && effect.Magnitude.CompareTo(GameNumber.One) > 0) &&
            effect.Id.Value != EffectDefinition.DeftHandBuff && effect.Id.Value != "N67.fury";
    }
}
