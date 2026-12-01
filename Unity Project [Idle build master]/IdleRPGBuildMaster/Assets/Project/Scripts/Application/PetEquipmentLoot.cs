using System;
using IBM.Domain;

namespace IBM.Application
{
    internal enum PetEquipmentOrigin { Standard, Guaranteed, Ability }

    // Created only by the committed online clear. Offline processing and previews
    // use the same base generator without an ability context.
    internal sealed class PetEquipmentLoot
    {
        private readonly PetAccountState account;
        private readonly PetBattleState battle;
        internal long Time { get; }
        private readonly ulong seed;
        private Pcg32 random;

        internal PetEquipmentLoot(GameState draft)
        {
            account = draft.Account.Pets;
            battle = draft.Combat.PetBattle;
            Time = battle.VictoryAt >= 0 ? battle.VictoryAt : draft.Combat.Time.Microseconds;
            seed = draft.Random.RootSeed;
        }

        internal ItemRarity Upgrade(ItemRarity rarity, PetEquipmentOrigin origin)
        {
            if (origin != PetEquipmentOrigin.Standard || rarity >= ItemRarity.Godlike) return rarity;
            foreach (var ability in battle.Abilities)
            {
                if (rarity >= ItemRarity.Godlike) break;
                if (ability.Definition.HandlerId.Value != "master_craftsman" || !ability.Active(Time)) continue;
                if (PetBattleState.Roll(account, ability, Random))
                    rarity = (ItemRarity)Math.Min((int)ItemRarity.Godlike, (int)rarity + ability.Param("raritySteps"));
            }
            return rarity;
        }

        internal int ExtraItems(PetEquipmentOrigin origin)
        {
            if (origin != PetEquipmentOrigin.Standard) return 0;
            int total = 0;
            foreach (var ability in battle.Abilities)
                if (ability.Definition.HandlerId.Value == "treasure_hunter" && ability.Active(Time) &&
                    PetBattleState.Roll(account, ability, Random))
                    total += ability.Param("extraItems");
            return total;
        }

        internal IRandomStream Random => random ??= battle.Random == null ?
            new Pcg32(RandomSeeds.Derive(seed, "pets.equipment"), RandomSeeds.Derive(seed, "pets.equipment.sequence")) :
            Pcg32.Restore(battle.Random.State, battle.Random.Increment);

        internal void Commit()
        {
            if (random != null) battle.Random = new RngStreamState { State = random.State, Increment = random.Increment };
        }
    }
}
