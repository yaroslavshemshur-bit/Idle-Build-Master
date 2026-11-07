using IBM.Analytics;
using IBM.Application;
using IBM.Application.Telemetry;
using IBM.Domain;

namespace AnalyticsChecks;

// Deliberately detailed test-only observer. It neither aggregates nor drives the game.
internal sealed class LocalOracle:IGameTelemetryObserver
{
    public readonly List<string[]> Offers=new();
    public readonly List<string> Choices=new();
    public readonly List<string> GearDecisions=new();
    public readonly HashSet<string> Claims=new();
    public readonly HashSet<string> Earned=new();
    public readonly Dictionary<string,long> Purchased=new();
    public readonly Dictionary<string,GameNumber> Costs=new();
    public readonly Dictionary<string,string> EndWallets=new();
    public long RawCommittedBatches,HeroAttackAttempts,BossWins,Resets;
    public long CampaignDowns,CampaignRevives,BossDowns,BossRevives,EndlessDowns,EndlessClears;
    public double BossRecoveryTotal,BossRecoveryMax;
    long? lastDownSim;
    public void OnCommitted(in GameFactBatch b)
    {
        RawCommittedBatches++;HeroAttackAttempts+=b.Combat.Attempts;
        if(b.Kind==GameFactKind.EncounterClear&&b.Before.Endless)EndlessClears++;
        if(b.Kind==GameFactKind.CombatStep)
        {
            if(b.Combat.Life?.Count>0)
                foreach(var life in b.Combat.Life)ObserveLife(b.Before,life.Down,life.SimMicroseconds);
            else if(b.Before.Downed!=b.After.Downed)
                ObserveLife(b.Before,b.After.Downed,b.After.SimMicroseconds);
        }
        if(b.Kind==GameFactKind.PowerOffer)Offers.Add(b.After.Options.ToArray());
        if(b.Command is ChoosePowerCommand choice)Choices.Add(choice.PowerId.Value);
        if(b.Command is ResolveEquipmentCommand decision)GearDecisions.Add(decision.Sell?"sell":"equip");
        if(b.Command is EquipItemCommand)GearDecisions.Add("equip");
        if(b.Command is BuyStatUpgradeCommand buy)
        {
            string key=b.Before.Run+"/"+PrimaryStatProgression.Id(buy.Stat).Value;
            Purchased.TryGetValue(key,out long n);Purchased[key]=n+buy.Count;
            Costs.TryGetValue(key,out var cost);Costs[key]=cost.Add(b.Cost);
        }
        foreach(var current in b.After.Collections)
        {
            var previous=b.Before.Collections.First(x=>x.Id==current.Id);
            for(int tier=previous.Claimed+1;tier<=current.Claimed;tier++)Claims.Add(current.Id+"/"+tier);
            for(int tier=previous.Earned+1;tier<=current.Earned;tier++)Earned.Add(current.Id+"/"+tier);
        }
        if(b.Kind==GameFactKind.EncounterClear&&b.Before.Boss)BossWins++;
        if(b.Before.Run!=b.After.Run)
        {
            Resets++;EndWallets[b.Before.Run+"/EXP"]="0e0";EndWallets[b.Before.Run+"/RP"]=NumberEncoding.Encode(b.After.Rp);
            EndWallets[b.Before.Run+"/diamonds"]=NumberEncoding.Encode(GameNumber.FromInt64(b.After.Diamonds));
        }
        EndWallets[b.After.Run+"/EXP"]=NumberEncoding.Encode(b.After.Exp);
        EndWallets[b.After.Run+"/RP"]=NumberEncoding.Encode(b.After.Rp);
        EndWallets[b.After.Run+"/diamonds"]=NumberEncoding.Encode(GameNumber.FromInt64(b.After.Diamonds));
    }
    void ObserveLife(TelemetryFrame frame,bool down,long sim)
    {
        if(frame.Endless){if(down)EndlessDowns++;return;}
        if(down)
        {
            lastDownSim=sim;
            if(frame.Boss)BossDowns++;else CampaignDowns++;
        }
        else
        {
            if(frame.Boss)
            {
                BossRevives++;
                if(lastDownSim.HasValue)
                {
                    double recovery=Math.Max(0,(sim-lastDownSim.Value)/1_000_000d);
                    BossRecoveryTotal+=recovery;BossRecoveryMax=Math.Max(BossRecoveryMax,recovery);
                }
            }
            else CampaignRevives++;
            lastDownSim=null;
        }
    }
    public void Verify(IReadOnlyList<AnalyticsEnvelope> events)
    {
        void Equal(bool value,string label){if(!value)throw new Exception("Oracle mismatch: "+label);}
        var offers=events.Where(x=>x.Name=="power_offer"&&(double)x.Values["generated_active_s"]>=0).ToArray();
        Equal(Offers.Count==offers.Length,"offer count");
        for(int i=0;i<Offers.Count;i++)Equal(Offers[i].SequenceEqual(((string)offers[i].Values["options"]).Split('|')),"all offer options");
        Equal(Choices.SequenceEqual(events.Where(x=>x.Name=="power_choice").Select(x=>(string)x.Values["power_id"])),"choices");
        Equal(GearDecisions.SequenceEqual(events.Where(x=>x.Name=="gear_decision").Select(x=>(string)x.Values["action"])),"gear decisions");
        foreach(var group in events.Where(x=>x.Name=="stat_buy_slice").GroupBy(x=>(string)x.Values["run_id"]+"/"+(string)x.Values["stat_id"]))
        {
            Equal(Purchased[group.Key]==group.Sum(x=>(long)x.Values["bought"]),"purchase counts");
            var cost=GameNumber.Zero;foreach(var row in group)cost=cost.Add(NumberEncoding.Decode((string)row.Values["exp_cost"]));
            Equal(Costs[group.Key]==cost,"purchase costs");
        }
        Equal(Claims.SetEquals(events.Where(x=>x.Name=="collection_claim").Select(x=>(string)x.Values["collection_id"]+"/"+(long)x.Values["tier"])),"claimed tiers");
        Equal(Earned.SetEquals(events.Where(x=>x.Name=="collection_earned").Select(x=>(string)x.Values["collection_id"]+"/"+(long)x.Values["tier"])),"earned tiers");
        Equal(BossWins==events.Count(x=>x.Name=="boss_exit"&&(string)x.Values["result"]=="win"),"boss wins");
        Equal(Resets==events.Count(x=>x.Name=="reset_commit"),"reset commits");
        foreach(var group in events.Where(x=>x.Name=="wallet_slice").GroupBy(x=>(string)x.Values["run_id"]+"/"+(string)x.Values["currency"]))
            if(EndWallets.TryGetValue(group.Key,out var expected))Equal((string)group.Last().Values["after"]==expected,"final wallet "+group.Key);
    }
}
internal sealed class OracleFanout:IGameTelemetryObserver
{
    readonly LocalOracle oracle;readonly AnalyticsManager manager;
    public OracleFanout(LocalOracle oracle,AnalyticsManager manager){this.oracle=oracle;this.manager=manager;}
    public void OnCommitted(in GameFactBatch batch){oracle.OnCommitted(in batch);manager.OnCommitted(in batch);}
}
