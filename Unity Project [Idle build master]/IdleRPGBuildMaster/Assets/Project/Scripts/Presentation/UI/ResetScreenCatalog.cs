using System;
using System.Collections.Generic;
using UnityEngine;

namespace IBM.Presentation.UI
{
    [CreateAssetMenu(menuName="IBM/Presentation/Reset Screen Catalog")]
    public sealed class ResetScreenCatalog : ScriptableObject
    {
        [Serializable] public sealed class Icon { public string id;public Sprite sprite; }
        public HeroScreenCatalog shared;
        public Sprite points,locked,rowBackground,rewardBackground;
        public ResetUpgradeRowView rowPrefab;
        public Icon[] icons=Array.Empty<Icon>();
        public Color ink=new Color(.025f,.12f,.24f);
        public float padding=24,spacing=6,headerHeight=112,modeHeight=62,rowHeight=112,footerHeight=130;
        public Sprite IconFor(string id)
        {foreach(var entry in icons)if(entry.id==id)return entry.sprite;return null;}
    }

    // Immutable display snapshots. Quoted values, costs and availability come from the caller;
    // neither the view nor its batch selector calculates game rules or spends currency.
    public sealed class ResetQuoteData
    {
        public string Next { get; }
        public string Price { get; }
        public bool Available { get; }
        public bool Pending { get; }
        public ResetQuoteData(string next,string price,bool available=true,bool pending=false)
        {Next=next??"";Price=price??"";Available=available;Pending=pending;}
    }
    public sealed class ResetUpgradeData
    {
        public string Id { get; }
        public string NameKey { get; }
        public string DescriptionKey { get; }
        public string IconId { get; }
        public string Current { get; }
        public string ConditionKey { get; }
        public int Level { get; }
        public int Limit { get; }
        public bool IsMax { get; }
        public IReadOnlyList<ResetQuoteData> Quotes { get; }
        public ResetUpgradeData(string id,string nameKey,string descriptionKey,string iconId,int level,int limit,
            string current,IReadOnlyList<ResetQuoteData> quotes,string conditionKey=null,bool isMax=false)
        {
            if(string.IsNullOrWhiteSpace(id)||string.IsNullOrWhiteSpace(nameKey)||string.IsNullOrWhiteSpace(descriptionKey))throw new ArgumentException("Reset row needs stable display IDs.");
            if(level<0||limit<level)throw new ArgumentOutOfRangeException(nameof(level));
            if(quotes==null||quotes.Count!=3)throw new ArgumentException("Supply display quotes for 1, 10 and Max.");
            var copy=new ResetQuoteData[3];for(int i=0;i<3;i++)copy[i]=quotes[i]??throw new ArgumentException("Missing display quote.");
            Id=id;NameKey=nameKey;DescriptionKey=descriptionKey;IconId=iconId;Level=level;Limit=limit;
            Current=current??"";ConditionKey=conditionKey;IsMax=isMax;Quotes=Array.AsReadOnly(copy);
        }
    }
    public sealed class ResetPanelData
    {
        public string Balance { get; }
        public string Reward { get; }
        public bool CanPrepare { get; }
        public IReadOnlyList<ResetUpgradeData> Upgrades { get; }
        public ResetPanelData(string balance,string reward,IReadOnlyList<ResetUpgradeData> upgrades,bool canPrepare=true)
        {
            if(upgrades==null)throw new ArgumentNullException(nameof(upgrades));
            var copy=new ResetUpgradeData[upgrades.Count];var ids=new HashSet<string>(StringComparer.Ordinal);
            for(int i=0;i<copy.Length;i++){copy[i]=upgrades[i]??throw new ArgumentException("Null reset row.");if(!ids.Add(copy[i].Id))throw new ArgumentException("Duplicate reset row ID.");}
            Balance=balance??"";Reward=reward??"";Upgrades=Array.AsReadOnly(copy);CanPrepare=canPrepare;
        }
    }
}
