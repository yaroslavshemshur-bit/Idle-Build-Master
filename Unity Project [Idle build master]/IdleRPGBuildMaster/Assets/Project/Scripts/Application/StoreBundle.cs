using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using IBM.Domain;

namespace IBM.Application
{
    public sealed class StoreCrystalPack
    {
        public static IReadOnlyList<StoreCrystalPack> All { get; } = Array.AsReadOnly(new[]
        {
            new StoreCrystalPack("crystals_500", 500),
            new StoreCrystalPack("crystals_1100", 1100),
            new StoreCrystalPack("crystals_2250", 2250),
            new StoreCrystalPack("crystals_6500", 6500),
            new StoreCrystalPack("crystals_15000", 15000)
        });

        public string ProductId { get; }
        public long Crystals { get; }

        private StoreCrystalPack(string productId, long crystals)
        {
            ProductId = productId;
            Crystals = crystals;
        }

        public static StoreCrystalPack Find(string productId)
        {
            foreach (var pack in All)
                if (pack.ProductId == productId) return pack;
            return null;
        }
    }

    public sealed class StoreBundle
    {
        public static IReadOnlyList<StoreBundle> All { get; } = Array.AsReadOnly(new[]
        {
            new StoreBundle("bundle_wayfarer", 500, GameNumber.Create(15, -1)),
            new StoreBundle("bundle_hero", 1000, GameNumber.FromInt64(2)),
            new StoreBundle("bundle_legend", 2000, GameNumber.FromInt64(3))
        });

        public string ProductId { get; }
        public long Crystals { get; }
        public GameNumber Multiplier { get; }

        private StoreBundle(string productId, long crystals, GameNumber multiplier)
        {
            ProductId = productId;
            Crystals = crystals;
            Multiplier = multiplier;
        }

        public static StoreBundle Find(string productId)
        {
            foreach (var bundle in All)
                if (bundle.ProductId == productId) return bundle;
            return null;
        }
    }

    public interface IBundleBillingProvider
    {
        bool Available { get; }
        // Return the verified purchase for this profile, including an owned purchase
        // awaiting local delivery. Cancellation returns null.
        Task<VerifiedCrystalPurchase> PurchaseOrRestore(string profileId, string productId);
    }

    internal readonly struct PaidCrystalReceipt
    {
        public long Quantity { get; }
        public string BundleProductId { get; }

        public PaidCrystalReceipt(long quantity, string bundleProductId)
        {
            Quantity = quantity;
            BundleProductId = bundleProductId;
        }
    }
}
