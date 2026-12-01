using System;

namespace IBM.Domain
{
    [Flags]
    public enum PetModeFeatures
    {
        None = 0,
        BaseBonuses = 1,
        Traits = 2,
        Nursery = 4,
        Abilities = 8,
        StandardEggDrops = 16,
        All = BaseBonuses | Traits | Nursery | Abilities | StandardEggDrops
    }

    public sealed class PetModeRules
    {
        public static PetModeRules Default { get; } = new PetModeRules(PetModeFeatures.All);
        public PetModeFeatures Enabled { get; }
        public PetEggDropTable DropOverride { get; }

        public PetModeRules(PetModeFeatures enabled, PetEggDropTable dropOverride = null)
        {
            if ((enabled & ~PetModeFeatures.All) != 0) throw new ArgumentOutOfRangeException(nameof(enabled));
            Enabled = enabled;
            DropOverride = dropOverride;
        }

        public bool Allows(PetModeFeatures feature) => (Enabled & feature) == feature;
        public PetEggDropTable DropTable(PetCatalog catalog) => DropOverride ?? catalog.EggDrop;
    }
}
