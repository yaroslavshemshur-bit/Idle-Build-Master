using Bots;
using IBM.Application;
using IBM.Domain;
AppDomain.CurrentDomain.UnhandledException += (_, failure) =>
{
 Console.Error.WriteLine(failure.ExceptionObject);
 Environment.Exit(1);
};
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
PreparedCatalogEncounter PrepareWithPower(GameState state,string power)
{
 var passiveIds=new[]{"P001","P002","P003","P004","P009","P015"};
 for(ulong seed=1;seed<=4000;seed++)
 {
  state.Random=SessionRandomState.Create(seed);
  var prepared=factory.Prepare(state);
  var powers=prepared.Combat.Actors[1].ExtraPowers.Select(id=>id.Value).ToArray();
  if(powers.Contains(power)&&powers.Any(passiveIds.Contains))return prepared;
 }
 throw new Exception("Could not roll "+power);
}
Check(engine.Content.Locations.Count==9,"ninth location");
Check(engine.Content.Stages[EndlessContent.StageId].EncounterIds.Count==15,"bounded templates");
foreach(var d in new[]{280,350,420,490,560}){
 var s=Fresh();s.Run.HighestResetDepth=d;
 Console.WriteLine($"RP D{d}: {ResetRules.Reward(s)}");
 var expected=d switch{280=>398107L,350=>3000000L,420=>20000000L,490=>150000000L,_=>900000000L};
 Check(ResetRules.Reward(s)==GameNumber.FromInt64(expected),"RP checkpoint "+d);
}
Check(ResetRules.Reward(Ready())==GameNumber.FromInt64(1200000000),"boss8 quote");
foreach(int level in new[]{1,10,11,20,21,30,31,49,50,51,100,199,200,300,400,499,500,501,550,1000,EndlessContent.MaxLevel}){
 var s=Ready(level);var prepared=factory.Prepare(s);
 bool boss=level%50==0;
 var enemies=prepared.Combat.Actors.Skip(1).ToArray();
 Check(boss?enemies.Length==1:enemies.Length<=(level<=10?1:level<=30?2:3),"composition depth "+level);
 int minimum=(level<200?2:level<500?3:4)+(boss?1:0);
 foreach(var enemy in enemies){
  Check(EndlessProgression.IsBoss(enemy)==boss,"boss marker "+level);
  Check(enemy.ExtraPowers.Length>=minimum&&enemy.ExtraPowers.Length<=minimum+(level>=500?3:0),"power count "+level);
  Check(enemy.ExtraPowers.Distinct().Count()==enemy.ExtraPowers.Length&&
   enemy.ExtraPowers.All(p=>!ReviewPowers.IsHeroOnly(p)),"distinct enemy powers "+level);
  Check(EnemyPowerRules.Powers(engine.Content,enemy).SequenceEqual(enemy.ExtraPowers.OrderBy(id=>id)),
   "no authored powers inherited "+level);
 }
 var session=engine.Restore(s);session.BeginEncounter(prepared.Combat,generationRandom:prepared.GenerationRandom);
 var active=session.CaptureAtSafePoint();
 Check(active.Run.BossPowerRolls.Count==0,"Endless rolls are per encounter "+level);
 var restored=GameSnapshotDto.FromState(active,engine.Content.MechanicalHash).ToState(engine.Content,engine.Versions);
 Check(restored.Combat.Actors.Skip(1).Select(a=>(a.DefinitionId,a.VisualDefinitionId,a.EndlessLevel,a.Hp)).SequenceEqual(active.Combat.Actors.Skip(1).Select(a=>(a.DefinitionId,a.VisualDefinitionId,a.EndlessLevel,a.Hp))),"active save "+level);
 Check(restored.Combat.Actors.Skip(1).Zip(enemies,(a,b)=>a.ExtraPowers.SequenceEqual(b.ExtraPowers)).All(x=>x),"saved powers "+level);
 Check(engine.Restore(restored).ReadWorldScreen().Locations.Last().Stages.Count<=12,"bounded world rows");
 foreach(var a in active.Combat.Actors.Where(a=>!a.IsHero)){a.Life=ActorLifeState.Dead;a.Hp=GameNumber.Zero;}
 active.Combat.Active=false;active.Combat.PendingEvents.Clear();
 session=engine.Restore(active);var before=session.CaptureAtSafePoint();session.ResolveEncounterClear(engine.Rewards);
 var after=session.CaptureAtSafePoint();
 Check(after.Run.EndlessCleared==level&&after.Account.EndlessBest==level,"clear credit");
 Check(after.Run.HighestResetDepth==560&&after.Run.PendingPowerChoiceMilestones.Count==(level==500?1:0),
  "only e-500 grants a choice; campaign depth is unchanged");
 Check(!session.ResolveEncounterClear(engine.Rewards).Applied,"duplicate clear");
 GameSnapshotDto.FromState(after,engine.Content.MechanicalHash).ToState(engine.Content,engine.Versions);checks++;
}
{
 var choice=EndlessProgression.PowerChoice;
 GameSession ReadyToClear(GameState state)
 {
  state.Combat=factory.Prepare(state).Combat;
  foreach(var enemy in state.Combat.Actors.Where(a=>!a.IsHero)){enemy.Hp=GameNumber.Zero;enemy.Life=ActorLifeState.Dead;}
  state.Combat.Active=false;state.Combat.PendingEvents.Clear();
  return engine.Restore(state);
 }
 GameState Reload(GameSession session) =>
  GameSnapshotDto.FromState(session.CaptureAtSafePoint(),engine.Content.MechanicalHash).ToState(engine.Content,engine.Versions);

 var state=Ready(500);
 state.Run.AutoPush=true;
 state.Account.UnlockedPowers.Add(new ContentId("P004"));
 var session=ReadyToClear(state);
 var clear=session.ResolveEncounterClear(engine.Rewards);
 var queued=Reload(session);
 Check(clear.Milestones.Single().Id==choice.Id&&queued.Run.EndlessLevel==501&&
  queued.Run.PendingPowerChoiceMilestones.SequenceEqual(new[]{choice.Id}),"winning e-500 queues one saved choice before Auto Push");
 Check(!session.ResolveEncounterClear(engine.Rewards).Applied,"same clear cannot grant a second choice");
 session=engine.Restore(queued);
 var offer=session.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(engine.Content,engine.Balance));
 var offered=Reload(session);
 Check(offer.Generated&&offer.MilestoneId==choice.Id&&offer.Options.SequenceEqual(offered.Run.PendingPowerOffer),
  "ordinary offer generates and survives save");
 session=engine.Restore(offered);
 Check(session.ReadHeroScreen(engine.Balance,1).PowerOfferPoint==500,"choice projection identifies floor 500");
 var chosen=session.Execute(new ChoosePowerCommand("endless-500-choice",offered.Revision,offer.Options[0]),engine.Transition());
 var claimed=Reload(session);
 Check(chosen.Status==CommandStatus.Applied&&claimed.Run.OwnedPowers.SetEquals(new[]{offer.Options[0]})&&
  claimed.Run.PendingPowerChoiceMilestones.Count==0,"choosing grants exactly one power");
 claimed.Run.AutoPush=false;
 claimed.Run.EndlessLevel=500;
 session=ReadyToClear(claimed);
 Check(session.ResolveEncounterClear(engine.Rewards).Milestones.Count==0&&
  session.CaptureAtSafePoint().Run.PendingPowerChoiceMilestones.Count==0,"farming e-500 cannot repeat the choice");

 var anotherRun=Ready(500);
 anotherRun.Account.EndlessBest=500;
 anotherRun.Account.CompletedRunCount=1;
 session=ReadyToClear(anotherRun);
 Check(session.ResolveEncounterClear(engine.Rewards).Milestones.Single().Id==choice.Id,
  "a prior account record does not consume the next run's choice");
}
{
 Check(EndlessProgression.RollPowerCount(499,new ScriptedRolls())==3,"no bonuses before 500");
 Check(EndlessProgression.RollPowerCount(501,new ScriptedRolls(50))==4,"fifth power misses at 50");
 Check(EndlessProgression.RollPowerCount(501,new ScriptedRolls(49,30))==5,"sixth power misses at 30");
 Check(EndlessProgression.RollPowerCount(501,new ScriptedRolls(49,29,10))==6,"seventh power misses at 10");
 Check(EndlessProgression.RollPowerCount(501,new ScriptedRolls(49,29,9))==7,"all three bonuses succeed");
 Check(EndlessProgression.RollPowerCount(500,new ScriptedRolls(49,29,9))==8,"boss bonus is independent of bonus rolls");
 var state=Ready(50);
 state.Account.SeenEnemyModels.Clear();
 var prepared=factory.Prepare(state);
 var boss=prepared.Combat.Actors.Single(a=>!a.IsHero);
 Check(engine.Content.Enemies.ContainsKey(boss.VisualDefinitionId)&&!EndlessContent.IsEnemy(boss.VisualDefinitionId),
  "appearance comes from the campaign even with no discovery history");
 state.Combat=prepared.Combat;
 GameSnapshotDto.FromState(state,engine.Content.MechanicalHash).ToState(engine.Content,engine.Versions);
 var normal=boss.Copy();normal.EndlessLevel=49; // Same ten-floor stat band.
 var provider=new CatalogEnemyStatsProvider(engine.Content,engine.Balance);
 var b=provider.Resolve(boss);var n=provider.Resolve(normal);var two=GameNumber.FromInt64(2);
 Check(b.MinDamage==n.MinDamage.Multiply(two)&&b.MaxDamage==n.MaxDamage.Multiply(two)&&b.MaxHp==n.MaxHp.Multiply(two)&&
  b.Block==n.Block.Multiply(two)&&b.Accuracy==n.Accuracy.Multiply(two)&&b.Evasion==n.Evasion.Multiply(two)&&
  b.RegenPerSecond==n.RegenPerSecond.Multiply(two)&&b.AttacksPerSecond==2*n.AttacksPerSecond,"all boss combat stats double");
 var bp=provider.ResolvePrimary(boss,null).Value;var np=provider.ResolvePrimary(normal,null).Value;
 Check(bp.Strength==np.Strength.Multiply(two)&&bp.Vitality==np.Vitality.Multiply(two)&&
  bp.Agility==np.Agility.Multiply(two)&&bp.Dexterity==np.Dexterity.Multiply(two),"all boss primaries double");
 var legacy=state.Copy();
 var oldEnemy=legacy.Combat.Actors.Single(a=>!a.IsHero);
 oldEnemy.ExtraPowers=Array.Empty<ContentId>();
 oldEnemy.MaxHp=oldEnemy.Hp=oldEnemy.RegenAnchorHp=provider.Resolve(oldEnemy).MaxHp;
 legacy.Account.SeenEnemyModels.Add(oldEnemy.VisualDefinitionId);
 var oldSnapshot=GameSnapshotDto.FromState(legacy,engine.Content.MechanicalHash).ToState(engine.Content,engine.Versions);
 var loadedEnemy=oldSnapshot.Combat.Actors.Single(a=>!a.IsHero);
 Check(!EndlessProgression.IsBoss(loadedEnemy)&&
  EnemyPowerRules.Powers(engine.Content,loadedEnemy).SequenceEqual(engine.Content.Enemies[loadedEnemy.DefinitionId].PowerIds.OrderBy(id=>id)),
  "existing active battle retains its original enemy powers and stats");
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
 var state=Ready();var prepared=PrepareWithPower(state,family==0?"P007":"P013");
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
 var s=Ready();var prepared=PrepareWithPower(s,family==0?"P007":"P013");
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
var percent=engine.Content.Affixes.Values.First(x=>x.Multiplier&&x.Target==CombatStat.Strength);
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
// Reset item-stat upgrade: existing items, live combat, previews, named effects and persistence.
{
 var upgrade=engine.Reset.Find("item-stats");var experience=engine.Reset.Find("exp");
 Check(upgrade.BasePrice==experience.BasePrice&&upgrade.Ratio==experience.Ratio&&upgrade.Cap==experience.Cap,"item pricing follows EXP");
 foreach(int n in new[]{0,1,10,32})Check(ResetRules.Price(upgrade,n)==ResetRules.Price(experience,n),"item price level "+n);
 var s=Ready();s.Account.CompletedRunCount=1;s.Account.ResetUnlocked=true;s.Account.ResetPoints=GameNumber.FromInt64(1000000);
 var named=engine.Content.Items.Values.First(x=>x.EffectIds.Count>0);
 var ids=new[]{engine.Content.Affixes.Values.First(x=>!x.Multiplier&&x.Target==CombatStat.Vitality).Id,
  engine.Content.Affixes.Values.First(x=>!x.Multiplier&&x.Target==CombatStat.Strength).Id,
  engine.Content.Affixes.Values.First(x=>x.Multiplier&&x.Target==CombatStat.Strength).Id};
 var item=new ItemInstanceState{InstanceId=1,DefinitionId=named.Id,ItemLevel=560,Rarity=ItemRarity.Godlike,Procedural=true,AffixIds=ids,SaleExp=GameNumber.FromInt64(1234)};
 s.Run.Inventory.Add(item);s.Run.EquippedItems[named.Slot]=1;s.Run.NextItemSequence=2;
 var provider=new CatalogHeroStatSnapshotProvider(engine.Content,engine.Balance);
 var baseline=engine.Restore(s).ReadEquipmentScreen(engine.Balance).Single();
 s.Combat=factory.Prepare(s).Combat;var oldHp=s.Combat.Actors.Single(a=>a.IsHero).MaxHp;
 var session=engine.Restore(s);var transition=engine.Transition();
 var purchase=session.Execute(new PurchaseResetUpgradeCommand("item-stat-1",s.Revision,s.Run.RunId,"item-stats",1,0),transition,engine.Balance,transition);
 Check(purchase.Status==CommandStatus.Applied,"item upgrade purchased during combat");
 var after=session.CaptureAtSafePoint();
 Check(after.Account.ResetPoints==GameNumber.FromInt64(999990),"actual RP debit");
 Check(after.Combat.Actors.Single(a=>a.IsHero).MaxHp==provider.Resolve(after).MaxHp&&provider.Resolve(after).MaxHp.CompareTo(oldHp)>0,"live hero HP rebased");
 var projected=session.ReadEquipmentScreen(engine.Balance).Single();
 for(int i=0;i<3;i++){
  var before=baseline.Stats[i];var origin=before.Kind==StatModifierKind.Multiplier?GameNumber.One:GameNumber.Zero;
  var expected=origin.Add(before.Value.Subtract(origin).Multiply(GameNumber.Create(11,-1)));
  Check(projected.Stats[i].Value==expected,"equipped final affix "+i);
  Check(session.ReadEquipmentPreview(item,engine.Balance).Stats[i].Value==expected,"future/offline preview final affix "+i);
 }
 Check(projected.EffectIds.SequenceEqual(baseline.EffectIds)&&projected.SaleExp==baseline.SaleExp,"unique text and sale price unchanged");
 Check(after.Run.Inventory[0].AffixIds.SequenceEqual(ids)&&after.Run.Inventory[0].ItemLevel==560,"stored roll unchanged");
 var purchase10=session.Execute(new PurchaseResetUpgradeCommand("item-stat-10",after.Revision,after.Run.RunId,"item-stats",10,1),transition,engine.Balance,transition);
 Check(purchase10.Status==CommandStatus.Applied,"ten-level purchase");
 after=session.CaptureAtSafePoint();Check(EquipmentAffixRules.Factor(ResetRules.Level(after.Account,"item-stats"))==GameNumber.Create(21,-1),"linear +0.1 per level");
 var dto=GameSnapshotDto.FromState(after,engine.Content.MechanicalHash);
 var loaded=engine.Restore(dto.ToState(engine.Content,engine.Versions));
 Check(loaded.ReadEquipmentScreen(engine.Balance).Single().Stats[0].Value==session.ReadEquipmentScreen(engine.Balance).Single().Stats[0].Value,"save reload does not compound item multiplier");
 // Remove ordinary affixes: a named item's passive contribution is identical at levels 0 and 11.
 var onlyNamed=after.Copy();onlyNamed.Combat=new CombatState();onlyNamed.Run.Inventory[0].Procedural=false;onlyNamed.Run.Inventory[0].Rarity=ItemRarity.None;onlyNamed.Run.Inventory[0].AffixIds=Array.Empty<ContentId>();
 var opts=new System.Text.Json.JsonSerializerOptions{IncludeFields=true};
 var namedStats=System.Text.Json.JsonSerializer.Serialize(provider.Resolve(onlyNamed),opts);
 onlyNamed.Account.ResetUpgrades[new ContentId("item-stats")]=0;
 Check(System.Text.Json.JsonSerializer.Serialize(provider.Resolve(onlyNamed),opts)==namedStats,"unique passive unaffected");
 var legacy=System.Text.Json.JsonSerializer.Deserialize<GameSnapshotDto>(File.ReadAllText(Path.Combine(root,"Tools/EndlessBalance/checkpoints/seed-1.json")),opts);
 bool rejected=false;
 try{legacy.ToState(engine.Content,engine.Versions);}
 catch(InvalidOperationException error) when(error.Message=="Save requires explicit schema/content/rules compatibility handling."){rejected=true;}
 Check(rejected,"owner declined old-schema compatibility; archived fixture remains untouched");
 var prep=loaded.ReadResetPreparation(engine.Balance);var preReset=loaded.CaptureAtSafePoint();
 var reset=loaded.Execute(new ConfirmResetCommand("item-reset",preReset.Revision,prep.RunId,prep.ContextId,Array.Empty<ContentId>(),"item-next-run",51,Engine.Epoch.AddHours(1)),transition,engine.Balance,transition);
 Check(reset.Status==CommandStatus.Applied&&ResetRules.Level(loaded.CaptureAtSafePoint().Account,"item-stats")==11,"item upgrade persists across reset");
}
Console.WriteLine($"PASS {checks} technical checks; no bot balance run.");

sealed class ScriptedRolls(params uint[] values) : IRandomStream
{
 private int index;
 public uint NextBounded(uint exclusiveUpperBound) =>
  index<values.Length&&values[index]<exclusiveUpperBound?values[index++]:throw new InvalidOperationException("Unexpected random roll");
 public uint NextUInt32() => throw new InvalidOperationException("Unexpected random roll");
 public double NextUnitDouble() => throw new InvalidOperationException("Unexpected random roll");
}
