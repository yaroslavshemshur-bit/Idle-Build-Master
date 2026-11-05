using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IBM.Application;
using IBM.Domain;

namespace Bots;

// Copies only build choices into a fresh laboratory fight. Never imports a player profile.
internal static class SavedBuildProbe
{
    private static readonly string[] FocusPowers = { "P001", "P003", "P008", "P013", "P014" };

    // Group selected from the single-power removals in the first pass.
    private static bool KeepPower(string variant, string id)
    {
        if (variant.StartsWith("subset:", StringComparison.Ordinal))
            return variant[7..].Split('+').Contains(id);
        bool inGroup = FocusPowers.Contains(id);
        return variant switch { "without-five" => !inGroup, "only-five" => inGroup, _ => true };
    }

    public static int Run(string root, string path, bool subsets = false, bool expBudgets = false)
    {
        using var envelope = JsonDocument.Parse(File.ReadAllText(path));
        string payload = envelope.RootElement.GetProperty("payloadJson").GetString();
        string checksum = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
        if (!checksum.Equals(envelope.RootElement.GetProperty("payloadChecksum").GetString(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Save checksum mismatch");
        var source = JsonSerializer.Deserialize<GameSnapshotDto>(payload, Program.Json);
        var engine = new Engine(root);
        var rows = new List<object>();
        var variants = subsets
            ? Enumerable.Range(0, 1 << FocusPowers.Length).Select(mask => "subset:" + string.Join("+", FocusPowers.Where((_, i) => (mask & (1 << i)) != 0)))
            : new[] { "full", "no-gear", "no-powers", "half-purchases", "without-five", "only-five" }.Concat(source.ownedPowers.Select(id => "without-" + id));
        if (expBudgets) variants = new[] { "100", "23.26", "10", "1", "0.1", "0.01" };
        foreach (ulong seed in new ulong[] { 1, 2, 3 })
        foreach (string variant in variants)
        {
            var state = engine.Create(seed).CaptureAtSafePoint();
            var boss = new ContentId("location-08.boss");
            state.Run.SelectedStageId = boss;
            state.Run.AutoPush = false;
            state.Account.DiscoveredStages.Add(boss);
            state.Account.ProgressExpTier = int.Parse(source.progressExpTier);
            state.Account.Shop.Strength = source.shop.str;
            state.Account.Shop.Vitality = source.shop.vit;
            state.Account.Shop.Agility = source.shop.agi;
            state.Account.Shop.Dexterity = source.shop.dex;
            state.Run.HighestResetDepth = source.highestResetDepth;
            foreach (var row in source.collectionClaims)
                state.Account.CollectionClaims[new ContentId(row.id)] = long.Parse(row.value);
            foreach (var row in source.resetUpgrades)
                state.Account.ResetUpgrades[new ContentId(row.id)] = int.Parse(row.value);
            foreach (var row in source.purchasedStats)
            {
                var id = new ContentId(row.id);
                long count = long.Parse(row.value) / (variant == "half-purchases" ? 2 : 1);
                if (expBudgets)
                {
                    var stat = Enum.GetValues<PrimaryStatKind>().Single(k => PrimaryStatProgression.Id(k) == id);
                    var cost = StatPurchaseQuote.TotalCost(stat, 0, count, engine.Balance);
                    var fraction = ResetRules.FromDouble(double.Parse(variant, System.Globalization.CultureInfo.InvariantCulture) / 100);
                    count = StatPurchaseQuote.Affordable(stat, 0, cost.Multiply(fraction), engine.Balance);
                }
                state.Run.PurchasedStats[id] = count;
            }
            if (variant != "no-powers")
                foreach (string id in source.ownedPowers.Where(id => variant != "without-" + id && KeepPower(variant, id)))
                    state.Run.OwnedPowers.Add(new ContentId(id));
            if (variant != "no-gear")
                foreach (var slot in source.equippedItems)
                {
                    var item = source.inventory.Single(i => i.instanceId == slot.instanceId);
                    var instance = new ItemInstanceState { InstanceId = ulong.Parse(item.instanceId),
                        DefinitionId = new ContentId(item.definitionId), ItemLevel = item.itemLevel, Rarity = (ItemRarity)item.rarity,
                        Procedural = item.procedural, AffixIds = item.affixIds.Select(id => new ContentId(id)).ToArray(),
                        SourceLocationId = new ContentId(item.sourceLocationId) };
                    state.Run.Inventory.Add(instance);
                    state.Run.EquippedItems[slot.slot] = instance.InstanceId;
                    state.Run.NextItemSequence = Math.Max(state.Run.NextItemSequence, instance.InstanceId + 1);
                }
            var reward = ResetRules.Reward(state);
            var session = engine.Restore(state);
            var loop = engine.Loop(session, 1000);
            int seconds = 0, downs = 0;
            bool won = false;
            while (!won && seconds < 300)
            {
                if (loop.Advance(SimDuration.FromSeconds(1))?.HeroWasDowned == true) downs++;
                seconds++;
                won = session.CaptureAtSafePoint().Run.CompletedStages.Contains(boss);
            }
            rows.Add(new { seed, variant, seconds, won, downs, resetQuote = reward.ToString(), purchases = state.Run.PurchasedStats.Values.Sum() });
        }
        Console.WriteLine(JsonSerializer.Serialize(rows, Program.Json));
        return 0;
    }
}
