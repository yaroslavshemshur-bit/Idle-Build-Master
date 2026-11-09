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
if (args.Contains("--catalog-hash")) { Console.WriteLine(content.MechanicalHash); return; }
if (args.Contains("--enemy-review"))
{
    var stats = new CatalogEnemyStatsProvider(content, balance);
    double Median(IEnumerable<double> input)
    {
        var values = input.OrderBy(value => value).ToArray();
        return (values[(values.Length - 1) / 2] + values[values.Length / 2]) / 2;
    }
    void Report(string label, IEnumerable<ContentId> ids, int endlessLevel = 0)
    {
        var rows = ids.Distinct().Select(id =>
        {
            var d = stats.Resolve(new ActorState { DefinitionId = id, EndlessLevel = endlessLevel });
            var hit = d.MinDamage.Add(d.MaxDamage).Divide(GameNumber.FromInt64(2));
            double Percent(GameNumber value) => value.Divide(d.MaxHp).ToBoundedDouble() * 100;
            return (Raw:Percent(hit), Self:Percent(CombatMath.ApplyBlock(hit,d.Block,balance)),
                Regen:Percent(d.RegenPerSecond), Block:d.Block.ToBoundedDouble(), Rate:d.AttacksPerSecond);
        }).ToArray();
        Console.WriteLine(FormattableString.Invariant($"{label}: {rows.Length} templates, raw hit/HP {Median(rows.Select(r => r.Raw)):0.####}%, blocked self-hit/HP {Median(rows.Select(r => r.Self)):0.####}%, regen HP/s {Median(rows.Select(r => r.Regen)):0.####}%, block {Median(rows.Select(r => r.Block)):0.##} (max {rows.Max(r => r.Block):0.##}), APS {Median(rows.Select(r => r.Rate)):0.##}"));
    }
    foreach (var location in content.Locations.Values.OrderBy(location => location.Id))
    {
        foreach (bool isBoss in new[] { false, true })
        {
            var ids = content.Stages.Values.Where(stage => stage.LocationId == location.Id && stage.IsBossStage == isBoss)
                .SelectMany(stage => stage.EncounterIds).SelectMany(id => content.Encounters[id].EnemyIds)
                .Where(id => !EndlessContent.IsEnemy(id));
            if (ids.Any()) Report(location.Id.Value + (isBoss ? " boss" : " regular"), ids);
        }
    }
    foreach (int level in new[] { 1, 100, 1000 })
        Report("Endless " + level, content.Enemies.Keys.Where(EndlessContent.IsEnemy), level);
    var hero = new CatalogHeroStatSnapshotProvider(content,balance);
    foreach (int bought in new[] { 100, 1000, 10000 })
    {
        var sample = engine.Create(1).CaptureAtSafePoint();
        sample.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Strength)] = bought;
        sample.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Vitality)] = bought;
        foreach (string[] powers in new[] { new[] { "N01" }, new[] { "P004", "N01" }, new[] { "P004", "P018", "N01" } })
        {
            sample.Run.OwnedPowers.Clear();
            sample.Run.OwnedPowers.UnionWith(powers.Select(Id));
            var d = hero.Resolve(sample);
            Console.WriteLine($"Shield bash {bought} STR and VIT purchases ({string.Join("+",powers)}): block {d.Block}, bonus max damage before other modifiers {d.Block.Multiply(GameNumber.Create(15,-1))}");
        }
    }
    return;
}
Check(content.Effects[Id("enemy.cast.slow")].Duration.Microseconds==2000000,"each slow stack lasts two seconds");
Check(content.Effects[Id("enemy.cast.weaken")].Duration.Microseconds==3000000,"each accuracy penalty stack lasts three seconds");
GameState Reload(GameState s){var options=new JsonSerializerOptions{IncludeFields=true};return JsonSerializer.Deserialize<GameSnapshotDto>(JsonSerializer.Serialize(GameSnapshotDto.FromState(s,content.MechanicalHash),options),options).ToState(content,engine.Versions);}
var previous=GameNumber.One;
for(int tier=0;tier<=56;tier++){state.Account.ProgressExpTier=tier;var factor=ProgressExpRules.Factor(state.Account);Check(factor.CompareTo(previous)>=0&&factor.CompareTo(N(160))<=0,"monotone finite EXP curve");previous=factor;}
Check(previous==N(160),"campaign/endless progress EXP exact x160");
var gear=new ProceduralGearGenerator(content,balance);
Check(content.Powers.Count == 96 && !content.Powers.ContainsKey(Id("N62")) &&
    CollectionRules.All.Single(collection => collection.Id == "P1").Thresholds.Last() == 78,
    "retired N62 is absent and the last Powers collection tier is reachable");
foreach (var id in new[] { "P019", "P025" })
{
    var reactionRun = new RunState("reflection", content.StartingStageId);
    reactionRun.OwnedPowers.Add(Id(id));
    var policy = new CatalogHitTakenActionPolicy(content, reactionRun);
    var effect = content.Effects[Id(id + ".reflect")];
    var foe = new ActorState { InstanceId = 2 };
    var hero = new ActorState { InstanceId = 1, IsHero = true };
    var random = new LootRandom(1);
    if (id == "P019") random.NextUnitDouble();
    var hit = new DamageResolution(N(100), GameNumber.Zero, GameNumber.Zero, N(1), false);
    Check(policy.Resolve(foe, hero, hit, random).Single().Damage == N(100) &&
        !policy.Mitigates(effect.Id), id + " returns the full post-defense damage without recipient block");
    Check(effect.Probability == (id == "P019" ? .5 : 1), id + " keeps its original proc chance");
}
var reserve = engine.Create(53).CaptureAtSafePoint();
var reserveProvider = new CatalogHeroStatSnapshotProvider(content, balance);
reserve.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Strength)] = 100;
reserve.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Vitality)] = 200;
reserve.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Agility)] = 300;
var reserveThreshold = StatPurchaseQuote.TotalCost(PrimaryStatKind.Dexterity, 0, 500, balance);
Check(reserveProvider.ReserveMultiplier(reserve.Run) == GameNumber.One, "no spare EXP gives no reserve bonus");
reserve.Run.Exp = reserveThreshold.Divide(N(2));
var reserveBefore = Enum.GetValues<PrimaryStatKind>().Select(stat =>
    reserveProvider.ResolvePrimary(reserve.Run, reserve.Combat, stat, reserve.Account)).ToArray();
reserve.Run.OwnedPowers.Add(Id("N53"));
Check(reserveProvider.ReserveMultiplier(reserve.Run) == GameNumber.Create(125, -2) &&
    Enum.GetValues<PrimaryStatKind>().All(stat => reserveProvider.ResolvePrimary(reserve.Run, reserve.Combat, stat, reserve.Account)
        == reserveBefore[(int)stat].Multiply(GameNumber.Create(125, -2))),
    "half of the cheapest 500-level quote multiplies all four stats by 1.25");
reserve.Run.Exp = reserveThreshold;
Check(reserveProvider.ReserveMultiplier(reserve.Run) == GameNumber.Create(15, -1), "reserve caps at x1.5 at the cheapest quote");
reserve.Run.Exp = reserveThreshold.Multiply(N(100));
Check(reserveProvider.ReserveMultiplier(reserve.Run) == GameNumber.Create(15, -1), "reserve stays at x1.5 above the quote");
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

var oathState = engine.Create(35).CaptureAtSafePoint();
oathState.Run.OwnedPowers.Add(Id("N35"));
oathState.Account.UnlockedPowers.Add(Id("N35"));
foreach (var stat in new[] { PrimaryStatKind.Strength, PrimaryStatKind.Dexterity })
    oathState.Run.PurchasedStats[PrimaryStatProgression.Id(stat)] = 100;
var oathWeapon = new ItemInstanceState
{
    InstanceId = oathState.Run.NextItemSequence++, DefinitionId = Id("procedural-weapon"),
    SourceLocationId = Id("location-01"), Procedural = true, Rarity = ItemRarity.Common,
    ItemLevel = 560, AffixIds = new[] { Id("affix.strength") }, WeaponKills = 499
};
oathState.Run.Inventory.Add(oathWeapon);
oathState.Run.EquippedItems["Weapon"] = oathWeapon.InstanceId;
var oathSession = engine.Restore(oathState);
var oathLoop = engine.Loop(oathSession, 200);
for (int frame = 0; frame < 20 && oathSession.CaptureAtSafePoint().Run.Inventory[0].WeaponKills == 499; frame++)
    oathLoop.Advance(SimDuration.FromSeconds(1));
var cappedOath = oathSession.CaptureAtSafePoint();
Check(cappedOath.Run.Inventory[0].WeaponKills == 500, "a real kill reaches the Weaponsmith's Oath cap");
for (int frame = 0; frame < 20 && oathSession.CaptureAtSafePoint().Run.Exp == cappedOath.Run.Exp; frame++)
    oathLoop.Advance(SimDuration.FromSeconds(1));
var afterCap = oathSession.CaptureAtSafePoint();
Check(afterCap.Run.Exp.CompareTo(cappedOath.Run.Exp) > 0 && afterCap.Run.Inventory[0].WeaponKills == 500,
    "further kills award EXP without increasing the oath");
var namedMultiplier = new StatModifier(CombatStat.MaxDamage, StatModifierKind.Multiplier, GameNumber.Create(15, -1));
Check(CatalogHeroStatSnapshotProvider.ScaleWeaponBonus(namedMultiplier, 499).Amount == GameNumber.Create(649, -2),
    "499 oath stacks add 998% to the bonus portion of a unique multiplier");
Check(CatalogHeroStatSnapshotProvider.ScaleWeaponBonus(namedMultiplier, 500).Amount == GameNumber.Create(65, -1),
    "500 oath stacks add exactly 1000% to the bonus portion of a unique multiplier");
var legacyOath = cappedOath.Copy();
legacyOath.Run.Inventory[0].WeaponKills = long.MaxValue;
legacyOath = Reload(legacyOath);
Check(provider.Resolve(legacyOath).MaxDamage == provider.Resolve(cappedOath).MaxDamage,
    "legacy counts over the oath cap load with capped combat stats");
var oathValues = engine.Restore(legacyOath).ReadHeroScreen(balance, 1).Actors.Single(a => a.Hero)
    .Participant.FeatureValues.Where(value => value.Id == "N35").ToArray();
Check(oathValues.Length == 2 && oathValues[0].Value == N(500) && oathValues[1].Value == N(11),
    "weapon oath inspection shows 500 effective stacks and the x11 bonus multiplier");

var furyId = Id(EffectDefinition.ReturningFuryBuff);
var effectClock = new EffectLifetimeController(content, 3);
CombatTimelineResult AdvanceTestCombat(GameState snapshot, SimTime until, int eventBudget = 200, bool withStun = false) =>
    CombatTimeline.Advance(snapshot.Combat, snapshot.Random, until, eventBudget,
        new CatalogCombatStatsProvider(snapshot.Run, content, balance, enemyProvider, snapshot.Account),
        new NearestCombatTargetPolicy(), balance, 0, 1, HeroDownedAttackClockPolicy.AttackImmediatelyOnRevive,
        effects: effectClock, attackModifiers: new CatalogAttackModifierPolicy(content, snapshot.Run),
        hitTakenActions: new CatalogHitTakenActionPolicy(content, snapshot.Run),
        onHitControl: withStun ? new CatalogOnHitStunPolicy(content,snapshot.Run) : null,
        account: snapshot.Account, ordinaryEncounter: true);

var reviewBattle = engine.Create(37).CaptureAtSafePoint();
reviewBattle.Run.OwnedPowers.UnionWith(new[] { Id("N02"), Id("N17"), Id("N19"), Id("N59"), Id("N68"), Id("P006") });
reviewBattle.Account.UnlockedPowers.UnionWith(reviewBattle.Run.OwnedPowers);
reviewBattle.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Dexterity)] = 5;
reviewBattle.Combat = factory.Prepare(reviewBattle).Combat;
var reviewEnemy = reviewBattle.Combat.Actors.First(actor => !actor.IsHero);
reviewEnemy.ExtraPowers = new[] { Id("P004"), Id("N48") };
var sealPolicy = new CatalogAttackModifierPolicy(content, reviewBattle.Run);
for (int hit = 0; hit < 5; hit++) sealPolicy.ObserveSealHit(reviewEnemy);
reviewEnemy.MaxHp = reviewEnemy.Hp = reviewEnemy.RegenAnchorHp = enemyProvider.Resolve(reviewEnemy).MaxHp;
Check(reviewEnemy.SealedPassive == Id("N48") && !EnemyPowerRules.ActivePowers(content, reviewEnemy).Contains(Id("N48")),
    "Oblivion Seal counts and disables an active enemy power on hit five");
reviewBattle = Reload(reviewBattle);
var reviewHit = AdvanceTestCombat(reviewBattle, new SimTime(500_000), 30);
reviewBattle.Combat = reviewHit.Combat;
var echo = reviewBattle.Combat.PendingEvents.Find(entry => entry.DefinitionId == Id("N19.N02.breach"));
Check(echo.DefinitionId == Id("N19.N02.breach"), "landing a hostile debuff schedules its echo: " +
    string.Join(", ", reviewHit.Attacks.Select(attack => $"{attack.AttackerId}->{attack.TargetId}: {attack.Result.Hit}")) +
    " | " + string.Join(", ", reviewBattle.Combat.Actors.Select(actor => $"{actor.InstanceId}:{actor.Life}:{actor.Hp}/{actor.MaxHp}")) +
    " | " + string.Join(", ", reviewBattle.Combat.PendingEvents.Select(entry => entry.DefinitionId.Value)));
reviewBattle = Reload(reviewBattle);
reviewBattle.Combat.PendingEvents.RemoveAll(entry => entry.Kind == ScheduledEventKind.Attack);
reviewBattle.Combat = AdvanceTestCombat(reviewBattle, echo.Due).Combat;
Check(reviewBattle.Combat.Effects.Count(effect => effect.DefinitionId == Id("N02.breach")) == 2 &&
    !reviewBattle.Combat.PendingEvents.Exists(entry => entry.DefinitionId == echo.DefinitionId),
    "echo reapplies the original timed debuff exactly once after reload");
reviewBattle.Combat.PendingEvents.RemoveAll(entry => entry.Kind == ScheduledEventKind.Attack);
reviewBattle.Combat = AdvanceTestCombat(reviewBattle, new SimTime(16_000_000)).Combat;
var warded = reviewBattle.Combat.Actors.Single(actor => actor.IsHero);
Check(warded.PowerCounters[MoltWard.Counter] == 3 && MoltWard.Consume(warded) &&
    warded.PowerCounters[MoltWard.Counter] == 2, "Molt generates one ward every five seconds and spends one");
var dexBefore = provider.ResolvePrimary(reviewBattle.Run, reviewBattle.Combat, PrimaryStatKind.Dexterity, reviewBattle.Account);
for (int charge = 0; charge < 51; charge++)
    reviewBattle.Combat.Effects.Add(new EffectInstanceState
    { OwnerActorId = warded.InstanceId, DefinitionId = Id(EffectDefinition.DeftHandBuff), Stacks = 1 });
Check(provider.ResolvePrimary(reviewBattle.Run, reviewBattle.Combat, PrimaryStatKind.Dexterity, reviewBattle.Account)
    == dexBefore.Multiply(N(6)), "Deft Hand stacks add to the +500% ceiling even when loading a larger count");

var furyState = engine.Create(61).CaptureAtSafePoint();
furyState.Run.OwnedPowers.Add(Id("N61"));
furyState.Account.UnlockedPowers.Add(Id("N61"));
furyState.Combat = factory.Prepare(furyState).Combat;
var furyHero = furyState.Combat.Actors.Single(a => a.IsHero);
furyHero.Life = ActorLifeState.Downed;
furyState.Combat.DownedAttackPolicy = HeroDownedAttackClockPolicy.AttackImmediatelyOnRevive;
var recovery = new SimulationScheduler(furyState.Combat.Time);
recovery.Schedule(furyState.Combat.Time, 1, ScheduledEventKind.Revive,
    new InstanceId(furyHero.InstanceId), furyHero.AttackClockRevision, furyHero.DefinitionId);
furyState.Combat.PendingEvents.Clear();
furyState.Combat.PendingEvents.AddRange(recovery.CapturePending());
furyState.Combat.NextScheduleSequence = recovery.NextSequence;
furyState.Combat = AdvanceTestCombat(furyState, new SimTime(0), 1).Combat;
var furyDeadline = furyState.Combat.Effects.Single(e => e.DefinitionId == furyId).ExpiresAt;
Check(furyDeadline.Microseconds == 4_000_000, "real revival starts a four-second Returning Fury timer");
var overloadState = furyState.Copy();
overloadState.Run.OwnedPowers.UnionWith(new[] { Id("N16"), Id("N67") });
overloadState.Account.UnlockedPowers.UnionWith(overloadState.Run.OwnedPowers);
var overloadClock = SimulationScheduler.Restore(overloadState.Combat.Time, overloadState.Combat.NextScheduleSequence,
    overloadState.Combat.PendingEvents);
for (int charge = 0; charge < 3; charge++)
    effectClock.ApplyInPlace(overloadState.Combat, overloadClock, Id(EffectDefinition.BattleFuryBuff),
        furyHero.InstanceId, furyHero.InstanceId);
overloadState.Combat.PendingEvents.Clear();
overloadState.Combat.PendingEvents.AddRange(overloadClock.CapturePending());
overloadState.Combat.NextScheduleSequence = overloadClock.NextSequence;
var acceleratedRate = provider.Resolve(overloadState).AttacksPerSecond;
overloadState.Combat = AdvanceTestCombat(overloadState, overloadState.Combat.Time, 1).Combat;
Check(overloadState.Combat.Effects.Count == 0 &&
    !overloadState.Combat.PendingEvents.Any(entry => entry.Kind == ScheduledEventKind.EffectExpire),
    "the fifth buff triggers Overload and consumes Returning Fury and its scheduled expiry");
Check(overloadState.Combat.Actors.Any(actor => !actor.IsHero && actor.StunnedUntil.Microseconds == 3_000_000) &&
    provider.Resolve(overloadState).AttacksPerSecond < acceleratedRate,
    "Overload stuns enemies and immediately removes the Returning Fury acceleration");
var overloadedHero = overloadState.Combat.Actors.Single(actor => actor.IsHero);
long remainingAfterOverload = overloadedHero.NextAttackAt.Microseconds - overloadState.Combat.Time.Microseconds;
long normalInterval = CombatMath.AttackInterval(provider.Resolve(overloadState)).Microseconds;
Check(Math.Abs(remainingAfterOverload - normalInterval) <= 1,
    $"the next attack clock uses normal speed after Overload consumes Returning Fury: {remainingAfterOverload} versus {normalInterval}");
var travelled = engine.Restore(furyState.Copy());
var farm = new FarmStageCommand("fury-travel", furyState.Revision, furyState.Run.RunId,
    EndlessProgression.Current(furyState.Run), furyState.Run.SelectedStageId);
Check(travelled.Execute(farm, purchaseBalance: balance).Status == CommandStatus.Applied,
    "manual encounter replacement succeeds during Returning Fury");
var travelledSnapshot = Reload(travelled.CaptureAtSafePoint());
Check(travelledSnapshot.Combat.Effects.Single(e => e.DefinitionId == furyId).ExpiresAt.Equals(furyDeadline),
    "manual encounter replacement and save keep Returning Fury's original timer");
Check(travelledSnapshot.Combat.Actors.Single(a => a.IsHero).NextAttackAt.CompareTo(
    factory.Prepare(furyState).Combat.Actors.Single(a => a.IsHero).NextAttackAt) < 0,
    "Returning Fury accelerates the first attack in the replacement encounter");

var danger = travelledSnapshot.Copy();
var endangeredHero = danger.Combat.Actors.Single(a => a.IsHero);
endangeredHero.Hp = endangeredHero.RegenAnchorHp = GameNumber.Create(1, -6);
var enemyAttack = danger.Combat.PendingEvents.First(e => e.Kind == ScheduledEventKind.Attack && e.Owner.Value != endangeredHero.InstanceId);
var dangerClock = SimulationScheduler.Restore(danger.Combat.Time, danger.Combat.NextScheduleSequence, danger.Combat.PendingEvents);
dangerClock.SuspendPending(e => e.Kind == ScheduledEventKind.Attack);
dangerClock.Schedule(danger.Combat.Time, enemyAttack.PhasePriority, enemyAttack.Kind, enemyAttack.Owner,
    enemyAttack.OwnerRevision, enemyAttack.DefinitionId);
danger.Combat.PendingEvents.Clear();
danger.Combat.PendingEvents.AddRange(dangerClock.CapturePending());
danger.Combat.NextScheduleSequence = dangerClock.NextSequence;
var downedResult = AdvanceTestCombat(danger, danger.Combat.Time, 1);
Check(downedResult.HeroWasDowned && downedResult.Combat.Effects.Any(e => e.DefinitionId == furyId),
    "another lethal hit keeps Returning Fury's remaining time");
danger.Combat = downedResult.Combat;
var downedTravel = engine.Restore(danger);
var downedFarm = new FarmStageCommand("fury-downed-travel", danger.Revision, danger.Run.RunId,
    EndlessProgression.Current(danger.Run), danger.Run.SelectedStageId);
Check(downedTravel.Execute(downedFarm, purchaseBalance: balance).Status == CommandStatus.Applied,
    "manual encounter replacement succeeds while downed during Returning Fury");
var downedSnapshot = Reload(downedTravel.CaptureAtSafePoint());
Check(downedSnapshot.Combat.Effects.Single(e => e.DefinitionId == furyId).ExpiresAt.Equals(furyDeadline) &&
    downedSnapshot.Combat.PendingEvents.Any(e => e.Kind == ScheduledEventKind.Revive),
    "downed travel retains both the original Fury expiry and the recovery event");

furyState.Combat.Time = new SimTime(500_000);
furyState.Combat.Active = false;
furyState.Combat.EncounterRewardClaimed = true;
var nextFight = engine.Restore(furyState);
var nextPrepared = factory.Prepare(furyState);
nextFight.BeginEncounter(nextPrepared.Combat, effectClock, nextPrepared.GenerationRandom);
var continuedFury = Reload(nextFight.CaptureAtSafePoint());
Check(continuedFury.Combat.Effects.Single(e => e.DefinitionId == furyId).ExpiresAt.Equals(furyDeadline),
    "automatic encounter transition keeps the remaining 3.5 seconds of Returning Fury");
var expiry = continuedFury.Combat.PendingEvents.Single(e => e.Kind == ScheduledEventKind.EffectExpire && e.DefinitionId == furyId);
continuedFury.Combat.PendingEvents.Clear();
continuedFury.Combat.PendingEvents.Add(expiry);
continuedFury.Combat = AdvanceTestCombat(continuedFury, new SimTime(3_999_999)).Combat;
Check(continuedFury.Combat.Effects.Any(e => e.DefinitionId == furyId), "Returning Fury remains just before its deadline");
continuedFury.Combat = AdvanceTestCombat(continuedFury, furyDeadline).Combat;
Check(!continuedFury.Combat.Effects.Any(e => e.DefinitionId == furyId), "Returning Fury expires at the original deadline");

GameState redirectedDuel = null;
for (ulong seed = 1; seed <= 64 && redirectedDuel == null; seed++)
{
    var duel = engine.Create(seed).CaptureAtSafePoint();
    duel.Run.OwnedPowers.Add(Id("P012"));
    duel.Account.UnlockedPowers.Add(Id("P012"));
    duel.Combat = factory.Prepare(duel).Combat;
    var duelist = duel.Combat.Actors.First(a => !a.IsHero);
    duelist.ExtraPowers = new[] { Id("N63") };
    duelist.Hp = duelist.MaxHp = enemyProvider.Resolve(duelist).MaxHp;
    var attack = duel.Combat.PendingEvents.Single(e => e.Kind == ScheduledEventKind.Attack && e.Owner.Value == duelist.InstanceId);
    duel.Combat.PendingEvents.Clear();
    duel.Combat.PendingEvents.Add(attack);
    var result = AdvanceTestCombat(duel, attack.Due, 1);
    var redirected = result.Attacks.FirstOrDefault(a => a.AttackerId == duelist.InstanceId && a.TargetId == duelist.InstanceId);
    if (redirected.TargetId == 0) continue;
    Check(redirected.Result.Hit && redirected.Result.Damage.ResolvedDamage == redirected.Result.RolledDamage,
        "P012 redirected attack hits without a second evasion roll and ignores block");
    Check(!result.Combat.Effects.Any(e => e.DefinitionId == Id("N63.enemy")),
        "a redirected enemy strike cannot start a duel against the attacker itself");
    redirectedDuel = new GameState(duel.Account, duel.Run, result.Combat, duel.Versions, result.Random, duel.Offline);
}
Check(redirectedDuel != null, "reproduced an actual redirected first strike by an N63 enemy");
var invalidDuel = redirectedDuel.Copy();
var invalidEnemy = invalidDuel.Combat.Actors.First(a => !a.IsHero);
var invalidClock = SimulationScheduler.Restore(invalidDuel.Combat.Time, invalidDuel.Combat.NextScheduleSequence,
    invalidDuel.Combat.PendingEvents);
effectClock.ApplyInPlace(invalidDuel.Combat, invalidClock, Id("N63.enemy"), invalidEnemy.InstanceId, invalidEnemy.InstanceId);
invalidDuel.Combat.PendingEvents.Clear();
invalidDuel.Combat.PendingEvents.AddRange(invalidClock.CapturePending());
invalidDuel.Combat.NextScheduleSequence = invalidClock.NextSequence;
bool rejectedInvalidDuel = false;
try { Reload(invalidDuel); }
catch (InvalidOperationException error) when (error.Message == "Invalid expansion effect ownership/capability.")
{ rejectedInvalidDuel = true; }
Check(rejectedInvalidDuel, "the former self-targeted duel produces the reported autosave error");
var upgradeState = Reload(redirectedDuel);
upgradeState.Account.DefeatedBosses.Add(Id("location-04.boss"));
upgradeState.Account.ResetPoints = N(1_000_000);
upgradeState.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Strength)] = 100;
var strengthBefore = provider.ResolvePrimary(upgradeState.Run, upgradeState.Combat, PrimaryStatKind.Strength, upgradeState.Account);
var upgradeSession = engine.Restore(upgradeState);
var buyAmplifier = new PurchaseResetUpgradeCommand("buy-first-amplifier", upgradeState.Revision, upgradeState.Run.RunId, "amp.str", 1, 0);
var upgrade = upgradeSession.ExecutePersisted(buyAmplifier, snapshot => { Reload(snapshot); }, balance, engine.Transition());
var upgraded = Reload(upgradeSession.CaptureAtSafePoint());
Check(upgrade.Status == CommandStatus.Applied && ResetRules.Level(upgraded.Account, "amp.str") == 1 &&
    upgraded.Account.ResetPoints.IsZero, "first Strength exponent purchase is charged and persisted");
Check(provider.ResolvePrimary(upgraded.Run, upgraded.Combat, PrimaryStatKind.Strength, upgraded.Account).CompareTo(strengthBefore) > 0,
    "first Strength exponent purchase increases a stat with 100 EXP purchases");

// Each new card uses the normal hero build and can round-trip through an active encounter.
foreach (var id in Enumerable.Range(70, 15).Select(n => Id("N" + n)))
{
    var sample = engine.Create(404).CaptureAtSafePoint();
    sample.Run.OwnedPowers.Add(id);
    sample.Account.UnlockedPowers.Add(id);
    sample.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Vitality)] = 100;
    sample.Combat = factory.Prepare(sample).Combat;
    sample.Combat.PendingEvents.RemoveAll(entry => entry.Kind == ScheduledEventKind.Attack);
    var result = AdvanceTestCombat(sample, new SimTime(3100000));
    sample.Combat = result.Combat;
    sample.Random = result.Random;
    var restored = Reload(sample);
    Check(restored.Run.OwnedPowers.Contains(id) && restored.Combat.Actors.All(a => a.Hp.CompareTo(a.MaxHp) <= 0),
        "reviewed power has valid hero combat and save: " + id);
    if (id == Id("N71"))
        Check(restored.Combat.Actors.Single(a => a.IsHero).PowerCounters[ReviewPowers.HotSteel] == 3,
            "Hot Steel gains one stack per living second");
    if (id == Id("N76"))
        Check(restored.Combat.Actors.Single(a => a.IsHero).PowerCounters[ReviewPowers.Inspiration] == 1,
            "Steady Pulse activates at three seconds");
}

var lostHealth = engine.Create(180).CaptureAtSafePoint();
lostHealth.Run.OwnedPowers.Add(Id("N84"));
lostHealth.Account.UnlockedPowers.Add(Id("N84"));
lostHealth.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Vitality)] = 100;
lostHealth.Combat = factory.Prepare(lostHealth).Combat;
var lostHero = lostHealth.Combat.Actors.Single(a => a.IsHero);
var lostEnemy = lostHealth.Combat.Actors.First(a => !a.IsHero);
var healthyVitality = provider.ResolvePrimary(lostHealth.Run, lostHealth.Combat, PrimaryStatKind.Vitality, lostHealth.Account);
var lostClock = SimulationScheduler.Restore(lostHealth.Combat.Time, lostHealth.Combat.NextScheduleSequence, lostHealth.Combat.PendingEvents);
lostClock.SuspendPending(e => e.Kind == ScheduledEventKind.Attack);
lostClock.Schedule(lostHealth.Combat.Time, 0, ScheduledEventKind.Attack, new InstanceId(lostEnemy.InstanceId),
    lostEnemy.AttackClockRevision, lostEnemy.DefinitionId);
lostHealth.Combat.PendingEvents.Clear();
lostHealth.Combat.PendingEvents.AddRange(lostClock.CapturePending());
lostHealth.Combat.NextScheduleSequence = lostClock.NextSequence;
lostHero.Hp = lostHero.RegenAnchorHp = lostHero.MaxHp.Multiply(GameNumber.Create(8, -1));
var hitChance = CombatMath.HitChance(enemyProvider.Resolve(lostEnemy), provider.Resolve(lostHealth), balance);
for (ulong seed = 0; ; seed++)
{
    var randomState = SessionRandomState.Create(seed);
    if (Pcg32.Restore(randomState.Combat.State, randomState.Combat.Increment).NextUnitDouble() >= hitChance) continue;
    lostHealth.Random = randomState;
    break;
}
var lostResult = AdvanceTestCombat(lostHealth, new SimTime(0));
lostHealth.Combat = lostResult.Combat;
lostHealth.Random = lostResult.Random;
lostHero = lostHealth.Combat.Actors.Single(a => a.IsHero);
Check(lostHero.Life == ActorLifeState.Alive && lostHero.PowerCounters.ContainsKey(ReviewPowers.LostHealth) &&
    provider.ResolvePrimary(lostHealth.Run, lostHealth.Combat, PrimaryStatKind.Vitality, lostHealth.Account) ==
        healthyVitality.Divide(N(100)), "Lost Health switches from x20 to x0.2 on a surviving hit below 80 percent");
Check(lostHero.Hp.CompareTo(lostHero.MaxHp.Multiply(GameNumber.Create(8,-1))) < 0, "Lost Health preserves HP ratio while rebasing");
lostHealth = Reload(lostHealth);
lostHero = lostHealth.Combat.Actors.Single(a => a.IsHero);
lostHero.Hp = lostHero.RegenAnchorHp = lostHero.MaxHp;
Check(provider.ResolvePrimary(lostHealth.Run, lostHealth.Combat, PrimaryStatKind.Vitality, lostHealth.Account) ==
    healthyVitality.Divide(N(100)), "healing above the threshold does not clear Lost Health");
var farmState = lostHealth.Copy();
var farmHero = farmState.Combat.Actors.Single(a => a.IsHero);
farmHero.Hp = farmHero.RegenAnchorHp = farmHero.MaxHp.Multiply(GameNumber.Create(5, -1));
var farmSession = engine.Restore(farmState);
var switched = farmSession.Execute(new FarmStageCommand("lost-health-farm", farmSession.ReadView().Revision,
    farmState.Run.RunId, farmState.Run.SelectedStageId.Value, farmState.Run.SelectedStageId), purchaseBalance: balance);
var farmResult = farmSession.CaptureAtSafePoint();
farmHero = farmResult.Combat.Actors.Single(a => a.IsHero);
Check(switched.Status == CommandStatus.Applied && !farmHero.PowerCounters.ContainsKey(ReviewPowers.LostHealth) &&
    farmHero.Hp == farmHero.MaxHp.Multiply(GameNumber.Create(5,-1)) &&
    provider.ResolvePrimary(farmResult.Run, farmResult.Combat, PrimaryStatKind.Vitality, farmResult.Account) == healthyVitality,
    "switching battles clears Lost Health and preserves the health percentage");
lostHero.Hp = lostHero.RegenAnchorHp = GameNumber.Create(1, -8);
lostEnemy = lostHealth.Combat.Actors.First(a => !a.IsHero);
lostHealth.Combat.PendingEvents.RemoveAll(e => e.Kind == ScheduledEventKind.Attack);
lostClock = SimulationScheduler.Restore(lostHealth.Combat.Time, lostHealth.Combat.NextScheduleSequence, lostHealth.Combat.PendingEvents);
lostClock.Schedule(lostHealth.Combat.Time, 0, ScheduledEventKind.Attack, new InstanceId(lostEnemy.InstanceId),
    lostEnemy.AttackClockRevision, lostEnemy.DefinitionId);
lostHealth.Combat.PendingEvents.AddRange(lostClock.CapturePending());
lostHealth.Combat.NextScheduleSequence = lostClock.NextSequence;
lostHealth.Random = SessionRandomState.Create(180);
for (ulong seed = 0; ; seed++)
{
    var randomState = SessionRandomState.Create(seed);
    if (Pcg32.Restore(randomState.Combat.State, randomState.Combat.Increment).NextUnitDouble() >= hitChance) continue;
    lostHealth.Random = randomState;
    break;
}
lostHealth.Combat = AdvanceTestCombat(lostHealth, lostHealth.Combat.Time).Combat;
lostHero = lostHealth.Combat.Actors.Single(a => a.IsHero);
Check(lostHero.Life == ActorLifeState.Downed && !lostHero.PowerCounters.ContainsKey(ReviewPowers.LostHealth) &&
    lostHealth.Combat.PendingEvents.Count(e => e.Kind == ScheduledEventKind.Revive) == 1,
    "death clears Lost Health and schedules exactly one recovery");

var tempo = engine.Create(446).CaptureAtSafePoint();
tempo.Run.OwnedPowers.Add(Id("N82"));
tempo.Account.UnlockedPowers.Add(Id("N82"));
tempo.Combat = factory.Prepare(tempo).Combat;
tempo.Combat.Active = false;
tempo.Combat.Time = new SimTime(2000000);
tempo.Combat.PendingEvents.Clear();
foreach (var foe in tempo.Combat.Actors.Where(a => !a.IsHero))
{
    foe.Life = ActorLifeState.Dead;
    foe.Hp = GameNumber.Zero;
    tempo.Combat.ExpCreditedEnemies.Add(foe.InstanceId);
}
var tempoEncounter = content.Encounters[tempo.Combat.EncounterId];
var baseTempoExp = CatalogEncounterRewardPolicy.ComputeExp(tempoEncounter, tempo, content);
tempo.Combat.ExpGrantedForKills = baseTempoExp;
tempo.Run.Exp = baseTempoExp;
ReviewPowers.MarkVictory(tempo.Combat, tempo.Combat.Time);
var tempoSession = new GameSession(tempo, content);
var tempoPolicy = new CatalogEncounterRewardPolicy(content, gear);
var tempoPayout = tempoSession.ResolveEncounterClear(tempoPolicy);
var wantedTempoExp = baseTempoExp.Multiply(GameNumber.Create(18,-1));
Check(tempoPayout.ExpGranted == wantedTempoExp.Subtract(baseTempoExp) &&
    tempoSession.CaptureAtSafePoint().Run.Exp == wantedTempoExp,
    "Tempo Contract settles the 80 percent bonus exactly once after per-enemy EXP credit");
Check(tempoSession.ResolveEncounterClear(tempoPolicy).ExpGranted.IsZero, "Tempo Contract cannot pay twice");

var newPerks = Enumerable.Range(70, 15).Select(n => Id("N" + n)).ToArray();
var gateState = engine.Create(109).CaptureAtSafePoint();
var normalChoice = content.Locations.Values.SelectMany(l => l.Milestones)
    .First(m => m.Kind == ProgressMilestoneKind.PowerChoice && m.FixedOfferOptions.Count == 0);
gateState.Run.TriggeredMilestones.Add(normalChoice.Id);
gateState.Run.PendingPowerChoiceMilestones.Add(normalChoice.Id);
gateState.Account.UnlockedPowers.Clear();
gateState.Account.UnlockedPowers.Add(newPerks[0]);
var beforeGate = engine.Restore(gateState);
var offerPolicy = new WeightedPowerOfferPolicy(content,balance);
Check(!beforeGate.GenerateNextPowerOffer(offerPolicy).Generated &&
    beforeGate.ReadPowersBrowser().Library.Where(card=>newPerks.Contains(Id(card.Power.Id))).All(card=>!card.Unlocked),
    "all fifteen cards stay locked before Endless even with a former unlock marker");
gateState.Run.PendingPowerOffer.Add(newPerks[0]);
gateState.Run.ActivePowerOfferMilestoneId = normalChoice.Id;
var oldOffer = Reload(gateState);
Check(oldOffer.Run.PendingPowerOffer.Count == 0 && oldOffer.Run.PendingPowerChoiceMilestones.Contains(normalChoice.Id),
    "loading an early legacy offer preserves the unspent choice milestone");
gateState.Run.PendingPowerOffer.Clear();
gateState.Run.ActivePowerOfferMilestoneId = default;
gateState.Run.SelectedStageId = EndlessContent.GateId;
gateState.Combat = factory.Prepare(gateState).Combat;
gateState.Combat.Active = false;
gateState.Combat.PendingEvents.Clear();
foreach (var foe in gateState.Combat.Actors.Where(a=>!a.IsHero))
{
    foe.Hp = GameNumber.Zero;
    foe.Life = ActorLifeState.Dead;
}
var atGate = engine.Restore(gateState);
Check(atGate.ResolveEncounterClear(tempoPolicy).Applied, "the actual final boss reward resolves");
var gateResult = atGate.CaptureAtSafePoint();
Check(EndlessProgression.Unlocked(gateResult.Account) && newPerks.All(gateResult.Account.UnlockedPowers.Contains) &&
    newPerks.All(id => !gateResult.Run.OwnedPowers.Contains(id)), "Endless unlock permanently opens all fifteen cards without granting ownership");
Check(atGate.GenerateNextPowerOffer(offerPolicy).Options.Any(newPerks.Contains), "a regular power choice can roll the new cards after Endless opens");
var laterRun = engine.Create(110).CaptureAtSafePoint();
laterRun.Account.DefeatedBosses.Add(EndlessContent.GateId);
var returning = engine.Restore(laterRun).CaptureAtSafePoint();
Check(newPerks.All(returning.Account.UnlockedPowers.Contains) && !EndlessProgression.Accessible(returning.Run),
    "existing Endless unlock backfills on load and persists across a fresh run");

var plateState = engine.Create(172).CaptureAtSafePoint();
plateState.Run.OwnedPowers.Add(Id("N72"));
plateState.Combat = factory.Prepare(plateState).Combat;
var plateHero = plateState.Combat.Actors.Single(a=>a.IsHero);
var plateDamage = provider.Resolve(plateState).MaxDamage;
Check(ReviewPowers.PlateAmount(plateHero,new SimTime(4999999)) == plateHero.MaxHp.Multiply(GameNumber.Create(15,-2)) &&
    ReviewPowers.PlateAmount(plateHero,new SimTime(5000000)).IsZero,
    "plate is visible before five seconds and expires at the exact deadline");
plateState.Combat.Time = new SimTime(5000000);
Check(provider.Resolve(plateState).MaxDamage.Multiply(N(2)) == plateDamage,
    "maximum damage drops on the same boundary as the barrier");
var exactlyTwo = tempo.Copy();
var tempoHero = exactlyTwo.Combat.Actors.Single(a=>a.IsHero);
tempoHero.PowerCounters.Remove("N82.fast");
ReviewPowers.MarkVictory(exactlyTwo.Combat, new SimTime(2000001));
Check(!ReviewPowers.FastVictory(exactlyTwo), "a victory one microsecond late does not qualify");
exactlyTwo.Combat.Collections.Died = true;
ReviewPowers.MarkVictory(exactlyTwo.Combat, new SimTime(1999999));
Check(!ReviewPowers.FastVictory(exactlyTwo), "a fast victory with a death does not qualify");

var wardrobe = engine.Create(181).CaptureAtSafePoint();
wardrobe.Run.OwnedPowers.Add(Id("N81"));
var wardrobeBase = provider.ResolvePrimary(wardrobe.Run,wardrobe.Combat,PrimaryStatKind.Agility,wardrobe.Account);
var twoSlots = content.Items.Values.Where(x=>x.Id.Value.StartsWith("procedural-"))
    .GroupBy(x=>x.Slot).Take(2).Select(g=>g.First()).ToArray();
for(int i=0;i<2;i++)
{
    var item = new ItemInstanceState { InstanceId=(ulong)i+1, DefinitionId=twoSlots[i].Id, Procedural=true,
        ItemLevel=1, Rarity=ItemRarity.Common, AffixIds=new[]{Id("affix.strength")}, SourceLocationId=Id("location-01") };
    wardrobe.Run.Inventory.Add(item);
    wardrobe.Run.EquippedItems.Add(twoSlots[i].Slot,item.InstanceId);
    Check(provider.ResolvePrimary(wardrobe.Run,wardrobe.Combat,PrimaryStatKind.Agility,wardrobe.Account) ==
        (i==0 ? wardrobeBase : wardrobeBase.Divide(N(3))), "wardrobe threshold with "+(i+1)+" items");
}

var set = engine.Create(180).CaptureAtSafePoint();
var setSlots = content.Items.Values.Where(x=>x.Id.Value.StartsWith("procedural-"))
    .GroupBy(x=>x.Slot).Take(6).Select(g=>g.First()).ToArray();
var commonAffixes = new[] { Id("affix.strength"), Id("affix.vitality"), Id("affix.agility") };
for (int i=0; i<setSlots.Length; i++)
{
    var item = new ItemInstanceState { InstanceId=(ulong)i+1, DefinitionId=setSlots[i].Id, Procedural=true,
        ItemLevel=1, Rarity=ItemRarity.Legendary, AffixIds=(ContentId[])commonAffixes.Clone(), SourceLocationId=Id("location-01") };
    set.Run.Inventory.Add(item);
    set.Run.EquippedItems.Add(setSlots[i].Slot,item.InstanceId);
}
var lastPiece = set.Run.Inventory.Last();
set.Run.EquippedItems.Remove(setSlots.Last().Slot);
var fiveBefore = provider.ResolvePrimary(set.Run,set.Combat,PrimaryStatKind.Strength,set.Account);
set.Run.OwnedPowers.Add(Id("N80"));
Check(provider.ResolvePrimary(set.Run,set.Combat,PrimaryStatKind.Strength,set.Account) == fiveBefore, "five set pieces give no bonus");
set.Run.EquippedItems.Add(setSlots.Last().Slot,lastPiece.InstanceId);
foreach (int common in new[] {3,2,1})
{
    var foreign = new[] {Id("affix.dexterity"), Id("affix.dexterity"), Id("affix.accuracy")};
    lastPiece.AffixIds = commonAffixes.Take(common).Concat(foreign.Take(3-common)).ToArray();
    set.Run.OwnedPowers.Remove(Id("N80"));
    var baseSet = provider.ResolvePrimary(set.Run,set.Combat,PrimaryStatKind.Strength,set.Account);
    set.Run.OwnedPowers.Add(Id("N80"));
    Check(provider.ResolvePrimary(set.Run,set.Combat,PrimaryStatKind.Strength,set.Account) ==
        baseSet.Multiply(N(common==3?5:3)), "set factor with "+common+" shared attributes");
}
var rhythm = engine.Create(178).CaptureAtSafePoint();
rhythm.Run.OwnedPowers.Add(Id("N78"));
rhythm.Account.UnlockedPowers.Add(Id("N78"));
rhythm.Combat = factory.Prepare(rhythm).Combat;
rhythm.Combat.PendingEvents.Clear();
var rhythmHero = rhythm.Combat.Actors.Single(a=>a.IsHero);
var rhythmEnemy = rhythm.Combat.Actors.First(a=>!a.IsHero);
var rhythmClock = SimulationScheduler.Restore(rhythm.Combat.Time,rhythm.Combat.NextScheduleSequence,rhythm.Combat.PendingEvents);
var firstSlow = effectClock.ApplyInPlace(rhythm.Combat,rhythmClock,Id("enemy.cast.slow"),rhythmEnemy.InstanceId,rhythmHero.InstanceId);
var laterSlow = effectClock.ApplyInPlace(rhythm.Combat,rhythmClock,Id("enemy.cast.slow"),rhythmEnemy.InstanceId,rhythmHero.InstanceId,SimDuration.FromSeconds(3));
rhythmHero.PowerCounters["N78.slow"] = (long)firstSlow.InstanceId;
rhythm.Combat.PendingEvents.AddRange(rhythmClock.CapturePending());
rhythm.Combat.NextScheduleSequence = rhythmClock.NextSequence;
var shifted = AdvanceTestCombat(rhythm,firstSlow.ExpiresAt).Combat;
Check(shifted.Effects.Any(e=>e.InstanceId==laterSlow.InstanceId) &&
    shifted.Effects.Count(e=>e.DefinitionId==Id("N78.rhythm"))==1,
    "the first enemy slow ending triggers the rhythm buff even if another slow from the same enemy remains");

// Confirm the reviewed values against actual capped absorption.
Check(content.Effects.Values.Where(e=>e.Operation==EffectOperation.IgnoreBlock).All(e=>e.Basis==EffectBasis.BlockAbsorption),
    "every authored production bypass uses final block absorption");
var cappedBlock = N(100_000);
var breakValues = new[] {13,5,18,10,13,15,20,13}; // N15 heavy hit excludes N70.
var stackedBlock = cappedBlock;
var absorption = GameNumber.Create(95,-2);
foreach (var percent in breakValues)
{
    var fraction = GameNumber.Create(percent,-2);
    stackedBlock = CombatMath.PierceBlock(stackedBlock,fraction,balance);
    absorption = absorption.Multiply(GameNumber.One.Subtract(fraction));
    var dealt = CombatMath.ApplyBlock(N(100),stackedBlock,balance).ToBoundedDouble();
    Check(Math.Abs(dealt - 100*(1-absorption.ToBoundedDouble())) < 1e-10,
        "reviewed block cuts multiply remaining capped absorption for " + percent);
}
Check(CombatMath.ApplyBlock(N(100), CombatMath.PierceBlock(GameNumber.Zero, GameNumber.Create(13,-2), balance),balance) == N(100) &&
    CombatMath.ApplyBlock(N(100), CombatMath.PierceBlock(cappedBlock,GameNumber.One,balance),balance) == N(100),
    "zero Block and complete piercing preserve raw damage");
Check(content.Effects[Id("N01.max")].Magnitude==N(3), "shield bash converts three times block into max damage");
var peer = engine.Create(442).CaptureAtSafePoint();
peer.Run.OwnedPowers.UnionWith(new[] {Id("P005"),Id("P007"),Id("P011"),Id("P025")});
peer.Combat = factory.Prepare(peer).Combat;
var peerHero = peer.Combat.Actors.Single(a=>a.IsHero);
var peerEnemy = peer.Combat.Actors.First(a=>!a.IsHero);
var revisedPierce = new CatalogAttackModifierPolicy(content,peer.Run).ModifyBlock(peerHero,peerEnemy,cappedBlock,new ZeroRandom());
Check(Math.Abs(CombatMath.PreviewBlockReduction(revisedPierce,balance)-.95*.87*.95*.82*.87) < 1e-10,
    "authored P005, P007, P011 and P025 all pierce final absorption");
Check(CatalogAttackModifierPolicy.ExcessPierce(N(1000),GameNumber.One,balance)==GameNumber.Create(15,-2),
    "excess accuracy pierce caps at 15 percent");

var coverState = engine.Create(85).CaptureAtSafePoint();
coverState.Run.OwnedPowers.Add(Id("N03"));
coverState.Combat = factory.Prepare(coverState).Combat;
var coveredHero = coverState.Combat.Actors.Single(a=>a.IsHero);
var coverAmount = coveredHero.MaxHp.Multiply(GameNumber.Create(25,-2));
Check(ReviewPowers.CoverAmount(coveredHero,new SimTime(2999999))==coverAmount &&
    ReviewPowers.CoverAmount(coveredHero,new SimTime(3000000)).IsZero,
    "cover opens at full HP and expires at exactly three seconds");
var firstCoverHit = coverAmount.Multiply(GameNumber.Create(4,-1));
Check(ReviewPowers.AbsorbCover(coveredHero,new SimTime(500000),firstCoverHit).IsZero &&
    ReviewPowers.AbsorbCover(coveredHero,new SimTime(1000000),firstCoverHit).IsZero &&
    ReviewPowers.CoverAmount(coveredHero,new SimTime(1000000)) == coverAmount.Subtract(firstCoverHit).Subtract(firstCoverHit),
    "cover protects multiple hits from the same pool");
coveredHero.Hp=coveredHero.MaxHp.Multiply(GameNumber.Create(9,-1));
Check(ReviewPowers.CoverAmount(factory.Prepare(coverState).Combat.Actors.Single(a=>a.IsHero),new SimTime(0)).IsZero,
    "cover does not start below full HP");

var pulse = engine.Create(98).CaptureAtSafePoint();
pulse.Run.OwnedPowers.UnionWith(new[]{Id("N08"),Id("N48")});
pulse.Account.UnlockedPowers.UnionWith(pulse.Run.OwnedPowers);
pulse.Combat=factory.Prepare(pulse).Combat;
var pulseHero=pulse.Combat.Actors.Single(a=>a.IsHero);
var pulseEnemy=pulse.Combat.Actors.First(a=>!a.IsHero);
pulseHero.Hp=pulseHero.RegenAnchorHp=pulseHero.MaxHp.Multiply(GameNumber.Create(5,-1));
pulse.Combat.PendingEvents.Clear();
pulse.Combat=effectClock.Apply(pulse.Combat,Id("N08.vulnerable"),pulseHero.InstanceId,pulseEnemy.InstanceId);
var pulseStep=AdvanceTestCombat(pulse,new SimTime(500000));
var wave=pulseStep.Reactions.Single(a=>a.EffectId==Id("N48"));
var pulseAfter=pulseStep.Combat.Actors.Single(a=>a.IsHero);
var waveRaw=pulseAfter.MaxHp.Subtract(pulseAfter.Hp).Multiply(GameNumber.Create(2,-2));
var pulseBlock=enemyProvider.Resolve(pulseEnemy,pulse.Combat).Block;
Check(wave.Damage==CombatMath.ApplyBlock(waveRaw.Multiply(GameNumber.Create(125,-2)),pulseBlock,balance) &&
    pulseStep.Combat.PendingEvents.Any(e=>e.DefinitionId==Id("N48")&&e.Due.Microseconds==1000000),
    "the first wave fires at half a second, uses two percent missing HP and receives N08 periodic amplification");
Check(CatalogAttackModifierPolicy.AmplifyIncoming(content,pulse.Combat,pulseEnemy,N(100))==N(125),
    "N08 amplifies a block-free damage packet by 25 percent");

var breath = engine.Create(81).CaptureAtSafePoint();
breath.Run.OwnedPowers.Add(Id("N37"));
breath.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Vitality)]=100;
breath.Combat=factory.Prepare(breath).Combat;
ActorState HeroIn(GameState sample)=>sample.Combat.Actors.Single(a=>a.IsHero);
ActorState FoeIn(GameState sample)=>sample.Combat.Actors.First(a=>!a.IsHero);
CombatTimelineResult ForceReviewedHit(GameState sample, bool heroAttacks, bool hits)
{
    var source = heroAttacks ? HeroIn(sample) : FoeIn(sample);
    var target = heroAttacks ? FoeIn(sample) : HeroIn(sample);
    var live = new CatalogCombatStatsProvider(sample.Run,content,balance,enemyProvider,sample.Account);
    var chance = CombatMath.HitChance(live.Resolve(source,sample.Combat),live.Resolve(target,sample.Combat),balance);
    for (ulong seed=1; ; seed++)
    {
        var candidate=SessionRandomState.Create(seed);
        if ((Pcg32.Restore(candidate.Combat.State,candidate.Combat.Increment).NextUnitDouble() < chance) != hits) continue;
        sample.Random=candidate;break;
    }
    var clock=SimulationScheduler.Restore(sample.Combat.Time,sample.Combat.NextScheduleSequence,sample.Combat.PendingEvents);
    clock.SuspendPending(e=>e.Kind==ScheduledEventKind.Attack);
    clock.Schedule(sample.Combat.Time,0,ScheduledEventKind.Attack,new InstanceId(source.InstanceId),source.AttackClockRevision,source.DefinitionId);
    sample.Combat.PendingEvents.Clear();
    sample.Combat.PendingEvents.AddRange(clock.CapturePending());
    sample.Combat.NextScheduleSequence=clock.NextSequence;
    var result=AdvanceTestCombat(sample,sample.Combat.Time,1);
    sample.Combat=result.Combat;
    sample.Random=result.Random;
    return result;
}
for (int hit=1;hit<=5;hit++)
{
    ForceReviewedHit(breath,heroAttacks:false,hits:true);
    Check(HeroIn(breath).PowerCounters[ReviewPowers.ReserveBreath]==hit,"reserve breath counts enemy hit "+hit);
}
var chargedBreath=breath.Copy();
ForceReviewedHit(breath,heroAttacks:true,hits:false);
Check(!HeroIn(breath).PowerCounters.ContainsKey(ReviewPowers.ReserveBreath),"a miss spends the ready reserve breath charge");
var boostedStrike=ForceReviewedHit(chargedBreath,heroAttacks:true,hits:true).Attacks.Single().Result;
var baselineStrike=ForceReviewedHit(breath,heroAttacks:true,hits:true).Attacks.Single().Result;
Check(boostedStrike.RolledDamage==baselineStrike.RolledDamage.Add(provider.Resolve(breath).MinDamage.Multiply(GameNumber.Create(5,-1))),
    "reserve breath adds half the minimum damage to the next hit");

bool interceptTriggered = false;
for (ulong seed=1; seed<=200 && !interceptTriggered; seed++)
{
    var cast=engine.Create(seed).CaptureAtSafePoint();
    cast.Run.OwnedPowers.UnionWith(new[]{Id("N08"),Id("P005")});
    cast.Combat=factory.Prepare(cast).Combat;
    cast.Combat.PendingEvents.RemoveAll(e=>e.Owner.Value!=HeroIn(cast).InstanceId);
    var swing=cast.Combat.PendingEvents.First(e=>e.Kind==ScheduledEventKind.Attack);
    var hit=AdvanceTestCombat(cast,swing.Due,1,withStun:true);
    if (!hit.Combat.Actors.Any(a=>!a.IsHero&&a.StunnedUntil.CompareTo(swing.Due)>0)) continue;
    Check(hit.Combat.Effects.Single(e=>e.DefinitionId==Id("N08.vulnerable")).ExpiresAt.Microseconds==
        swing.Due.Add(SimDuration.FromSeconds(3)).Microseconds, "real P005 stun starts the three-second N08 debuff");
    interceptTriggered=true;
}
Check(interceptTriggered,"reproduced a real intercept stun");

// One bounded encounter per power: actual combat handlers, independent actor state, stat and timer paths.
int tested=0;var failures=new List<string>();
foreach(var power in content.Powers.Keys.Where(power => !ReviewPowers.IsHeroOnly(power)).OrderBy(x=>x))try{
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
sealed class ZeroRandom:IRandomStream { public uint NextUInt32()=>0; public double NextUnitDouble()=>0; public uint NextBounded(uint upperBound)=>0; }
sealed class LootRandom:IRandomStream{
 int draws;uint state;public LootRandom(uint seed){state=seed+1;}
 public uint NextUInt32(){state=unchecked(state*1664525+1013904223);return state;}
 public uint NextBounded(uint bound)=>NextUInt32()%bound;
 public double NextUnitDouble()=>draws++==0?.99:.001;
}
