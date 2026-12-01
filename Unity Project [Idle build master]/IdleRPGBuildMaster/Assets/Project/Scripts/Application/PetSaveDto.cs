using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Domain;

namespace IBM.Application
{
    public sealed partial class GameSnapshotDto
    {
        public const int PetsSchemaVersion = 13;
        public PetsDto pets;

        [Serializable] public sealed class PetsDto
        {
            public string catalogHash;
            public bool unlocked;
            public bool unseenEggs;
            public string lifetime, nextInstanceId, nextIncubationId, utcFloor, lastViewedInstanceId;
            public int globalLevel;
            public string[] eggs, equipped, milestones;
            public NestDto[] nests;
            public PetDto[] instances;
            public RngDto hatchRandom, dropRandom;

            internal static PetsDto From(PetAccountState state, PetCatalog catalog)
            {
                state.Validate(catalog);
                return new PetsDto
                {
                    catalogHash = catalog.MechanicalHash,
                    unlocked = state.Unlocked,
                    unseenEggs = state.HasUnseenEggs,
                    lifetime = S(state.LifetimeObtained),
                    nextInstanceId = S(state.NextInstanceId),
                    nextIncubationId = S(state.NextIncubationId),
                    lastViewedInstanceId = S(state.LastViewedInstanceId),
                    utcFloor = S(state.UtcFloor),
                    globalLevel = state.GlobalUpgradeLevel,
                    eggs = state.Eggs.Select(value => S(value)).ToArray(),
                    equipped = state.Equipped.Select(value => S(value)).ToArray(),
                    milestones = state.Milestones.OrderBy(id => id).Select(id => id.Value).ToArray(),
                    nests = state.Nests.Select(nest => new NestDto
                    {
                        unlocked = nest.Unlocked, level = nest.UpgradeLevel, id = S(nest.IncubationId),
                        rarity = (int)nest.Egg, started = S(nest.StartedUtcTicks), ads = nest.AdsUsed, skipped = nest.Skipped
                    }).ToArray(),
                    instances = state.Instances.Values.OrderBy(pet => pet.Id).Select(pet => new PetDto
                    {
                        id = S(pet.Id), species = pet.DefinitionId.Value, optional = pet.HasOptionalBonus,
                        traits = pet.Traits.Select(trait => trait.Value).ToArray(), ability = pet.AbilityId.Value
                    }).ToArray(),
                    hatchRandom = WriteRandom(state.HatchRandom),
                    dropRandom = WriteRandom(state.DropRandom)
                };
            }

            internal PetAccountState Restore(PetCatalog catalog)
            {
                // The winter egg rarity update does not change a stored pet, egg, or milestone ID.
                const string previousWinterEggCatalog = "a23ff4bed73864117282c8fe0205061fc78dc42bbe17b1e837ce5d0cdafc8e0c";
                const string updatedWinterEggCatalog = "111d0bffbac5bbbcf5b815162b26ed84d85a92d4c438855c4618b477323bdc2a";
                // Kirin takes the existing Legendary Support slot. Only these issued catalogs contain the renamed species.
                const string kirinCatalog = "f6ca30ef864d5136bedbfed86be037b53b73e6d532ccdfb46c6e53a313c8f6a2";
                bool winterEggUpdate = catalogHash == previousWinterEggCatalog && catalog.MechanicalHash == updatedWinterEggCatalog;
                bool phoenixRename = catalog.MechanicalHash == kirinCatalog &&
                    (catalogHash == previousWinterEggCatalog || catalogHash == updatedWinterEggCatalog);
                if (catalogHash != catalog.MechanicalHash && !winterEggUpdate && !phoenixRename)
                    throw new IncompatibleSaveException("Pet catalog changed; saved bytes retained.");
                if (eggs?.Length != 5 || equipped?.Length != 2 || nests?.Length != 3 || instances == null)
                    throw new IncompatibleSaveException("Missing pets records.");
                var state = new PetAccountState
                {
                    Catalog = catalog,
                    Unlocked = unlocked, HasUnseenEggs = unseenEggs, LifetimeObtained = L(lifetime), GlobalUpgradeLevel = globalLevel,
                    NextInstanceId = U(nextInstanceId), NextIncubationId = U(nextIncubationId), UtcFloor = L(utcFloor),
                    LastViewedInstanceId = string.IsNullOrEmpty(lastViewedInstanceId) ? 0 : U(lastViewedInstanceId),
                    HatchRandom = ReadRandom(hatchRandom), DropRandom = ReadRandom(dropRandom)
                };
                state.RestoreMilestones((milestones ?? Array.Empty<string>()).Select(id => new ContentId(id)));
                for (int i = 0; i < eggs.Length; i++) state.Eggs[i] = L(eggs[i]);
                for (int i = 0; i < equipped.Length; i++) state.Equipped[i] = U(equipped[i]);
                for (int i = 0; i < nests.Length; i++)
                {
                    var nest = nests[i] ?? throw new IncompatibleSaveException("Missing pet nest record.");
                    state.Nests[i] = new PetNest
                    {
                        Unlocked = nest.unlocked, UpgradeLevel = nest.level, IncubationId = U(nest.id),
                        Egg = (PetRarity)nest.rarity, StartedUtcTicks = L(nest.started), AdsUsed = nest.ads, Skipped = nest.skipped
                    };
                }
                var restored = new Dictionary<ulong, PetInstance>();
                foreach (var row in instances)
                {
                    if (row?.traits == null) throw new IncompatibleSaveException("Missing pet instance rolls.");
                    ulong id = U(row.id);
                    string species = phoenixRename && row.species == "pet_eternal_phoenix" ? "pet_celestial_kirin" : row.species;
                    if (!restored.TryAdd(id, new PetInstance(id, new ContentId(species), row.optional,
                        row.traits.Select(trait => new ContentId(trait)).ToArray(), Optional(row.ability))))
                        throw new IncompatibleSaveException("Duplicate pet instance ID.");
                }
                state.SetInstances(restored);
                state.Validate(catalog);
                return state;
            }

            private static RngDto WriteRandom(RngStreamState random) => random == null ? null :
                new RngDto { state = S(random.State), increment = S(random.Increment) };
            private static RngStreamState ReadRandom(RngDto random) => random == null ||
                string.IsNullOrEmpty(random.state) && string.IsNullOrEmpty(random.increment) ? null : Parse(random);
        }

        public string[] petCreditedEnemies;
        public AbilityBattleDto petBattle;

        [Serializable] public sealed class AbilityBattleDto
        {
            public AbilityDto[] abilities;
            public string runKills, victoryAt;
            public RngDto random;
            public KillExperienceDto[] killExperience;

            internal static AbilityBattleDto From(PetBattleState state) => state == null ? null : new AbilityBattleDto
            {
                runKills = S(state.KillCount),
                victoryAt = S(state.VictoryAt),
                random = state.Random == null ? null : new RngDto { state = S(state.Random.State), increment = S(state.Random.Increment) },
                abilities = state.Abilities.Select(ability => new AbilityDto
                {
                    id = S(ability.InstanceId), ready = S(ability.ReadyAt), until = S(ability.Until), target = S(ability.Target),
                    stacks = ability.Stacks, used = ability.Used, reserve = N(ability.Reserve), barrier = N(ability.Barrier)
                }).ToArray(),
                killExperience = state.KillExperience?.OrderBy(kill => kill.Key).Select(kill =>
                    new KillExperienceDto { id = S(kill.Key), factor = N(kill.Value) }).ToArray()
            };

            internal PetBattleState Restore(PetAccountState account, CombatState combat)
            {
                if (string.IsNullOrEmpty(runKills)) return null;
                if (account.Catalog == null || abilities == null || abilities.Length > 2)
                    throw new IncompatibleSaveException("Pet ability state is invalid.");
                var state = new PetBattleState { KillCount = L(runKills), VictoryAt = string.IsNullOrEmpty(victoryAt) ? -1 : L(victoryAt),
                    Random = random == null || string.IsNullOrEmpty(random.increment) ? null : Parse(random) };
                if (state.KillCount < 0 || state.VictoryAt < -1 || state.VictoryAt > combat.Time.Microseconds ||
                    state.Random != null && (state.Random.Increment & 1) == 0)
                    throw new IncompatibleSaveException("Pet run counters are invalid.");
                foreach (var row in abilities)
                {
                    ulong id = U(row.id);
                    if (!account.Equipped.Contains(id) || state.Find(id) != null ||
                        !account.Instances.TryGetValue(id, out var pet) ||
                        !account.Catalog.Abilities.TryGetValue(pet.AbilityId, out var definition))
                        throw new IncompatibleSaveException("Pet ability owner is unavailable.");
                    var ability = new PetAbilityState { InstanceId = id, Definition = definition, ReadyAt = L(row.ready),
                        Until = L(row.until), Target = U(row.target), Stacks = row.stacks, Used = row.used,
                        Reserve = V(row.reserve), Barrier = V(row.barrier) };
                    if (ability.ReadyAt < 0 || ability.Until < 0 || ability.Stacks < 0 || ability.Stacks > 10 ||
                        ability.Reserve.CompareTo(GameNumber.Zero) < 0 || ability.Barrier.CompareTo(GameNumber.Zero) < 0 ||
                        ability.Target != 0 && !combat.Actors.Exists(actor => !actor.IsHero && actor.InstanceId == ability.Target))
                        throw new IncompatibleSaveException("Pet ability timers or effects are invalid.");
                    state.Abilities.Add(ability);
                }
                if (killExperience != null && killExperience.Length > 0)
                    state.KillExperience = killExperience.ToDictionary(kill => U(kill.id), kill => V(kill.factor));
                return state;
            }
        }

        [Serializable] public sealed class AbilityDto
        {
            public string id, ready, until, target;
            public int stacks;
            public bool used;
            public NumberDto reserve, barrier;
        }

        [Serializable] public sealed class KillExperienceDto
        {
            public string id;
            public NumberDto factor;
        }

        [Serializable] public sealed class NestDto
        {
            public bool unlocked, skipped;
            public int level, rarity, ads;
            public string id, started;
        }

        [Serializable] public sealed class PetDto
        {
            public bool optional;
            public string id, species, ability;
            public string[] traits;
        }
    }
}
