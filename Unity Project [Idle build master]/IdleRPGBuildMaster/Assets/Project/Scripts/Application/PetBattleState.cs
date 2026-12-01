using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    internal sealed class PetAbilityState
    {
        internal ulong InstanceId;
        internal PetAbilityDefinition Definition;
        internal long ReadyAt, Until;
        internal ulong Target;
        internal int Stacks;
        internal bool Used;
        internal GameNumber Reserve;
        internal GameNumber Barrier;

        internal PetAbilityState Copy() => (PetAbilityState)MemberwiseClone();
        internal bool Active(long now) => Until > now;
        internal void ClearWindow()
        {
            Until = 0;
            Target = 0;
            Stacks = 0;
            Used = false;
            Reserve = Barrier = GameNumber.Zero;
        }

        internal int Param(string key) => Definition.Parameters[key];
        internal GameNumber Factor(string key) => GameNumber.Create(Param(key), -4);
    }

    internal sealed class PetBattleState
    {
        internal List<PetAbilityState> Abilities { get; } = new List<PetAbilityState>(2);
        internal long KillCount;
        internal long VictoryAt = -1;
        internal RngStreamState Random;
        internal long ModifierRevision;
        internal Dictionary<ulong, GameNumber> KillExperience;
        internal PetPassiveBonuses LinkedPassives;

        internal PetBattleState Copy()
        {
            var copy = new PetBattleState { KillCount = KillCount, VictoryAt = VictoryAt, Random = Random?.Copy(), ModifierRevision = ModifierRevision,
                KillExperience = KillExperience == null ? null : new Dictionary<ulong, GameNumber>(KillExperience),
                LinkedPassives = LinkedPassives };
            foreach (var ability in Abilities) copy.Abilities.Add(ability.Copy());
            return copy;
        }

        internal PetBattleState Carry()
        {
            var copy = Copy();
            copy.KillExperience = null;
            copy.VictoryAt = -1;
            foreach (var ability in copy.Abilities)
            {
                if (ability.Definition.HandlerId.Value == "frozen_armor") ability.ClearWindow();
                if (ability.Definition.HandlerId.Value == "dragons_fury") { ability.Target = 0; ability.Stacks = 0; }
            }
            copy.Changed();
            return copy;
        }

        internal PetAbilityState Find(ulong instanceId) => Abilities.Find(row => row.InstanceId == instanceId);

        // Only successful activations move the deadline of an existing ability forward.
        // Report each pet once per presentation slice, including loot abilities.
        internal IReadOnlyList<ulong> ActivationsSince(PetBattleState before)
        {
            if (before == null) return Array.Empty<ulong>();
            List<ulong> activated = null;
            foreach (var ability in Abilities)
            {
                var previous = before.Find(ability.InstanceId);
                if (previous != null && ability.ReadyAt > previous.ReadyAt)
                    (activated ??= new List<ulong>(2)).Add(ability.InstanceId);
            }
            return activated == null ? Array.Empty<ulong>() : activated.AsReadOnly();
        }

        internal bool IsActive(string id, long now) =>
            Abilities.Exists(state => state.Definition.HandlerId.Value == id && state.Active(now));

        internal void Changed()
        {
            ModifierRevision++;
            LinkedPassives = null;
        }

        internal static void Sync(CombatState combat, PetAccountState account)
        {
            if (account?.Catalog == null) return;
            var battle = combat.PetBattle ??= new PetBattleState();
            if (!account.Mode.Allows(PetModeFeatures.Abilities))
            {
                if (battle.Abilities.Count != 0) { battle.Abilities.Clear(); battle.Changed(); }
                return;
            }
            bool changed = battle.Abilities.RemoveAll(ability =>
                account.Equipped[0] != ability.InstanceId && account.Equipped[1] != ability.InstanceId) != 0;
            foreach (ulong id in account.Equipped)
            {
                if (id == 0 || battle.Find(id) != null) continue;
                var pet = account.Instances[id];
                if (string.IsNullOrEmpty(pet.AbilityId.Value)) continue;
                var definition = account.Catalog.Abilities[pet.AbilityId];
                battle.Abilities.Add(new PetAbilityState { InstanceId = id, Definition = definition,
                    ReadyAt = checked(combat.Time.Microseconds + Cooldown(account, definition)) });
                changed = true;
            }
            if (changed)
            {
                battle.Abilities.Sort((left, right) => left.InstanceId.CompareTo(right.InstanceId));
                combat.PendingEvents.RemoveAll(entry => entry.Kind == ScheduledEventKind.PetBoundary && battle.Find(entry.Owner.Value) == null);
                battle.Changed();
            }
        }

        internal static GameNumber Scale(PetAccountState account) =>
            GameNumber.One.Add(account.PassiveBonuses?.Nursery(PetStat.AbilityAmplification) ?? GameNumber.Zero);

        internal static long Cooldown(PetAccountState account, PetAbilityDefinition definition)
        {
            var reduction = GameNumber.Min(GameNumber.Create(5, -1), account.PassiveBonuses?.Nursery(PetStat.CooldownReduction) ?? GameNumber.Zero);
            return checked((long)Math.Round(definition.CooldownSeconds * 1_000_000d * (1 - reduction.ToBoundedDouble()),
                MidpointRounding.AwayFromZero));
        }

        internal static GameNumber Scaled(PetAccountState account, PetAbilityState ability, string parameter) =>
            ability.Factor(parameter).Multiply(Scale(account));

        internal static void Activate(PetAccountState account, PetAbilityState ability, long now)
        {
            if (!ability.Active(now)) ability.ClearWindow();
            ability.ReadyAt = checked(now + Cooldown(account, ability.Definition));
            if (ability.Definition.DurationSeconds != 0) ability.Until = checked(now + ability.Definition.DurationSeconds * 1_000_000L);
        }

        internal static bool TryRoll(PetAccountState account, PetAbilityState ability, long now, IRandomStream random)
        {
            if (ability.ReadyAt > now || !Roll(account, ability, random)) return false;
            Activate(account, ability, now);
            return true;
        }

        internal static bool Roll(PetAccountState account, PetAbilityState ability, IRandomStream random)
        {
            double chance = Math.Min(1, Scaled(account, ability, "chanceBp").ToBoundedDouble());
            return chance >= 1 || random.NextUnitDouble() < chance;
        }

        internal static PetPassiveBonuses Passive(PetAccountState pets, CombatState combat, long? at = null)
        {
            var baseline = pets?.PassiveBonuses;
            var battle = combat?.PetBattle;
            long time = at ?? combat?.Time.Microseconds ?? 0;
            if (baseline == null || battle == null || !battle.IsActive("spirit_link", time))
                return baseline;
            if (time != combat.Time.Microseconds) return new PetPassiveBonuses(pets.Catalog, pets, battle, time);
            return battle.LinkedPassives ??= new PetPassiveBonuses(pets.Catalog, pets, battle, combat.Time.Microseconds);
        }

        internal GameNumber ExperienceBonus(PetAccountState account, long now)
        {
            var factor = GameNumber.Zero;
            foreach (var ability in Abilities)
            {
                if (!ability.Active(now)) continue;
                if (ability.Definition.HandlerId.Value == "ancient_wisdom")
                    factor = factor.Add(ability.Reserve);
                else if (ability.Definition.HandlerId.Value == "harvest_of_knowledge")
                    factor = factor.Add(GameNumber.Min(ability.Factor("maxExperienceBonusBp"),
                        Scaled(account, ability, "baseExperienceBonusBp").Add(Scaled(account, ability, "experienceBonusPerIntervalBp")
                            .Multiply(GameNumber.FromInt64(KillCount / ability.Param("killsPerInterval"))))));
            }
            return GameNumber.One.Add(factor);
        }
    }

    public sealed partial class GameSession
    {
        private void RestorePetSlowClocks(GameState before, GameState after)
        {
            if (!after.Combat.Active || before.Combat.PetBattle == null) return;
            var balance = _catalog.Balance;
            var stats = new CatalogCombatStatsProvider(after.Run, _catalog, balance,
                new CatalogEnemyStatsProvider(_catalog, balance), after.Account);
            SimulationScheduler scheduler = null;
            foreach (var ability in before.Combat.PetBattle.Abilities)
            {
                if (ability.Definition.HandlerId.Value != "frozen_armor" || !ability.Active(before.Combat.Time.Microseconds) ||
                    after.Combat.PetBattle?.Find(ability.InstanceId) != null) continue;
                var actor = after.Combat.Actors.Find(value => value.InstanceId == ability.Target && value.Life == ActorLifeState.Alive);
                if (actor == null || after.Combat.Actors.Exists(value => value.IsHero && value.Life == ActorLifeState.Downed)) continue;
                scheduler ??= SimulationScheduler.Restore(after.Combat.Time, after.Combat.NextScheduleSequence, after.Combat.PendingEvents);
                int priority = checked((int)balance.Require(new ContentId("gameplay.priority.attack"), BalanceValueKind.Integer).Number.ToBoundedDouble());
                RelativeCombatClockAdjustment.RescaleAttack(actor, scheduler, stats.Resolve(actor, before.Combat),
                    stats.Resolve(actor, after.Combat), priority);
            }
            if (scheduler == null) return;
            after.Combat.NextScheduleSequence = scheduler.NextSequence;
            after.Combat.PendingEvents.Clear();
            after.Combat.PendingEvents.AddRange(scheduler.CapturePending());
        }
    }
}
