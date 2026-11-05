using IBM.Application;
using IBM.Domain;
using System.Text.Json;

namespace Bots;
internal static class CollectionChecks
{
    public static int Run(string root)
    {
        var e=new Engine(root);int checks=0;
        void Check(string message,bool ok){if(!ok)throw new InvalidOperationException(message);checks++;}
        ContentId Id(string s)=>new(s);
        GameState Fresh()=>e.Create(13).CaptureAtSafePoint();
        var a=Fresh().Account;
        Check("34 tracks including unchanged cashback",CollectionRules.All.Count==34);
        Check("500 direct diamonds",CollectionRules.All.Where(x=>x.Id!="C025").Sum(x=>x.Rewards.Sum(y=>y.Crystals))==500);
        Check("715 cashback",CollectionRules.Find("C025").Rewards.Sum(x=>x.Crystals)==715);
        foreach(var d in CollectionRules.All)a.CollectionClaims[Id(d.Id)]=d.Thresholds.Count;
        foreach(var pair in new Dictionary<CollectionBonus,double>{{CollectionBonus.Exp,3},{CollectionBonus.Strength,1.05},{CollectionBonus.Vitality,1.14},{CollectionBonus.Dexterity,1.07},{CollectionBonus.Agility,1.05},{CollectionBonus.Accuracy,1.08},{CollectionBonus.Block,1.07},{CollectionBonus.Regen,1.07},{CollectionBonus.Evasion,1.07},{CollectionBonus.MaxDamage,1.01},{CollectionBonus.Reset,1}})
            Check("additive cap "+pair.Key,Math.Abs(CollectionRules.Factor(a,pair.Key)-pair.Value)<1e-12);
        Check("exact EXP cap",CollectionRules.FactorNumber(a,CollectionBonus.Exp)==GameNumber.FromInt64(3));
        foreach(var d in CollectionRules.All)
        {
            Check("ascending thresholds "+d.Id,d.Thresholds.Zip(d.Thresholds.Skip(1),(x,y)=>x<y).All(x=>x));
            Check("one reward per tier "+d.Id,d.Rewards.Count==d.Thresholds.Count);
        }
        var state=Fresh();
        for(int loc=1;loc<=8;loc++)
        {
            var ordinary=e.Content.Stages[Id($"location-{loc:00}.stage-01")];
            CollectionRules.Credit(state,ordinary,Array.Empty<ItemInstanceState>(),15);
            Check("ordinary location "+loc,CollectionRules.Counter(state.Account,"W"+loc)==15);
            Check("first tier earned not applied "+loc,CollectionRules.Earned(state.Account,CollectionRules.Find("W"+loc))==1&&CollectionRules.Factor(state.Account,CollectionBonus.Exp)==1);
            CollectionRules.Credit(state,e.Content.Stages[Id($"location-{loc:00}.boss")],Array.Empty<ItemInstanceState>());
            Check("boss excluded from ordinary "+loc,CollectionRules.Counter(state.Account,"W"+loc)==15&&CollectionRules.Counter(state.Account,"B"+loc)==1);
        }
        // Threshold access, no free level and no premature unlock.
        state=Fresh();state.Account.CollectionCounters[Id("E1")]=99;
        var session=e.Restore(state);
        CommandResult Claim(string op,string id,int tier)=>session.ExecutePersisted(new ClaimCollectionCommand(op,session.ReadView().Revision,id,tier),_=>{},e.Balance,e.Transition(),e.Transition());
        Check("tier ordering rejects skip",Claim("skip","E1",2).Status==CommandStatus.Rejected);
        Check("first tier",Claim("first","E1",1).Status==CommandStatus.Applied);
        Check("duplicate not re-awarded",Claim("first","E1",1).Status==CommandStatus.AlreadyApplied);
        Check("second tier",Claim("second","E1",2).Status==CommandStatus.Applied);
        Check("carry unavailable at 99",!session.PortableEquipUnlocked&&Claim("early","E1",3).Status==CommandStatus.Rejected);
        state=session.CaptureAtSafePoint();state.Account.CollectionCounters[Id("E1")]=100;session=e.Restore(state);
        Check("carry claim at 100",Claim("third","E1",3).Status==CommandStatus.Applied&&session.PortableEquipUnlocked);
        Check("no free carry purchase",ResetRules.Level(session.CaptureAtSafePoint().Account,"equipment")==0);
        // Compound goals: both counters, duplicates do not create discoveries.
        state=Fresh();var h=state.Account.CollectionHistory;
        h.NamedItems.UnionWith(CollectionRules.NamedItemIds.Take(2).Select(Id));h.NamedFinds=2;
        Check("compound blocks insufficient total",CollectionRules.Earned(state.Account,CollectionRules.Find("G2"))==0);
        h.NamedFinds=3;Check("compound first tier",CollectionRules.Earned(state.Account,CollectionRules.Find("G2"))==1);
        h.NamedFinds=70;Check("compound blocks insufficient diversity",CollectionRules.Earned(state.Account,CollectionRules.Find("G2"))==1);
        state.Account.UnlockedPowers.UnionWith(e.Content.Powers.Keys);
        Check("unlock alone gives no Atlas tier",CollectionRules.Earned(state.Account,CollectionRules.Find("P1"))==0);
        h.ChosenPowers.UnionWith(e.Content.Powers.Keys.Take(5));Check("Atlas both conditions",CollectionRules.Earned(state.Account,CollectionRules.Find("P1"))==1);
        h.ObserveFirstBoss(new[]{Id("P001"),Id("P002")});h.ObserveFirstBoss(new[]{Id("P002"),Id("P001")});
        Check("order not new build",h.Builds.Count==1);
        h.ObserveFirstBoss(new[]{Id("P001"),Id("P002"),Id("P003")});Check("one added power not new build",h.Builds.Count==1);
        h.ObserveFirstBoss(new[]{Id("P001"),Id("P003")});Check("replacement differs by two IDs",h.Builds.Count==2);
        var saved=CollectionHistoryDto.From(h).Restore(e.Content);Check("history roundtrip",saved.Builds.SequenceEqual(h.Builds)&&saved.NamedFinds==70&&saved.ChosenPowers.SetEquals(h.ChosenPowers));
        // Actual collection transaction includes all new diamond tracks exactly once.
        state=Fresh();foreach(var d in CollectionRules.All.Where(x=>x.SecondaryThresholds==null&&!new[]{"C025","P2","P3","P4"}.Contains(x.Id)))state.Account.CollectionCounters[Id(d.Id)]=d.Thresholds.Last();
        state.Account.UnlockedPowers.UnionWith(e.Content.Powers.Keys);state.Account.CollectionHistory.NamedItems.UnionWith(CollectionRules.NamedItemIds.Select(Id));state.Account.CollectionHistory.NamedFinds=70;
        state.Account.CollectionHistory.ChosenPowers.UnionWith(e.Content.Powers.Keys);state.Account.CollectionHistory.BossPowers.UnionWith(e.Content.Powers.Keys);
        foreach(var power in e.Content.Powers.Keys.Take(8))state.Account.CollectionHistory.ObserveFirstBoss(new[]{power});
        session=e.Restore(state);var all=new ClaimCollectionCommand("all",session.ReadView().Revision);
        Check("claim all",session.ExecutePersisted(all,_=>{},e.Balance,e.Transition(),e.Transition()).Status==CommandStatus.Applied);
        var complete=session.CaptureAtSafePoint();Check("500 direct + 150 existing milestone diamonds",complete.Account.Rewards.Balance==650);
        Check("no duplicate all reward",session.ExecutePersisted(all,_=>{},e.Balance,e.Transition(),e.Transition()).Status==CommandStatus.AlreadyApplied&&session.CaptureAtSafePoint().Account.Rewards.Balance==650);
        var dto=GameSnapshotDto.FromState(complete,e.Content.MechanicalHash);
        var json=JsonSerializer.Serialize(dto,Program.Compact);dto=JsonSerializer.Deserialize<GameSnapshotDto>(json,Program.Compact);
        var restored=dto.ToState(e.Content,e.Versions);
        Check("full save retains claims history and ledger",restored.Account.Rewards.Balance==650&&restored.Account.CollectionHistory.Builds.Count==8&&CollectionRules.FactorNumber(restored.Account,CollectionBonus.Exp)==GameNumber.FromInt64(3));
        dto.collectionRulesVersion=3;bool rejected=false;try{dto.ToState(e.Content,e.Versions);}catch(IncompatibleSaveException){rejected=true;}Check("old collection save rejected",rejected);
        // Named discovery still satisfies the existing power gates, independent of claiming G2.
        state=Fresh();state.Account.CollectionHistory.NamedItems.UnionWith(CollectionRules.NamedItemIds.Take(8).Select(Id));state.Account.CollectionHistory.NamedFinds=8;
        var eligible=e.Achievements.NewlyEligible(state);Check("relic power unlocks preserved",eligible.Contains(Id("N19"))&&eligible.Contains(Id("N66")));
        // Battle conditions have explicit failure controls and no offline evaluation.
        for(int index=1;index<=8;index++)
        {
            state=Fresh();var actors=new List<ActorState>{new(){IsHero=true,InstanceId=1,Hp=GameNumber.One,MaxHp=GameNumber.FromInt64(100),Life=ActorLifeState.Alive}};
            for(ulong i=2;i<=4;i++)actors.Add(new ActorState{InstanceId=i,ConnectedHits=1,Life=ActorLifeState.Dead});
            state.Combat=new CombatState(Id("test"),new SimTime(0),actors){Time=new SimTime(70000000),StartHp=GameNumber.FromInt64(100),Revived=index==7};
            var record=state.Combat.Collections;
            record.LowHpFinisher=index==2;record.HpLost=index==3?GameNumber.FromInt64(300):GameNumber.Zero;record.Dodges=index==4?10:0;record.Blocks=index==5?20:0;record.BestStreak=index==8?20:0;
            CollectionRules.Victory(state,e.Content.Stages[Id("location-01.boss")]);Check("combat achievement M"+index,CollectionRules.Counter(state.Account,"M"+index)==1);
            var copy=CollectionCombatDto.From(record).Restore(70000000);Check("combat record persisted "+index,copy.HpLost==record.HpLost&&copy.BestStreak==record.BestStreak);
        }
        state=Fresh();state.Combat.Time=new SimTime(100000000);state.Combat.Collections.DownedMicros=50000000;state.Combat.Collections.Died=true;state.Combat.Collections.HpLost=GameNumber.One;state.Combat.Collections.Dodges=10;
        CollectionRules.Victory(state,e.Content.Stages[Id("location-01.boss")]);Check("downed time not duel time",CollectionRules.Counter(state.Account,"M6")==0);Check("HP loss invalidates clean fight",CollectionRules.Counter(state.Account,"M4")==0);
        // Direct event observations distinguish block from barriers and ordinary hits from reactions.
        var hero=new ActorState{IsHero=true,InstanceId=1,Hp=GameNumber.FromInt64(5),MaxHp=GameNumber.FromInt64(100)};
        var enemy=new ActorState{InstanceId=2,Hp=GameNumber.FromInt64(100),MaxHp=GameNumber.FromInt64(100)};
        var hit=new BasicAttackResult(true,1,new DamageResolution(GameNumber.FromInt64(4),GameNumber.FromInt64(96),GameNumber.FromInt64(96),GameNumber.FromInt64(4),false),GameNumber.FromInt64(10));
        var cr=new CollectionCombatRecord();for(int i=0;i<20;i++)cr.Attack(hero,enemy,hit,true);
        Check("20 ordinary hits observed",cr.BestStreak==20);
        cr.Attack(hero,enemy,new BasicAttackResult(false,0,default),true);Check("miss resets streak",cr.Streak==0);
        cr=new CollectionCombatRecord();for(int i=0;i<20;i++)cr.Attack(hero,enemy,hit,false);Check("reactive hits do not advance streak",cr.BestStreak==0);
        for(int i=0;i<20;i++)cr.Attack(enemy,hero,hit,true);Check("20 blocked hits observed",cr.Blocks==20);
        cr=new CollectionCombatRecord();var shielded=new BasicAttackResult(true,1,new DamageResolution(GameNumber.FromInt64(10),GameNumber.FromInt64(5),GameNumber.FromInt64(5),GameNumber.Zero,false),GameNumber.FromInt64(10));
        cr.Attack(enemy,hero,shielded,true);Check("shield does not count as block",cr.Blocks==0);
        var fatal=new BasicAttackResult(true,1,new DamageResolution(GameNumber.FromInt64(4),GameNumber.Zero,GameNumber.Zero,GameNumber.FromInt64(4),false),GameNumber.FromInt64(10));
        cr.Attack(enemy,hero,fatal,true);Check("fatal hit not survived",cr.Blocks==0);
        cr.Attack(hero,enemy,fatal,true);Check("ordinary low HP finisher",cr.LowHpFinisher);
        var big=GameNumber.Parse("1234567890123456789012345678901234","300");cr.HpLost=big;
        Check("large HP loss lossless save",CollectionCombatDto.From(cr).Restore(0).HpLost==big);
        state=Fresh();state.Account.CollectionCounters[Id("W1")]=15;session=e.Restore(state);var unchanged=GameSnapshotDto.FromState(state,e.Content.MechanicalHash);
        unchanged.collectionTuningSignature="other";rejected=false;try{unchanged.ToState(e.Content,e.Versions);}catch(IncompatibleSaveException){rejected=true;}Check("changed tuning rejected",rejected);
        state=Fresh();state.Account.ResetUnlocked=true;state.Account.CollectionCounters[Id("W1")]=150;
        state.Account.CollectionHistory.NamedItems.Add(Id("quarry-sigil"));state.Account.CollectionHistory.NamedFinds=1;
        session=e.Restore(state);var allBefore=new ClaimCollectionCommand("before-reset",session.ReadView().Revision);
        session.ExecutePersisted(allBefore,_=>{},e.Balance,e.Transition(),e.Transition());
        var prep=session.ReadResetPreparation(e.Balance);var reset=new ConfirmResetCommand("reset-collections",session.ReadView().Revision,prep.RunId,prep.ContextId,[],"next-run",14,Engine.Epoch);
        Check("actual reset accepted",session.ExecutePersisted(reset,_=>{},e.Balance,e.Transition(),e.Transition()).Status==CommandStatus.Applied);
        var afterReset=session.CaptureAtSafePoint();Check("collection progress survives reset",CollectionRules.Counter(afterReset.Account,"W1")==150&&CollectionRules.Claimed(afterReset.Account,"W1")==2);
        Check("relic album survives reset",afterReset.Account.CollectionHistory.NamedItems.Contains(Id("quarry-sigil")));
        var stats=new CatalogHeroStatSnapshotProvider(e.Content,e.Balance);
        Check("collection STR enters stat graph",stats.ResolvePrimary(afterReset.Run,afterReset.Combat,PrimaryStatKind.Strength,afterReset.Account)==GameNumber.Create(101,-2));
        // Real loop + periodic reload exercises serialization and online hooks together.
        session=e.Create(29);var loop=e.Loop(session,10000);
        for(int i=0;i<30;i++)
        {
            loop.Advance(SimDuration.FromSeconds(1));
            var view=session.ReadView();var offer=session.CaptureAtSafePoint().Run.PendingPowerOffer;
            if(offer.Count>0)session.ExecutePersisted(new ChoosePowerCommand("choice-"+i,view.Revision,offer[0]),_=>{},e.Balance,e.Transition(),e.Transition());
            var current=session.CaptureAtSafePoint();session=e.Restore(GameSnapshotDto.FromState(current,e.Content.MechanicalHash).ToState(e.Content,e.Versions));loop=e.Loop(session,10000);
        }
        Check("real loop advances",session.CaptureAtSafePoint().Combat.Time.Microseconds>0);
        Console.WriteLine($"Collection v4 checks: {checks} passed. Production sources; no Unity Play/device acceptance.");return 0;
    }
}
