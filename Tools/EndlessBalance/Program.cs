using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using IBM.Application;
using IBM.Domain;
using Bots;

CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
var json=new JsonSerializerOptions{IncludeFields=true,WriteIndented=true};
// prep: new account, at most twelve resets before location 5. natural/forced: paired checkpoint.
string mode=args[0],output=args[2];ulong seed=ulong.Parse(args[1]);
bool boosted=mode.StartsWith("boost-"),directEndless=mode.StartsWith("endless-");string scenario=mode;
if(boosted)mode=mode.Substring(6);if(directEndless)mode=mode.Substring(8);
if(!new[]{"prep","natural","forced"}.Contains(mode))throw new ArgumentException("Use prep, natural or forced");
var targetOption=args.FirstOrDefault(a=>a.StartsWith("--target=",StringComparison.Ordinal));int targetEndless=targetOption==null?100:int.Parse(targetOption.Substring(9));
Directory.CreateDirectory(Path.GetDirectoryName(output));
var engine=new Engine(Directory.GetCurrentDirectory());
string[] target={"P015","N68","N66","P013","P009","N44","N31","N07","P001","P002","P003"};
if(args.Length>4){using var env=JsonDocument.Parse(File.ReadAllText(args[4]));string p=env.RootElement.GetProperty("payloadJson").GetString();
 if(!Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(p))).Equals(env.RootElement.GetProperty("payloadChecksum").GetString(),StringComparison.OrdinalIgnoreCase))throw new Exception("checksum");
 var ids=JsonSerializer.Deserialize<GameSnapshotDto>(p,json).ownedPowers.Order().ToArray();if(!ids.SequenceEqual(target.Order()))throw new Exception("Target differs from save");}
bool resuming=args.Length>5&&args[5]=="--resume";
var state=mode=="prep"&&!resuming?engine.Create(seed).CaptureAtSafePoint():JsonSerializer.Deserialize<GameSnapshotDto>(File.ReadAllText(args[3]),json).ToState(engine.Content,engine.Versions);
if(!resuming&&!boosted&&!directEndless&&mode!="prep"&&(state.Account.CompletedRunCount<10||state.Account.CompletedRunCount>12||state.Combat.Active))throw new Exception("Expected idle checkpoint after 10-12 earned resets");
GameNumber grantedRp=GameNumber.Zero;
if((boosted||directEndless)&&!resuming){
 // Explicit accelerated laboratory fixture: keep the earned character, skip account preparation.
 var grantOption=args.FirstOrDefault(a=>a.StartsWith("--grant=",StringComparison.Ordinal));
 grantedRp=GameNumber.FromInt64(grantOption==null?(directEndless?1200000000:13319199):long.Parse(grantOption.Substring(8)));
 state.Account.ResetPoints=state.Account.ResetPoints.Add(grantedRp);
 if(args.Contains("--stay"))state.Run.AutoPush=true;
 if(!args.Contains("--stay")){
 state.Combat=new CombatState{Time=state.Combat.Time};
 state.Run.CompletedStages.Clear();state.Run.CompletedStageOrder.Clear();state.Run.StageRequiredClears.Clear();state.Run.StageEncounterRequirements.Clear();
 state.Run.EndlessCleared=0;state.Run.EndlessLevel=1;state.Run.HighestResetDepth=directEndless?560:280;state.Run.AutoPush=true;
 foreach(var loc in engine.Content.Locations.Values.Where(x=>x.Id!=EndlessContent.LocationId&&int.Parse(x.Id.Value[^2..])<=(directEndless?8:4)))foreach(var id in loc.StageIds){
  state.Run.CompletedStages.Add(id);state.Run.CompletedStageOrder.Add(id);state.Account.DiscoveredStages.Add(id);
  var st=engine.Content.Stages[id];if(st.IsBossStage)state.Account.DefeatedBosses.Add(id);else{var n=StageTraversal.Required(state.Run,st,state.Account);state.Run.StageRequiredClears[id]=n;state.Run.StageEncounterRequirements[id]=n;}
 }
 state.Run.SelectedStageId=directEndless?EndlessContent.StageId:new ContentId("location-05.stage-01");state.Account.DiscoveredStages.Add(state.Run.SelectedStageId);
 }
}
if(mode=="forced"&&!resuming){
 state.Run.OwnedPowers.Clear();state.Run.OwnedPowers.UnionWith(target.Select(x=>new ContentId(x)));
 state.Account.UnlockedPowers.UnionWith(state.Run.OwnedPowers);
 state.Run.PendingPowerChoiceMilestones.Clear();state.Run.PendingPowerOffer.Clear();state.Run.ActivePowerOfferMilestoneId=default;
 foreach(var l in engine.Content.Locations.Values)foreach(var m in l.Milestones)if(m.Kind==ProgressMilestoneKind.PowerChoice)state.Run.TriggeredMilestones.Add(m.Id);
}
var session=engine.Restore(state);var loop=new CatalogGameplayLoop(session,engine.Content,engine.Balance,new NearestCombatTargetPolicy(),
 new WeightedPowerOfferPolicy(engine.Content,engine.Balance),engine.Rewards,HeroDownedAttackClockPolicy.AttackImmediatelyOnRevive,
 engine.Integer("gameplay.priority.attack"),engine.Integer("gameplay.priority.revive"),engine.Integer("gameplay.priority.boss"),engine.Integer("gameplay.priority.effect_expiry"),100000);var transition=engine.Transition();
var stats=new CatalogHeroStatSnapshotProvider(engine.Content,engine.Balance);
var watch=Stopwatch.StartNew();double now=0,lastProgress=0,lastBuy=-10,runStart=0,locStart=0,farmUntil=0,wallNotice=0;
double lastDamage=0,lowestHp=1;string hpEncounter="";
long op=0,events=0,steps=0;int downs=0,items=0,equipped=0,sold=0;string stop="running",error=null;
var earned=GameNumber.Zero;var sales=GameNumber.Zero;var spent=GameNumber.Zero;var rpEarned=GameNumber.Zero;
var rows=new List<object>();var waves=new List<object>();var blockers=new List<object>();var resets=new List<object>();
var perType=new Dictionary<string,(int wins,int downs,double seconds)>();
string checkedUpgradeKey=null;
string Id()=>Path.GetFileName(output)+scenario+"-"+seed+"-"+op++;
void Execute(GameCommand c){var r=session.Execute(c,transition,engine.Balance,transition);if(r.Status!=CommandStatus.Applied)throw new Exception(c.GetType().Name+":"+r.Reason);}
double Score(GameState s){var h=stats.Resolve(s);return 2*(h.MinDamage.Add(h.MaxDamage).Log2()+Math.Log2(h.AttacksPerSecond))+h.MaxHp.Log2()+.35*h.Accuracy.Log2()+.15*h.Evasion.Log2()+.15*h.Block.Log2();}
object Summary(GameState s)=>new{stage=s.Run.SelectedStageId.Value,depth=s.Run.HighestResetDepth,endless=s.Run.EndlessCleared,exp=s.Run.Exp.ToString(),rp=s.Account.ResetPoints.ToString(),potentialRp=ResetRules.Reward(s).ToString(),crystals=s.Account.Rewards.Balance,resets=s.Account.CompletedRunCount,upgrades=s.Account.ResetUpgrades.ToDictionary(x=>x.Key.Value,x=>x.Value),purchases=s.Run.PurchasedStats.ToDictionary(x=>x.Key.Value,x=>x.Value),powers=s.Run.OwnedPowers.Select(x=>x.Value).Order().ToArray(),unlocked=s.Account.UnlockedPowers.Select(x=>x.Value).Order().ToArray(),hp=stats.Resolve(s).MaxHp.ToString(),gear=s.Run.EquippedItems.Select(x=>new{slot=x.Key,item=s.Run.Inventory.Single(i=>i.InstanceId==x.Value).ItemLevel})};
object initialSummary=Summary(state);double priorCpu=0;
if(resuming){
 var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(args[3].Replace(".snapshot.json","")),json);
 T Read<T>(string name)=>previous.GetProperty(name).Deserialize<T>(json);
 GameNumber Num(string name){var p=Read<string>(name).Split('e');return GameNumber.Parse(p[0],p[1]);}
 if(previous.TryGetProperty("grantedRp",out var grant)){var parts=grant.GetString().Split((char)101);grantedRp=GameNumber.Parse(parts[0],parts[1]);}
 now=Read<double>("seconds");priorCpu=Read<double>("machineSeconds");events=Read<long>("events");steps=Read<long>("steps");downs=Read<int>("downs");items=Read<int>("items");equipped=Read<int>("equipped");sold=Read<int>("sold");
 earned=Num("earnedExp");sales=Num("saleExp");spent=Num("spentExp");rpEarned=Num("rpEarned");
 rows=Read<List<object>>("locations");waves=Read<List<object>>("waves");blockers=Read<List<object>>("blockers");resets=Read<List<object>>("resets");initialSummary=Read<object>("initial");
 foreach(var p in previous.GetProperty("types").EnumerateObject())perType[p.Name]=(p.Value.GetProperty("wins").GetInt32(),p.Value.GetProperty("downs").GetInt32(),p.Value.GetProperty("seconds").GetDouble());
 if(previous.TryGetProperty("control",out var c)){lastProgress=c.GetProperty("lastProgress").GetDouble();lastBuy=c.GetProperty("lastBuy").GetDouble();runStart=c.GetProperty("runStart").GetDouble();locStart=c.GetProperty("locStart").GetDouble();farmUntil=c.GetProperty("farmUntil").GetDouble();lastDamage=c.GetProperty("lastDamage").GetDouble();lowestHp=c.GetProperty("lowestHp").GetDouble();hpEncounter=c.GetProperty("hpEncounter").GetString();op=c.GetProperty("op").GetInt64();}
 else{if(mode!="prep")throw new Exception("Missing controller checkpoint; restart paired run");lastProgress=lastDamage=lastBuy=now;op=state.Revision+1000000;var rr=previous.GetProperty("resets");runStart=rr.GetArrayLength()>0?rr[rr.GetArrayLength()-1].GetProperty("at").GetDouble():0;var ll=previous.GetProperty("locations");locStart=ll.GetArrayLength()>0?ll[ll.GetArrayLength()-1].GetProperty("at").GetDouble():0;}
}
void Save(){var s=session.CaptureAtSafePoint();File.WriteAllText(output,JsonSerializer.Serialize(new{mode,scenario,targetEndless,grantedRp=grantedRp.ToString(),seed,stop,error,seconds=now,machineSeconds=priorCpu+watch.Elapsed.TotalSeconds,steps,events,downs,items,equipped,sold,earnedExp=earned.ToString(),saleExp=sales.ToString(),spentExp=spent.ToString(),rpEarned=rpEarned.ToString(),initial=initialSummary,control=new{lastProgress,lastBuy,runStart,locStart,farmUntil,lastDamage,lowestHp,hpEncounter,op},final=Summary(s),resets,locations=rows,waves,blockers,types=perType.ToDictionary(x=>x.Key,x=>new{x.Value.wins,x.Value.downs,x.Value.seconds})},json));File.WriteAllText(output+".snapshot.json",JsonSerializer.Serialize(GameSnapshotDto.FromState(s,engine.Content.MechanicalHash),json));}
try{while(now<(boosted||directEndless?2592000:mode=="prep"?604800:86400)){
 if(watch.Elapsed.TotalSeconds>570){stop="cpu_limit";break;}
 if(watch.Elapsed.TotalSeconds-wallNotice>=30){wallNotice=watch.Elapsed.TotalSeconds;Console.WriteLine($"{mode}/{seed} t={now:F0} resets={session.CaptureAtSafePoint().Account.CompletedRunCount} stage={session.ReadWorldScreen().CurrentStageId}");Save();}
 var s=session.CaptureAtSafePoint();
 if(mode!="prep"&&!s.Run.AutoPush&&farmUntil==0)throw new Exception("Farm mode without retry timer");
 if(mode=="forced"&&!s.Run.OwnedPowers.SetEquals(target.Select(x=>new ContentId(x))))throw new Exception("Forced power set changed");
 if(args.Contains("--through-5")&&s.Run.CompletedStages.Contains(new ContentId("location-05.boss"))){stop="campaign_5_complete";break;}
 // Every decision is made before advancing, so a pending choice cannot deadlock simulation.
 var hero=s.Run.PendingPowerOffer.Count>0?session.ReadHeroScreen(engine.Balance,1):null;
 if(hero!=null&&hero.PowerOffer.Count>0){string choice=target.FirstOrDefault(hero.PowerOffer.Contains)??hero.PowerOffer.Order(StringComparer.Ordinal).First();Execute(new ChoosePowerCommand(Id(),s.Revision,new ContentId(choice),hero.PowerOfferContext));continue;}
 if(s.Run.PendingEquipment.Count>0){var id=s.Run.PendingEquipment[0];var candidate=s.Run.Inventory.Single(i=>i.InstanceId==id);var trial=s.Copy();trial.Run.EquippedItems[engine.Content.Items[candidate.DefinitionId].Slot]=id;bool equip=Score(trial)>Score(s)+1e-8;
 Execute(new ResolveEquipmentCommand(Id(),s.Revision,s.Run.RunId,id,!equip));items++;if(equip)equipped++;else{sold++;sales=sales.Add(EquipmentSaleRules.Quote(candidate));}continue;}
 if(session.ReadCollections().Available>0){Execute(new ClaimCollectionCommand(Id(),s.Revision));continue;}
 // Allocate RP across all available improvements by cheapest next level; reserve priority for first carry slot.
 string upgradeKey=s.Account.ResetPoints.ToString()+"|"+s.Account.DefeatedBosses.Count+"|"+s.Account.CollectionClaims.Sum(x=>x.Value)+"|"+s.Account.HeroWasDowned;
 if(checkedUpgradeKey!=upgradeKey){checkedUpgradeKey=upgradeKey;var resetScreen=session.ReadResetScreen();var affordable=resetScreen.Upgrades.Where(q=>q.Accessible&&q.Quotes[0].Count>0&&resetScreen.Balance.CompareTo(q.Quotes[0].Cost)>=0).ToArray();
 var upgrade=affordable.OrderBy(q=>q.Definition.Id=="powers"&&q.Level<(directEndless||grantedRp.CompareTo(GameNumber.FromInt64(1000000000))>=0?2:1)?double.NegativeInfinity:q.Quotes[0].Cost.Log2()).ThenBy(q=>q.Definition.Id).FirstOrDefault();
 if(upgrade!=null){Execute(new PurchaseResetUpgradeCommand(Id(),s.Revision,s.Run.RunId,upgrade.Definition.Id,1,upgrade.Level));continue;}}
 if(mode=="prep"&&s.Account.CompletedRunCount>=12){stop="preparation_complete";break;}
 bool fundedReset=args.Contains("--reset-start")&&resets.Count==0;
 var prep=mode=="prep"||fundedReset?session.ReadResetPreparation(engine.Balance):null;
 if((mode=="prep"||fundedReset)&&prep.CanReset&&prep.Reward.CompareTo(GameNumber.Zero)>0&&(fundedReset||s.Run.CompletedStages.Contains(new ContentId("location-04.boss"))||now-lastProgress>=600)){
  if(prep.CanPrepare&&prep.CarrySelected.Count<prep.CarryCapacity){var carry=prep.Equipment.OrderByDescending(x=>x.Level).FirstOrDefault(x=>!prep.CarrySelected.Contains(x.InstanceId));if(carry!=null){Execute(new CarrySelectionCommand(Id(),s.Revision,s.Run.RunId,carry.InstanceId,true));continue;}}
  var powers=prep.Powers.OrderBy(x=>Array.IndexOf(target,x.Id)<0?int.MaxValue:Array.IndexOf(target,x.Id)).ThenBy(x=>x.Id).Take(prep.Capacity).Select(x=>new ContentId(x.Id)).ToArray();
  resets.Add(new{number=s.Account.CompletedRunCount+1,seconds=now-runStart,at=now,reward=prep.Reward.ToString(),state=Summary(s)});rpEarned=rpEarned.Add(prep.Reward);
  Execute(new ConfirmResetCommand(Id(),s.Revision,prep.RunId,prep.ContextId,powers,"run-"+(s.Account.CompletedRunCount+1),seed+(ulong)s.Account.CompletedRunCount+1,Engine.Epoch.AddSeconds(now)));
  Console.WriteLine($"{mode}/{seed} reset={s.Account.CompletedRunCount+1} depth={s.Run.HighestResetDepth} t={now:F1} RP={prep.Reward}");runStart=now;locStart=now;lastProgress=now;lastDamage=now;farmUntil=0;continue;
 }
 if(now-lastBuy>=5){lastBuy=now;var budget=s.Run.Exp;
  // Balanced four-stat spending, rather than importing the save's purchased levels.
  foreach(var stat in Enum.GetValues<PrimaryStatKind>()){s=session.CaptureAtSafePoint();var id=PrimaryStatProgression.Id(stat);long owned=s.Run.PurchasedStats.GetValueOrDefault(id);var share=budget.Divide(GameNumber.FromInt64(4));long n=StatPurchaseQuote.Affordable(stat,owned,GameNumber.Min(s.Run.Exp,share),engine.Balance);if(n>0){spent=spent.Add(StatPurchaseQuote.TotalCost(stat,owned,n,engine.Balance));Execute(new BuyStatUpgradeCommand(Id(),s.Revision,stat,n));}}
 }
 s=session.CaptureAtSafePoint();
 if(farmUntil>0&&now>=farmUntil){Execute(new SetAutoPushCommand(Id(),s.Revision,true));farmUntil=0;lastProgress=now;continue;}
 if(mode!="prep"&&!EndlessContent.IsStage(s.Run.SelectedStageId)&&farmUntil==0&&now-lastProgress>=900&&now-lastDamage>=900){
  blockers.Add(new{at=now,state=Summary(s),enemies=s.Combat.Actors.Where(a=>!a.IsHero).Select(a=>new{id=a.DefinitionId.Value,hp=a.Hp.ToString(),max=a.MaxHp.ToString()})});
  if(boosted){var same=blockers.Select(x=>JsonSerializer.SerializeToElement(x,json)).Where(x=>x.GetProperty("state").GetProperty("depth").GetInt32()==s.Run.HighestResetDepth).ToArray();
   if(same.Length>=3&&now-same[0].GetProperty("at").GetDouble()>=43200){stop="campaign_repeated_wall_12h";break;}}
  var world=session.ReadWorldScreen();var farm=world.Locations.SelectMany(x=>x.Stages).LastOrDefault(x=>x.Completed&&x.Accessible&&!x.Boss&&!x.Id.StartsWith(EndlessContent.StageId.Value,StringComparison.Ordinal));
  if(farm!=null){Execute(new FarmStageCommand(Id(),s.Revision,world.RunId,world.CurrentStageId,new ContentId(farm.Id)));farmUntil=now+1800;continue;}
 }
 if(boosted&&args.Contains("--reset-start")&&!EndlessContent.IsStage(s.Run.SelectedStageId)&&farmUntil==0&&now-lastProgress>=43200){blockers.Add(new{at=now,state=Summary(s),lowestHp,enemies=s.Combat.Actors.Where(a=>!a.IsHero).Select(a=>new{id=a.DefinitionId.Value,hp=a.Hp.ToString(),max=a.MaxHp.ToString()})});stop="campaign_fight_over_twelve_hours";break;}
 if((boosted||directEndless)&&EndlessContent.IsStage(s.Run.SelectedStageId)&&now-lastProgress>=43200){blockers.Add(new{at=now,state=Summary(s),lowestHp,enemies=s.Combat.Actors.Where(a=>!a.IsHero).Select(a=>new{id=a.DefinitionId.Value,hp=a.Hp.ToString(),max=a.MaxHp.ToString()})});stop="endless_wave_over_twelve_hours";break;}
 var before=session.CaptureAtSafePoint();var result=loop.Advance(SimDuration.FromSeconds(mode=="prep"?1:5));steps++;
 s=session.CaptureAtSafePoint();double elapsed=(s.Combat.Time.Microseconds-before.Combat.Time.Microseconds)/1e6;now+=elapsed;
 if(result==null||elapsed==0&&result.Advance.ProcessedEvents==0&&s.Revision==before.Revision){stop="cannot_advance";break;}
 if(result.Advance.Status==AdvanceStatus.Faulted)throw new Exception(result.Advance.Diagnostic);
 events+=result.Advance.ProcessedEvents;if(result.HeroWasDowned)downs++;
 string hpKey=s.Run.SelectedStageId.Value+":"+s.Combat.EncounterId.Value;
 if(hpKey!=hpEncounter){hpEncounter=hpKey;lowestHp=1;lastDamage=now;}
 var enemies=s.Combat.Actors.Where(a=>!a.IsHero).ToArray();if(enemies.Length>0){var max=enemies.Aggregate(GameNumber.Zero,(sum,a)=>sum.Add(a.MaxHp));var hp=enemies.Aggregate(GameNumber.Zero,(sum,a)=>sum.Add(a.Hp));double ratio=hp.Divide(max).ToBoundedDouble();if(ratio<=lowestHp-.01){lowestHp=ratio;lastDamage=now;}}
 var delta=s.Run.Exp.Subtract(before.Run.Exp);if(delta.CompareTo(GameNumber.Zero)>0)earned=earned.Add(delta);
 if(s.Run.HighestResetDepth>before.Run.HighestResetDepth||s.Run.CompletedStages.Count>before.Run.CompletedStages.Count||s.Run.EndlessCleared>before.Run.EndlessCleared)lastProgress=now;
 foreach(var boss in s.Run.CompletedStages.Except(before.Run.CompletedStages).Where(x=>engine.Content.Stages[x].IsBossStage)){rows.Add(new{boss=boss.Value,at=now,seconds=now-locStart,downs,earned=earned.ToString(),sales=sales.ToString(),state=Summary(s)});locStart=now;Console.WriteLine($"{mode}/{seed} {boss} t={now:F1}");}
 if(EndlessContent.IsStage(before.Run.SelectedStageId)){
  string type=string.Join("|",before.Combat.Actors.Where(a=>!a.IsHero).Select(a=>string.Join("+",engine.Content.Enemies[a.DefinitionId].PowerIds)).Order());
  if(!(before.Combat.EncounterId.Value??"").StartsWith("endless.",StringComparison.Ordinal))type=string.Join("|",s.Combat.Actors.Where(a=>!a.IsHero&&EndlessContent.IsEnemy(a.DefinitionId)).Select(a=>string.Join("+",engine.Content.Enemies[a.DefinitionId].PowerIds)).Order());
  var old=perType.GetValueOrDefault(type);int win=s.Run.EndlessCleared>before.Run.EndlessCleared?1:0;perType[type]=(old.wins+win,old.downs+(result.HeroWasDowned?1:0),old.seconds+elapsed);
  if(win>0){waves.Add(new{wave=s.Run.EndlessCleared,at=now,seconds=now-locStart,type,downs,earned=earned.ToString(),sales=sales.ToString(),rp=ResetRules.Reward(s).ToString()});locStart=now;if(s.Run.EndlessCleared%10==0)Console.WriteLine($"{mode}/{seed} e{s.Run.EndlessCleared} t={now:F1}");}
 }
 if(s.Run.EndlessCleared>=targetEndless){stop=$"e{targetEndless}_complete";break;}
}}
catch(Exception ex){error=ex.ToString();stop="error";}
if(stop=="running")stop="time_limit";
Save();Console.WriteLine($"DONE {mode}/{seed}: {stop}, t={now:F1}, {error}");
