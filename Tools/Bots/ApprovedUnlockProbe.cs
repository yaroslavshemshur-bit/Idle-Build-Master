using System.Text.Json;
using IBM.Application;
using IBM.Domain;

namespace Bots;

// Late-game equipment, stages and budgets are isolated fixtures. Every recorded grant is
// made by the production gate, while the qualifying profile does not own the target power.
internal sealed class ApprovedUnlockProbe
{
    private readonly Engine engine;
    private readonly Dictionary<string, string> evidence = new(StringComparer.Ordinal);
    private readonly List<object> recovery = new();
    private readonly Dictionary<string,ItemInstanceState> named = new(StringComparer.Ordinal);
    private ApprovedUnlockProbe(string root) { engine = new Engine(root); }

    public static int Run(string root)
    {
        var lab = new ApprovedUnlockProbe(root);
        lab.Equipment();
        lab.BossHistory();
        lab.Recovery();
        lab.StatusEncounters();
        lab.RepeatedHealing();
        Console.WriteLine(JsonSerializer.Serialize(new { lab.engine.Content.MechanicalHash, lab.evidence, lab.recovery },Program.Json));
        return 0;
    }

    private void Observe(GameState state, string description)
    {
        foreach (var id in state.Account.UnlockedPowers)
            if (!state.Run.OwnedPowers.Contains(id)) evidence.TryAdd(id.Value,description);
    }

    private GameState Profile(ulong seed, params string[] partners)
    {
        var state = engine.Create(seed).CaptureAtSafePoint();
        foreach (var partner in partners)
        {
            state.Run.OwnedPowers.Add(new ContentId(partner));
            state.Account.UnlockedPowers.Add(new ContentId(partner));
        }
        state.Run.AutoPush = false;
        return state;
    }

    private static void Purchases(GameState state,long str,long vit,long agi,long dex)
    {
        var amounts = new[]{str,vit,agi,dex};
        for(int i=0;i<4;i++) state.Run.PurchasedStats[PrimaryStatProgression.Id((PrimaryStatKind)i)] = amounts[i];
    }

    private void Equip(GameState state,ItemInstanceState drop)
    {
        var item = drop.Copy();
        item.InstanceId = state.Run.NextItemSequence++;
        state.Run.Inventory.Add(item);
        state.Run.EquippedItems[engine.Content.Items[item.DefinitionId].Slot] = item.InstanceId;
    }

    private void Equipment()
    {
        var state = Profile(1);
        var rng = new Pcg32(821,13);
        var slots = new HashSet<string>();
        var unique = new HashSet<ContentId>();
        var rewards = engine.Rewards;
        int draws = 0;
        for(int pass=0;pass<40 && (slots.Count<4 || unique.Count<12 || !named.ContainsKey("amber-bough") || !named.ContainsKey("raider-blade"));pass++)
        foreach(var stage in engine.Content.Stages.Values.OrderBy(s=>s.Id))
        foreach(var id in stage.EncounterIds)
        {
            var items = rewards.Resolve(engine.Content.Encounters[id],state,rng).Items;
            draws++;
            foreach(var item in items)
            {
                item.SourceLocationId=stage.LocationId;
                if(CollectionRules.IsNamedItem(item.DefinitionId))
                {
                    named.TryAdd(item.DefinitionId.Value,item.Copy());
                    unique.Add(item.DefinitionId);
                }
                if(item.Rarity >= ItemRarity.Legendary && slots.Add(engine.Content.Items[item.DefinitionId].Slot))
                    Equip(state,item);
            }
            CollectionRules.Credit(state,stage,items);
            if(slots.Count>=4 && unique.Count>=8)
            {
                var result=engine.Restore(state);
                result.ObserveStatAchievements(engine.Achievements);
                Observe(result.CaptureAtSafePoint(),$"actual loot generator; {draws} authored encounter reward samples, {slots.Count} Legendary+ slots and {unique.Count} distinct named items; no powers equipped");
                if(named.ContainsKey("amber-bough") && named.ContainsKey("raider-blade")) break;
            }
        }
        Purchases(state,10000000,10000000,10000000,10000000);
        var session = engine.Restore(state);
        session.ObserveStatAchievements(engine.Achievements);
        Observe(session.CaptureAtSafePoint(),"isolated 10M purchased levels of each primary; no powers equipped");
    }

    private GameState Fight(GameState input,string stageId,int seconds,string label, int clears=0, bool buyAfterRevive=false, bool buyAfterStatus=false)
    {
        var state=input.Copy();
        var stage=new ContentId(stageId);
        state.Run.SelectedStageId=stage;
        state.Account.DiscoveredStages.Add(stage);
        state.Combat=new CombatState {Time=state.Combat.Time};
        if(clears>0)state.Run.StageRequiredClears[stage]=clears;
        var session=engine.Restore(state);
        var loop=engine.Loop(session,1000);
        bool recoveryTrial = buyAfterRevive; bool sawDown = false; string commandResult = "";
        for(int step=0;step<seconds*4;step++)
        {
            loop.Advance(SimDuration.FromSeconds(.25));
            state=session.CaptureAtSafePoint();
            sawDown |= state.Combat.Actors.Exists(a=>a.IsHero && a.Life==ActorLifeState.Downed);
            foreach(var id in state.Account.UnlockedPowers)
                if(!input.Account.UnlockedPowers.Contains(id) && !state.Run.OwnedPowers.Contains(id)) evidence.TryAdd(id.Value,label);
            if ((buyAfterRevive && state.Combat.Revived || buyAfterStatus && state.Combat.Actors.Exists(a=>a.InterruptedBuff)) && state.Run.Exp.CompareTo(GameNumber.FromInt64(1000000))>0)
            {
                var change=engine.Transition();
                foreach(var primary in new[]{PrimaryStatKind.Dexterity,PrimaryStatKind.Strength})
                {
                    var cmd = new BuyStatUpgradeCommand("finish-"+primary,session.ReadView().Revision,primary,100000);
                    var result = session.Execute(cmd,change,engine.Balance,change);
                    commandResult += result.Status+"/"+result.Reason+" ";
                }
                buyAfterRevive=false;buyAfterStatus=false;
            }
            if(state.Run.CompletedStages.Contains(stage) || state.Combat.EncounterRewardClaimed && !state.Combat.Active)break;
        }
        if (recoveryTrial) recovery.Add(new{stageId,sawDown,state.Combat.Revived,state.Combat.RevivedWeakened,state.Combat.Active,commandResult,won=state.Run.CompletedStages.Contains(stage)});
        return session.CaptureAtSafePoint();
    }

    private void BossHistory()
    {
        var state=Profile(3,"P005","P009","P022");
        Purchases(state,25000000,25000000,25000000,25000000);
        state.Run.Exp=GameNumber.Parse("1","35");
        if(named.TryGetValue("raider-blade",out var blade))Equip(state,blade);
        foreach(int location in new[]{1,2,3})
            state=Fight(state,$"location-{location:00}.boss",45,"three separate authored bosses; same equipped weapon, high Accuracy and funded wallet");
        if(named.TryGetValue("amber-bough",out var bough))
        {
            var next=Profile(4,"P005","P009","P022");
            next=new GameState(state.Account.Copy(),new RunState("other-run",engine.Content.StartingStageId),new CombatState(),engine.Versions,SessionRandomState.Create(4),next.Offline);
            Purchases(next,25000000,25000000,25000000,25000000);
            Equip(next,bough);
            Fight(next,"location-02.boss",45,"same armored boss across two isolated run IDs with distinct named weapon drops");
        }
        var stuns=Profile(15,"P005","P022","P002");
        Purchases(stuns,0,1000000,10000,500);
        foreach(int location in new[]{1,2,3})
            stuns=Fight(stuns,$"location-{location:00}.boss",60,"three authored bosses with P005 stuns and independent hero attacks");
    }

    private void Recovery()
    {
        foreach(int seed in new[]{1,2,3,4})
        {
            foreach(string stage in new[]{"location-01.boss","location-01.stage-05"})
            {
                var state=Profile((ulong)seed);
                state.Run.Exp=GameNumber.Parse("1","35");
                state=Fight(state,stage,70,"real downing and recovery; funded stat purchases after revival; "+stage,
                    clears:stage.EndsWith("05",StringComparison.Ordinal)?9:0,buyAfterRevive:true);
            }
        }
    }

    private void RepeatedHealing()
    {
        foreach (var (boss,purchases) in new[]{(1,2L),(1,15L),(2,60L),(2,300L)})
        {
            var state=Profile(22,"P022","P023");
            Purchases(state,0,purchases,3,3);
            for(int i=0;i<6;i++)
            {
                state=Fight(state,$"location-{boss:00}.boss",90,"actual regeneration and on-hit healing over repeated encounters in a run");
                if (evidence.ContainsKey("N20")) return;
                if (state.Run.CompletedStages.Contains(new ContentId($"location-{boss:00}.boss"))) break;
            }
        }
    }

    private void StatusEncounters()
    {
        var buffs=Profile(11,"N64","N63","P013","P022");
        Purchases(buffs,100,2000,1000,100);
        buffs=Fight(buffs,"location-01.stage-01",25,"normal kills for timed victory charges");
        Fight(buffs,"location-01.boss",30,"timed VIT from ordinary kills, duel tempo and P013 after taking an actual boss hit");
        var interruptions=Profile(14,"P005","P022");
        Purchases(interruptions,0,5000,500,20);
        foreach(string stage in new[]{"location-01.stage-02","location-01.stage-04","location-02.stage-01","location-02.stage-02"})
            interruptions=Fight(interruptions,stage,60,"actual P005 stun against distinct enemies using their authored focus buff",9);
        foreach(int level in new[]{10,100,1000})
        {
            var relays=Profile(13,"P016","N02","N30","N51","N62","P022");
            Purchases(relays,level,level*20,level*3,level);
            foreach(string stage in new[]{"location-01.stage-06","location-02.stage-06","location-03.stage-06"})
                Fight(relays,stage,45,"multiple real enemies with P016, breach, silence and poison",9);
        }
    }
}
