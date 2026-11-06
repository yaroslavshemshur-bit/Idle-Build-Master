using Bots;
using IBM.Application;
using IBM.Domain;
try {
var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
var engine=new Engine(root);int checks=0;Console.WriteLine("Catalog: "+engine.Content.MechanicalHash);
GameState Saved(GameState state){
 var options=new System.Text.Json.JsonSerializerOptions{IncludeFields=true};
 var json=System.Text.Json.JsonSerializer.Serialize(GameSnapshotDto.FromState(state,engine.Content.MechanicalHash),options);
 return System.Text.Json.JsonSerializer.Deserialize<GameSnapshotDto>(json,options).ToState(engine.Content,engine.Versions);
}
void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;}
GameNumber N(long n)=>GameNumber.FromInt64(n);
Check(engine.Balance.Require(new ContentId("power.tune.N21.grace_seconds"),BalanceValueKind.Number).Number==N(5),"five second authored window");
foreach(decimal seconds in new[]{0m,45m,59.999m,60m,90m,999999m}){
 var c=OfflineCalculator.Calculate(TimeSpan.FromTicks((long)(seconds*TimeSpan.TicksPerSecond)),.25m,1m,engine.Balance);
 Check(c.EligibleSeconds==(seconds<60?0:Math.Min(seconds,decimal.Parse(engine.Balance.Require(OfflineCalculator.MaxSecondsKey,BalanceValueKind.DurationSeconds).Number.ToString(),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture))),"eligible "+seconds);
 if(seconds<60)Check(c.VirtualClears==0&&c.Residual==.25m,"short residual "+seconds);
}
var reward=new CatalogEncounterRewardPolicy(engine.Content,new ProceduralGearGenerator(engine.Content,engine.Balance));
var session=engine.Create(42);var now=Engine.Epoch;
for(int i=0;i<3;i++){
 session.MarkOfflineDeparture(now);session.MarkOfflineDeparture(now.AddSeconds(10));
 var result=session.SettleOfflineReturn(now.AddSeconds(45),engine.Balance,reward);
 Check(result.ExpGranted.IsZero,"short has no EXP");
 Check(session.ReadAdvertisements().Offer==null,"short has no offer");
 Check(!session.SettleOfflineReturn(now.AddSeconds(45),engine.Balance,reward).Applied,"duplicate return");now=now.AddSeconds(46);
}
foreach(var rarity in new[]{ItemRarity.Godlike,ItemRarity.Legendary,ItemRarity.Epic,ItemRarity.Rare,ItemRarity.Uncommon,ItemRarity.Common}){
 var success=(int)rarity;var draws=Enumerable.Repeat(.99,6-success).Concat(success==1?Array.Empty<double>():new[]{0d}).ToArray();
 var rng=new Draws(draws);Check(ProceduralGearGenerator.SelectRarity(rng,null)==rarity,"rarity "+rarity);
 Check(rng.Used==(rarity==ItemRarity.Common?5:7-success),"stops after success "+rarity);
}
foreach(int mask in Enumerable.Range(0,8)){
 var shop=new ShopState{Legendary=mask&1,Epic=(mask>>1)&1,Rare=(mask>>2)&1};
 foreach(var row in new[]{(ItemRarity.Legendary,1,(mask&1)>0?.10:.05),(ItemRarity.Epic,2,(mask&2)>0?.20:.10),(ItemRarity.Rare,3,(mask&4)>0?.40:.20)}){
  var fail=Enumerable.Repeat(.99,row.Item2).ToArray();
  Check(ProceduralGearGenerator.SelectRarity(new Draws(fail.Concat(new[]{row.Item3-1e-8})),shop)==row.Item1,"below conditional boundary");
  Check(ProceduralGearGenerator.SelectRarity(new Draws(fail.Concat(new[]{row.Item3,.99,.99,.99})),shop)!=row.Item1,"at conditional boundary");
 }
}
CombatState Battle(bool heroAttack){
 var c=new CombatState(new ContentId("fixture"),new SimTime(0),new[]{
  new ActorState{InstanceId=1,DefinitionId=new ContentId("hero"),IsHero=true,Hp=N(10000),MaxHp=N(10000),RegenAnchorHp=N(10000)},
  new ActorState{InstanceId=2,DefinitionId=engine.Content.Enemies.Keys.First(),Hp=N(10000),MaxHp=N(10000),RegenAnchorHp=N(10000),DistanceFromHero=1}});
 var a=c.Actors[heroAttack?0:1];a.AttackClockRevision=1;a.NextAttackAt=new SimTime(0);
 var q=SimulationScheduler.Restore(c.Time,c.NextScheduleSequence,c.PendingEvents);
 q.Schedule(new SimTime(0),0,ScheduledEventKind.Attack,new InstanceId(a.InstanceId),1,a.DefinitionId);
 c.PendingEvents.AddRange(q.CapturePending());c.NextScheduleSequence=q.NextSequence;return c;
}
CombatTimelineResult Step(CombatState c,string power,FixedStats stats,long at,SessionRandomState rng=null){
 var run=engine.Create(1).CaptureAtSafePoint().Run;if(power!=null)run.OwnedPowers.Add(new ContentId(power));
 // Select an initial hit; no Monte Carlo or balance run.
 if(rng==null)for(ulong seed=1;;seed++){var candidate=SessionRandomState.Create(seed);if(Pcg32.Restore(candidate.Combat.State,candidate.Combat.Increment).NextUnitDouble()<.5){rng=candidate;break;}}
 return CombatTimeline.Advance(c,rng,new SimTime(at),100,stats,new NearestCombatTargetPolicy(),engine.Balance,0,1,
  HeroDownedAttackClockPolicy.PauseRemaining,attackModifiers:new CatalogAttackModifierPolicy(engine.Content,run));
}
var reference=engine.Balance.Require(new ContentId("combat.block.reference"),BalanceValueKind.Number).Number;
foreach(var block in new[]{reference.Multiply(GameNumber.Create(899,-2)),reference.Multiply(N(9)),reference.Multiply(N(10))}){
 var stats=new FixedStats(N(100),block);var c=Battle(true);var r=Step(c,"N40",stats,0);
 Check(r.Attacks.Single().Result.Hit,"N40 deterministic hit");
 bool expected=block.CompareTo(reference.Multiply(N(9)))>=0;
 Check((r.Combat.Actors[1].BleedTicks==3)==expected,"N40 block boundary");
 if(expected){
  var hp=r.Combat.Actors[1].Hp;var ticks=r.Combat.PendingEvents.Where(e=>e.Kind==ScheduledEventKind.PeriodicTick).ToArray();
  r.Combat.PendingEvents.RemoveAll(e=>e.Kind==ScheduledEventKind.Attack);
  var end=Step(r.Combat,"N40",stats,3000000,r.Random);
  Check(end.Combat.Actors[1].BleedTicks==0,"three bleed ticks expire");
  Check(Math.Abs(hp.Subtract(end.Combat.Actors[1].Hp).ToBoundedDouble()-10)<1e-10,"ten percent total bleed");
 }
 Check(Step(c,null,stats,0).Combat.Actors[1].BleedTicks==0,"no N40 no bleed");
}
{
 var c=Battle(false);c.Actors[0].Hp=c.Actors[0].RegenAnchorHp=N(2000);
 var stats=new FixedStats(N(20000),GameNumber.Zero);var r=Step(c,"N21",stats,0);
 Check(r.Combat.DeferralUsed&&r.Combat.DeferralUntil.Microseconds==5000000,"N21 opens five seconds");
 Check(r.Combat.Actors[0].Life==ActorLifeState.Alive&&r.Combat.DeferredFatal,"N21 defers fatal hit");
 r.Combat.PendingEvents.RemoveAll(e=>e.Kind==ScheduledEventKind.Attack);
 var before=Step(r.Combat,"N21",stats,4999999,r.Random);Check(before.Combat.Actors[0].Life==ActorLifeState.Alive,"N21 protects until boundary");
 var after=Step(before.Combat,"N21",stats,5000000,before.Random);Check(after.Combat.Actors[0].Life!=ActorLifeState.Alive,"N21 deferred death at boundary");
 Check(Step(c,null,stats,0).Combat.Actors[0].Life!=ActorLifeState.Alive,"no N21 no protection");
}
var gear=new ProceduralGearGenerator(engine.Content,engine.Balance);
var roll=engine.Content.RewardProfiles.Values.SelectMany(x=>x.Rolls).First(x=>x.Procedural);
foreach(bool unique in new[]{false,true})foreach(int color in Enumerable.Range(1,6)){
 var draws=new[]{unique?0d:.5}.Concat(Enumerable.Repeat(.99,6-color)).Concat(color==1?Array.Empty<double>():new[]{0d});
 var item=gear.Generate(new ContentId("procedural-weapon"),roll,new Draws(draws),new ShopState());
 Check(CollectionRules.IsNamedItem(item.DefinitionId)==unique&&item.Rarity==(ItemRarity)color,"independent type and color");
 Check(item.AffixIds.Length==EquipmentAffixRules.Count(item.Rarity),"color affix count");
 var state=engine.Create(1).CaptureAtSafePoint();state.Account.Shop.AutoSell=1;state.Account.Shop.AutoSellBelowLevel=999999;
 var batch=new OfflineRewardBatch{StageId=engine.Content.StartingStageId,Clears=1};batch.Items.Add(item);
 state.Account.Advertisements.SettlementSequence=1;
 state.Account.Advertisements.Offer=new OfflineRewardOffer{Sequence=1,SettlementId="fixture",RunId=state.Run.RunId,AppliedCapSeconds=10800,EligibleSeconds=60,Batches=new(){batch}};
 var s=engine.Restore(state);var result=s.Execute(new ClaimOfflineRewardCommand("claim-unique",s.CaptureAtSafePoint().Revision,1));
 Check(result.Status==CommandStatus.Applied,"offline claim applies");var after=s.CaptureAtSafePoint();
 Check((after.Run.Inventory.Count==1)==unique,"unique never auto sold in any color");
 var saved=Saved(after);
 Check(saved.Run.Inventory.Count==after.Run.Inventory.Count,"colored identity survives reload");
}
foreach(bool adFirst in new[]{false,true}){
 var s=engine.Create(7);long utc=Engine.Epoch.Ticks;
 CommandResult Time(int claim)=>s.Execute(new RewardTimeCommand(Guid.NewGuid().ToString(),s.CaptureAtSafePoint().Revision,utc,utc,true,utc,claim));
 Check(Time(0).Status==CommandStatus.Applied,"daily day proof");
 Check(s.ReadRewards().TreasuryNotification,"daily initial badge");
 void Ad(){var state=s.CaptureAtSafePoint();var ads=s.ReadAdvertisements();
  Check(s.Execute(new StartAdvertisementCommand(Guid.NewGuid().ToString(),s.CaptureAtSafePoint().Revision,state.Account.ProfileId,state.Run.RunId,s.ReadRewards().Period,ads.AttemptSequence,"daily.crystals",utcTicks:utc)).Status==CommandStatus.Applied,"daily ad starts without activity gate");
  string id=s.ReadAdvertisements().Attempt.Id;
  Check(s.Execute(new AdvertisementCommand(Guid.NewGuid().ToString(),s.CaptureAtSafePoint().Revision,id,AdvertisementAction.Resolve,AdvertisementOutcome.VerifiedSuccess)).Status==CommandStatus.Applied,"daily ad success");
  long balance=s.ReadRewards().Balance;
  s.Execute(new AdvertisementCommand(Guid.NewGuid().ToString(),s.CaptureAtSafePoint().Revision,id,AdvertisementAction.Resolve,AdvertisementOutcome.VerifiedSuccess));
  Check(s.ReadRewards().Balance==balance,"duplicate callback no payout");
 }
 if(adFirst)Ad();else Check(Time(1).Status==CommandStatus.Applied,"daily free");
 Check(s.ReadRewards().TreasuryNotification&&s.ReadRewards().Balance==10,"one claim keeps badge");
 if(adFirst)Check(Time(1).Status==CommandStatus.Applied,"free after ad");else Ad();
 Check(!s.ReadRewards().TreasuryNotification&&s.ReadRewards().Balance==20,"both daily claims total twenty");
 Check(Time(2).Status==CommandStatus.Rejected,"advertisement cannot be claimed without ad");
 Check(Time(3).Status==CommandStatus.Rejected,"activity cannot pay before fifteen minutes");
 var reloaded=engine.Restore(Saved(s.CaptureAtSafePoint()));
 Check(!reloaded.ReadRewards().TreasuryNotification&&reloaded.ReadRewards().Balance==20,"daily receipts reload");
 long start=utc;utc+=AccountRewards.RequiredTicks;
 Check(s.Execute(new RewardTimeCommand(Guid.NewGuid().ToString(),s.ReadView().Revision,start,utc,true,utc,3)).Status==CommandStatus.Applied,"activity pays after fifteen minutes");
 Check(s.ReadRewards().Balance==35&&s.ReadRewards().ActivityRewardClaimed&&!s.ReadRewards().TreasuryNotification,"activity independent of both shop receipts");
 s=engine.Restore(Saved(s.CaptureAtSafePoint()));
 Check(s.ReadRewards().ActivityRewardClaimed&&Time(3).Status==CommandStatus.Rejected&&s.ReadRewards().Balance==35,"activity receipt prevents duplicate after reload");
 utc+=TimeSpan.TicksPerDay;Check(Time(0).Status==CommandStatus.Applied&&s.ReadRewards().TreasuryNotification,"new confirmed day badge");
 Check(!s.ReadRewards().ActivityRewardClaimed&&s.ReadRewards().ActiveTicks==0,"activity resets on new UTC day");
}
{
 var s=engine.Create(8);long start=Engine.Epoch.Ticks,end=start+AccountRewards.RequiredTicks;
 CommandResult Activity(bool active,int kind)=>s.Execute(new RewardTimeCommand(Guid.NewGuid().ToString(),s.ReadView().Revision,start,end,active,end,kind));
 Check(Activity(false,3).Status==CommandStatus.Rejected,"background interval cannot earn activity reward");
 Check(Activity(true,3).Status==CommandStatus.Applied,"activity can be claimed before shop rewards");
 Check(s.ReadRewards().Balance==15&&!s.ReadRewards().LoginClaimed&&!s.ReadRewards().ActiveClaimed&&s.ReadRewards().TreasuryNotification,"activity leaves both shop rewards available");
 Check(Activity(true,1).Status==CommandStatus.Applied&&s.ReadRewards().Balance==25,"shop free reward available after activity");
}
foreach(long purchases in new[]{0L,1L,100L}){
 var state=engine.Create(1).CaptureAtSafePoint();state.Run.PendingPowerOffer.Clear();state.Run.PendingPowerChoiceMilestones.Clear();state.Run.ActivePowerOfferMilestoneId=default;
 state.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Strength)]=purchases;state.Account.ResetUpgrades[new ContentId("str")]=2;
 var provider=new CatalogHeroStatSnapshotProvider(engine.Content,engine.Balance);
 var primary=provider.ReadPrimaryParameters(state.Run,state.Combat,state.Account)[0];
 Check(primary.Value==N(1+purchases).Multiply(N(3)),"linear RP applies to starting plus purchases "+purchases);
 Check(primary.Sources.Count(x=>x.Category=="reset"&&x.Modifier.Kind==StatModifierKind.Multiplier)==1,"one RP source");
 Check(ResetRules.Growth(purchases,PrimaryStatKind.Strength,state.Account)==N(purchases),"RP removed from purchase growth");
 state.Account.ResetUpgrades[new ContentId("amp.str")]=1;
 double expected=purchases==0?0:purchases*Math.Pow(Math.Max(1,purchases),ResetRules.AmplifierExponent(1,state.Account.ResetTuning));
 Check(Math.Abs(ResetRules.Growth(purchases,PrimaryStatKind.Strength,state.Account).ToBoundedDouble()-expected)<1e-9,"purchase exponent only");
}
{
 var state=engine.Create(1).CaptureAtSafePoint();state.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Strength)]=100;
 state.Account.ResetUpgrades[new ContentId("str")]=2;
 var provider=new CatalogHeroStatSnapshotProvider(engine.Content,engine.Balance);
 var item=new ItemInstanceState{InstanceId=1,DefinitionId=new ContentId("procedural-weapon"),ItemLevel=100,Procedural=true,Rarity=ItemRarity.Common,AffixIds=new[]{new ContentId("affix.strength")}};
 state.Run.Inventory.Add(item);state.Run.EquippedItems["Weapon"]=1;state.Run.NextItemSequence=2;
 var flat=gear.ResolveAffix(item.AffixIds[0],item.ItemLevel).Amount;
 Check(provider.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Strength,state.Account)==N(101).Add(flat).Multiply(N(3)),"equipment flat receives global RP once");
 var primary=provider.ReadPrimaryParameters(state.Run,state.Combat,state.Account)[0];
 var mods=primary.Sources.Select(x=>x.Modifier).Where(x=>x.Kind==StatModifierKind.Multiplier).ToList();mods.Add(new StatModifier(CombatStat.Strength,StatModifierKind.Flat,N(50)));
 var resolver=new CombatStatResolver(new PrimaryAttributes(N(101),N(1),N(1),N(1)),engine.Balance,mods);
 Check(resolver.Resolve(CombatStat.Strength)==N(453),"owner simple example 453");
 state.Account.ResetUpgrades[new ContentId("amp.str")]=1;var growth=ResetRules.Growth(100,PrimaryStatKind.Strength,state.Account);
 mods.Add(new StatModifier(CombatStat.Strength,StatModifierKind.Multiplier,GameNumber.Create(15,-1)));
 mods.Add(new StatModifier(CombatStat.Strength,StatModifierKind.Multiplier,GameNumber.Create(12,-1)));
 mods.Add(new StatModifier(CombatStat.Strength,StatModifierKind.Multiplier,N(2)));
 resolver=new CombatStatResolver(new PrimaryAttributes(N(1).Add(growth),N(1),N(1),N(1)),engine.Balance,mods);
 Check(Math.Abs(resolver.Resolve(CombatStat.Strength).ToBoundedDouble()-1681.699632)<.01,"owner full example 1681.7");
 Check(CombatMath.RebaseCurrentHp(N(25),N(100),N(300))==N(75),"HP fraction on stat change");
 var conversions=new[]{new StatModifier(CombatStat.Strength,StatModifierKind.Multiplier,N(3)),new StatModifier(CombatStat.Vitality,StatModifierKind.Conversion,GameNumber.Create(5,-1),CombatStat.Strength),new StatModifier(CombatStat.Vitality,StatModifierKind.Multiplier,N(2))};
 resolver=new CombatStatResolver(new PrimaryAttributes(N(10),N(1),N(1),N(1)),engine.Balance,conversions);
 Check(resolver.Resolve(CombatStat.Vitality)==N(32),"conversion consumes resolved source and applies destination once");
 foreach(var operation in new[]{EffectOperation.ReservePrimaries,EffectOperation.BalancePrimaries}){
  var power=engine.Content.Powers.Values.First(x=>x.EffectIds.Any(id=>engine.Content.Effects[id].Operation==operation));
  var a=engine.Create(1).CaptureAtSafePoint();a.Run.OwnedPowers.Add(power.Id);a.Run.Exp=N(100000);a.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Strength)]=100;
  var original=provider.ResolvePrimary(a.Run,a.Combat,PrimaryStatKind.Strength,a.Account);a.Account.ResetUpgrades[new ContentId("str")]=2;
  Check(provider.ResolvePrimary(a.Run,a.Combat,PrimaryStatKind.Strength,a.Account)==original.Multiply(N(3)),"base-consuming power applies global RP once "+power.Id);
 }
}
foreach(string product in new[]{"legendary","unique"}){
 var s=engine.Create(5);var q=s.QuoteShop(product);Check(q.Price==(product=="legendary"?800:1600),"find price");
 Check(s.Execute(new PurchaseShopCommand("poor",s.CaptureAtSafePoint().Revision,q)).Status==CommandStatus.Rejected,"insufficient crystals");
 var state=s.CaptureAtSafePoint();state.Account.Rewards.Balance=5000;s=engine.Restore(state);q=s.QuoteShop(product);
 Check(s.Execute(new PurchaseShopCommand("buy",state.Revision,q)).Status==CommandStatus.Applied,"one time purchase");
 long balance=s.ReadRewards().Balance;s.Execute(new PurchaseShopCommand("repeat",s.CaptureAtSafePoint().Revision,q));
 Check(s.ReadRewards().Balance==balance&&s.ReadShop().Level(product)==1,"repeat cannot debit");
 var reload=engine.Restore(Saved(s.CaptureAtSafePoint()));
 Check(reload.ReadShop().Level(product)==1&&reload.QuoteShop(product).Max,"find right reload");
}
foreach(bool withoutVideo in new[]{false,true})foreach(var outcome in new[]{AdvertisementOutcome.Cancelled,AdvertisementOutcome.Failed,AdvertisementOutcome.Unknown,AdvertisementOutcome.VerifiedSuccess}){
 var state=engine.Create(11).CaptureAtSafePoint();state.Account.Shop.NoAdsOwned=withoutVideo;var s=engine.Restore(state);long utc=Engine.Epoch.Ticks;
 s.Execute(new RewardTimeCommand("proof",state.Revision,utc,utc,true,utc));state=s.CaptureAtSafePoint();
 Check(s.Execute(new StartAdvertisementCommand("start",state.Revision,state.Account.ProfileId,state.Run.RunId,s.ReadRewards().Period,0,"daily.crystals",withoutVideo,utc)).Status==CommandStatus.Applied,"daily ad/NoAds start");
 if(!withoutVideo){string id=s.ReadAdvertisements().Attempt.Id;s.Execute(new AdvertisementCommand("resolve",s.CaptureAtSafePoint().Revision,id,AdvertisementAction.Resolve,outcome));}
 bool paid=withoutVideo||outcome==AdvertisementOutcome.VerifiedSuccess;
 Check(s.ReadRewards().Balance==(paid?10:0)&&s.ReadRewards().ActiveClaimed==paid,"ad outcome payout and receipt");
}
// One N07 proc is 0.4% of maximum HP, in addition to the four ordinary attacks.
foreach(long maxHp in new[]{10000L,100000L}){
 var c=Battle(true);c.Actors[1].Hp=c.Actors[1].MaxHp=c.Actors[1].RegenAnchorHp=N(maxHp);
 var stats=new FixedStats(N(100),reference.Multiply(N(100)));GameNumber total=GameNumber.Zero;
 for(int i=0;i<8;i++){
  c.PendingEvents.RemoveAll(e=>e.Kind==ScheduledEventKind.Attack);var hero=c.Actors[0];hero.AttackClockRevision++;hero.NextAttackAt=new SimTime(i*1000000L);
  var q=SimulationScheduler.Restore(c.Time,c.NextScheduleSequence,c.PendingEvents);q.Schedule(hero.NextAttackAt,0,ScheduledEventKind.Attack,new InstanceId(1),hero.AttackClockRevision,hero.DefinitionId);c.NextScheduleSequence=q.NextSequence;c.PendingEvents.Clear();c.PendingEvents.AddRange(q.CapturePending());
  var r=Step(c,"N07",stats,i*1000000L);total=total.Add(r.Attacks.Single().Result.Damage.ActualHpLost);c=r.Combat;
  if(i==2)Check(c.Actors[1].Hp==N(maxHp).Subtract(total),"N07 no early proc");
  if(i==3||i==7)Check(Math.Abs(N(maxHp).Subtract(c.Actors[1].Hp).Subtract(total).ToBoundedDouble()-maxHp*.004*(i==3?1:2))<1e-8,"N07 correct repeated proc bypasses block");
 }
}
foreach(int uniqueUpgrade in new[]{0,1})foreach(bool below in new[]{false,true}){
 double chance=EquipmentRarityRules.UniqueBaseChance*(uniqueUpgrade+1);
 var item=gear.Generate(new ContentId("procedural-weapon"),roll,new Draws(new[]{below?chance-1e-8:chance}.Concat(Enumerable.Repeat(.99,5))),new ShopState{Unique=uniqueUpgrade});
 Check(CollectionRules.IsNamedItem(item.DefinitionId)==below,"unique type boundary and purchase");
}
foreach(var pair in new[]{(ItemRarity.Godlike,0,.01),(ItemRarity.Uncommon,4,.30)})foreach(bool below in new[]{false,true}){
 var rng=new Draws(Enumerable.Repeat(.99,pair.Item2).Concat(new[]{below?pair.Item3-1e-8:pair.Item3}).Concat(Enumerable.Repeat(.99,5)));
 Check((ProceduralGearGenerator.SelectRarity(rng,null)==pair.Item1)==below,"remaining color boundary");
}
{
 var s=engine.Create(8);var state=s.CaptureAtSafePoint();var item=gear.Generate(new ContentId("procedural-weapon"),roll,new Draws(new[]{0d,.99,.99,.99,.99,.99}),null);
 state.Account.Shop.AutoSell=1;state.Account.Shop.AutoSellBelowLevel=99999;
 var batch=new OfflineRewardBatch{StageId=engine.Content.StartingStageId,Clears=1};batch.Items.Add(item);
 state.Account.Advertisements.SettlementSequence=1;state.Account.Advertisements.Offer=new OfflineRewardOffer{Sequence=1,SettlementId="manual",RunId=state.Run.RunId,AppliedCapSeconds=10800,Batches=new(){batch}};
 s=engine.Restore(state);s.Execute(new ClaimOfflineRewardCommand("claim",state.Revision,1));state=s.CaptureAtSafePoint();
 Check(s.Execute(new ResolveEquipmentCommand("manual-sell",state.Revision,state.Run.RunId,state.Run.Inventory.Single().InstanceId,true),purchaseBalance:engine.Balance).Status==CommandStatus.Applied,"manual unique sale remains available");
 Check(s.CaptureAtSafePoint().Run.Inventory.Count==0,"manual unique removed once");
}
{
 var state=engine.Create(12).CaptureAtSafePoint();state.Account.Shop.Unique=state.Account.Shop.Legendary=1;state.Account.ResetUnlocked=true;state.Run.HighestResetDepth=100;
 state.Run.PendingPowerOffer.Clear();state.Run.PendingPowerChoiceMilestones.Clear();state.Run.ActivePowerOfferMilestoneId=default;
 var s=engine.Restore(state);var prep=s.ReadResetPreparation(engine.Balance);
 var r=s.Execute(new ConfirmResetCommand("shop-right-reset",state.Revision,prep.RunId,prep.ContextId,Array.Empty<ContentId>(),"after-shop-reset",42,Engine.Epoch),engine.Transition(),engine.Balance,engine.Transition());
 Check(r.Status==CommandStatus.Applied,"reset with find rights");s=engine.Restore(Saved(s.CaptureAtSafePoint()));
 Check(s.ReadShop().Unique==1&&s.ReadShop().Legendary==1,"find rights survive reset and JSON reload");
}
{
 var state=engine.Create(13).CaptureAtSafePoint();state.Account.Advertisements.SettlementSequence=1;
 state.Account.Advertisements.Offer=new OfflineRewardOffer{Sequence=1,SettlementId="save-failure",RunId=state.Run.RunId,AppliedCapSeconds=10800,EligibleSeconds=90,Exp=N(25)};
 var s=engine.Restore(state);bool fail=true;
 var runtime=new AdvertisementRuntime(()=>s.ReadAdvertisements(),command=>{
  if(fail&&command is AdvertisementCommand)throw new IOException("isolated save failure");return s.Execute(command);
 },()=>s.CaptureAtSafePoint().Revision,()=>0,_=>{},new SuccessfulAd());
 runtime.Start(state.Account.ProfileId,state.Run.RunId).GetAwaiter().GetResult();
 Check(s.ReadAdvertisements().Offer!=null&&s.ReadAdvertisements().Pending&&s.CaptureAtSafePoint().Run.Exp.IsZero,"offline save failure keeps offer and no payout");
 fail=false;runtime.Tick();Check(s.ReadAdvertisements().Offer==null&&s.CaptureAtSafePoint().Run.Exp==N(50),"retry atomically consumes offer and doubles once");
 runtime.Tick();Check(s.CaptureAtSafePoint().Run.Exp==N(50),"repeated success tick cannot repay offline");
}
{
 var state=engine.Create(14).CaptureAtSafePoint();state.Run.OwnedPowers.Add(new ContentId("N21"));state.Account.UnlockedPowers.Add(new ContentId("N21"));
 var factory=new CatalogEncounterFactory(engine.Content,engine.Balance,engine.Integer("gameplay.priority.attack"),engine.Integer("gameplay.priority.boss"));state.Combat=factory.Prepare(state).Combat;
 state.Combat.DeferralUsed=true;state.Combat.DeferredFatal=true;state.Combat.DeferralUntil=new SimTime(5000000);
 var hero=state.Combat.Actors.Single(a=>a.IsHero);hero.Hp=hero.RegenAnchorHp=GameNumber.One;
 var scheduler=SimulationScheduler.Restore(state.Combat.Time,state.Combat.NextScheduleSequence,state.Combat.PendingEvents);
 scheduler.Schedule(state.Combat.DeferralUntil,engine.Integer("gameplay.priority.attack"),ScheduledEventKind.PeriodicTick,new InstanceId(hero.InstanceId),1,new ContentId("N21"));
 state.Combat.PendingEvents.Clear();state.Combat.PendingEvents.AddRange(scheduler.CapturePending());state.Combat.NextScheduleSequence=scheduler.NextSequence;
 var loaded=Saved(state);Check(loaded.Combat.DeferralUsed&&loaded.Combat.DeferredFatal&&loaded.Combat.DeferralUntil.Microseconds==5000000,"active Countdown JSON roundtrip");
 Check(loaded.Combat.PendingEvents.Count(e=>e.DefinitionId.Value=="N21")==1,"one Countdown deadline after reload");
}
foreach(string language in new[]{"ru","en","es","pt-BR","de","fr","zh-Hans","ja","ko"}){
 using var document=System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(root,Engine.Assets,"Resources/Localization",language+".json")));
 var entries=document.RootElement.GetProperty("entries").EnumerateArray().ToArray();var table=entries.ToDictionary(x=>x.GetProperty("key").GetString(),x=>x.GetProperty("text").GetString());
 Check(table.Count==entries.Length,"no duplicate localized keys "+language);
 foreach(var track in CollectionRules.All){Check(table.ContainsKey(track.Id)&&table.ContainsKey(track.Id+".rule"),"localized collection "+language+" "+track.Id);}
 foreach(string key in new[]{"daily.title","carry.ad.title","stat.frequency.note","shop.product.unique.name","autosell.unique.safe","N40.bleed.description"})Check(table.ContainsKey(key),"package localization "+language+" "+key);
}
foreach(long seconds in new[]{60L,90L,999999L}){
 var state=engine.Create(15).CaptureAtSafePoint();var stage=engine.Content.Stages[engine.Content.StartingStageId];
 state.Run.CompletedStages.Add(stage.Id);state.Run.CompletedStageOrder.Add(stage.Id);state.Run.StageRequiredClears[stage.Id]=StageTraversal.Required(state.Run,stage,state.Account);
 state.Run.OfflineTargetStageId=stage.Id;state.Offline.Residual="0.25";var s=engine.Restore(state);
 s.MarkOfflineDeparture(Engine.Epoch);s.SettleOfflineReturn(Engine.Epoch.AddSeconds(seconds),engine.Balance,new FixtureReward());
 var ads=s.ReadAdvertisements();var after=s.CaptureAtSafePoint();
 var expected=OfflineCalculator.Calculate(TimeSpan.FromSeconds(seconds),.25m,1m,engine.Balance,10800);
 Check(decimal.Parse(after.Offline.Residual,System.Globalization.CultureInfo.InvariantCulture)==expected.Residual,"eligible whole-period residual "+seconds);
 Check(expected.VirtualClears==0?ads.Offer==null:ads.Offer!=null&&ads.Offer.EligibleSeconds==Math.Min(seconds,10800),"offer respects whole-period clear threshold and cap "+seconds);
 var offer=ads.Offer?.Copy();string residual=after.Offline.Residual;
 s.MarkOfflineDeparture(Engine.Epoch.AddSeconds(seconds+1));s.SettleOfflineReturn(Engine.Epoch.AddSeconds(seconds+46),engine.Balance,new FixtureReward());
 Check(s.ReadAdvertisements().Offer?.EligibleSeconds==offer?.EligibleSeconds&&s.ReadAdvertisements().Offer?.Exp==offer?.Exp&&s.CaptureAtSafePoint().Offline.Residual==residual,"short departure cannot extend previous offer "+seconds);
}
{
 var s=engine.Create(16);var state=s.CaptureAtSafePoint();long utc=Engine.Epoch.AddDays(1).AddSeconds(-1).Ticks;
 s.Execute(new RewardTimeCommand("proof",state.Revision,utc,utc,true,utc));state=s.CaptureAtSafePoint();string oldDay=s.ReadRewards().Period;
 s.Execute(new StartAdvertisementCommand("daily-start",state.Revision,state.Account.ProfileId,state.Run.RunId,oldDay,0,"daily.crystals",utcTicks:utc));
 string attempt=s.ReadAdvertisements().Attempt.Id;long tomorrow=utc+2*TimeSpan.TicksPerSecond;
 Check(s.Execute(new RewardTimeCommand("new-day",s.ReadView().Revision,tomorrow,tomorrow,true,tomorrow)).Status==CommandStatus.Applied,"UTC rollover during ad");
 s=engine.Restore(Saved(s.CaptureAtSafePoint()));
 Check(s.Execute(new AdvertisementCommand("late-success",s.ReadView().Revision,attempt,AdvertisementAction.Resolve,AdvertisementOutcome.VerifiedSuccess)).Status==CommandStatus.Applied,"restored pending ad can resolve across midnight");
 Check(s.ReadRewards().Balance==10&&!s.ReadRewards().ActiveClaimed&&s.ReadRewards().TreasuryNotification,"old-day ad does not consume new-day claim");
}
{
 var state=engine.Create(17).CaptureAtSafePoint();state.Run.PendingPowerOffer.Clear();state.Run.PendingPowerChoiceMilestones.Clear();state.Run.ActivePowerOfferMilestoneId=default;
 state.Account.Shop.AutoSell=1;state.Account.Shop.AutoSellBelowLevel=99999;
 var unique=gear.Generate(new ContentId("procedural-weapon"),roll,new Draws(new[]{0d,.99,.99,.99,.99,.99}),null);
 var ordinary=gear.Generate(new ContentId("procedural-weapon"),roll,new Draws(new[]{.99,.99,.99,.99,.99,.99}),null);
 var factory=new CatalogEncounterFactory(engine.Content,engine.Balance,engine.Integer("gameplay.priority.attack"),engine.Integer("gameplay.priority.boss"));state.Combat=factory.Prepare(state).Combat;
 foreach(var enemy in state.Combat.Actors.Where(a=>!a.IsHero)){enemy.Hp=GameNumber.Zero;enemy.Life=ActorLifeState.Dead;}
 state.Combat.Active=false;state.Combat.PendingEvents.Clear();var s=engine.Restore(state);
 Check(s.ResolveEncounterClear(new FixtureReward(unique,ordinary)).Applied,"online loot grant");state=Saved(s.CaptureAtSafePoint());
 Check(state.Run.Inventory.Count==1&&CollectionRules.IsNamedItem(state.Run.Inventory[0].DefinitionId),"online unique protected, ordinary sold");
 Check(state.Run.PendingEquipment.Count==1,"restored queue keeps the unique candidate");
 var carried=state.Run.Inventory.Single();state.Run.EquippedItems[engine.Content.Items[carried.DefinitionId].Slot]=carried.InstanceId;state.Run.PendingEquipment.Clear();state.Run.CarrySelection.Add(carried.InstanceId);state.Run.TemporaryCarry=true;
 state.Account.ResetUnlocked=true;state.Run.HighestResetDepth=100;state.Run.PendingPowerOffer.Clear();state.Run.PendingPowerChoiceMilestones.Clear();state.Run.ActivePowerOfferMilestoneId=default;
 s=engine.Restore(state);var prep=s.ReadResetPreparation(engine.Balance);
 Check(s.Execute(new ConfirmResetCommand("colored-carry",state.Revision,prep.RunId,prep.ContextId,Array.Empty<ContentId>(),"colored-next",18,Engine.Epoch),engine.Transition(),engine.Balance,engine.Transition()).Status==CommandStatus.Applied,"colored unique carry reset");
 var kept=Saved(s.CaptureAtSafePoint()).Run.Inventory.Single();
 Check(kept.DefinitionId==carried.DefinitionId&&kept.Rarity==carried.Rarity&&kept.AffixIds.SequenceEqual(carried.AffixIds),"reset retains unique identity color and roll");
}
CombatState AttackAt(CombatState source,ulong id,long at){
 var c=source.Copy();c.PendingEvents.RemoveAll(e=>e.Kind==ScheduledEventKind.Attack);var actor=c.Actors.Single(a=>a.InstanceId==id);
 actor.AttackClockRevision++;actor.NextAttackAt=new SimTime(at);
 var scheduler=SimulationScheduler.Restore(c.Time,c.NextScheduleSequence,c.PendingEvents);
 scheduler.Schedule(actor.NextAttackAt,0,ScheduledEventKind.Attack,new InstanceId(id),actor.AttackClockRevision,actor.DefinitionId);
 c.NextScheduleSequence=scheduler.NextSequence;c.PendingEvents.Clear();c.PendingEvents.AddRange(scheduler.CapturePending());return c;
}
SessionRandomState MissRandom(){
 double maximum=engine.Balance.Require(new ContentId("combat.hit.max"),BalanceValueKind.Number).Number.ToBoundedDouble();
 for(ulong seed=1;seed<100000;seed++){var rng=SessionRandomState.Create(seed);if(Pcg32.Restore(rng.Combat.State,rng.Combat.Increment).NextUnitDouble()>=maximum)return rng;}
 throw new Exception("No deterministic miss seed");
}
{
 var stats=new FixedStats(N(100),reference.Multiply(N(9)));var c=Battle(true);
 Check(Step(c,"N40",stats,0,MissRandom()).Combat.Actors[1].BleedTicks==0,"N40 miss never applies bleed");
 var dying=c.Copy();dying.Actors[1].Hp=dying.Actors[1].RegenAnchorHp=N(1);
 Check(Step(dying,"N40",stats,0).Combat.Actors[1].BleedTicks==0,"N40 killing hit does not bleed dead target");
 var first=Step(c,"N40",stats,0);var reapplied=Step(AttackAt(first.Combat,1,500000),"N40",stats,500000);
 Check(reapplied.Combat.Actors[1].BleedTicks==3,"N40 reapplication refreshes three ticks");
 var ticks=reapplied.Combat.PendingEvents.Where(e=>e.DefinitionId.Value=="N40").ToArray();
 Check(ticks.Length==1&&ticks[0].Due.Microseconds==1500000,"N40 replaces old deadline without duplicate damage");
 var hp=reapplied.Combat.Actors[1].Hp;reapplied.Combat.PendingEvents.RemoveAll(e=>e.Kind==ScheduledEventKind.Attack);
 var finished=Step(reapplied.Combat,"N40",stats,3500000);
 Check(finished.Combat.Actors[1].BleedTicks==0&&Math.Abs(hp.Subtract(finished.Combat.Actors[1].Hp).ToBoundedDouble()-10)<1e-10,"N40 refreshed bleed expires after its own three packets");
}
{
 var c=Battle(false);c.Actors[0].Hp=c.Actors[0].RegenAnchorHp=N(2000);var stats=new FixedStats(N(20000),GameNumber.Zero);
 var first=Step(c,"N21",stats,0);var repeated=Step(AttackAt(first.Combat,2,1000000),"N21",stats,1000000);
 Check(repeated.Combat.DeferralUntil.Microseconds==5000000&&repeated.Combat.PendingEvents.Count(e=>e.DefinitionId.Value=="N21")==1,"N21 incoming hits do not extend or duplicate window");
 c=repeated.Combat;var third=c.Actors[1].Copy();third.InstanceId=3;third.DistanceFromHero=2;c.Actors.Add(third);c.NextActorSequence=4;
 c.Actors[1].Hp=c.Actors[1].RegenAnchorHp=N(1);
 var rescued=Step(AttackAt(c,1,2000000),"N21",stats,2000000);
 Check(rescued.Combat.Actors[0].Hp==rescued.Combat.Actors[0].MaxHp&&!rescued.Combat.DeferredFatal,"N21 kill restores full HP and cancels fatal debt");
 Check(rescued.Combat.DeferralUsed,"N21 rescue retains once-per-encounter receipt");
 rescued.Combat.Actors[0].Hp=rescued.Combat.Actors[0].RegenAnchorHp=N(1);
 var secondFatal=Step(AttackAt(rescued.Combat,3,6000000),"N21",stats,6000000);
 Check(secondFatal.Combat.Actors[0].Life!=ActorLifeState.Alive,"N21 cannot reopen after rescue in same encounter");
}
{
 var stats=new FixedStats(N(100),GameNumber.Zero);var c=Battle(true);var third=c.Actors[1].Copy();third.InstanceId=3;third.DistanceFromHero=2;c.Actors.Add(third);c.NextActorSequence=4;
 var first=Step(c,"N07",stats,0);Check(first.Combat.HunterCharges==1,"N07 first hit gives one charge");
 c=first.Combat;c.Actors[1].DistanceFromHero=3;c.Actors[2].DistanceFromHero=1;
 var changed=Step(AttackAt(c,1,1000000),"N07",stats,1000000);
 Check(changed.Attacks.Single().TargetId==3&&changed.Combat.HunterCharges==1,"N07 target change resets old charges");
 c=changed.Combat;c.HunterCharges=2;
 var miss=Step(AttackAt(c,1,2000000),"N07",stats,2000000,MissRandom());
 Check(!miss.Attacks.Single().Result.Hit&&miss.Combat.HunterCharges==1,"N07 miss removes one charge");
 Check(Step(Battle(true),null,stats,0).Combat.HunterCharges==0,"N07 absent gives no charges");
}
Console.WriteLine($"PASS {checks} scoped November checks; no Play, device, advertising SDK or balance run.");
}
catch(Exception error){System.Console.Error.WriteLine(error);System.Environment.ExitCode=1;}
sealed class FixedStats:ICombatStatsProvider{
 readonly GameNumber damage,block;
 public FixedStats(GameNumber damage,GameNumber block){this.damage=damage;this.block=block;}
 public DerivedStats Resolve(ActorState a)=>new(damage,damage,a.MaxHp,a.IsHero?GameNumber.Zero:block,
  GameNumber.FromInt64(100),GameNumber.FromInt64(100),a.IsHero?GameNumber.One:GameNumber.Zero,.01);
}
sealed class SuccessfulAd:IAdvertisementProvider{
 public bool Available=>true;
 public Task<AdvertisementOutcome> Show(AdvertisementAttempt attempt)=>Task.FromResult(AdvertisementOutcome.VerifiedSuccess);
 public Task<AdvertisementOutcome> Reconcile(AdvertisementAttempt attempt)=>Task.FromResult(AdvertisementOutcome.VerifiedSuccess);
}
sealed class FixtureReward:IEncounterRewardPolicy{
 readonly ItemInstanceState[] items;
 public FixtureReward(params ItemInstanceState[] items){this.items=items;}
 public EncounterRewardPlan Resolve(EncounterDefinition encounter,GameState state,IRandomStream random)=>new(GameNumber.One,items);
}
sealed class Draws:IRandomStream{
 readonly Queue<double> values;public int Used;
 public Draws(IEnumerable<double> values){this.values=new(values);}
 public double NextUnitDouble(){Used++;return values.Dequeue();}
 public uint NextUInt32()=>throw new NotSupportedException();
 public uint NextBounded(uint n)=>0;
}
