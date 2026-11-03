using System.Text.Json;
using IBM.Application;
using IBM.Domain;

namespace Bots;

// Bounded, synthetic but save-valid late-boss comparison. No Unity dependency.
internal static class LateWorldProbe
{
    private sealed class FixedDraw : IRandomStream
    {
        public uint NextUInt32()=>0;
        public uint NextBounded(uint bound)=>0;
        public double NextUnitDouble()=>0.5;
    }
    internal static int Run(string root)
    {
        var engine=new Engine(root);
        var results=new List<object>();
        var builds=new[]{
            (Name:"strength",Stat:PrimaryStatKind.Strength,Item:"raider-blade"),
            (Name:"accuracy",Stat:PrimaryStatKind.Dexterity,Item:"scout-charm"),
            (Name:"defense",Stat:PrimaryStatKind.Vitality,Item:"warden-heart")
        };
        foreach(int loc in Enumerable.Range(4,5))
        foreach(var build in builds)
        foreach(long budget in new[]{100000L,1000000L,100000000L,10000000000L})
        {
            var boss=new ContentId($"location-{loc:00}.boss");
            var state=engine.Create((ulong)(1000+loc)).CaptureAtSafePoint();
            state.Run.SelectedStageId=boss;
            state.Run.AutoPush=false;
            for(int l=1;l<=loc;l++)
            {
                var location=engine.Content.Locations[new ContentId($"location-{l:00}")];
                foreach(var stageId in location.StageIds)
                {
                    var stage=engine.Content.Stages[stageId];
                    if(l==loc&&stage.IsBossStage)continue;
                    state.Run.CompletedStages.Add(stageId);
                    state.Run.CompletedStageOrder.Add(stageId);
                    state.Account.DiscoveredStages.Add(stageId);
                    if(stage.IsBossStage)state.Account.DefeatedBosses.Add(stageId);
                    else {state.Run.StageRequiredClears[stageId]=10;state.Run.StageEncounterRequirements[stageId]=10;}
                }
            }
            state.Account.DiscoveredStages.Add(boss);
            state.Run.HighestResetDepth=loc*70;
            state.Account.HighestResetDepth=loc*70;
            state.Account.ProgressExpTier=loc*7;
            foreach(var stat in Enum.GetValues<PrimaryStatKind>())
                state.Run.PurchasedStats[PrimaryStatProgression.Id(stat)]=stat==build.Stat?budget:budget/4;
            string itemId=build.Name=="strength"&&loc>=7?"sunstone-edge":
                build.Name=="accuracy"&&loc>=5?"amber-bough":
                build.Name=="defense"&&loc>=8?"ruin-helm":
                build.Name=="defense"&&loc>=6?"frostguard":build.Item;
            var definition=engine.Content.Items[new ContentId(itemId)];
            int sourceLocation=itemId switch {"raider-blade" or "scout-charm"=>3,"warden-heart"=>4,
                "amber-bough"=>5,"frostguard"=>6,"sunstone-edge"=>7,"ruin-helm"=>8,_=>throw new InvalidOperationException(itemId)};
            int sourceBand=itemId is "raider-blade" or "ruin-helm"?2:1;
            int sourceLevel=sourceBand==1?70*(sourceLocation-1)+35:70*sourceLocation;
            var roll=new RewardRollDefinition(new ContentId($"location-{sourceLocation:00}.named-{sourceBand}"),1,1,sourceLevel,true,new double[]{0,0,1,0,0,0});
            var gear=new ProceduralGearGenerator(engine.Content,engine.Balance).Generate(definition.Id,roll,new FixedDraw());
            gear.InstanceId=1;gear.SourceLocationId=new ContentId($"location-{sourceLocation:00}");
            state.Run.Inventory.Add(gear);state.Run.EquippedItems[definition.Slot]=1;state.Run.NextItemSequence=2;
            var snapshot=GameSnapshotDto.FromState(state,engine.Content.MechanicalHash);
            var json=JsonSerializer.Serialize(snapshot,Program.Json);
            var restored=JsonSerializer.Deserialize<GameSnapshotDto>(json,Program.Json).ToState(engine.Content,engine.Versions);
            var session=engine.Restore(restored);var loop=engine.Loop(session,1000);
            int downings=0, steps=0;string error=null;
            for(;steps<300;steps++)
            {
                try {var result=loop.Advance(SimDuration.FromSeconds(1));if(result?.HeroWasDowned==true)downings++;}
                catch(Exception e){error=e.GetType().Name+": "+e.Message;break;}
                if(session.CaptureAtSafePoint().Run.CompletedStages.Contains(boss))break;
            }
            var final=session.CaptureAtSafePoint();
            var hero=final.Combat.Actors.FirstOrDefault(a=>a.IsHero);
            var enemy=final.Combat.Actors.FirstOrDefault(a=>!a.IsHero);
            bool savedAfter=false;
            string saveError=null;
            try
            {
                var finalDto=GameSnapshotDto.FromState(final,engine.Content.MechanicalHash);
                var finalJson=JsonSerializer.Serialize(finalDto,Program.Json);
                var roundtrip=JsonSerializer.Deserialize<GameSnapshotDto>(finalJson,Program.Json).ToState(engine.Content,engine.Versions);
                savedAfter=roundtrip.Run.HighestResetDepth==final.Run.HighestResetDepth&&
                    roundtrip.Account.ProgressExpTier==final.Account.ProgressExpTier;
            }
            catch(Exception e){saveError=e.GetType().Name+": "+e.Message;}
            results.Add(new {location=loc,build=build.Name,item=itemId,purchases=budget,rarity=gear.Rarity.ToString(),
                affixes=gear.AffixIds.Select(x=>x.Value).ToArray(),cleared=final.Run.CompletedStages.Contains(boss),
                seconds=Math.Min(steps+1,300),downings,heroHp=hero?.Hp.ToString(),enemyHp=enemy?.Hp.ToString(),
                depth=final.Run.HighestResetDepth,progressTier=final.Account.ProgressExpTier,savedAfter,saveError,error});
        }
        Console.WriteLine(JsonSerializer.Serialize(results,Program.Json));
        return 0;
    }
}
