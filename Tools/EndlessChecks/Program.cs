using Bots;
using IBM.Application;
using IBM.Domain;
var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
var engine=new Engine(root);
int checks=0;
void Check(bool value,string name){if(!value)throw new Exception(name);checks++;}
GameState Fresh()=>engine.Create(42).CaptureAtSafePoint();
GameState Ready(int depth=1){
 var s=Fresh();
 s.Run.PendingPowerChoiceMilestones.Clear();s.Run.PendingPowerOffer.Clear();s.Run.ActivePowerOfferMilestoneId=default;
 foreach(var stage in engine.Content.Stages.Values.Where(x=>x.LocationId!=EndlessContent.LocationId)){
  s.Run.CompletedStages.Add(stage.Id);s.Run.CompletedStageOrder.Add(stage.Id);
  s.Account.DiscoveredStages.Add(stage.Id);
  if(stage.IsBossStage)s.Account.DefeatedBosses.Add(stage.Id);
  else s.Run.StageRequiredClears[stage.Id]=StageTraversal.Required(s.Run,stage,s.Account);
 }
 s.Run.HighestResetDepth=560;s.Run.SelectedStageId=EndlessContent.StageId;
 s.Account.DiscoveredStages.Add(EndlessContent.StageId);
 s.Run.EndlessLevel=depth;s.Run.EndlessCleared=depth-1;s.Account.EndlessBest=depth-1;
 s.Account.SeenEnemyModels.UnionWith(engine.Content.Enemies.Keys.Where(x=>!EndlessContent.IsEnemy(x)));
 return s;
}
var factory=new CatalogEncounterFactory(engine.Content,engine.Balance,engine.Integer("gameplay.priority.attack"),engine.Integer("gameplay.priority.boss"));
Check(engine.Content.Locations.Count==9,"ninth location");
Check(engine.Content.Stages[EndlessContent.StageId].EncounterIds.Count==15,"bounded templates");
foreach(var d in new[]{280,350,420,490,560}){
 var s=Fresh();s.Run.HighestResetDepth=d;
 Console.WriteLine($"RP D{d}: {ResetRules.Reward(s)}");
 var expected=d switch{280=>398107L,350=>3000000L,420=>20000000L,490=>150000000L,_=>900000000L};
 Check(ResetRules.Reward(s)==GameNumber.FromInt64(expected),"RP checkpoint "+d);
}
Check(ResetRules.Reward(Ready())==GameNumber.FromInt64(1200000000),"boss8 quote");
foreach(int level in new[]{1,10,11,20,21,30,31,300,400,1000,EndlessContent.MaxLevel}){
 var s=Ready(level);var prepared=factory.Prepare(s);
 Check(prepared.Combat.Actors.Count<= (level<=10?2:level<=30?3:4),"composition depth "+level);
 var session=engine.Restore(s);session.BeginEncounter(prepared.Combat,generationRandom:prepared.GenerationRandom);
 var active=session.CaptureAtSafePoint();
 var restored=GameSnapshotDto.FromState(active,engine.Content.MechanicalHash).ToState(engine.Content,engine.Versions);
 Check(restored.Combat.Actors.Skip(1).Select(a=>(a.DefinitionId,a.VisualDefinitionId,a.EndlessLevel,a.Hp)).SequenceEqual(active.Combat.Actors.Skip(1).Select(a=>(a.DefinitionId,a.VisualDefinitionId,a.EndlessLevel,a.Hp))),"active save "+level);
 Check(engine.Restore(restored).ReadWorldScreen().Locations.Last().Stages.Count<=12,"bounded world rows");
 foreach(var a in active.Combat.Actors.Where(a=>!a.IsHero)){a.Life=ActorLifeState.Dead;a.Hp=GameNumber.Zero;}
 active.Combat.Active=false;active.Combat.PendingEvents.Clear();
 session=engine.Restore(active);var before=session.CaptureAtSafePoint();session.ResolveEncounterClear(engine.Rewards);
 var after=session.CaptureAtSafePoint();
 Check(after.Run.EndlessCleared==level&&after.Account.EndlessBest==level,"clear credit");
 Check(after.Run.HighestResetDepth==560&&after.Run.PendingPowerChoiceMilestones.Count==0,"no new powers/depth");
 Check(!session.ResolveEncounterClear(engine.Rewards).Applied,"duplicate clear");
 GameSnapshotDto.FromState(after,engine.Content.MechanicalHash).ToState(engine.Content,engine.Versions);checks++;
}
var track=CollectionRules.Find("END");
Check(track.Rewards.Sum(x=>x.Crystals)==400,"400 fixed crystals");
Check(Math.Abs(track.Rewards.Where(x=>x.Bonus==CollectionBonus.Exp).Sum(x=>x.Factor-1)-1)<1e-10,"100% EXP");
foreach(var best in new[]{0,1,299,300,301,399,400,499,500,550,1000}){
 var s=Ready();s.Account.EndlessBest=best;
 int earned=CollectionRules.Earned(s.Account,track);
 Check(earned==track.Thresholds.Count(t=>t<=best)+Math.Max(0,(best-300)/100),"earned "+best);
 s.Account.CollectionClaims[new ContentId("END")]=earned;
 CollectionRules.Validate(s.Account);
 Check(CollectionRules.Factor(s.Account,CollectionBonus.Exp)<=2.000001,"bounded EXP");
}

// Same authored powers in both directions; timed enemy buffs survive serialization.
foreach(var family in new[]{0,2}){
 var state=Ready();PreparedCatalogEncounter prepared=null;
 for(ulong seed=1;seed<1000;seed++){
  state.Random=SessionRandomState.Create(seed);var candidate=factory.Prepare(state);
  if(candidate.Combat.EncounterId.Value=="endless.encounter.1."+family){prepared=candidate;break;}
 }
 Check(prepared!=null,"family generated");
 state.Combat=prepared.Combat;var hero=state.Combat.Actors[0];var enemy=state.Combat.Actors[1];
 var damage=new DamageResolution(GameNumber.FromInt64(1000),enemy.Hp,enemy.Hp,GameNumber.FromInt64(1000),false);
 var actions=new CatalogHitTakenActionPolicy(engine.Content,state.Run).Resolve(hero,enemy,damage,Pcg32.Restore(state.Random.Combat.State,state.Random.Combat.Increment));
 if(family==0)Check(actions.Single(a=>a.Operation==EffectOperation.DealDamage).Damage==GameNumber.FromInt64(200),"P007 exact reflection");
 else{
  Check(actions.Single().EffectId==new ContentId("P013.str")&&actions.Single().TargetActorId==enemy.InstanceId,"P013 targets enemy owner");
  var stats=new CatalogEnemyStatsProvider(engine.Content,engine.Balance);
  var before=stats.Resolve(enemy,state.Combat).MaxDamage;
  state.Combat=new EffectLifetimeController(engine.Content,2).Apply(state.Combat,new ContentId("P013.str"),enemy.InstanceId,enemy.InstanceId);
  Check(stats.Resolve(state.Combat.Actors[1],state.Combat).MaxDamage.CompareTo(before)>0,"P013 affects enemy damage");
  var restored=GameSnapshotDto.FromState(state,engine.Content.MechanicalHash).ToState(engine.Content,engine.Versions);
  Check(restored.Combat.Effects.Single().SourceActorId==enemy.InstanceId,"enemy buff save");
 }
}
{
 var s=Ready();s.Account.EndlessBest=300;var session=engine.Restore(s);
 var result=session.Execute(new ClaimCollectionCommand("end-fixed",s.Revision));
 Check(result.Status==CommandStatus.Applied,"claim fixed");
 s=session.CaptureAtSafePoint();Check(CollectionRules.Claimed(s.Account,"END")==10,"fixed claims");
 long crystals=s.Account.Rewards.Balance;s.Account.EndlessBest=500;session=engine.Restore(s);
 result=session.Execute(new ClaimCollectionCommand("end-tail",s.Revision));
 Check(result.Status==CommandStatus.Applied,"claim tail");
 s=session.CaptureAtSafePoint();Check(s.Account.Rewards.Balance-crystals==200,"tail gives only 200 crystals including global reward counter");
 Check(CollectionRules.Claimed(s.Account,"END")==12,"two tail claims");
 result=session.Execute(new ClaimCollectionCommand("end-again",s.Revision));
 Check(result.Status==CommandStatus.Rejected,"no duplicate tail");
 var saved=GameSnapshotDto.FromState(s,engine.Content.MechanicalHash).ToState(engine.Content,engine.Versions);
 Check(saved.Account.Rewards.Balance==s.Account.Rewards.Balance&&CollectionRules.Claimed(saved.Account,"END")==12,"claimed tail save");
}

// Boss gate enters Endless even with AutoPush off.
{
 var s=Ready();s.Run.SelectedStageId=EndlessContent.GateId;s.Run.CompletedStages.Remove(EndlessContent.GateId);
 s.Run.CompletedStageOrder.Remove(EndlessContent.GateId);s.Account.DefeatedBosses.Remove(EndlessContent.GateId);s.Run.AutoPush=false;
 var prepared=factory.Prepare(s);s.Combat=prepared.Combat;
 foreach(var a in s.Combat.Actors.Where(a=>!a.IsHero)){a.Hp=GameNumber.Zero;a.Life=ActorLifeState.Dead;}
 s.Combat.Active=false;s.Combat.PendingEvents.Clear();
 var session=engine.Restore(s);session.ResolveEncounterClear(engine.Rewards);s=session.CaptureAtSafePoint();
 Check(s.Run.SelectedStageId==EndlessContent.StageId,"manual boss8 enters endless");
 Check(session.ReadCollections().Rows.Any(x=>x.Definition.Id=="END"),"collection reveals on entry");
 Check(ResetRules.Reward(s)==GameNumber.FromInt64(1200000000),"actual boss clear quote");
}
{
 var s=Ready(31);var session=engine.Restore(s);
 var result=session.Execute(new FarmStageCommand("farm-end",s.Revision,s.Run.RunId,EndlessProgression.Current(s.Run),new ContentId(EndlessProgression.Address(10))),purchaseBalance:engine.Balance);
 Check(result.Status==CommandStatus.Applied,"farm earlier endless");
 s=session.CaptureAtSafePoint();
 Check(s.Run.EndlessLevel==10&&s.Run.EndlessCleared==30&&!s.Run.AutoPush,"farm keeps frontier");
 GameSnapshotDto.FromState(s,engine.Content.MechanicalHash).ToState(engine.Content,engine.Versions);checks++;
 result=session.Execute(new FarmStageCommand("skip-end",s.Revision,s.Run.RunId,EndlessProgression.Current(s.Run),new ContentId(EndlessProgression.Address(32))),purchaseBalance:engine.Balance);
 Check(result.Status==CommandStatus.Rejected,"cannot skip frontier");
}
{
 var s=Ready();var templates=new HashSet<ContentId>();var models=new HashSet<ContentId>();
 for(int i=0;i<40;i++){var p=factory.Prepare(s);templates.Add(p.Combat.EncounterId);models.Add(p.Combat.Actors[1].VisualDefinitionId);s.Random.Combat=p.GenerationRandom;}
 Check(templates.Count==5&&models.Count>5,"fresh random composition and models");
 var provider=new CatalogEnemyStatsProvider(engine.Content,engine.Balance);
 var enemy=new ActorState{DefinitionId=new ContentId("endless.1.0.0"),EndlessLevel=1};
 var entry=provider.Resolve(enemy);enemy.EndlessLevel=11;var next=provider.Resolve(enemy);
 Check(next.MaxHp==entry.MaxHp.Multiply(GameNumber.FromInt64(2)),"HP decade");
 Check(Math.Abs(next.MaxDamage.Divide(entry.MaxDamage).ToBoundedDouble()-1.4)<1e-12,"damage decade");
 s.Run.EndlessCleared=9;Check(ResetRules.Reward(s)==GameNumber.FromInt64(1200000000),"no RP step before tenth clear");
 s.Run.EndlessCleared=10;Check(ResetRules.Reward(s)==GameNumber.FromInt64(1620000000),"RP step after tenth clear");
}

// One scheduled action per fixture verifies the actual dispatcher, not a progression bot.
foreach(int family in new[]{0,2}){
 var s=Ready();PreparedCatalogEncounter prepared=null;
 for(ulong seed=1;seed<1000;seed++){
  s.Random=SessionRandomState.Create(seed);var candidate=factory.Prepare(s);
  if(candidate.Combat.EncounterId.Value=="endless.encounter.1."+family){prepared=candidate;break;}
 }
 s.Combat=prepared.Combat;
 var hero=s.Combat.Actors[0];var scheduler=SimulationScheduler.Restore(s.Combat.Time,s.Combat.NextScheduleSequence,s.Combat.PendingEvents);
 scheduler.SuspendPending(e=>e.Kind==ScheduledEventKind.Attack&&e.Owner.Value==hero.InstanceId);
 hero.NextAttackAt=s.Combat.Time;hero.AttackClockRevision++;
 scheduler.Schedule(s.Combat.Time,engine.Integer("gameplay.priority.attack"),ScheduledEventKind.Attack,new InstanceId(hero.InstanceId),hero.AttackClockRevision,hero.DefinitionId);
 s.Combat.PendingEvents.Clear();s.Combat.PendingEvents.AddRange(scheduler.CapturePending());s.Combat.NextScheduleSequence=scheduler.NextSequence;
 bool hit=false;
 for(ulong seed=1;seed<=1000&&!hit;seed++){
  s.Random=SessionRandomState.Create(seed);var session=engine.Restore(s);
  var result=engine.Loop(session,1).Advance(new SimDuration(0));
  if(result.HitTakenActions.Count==0)continue;
  hit=true;var after=session.CaptureAtSafePoint();
  Check(family==0?result.Reactions.Count==1:after.Combat.Effects.Any(e=>e.DefinitionId.Value=="P013.str"&&e.OwnerActorId==2),"enemy power timeline");
  GameSnapshotDto.FromState(after,engine.Content.MechanicalHash).ToState(engine.Content,engine.Versions);checks++;
 }
 Check(hit,"direct hit fixture");
}

// Economy: depth bands, real reward generator, stored prices and both sale routes.
var gear=new ProceduralGearGenerator(engine.Content,engine.Balance);
var flat=engine.Content.Affixes.Values.First(x=>!x.Multiplier);
var percent=engine.Content.Affixes.Values.First(x=>x.Multiplier);
var campaign=engine.Content.Encounters[new ContentId("location-08.encounter-100")];
Check(CatalogEncounterRewardPolicy.ComputeExp(campaign,Fresh(),engine.Content)==campaign.ExpBudget,"campaign EXP unchanged");
foreach(int depth in new[]{1,10,11,20,21,100,300,1000,EndlessContent.MaxLevel}){
 var s=Ready(depth);var prepared=factory.Prepare(s);s.Combat=prepared.Combat;
 var encounter=engine.Content.Encounters[s.Combat.EncounterId];
 int level=560+10*((depth-1)/10+1);
 Check(EndlessContent.EconomyLevel(depth,engine.Balance)==level,"economy band "+depth);
 var expected=GameNumber.FromInt64(level).Multiply(GameNumber.FromInt64(level)).Multiply(GameNumber.FromInt64(4));
 Check(CatalogEncounterRewardPolicy.ComputeExp(encounter,s,engine.Content)==expected,"continued square EXP "+depth);
 EncounterRewardPlan loot=null;RngStreamState lootStart=null;
 for(ulong seed=1;seed<=100;seed++){
  lootStart=SessionRandomState.Create(seed).Loot;loot=engine.Rewards.Resolve(encounter,s,Pcg32.Restore(lootStart.State,lootStart.Increment));
  if(loot.Items.Count>0)break;
 }
 Check(loot.Items.Count>0&&loot.Items.All(i=>i.ItemLevel==level),"scaled loot level "+depth);
 var price=expected.Divide(GameNumber.FromInt64(encounter.EnemyIds.Count));
 Check(loot.Items.All(i=>i.SaleExp==price&&EquipmentSaleRules.Quote(i)==price),"drop equals one enemy EXP "+depth);
 Check(gear.ResolveAffix(flat.Id,level).Amount.CompareTo(gear.ResolveAffix(flat.Id,560).Amount)>0,"flat growth "+depth);
 Check(gear.ResolveAffix(percent.Id,level).Amount.CompareTo(gear.ResolveAffix(percent.Id,560).Amount)>0,"percent growth beyond 560 "+depth);
 s.Random.Loot=lootStart.Copy();
 foreach(var a in s.Combat.Actors.Where(a=>!a.IsHero)){a.Life=ActorLifeState.Dead;a.Hp=GameNumber.Zero;}
 s.Combat.Active=false;s.Combat.PendingEvents.Clear();s.Run.AutoPush=true;
 var auto=s.Copy();auto.Account.Shop.AutoSell=1;auto.Account.Shop.AutoSellBelowLevel=level+1;
 var autoSession=engine.Restore(auto);autoSession.ResolveEncounterClear(engine.Rewards);
 var total=expected.Add(price.Multiply(GameNumber.FromInt64(loot.Items.Count)));
 Check(autoSession.CaptureAtSafePoint().Run.Exp==total&&autoSession.CaptureAtSafePoint().Run.Inventory.Count==0,"auto sale price "+depth);
 var session=engine.Restore(s);session.ResolveEncounterClear(engine.Rewards);
 var awarded=session.CaptureAtSafePoint();
 var restored=GameSnapshotDto.FromState(awarded,engine.Content.MechanicalHash).ToState(engine.Content,engine.Versions);
 Check(restored.Run.Inventory.All(i=>i.ItemLevel==level&&i.SaleExp==price),"inventory roundtrip "+depth);
 var kept=restored.Run.Inventory[0];
 restored.Account.LastReset=new ResetReceipt("receipt","old-run",restored.Run.RunId,GameNumber.Zero,GameNumber.Zero,1,
  Array.Empty<ContentId>(),new[]{new ResetEquipmentOutcome(engine.Content.Items[kept.DefinitionId].Slot,kept,true)},0,false);
 var receiptSaved=GameSnapshotDto.FromState(restored,engine.Content.MechanicalHash).ToState(engine.Content,engine.Versions);
 Check(receiptSaved.Account.LastReset.Equipment[0].CopyItem().SaleExp==price,"reset receipt price roundtrip "+depth);
 restored.Account.LastReset=null;

 var pending=engine.Restore(restored).ReadPendingEquipment(engine.Balance);
 Check(pending.SaleExp==price&&pending.Candidate.SaleExp==price,"UI sale quote "+depth);
 // Bonuses/depth can change after the drop; they must not reprice an existing item.
 restored.Account.ResetUpgrades[new ContentId("exp")]=5;
 session=engine.Restore(restored);
 foreach(var item in restored.Run.Inventory){
  var current=session.CaptureAtSafePoint();
  var result=session.Execute(new ResolveEquipmentCommand("sale-"+item.InstanceId,current.Revision,current.Run.RunId,item.InstanceId,true));
  Check(result.Status==CommandStatus.Applied,"manual sale "+depth);
 }
 Check(session.CaptureAtSafePoint().Run.Exp==total,"manual/auto parity "+depth);
 var batch=new OfflineRewardBatch{StageId=EndlessContent.StageId,Clears=1};batch.Items.Add(loot.Items[0]);
 Check(OfflineBatchDto.From(batch).ToState().Items[0].SaleExp==price,"offline offer item price roundtrip "+depth);
}
{
 var s=Ready(11);s.Combat=factory.Prepare(s).Combat;
 var encounter=engine.Content.Encounters[s.Combat.EncounterId];
 var exp=CatalogEncounterRewardPolicy.ComputeExp(encounter,s,engine.Content);
 s.Run.EndlessLevel=1;
 Check(CatalogEncounterRewardPolicy.ComputeExp(encounter,s,engine.Content)==exp,"reward follows saved encounter not selected frontier");
}
Console.WriteLine($"PASS {checks} technical checks; no bot balance run.");
