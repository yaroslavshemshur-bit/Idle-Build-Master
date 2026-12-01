using System;
using System.Collections.Generic;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Infrastructure;

namespace IBM.Presentation
{
    // One immutable catalog and stamp for both readers and writers. No legacy transform.
    public sealed class ProductionCatalogBinding
    {
        public const string ContentVersion = "content-expansion-v1";
        public ContentCatalog Content { get; }
        public BalanceCatalog Balance { get; }
        public VersionStamp Versions { get; }
        public ISaveCodec Codec { get; }
        public ResetTuning ResetTuning { get; }
        public StatAchievementUnlockPolicy Achievements { get; }
        public SkinBonusCatalog Skins { get; }
        public RunRulesetCatalog RunRulesets { get; }
        public IReadOnlyList<SeasonRewardCatalog> SeasonRewards { get; }
        public PetCatalog Pets { get; }

        public ProductionCatalogBinding(GameContentAsset content, BalanceTuningAsset balance, ResetTuning resetTuning = null,
            SkinCatalogAsset skins = null,SeasonCatalogAsset seasons=null, UnityEngine.TextAsset pets=null)
        {
            if (content == null || balance == null) throw new ArgumentNullException();
            if (content.contentVersion != ContentVersion)
                throw new InvalidOperationException("Production requires the expansion catalog.");
            Balance = balance.Compile();
            var campaign = content.Compile(new HashSet<EffectOperation>(
                (EffectOperation[])Enum.GetValues(typeof(EffectOperation))), Balance);
            IReadOnlyList<ContentId> winterRoute = null;
            var winter = seasons?.includeWinterCampaign == true ? WinterCampaign.Extend(campaign, out winterRoute) : null;
            Content = winter == null ? campaign : WinterCampaign.AddRewardPowers(winter);
            Balance = Content.Balance;
            Pets = pets == null ? null : PetCatalogCompiler.Compile(pets);
            Versions = new VersionStamp(Pets == null ? GameSnapshotDto.CurrentSchemaVersion : GameSnapshotDto.PetsSchemaVersion, ResetRules.RulesVersion,
                GameNumber.NumericVersion, Pcg32.AlgorithmVersion, content.contentVersion);
            ResetTuning = resetTuning ?? ResetTuning.Baseline;
            Skins=skins==null?SkinBonusCatalog.Empty:skins.Compile();
            var compiledSeasons=seasons==null?new CompiledSeasonContent(
                new List<RunRulesetDefinition>(),new List<SeasonRewardCatalog>()):seasons.Compile(Content,Skins,winterRoute,Pets);
            RunRulesets=new RunRulesetCatalog(Content,compiledSeasons.Rulesets);
            SeasonRewards=compiledSeasons.Rewards;
            Codec = new UnityJsonSaveCodec(expectedResetTuningHash: ResetTuning.Hash,
                additiveContentBase: winterRoute == null ? null : campaign,
                additiveContentTarget: winterRoute == null ? null : Content.MechanicalHash, skinBonuses: Skins, pets: Pets, runRulesets: RunRulesets);
            Achievements = new StatAchievementUnlockPolicy(Content,Balance,true);
        }

        public GameSession CreateSession(GameState state,ShopCatalog shop=null,Func<DateTime?> confirmedUtc=null,
            Func<DateTime> petUtcNow=null) =>
            new GameSession(state,Content,ResetTuning,shop,Achievements,progressExpAwards:true,expandedStarterPool:true,
                skinBonuses:Skins,confirmedUtc:confirmedUtc,runRulesets:RunRulesets,seasonRewards:SeasonRewards,
                petCatalog:Pets, petUtcNow:petUtcNow);

        public SaveCoordinator CreateSaves(ISaveStore store) =>
            new SaveCoordinator(Codec, store, Content, Versions);
    }
}
