using System;
using System.IO;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;

namespace IBM.Tests.EditMode
{
    // Editor test assembly only. Explicitly provisioned visual fixtures, never natural progression evidence.
    public static class CE16ShowcaseProfiles
    {
        public static string Create(string variant)
        {
            if(variant!="boss2"&&variant!="boss3"&&variant!="boss4"&&variant!="swarm")throw new ArgumentException("Unknown showcase variant.");
            int location=variant=="swarm"?4:int.Parse(variant.Substring(4));
            var f=new CE12Fixture();var state=f.BossReady(location,false);
            state.Account.UnlockedPowers.UnionWith(f.Catalog.Powers.Keys);
            state.Account.DiscoveredStages.UnionWith(f.Catalog.Stages.Keys);
            foreach(var id in new[]{"C005","C006","C007","C008"})state.Account.CollectionCounters[new ContentId(id)]=1;
            // Keep the actor alive long enough to inspect without destroying the boss.
            state.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Vitality)]=1000000000;
            if(variant=="swarm")
            {
                state.Run.OwnedPowers.UnionWith(new[]{new ContentId("P013"),new ContentId("P016"),new ContentId("P020"),new ContentId("P021")});
                var stage=f.Catalog.Stages.Values.First(s=>s.LocationId==new ContentId("location-04")&&!s.IsBossStage&&f.Catalog.Encounters[s.EncounterIds[0]].EnemyIds.Count==6);
                CE12Fixture.Set(state.Run,"SelectedStageId",stage.Id);
                state.Run.CompletedStages.Remove(stage.Id);state.Run.CompletedStageOrder.Remove(stage.Id);
                state.Run.StageRequiredClears[stage.Id]=0;state.Run.StageEncounterRequirements[stage.Id]=stage.BaseRequiredEncounters;
            }
            ulong sequence=1;
            foreach(var id in new[]{"quarry-sigil","warden-heart"})
            {
                var definition=f.Catalog.Items[new ContentId(id)];
                var item=new ItemInstanceState{InstanceId=sequence++,DefinitionId=definition.Id,ItemLevel=80,Procedural=false,Rarity=ItemRarity.None,AffixIds=Array.Empty<ContentId>(),SourceLocationId=new ContentId(id=="quarry-sigil"?"location-02":"location-04")};
                state.Run.Inventory.Add(item);state.Run.EquippedItems[definition.Slot]=item.InstanceId;
            }
            state.Run.NextItemSequence=sequence;
            f.Prepare(state);
            // Validate the exact bytes before creating any directory.
            byte[] bytes=f.Encode(state);f.Binding.Codec.Decode(bytes,f.Catalog,f.Versions);
            string path=Path.Combine(Path.GetTempPath(),"IBM-CE22-Showcase-"+variant+"-"+Guid.NewGuid().ToString("N"));
            new FileSaveStore(path).Commit(bytes);
            File.WriteAllText(Path.Combine(path,"CONTROLLED_VISUAL_FIXTURE.txt"),"CE16/CE22 "+variant+": explicitly supplied unlocks, high VIT, named items, and prerequisites. Not natural progression or balance evidence.");
            return path;
        }
    }
}
