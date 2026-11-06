using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using System.Security.Cryptography;

namespace Bots;
internal sealed class Engine
{
    public const string Assets = "Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/";
    public readonly ContentCatalog Content;
    public readonly BalanceCatalog Balance;
    public readonly ResetTuning Reset;
    public readonly ShopCatalog Shop;
    public readonly VersionStamp Versions;
    public readonly StatAchievementUnlockPolicy Achievements;
    public readonly SortedDictionary<string, string> Hashes = new(StringComparer.Ordinal);
    public Engine(string root, string archivedCatalog = null, string trial = null, int trialCoefficient = 0, int trialExponent = 0)
    {
        T Load<T>(string relative) where T : new()
        {
            string path = Path.Combine(root, Assets + relative);
            var bytes=File.ReadAllBytes(path);
            Hashes[Assets + relative] = Convert.ToHexString(SHA256.HashData(bytes));
            return AssetReader.Parse<T>(System.Text.Encoding.UTF8.GetString(bytes));
        }
        Load<CollectionTuningAsset>("Resources/CollectionTuning.asset").Apply();
        var tuning = Load<BalanceTuningAsset>("Content/Authoring/Tuning/BalanceTuning.asset");
        if (trial != null && !trial.StartsWith("effect:",StringComparison.Ordinal))
        {
            var value = tuning.Parameters.Single(p => p.id == trial);
            value.coefficient = trialCoefficient.ToString(System.Globalization.CultureInfo.InvariantCulture);
            value.exponent = trialExponent.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        Balance = tuning.Compile();
        var authored = Load<GameContentAsset>("Content/Authoring/GameContent.asset");
        if (trial != null && trial.StartsWith("effect:",StringComparison.Ordinal))
            authored.effects.Single(x=>x.id==trial.Substring(7)).durationSeconds = trialCoefficient;
        if(archivedCatalog==null) Content = authored.Compile(Enum.GetValues<EffectOperation>().ToHashSet(), Balance);
        else
        {
            // Read-only replay of the exact archived predecessor, isolated from
            // authoring publication. Never publish a legacy four-to-six roster.
            var bytes=File.ReadAllBytes(archivedCatalog);
            Hashes[Path.GetFullPath(archivedCatalog)]=Convert.ToHexString(SHA256.HashData(bytes));
            authored=AssetReader.Parse<GameContentAsset>(System.Text.Encoding.UTF8.GetString(bytes));
            bool legacy=authored.encounters.Any(x=>x.enemyIds.Length>3);
            var encounters=authored.encounters.Select(x=>new EncounterDefinition(new ContentId(x.id),x.enemyIds.Select(id=>new ContentId(id)).ToArray(),x.expBudget.Compile(),string.IsNullOrEmpty(x.lootTableId)?default:new ContentId(x.lootTableId))).ToArray();
            if(legacy)ThreeEnemyCatalog.Apply(authored);
            var c=authored.Compile(Enum.GetValues<EffectOperation>().ToHashSet(),Balance);
            Content=new ContentCatalog(c.Locations.Values,c.Stages.Values,encounters,c.Enemies.Values,c.Effects.Values,c.Powers.Values,c.Items.Values,c.LootTables.Values,c.StartingStageId,Balance,c.BossCycles.Values,c.RewardProfiles.Values,c.PowerExpModifiers.Values,c.Affixes.Values,c.AffixRepeatPolicy);
            if(legacy&&Content.MechanicalHash!="479aac5ddf105c13e6d096eec0736d22adea2a70dd0c4aaf40fe414efbbf3f23")throw new InvalidOperationException("Legacy replay accepts only the measured predecessor");
        }
        Reset = ResetTuning.Compile(Load<BalanceTuningAsset>("Resources/ResetBalanceTuning.asset").Compile());
        Shop = Load<ShopCatalogAsset>("Resources/ShopCatalog.asset").Compile();
        Versions = new(GameSnapshotDto.CurrentSchemaVersion, ResetRules.RulesVersion, GameNumber.NumericVersion, Pcg32.AlgorithmVersion, authored.contentVersion);
        if (authored.contentVersion != "content-expansion-v1") throw new InvalidOperationException("CE17 requires the production expansion catalog");
        Achievements = new(Content, Balance, includeCe07: true);
    }
    public int Integer(string key) => checked((int)Balance.Require(new ContentId(key), BalanceValueKind.Integer).Number.ToBoundedDouble());
    public GameSession Create(ulong seed)
    {
        var account = new AccountState("laboratory-profile");
        account.DiscoveredStages.Add(Content.StartingStageId);
        var first = Content.Locations.Values.SelectMany(x => x.Milestones)
            .Where(x => x.Kind == ProgressMilestoneKind.PowerChoice && x.FixedOfferOptions.Count > 0)
            .OrderBy(x => x.Point).FirstOrDefault();
        if (first.FixedOfferOptions != null) account.UnlockedPowers.UnionWith(first.FixedOfferOptions);
        return new GameSession(new GameState(account, new RunState("run-0", Content.StartingStageId), new CombatState(), Versions,
            SessionRandomState.Create(seed), new OfflineAccountingState { AccountedThroughUtc = Epoch.ToString("O") }), Content, Reset, Shop, Achievements, progressExpAwards: true, expandedStarterPool: true);
    }
    public GameSession Restore(GameState state) => new(state, Content, Reset, Shop, Achievements, progressExpAwards: true, expandedStarterPool: true);
    public CatalogEncounterRewardPolicy Rewards => new(Content, new ProceduralGearGenerator(Content, Balance));
    public string[] Targets => Content.Stages.Keys.Select(x=>"stage:"+x.Value)
        .Concat(Content.Powers.Keys.Select(x=>"power-eligible:"+x.Value))
        .Concat(Content.Powers.Keys.Select(x=>"power-owned:"+x.Value))
        .Concat(Enumerable.Range(1,ProgressExpRules.TierCount).Select(t=>"progress:D"+(t*10)))
        .Concat(CollectionRules.All.Select(x=>"collection:"+x.Id)).Append("feature:C002/3").Distinct().Order(StringComparer.Ordinal).ToArray();
    public static readonly DateTime Epoch = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    public CombatBuildTransition Transition() => new(new CatalogHeroStatSnapshotProvider(Content, Balance),
        new RelativeCombatClockAdjustment(Balance, Integer("gameplay.priority.attack"), Integer("gameplay.priority.revive")));
    public CatalogGameplayLoop Loop(GameSession session, int eventBudget) => new(session, Content, Balance, new NearestCombatTargetPolicy(),
        new WeightedPowerOfferPolicy(Content, Balance), new CatalogEncounterRewardPolicy(Content, new ProceduralGearGenerator(Content, Balance)),
        HeroDownedAttackClockPolicy.AttackImmediatelyOnRevive, Integer("gameplay.priority.attack"), Integer("gameplay.priority.revive"),
        Integer("gameplay.priority.boss"), Integer("gameplay.priority.effect_expiry"), Math.Min(eventBudget, Integer("gameplay.max_events_per_frame")));
}
