using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using UnityEngine;

namespace IBM.Authoring
{
    [Serializable]
    public sealed class SeasonWindowEntry
    {
        public int year;
        public string opensUtc,closesUtc;
    }

    [Serializable]
    public sealed class SeasonRewardEntry
    {
        public string milestoneId,rewardId,targetId;
        public int requiredDepth;
        public SeasonRewardKind kind;
        public long amount,duplicateSkinCrystals;
    }

    [Serializable]
    public sealed class SeasonRuleOverrideEntry
    {
        public int effectiveYear;
        public string revision;
        public bool replaceRoute,replaceRewards,replaceLocationMilestones,useLocationMilestones;
        public string[] routeStageIds;
        public SeasonRewardEntry[] rewards;
        public bool replacePetRules;
        public SeasonPetRulesEntry petRules;
    }

    [Serializable]
    public sealed class SeasonTemplateEntry
    {
        public string eventId,baseRevision;
        public int maximumEntryDays = 7;
        public string[] baseRouteStageIds;
        public SeasonRewardEntry[] baseRewards;
        public bool baseUseLocationMilestones;
        public SeasonWindowEntry[] windows;
        public SeasonRuleOverrideEntry[] yearlyOverrides;
        public bool usePetRules;
        public SeasonPetRulesEntry petRules;
    }

    [Serializable]
    public sealed class SeasonPetRulesEntry
    {
        public PetModeFeatures enabled = PetModeFeatures.All;
        public bool overrideDrop;
        public int[] ordinaryChancePpm, bossChancePpm, firstChapterWeights, lastChapterWeights;

        public PetModeRules Compile() => new PetModeRules(enabled, overrideDrop ?
            PetCatalogCompiler.CompileDrop(8, ordinaryChancePpm, bossChancePpm, firstChapterWeights, lastChapterWeights) : null);
    }

    public sealed class CompiledSeasonContent
    {
        public IReadOnlyList<RunRulesetDefinition> Rulesets { get; }
        public IReadOnlyList<SeasonRewardCatalog> Rewards { get; }
        public CompiledSeasonContent(List<RunRulesetDefinition> rules,List<SeasonRewardCatalog> rewards)
        {Rulesets=rules.AsReadOnly();Rewards=rewards.AsReadOnly();}
    }

    [CreateAssetMenu(menuName="Reborn Stronger/Seasons/Catalog")]
    public sealed class SeasonCatalogAsset : ScriptableObject
    {
        public bool includeWinterCampaign;
        public SeasonTemplateEntry[] events;

        public CompiledSeasonContent Compile(ContentCatalog content,SkinBonusCatalog skins, IReadOnlyList<ContentId> winterRoute = null,
            PetCatalog pets = null)
        {
            if(content==null||skins==null)throw new ArgumentNullException();
            var rulesets=new List<RunRulesetDefinition>();
            var rewardCatalogs=new List<SeasonRewardCatalog>();
            var eventIds=new HashSet<string>(StringComparer.Ordinal);
            if(events==null)return new CompiledSeasonContent(rulesets,rewardCatalogs);
            foreach(var template in events)
            {
                if(template==null||string.IsNullOrWhiteSpace(template.eventId)||
                    template.eventId.Contains("\n")||!eventIds.Add(template.eventId)||
                    string.IsNullOrWhiteSpace(template.baseRevision)||template.windows==null||template.windows.Length==0)
                    throw new InvalidOperationException("Season template identity or windows are invalid.");
                var windows=new List<SeasonWindowEntry>(template.windows);
                if(windows.Exists(x=>x==null))throw new InvalidOperationException("Season window entry is missing.");
                windows.Sort((a,b)=>a.year.CompareTo(b.year));
                var changes=new List<SeasonRuleOverrideEntry>(template.yearlyOverrides??Array.Empty<SeasonRuleOverrideEntry>());
                if(changes.Exists(x=>x==null))throw new InvalidOperationException("Season override entry is missing.");
                changes.Sort((a,b)=>a.effectiveYear.CompareTo(b.effectiveYear));
                var seenYears=new HashSet<int>();
                foreach(var change in changes)
                    if(change==null||change.effectiveYear<1||!seenYears.Add(change.effectiveYear)||
                        string.IsNullOrWhiteSpace(change.revision))
                        throw new InvalidOperationException("Season override year or revision is invalid.");
                string revision=template.baseRevision;
                var route = template.baseRouteStageIds;
                bool winterCampaign = includeWinterCampaign && template.eventId == WinterCampaign.EventId;
                if (winterCampaign)
                {
                    if (winterRoute == null) throw new InvalidOperationException("Winter campaign route was not compiled.");
                    route = winterRoute.Select(id => id.Value).ToArray();
                }
                var rewards=template.baseRewards;
                bool useMilestones=template.baseUseLocationMilestones;
                var petRules = template.usePetRules ? template.petRules : null;
                int changeIndex=0,priorYear=0;
                foreach(var window in windows)
                {
                    if(window==null||window.year<1||window.year==priorYear)
                        throw new InvalidOperationException("Season window year is missing or repeated.");
                    priorYear=window.year;
                    while(changeIndex<changes.Count&&changes[changeIndex].effectiveYear<=window.year)
                    {
                        var change=changes[changeIndex++];
                        revision=change.revision;
                        if(change.replaceRoute)route=change.routeStageIds;
                        if(change.replaceRewards)rewards=change.rewards;
                        if(change.replaceLocationMilestones)useMilestones=change.useLocationMilestones;
                        if(change.replacePetRules)petRules=change.petRules;
                    }
                    if(route==null||route.Length<2||rewards==null)
                        throw new InvalidOperationException("Season route or reward list is missing.");
                    var opens=ParseUtc(window.opensUtc);
                    var closes=ParseUtc(window.closesUtc);
                    int days = template.maximumEntryDays == 0 ? 7 : template.maximumEntryDays;
                    if (days < 1 || days > 366 || opens.Year != window.year || closes <= opens || closes - opens > TimeSpan.FromDays(days))
                        throw new InvalidOperationException("Season UTC window exceeds its configured duration.");
                    string seasonId=template.eventId+"."+window.year.ToString(CultureInfo.InvariantCulture);
                    var compiledRewards=new List<SeasonRewardDefinition>();
                    foreach(var reward in rewards)
                    {
                        if(reward==null)throw new InvalidOperationException("Missing seasonal reward entry.");
                        ContentId target=string.IsNullOrEmpty(reward.targetId)?default:new ContentId(reward.targetId);
                        compiledRewards.Add(new SeasonRewardDefinition(reward.milestoneId,reward.rewardId,
                            reward.requiredDepth,reward.kind,target,reward.amount,reward.duplicateSkinCrystals));
                    }
                    if (winterCampaign && pets != null)
                        foreach (var reward in pets.Milestones.Where(row => row.Mode == WinterCampaign.EventId))
                            compiledRewards.Add(new SeasonRewardDefinition("boss-" + reward.Depth, reward.Id.Value,
                                reward.Depth * WinterCampaign.BossMilestoneInterval, SeasonRewardKind.Egg,
                                new ContentId(reward.Rarity.ToString())));
                    var rewardCatalog=new SeasonRewardCatalog(seasonId,revision,compiledRewards,content,skins,pets);
                    var ids=new List<ContentId>();foreach(var id in route)ids.Add(new ContentId(id));
                    var ruleset=new RunRulesetDefinition("run."+seasonId,revision,"progress."+seasonId,ids[0],
                        seasonId,opens,closes,ids,useMilestones,rewardCatalog.MechanicalHash,
                        winterCampaign ? WinterCampaign.BossMilestoneInterval : 0, pets == null ? null : petRules?.Compile());
                    int finalDepth=ruleset.DepthAt(content,content.Stages[ids[ids.Count-1]],1,1);
                    var bossDepths = new HashSet<int>();
                    if (winterCampaign)
                    {
                        foreach (var id in ids)
                            if (content.Stages[id].IsBossStage) bossDepths.Add(ruleset.DepthAt(content,content.Stages[id],1,1));
                        for (int n=1; n<=WinterCampaign.LocationCount; n++)
                            if (!bossDepths.Contains(n*WinterCampaign.BossMilestoneInterval))
                                throw new InvalidOperationException("Winter locations must end with a boss every ten battles.");
                    }
                    foreach(var reward in compiledRewards)
                        if(reward.RequiredDepth>finalDepth || winterCampaign && !bossDepths.Contains(reward.RequiredDepth))
                            throw new InvalidOperationException("Season reward is beyond the authored route.");
                    rulesets.Add(ruleset);rewardCatalogs.Add(rewardCatalog);
                }
                if(changeIndex!=changes.Count)throw new InvalidOperationException("Season override has no authored window.");
            }
            return new CompiledSeasonContent(rulesets,rewardCatalogs);
        }

        private static DateTime ParseUtc(string value)
        {
            if(!DateTime.TryParseExact(value,"O",CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out var utc)||
                utc.Kind!=DateTimeKind.Utc)throw new InvalidOperationException("Season calendar requires an ISO UTC timestamp.");
            return utc;
        }
    }
}
