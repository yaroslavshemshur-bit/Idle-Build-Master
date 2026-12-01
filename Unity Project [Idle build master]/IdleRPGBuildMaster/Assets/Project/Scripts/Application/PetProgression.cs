using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using IBM.Domain;

namespace IBM.Application
{
    public sealed class PetInstance
    {
        public ulong Id { get; }
        public ContentId DefinitionId { get; }
        public bool HasOptionalBonus { get; }
        public IReadOnlyList<ContentId> Traits { get; }
        public ContentId AbilityId { get; }

        internal PetInstance(ulong id, ContentId definitionId, bool optional, ContentId[] traits, ContentId abilityId)
        {
            (Id, DefinitionId, HasOptionalBonus, AbilityId) = (id, definitionId, optional, abilityId);
            Traits = Array.AsReadOnly((ContentId[])traits.Clone());
        }
    }

    public struct PetNest
    {
        public bool Unlocked { get; internal set; }
        public int UpgradeLevel { get; internal set; }
        public ulong IncubationId { get; internal set; }
        public PetRarity Egg { get; internal set; }
        public long StartedUtcTicks { get; internal set; }
        public int AdsUsed { get; internal set; }
        public bool Skipped { get; internal set; }
        public bool Occupied => IncubationId != 0;
    }

    public sealed class PetAccountState
    {
        private IReadOnlyDictionary<ulong, PetInstance> instances =
            new ReadOnlyDictionary<ulong, PetInstance>(new Dictionary<ulong, PetInstance>());
        internal long[] Eggs { get; private set; } = new long[5];
        internal PetNest[] Nests { get; private set; } = new PetNest[3];
        internal ulong[] Equipped { get; private set; } = new ulong[2];
        internal ulong NextInstanceId = 1, NextIncubationId = 1;
        internal ulong LastViewedInstanceId;
        internal RngStreamState HatchRandom;
        internal RngStreamState DropRandom;
        internal IReadOnlyCollection<ContentId> Milestones { get; private set; } = Array.Empty<ContentId>();
        internal long UtcFloor;
        internal PetCatalog Catalog { get; set; }
        internal PetModeRules Mode { get; private set; } = PetModeRules.Default;
        private PetPassiveBonuses passiveBonuses;
        internal PetPassiveBonuses PassiveBonuses => Catalog == null || LifetimeObtained == 0 ? null :
            passiveBonuses ??= new PetPassiveBonuses(Catalog, this);
        internal void InvalidateBonuses() => passiveBonuses = null;
        internal void ApplyMode(PetModeRules mode)
        {
            if (ReferenceEquals(Mode, mode)) return;
            Mode = mode;
            InvalidateBonuses();
        }

        public IReadOnlyDictionary<ulong, PetInstance> Instances => instances;
        public bool Unlocked { get; internal set; }
        public long LifetimeObtained { get; internal set; }
        public int GlobalUpgradeLevel { get; internal set; }
        public PetNest Nest(int index) => Nests[index];
        public ulong EquippedAt(int index) => Equipped[index];
        public long EggCount(PetRarity rarity) => Eggs[EggIndex(rarity)];
        public bool HasUnseenEggs { get; internal set; }
        public decimal TotalEggCount => Eggs.Sum(count => (decimal)count);
        public bool HasUnseenPet => Instances.Keys.Any(id => id > LastViewedInstanceId);
        internal static bool IsEgg(PetRarity rarity) => rarity >= PetRarity.Common && rarity <= PetRarity.Legendary;
        internal static int EggIndex(PetRarity rarity) => IsEgg(rarity) ? (int)rarity - 1 :
            throw new ArgumentOutOfRangeException(nameof(rarity));

        internal PetAccountState Copy()
        {
            var copy = (PetAccountState)MemberwiseClone();
            copy.Eggs = (long[])Eggs.Clone();
            copy.Nests = (PetNest[])Nests.Clone();
            copy.Equipped = (ulong[])Equipped.Clone();
            copy.HatchRandom = HatchRandom?.Copy();
            copy.DropRandom = DropRandom?.Copy();
            return copy;
        }

        internal bool GrantEgg(PetRarity rarity)
        {
            int index = EggIndex(rarity);
            if (Eggs[index] == long.MaxValue) return false;
            Eggs[index]++;
            HasUnseenEggs = true;
            Unlocked = true;
            Nests[0].Unlocked = true;
            return true;
        }

        internal void AddInstance(PetInstance instance)
        {
            var next = new Dictionary<ulong, PetInstance>(instances) { { instance.Id, instance } };
            SetInstances(next);
            InvalidateBonuses();
        }

        internal void RestoreMilestones(IEnumerable<ContentId> ids) => Milestones = Array.AsReadOnly(ids.ToArray());

        internal void GrantMilestone(PetEggMilestone milestone)
        {
            if (!Milestones.Contains(milestone.Id) && GrantEgg(milestone.Rarity))
                RestoreMilestones(Milestones.Append(milestone.Id));
        }

        internal void RemoveInstances(IReadOnlyList<ulong> ids)
        {
            var next = new Dictionary<ulong, PetInstance>(instances);
            foreach (ulong id in ids) next.Remove(id);
            SetInstances(next);
        }

        internal void SetInstances(Dictionary<ulong, PetInstance> restored) =>
            instances = new ReadOnlyDictionary<ulong, PetInstance>(restored);

        internal long RemainingTicks(PetCatalog catalog, PetNest nest, long utcTicks)
        {
            if (!nest.Occupied || nest.Skipped) return 0;
            long elapsed = Math.Max(0, Math.Max(utcTicks, UtcFloor) - nest.StartedUtcTicks);
            return Math.Max(0, IncubationTicks(catalog, nest.UpgradeLevel, nest.Egg) - elapsed -
                nest.AdsUsed * (long)catalog.Incubation.AdSeconds * TimeSpan.TicksPerSecond);
        }

        internal long IncubationTicks(PetCatalog catalog, int localLevel, PetRarity egg)
        {
            var tuning = catalog.Incubation;
            int reduction = GlobalUpgradeLevel * tuning.GlobalReductionBp + localLevel * tuning.LocalReductionBp;
            return tuning.BaseSeconds[EggIndex(egg)] * (TimeSpan.TicksPerSecond / 10_000) * (10_000 - reduction);
        }

        internal static long SkipPrice(PetIncubationTuning tuning, long remainingTicks)
        {
            long unit = tuning.SkipSecondsPerCrystal * TimeSpan.TicksPerSecond;
            return (remainingTicks + unit - 1) / unit;
        }

        internal void Validate(PetCatalog catalog)
        {
            if (LifetimeObtained < Instances.Count || NextInstanceId != (ulong)LifetimeObtained + 1 ||
                NextIncubationId == 0 || LastViewedInstanceId >= NextInstanceId || UtcFloor < 0 || UtcFloor > DateTime.MaxValue.Ticks ||
                GlobalUpgradeLevel < 0 || GlobalUpgradeLevel > catalog.Incubation.GlobalPrices.Count ||
                Eggs.Any(count => count < 0) || Unlocked != Nests[0].Unlocked ||
                !Unlocked && (Eggs.Any(count => count != 0) || LifetimeObtained != 0 || GlobalUpgradeLevel != 0) ||
                HatchRandom != null && (LifetimeObtained == 0 || (HatchRandom.Increment & 1) == 0) ||
                DropRandom != null && (DropRandom.Increment & 1) == 0 ||
                Milestones.Distinct().Count() != Milestones.Count ||
                Milestones.Any(id => !catalog.Milestones.Any(row => row.Id == id && row.Mode != "event.winter")))
                throw new IncompatibleSaveException("Invalid pets account state.");

            var occupied = new HashSet<ulong>();
            foreach (var nest in Nests)
                if (nest.UpgradeLevel < 0 || nest.UpgradeLevel > catalog.Incubation.LocalPrices.Count ||
                    !nest.Unlocked && (nest.UpgradeLevel != 0 || nest.Occupied) ||
                    nest.Occupied && (!occupied.Add(nest.IncubationId) || nest.IncubationId >= NextIncubationId ||
                        !IsEgg(nest.Egg) || nest.StartedUtcTicks <= 0 || nest.StartedUtcTicks > UtcFloor ||
                        nest.AdsUsed < 0 || nest.AdsUsed > catalog.Incubation.MaxAds) ||
                    !nest.Occupied && (nest.Egg != default || nest.StartedUtcTicks != 0 || nest.AdsUsed != 0 || nest.Skipped))
                    throw new IncompatibleSaveException("Invalid pet nest state.");

            if (Equipped[1] != 0 && (LifetimeObtained < catalog.SecondPetLifetime || Equipped[0] == Equipped[1]) ||
                Equipped.Any(id => id != 0 && !Instances.ContainsKey(id)))
                throw new IncompatibleSaveException("Invalid equipped pets.");

            foreach (var instance in Instances.Values)
                ValidateInstance(catalog, instance);
            var ownedUnique = new HashSet<ContentId>();
            foreach (var instance in Instances.Values)
                if (catalog.Pets[instance.DefinitionId].Rarity == PetRarity.Unique && !ownedUnique.Add(instance.DefinitionId))
                    throw new IncompatibleSaveException("Duplicate unique pet.");
        }

        internal bool GrantUnique(ContentId definitionId, AccountRewards wallet, out bool compensated)
        {
            compensated = false;
            if (Catalog == null || !Catalog.Pets.TryGetValue(definitionId, out var definition) || definition.Rarity != PetRarity.Unique)
                return false;
            if (Instances.Values.Any(pet => pet.DefinitionId == definitionId))
            {
                if (wallet.Balance > long.MaxValue - Catalog.DuplicateUniqueCrystals) return false;
                wallet.Balance = AccountRewards.Credit(wallet.Balance, Catalog.DuplicateUniqueCrystals);
                compensated = true;
                return true;
            }
            if (LifetimeObtained == long.MaxValue) return false;
            AddInstance(new PetInstance(NextInstanceId++, definitionId, false, definition.FixedTraits.ToArray(), definition.AbilityId));
            LifetimeObtained++;
            Unlocked = Nests[0].Unlocked = true;
            return true;
        }

        private void ValidateInstance(PetCatalog catalog, PetInstance instance)
        {
            if (instance.Id == 0 || instance.Id >= NextInstanceId ||
                !catalog.Pets.TryGetValue(instance.DefinitionId, out var pet) ||
                instance.HasOptionalBonus && !pet.OptionalBonus.HasValue)
                throw new IncompatibleSaveException("Invalid stored pet instance.");
            if (pet.Rarity == PetRarity.Unique)
            {
                if (!instance.Traits.SequenceEqual(pet.FixedTraits) || instance.AbilityId != pet.AbilityId)
                    throw new IncompatibleSaveException("Invalid fixed unique pet rolls.");
                return;
            }
            int traitCount = pet.Rarity == PetRarity.Legendary ? 2 : pet.Rarity == PetRarity.Epic ? 1 : 0;
            if (instance.Traits.Count != traitCount || instance.Traits.Any(id => !catalog.Traits.TryGetValue(id, out var trait) ||
                    trait.Specialization != pet.Specialization || pet.Rarity == PetRarity.Epic && trait.Epic.Count == 0) ||
                (pet.Rarity == PetRarity.Legendary
                    ? !catalog.Abilities.TryGetValue(instance.AbilityId, out var ability) ||
                      ability.Rarity != PetRarity.Legendary || ability.Specialization != pet.Specialization
                    : instance.AbilityId != pet.AbilityId))
                throw new IncompatibleSaveException("Invalid stored pet rolls.");
        }
    }

    public enum PetAction { BuyEgg = 1, Equip, Unequip, Exchange, StartIncubation, Claim, Skip, UpgradeNest, UpgradeGlobal, AcknowledgeCollection, AcknowledgeEggs }

    public readonly struct PetNotifications
    {
        public bool NewPet { get; }
        public bool ReadyIncubation { get; }
        public bool FreeNestWithEggs { get; }
        public PetNotifications(bool newPet, bool ready, bool freeNestWithEggs) =>
            (NewPet, ReadyIncubation, FreeNestWithEggs) = (newPet, ready, freeNestWithEggs);
    }

    public sealed class PetCommand : GameCommand
    {
        public PetAction Action { get; }
        public PetRarity Egg { get; }
        public int Slot { get; }
        public ulong TargetId { get; }
        public IReadOnlyList<ulong> SelectedPets { get; }

        public PetCommand(string operationId, long expectedRevision, PetAction action, PetRarity egg = default,
            int slot = 0, ulong targetId = 0, IEnumerable<ulong> selectedPets = null) : base(operationId, expectedRevision)
        {
            (Action, Egg, Slot, TargetId) = (action, egg, slot, targetId);
            SelectedPets = Array.AsReadOnly(selectedPets?.ToArray() ?? Array.Empty<ulong>());
        }
    }

    public sealed partial class GameSession
    {
        public const string PetIncubationAdPlacement = "pets.incubation";
        private readonly PetCatalog _petCatalog;
        private readonly Func<DateTime> _petUtcNow;

        public PetAccountState ReadPets() => _state.Account.Pets.Copy();

        public PetNotifications ReadPetNotifications()
        {
            var pets = _state.Account.Pets;
            if (_petCatalog == null || !pets.Unlocked) return default;
            long now = PetUtcTicks();
            return new PetNotifications(pets.HasUnseenPet,
                pets.Nests.Any(nest => nest.Occupied && pets.RemainingTicks(_petCatalog, nest, now) == 0),
                pets.Eggs.Any(count => count > 0) && pets.Nests.Any(nest => nest.Unlocked && !nest.Occupied));
        }

        public TimeSpan PetIncubationRemaining(int nest)
        {
            if (_petCatalog == null) return TimeSpan.Zero;
            var pets = _state.Account.Pets;
            return TimeSpan.FromTicks(pets.RemainingTicks(_petCatalog, pets.Nest(nest), PetUtcTicks()));
        }

        private long PetUtcTicks() => _petUtcNow().ToUniversalTime().Ticks;

        private void ObservePetUtc(GameState draft, DateTime utc)
        {
            if (_petCatalog != null)
                draft.Account.Pets.UtcFloor = Math.Max(draft.Account.Pets.UtcFloor, utc.Ticks);
        }

        private void UnlockPetNestForBoss(GameState draft, StageDefinition stage)
        {
            if (_petCatalog == null) return;
            for (int i = 0; i < _petCatalog.NestBosses.Count; i++)
            {
                string chapter = _petCatalog.NestBosses[i].ToString("00", CultureInfo.InvariantCulture);
                if (stage.LocationId.Value == "location-" + chapter)
                    draft.Account.Pets.Nests[i + 1].Unlocked = true;
            }
        }

        private string ApplyPet(GameState draft, PetCommand command)
        {
            if (_petCatalog == null) return "PetCatalogUnavailable";
            if (draft.Offline.Suspended || draft.Combat.IsResolving) return "PetCommandUnavailable";
            var pets = draft.Account.Pets;
            if (command.Action == PetAction.BuyEgg)
            {
                var product = _petCatalog.Store.FirstOrDefault(row => row.Rarity == command.Egg);
                if (product.Price == 0) return "EggUnavailable";
                if (draft.Account.Rewards.Balance < product.Price) return "InsufficientCrystals";
                if (!pets.GrantEgg(product.Rarity)) return "EggCountLimit";
                SpendPetCrystals(draft.Account.Rewards, product.Price);
                return null;
            }
            if (!pets.Unlocked) return "PetsLocked";
            switch (command.Action)
            {
                case PetAction.Equip:
                case PetAction.Unequip:
                    var result = ChangePetEquipment(pets, command);
                    if (result == null)
                    {
                        PetBattleState.Sync(draft.Combat, pets);
                        ReconcileSkinBuild(_state, draft);
                        RestorePetSlowClocks(_state, draft);
                    }
                    return result;
                case PetAction.Exchange:
                    return ExchangePets(pets, command.SelectedPets);
                case PetAction.UpgradeGlobal:
                    return UpgradePetIncubation(draft);
                case PetAction.AcknowledgeEggs:
                    pets.HasUnseenEggs = false;
                    return null;
                case PetAction.AcknowledgeCollection:
                    pets.LastViewedInstanceId = pets.NextInstanceId - 1;
                    return null;
            }
            if (command.Slot < 0 || command.Slot >= pets.Nests.Length) return "InvalidPetNest";
            var nest = pets.Nests[command.Slot];
            if (!nest.Unlocked) return "PetNestLocked";
            long now = Math.Max(pets.UtcFloor, PetUtcTicks());
            if (now <= 0) return "InvalidIncubationTime";
            string rejection = ApplyPetNest(draft, command, ref nest, now);
            if (rejection != null) return rejection;
            pets.Nests[command.Slot] = nest;
            pets.UtcFloor = now;
            if (command.Action == PetAction.Claim) ReconcileSkinBuild(_state, draft);
            return null;
        }

        private string ApplyPetNest(GameState draft, PetCommand command, ref PetNest nest, long now)
        {
            var pets = draft.Account.Pets;
            var tuning = _petCatalog.Incubation;
            switch (command.Action)
            {
                case PetAction.StartIncubation:
                    if (nest.Occupied) return "PetNestOccupied";
                    if (!PetAccountState.IsEgg(command.Egg) || pets.EggCount(command.Egg) == 0) return "EggUnavailable";
                    if (pets.NextIncubationId == ulong.MaxValue) return "IncubationIdLimit";
                    pets.Eggs[PetAccountState.EggIndex(command.Egg)]--;
                    nest.IncubationId = pets.NextIncubationId++;
                    nest.Egg = command.Egg;
                    nest.StartedUtcTicks = now;
                    return null;
                case PetAction.UpgradeNest:
                    if (nest.UpgradeLevel >= tuning.LocalPrices.Count) return "IncubationUpgradeMax";
                    int upgradePrice = tuning.LocalPrices[nest.UpgradeLevel];
                    if (draft.Account.Rewards.Balance < upgradePrice) return "InsufficientCrystals";
                    SpendPetCrystals(draft.Account.Rewards, upgradePrice);
                    nest.UpgradeLevel++;
                    return null;
                case PetAction.Claim:
                case PetAction.Skip:
                    if (!nest.Occupied || command.TargetId != nest.IncubationId) return "IncubationChanged";
                    long left = pets.RemainingTicks(_petCatalog, nest, now);
                    if (command.Action == PetAction.Skip)
                    {
                        if (left == 0) return "IncubationAlreadyReady";
                        long price = PetAccountState.SkipPrice(tuning, left);
                        if (draft.Account.Rewards.Balance < price) return "InsufficientCrystals";
                        SpendPetCrystals(draft.Account.Rewards, price);
                        nest.Skipped = true;
                        return null;
                    }
                    if (left != 0) return "IncubationNotReady";
                    if (pets.LifetimeObtained == long.MaxValue) return "PetCountLimit";
                    HatchPet(draft, nest.Egg);
                    nest = new PetNest { Unlocked = true, UpgradeLevel = nest.UpgradeLevel };
                    return null;
                default:
                    return "InvalidPetAction";
            }
        }

        private string ChangePetEquipment(PetAccountState pets, PetCommand command)
        {
            int slot = command.Slot;
            if (slot < 0 || slot >= pets.Equipped.Length) return "InvalidPetSlot";
            if (slot == 1 && pets.LifetimeObtained < _petCatalog.SecondPetLifetime) return "PetSlotLocked";
            if (command.Action == PetAction.Unequip)
            {
                if (pets.Equipped[slot] == 0 || pets.Equipped[slot] != command.TargetId) return "PetSlotChanged";
                pets.Equipped[slot] = 0;
                pets.InvalidateBonuses();
                return null;
            }
            if (!pets.Instances.ContainsKey(command.TargetId)) return "PetNotOwned";
            if (pets.Equipped[1 - slot] == command.TargetId) return "PetAlreadyEquipped";
            pets.Equipped[slot] = command.TargetId;
            pets.InvalidateBonuses();
            return null;
        }

        private string ExchangePets(PetAccountState pets, IReadOnlyList<ulong> ids)
        {
            if (ids.Count != _petCatalog.ExchangeCount || ids.Distinct().Count() != ids.Count) return "InvalidPetExchange";
            if (!pets.Instances.TryGetValue(ids[0], out var first)) return "PetNotOwned";
            var rarity = _petCatalog.Pets[first.DefinitionId].Rarity;
            if (!PetAccountState.IsEgg(rarity) || ids.Any(id => pets.Equipped.Contains(id) ||
                !pets.Instances.TryGetValue(id, out var pet) || _petCatalog.Pets[pet.DefinitionId].Rarity != rarity))
                return "InvalidPetExchange";
            if (!pets.GrantEgg(rarity == PetRarity.Legendary ? rarity : rarity + 1)) return "EggCountLimit";
            pets.RemoveInstances(ids);
            return null;
        }

        private string UpgradePetIncubation(GameState draft)
        {
            var pets = draft.Account.Pets;
            var prices = _petCatalog.Incubation.GlobalPrices;
            if (pets.GlobalUpgradeLevel >= prices.Count) return "IncubationUpgradeMax";
            var price = GameNumber.FromInt64(prices[pets.GlobalUpgradeLevel]);
            if (draft.Account.ResetPoints.CompareTo(price) < 0) return "InsufficientRP";
            draft.Account.ResetPoints = draft.Account.ResetPoints.Subtract(price);
            pets.GlobalUpgradeLevel++;
            pets.UtcFloor = Math.Max(pets.UtcFloor, PetUtcTicks());
            return null;
        }

        private void HatchPet(GameState draft, PetRarity rarity)
        {
            var pets = draft.Account.Pets;
            var state = pets.HatchRandom;
            var random = state == null
                ? new Pcg32(RandomSeeds.Derive(draft.Random.RootSeed, "pets.hatch"),
                    RandomSeeds.Derive(draft.Random.RootSeed, "pets.hatch.sequence"))
                : Pcg32.Restore(state.State, state.Increment);
            var species = _petCatalog.Pets.Values.Where(pet => pet.Rarity == rarity).OrderBy(pet => pet.Id).ToArray();
            var pet = species[(int)random.NextBounded((uint)species.Length)];
            bool optional = pet.OptionalBonus.HasValue && random.NextBounded(10_000) < _petCatalog.Incubation.OptionalStatChanceBp;
            bool legendary = rarity == PetRarity.Legendary;
            var traits = new ContentId[legendary ? 2 : rarity == PetRarity.Epic ? 1 : 0];
            if (traits.Length > 0)
            {
                var pool = _petCatalog.Traits.Values.Where(trait => trait.Specialization == pet.Specialization &&
                    (legendary || trait.Epic.Count > 0)).OrderBy(trait => trait.Id).ToArray();
                for (int i = 0; i < traits.Length; i++)
                    traits[i] = pool[(int)random.NextBounded((uint)pool.Length)].Id;
            }
            var ability = pet.AbilityId;
            if (legendary)
            {
                var pool = _petCatalog.Abilities.Values.Where(row => row.Rarity == rarity && row.Specialization == pet.Specialization)
                    .OrderBy(row => row.Id).ToArray();
                ability = pool[(int)random.NextBounded((uint)pool.Length)].Id;
            }
            pets.AddInstance(new PetInstance(pets.NextInstanceId++, pet.Id, optional, traits, ability));
            pets.LifetimeObtained++;
            pets.HatchRandom = new RngStreamState { State = random.State, Increment = random.Increment };
        }

        private static void SpendPetCrystals(AccountRewards rewards, long price)
        {
            rewards.Balance = AccountRewards.Debit(rewards.Balance, price);
            rewards.CrystalsSpent = price > long.MaxValue - rewards.CrystalsSpent ? long.MaxValue : rewards.CrystalsSpent + price;
        }

        private int PetAdNest(GameState draft, string target, long now)
        {
            if (_petCatalog == null || now <= 0 || now > DateTime.MaxValue.Ticks ||
                !ulong.TryParse(target, NumberStyles.None, CultureInfo.InvariantCulture, out ulong id) || id == 0)
                return -1;
            var pets = draft.Account.Pets;
            int index = Array.FindIndex(pets.Nests, nest => nest.IncubationId == id);
            if (index < 0 || pets.Nests[index].AdsUsed >= _petCatalog.Incubation.MaxAds ||
                pets.RemainingTicks(_petCatalog, pets.Nests[index], now) == 0)
                return -1;
            return index;
        }

        private void GrantPetIncubationAdvertisement(GameState draft, string target, long now)
        {
            int index = PetAdNest(draft, target, now);
            if (index < 0) return;
            var pets = draft.Account.Pets;
            pets.UtcFloor = Math.Max(pets.UtcFloor, now);
            pets.Nests[index].AdsUsed++;
        }
    }
}
