using System;
using System.Collections.Generic;
using IBM.Application;
using IBM.Domain;
using UnityEngine;

namespace IBM.Authoring
{
    [Serializable]
    public sealed class SkinPercentEntry
    {
        public CombatStat target;
        public double percent;
    }

    [Serializable]
    public sealed class SkinEntry
    {
        public string id;
        public SkinPercentEntry[] bonuses;
    }

    [CreateAssetMenu(menuName="Reborn Stronger/Skins/Catalog")]
    public sealed class SkinCatalogAsset : ScriptableObject
    {
        public SkinEntry[] skins;
        public string bossFourSkinId, campaignFinalSkinId, endless500SkinId;

        public SkinBonusCatalog Compile()
        {
            var compiled=new List<SkinBonusDefinition>();
            if(skins!=null)foreach(var entry in skins)
            {
                if(entry==null||entry.bonuses==null)throw new InvalidOperationException("Skin authoring entry is incomplete.");
                var bonuses=new Dictionary<CombatStat,GameNumber>();
                foreach(var bonus in entry.bonuses)
                {
                    if(bonus==null||double.IsNaN(bonus.percent)||double.IsInfinity(bonus.percent)||bonus.percent<0)
                        throw new InvalidOperationException("Skin percentage must be a finite nonnegative value.");
                    bonuses.Add(bonus.target,ResetRules.FromDouble(bonus.percent).Multiply(GameNumber.Create(1,-2)));
                }
                compiled.Add(new SkinBonusDefinition(new ContentId(entry.id),bonuses));
            }
            ContentId Optional(string id)=>string.IsNullOrEmpty(id)?default:new ContentId(id);
            return new SkinBonusCatalog(compiled,Optional(bossFourSkinId),
                Optional(campaignFinalSkinId),Optional(endless500SkinId));
        }
    }
}
