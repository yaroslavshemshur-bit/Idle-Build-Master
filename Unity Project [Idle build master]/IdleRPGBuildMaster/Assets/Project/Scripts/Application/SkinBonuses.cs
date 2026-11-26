using System;
using System.Collections.Generic;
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
        public SkinBonusCatalog(IEnumerable<SkinBonusDefinition> skins=null)
        {
            if(skins==null)return;
            foreach(var skin in skins)
            {
                if(skin==null||definitions.ContainsKey(skin.Id))throw new ArgumentException("Duplicate or missing skin definition.",nameof(skins));
                definitions.Add(skin.Id,skin);
            }
        }
        public bool Contains(ContentId id)=>definitions.ContainsKey(id);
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
