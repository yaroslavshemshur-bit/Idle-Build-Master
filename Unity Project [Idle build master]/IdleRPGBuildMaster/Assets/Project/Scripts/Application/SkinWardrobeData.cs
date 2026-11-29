using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Domain;

namespace IBM.Application
{
    public sealed class WardrobeSkin
    {
        public ContentId Id { get; }
        public bool Owned { get; }
        public bool Unseen { get; }
        public string UnlockKey { get; }
        public IReadOnlyDictionary<CombatStat, GameNumber> Bonuses { get; }

        public WardrobeSkin(ContentId id, bool owned, bool unseen, string unlockKey,
            IReadOnlyDictionary<CombatStat, GameNumber> bonuses)
        {
            Id = id;
            Owned = owned;
            Unseen = unseen;
            UnlockKey = unlockKey;
            Bonuses = bonuses;
        }
    }

    public sealed class SkinWardrobeData
    {
        public static readonly WardrobeSkin DefaultHero = new(default, true, false, null,
            new System.Collections.ObjectModel.ReadOnlyDictionary<CombatStat, GameNumber>(new Dictionary<CombatStat, GameNumber>()));

        public IReadOnlyList<WardrobeSkin> Skins { get; }
        public ContentId Equipped { get; }
        public IReadOnlyDictionary<CombatStat, GameNumber> Totals { get; }

        public SkinWardrobeData(IReadOnlyList<WardrobeSkin> skins, ContentId equipped,
            IReadOnlyDictionary<CombatStat, GameNumber> totals)
        {
            Skins = skins;
            Equipped = equipped;
            Totals = totals;
        }
    }

    public sealed partial class GameSession
    {
        public bool HasUnseenSkins => _state.Account.Skins.Unseen.Count > 0;

        public SkinWardrobeData ReadSkinWardrobe()
        {
            var catalog = _state.Account.SkinBonuses;
            var ownership = _state.Account.Skins;
            var skins = new List<WardrobeSkin> { SkinWardrobeData.DefaultHero };
            var stats = new SortedSet<CombatStat>();
            foreach (var skin in catalog.All)
            {
                bool owned = ownership.Owns(skin.Id);
                if (owned) stats.UnionWith(skin.PercentByStat.Keys);
                string unlock = skin.Id == catalog.BossFourSkinId ? "bossFour"
                    : skin.Id == catalog.CampaignFinalSkinId ? "campaignFinal"
                    : skin.Id == catalog.Endless500SkinId ? "endless500"
                    : _seasonRewards.Values.Any(season => season.Rewards.Any(r => r.Kind == SeasonRewardKind.Skin && r.TargetId == skin.Id))
                        ? "seasonReward" : "unannounced";
                skins.Add(new WardrobeSkin(skin.Id, owned, ownership.Unseen.Contains(skin.Id), unlock, skin.PercentByStat));
            }
            var totals = new SortedDictionary<CombatStat, GameNumber>();
            foreach (var stat in stats)
            {
                var bonus = catalog.Factor(ownership, stat).Subtract(GameNumber.One);
                if (!bonus.IsZero) totals.Add(stat, bonus);
            }
            return new SkinWardrobeData(skins.AsReadOnly(), ownership.Equipped,
                new System.Collections.ObjectModel.ReadOnlyDictionary<CombatStat, GameNumber>(totals));
        }
    }
}
