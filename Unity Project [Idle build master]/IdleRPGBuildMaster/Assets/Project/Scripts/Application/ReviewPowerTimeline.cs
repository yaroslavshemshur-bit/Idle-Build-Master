using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Domain;

namespace IBM.Application
{
    public static class ReviewPowers
    {
        internal const string Cover = "N03.barrier";
        internal const string CoverUntil = "N03.until";
        internal const string ReserveBreath = "N37.hits";
        internal const string Plate = "N72.plate";
        internal const string PlateUntil = "N72.until";
        internal const string HotSteel = "N71.stacks";
        internal const string Inspiration = "N76.inspired";
        internal const string LostHealth = "N84.lost";
        internal const string LowStartReady = "N85.ready";
        internal const string AgileStreak = "N86.streak";
        internal const string AgileEarned = "N86.earned";
        internal const string QuietMicros = "N87.quiet";
        internal const string RhythmActive = "N87.active";
        internal const string RhythmEarned = "N87.earned";

        internal static long Counter(ActorState actor, string key) =>
            actor != null && actor.PowerCounters.TryGetValue(key, out long value) ? value : 0;
        internal static bool AfterLowStart(CombatState combat, ActorState hero) => combat.Active && Counter(hero, LowStartReady) != 0;
        internal static bool HasRhythm(CombatState combat, ActorState hero) => combat.Active && Counter(hero, RhythmActive) != 0;

        public const string IceShield = "event.winter.power.ice-shield";
        public const string ScorchingBarrier = "event.winter.power.scorching-barrier";
        public const string IceSlow = IceShield + ".slow";
        internal const string ScorchingLock = ScorchingBarrier + ".lock.";
        internal static readonly SimDuration WinterDebuffDuration = SimDuration.FromSeconds(3);

        internal static bool IsPowerBlocked(ActorState actor, ContentId power, SimTime now) =>
            Counter(actor, ScorchingLock + power.Value) > now.Microseconds;

        internal static bool HasPowerLocks(ActorState actor, SimTime now) =>
            actor.PowerCounters.Any(entry => entry.Value > now.Microseconds &&
                entry.Key.StartsWith(ScorchingLock, StringComparison.Ordinal));

        internal static void ApplyPowerLock(ActorState actor, IReadOnlyList<ContentId> candidates,
            SimTime now, IRandomStream random)
        {
            var available = new List<ContentId>();
            ContentId earliest = default;
            long firstExpiry = long.MaxValue;
            foreach (var power in candidates)
            {
                long until = Counter(actor, ScorchingLock + power.Value);
                if (until <= now.Microseconds) available.Add(power);
                else if (until < firstExpiry)
                {
                    earliest = power;
                    firstExpiry = until;
                }
            }
            var selected = available.Count == 0 ? earliest :
                available.Count == 1 ? available[0] : available[(int)random.NextBounded((uint)available.Count)];
            if (!string.IsNullOrEmpty(selected.Value))
                actor.PowerCounters[ScorchingLock + selected.Value] = now.Add(WinterDebuffDuration).Microseconds;
        }

        // These powers describe the hero's equipment, victory rewards or combat state.
        internal static bool IsHeroOnly(ContentId id) => RequiresEndless(id) || id.Value is "N85" or "N86" or "N87" or IceShield or ScorchingBarrier;

        private static bool RequiresEndless(ContentId id) => id.Value is "N70" or "N71" or "N72" or "N73" or
            "N74" or "N75" or "N76" or "N77" or "N78" or "N79" or "N80" or "N81" or "N82" or "N83" or "N84";

        internal static bool CanOffer(AccountState account, ContentId id) =>
            !RequiresEndless(id) || EndlessProgression.Unlocked(account);

        internal static void UnlockAfterEndless(AccountState account, ContentCatalog catalog)
        {
            if (!EndlessProgression.Unlocked(account)) return;
            foreach (var id in catalog.Powers.Keys)
                if (RequiresEndless(id)) account.UnlockedPowers.Add(id);
        }

        internal static void ReconcileUnlocks(GameState state, ContentCatalog catalog)
        {
            UnlockAfterEndless(state.Account, catalog);
            if (EndlessProgression.Unlocked(state.Account) || !state.Run.PendingPowerOffer.Exists(RequiresEndless)) return;
            // Previous development builds could roll these cards early. Preserve the pending milestone.
            state.Run.PendingPowerOffer.Clear();
            state.Run.ActivePowerOfferMilestoneId = default;
        }

        internal static GameNumber PlateAmount(ActorState actor, SimTime now) => TimedBarrier(actor, now, Plate, PlateUntil);
        internal static GameNumber CoverAmount(ActorState actor, SimTime now) => TimedBarrier(actor, now, Cover, CoverUntil);

        private static GameNumber TimedBarrier(ActorState actor, SimTime now, string amountId, string untilId) =>
            actor.PowerCounters.TryGetValue(untilId, out var until) && until > now.Microseconds &&
            actor.PowerAmounts.TryGetValue(amountId, out var amount) ? amount : GameNumber.Zero;

        internal static GameNumber AbsorbCover(ActorState actor, SimTime now, GameNumber damage)
        {
            var barrier = CoverAmount(actor,now);
            if (barrier.IsZero || damage.IsZero) return damage;
            var absorbed = GameNumber.Min(damage,barrier);
            actor.PowerAmounts[Cover] = barrier.Subtract(absorbed);
            return damage.Subtract(absorbed);
        }

        internal static void StartCover(ActorState actor, SimTime now)
        {
            if (actor.Hp != actor.MaxHp) return;
            actor.PowerAmounts[Cover] = actor.MaxHp.Multiply(GameNumber.Create(25,-2));
            actor.PowerCounters[CoverUntil] = now.Add(SimDuration.FromSeconds(3)).Microseconds;
        }

        internal static void MarkVictory(CombatState combat, SimTime finishedAt)
        {
            var hero = combat.Actors.Find(a => a.IsHero);
            if (hero != null && hero.Life == ActorLifeState.Alive && !combat.Collections.Died &&
                finishedAt.Microseconds - combat.Collections.StartedAt <= 2000000 &&
                !combat.Actors.Exists(a => !a.IsHero && a.Life != ActorLifeState.Dead))
                hero.PowerCounters["N82.fast"] = 1;
        }

        internal static bool FastVictory(GameState state) =>
            state.Run.OwnedPowers.Contains(new ContentId("N82")) &&
            state.Combat.Actors.Exists(a => a.IsHero && a.PowerCounters.ContainsKey("N82.fast"));
    }

    internal static class HeroBarrierPool
    {
        internal const string Agile = "N86.barrier";

        internal static GameNumber AgileAmount(ActorState hero) =>
            hero.PowerAmounts.TryGetValue(Agile, out var amount) ? amount : GameNumber.Zero;

        internal static GameNumber Total(CombatState combat, ActorState hero, SimTime now) =>
            ReviewPowers.CoverAmount(hero, now).Add(ReviewPowers.PlateAmount(hero, now))
                .Add(combat.BloodBarrier).Add(combat.HealBarrier).Add(combat.GuardBarrier).Add(AgileAmount(hero))
                .Add(PetTotal(combat, now));

        private static GameNumber PetTotal(CombatState combat, SimTime now)
        {
            var total = GameNumber.Zero;
            if (combat.PetBattle != null)
                foreach (var ability in combat.PetBattle.Abilities)
                    if (ability.Active(now.Microseconds)) total = total.Add(ability.Barrier);
            return total;
        }

        internal static GameNumber Grant(CombatState combat, ActorState hero, SimTime now,
            GameNumber current, GameNumber amount, GameNumber sourceLimit)
        {
            var space = GameNumber.Min(sourceLimit.Subtract(current), hero.MaxHp.Subtract(Total(combat, hero, now)));
            return current.Add(GameNumber.Min(amount, GameNumber.Max(GameNumber.Zero, space)));
        }

        internal static void Clamp(CombatState combat, ActorState hero, SimTime now)
        {
            if (Total(combat, hero, now).CompareTo(hero.MaxHp) <= 0 &&
                combat.BloodBarrier.CompareTo(hero.MaxHp.Multiply(GameNumber.Create(5, -1))) <= 0 &&
                combat.HealBarrier.CompareTo(hero.MaxHp.Multiply(GameNumber.Create(1, -1))) <= 0 &&
                AgileAmount(hero).CompareTo(hero.MaxHp.Multiply(GameNumber.Create(5, -1))) <= 0) return;
            var remaining = hero.MaxHp;
            LimitActorBarrier(ReviewPowers.Cover, ReviewPowers.CoverAmount(hero, now));
            combat.BloodBarrier = Take(GameNumber.Min(combat.BloodBarrier, hero.MaxHp.Multiply(GameNumber.Create(5, -1))));
            combat.HealBarrier = Take(GameNumber.Min(combat.HealBarrier, hero.MaxHp.Multiply(GameNumber.Create(1, -1))));
            combat.GuardBarrier = Take(combat.GuardBarrier);
            LimitActorBarrier(ReviewPowers.Plate, ReviewPowers.PlateAmount(hero, now));
            LimitActorBarrier(Agile, GameNumber.Min(AgileAmount(hero), hero.MaxHp.Multiply(GameNumber.Create(5, -1))));
            if (combat.PetBattle != null)
                foreach (var ability in combat.PetBattle.Abilities)
                    if (ability.Active(now.Microseconds)) ability.Barrier = Take(ability.Barrier);

            GameNumber Take(GameNumber amount)
            {
                var kept = GameNumber.Min(amount, remaining);
                remaining = remaining.Subtract(kept);
                return kept;
            }

            void LimitActorBarrier(string key, GameNumber amount)
            {
                if (!amount.IsZero) hero.PowerAmounts[key] = Take(amount);
            }
        }
    }

    public static partial class CombatTimeline
    {
        private sealed partial class OrdinaryAttackHandler
        {
            private bool HasAnyBarrier(ActorState hero) => !HeroBarrierPool.Total(_combat, hero, _scheduler.Now).IsZero;

            private void RecordAgileDefense(ActorState hero, bool hit)
            {
                var id = new ContentId("N86");
                if (Abilities == null || !Abilities.Powers.ContainsKey(id)) return;
                bool owned = Has("N86");
                if (!owned && (EC(hero, ReviewPowers.AgileEarned) != 0 || _account?.UnlockedPowers.Contains(id) == true)) return;
                long count = hit ? 0 : EC(hero, ReviewPowers.AgileStreak) + 1;
                int threshold = owned ? 20 : 40;
                hero.PowerCounters[ReviewPowers.AgileStreak] = count >= threshold ? 0 : count;
                if (count < threshold) return;
                if (!owned)
                {
                    hero.PowerCounters[ReviewPowers.AgileEarned] = 1;
                    return;
                }
                hero.PowerAmounts[HeroBarrierPool.Agile] = HeroBarrierPool.Grant(_combat, hero, _scheduler.Now,
                    HeroBarrierPool.AgileAmount(hero), hero.MaxHp.Multiply(GameNumber.Create(1, -1)),
                    hero.MaxHp.Multiply(GameNumber.Create(5, -1)));
            }

            private void RecordQuietCombat(ActorState hero, long elapsed)
            {
                var id = new ContentId("N87");
                if (Abilities == null || !Abilities.Powers.ContainsKey(id) ||
                    !Has("N87") && (EC(hero, ReviewPowers.RhythmEarned) != 0 || _account?.UnlockedPowers.Contains(id) == true)) return;
                long quiet = EC(hero, ReviewPowers.QuietMicros);
                quiet += Math.Min(elapsed, 10000000 - quiet);
                hero.PowerCounters[ReviewPowers.QuietMicros] = quiet;
                if (quiet == 10000000) hero.PowerCounters[ReviewPowers.RhythmEarned] = 1;
            }

            private void ResetQuietCombat(ActorState hero)
            {
                hero.PowerCounters.Remove(ReviewPowers.QuietMicros);
                if (!Has("N87")) return;
                if (EC(hero, ReviewPowers.RhythmActive) != 0)
                {
                    var before = ResolveStats(_stats, hero, _combat);
                    hero.PowerCounters.Remove(ReviewPowers.RhythmActive);
                    Transition(hero, before, ResolveStats(_stats, hero, _combat));
                }
                if (_combat.Active && hero.Life == ActorLifeState.Alive)
                    ReplaceTick("N87", hero, _scheduler.Now.Add(SimDuration.FromSeconds(3)));
            }

            private void EnsureReviewedTicks(ActorState hero)
            {
                ScheduleOnce("N85", new SimTime(_combat.Collections.StartedAt + 3000000),
                    Has("N85") && EC(hero, ReviewPowers.LowStartReady) == 0);
                if (hero.Life != ActorLifeState.Alive) return;
                ScheduleOnce("N87", _scheduler.Now.Add(new SimDuration(Math.Max(0, 3000000 - EC(hero, ReviewPowers.QuietMicros)))),
                    Has("N87") && EC(hero, ReviewPowers.RhythmActive) == 0);
                ScheduleOnce("N71", _scheduler.Now.Add(SimDuration.FromSeconds(1)), Has("N71"));
                ScheduleOnce("N72", new SimTime(EC(hero, ReviewPowers.PlateUntil)), !EA(hero, ReviewPowers.Plate).IsZero);
                ScheduleOnce("N76", new SimTime(_combat.Collections.StartedAt + 3000000),
                    Has("N76") && !hero.PowerCounters.ContainsKey(ReviewPowers.Inspiration));

                void ScheduleOnce(string id, SimTime due, bool enabled)
                {
                    if (enabled && !_combat.PendingEvents.Exists(e => e.Kind == ScheduledEventKind.PeriodicTick && e.DefinitionId.Value == id))
                        ScheduleTick(id, hero, due.CompareTo(_scheduler.Now) < 0 ? _scheduler.Now : due);
                }
            }

            private bool HandleReviewedTick(ScheduledEvent tick, ActorState hero)
            {
                switch (tick.DefinitionId.Value)
                {
                    case "N71":
                        if (hero.Life == ActorLifeState.Alive)
                        {
                            hero.PowerCounters[ReviewPowers.HotSteel] = checked(EC(hero, ReviewPowers.HotSteel) + 1);
                            ScheduleTick("N71", hero, tick.Due.Add(SimDuration.FromSeconds(1)));
                        }
                        return true;
                    case "N72":
                        hero.PowerAmounts.Remove(ReviewPowers.Plate);
                        return true;
                    case "N76":
                        if (hero.Life != ActorLifeState.Alive || hero.PowerCounters.ContainsKey(ReviewPowers.Inspiration)) return true;
                        UpdateInspiration(hero, 1);
                        return true;
                    case "N85":
                    case "N87":
                        if (tick.DefinitionId.Value == "N87" && hero.Life != ActorLifeState.Alive) return true;
                        var before = ResolveStats(_stats, hero, _combat);
                        hero.PowerCounters[tick.DefinitionId.Value == "N85" ? ReviewPowers.LowStartReady : ReviewPowers.RhythmActive] = 1;
                        Transition(hero, before, ResolveStats(_stats, hero, _combat));
                        return true;
                    default:
                        return false;
                }
            }

            private void UpdateInspiration(ActorState hero, int active)
            {
                var before = ResolveStats(_stats, hero, _combat);
                hero.PowerCounters[ReviewPowers.Inspiration] = active;
                Transition(hero, before, ResolveStats(_stats, hero, _combat));
            }

            private void ClearReviewedOnDeath(ActorState hero)
            {
                hero.PowerAmounts.Remove(ReviewPowers.Plate);
                hero.PowerAmounts.Remove(ReviewPowers.Cover);
                hero.PowerCounters.Remove(ReviewPowers.HotSteel);
                hero.PowerCounters.Remove("N74.hits");
                hero.PowerCounters.Remove(ReviewPowers.AgileStreak);
                hero.PowerAmounts.Remove(HeroBarrierPool.Agile);
                hero.PowerCounters.Remove(ReviewPowers.QuietMicros);
                hero.PowerCounters.Remove(ReviewPowers.RhythmActive);
                _scheduler.SuspendPending(e => e.Kind == ScheduledEventKind.PeriodicTick &&
                    e.Owner.Value == hero.InstanceId && (e.DefinitionId.Value == "N71" || e.DefinitionId.Value == "N87"));
                if (Has("N76")) hero.PowerCounters[ReviewPowers.Inspiration] = 0;
                hero.PowerCounters.Remove(ReviewPowers.LostHealth);
            }

            private void RecordBreathHit(ActorState target)
            {
                if (OwnerHas(target,"N37")) target.PowerCounters[ReviewPowers.ReserveBreath] = Math.Min(5, EC(target,ReviewPowers.ReserveBreath)+1);
            }

            private bool ConsumeBreath(ActorState attacker)
            {
                if (!OwnerHas(attacker,"N37") || EC(attacker,ReviewPowers.ReserveBreath) < 5) return false;
                attacker.PowerCounters.Remove(ReviewPowers.ReserveBreath);
                return true;
            }

            private void UpdateCleanTrail(ActorState hero, bool hit)
            {
                if (!Has("N74") || !_combat.Active || hero.Life != ActorLifeState.Alive ||
                    _combat.Effects.Exists(e => e.OwnerActorId == hero.InstanceId && e.DefinitionId.Value == "N74.evasion")) return;
                const string streak = "N74.hits";
                var hits = hit ? EC(hero, streak) + 1 : 0;
                hero.PowerCounters[streak] = hits == 3 ? 0 : hits;
                if (hits == 3) ApplyStat(new ContentId("N74.evasion"), hero, hero);
            }

            private GameNumber ScaleEnemyHealing(ActorState enemy, GameNumber healing) =>
                EC(enemy, "N79.sealed") != 0 ? healing.Multiply(GameNumber.Create(1, -1)) : healing;

            private void ApplySealedWound(ActorState enemy)
            {
                if (!Has("N79") || EC(enemy, "N79.sealed") != 0 ||
                    EA(enemy, "N79.healed").CompareTo(enemy.MaxHp.Multiply(GameNumber.Create(1, -1))) < 0) return;
                enemy.PowerCounters["N79.sealed"] = 1;
                enemy.RegenAnchorAt = _scheduler.Now;
                enemy.RegenAnchorHp = enemy.Hp;
            }

            private bool? _reviewBossEncounter;

            private ActorState FindReviewedBoss()
            {
                if (!_reviewBossEncounter.HasValue)
                {
                    _reviewBossEncounter = false;
                    foreach (var stage in Abilities.Stages.Values)
                        if (stage.IsBossStage && stage.EncounterIds[0] == _combat.EncounterId) { _reviewBossEncounter = true; break; }
                }
                return _reviewBossEncounter.Value ? _combat.Actors.Find(a => !a.IsHero && a.Life == ActorLifeState.Alive) : null;
            }

            private (ActorState hero, GameNumber priorHp, GameNumber priorMax, int vitalIndex,
                EffectInstanceState slow, ActorState boss, bool bossAboveHalf) CaptureReviewedEvent()
            {
                if (!Has("N76") && !Has("N77") && !Has("N78") && !Has("N83") && !Has("N84") && (Abilities == null || !Abilities.Powers.ContainsKey(new ContentId("N87")))) return default;
                var hero = _combat.Actors.Find(a => a.IsHero);
                if (hero == null || hero.Life != ActorLifeState.Alive) return default;
                var slow = Has("N78") ? FindTrackedSlow(hero) : null;
                var boss = Has("N83") && EC(hero, "N83.used") == 0
                    ? FindReviewedBoss()
                    : null;
                return (hero, hero.Hp, hero.MaxHp, Vitals.Count, slow, boss,
                    boss != null && boss.Hp.CompareTo(boss.MaxHp.Multiply(GameNumber.Create(5, -1))) >= 0);
            }

            private EffectInstanceState FindTrackedSlow(ActorState hero)
            {
                var tracked = EC(hero, "N78.slow");
                return tracked > 0 ? _combat.Effects.Find(e => e.InstanceId == (ulong)tracked) : null;
            }

            private void FinishReviewedEvent((ActorState hero, GameNumber priorHp, GameNumber priorMax, int vitalIndex,
                EffectInstanceState slow, ActorState boss, bool bossAboveHalf) before)
            {
                var hero = before.hero;
                if (hero == null) return;
                bool damage = false;
                if (Has("N76") || Has("N77") || Has("N84") || Abilities.Powers.ContainsKey(new ContentId("N87")))
                    for (int i = before.vitalIndex; i < Vitals.Count; i++)
                        if (Vitals[i].Hero && !Vitals[i].Healing) { damage = true; break; }
                if (damage) ResetQuietCombat(hero);
                if (damage && Has("N76") && EC(hero, ReviewPowers.Inspiration) != 0)
                    UpdateInspiration(hero, 0);
                else if (damage && Has("N76"))
                    hero.PowerCounters[ReviewPowers.Inspiration] = 0;

                if (hero.Life != ActorLifeState.Alive) return;
                if (!_combat.Active)
                {
                    var endStats = ResolveStats(_stats, hero, _combat);
                    if (EC(hero, ReviewPowers.Inspiration) == 1) hero.PowerCounters[ReviewPowers.Inspiration] = 0;
                    hero.PowerCounters.Remove(ReviewPowers.LostHealth);
                    hero.PowerCounters.Remove(ReviewPowers.HotSteel);
                    hero.PowerAmounts.Remove(ReviewPowers.Plate);
                    if (Has("N76") || Has("N84")) Transition(hero, endStats, ResolveStats(_stats, hero, _combat));
                    return;
                }
                if (damage && Has("N84") && EC(hero, ReviewPowers.LostHealth) == 0 &&
                    hero.Hp.CompareTo(hero.MaxHp.Multiply(GameNumber.Create(8, -1))) < 0)
                {
                    var healthy = ResolveStats(_stats, hero, _combat);
                    hero.PowerCounters[ReviewPowers.LostHealth] = 1;
                    Transition(hero, healthy, ResolveStats(_stats, hero, _combat));
                }
                var low = GameNumber.Create(3, -1);
                if (damage && Has("N77") && before.priorHp.CompareTo(before.priorMax.Multiply(low)) >= 0 &&
                    hero.Hp.CompareTo(hero.MaxHp.Multiply(low)) < 0)
                    RefreshStat("N77.regen", hero, hero);

                if (Has("N78") && EC(hero, "N78.used") == 0)
                {
                    if (before.slow == null)
                    {
                        var slow = _combat.Effects.Find(e => e.OwnerActorId == hero.InstanceId &&
                            e.SourceActorId != hero.InstanceId && !Positive(e) &&
                            (Abilities.Effects[e.DefinitionId].StatTarget == CombatStat.AttackSpeedRating ||
                             Abilities.Effects[e.DefinitionId].Basis == EffectBasis.AttackFrequency));
                        if (slow != null) hero.PowerCounters["N78.slow"] = checked((long)slow.InstanceId);
                    }
                    else if (FindTrackedSlow(hero) == null)
                    {
                        // Use a positive completion flag because persisted counters are nonnegative.
                        hero.PowerCounters.Remove("N78.slow");
                        hero.PowerCounters["N78.used"] = 1;
                        ApplyStat(new ContentId("N78.rhythm"), hero, hero);
                    }
                }

                if (before.bossAboveHalf &&
                    before.boss.Hp.CompareTo(before.boss.MaxHp.Multiply(GameNumber.Create(5, -1))) < 0)
                {
                    hero.PowerCounters["N83.used"] = 1;
                    ApplyStat(new ContentId("N83.frequency"), hero, hero);
                    ApplyStat(new ContentId("N83.regen"), hero, hero);
                }
            }
        }
    }
}
