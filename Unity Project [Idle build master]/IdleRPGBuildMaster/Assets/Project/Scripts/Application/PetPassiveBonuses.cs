using System;
using IBM.Domain;

namespace IBM.Application
{
    internal sealed class PetPassiveBonuses
    {
        private readonly long[] nursery = new long[(int)PetStat.PowerStrength + 1];
        private readonly long[] pets = new long[(int)PetStat.PowerStrength + 1];

        private GameNumber damageMultiplier = GameNumber.One;
        internal PetPassiveBonuses(PetCatalog catalog, PetAccountState state, PetBattleState battle = null, long now = 0)
        {
            foreach (var level in catalog.Nursery)
            {
                if (!state.Mode.Allows(PetModeFeatures.Nursery)) break;
                if (state.LifetimeObtained < level.Lifetime) break;
                nursery[(int)level.Bonus.Stat] += level.Bonus.BasisPoints * 10_000L;
            }

            for (int slot = 0; slot < state.Equipped.Length; slot++)
            {
                if (!state.Instances.TryGetValue(state.EquippedAt(slot), out var instance)) continue;
                int link = 10_000;
                if (battle != null)
                    foreach (var ability in battle.Abilities)
                        if (ability.InstanceId != instance.Id && ability.Active(now) && ability.Definition.HandlerId.Value == "spirit_link")
                            link += (int)Math.Round(PetBattleState.Scaled(state, ability, "otherPetBonusBp").ToBoundedDouble() * 10_000);
                var pet = catalog.Pets[instance.DefinitionId];
                if (state.Mode.Allows(PetModeFeatures.BaseBonuses))
                {
                    foreach (var bonus in pet.Bonuses) Add(bonus, PetStat.BaseAmplification, link);
                    if (instance.HasOptionalBonus) Add(pet.OptionalBonus.Value, PetStat.BaseAmplification, link);
                }
                if (!state.Mode.Allows(PetModeFeatures.Traits)) continue;
                foreach (var id in instance.Traits)
                {
                    var trait = catalog.Traits[id];
                    foreach (var bonus in pet.Rarity == PetRarity.Epic ? trait.Epic : trait.Legendary)
                        Add(bonus, PetStat.TraitAmplification, link);
                }
            }
        }

        private void Add(PetBonus bonus, PetStat amplifier, int link)
        {
            long scaled = bonus.BasisPoints * (10_000 + nursery[(int)amplifier] / 10_000) * link / 10_000;
            if (bonus.Stat == PetStat.DamageReduction)
                damageMultiplier = damageMultiplier.Multiply(GameNumber.One.Subtract(GameNumber.Create(scaled, -8)));
            else pets[(int)bonus.Stat] += scaled;
        }

        internal GameNumber Nursery(PetStat stat) => GameNumber.Create(nursery[(int)stat], -8);
        internal GameNumber Active(PetStat stat) => stat == PetStat.DamageReduction
            ? GameNumber.One.Subtract(damageMultiplier) : GameNumber.Create(pets[(int)stat], -8);
        internal GameNumber Factor(PetStat stat) => GameNumber.One.Add(Nursery(stat)).Multiply(GameNumber.One.Add(Active(stat)));
    }

    public sealed partial class GameSession
    {
        internal static GameNumber PetDamageMultiplier(GameNumber reduction) =>
            GameNumber.One.Subtract(GameNumber.Min(GameNumber.Create(95, -2), reduction));
    }
}
