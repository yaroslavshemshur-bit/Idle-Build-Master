using Bots;
using IBM.Application;
using IBM.Domain;
using System.Reflection;
using System.Text.Json;

try {
var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
var engine=new Engine(root);int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;}
ContentId Id(string id)=>new(id);
GameNumber N(long n)=>GameNumber.FromInt64(n);
GameState Current(GameSession s)=>(GameState)typeof(GameSession).GetField("_state",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(s);
var receive=typeof(GameSession).GetMethod("ReceiveEquipment",BindingFlags.Instance|BindingFlags.NonPublic);
var json=new JsonSerializerOptions{IncludeFields=true};
string Encode(GameState s)=>JsonSerializer.Serialize(GameSnapshotDto.FromState(s,engine.Content.MechanicalHash),json);
GameState Reload(GameState s)=>JsonSerializer.Deserialize<GameSnapshotDto>(Encode(s),json).ToState(engine.Content,engine.Versions);
void Drop(GameSession session,int level)
{
    var state=Current(session);
    var roll=new RewardRollDefinition(engine.Content.LootTables.Keys.First(),1,1,level,true,new[]{1d,0,0,0,0,0,0});
    var item=new ProceduralGearGenerator(engine.Content,engine.Balance).Generate(Id("procedural-weapon"),roll,new FixedRandom(),state.Account.Shop);
    item.InstanceId=state.Run.NextItemSequence++;item.SourceLocationId=engine.Content.Stages[state.Run.SelectedStageId].LocationId;item.SaleExp=N(level);
    // Exercise the shared production receipt used by online and offline reward grants.
    receive.Invoke(session,new object[]{state,item});
}
int[] Levels(GameSession s){var state=Current(s);return state.Run.PendingEquipment.Select(id=>state.Run.Inventory.Single(i=>i.InstanceId==id).ItemLevel).ToArray();}
void Queue(GameSession s,params int[] expected)=>Check(Levels(s).SequenceEqual(expected),"queue expected "+string.Join(",",expected)+"; actual "+string.Join(",",Levels(s)));

{
 var s=engine.Create(10);Drop(s,10);Drop(s,5);Drop(s,12);Drop(s,12);Queue(s,12,10,5,12);
 var before=Encode(Current(s));var revision=s.ReadView().Revision;
 s.SetEquipmentInspection(Current(s).Run.RunId,Current(s).Run.PendingEquipment[0]);
 Check(Encode(Current(s))==before&&s.ReadView().Revision==revision,"inspection does not mutate persisted state or revision");
 Drop(s,100);Drop(s,110);Queue(s,12,110,100,10,5,12);
 var candidate=s.ReadPendingEquipment(engine.Balance).Candidate.InstanceId;
 Check(candidate==Current(s).Run.PendingEquipment[0],"visible lower-level candidate retained");
 var sale=s.Execute(new ResolveEquipmentCommand("sell-pinned",s.ReadView().Revision,Current(s).Run.RunId,candidate,true));
 Check(sale.Status==CommandStatus.Applied,"decision still accepts pinned candidate");
 Queue(s,110,100,10,5,12);
 var restored=engine.Restore(Reload(Current(s)));Queue(restored,110,100,10,5,12);
 Drop(restored,120);Queue(restored,120,110,100,10,5,12);
}
{
 var s=engine.Create(11);Drop(s,100);Drop(s,50);
 s.SetEquipmentInspection(Current(s).Run.RunId,Current(s).Run.PendingEquipment[0]);
 Drop(s,75);Queue(s,100,75,50);Drop(s,80);Queue(s,100,80,75,50);
 s.SetEquipmentInspection(null,0);Drop(s,150);Queue(s,150,100,80,75,50);
 s.SetEquipmentInspection("old-run",Current(s).Run.PendingEquipment[0]);Drop(s,160);Queue(s,160,150,100,80,75,50);
}
{
 var s=engine.Create(12);Drop(s,10);
 s.SetEquipmentInspection(Current(s).Run.RunId,Current(s).Run.PendingEquipment[0]);
 Drop(s,9);Drop(s,8);Drop(s,7);Queue(s,10,9,8,7);
 Current(s).Account.Shop.AutoSell=1;Current(s).Account.Shop.AutoSellBelowLevel=20;
 var exp=Current(s).Run.Exp;Drop(s,15);Queue(s,10,9,8,7);
 Check(Current(s).Run.Exp==exp.Add(N(15)),"auto-sale is unchanged");
}
GameState Offered()
{
 var state=engine.Create(20).CaptureAtSafePoint();var mile=engine.Content.Locations.Values.First().Milestones.First().Id;
 state.Run.PendingPowerChoiceMilestones.Add(mile);state.Run.ActivePowerOfferMilestoneId=mile;
 foreach(var p in engine.Content.Powers.Keys.Take(3)){state.Run.PendingPowerOffer.Add(p);state.Account.UnlockedPowers.Add(p);}
 state.Account.ResetPoints=N(1000000);state.Account.Rewards.Balance=100000;state.Run.Exp=N(10000);
 state.Account.DefeatedBosses.Add(Id("location-01.boss"));
 return state;
}
foreach(int batch in new[]{1,10,0})
{
 var state=Offered();var offer=state.Run.PendingPowerOffer.ToArray();var s=engine.Restore(state);
 var result=s.Execute(new PurchaseResetUpgradeCommand("rp-"+batch,state.Revision,state.Run.RunId,"str",batch,0),purchaseBalance:engine.Balance);
 for(int i=0;result.Status==CommandStatus.Pending&&i<1000;i++)result=s.AdvanceResetPurchaseCalculation(1000,null,engine.Balance)??result;
 Check(result.Status==CommandStatus.Applied,"RP purchase during choice, batch "+batch+": "+result.Reason);
 Check(s.CaptureAtSafePoint().Run.PendingPowerOffer.SequenceEqual(offer),"RP leaves power offer intact");
 Check(ResetRules.Level(s.CaptureAtSafePoint().Account,"str")>0,"RP level applied");
}
{
 var state=Offered();var s=engine.Restore(state);var offer=state.Run.PendingPowerOffer.ToArray();
 var shop=s.Execute(new PurchaseShopCommand("crystals",s.ReadView().Revision,s.QuoteShop("str")),purchaseBalance:engine.Balance);
 Check(shop.Status==CommandStatus.Applied,"crystal improvement during choice");
 Check(s.CaptureAtSafePoint().Run.PendingPowerOffer.SequenceEqual(offer),"shop leaves choice intact");
 var stat=s.Execute(new BuyStatUpgradeCommand("exp",s.ReadView().Revision,PrimaryStatKind.Strength,1),purchaseBalance:engine.Balance);
 Check(stat.Status==CommandStatus.Applied,"EXP improvement during choice");
}
{
 var state=Offered();state.Combat=new CatalogEncounterFactory(engine.Content,engine.Balance,0,1).Prepare(state).Combat;
 var s=engine.Restore(state);var transition=engine.Transition();
 var rp=s.Execute(new PurchaseResetUpgradeCommand("live-rp",state.Revision,state.Run.RunId,"vit",1,0),transition,engine.Balance,transition);
 for(int i=0;rp.Status==CommandStatus.Pending&&i<1000;i++)rp=s.AdvanceResetPurchaseCalculation(1000,null,engine.Balance,transition,transition)??rp;
 Check(rp.Status==CommandStatus.Applied,"live RP vitality purchase with pending power");
 var shop=s.Execute(new PurchaseShopCommand("live-crystals",s.ReadView().Revision,s.QuoteShop("vit")),transition,engine.Balance,transition);
 Check(shop.Status==CommandStatus.Applied,"live crystal vitality purchase with pending power");
 Check(s.CaptureAtSafePoint().Run.PendingPowerOffer.SequenceEqual(state.Run.PendingPowerOffer),"live build transitions retain pending choice");
}
{
 var state=Offered();state.Account.ResetUnlocked=true;state.Run.HighestResetDepth=100;
 var s=engine.Restore(state);var prep=s.ReadResetPreparation(engine.Balance);
 Check(prep.CanPrepare&&prep.CanReset,"reset preparation is available before choosing a power");
 var command=new ConfirmResetCommand("pending-reset",s.ReadView().Revision,prep.RunId,prep.ContextId,Array.Empty<ContentId>(),"new-reset-run",55,Engine.Epoch);
 GameState persisted=null;
 var result=s.ExecutePersisted(command,snapshot=>persisted=Reload(snapshot),engine.Balance);
 Check(result.Status==CommandStatus.Applied,"reset executes with an outstanding power offer");
 Check(persisted!=null&&persisted.Run.RunId=="new-reset-run","reset and its receipt persist atomically");
 Check(persisted.Run.PendingPowerOffer.Count==0&&persisted.Run.PendingPowerChoiceMilestones.Count==0,"old-run unchosen offers are discarded on reset");
 Check(persisted.Run.OwnedPowers.Count==0,"an unchosen power is not granted or carried for free");
 Check(persisted.Account.LastReset.PreviousRunId==state.Run.RunId,"reset receipt keeps the previous run identity");
}
{
 var s=engine.Create(30);var data=s.ReadWorldScreen();var stage=data.Locations.SelectMany(l=>l.Stages).Single(x=>x.Id=="location-01.stage-02");
 Check(stage.MinItemLevel==7&&stage.MaxItemLevel==14,"actual item levels, not stage or location number");
 var c=engine.Content;
 var noDrops=new ContentCatalog(c.Locations.Values,c.Stages.Values,c.Encounters.Values,c.Enemies.Values,c.Effects.Values,c.Powers.Values,c.Items.Values,c.LootTables.Values,c.StartingStageId,c.Balance,c.BossCycles.Values,Array.Empty<EncounterRewardProfileDefinition>(),c.PowerExpModifiers.Values,c.Affixes.Values,c.AffixRepeatPolicy);
 var empty=new GameSession(s.CaptureAtSafePoint(),noDrops,engine.Reset,engine.Shop).ReadWorldScreen().Locations.SelectMany(l=>l.Stages).Single(x=>x.Id=="location-01.stage-01");
 Check(empty.MinItemLevel==null&&empty.MaxItemLevel==null,"no-drop stages are explicit");
 var before=Encode(s.CaptureAtSafePoint());s.ReadWorldScreen();Check(Encode(s.CaptureAtSafePoint())==before,"world query is read only, RNG included");
 foreach(var loc in data.Locations.Where(l=>l.Id!="location-09"))
 foreach(var row in new[]{loc.Stages.First(),loc.Stages.Last()})
 {
  var authored=engine.Content.Stages[Id(row.Id)];
  foreach(var encounterId in new[]{authored.EncounterIds.First(),authored.EncounterIds.Last()})
  {
   var reward=engine.Rewards.Resolve(engine.Content.Encounters[encounterId],s.CaptureAtSafePoint(),new FixedRandom(.001));
   Check(reward.ExpGranted.CompareTo(row.MinBattleExp)>=0&&reward.ExpGranted.CompareTo(row.MaxBattleExp)<=0,"real EXP belongs to preview range: "+row.Id);
   foreach(var item in reward.Items)Check(item.ItemLevel>=row.MinItemLevel&&item.ItemLevel<=row.MaxItemLevel,"real item belongs to preview level range");
  }
 }
 var state=s.CaptureAtSafePoint();state.Run.OwnedPowers.Add(Id("P009"));state.Account.UnlockedPowers.Add(Id("P009"));
 var boosted=engine.Restore(state).ReadWorldScreen().Locations.SelectMany(l=>l.Stages).Single(x=>x.Id==stage.Id);
 Check(boosted.MinBattleExp==stage.MinBattleExp.Multiply(N(5))&&boosted.MaxBattleExp==stage.MaxBattleExp.Multiply(N(5)),"preview uses current EXP power bonus");
 var farmState=s.CaptureAtSafePoint();farmState.Run.CompletedStages.Add(Id(stage.Id));
 var farm=engine.Restore(farmState).ReadWorldScreen().Locations.SelectMany(l=>l.Stages).Single(x=>x.Id==stage.Id);
 var endEncounter=engine.Content.Encounters[engine.Content.Stages[Id(stage.Id)].EncounterIds.Last()];
 var endReward=engine.Rewards.Resolve(endEncounter,farmState,new FixedRandom(.001));
 Check(farm.MinBattleExp==endReward.ExpGranted&&farm.MaxBattleExp==endReward.ExpGranted,"completed stage previews the real repeat-farm reward");
 Check(endReward.Items.All(item=>item.ItemLevel==farm.MinItemLevel&&item.ItemLevel==farm.MaxItemLevel),"repeat-farm previews end-profile equipment level");
 Current(s).Account.ResetUpgrades[Id("compression")]=9;
 var compressed=s.ReadWorldScreen().Locations.SelectMany(l=>l.Stages).Single(x=>x.Id==stage.Id);
 Check(compressed.MinBattleExp==endReward.ExpGranted&&compressed.MaxBattleExp==endReward.ExpGranted,"preview cache follows changed encounter compression");
 state.Run.CompletedStages.Add(EndlessContent.GateId);state.Run.SelectedStageId=EndlessContent.StageId;state.Run.EndlessLevel=11;state.Run.EndlessCleared=10;
 var endless=engine.Restore(state).ReadWorldScreen().Locations.Single(l=>l.Id=="location-09").Stages.Single(x=>x.Number==11);
 Check(endless.MinItemLevel==EndlessContent.EconomyLevel(11,engine.Balance),"endless item level uses equipment economy band");
 Check(endless.MinItemLevel!=11&&endless.MinItemLevel!=9,"endless does not confuse level with address/location");
}
Console.WriteLine("PASS "+checks+" November 7 assertions: pinned queue, upgrades during choice, actual reward previews. No Unity Play/device run.");
} catch(Exception error) {
 Console.Error.WriteLine("FAIL November07Checks: "+error.Message);
 Environment.ExitCode=1;
}
sealed class FixedRandom:IRandomStream
{
 readonly double value;public FixedRandom(double value=.99){this.value=value;}
 public uint NextUInt32()=>0;
 public uint NextBounded(uint bound)=>0;
 public double NextUnitDouble()=>value;
}
