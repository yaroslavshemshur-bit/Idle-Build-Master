using IBM.Application;
using IBM.Domain;

namespace Bots;
// No GameState, RNG, catalog of future encounters, or session is exposed to the policy.
internal record Observation(HeroScreenData Hero, PendingEquipmentData Gear, ResetPreparationData Reset, CollectionsData Collections);
internal record Intent(string Kind, string Target = "");
internal sealed class Policy(Config config)
{
    public Intent Decide(Observation o, long time, long lastPurchase, long lastReset)
    {
        var h = o.Hero;
        if (h.PowerOffer.Count > 0)
        {
            string power = config.PowerPriority.FirstOrDefault(h.PowerOffer.Contains) ?? h.PowerOffer.Order(StringComparer.Ordinal).First();
            return new("power", power);
        }
        if (o.Gear.Candidate != null)
        {
            var c = o.Gear.Candidate; var old = o.Gear.Current;
            bool equip = old == null || c.Level > old.Level || (c.Level == old.Level && c.Rarity > old.Rarity);
            return new(equip ? "equip" : "sell", c.InstanceId.ToString());
        }
        if (o.Collections.Available > 0) return new("collection");
        if (o.Reset.CanReset && o.Reset.Reward.CompareTo(GameNumber.Zero) > 0 && time - lastReset >= config.ResetIntervalSeconds * 1_000_000L)
            return new("reset");
        if (time - lastPurchase < config.PurchaseIntervalSeconds * 1_000_000L) return null;
        var purchases = h.Purchases.OrderBy(x => x.Value).ThenBy(x => x.Stat).ToList();
        if (config.Strategy == "specialist") purchases = purchases.Where(x => x.Stat.ToString() == config.Specialty).ToList();
        foreach (var p in purchases)
            if (p.Affordable && h.Exp.CompareTo(p.Cost.Multiply(GameNumber.FromInt64(config.ReserveMultiple))) >= 0)
                return new("stat", p.Stat.ToString());
        return null;
    }
}
