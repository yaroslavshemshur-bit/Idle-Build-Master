using System;
using System.Collections.Generic;
using IBM.Application;
using IBM.Domain;
using UnityEngine;

namespace IBM.Authoring
{
    [CreateAssetMenu(menuName="IBM/Collections/Balance")]
    public sealed class CollectionTuningAsset : ScriptableObject
    {
        [Serializable] public sealed class Tier
        {
            public long threshold;
            public long secondaryThreshold;
            public CollectionBonus bonus;
            public int percent;
            public long crystals;
        }
        [Serializable] public sealed class Track { public string id; public Tier[] tiers; }
        public int rulesVersion=5;
        public Track[] tracks=Array.Empty<Track>();
        public void Apply()
        {
            if(rulesVersion!=CollectionRules.Version||tracks.Length!=CollectionRules.All.Count-1)
                throw new InvalidOperationException("Collection tuning version/count mismatch.");
            var definitions=new List<CollectionDefinition>();var ids=new HashSet<string>();
            foreach(var track in tracks)
            {
                var old=CollectionRules.Find(track.id);
                if(old==null||!ids.Add(track.id)||track.tiers==null||track.tiers.Length!=old.Thresholds.Count)
                    throw new InvalidOperationException("Invalid collection tuning track: "+track.id);
                var thresholds=new long[track.tiers.Length];var secondary=old.SecondaryThresholds==null?null:new long[thresholds.Length];
                for(int i=0;i<thresholds.Length;i++)
                {
                    var t=track.tiers[i];thresholds[i]=t.threshold;
                    if(t.threshold<=0||i>0&&t.threshold<=thresholds[i-1]||t.percent<0||t.crystals<0||
                        !Enum.IsDefined(typeof(CollectionBonus),t.bonus)||t.bonus!=old.Rewards[i].Bonus||
                        t.bonus!=CollectionBonus.Crystals&&t.crystals!=0||t.bonus==CollectionBonus.Crystals&&t.percent!=0||
                        (t.bonus==CollectionBonus.PortableEquip||t.bonus==CollectionBonus.CarrySlot||t.bonus==CollectionBonus.PowerUnlock)&&t.percent!=0)
                        throw new InvalidOperationException("Invalid collection tuning tier: "+track.id);
                    if(secondary!=null){secondary[i]=t.secondaryThreshold;if(secondary[i]<=0||i>0&&secondary[i]<=secondary[i-1])throw new InvalidOperationException("Invalid secondary threshold.");}
                    else if(t.secondaryThreshold!=0)throw new InvalidOperationException("Unexpected compound threshold.");
                }
                var d=new CollectionDefinition(old.Id,old.ItemId,old.SourceStageId,old.Bonus,100,thresholds){Section=old.Section,Offline=old.Offline,SecondaryThresholds=secondary};
                for(int i=0;i<thresholds.Length;i++)
                {
                    var t=track.tiers[i];
                    d=d.WithReward(i+1,new CollectionTierReward(t.bonus,1+t.percent/100d,GameNumber.Create(checked(100L+t.percent),-2),t.crystals));
                }
                definitions.Add(d);
            }
            definitions.Add(CollectionRules.Find(CollectionRules.BossEggTrackId));
            CollectionRules.Configure(definitions);
        }
    }
}
