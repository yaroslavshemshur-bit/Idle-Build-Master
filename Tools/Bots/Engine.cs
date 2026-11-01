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
    public readonly SortedDictionary<string, string> Hashes = new(StringComparer.Ordinal);
    public Engine(string root)
    {
        T Load<T>(string relative) where T : new()
        {
            string path = Path.Combine(root, Assets + relative);
            Hashes[Assets + relative] = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
            return AssetReader.Load<T>(path);
        }
        Balance = Load<BalanceTuningAsset>("Content/Authoring/Tuning/BalanceTuning.asset").Compile();
        var authored = Load<GameContentAsset>("Content/Authoring/GameContent.asset");
        Content = authored.Compile(Enum.GetValues<EffectOperation>().ToHashSet(), Balance);
        Reset = ResetTuning.Compile(Load<BalanceTuningAsset>("Resources/ResetBalanceTuning.asset").Compile());
        Shop = Load<ShopCatalogAsset>("Resources/ShopCatalog.asset").Compile();
        Versions = new(GameSnapshotDto.CurrentSchemaVersion, ResetRules.RulesVersion, GameNumber.NumericVersion, Pcg32.AlgorithmVersion, authored.contentVersion);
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
            SessionRandomState.Create(seed), new OfflineAccountingState { AccountedThroughUtc = Epoch.ToString("O") }), Content, Reset, Shop);
    }
    public static readonly DateTime Epoch = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    public CombatBuildTransition Transition() => new(new CatalogHeroStatSnapshotProvider(Content, Balance),
        new RelativeCombatClockAdjustment(Balance, Integer("gameplay.priority.attack"), Integer("gameplay.priority.revive")));
    public CatalogGameplayLoop Loop(GameSession session, int eventBudget) => new(session, Content, Balance, new NearestCombatTargetPolicy(),
        new WeightedPowerOfferPolicy(Content, Balance), new CatalogEncounterRewardPolicy(Content, new ProceduralGearGenerator(Content, Balance)),
        HeroDownedAttackClockPolicy.AttackImmediatelyOnRevive, Integer("gameplay.priority.attack"), Integer("gameplay.priority.revive"),
        Integer("gameplay.priority.boss"), Integer("gameplay.priority.effect_expiry"), Math.Min(eventBudget, Integer("gameplay.max_events_per_frame")));
}
