using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using IBM.Domain;

namespace IBM.Application
{
    // Values are fractional percentages: 0.02 means +2%. One authored target is applied once.
    public sealed class SkinBonusDefinition
    {
        public ContentId Id { get; }
        public IReadOnlyDictionary<CombatStat, GameNumber> PercentByStat { get; }
        public SkinBonusDefinition(ContentId id, IDictionary<CombatStat,GameNumber> bonuses)
        {
            if(string.IsNullOrWhiteSpace(id.Value)||bonuses==null)throw new ArgumentException("Skin ID and bonuses are required.");
            Id=id;
            var copy=new Dictionary<CombatStat,GameNumber>();
            foreach(var entry in bonuses)
            {
                if(entry.Value.CompareTo(GameNumber.Zero)<0 || !Supported(entry.Key))
                    throw new ArgumentException("Unsupported skin percent target or negative bonus.",nameof(bonuses));
                copy.Add(entry.Key,entry.Value);
            }
            PercentByStat=copy;
        }
        private static bool Supported(CombatStat stat) =>
            stat==CombatStat.Strength||stat==CombatStat.Vitality||stat==CombatStat.Agility||stat==CombatStat.Dexterity||
            stat==CombatStat.MinDamage||stat==CombatStat.MaxDamage||stat==CombatStat.MaxHp||
            stat==CombatStat.Block||stat==CombatStat.Accuracy||stat==CombatStat.Evasion||
            stat==CombatStat.AttackSpeedRating||stat==CombatStat.RegenPerSecond||stat==CombatStat.ExperienceMultiplier;
    }

    public sealed class SkinBonusCatalog
    {
        private readonly Dictionary<ContentId,SkinBonusDefinition> definitions=new Dictionary<ContentId,SkinBonusDefinition>();
        public static SkinBonusCatalog Empty { get; } = new SkinBonusCatalog();
        public string MechanicalHash { get; }
        public ContentId BossFourSkinId { get; }
        public ContentId CampaignFinalSkinId { get; }
        public ContentId Endless500SkinId { get; }
        public SkinBonusCatalog(IEnumerable<SkinBonusDefinition> skins=null,ContentId bossFourSkinId=default,
            ContentId campaignFinalSkinId=default,ContentId endless500SkinId=default)
        {
            if(skins!=null)foreach(var skin in skins)
            {
                if(skin==null||definitions.ContainsKey(skin.Id))throw new ArgumentException("Duplicate or missing skin definition.",nameof(skins));
                definitions.Add(skin.Id,skin);
            }
            bool hasMilestones=!string.IsNullOrEmpty(bossFourSkinId.Value)||!string.IsNullOrEmpty(campaignFinalSkinId.Value)||
                !string.IsNullOrEmpty(endless500SkinId.Value);
            if(hasMilestones && (string.IsNullOrEmpty(bossFourSkinId.Value)||string.IsNullOrEmpty(campaignFinalSkinId.Value)||
                string.IsNullOrEmpty(endless500SkinId.Value)||!definitions.ContainsKey(bossFourSkinId)||
                !definitions.ContainsKey(campaignFinalSkinId)||!definitions.ContainsKey(endless500SkinId)))
                throw new ArgumentException("All three base skin milestones must reference authored skins.");
            BossFourSkinId=bossFourSkinId;CampaignFinalSkinId=campaignFinalSkinId;Endless500SkinId=endless500SkinId;
            var text=new StringBuilder("skins.percent.v1\n");
            text.Append(bossFourSkinId.Value).Append('|').Append(campaignFinalSkinId.Value).Append('|')
                .Append(endless500SkinId.Value).Append('\n');
            var ids=new List<ContentId>(definitions.Keys);ids.Sort();
            foreach(var id in ids)
            {
                text.Append(id.Value).Append('\n');
                var targets=new List<CombatStat>(definitions[id].PercentByStat.Keys);targets.Sort();
                foreach(var target in targets)
                {
                    var amount=definitions[id].PercentByStat[target];
                    text.Append((int)target).Append(':').Append(amount.Coefficient).Append(':').Append(amount.Exponent).Append('\n');
                }
            }
            using(var sha=SHA256.Create())MechanicalHash=BitConverter.ToString(sha.ComputeHash(
                Encoding.UTF8.GetBytes(text.ToString()))).Replace("-","").ToLowerInvariant();
        }
        // Previously published wardrobe catalogs carried the same IDs without bonuses.
        // Rebuild the exact legacy catalog for combat validation and offline settlement.
        public SkinBonusCatalog PriorUnbonused(string savedHash)
        {
            const string ordinaryMilestones = "3b636ad9836bb438cf56205a306b12cf72ddfe70ff75d49783a6aba8a53c37d1";
            const string winterBonuses = "4e811476699213f8b0a1170c9dcfac84b63ed943c1803e8abd58909f3031d5fd";
            if (MechanicalHash != ordinaryMilestones && MechanicalHash != winterBonuses) return null;
            if ((savedHash != "6ae8d4fe83ce06b60b085e08a9a4e7094e883b78926f36693b4878b9ce4c64d8" &&
                 savedHash != "3b636ad9836bb438cf56205a306b12cf72ddfe70ff75d49783a6aba8a53c37d1") ||
                savedHash == MechanicalHash) return null;
            var empty = new List<SkinBonusDefinition>();
            foreach (var skin in definitions.Values)
                empty.Add(new SkinBonusDefinition(skin.Id, new Dictionary<CombatStat, GameNumber>()));
            var legacy = savedHash == "3b636ad9836bb438cf56205a306b12cf72ddfe70ff75d49783a6aba8a53c37d1"
                ? new SkinBonusCatalog(empty, BossFourSkinId, CampaignFinalSkinId, Endless500SkinId)
                : new SkinBonusCatalog(empty);
            return legacy.MechanicalHash == savedHash ? legacy : null;
        }

        public bool Contains(ContentId id)=>definitions.ContainsKey(id);
        public IReadOnlyList<SkinBonusDefinition> All
        {
            get
            {
                var ids=new List<ContentId>(definitions.Keys);ids.Sort();
                var result=new List<SkinBonusDefinition>();foreach(var id in ids)result.Add(definitions[id]);
                return result.AsReadOnly();
            }
        }
        public GameNumber Factor(SkinOwnershipState ownership,CombatStat stat)
        {
            if(ownership==null)return GameNumber.One;
            if(!ReferenceEquals(ownership.CachedCatalog,this))
            {
                var totals=new Dictionary<CombatStat,GameNumber>();
                var ids=new HashSet<ContentId>(ownership.Gameplay);ids.UnionWith(ownership.Paid);
                var sorted=new List<ContentId>(ids);sorted.Sort();
                foreach(var id in sorted)
                {
                    if(!definitions.TryGetValue(id,out var skin))throw new InvalidOperationException("Owned skin definition is missing: "+id);
                    foreach(var bonus in skin.PercentByStat)
                    {
                        totals.TryGetValue(bonus.Key,out var value);
                        totals[bonus.Key]=value.Add(bonus.Value);
                    }
                }
                ownership.CachedFactors=totals;
                ownership.CachedCatalog=this;
            }
            return ownership.CachedFactors.TryGetValue(stat,out var total)?GameNumber.One.Add(total):GameNumber.One;
        }
    }
}
