using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IBM.Application;
using IBM.Domain;
namespace Bots;

// Read-only save inspection; counterfactuals reset combat, never overwrite the input profile.
internal static class OwnerLatestProbe
{
    internal static int Run(string root, string path, bool extra=false, bool items=false)
    {
        using var envelope=JsonDocument.Parse(File.ReadAllText(path));
        string payload=envelope.RootElement.GetProperty("payloadJson").GetString();
        if(!Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload))).Equals(envelope.RootElement.GetProperty("payloadChecksum").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Checksum");
        var source=JsonSerializer.Deserialize<GameSnapshotDto>(payload,Program.Json);
        var engine=new Engine(root);
        var original=source.ToState(engine.Content,engine.Versions);
        var provider=new CatalogHeroStatSnapshotProvider(engine.Content,engine.Balance);
        object Stats(GameState s) {var d=provider.Resolve(s);return new {primary=Enum.GetValues<PrimaryStatKind>().ToDictionary(x=>x.ToString(),x=>provider.ResolvePrimary(s.Run,s.Combat,x,s.Account).ToBoundedDouble()),min=d.MinDamage.ToBoundedDouble(),max=d.MaxDamage.ToBoundedDouble(),hp=d.MaxHp.ToBoundedDouble(),block=d.Block.ToBoundedDouble(),accuracy=d.Accuracy.ToBoundedDouble(),evasion=d.Evasion.ToBoundedDouble(),aps=d.AttacksPerSecond};}
        var rows=new List<object>();
        var variants=new[]{"full","no-powers","no-gear","no-reset-stats","purchases-10pct","purchases-1pct","only-P013","without-P013-N44","without-P013-N68"}.Concat(source.ownedPowers.Select(x=>"without-"+x));
        if(extra)variants=new[]{"without-P001-P013","without-P002-P015","without-P003-N07-N68","only:P001+P002+P003+P009+P015+N66","only:P001+P015+N66","only:P003+N07+N68+N66","only:P013+P015+N66","no-shop"};
        if(items)variants=new[]{"no-accessory","no-weapon","without-P002-P013","without-P002-P013-N66"};
        foreach(string variant in variants)
        foreach(int location in variant is "full" or "no-powers" or "no-reset-stats" or "purchases-10pct" or "purchases-1pct"?Enumerable.Range(4,5):new[]{8})
        foreach(ulong seed in new ulong[]{1,2,3})
        {
            var state=original.Copy();
            var boss=new ContentId($"location-{location:00}.boss");
            state.Run.SelectedStageId=boss;state.Run.AutoPush=false;
            state.Run.CompletedStages.Remove(boss);state.Run.CompletedStageOrder.Remove(boss);
            state.Combat=new CombatState();state.Random=SessionRandomState.Create(seed);
            if(variant=="no-powers")state.Run.OwnedPowers.Clear();
            else if(variant.StartsWith("only:")){state.Run.OwnedPowers.Clear();foreach(string id in variant[5..].Split('+'))state.Run.OwnedPowers.Add(new ContentId(id));}
            else if(variant=="only-P013") {state.Run.OwnedPowers.Clear();state.Run.OwnedPowers.Add(new ContentId("P013"));}
            else if(variant.StartsWith("without-"))foreach(string id in variant[8..].Split('-'))state.Run.OwnedPowers.Remove(new ContentId(id));
            if(variant=="no-gear")state.Run.EquippedItems.Clear();
            if(variant=="no-accessory")state.Run.EquippedItems.Remove("Accessory");
            if(variant=="no-weapon")state.Run.EquippedItems.Remove("Weapon");
            if(variant=="no-shop"){state.Account.Shop.Strength=0;state.Account.Shop.Agility=0;state.Account.Shop.Vitality=0;state.Account.Shop.Dexterity=0;}
            if(variant=="no-reset-stats")foreach(string id in new[]{"str","vit","agi","dex","amp.str","amp.vit","amp.agi","amp.dex"})state.Account.ResetUpgrades.Remove(new ContentId(id));
            if(variant.StartsWith("purchases-"))foreach(var key in state.Run.PurchasedStats.Keys.ToArray())state.Run.PurchasedStats[key]/=variant=="purchases-10pct"?10:100;
            object initial=Stats(state);var session=engine.Restore(state);var loop=engine.Loop(session,1000);
            int downs=0,hits=0,attempts=0;double damage=0,peakStr=0;int steps=0;bool won=false;string error=null;
            try{
                for(;steps<1200;steps++){
                    var r=loop.Advance(new SimDuration(250000));
                    if(r?.HeroWasDowned==true)downs++;
                    if(r!=null)foreach(var a in r.Attacks)if(a.AttackerId==1){attempts++;if(a.Result.Hit){hits++;damage+=a.Result.Damage.ActualHpLost.ToBoundedDouble();}}
                    var s=session.CaptureAtSafePoint();peakStr=Math.Max(peakStr,provider.ResolvePrimary(s.Run,s.Combat,PrimaryStatKind.Strength,s.Account).ToBoundedDouble());
                    if(s.Run.CompletedStages.Contains(boss)){won=true;steps++;break;}
                }
            }catch(Exception ex){error=ex.ToString();}
            var final=session.CaptureAtSafePoint();var enemies=final.Combat.Actors.Where(a=>!a.IsHero).ToArray();
            rows.Add(new{variant,location,seed,seconds=steps*.25,won,downs,hits,attempts,damage,peakStr,initial,enemyHp=enemies.Sum(a=>a.Hp.ToBoundedDouble()),enemyMax=enemies.Sum(a=>a.MaxHp.ToBoundedDouble()),error});
        }
        var milestones=engine.Content.Locations.Values.SelectMany(l=>l.Milestones.Where(m=>m.Kind==ProgressMilestoneKind.PowerChoice).Select(m=>new{location=l.Id.Value,id=m.Id.Value,point=m.Point}));
        var economy=new {resetQuote=ResetRules.Reward(original).ToString(),resetExp=ResetRules.ExpFactor(original.Account).ToBoundedDouble(),depthExp=ProgressExpRules.Factor(original.Account).ToBoundedDouble(),collectionExp=CollectionRules.FactorNumber(original.Account,CollectionBonus.Exp).ToBoundedDouble(),collectionReset=CollectionRules.FactorNumber(original.Account,CollectionBonus.Reset).ToBoundedDouble()};
        Console.WriteLine(JsonSerializer.Serialize(new{catalog=engine.Content.MechanicalHash,sourceCatalog=source.mechanicalHash,hashes=engine.Hashes,economy,milestones,rows},Program.Json));
        return 0;
    }
}
