using IBM.Application;
using IBM.Domain;

namespace Bots;
// No GameState, RNG, catalog of future encounters, or session is exposed to the policy.
internal record Observation(HeroScreenData Hero, PendingEquipmentData Gear, ResetPreparationData Reset, CollectionsData Collections,
    ShopQuote[] Shop, ResetScreenSnapshot Upgrades, WorldScreenData World, bool WorldComplete);
internal record Intent(string Kind, string Target = "");
internal sealed class Policy(Config config)
{
    string observedRun,observedStage;long observedClears=-1,lastStageProgress,farmUntil;bool recovering;
    string stallRun, stallStage;
    long stallClears, progressActiveTime;
    static readonly (string first,string second)[] Pairs = [("P004","N01"),("P004","N04"),("P022","N04"),("P009","N10"),("P017","P020"),("P001","P008"),("P003","P017")];
    static readonly (string first,string second)[] SchoolPairs = [("P018","P033"),("P022","P052"),("P004","P033"),("P004","P052"),("P017","P067"),("P002","P067"),("P009","P093"),("P067","P093")];
    public Intent Decide(Observation o, long time, long lastPurchase, long lastReset, long activeTime=0)
    {
        var h = o.Hero;
        if (config.ResetOnStallSeconds > 0 && (stallRun != h.RunId || stallStage != o.World.CurrentStageId || stallClears != h.Clears))
        {
            stallRun = h.RunId;
            stallStage = o.World.CurrentStageId;
            stallClears = h.Clears;
            progressActiveTime = activeTime;
        }
        if (o.WorldComplete && config.CampaignGoal == "account_lifecycle" && config.PostWorldAction == "wait") return null;
        if (h.PowerOffer.Count > 0)
        {
            var offer = h.PowerOffer;
            if (offer.Count > 1 && offer.Contains(config.AvoidOfferedPower))
                offer = offer.Where(id => id != config.AvoidOfferedPower).ToArray();
            if (config.PreferPowerPairs)
                foreach (var pair in config.ProbeSchoolPairs ? SchoolPairs.Concat(Pairs) : Pairs)
                {
                    if (offer.Contains(pair.first) && o.Reset.Powers.Any(p=>p.Id==pair.second)) return new("power",pair.first);
                    if (offer.Contains(pair.second) && o.Reset.Powers.Any(p=>p.Id==pair.first)) return new("power",pair.second);
                }
            string power = config.PowerPriority.FirstOrDefault(offer.Contains) ?? offer.Order(StringComparer.Ordinal).First();
            return new("power", power);
        }
        if (o.Gear.Candidate != null)
        {
            var c = o.Gear.Candidate; var old = o.Gear.Current;
            bool equip = old == null || c.Level > old.Level || (c.Level == old.Level && c.Rarity > old.Rarity);
            if (config.PreferPrimaryAffixes && old != null)
            {
                double Score(EquippedItemData item) => item.Stats.Sum(affix =>
                {
                    var primary = h.Purchases.FirstOrDefault(p => p.Stat.ToString() == affix.Stat.ToString());
                    if (primary.Value.IsZero) return 0d;
                    double relative = affix.Value.ToBoundedDouble() / Math.Max(1, primary.Value.ToBoundedDouble());
                    double factor = affix.Kind == StatModifierKind.Multiplier ? affix.Value.ToBoundedDouble() : 1 + relative;
                    double weight = affix.Stat is CombatStat.Strength or CombatStat.Vitality ? 4 : 1;
                    return weight * Math.Log(Math.Max(1, factor));
                });
                double difference = Score(c) - Score(old);
                if (difference != 0) equip = difference > 0;
            }
            return new(equip ? "equip" : "sell", c.InstanceId.ToString());
        }
        if (o.Collections.Available > 0) return new("collection");
        if(config.StalledFarmAfterSeconds>0)
        {
            if(observedRun!=h.RunId||observedStage!=o.World.CurrentStageId||observedClears!=h.Clears)
            {observedRun=h.RunId;observedStage=o.World.CurrentStageId;observedClears=h.Clears;lastStageProgress=time;}
            if(recovering&&time>=farmUntil){recovering=false;lastStageProgress=time;return new("autopush");}
            if(!recovering&&time-lastStageProgress>=config.StalledFarmAfterSeconds*1_000_000L&&!o.WorldComplete)
            {
                var target=o.World.Locations.SelectMany(x=>x.Stages).LastOrDefault(x=>!x.Boss&&x.Completed&&x.Accessible);
                if(target!=null){recovering=true;farmUntil=time+config.StalledFarmSeconds*1_000_000L;return new("farm",target.Id);}
            }
        }
        // Exit the retained terminal snapshot through the same manual farm command as the player.
        if (o.WorldComplete && config.CampaignGoal == "account_lifecycle" && o.World.Locations.SelectMany(x => x.Stages).Any(x => x.Current && x.Boss))
        {
            var target = o.World.Locations.SelectMany(x => x.Stages).LastOrDefault(x => !x.Boss && x.Completed && x.Accessible
                && (config.FarmStage.Length == 0 || x.Id == config.FarmStage));
            if (target != null) return new("farm", target.Id);
            return null;
        }
        foreach (string product in config.ShopPriority.Concat(config.CarrySlots > 0 ? new[] { "carry" } : []).Distinct())
        {
            var q = o.Shop.Single(x => x.Product == product);
            if (q.Unlocked && !q.Max && q.Balance >= q.Price && (product != "carry" || q.Level < config.CarrySlots)) return new("shop", product);
        }
        foreach (string upgrade in config.ResetUpgradePriority)
        {
            var q = o.Upgrades.Upgrades.Single(x => x.Definition.Id == upgrade);
            if (q.Accessible && q.Quotes[0].Count > 0 && o.Upgrades.Balance.CompareTo(q.Quotes[0].Cost) >= 0) return new("reset-upgrade", upgrade);
        }
        if (config.UseCarryAd && o.Reset.CanPrepare && !o.Reset.TemporaryCarry) return new("carry-ad");
        if (o.Reset.CanPrepare)
            foreach (var item in o.Reset.Equipment.OrderByDescending(x => x.Level).ThenBy(x => x.InstanceId))
                if (o.Reset.CarrySelected.Count < o.Reset.CarryCapacity && !o.Reset.CarrySelected.Contains(item.InstanceId)) return new("carry-select", item.InstanceId.ToString());
        if (config.ResetOnStallSeconds > 0 && o.Reset.CanReset && !config.ResetOnlyAfterWorld && !o.WorldComplete
            && activeTime-progressActiveTime >= config.ResetOnStallSeconds * 1_000_000L)
            return new("reset","stall");
        if (o.Reset.CanReset && (!config.ResetOnlyAfterWorld||o.WorldComplete) && o.Reset.Reward.CompareTo(GameNumber.Zero) > 0 && time - lastReset >= config.ResetIntervalSeconds * 1_000_000L)
            return new("reset");
        if (config.FarmStage.Length > 0 && (o.World.AutoPush || o.World.CurrentStageId != config.FarmStage)
            && o.World.Locations.SelectMany(x => x.Stages).Any(x => x.Id == config.FarmStage && !x.Boss && x.Completed && x.Accessible))
            return new("farm", config.FarmStage);
        if (time - lastPurchase < config.PurchaseIntervalSeconds * 1_000_000L) return null;
        var purchases = h.Purchases.OrderBy(x => x.Value).ThenBy(x => x.Stat).ToList();
        if (config.Strategy == "hybrid")
            purchases = purchases.OrderBy(p => p.Value.ToBoundedDouble() / (p.Stat is PrimaryStatKind.Strength or PrimaryStatKind.Vitality ? 8d : 1d)).ToList();
        if (config.Strategy == "specialist") purchases = purchases.Where(x => x.Stat.ToString() == config.Specialty).ToList();
        foreach (var p in purchases)
            if (p.Affordable && h.Exp.CompareTo(p.Cost.Multiply(GameNumber.FromInt64(config.ReserveMultiple))) >= 0)
                return new("stat", p.Stat.ToString());
        return null;
    }
}
