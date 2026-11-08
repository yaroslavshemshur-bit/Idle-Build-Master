using Bots;
using IBM.Application;
using IBM.Domain;
using System.Reflection;
using System.Text.Json;
try{
var repo=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));var engine=new Engine(repo);int checks=0;
void Check(bool value,string message){if(!value)throw new Exception(message);checks++;}
ContentId Id(string s)=>new(s);GameNumber N(long n)=>GameNumber.FromInt64(n);
var content=engine.Content;var balance=engine.Balance;var state=engine.Create(41).CaptureAtSafePoint();
Check(content.Effects[Id("enemy.cast.slow")].Duration.Microseconds==2000000,"each slow stack lasts two seconds");
Check(content.Effects[Id("enemy.cast.weaken")].Duration.Microseconds==3000000,"each accuracy penalty stack lasts three seconds");
GameState Reload(GameState s){var options=new JsonSerializerOptions{IncludeFields=true};return JsonSerializer.Deserialize<GameSnapshotDto>(JsonSerializer.Serialize(GameSnapshotDto.FromState(s,content.MechanicalHash),options),options).ToState(content,engine.Versions);}
var previous=GameNumber.One;
for(int tier=0;tier<=56;tier++){state.Account.ProgressExpTier=tier;var factor=ProgressExpRules.Factor(state.Account);Check(factor.CompareTo(previous)>=0&&factor.CompareTo(N(160))<=0,"monotone finite EXP curve");previous=factor;}
Check(previous==N(160),"campaign/endless progress EXP exact x160");
var gear=new ProceduralGearGenerator(content,balance);
foreach(string name in new[]{"regen","accuracy","evasion","block","experience-percent"}){
 var first=gear.ResolveAffix(Id("affix."+name),1);var last=gear.ResolveAffix(Id("affix."+name),560);var endless=gear.ResolveAffix(Id("affix."+name),5600);
 Check(first.Kind==StatModifierKind.Multiplier&&first.Amount==GameNumber.Create(101,-2),name+" starts at 1%");Check(last.Amount==GameNumber.Create(name=="experience-percent"?150:125,-2)&&endless.Amount==last.Amount,name+" bounded final percentage");}
var seen=new HashSet<string>();
foreach(var item in content.Items.Values.Where(i=>i.Id.Value.StartsWith("procedural-")))for(int i=0;i<60;i++){
 var roll=new RewardRollDefinition(content.LootTables.Keys.First(),1,1,560,true,new[]{1d,0,0,0,0,0,0});var drop=gear.Generate(item.Id,roll,new LootRandom((uint)(i*31+item.Slot.Length)));var slot=content.Items[drop.DefinitionId].Slot;
 foreach(var affix in drop.AffixIds){Check(gear.Allowed(affix,slot),"slot pool: "+slot+" "+affix);seen.Add(slot+":"+affix.Value);Check(content.Affixes[affix].Target!=CombatStat.MinDamage&&content.Affixes[affix].Target!=CombatStat.MaxDamage,"min/max damage excluded");}}
Check(seen.Contains("Accessory:affix.experience-percent"),"amulete EXP actually rolls");Check(seen.Contains("Weapon:affix.attack-speed")&&seen.Contains("Gloves:affix.attack-speed")&&seen.Contains("Accessory:affix.attack-speed"),"flat attack frequency rolls on all three allowed slots");
ItemInstanceState Item(string definition,string affix,int level=560)=>new(){InstanceId=state.Run.NextItemSequence++,DefinitionId=Id(definition),ItemLevel=level,Procedural=true,Rarity=ItemRarity.Common,AffixIds=new[]{Id(affix)},SourceLocationId=Id("location-01")};
state=engine.Create(42).CaptureAtSafePoint();var provider=new CatalogHeroStatSnapshotProvider(content,balance);var strength=provider.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Strength,state.Account);
foreach(var def in new[]{"procedural-head","procedural-body"}){if(!content.Items.ContainsKey(Id(def)))continue;var item=Item(def,"affix.strength-percent");state.Run.Inventory.Add(item);state.Run.EquippedItems[content.Items[item.DefinitionId].Slot]=item.InstanceId;}
if(state.Run.EquippedItems.Count<2){foreach(var def in content.Items.Values.Where(x=>x.Id.Value.StartsWith("procedural-")&&!state.Run.EquippedItems.ContainsKey(x.Slot)).Take(2-state.Run.EquippedItems.Count)){var item=Item(def.Id.Value,"affix.strength-percent");state.Run.Inventory.Add(item);state.Run.EquippedItems[def.Slot]=item.InstanceId;}}
Check(provider.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Strength,state.Account)==strength.Multiply(N(2)),"50%+50% is x2, not x2.25");
state=engine.Create(43).CaptureAtSafePoint();state.Run.OwnedPowers.Add(Id("A02"));state.Combat.Momentum=3;double rate=provider.Resolve(state).AttacksPerSecond;
var weapon=Item("procedural-weapon","affix.attack-speed");state.Run.Inventory.Add(weapon);state.Run.EquippedItems["Weapon"]=weapon.InstanceId;
var flat=gear.ResolveAffix(Id("affix.attack-speed"),560).Amount.ToBoundedDouble();Check(Math.Abs(provider.Resolve(state).AttacksPerSecond-rate-flat)<1e-10,"gear attack frequency is flat after power multipliers");
var amulet=Item("procedural-accessory","affix.experience-percent");state.Run.Inventory.Add(amulet);state.Run.EquippedItems["Accessory"]=amulet.InstanceId;Check(EquipmentAffixRules.ExpFactor(state.Run,content,state.Account)==GameNumber.Create(15,-1),"amulete EXP contributes x1.5");
var enemyProvider=new CatalogEnemyStatsProvider(content,balance);
var accuracyHero=engine.Create(45).CaptureAtSafePoint();
var baseStats=provider.Resolve(accuracyHero);
var baseDex=provider.ResolvePrimary(accuracyHero.Run,accuracyHero.Combat,PrimaryStatKind.Dexterity,accuracyHero.Account);
var baseAgility=provider.ResolvePrimary(accuracyHero.Run,accuracyHero.Combat,PrimaryStatKind.Agility,accuracyHero.Account);
Check(baseStats.MinDamage==N(20).Add(baseDex).Add(baseAgility.Multiply(GameNumber.Create(1,-1))),
    "hero minimum starts at 20 plus Dexterity plus 10% of Agility");
accuracyHero.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Agility)]=10;
var trainedAgility=provider.ResolvePrimary(accuracyHero.Run,accuracyHero.Combat,PrimaryStatKind.Agility,accuracyHero.Account);
Check(provider.Resolve(accuracyHero).MinDamage.Subtract(baseStats.MinDamage)==trainedAgility.Subtract(baseAgility).Multiply(GameNumber.Create(1,-1)),
    "Agility purchases add 10% of the resolved Agility gain to hero minimum damage");
accuracyHero.Run.OwnedPowers.UnionWith(new[]{Id("N68"),Id("N69"),Id("P017"),Id("N04"),Id("P022")});
var combinedStats=provider.Resolve(accuracyHero);
var combinedDex=provider.ResolvePrimary(accuracyHero.Run,accuracyHero.Combat,PrimaryStatKind.Dexterity,accuracyHero.Account);
var combinedMinimum=N(20).Add(combinedDex).Add(trainedAgility.Multiply(GameNumber.Create(1,-1)))
    .Add(combinedStats.RegenPerSecond.Multiply(N(20)))
    .Add(combinedStats.Accuracy).Add(combinedStats.Accuracy.Multiply(GameNumber.Create(2,-1))).Multiply(GameNumber.Create(5,-1));
Check(combinedDex==baseDex.Multiply(N(2))&&combinedStats.MinDamage==combinedMinimum,"both powers preserve Dexterity, additive conversions and minimum damage multipliers");
var accuracyEnemy=content.Enemies.Values.First(e=>!EndlessContent.IsEnemy(e.Id)&&e.Primary.HasValue&&e.PassiveEffects.Count==0&&e.PowerIds.Count==0);
var accuracyActor=new ActorState{InstanceId=2,DefinitionId=accuracyEnemy.Id,Life=ActorLifeState.Alive,ExtraPowers=new[]{Id("N68"),Id("N69"),Id("P022")}};
var accuracyStats=enemyProvider.Resolve(accuracyActor);
var enemyDex=enemyProvider.ResolvePrimary(accuracyActor,null).Value.Dexterity;
Check(accuracyStats.MinDamage==N(5).Add(enemyDex).Add(accuracyStats.Accuracy).Multiply(GameNumber.Create(5,-1)),"enemy uses Dexterity, Accuracy and minimum damage multipliers together");
accuracyActor.SealedPassive=Id("N69.minimum");
Check(enemyProvider.Resolve(accuracyActor).MinDamage==N(5).Add(enemyDex).Multiply(GameNumber.Create(5,-1)),"sealing the Accuracy conversion leaves the standard minimum damage formula");
var vitEnemy=content.Enemies.Values.First(e=>EndlessContent.IsEnemy(e.Id)&&e.PowerIds.Contains(Id("P004")));
var actor=new ActorState{InstanceId=2,DefinitionId=vitEnemy.Id,EndlessLevel=1,Life=ActorLifeState.Alive};var actual=enemyProvider.Resolve(actor);
Check(enemyProvider.ResolvePrimary(actor,null).Value.Vitality==vitEnemy.Primary.Value.Vitality.Multiply(N(10)),"enemy inspection reports final x10 Vitality, not authored base");
var primary=vitEnemy.Primary.Value;var raw=new CombatStatResolver(primary,balance,Array.Empty<StatModifier>()).ResolveDerived();Check(actual.MaxHp.CompareTo(raw.MaxHp.Multiply(vitEnemy.HpScale).Multiply(N(9)))>0,"endless x10 Vitality is not normalized away");
var furyActor=new ActorState{InstanceId=2,DefinitionId=content.Enemies.Values.First(e=>!EndlessContent.IsEnemy(e.Id)&&e.Primary.HasValue).Id,Life=ActorLifeState.Alive,ExtraPowers=new[]{Id("N67")}};
var furyCombat=new CombatState();for(int i=0;i<10;i++)furyCombat.Effects.Add(new EffectInstanceState{InstanceId=(ulong)(i+1),DefinitionId=Id("N67.fury"),OwnerActorId=2,SourceActorId=2,Stacks=1,ExpiresAt=new SimTime(4000000)});
var furyMods=EnemyPowerRules.Passives(content,furyActor).Select(id=>content.Effects[id].AuthoredModifier).Append(new StatModifier(CombatStat.Strength,StatModifierKind.Multiplier,N(2)));
Check(enemyProvider.Resolve(furyActor,furyCombat).MinDamage==new CombatStatResolver(content.Enemies[furyActor.DefinitionId].Primary.Value,balance,furyMods).ResolveDerived().MinDamage,"enemy frenzy ten charges are +100%, matching hero arithmetic");
// Factory selection is persisted only by BeginEncounter, survives reload and never consumes another draw.
state=engine.Create(44).CaptureAtSafePoint();state.Run.SelectedStageId=Id("location-01.boss");var session=engine.Restore(state);var factory=new CatalogEncounterFactory(content,balance,0,1);var prepared=factory.Prepare(session.CaptureAtSafePoint());var boss=prepared.Combat.Actors.Single(a=>!a.IsHero);
Check(boss.ExtraPowers.Length==2&&boss.ExtraPowers.Distinct().Count()==2,"boss has two different powers");session.BeginEncounter(prepared.Combat,new EffectLifetimeController(content,3),prepared.GenerationRandom);var saved=Reload(session.CaptureAtSafePoint());Check(saved.Run.BossPowerRolls[boss.DefinitionId].SequenceEqual(boss.ExtraPowers),"boss pair persists in run");var again=factory.Prepare(saved);Check(again.Combat.Actors.Single(a=>!a.IsHero).ExtraPowers.SequenceEqual(boss.ExtraPowers),"boss pair stays fixed after a repeat encounter");Check(again.GenerationRandom.State==saved.Random.Combat.State,"fixed boss pair consumes no new RNG");Check(new RunState("new-run",content.StartingStageId).BossPowerRolls.Count==0,"new run starts without old boss choices");
// One bounded encounter per power: actual combat handlers, independent actor state, stat and timer paths.
int tested=0;var failures=new List<string>();
foreach(var power in content.Powers.Keys.OrderBy(x=>x))try{
 state=engine.Create(100+(ulong)tested).CaptureAtSafePoint();state.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Vitality)]=100;
 var combat=factory.Prepare(state).Combat;var foe=combat.Actors.First(a=>!a.IsHero);foe.ExtraPowers=new[]{power};foe.MaxHp=enemyProvider.Resolve(foe).MaxHp;foe.Hp=foe.MaxHp;
 var stats=new CatalogCombatStatsProvider(state.Run,content,balance,enemyProvider,state.Account);combat.PendingEvents.Clear();combat=CombatTimeline.StartOrdinaryAttacks(combat,stats,0);
 // Inspect Fury before the stronger early hero can end the encounter and clear its charges.
 var result=CombatTimeline.Advance(combat,state.Random,new SimTime(power.Value=="N67"?1500000:5000000),200,stats,new NearestCombatTargetPolicy(),balance,0,1,HeroDownedAttackClockPolicy.AttackImmediatelyOnRevive,effects:new EffectLifetimeController(content,3),attackModifiers:new CatalogAttackModifierPolicy(content,state.Run),hitTakenActions:new CatalogHitTakenActionPolicy(content,state.Run),onHitControl:new CatalogOnHitStunPolicy(content,state.Run),account:state.Account,ordinaryEncounter:true);
 Check(result.Combat.Actors.All(a=>a.Hp.CompareTo(GameNumber.Zero)>=0&&a.Hp.CompareTo(a.MaxHp)<=0),"valid enemy-power vitals: "+power);
 var roundtrip=Reload(new GameState(state.Account,state.Run,result.Combat,state.Versions,result.Random,state.Offline));
 Check(roundtrip.Combat.Actors.Single(a=>!a.IsHero).ExtraPowers.SequenceEqual(new[]{power}),"enemy powers survive active-combat roundtrip: "+power);
 if(power.Value=="N67")Check(result.Combat.Effects.Any(e=>e.DefinitionId.Value=="N67.fury"&&e.OwnerActorId==foe.InstanceId),"enemy frenzy emits real independent charges");
 if(power.Value=="P013")Check(result.Combat.Effects.Any(e=>e.DefinitionId.Value.StartsWith("P013.")&&e.OwnerActorId==foe.InstanceId),"enemy hit-taken strength buff is owned by the enemy");
 if(power.Value=="P006")Check(result.Attacks.Any(a=>a.AttackerId==foe.InstanceId&&a.Time.Microseconds==0),"enemy initiative executes at encounter start");
 if(result.Combat.Active){
  CombatTimelineResult Continue(GameState snapshot)=>CombatTimeline.Advance(snapshot.Combat,snapshot.Random,new SimTime(10000000),200,new CatalogCombatStatsProvider(snapshot.Run,content,balance,new CatalogEnemyStatsProvider(content,balance),snapshot.Account),new NearestCombatTargetPolicy(),balance,0,1,HeroDownedAttackClockPolicy.AttackImmediatelyOnRevive,effects:new EffectLifetimeController(content,3),attackModifiers:new CatalogAttackModifierPolicy(content,snapshot.Run),hitTakenActions:new CatalogHitTakenActionPolicy(content,snapshot.Run),onHitControl:new CatalogOnHitStunPolicy(content,snapshot.Run),account:snapshot.Account,ordinaryEncounter:true);
  var uninterrupted=Continue(new GameState(state.Account,state.Run,result.Combat,state.Versions,result.Random,state.Offline));var resumed=Continue(roundtrip);
  var options=new JsonSerializerOptions{IncludeFields=true};
  string Encode(CombatTimelineResult x)=>JsonSerializer.Serialize(GameSnapshotDto.FromState(new GameState(state.Account,state.Run,x.Combat,state.Versions,x.Random,state.Offline),content.MechanicalHash),options);
  Check(Encode(uninterrupted)==Encode(resumed),"save/resume is deterministic for enemy power "+power);
 }
 tested++;
}catch(Exception error){failures.Add(power+": "+error.Message);}
if(failures.Count>0)throw new Exception(string.Join("\n",failures));
Console.WriteLine($"PASS {checks} targeted assertions; {tested} powers exercised on enemies. No balance campaign or device run.");
}catch(Exception error){Console.Error.WriteLine(error.ToString());Environment.ExitCode=1;}
sealed class LootRandom:IRandomStream{
 int draws;uint state;public LootRandom(uint seed){state=seed+1;}
 public uint NextUInt32(){state=unchecked(state*1664525+1013904223);return state;}
 public uint NextBounded(uint bound)=>NextUInt32()%bound;
 public double NextUnitDouble()=>draws++==0?.99:.001;
}
