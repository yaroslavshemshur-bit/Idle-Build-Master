using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Domain;
using IBM.Application;
using IBM.Authoring;
using IBM.Infrastructure;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
namespace IBM.Tests.EditMode
{
    public sealed class CE04EffectTests
    {
        private GameContentAsset asset;
        private ContentCatalog catalog;
        private BalanceCatalog balance;
        private RunState run;
        private CombatState combat;
        private CatalogCombatStatsProvider stats;
        private static void Set(object target,string property,object value)=>target.GetType().GetProperty(property).SetValue(target,value);
        private static GameState Clone(GameState s)=>(GameState)typeof(GameState).GetMethod("Copy",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s,null);
        private static GameNumber N(long n) => GameNumber.FromInt64(n);
        private static AuthoredNumber A(string c, string e = "0") => new AuthoredNumber { coefficient=c, exponent=e };
        private static EffectRecord E(string id, EffectTrigger trigger, EffectOperation operation, string c,
        CombatStat stat=default, double p=1, double duration=0, EffectRecipient recipient=EffectRecipient.Hero,
        EffectBasis basis=EffectBasis.Authored, string exponent="0", StatModifierKind kind=StatModifierKind.Multiplier, CombatStat source=default) =>
        new EffectRecord { id=id, trigger=trigger, operation=operation, magnitude=A(c,exponent), statTarget=stat,
            probability=p, durationSeconds=duration, recipient=recipient, basis=basis, statKind=kind, sourceStat=source };
        [SetUp] public void Setup()
        {
            balance=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
            asset=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset"));
            CE12PublicationTests.SliceFirstLocation(asset); // Historical synthetic handler probes, not production verification.
            asset.contentVersion="content-expansion-v1";
            // Isolated fixture authors the approved tuple by enum name. Production asset is CE12-owned.
            foreach (var effect in asset.effects)
            if (effect.trigger == EffectTrigger.OnAttack && effect.operation == EffectOperation.Revive)
            effect.operation = EffectOperation.IgnoreBlock;
            var effects=new List<EffectRecord>(asset.effects);
            var powers=new List<PowerRecord>(asset.powers);
            Action<string,EffectRecord[]> add=(id, rows)=> { effects.AddRange(rows);
                powers.Add(new PowerRecord { id=id, effectIds=rows.Select(x=>x.id).ToArray() });
            };
            add("P011",new[]{E("P011.bypass",EffectTrigger.OnAttack,EffectOperation.IgnoreBlock,"7",p:.5,recipient:EffectRecipient.HitTarget,exponent:"-1")});
            add("P012",new[]{E("P012.redirect",EffectTrigger.OnIncomingAttack,EffectOperation.RedirectAttack,"1",p:.3,recipient:EffectRecipient.IncomingSource)});
            add("P013",new[]{E("P013.str",EffectTrigger.OnHitTaken,EffectOperation.ModifyStat,"11",CombatStat.Strength,duration:5,exponent:"-1")});
            add("P014",new[]{E("P014.str",EffectTrigger.Passive,EffectOperation.ModifyStat,"20",CombatStat.Strength,basis:EffectBasis.PrimaryMissingHp)});
            add("P015",new[]{E("P015.agi",EffectTrigger.Passive,EffectOperation.ModifyStat,"5",CombatStat.Agility),E("P015.max",EffectTrigger.Passive,EffectOperation.ModifyStat,"5",CombatStat.MaxDamage)});
            add("P016",new[]{E("P016.agi",EffectTrigger.Passive,EffectOperation.ModifyStat,"3",CombatStat.Agility),E("P016.as",EffectTrigger.OnHit,EffectOperation.ModifyStat,"5",CombatStat.AttackSpeedRating,.1,1,EffectRecipient.HitTarget,exponent:"-1"),E("P016.ev",EffectTrigger.OnHit,EffectOperation.ModifyStat,"5",CombatStat.Evasion,.1,1,EffectRecipient.HitTarget,exponent:"-1")});
            add("P017",new[]{E("P017.acc",EffectTrigger.Passive,EffectOperation.ModifyStat,"5",CombatStat.Accuracy),E("P017.min",EffectTrigger.Passive,EffectOperation.ModifyStat,"2",CombatStat.MinDamage,exponent:"-1",kind:StatModifierKind.Conversion,source:CombatStat.Accuracy)});
            add("P018",new[]{E("P018.str",EffectTrigger.Passive,EffectOperation.ModifyStat,"2",CombatStat.Strength),E("P018.block",EffectTrigger.Passive,EffectOperation.ModifyStat,"5",CombatStat.Block),E("P018.as",EffectTrigger.Passive,EffectOperation.ModifyStat,"5",CombatStat.AttackSpeedRating,exponent:"-1"),E("P018.ev",EffectTrigger.Passive,EffectOperation.ModifyStat,"5",CombatStat.Evasion,exponent:"-1"),E("P018.regen",EffectTrigger.Passive,EffectOperation.ModifyStat,"25",CombatStat.RegenPerSecond,exponent:"-2")});
            add("P019",new[]{E("P019.reflect",EffectTrigger.OnHitTaken,EffectOperation.DealDamage,"5",p:.5,recipient:EffectRecipient.IncomingSource,basis:EffectBasis.RecipientMitigatedDamage,exponent:"-1")});
            add("P020",new[]{E("P020.acc",EffectTrigger.Passive,EffectOperation.ModifyStat,"3",CombatStat.Accuracy),E("P020.vit",EffectTrigger.Passive,EffectOperation.ModifyStat,"5",CombatStat.Vitality,exponent:"-1"),E("P020.debuff",EffectTrigger.OnHit,EffectOperation.ModifyStat,"75",CombatStat.Vitality,.5,3,EffectRecipient.HitTarget,exponent:"-2")});
            add("P021",new[]{E("P021.vit",EffectTrigger.Passive,EffectOperation.ModifyStat,"2",CombatStat.Vitality),E("P021.as",EffectTrigger.OnHitTaken,EffectOperation.ModifyStat,"5",CombatStat.AttackSpeedRating,.5,1,EffectRecipient.IncomingSource,exponent:"-1")});
            add("P022",new[]{E("P022.vit",EffectTrigger.Passive,EffectOperation.ModifyStat,"5",CombatStat.Vitality),E("P022.regen",EffectTrigger.Passive,EffectOperation.ModifyStat,"10",CombatStat.RegenPerSecond),E("P022.min",EffectTrigger.Passive,EffectOperation.ModifyStat,"5",CombatStat.MinDamage,exponent:"-1"),E("P022.max",EffectTrigger.Passive,EffectOperation.ModifyStat,"5",CombatStat.MaxDamage,exponent:"-1")});
            add("P023",new[]{E("P023.vit",EffectTrigger.Passive,EffectOperation.ModifyStat,"5",CombatStat.Vitality),E("P023.regen",EffectTrigger.Passive,EffectOperation.ModifyStat,"2",CombatStat.RegenPerSecond),E("P023.heal",EffectTrigger.OnHit,EffectOperation.Heal,"1",p:.25,basis:EffectBasis.ResolvedDamage,exponent:"-1")});
            add("P024",new[]{E("P024.ev",EffectTrigger.Passive,EffectOperation.ModifyStat,"5",CombatStat.Evasion),E("P024.redirect",EffectTrigger.OnIncomingAttack,EffectOperation.RedirectAttack,"1",p:.1,recipient:EffectRecipient.IncomingSource)});
            add("P025",new[]{E("P025.regen",EffectTrigger.Passive,EffectOperation.ModifyStat,"2",CombatStat.RegenPerSecond,exponent:"-1"),E("P025.reflect",EffectTrigger.OnHitTaken,EffectOperation.DealDamage,"5",recipient:EffectRecipient.IncomingSource,basis:EffectBasis.RecipientMitigatedDamage,exponent:"-1"),E("P025.bypass",EffectTrigger.OnAttack,EffectOperation.IgnoreBlock,"5",recipient:EffectRecipient.HitTarget,exponent:"-1"),E("P025.death",EffectTrigger.OnDeath,EffectOperation.DealDamage,"2",recipient:EffectRecipient.PrimaryEnemy,basis:EffectBasis.MaxDamage)});
            var items=new List<ItemRecord>(asset.items);
            var itemEffects=new[]{new[]{E("I002.dex",EffectTrigger.Passive,EffectOperation.ModifyStat,"2",CombatStat.MaxDamage,kind:StatModifierKind.Conversion,source:CombatStat.Dexterity)},new[]{E("I003.acc",EffectTrigger.Passive,EffectOperation.ModifyStat,"2",CombatStat.Accuracy),E("I003.ev",EffectTrigger.Passive,EffectOperation.ModifyStat,"2",CombatStat.Evasion)},new[]{E("I004.hp",EffectTrigger.Passive,EffectOperation.ModifyStat,"15",CombatStat.MaxHp,exponent:"-1"),E("I004.regen",EffectTrigger.Passive,EffectOperation.ModifyStat,"2",CombatStat.RegenPerSecond)}};
            for(int i=0;i<3;i++){effects.AddRange(itemEffects[i]);
                items.Add(new ItemRecord{id=new[]{"quarry-sigil","scout-charm","warden-heart"}[i],slot=i==2?"Chest":"Accessory",effectIds=itemEffects[i].Select(x=>x.id).ToArray()});
            }
            asset.effects=effects.ToArray();
            asset.powers=powers.ToArray();
            asset.items=items.ToArray();
            asset.powerExpModifiers=asset.powerExpModifiers.Concat(new[]{new PowerExpModifierRecord{powerId="P012",multiplier=A("10")}}).ToArray();
            Compile();
        }
        private void Compile()=>catalog=asset.Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),balance);
        [TearDown] public void Teardown()=>UnityEngine.Object.DestroyImmediate(asset);
        private void Prepare(params string[] owned)
        {
            run=new RunState("ce04-run",catalog.StartingStageId);
            foreach(var id in owned)run.OwnedPowers.Add(new ContentId(id));
            var encounter=catalog.Encounters[catalog.Stages[catalog.StartingStageId].EncounterIds[0]];
            var enemy=encounter.EnemyIds[0];
            combat=new CombatState(encounter.Id,new SimTime(0),new[]{new ActorState{InstanceId=1,DefinitionId=new ContentId("hero"),IsHero=true,Life=ActorLifeState.Alive,Hp=N(1),MaxHp=N(1)},new ActorState{InstanceId=2,DefinitionId=enemy,Life=ActorLifeState.Alive,Hp=N(1),MaxHp=N(1),DistanceFromHero=1},new ActorState{InstanceId=3,DefinitionId=enemy,Life=ActorLifeState.Alive,Hp=N(1),MaxHp=N(1),DistanceFromHero=2}});
            stats=new CatalogCombatStatsProvider(run,catalog,balance,new CatalogEnemyStatsProvider(catalog,balance));
            foreach(var actor in combat.Actors){actor.MaxHp=stats.Resolve(actor,combat).MaxHp;
                actor.Hp=actor.MaxHp;
                actor.RegenAnchorHp=actor.Hp;
                actor.NextAttackAt=new SimTime(100000000);
                actor.AttackClockRevision=1;
            }
        }
        private CombatTimelineResult Hit(ulong attacker=1,ulong seed=1,CombatState source=null,SessionRandomState random=null)
        {
            var draft=(source??combat).Copy();
            if(source==null)foreach(var actor in draft.Actors)actor.RegenAnchorHp=actor.Hp;
            if(source==null){var a=draft.Actors.Single(x=>x.InstanceId==attacker);
                a.NextAttackAt=draft.Time;
                draft.PendingEvents.Add(new ScheduledEvent(draft.Time,0,draft.NextScheduleSequence,ScheduledEventKind.Attack,new InstanceId(attacker),a.AttackClockRevision,a.DefinitionId));
                Set(draft,"NextScheduleSequence",draft.NextScheduleSequence+1);
            }
            return CombatTimeline.Advance(draft,random??SessionRandomState.Create(seed),draft.Time,1,stats,new NearestCombatTargetPolicy(),balance,0,1,HeroDownedAttackClockPolicy.PauseRemaining,effects:new EffectLifetimeController(catalog,2),attackModifiers:new CatalogAttackModifierPolicy(catalog,run),hitTakenActions:new CatalogHitTakenActionPolicy(catalog,run),onHitControl:new CatalogOnHitStunPolicy(catalog,run));
        }
        private CombatTimelineResult Find(Func<CombatTimelineResult,bool> predicate,ulong attacker=1)
        { for(ulong seed=1;seed<10000;seed++){var r=Hit(attacker,seed);
                if(r.Attacks[0].Result.Hit&&predicate(r))return r;
            }throw new Exception("Fixture seed not found");
        }
        private GameState State(CombatState c,SessionRandomState rng)
        {
            var account=new AccountState("ce04-profile");
            foreach(var id in run.OwnedPowers)account.UnlockedPowers.Add(id);
            return new GameState(account,run,c,new VersionStamp(7,4,2,1,"content-expansion-v1"),rng,new OfflineAccountingState());
        }
        [TestCase("P011")][TestCase("P012")][TestCase("P013")][TestCase("P014")][TestCase("P015")][TestCase("P016")][TestCase("P017")][TestCase("P018")][TestCase("P019")][TestCase("P020")][TestCase("P021")][TestCase("P022")][TestCase("P023")][TestCase("P024")][TestCase("P025")]
        public void ApprovedPowerCompilesAndRunsThroughRealPolicies(string id)
        { Prepare(id);
            var snapshot=stats.Resolve(combat.Actors[0],combat);
            Assert.That(snapshot.MaxHp.CompareTo(GameNumber.Zero),Is.GreaterThan(0));
            Assert.That(Hit().Advance.Status,Is.Not.EqualTo(AdvanceStatus.Faulted));
            Assert.That(Hit(2).Advance.Status,Is.Not.EqualTo(AdvanceStatus.Faulted));
        }
        [TestCase("I002","Accessory")][TestCase("I003","Accessory")][TestCase("I004","Chest")]
        public void NamedItemUsesEquippedInstanceAndSharedTransition(string id,string slot)
        {
            Prepare("P017");
            var before=State(combat,SessionRandomState.Create(9));
            var after=Clone(before);
            after.Run.Inventory.Add(new ItemInstanceState{InstanceId=1,DefinitionId=new ContentId(id=="I002"?"quarry-sigil":id=="I003"?"scout-charm":"warden-heart"),ItemLevel=99});
            after.Run.EquippedItems.Add(slot,1);
            var provider=new CatalogHeroStatSnapshotProvider(catalog,balance);
            var baseline=provider.Resolve(before);
            before.Combat.Actors[0].Hp=baseline.MaxHp.Divide(N(2));
            after.Combat.Actors[0].Hp=before.Combat.Actors[0].Hp;
            var transition=new CombatBuildTransition(provider,new RelativeCombatClockAdjustment(balance,0,1));
            transition.Apply(before,after,slot);
            var current=provider.Resolve(after);
            Assert.That(after.Combat.Actors[0].Hp,Is.EqualTo(before.Combat.Actors[0].Hp));
            if(id=="I002")Assert.That(current.MaxDamage,Is.EqualTo(baseline.MaxDamage.Add(N(2).Multiply(new CatalogHeroStatSnapshotProvider(catalog,balance).ResolvePrimary(after.Run,after.Combat,PrimaryStatKind.Dexterity)))));
            if(id=="I003"){Assert.That(current.Accuracy,Is.EqualTo(baseline.Accuracy.Multiply(N(2))));
                Assert.That(current.MinDamage.CompareTo(baseline.MinDamage),Is.GreaterThan(0));
            }
            if(id=="I004"){Assert.That(current.MaxHp,Is.EqualTo(baseline.MaxHp.Multiply(GameNumber.Parse("15","-1"))));
                Assert.That(current.RegenPerSecond,Is.EqualTo(baseline.RegenPerSecond.Multiply(N(2))));
            }
            var removed=Clone(after);
            removed.Run.EquippedItems.Clear();
            transition.Apply(after,removed,slot);
            Assert.That(provider.Resolve(removed).MaxDamage,Is.EqualTo(baseline.MaxDamage));
            Assert.That(removed.Combat.Actors[0].Hp,Is.EqualTo(baseline.MaxHp.Divide(N(2))));
        }
        [Test] public void P014UsesCommittedPrimaryHpAndSwitchesWithoutAccumulation()
        {
            Prepare("P014");
            var provider=new CatalogHeroStatSnapshotProvider(catalog,balance);
            var full=provider.ResolvePrimary(run,combat,PrimaryStatKind.Strength);
            combat.Actors[1].Hp=combat.Actors[1].MaxHp.Divide(N(2));
            Assert.That(provider.ResolvePrimary(run,combat,PrimaryStatKind.Strength),Is.EqualTo(full.Multiply(N(11))));
            Assert.That(provider.ResolvePrimary(run,combat,PrimaryStatKind.Strength),Is.EqualTo(full.Multiply(N(11))));
            combat.Actors[1].Life=ActorLifeState.Dead;
            Assert.That(provider.ResolvePrimary(run,combat,PrimaryStatKind.Strength),Is.EqualTo(full));
            combat.Actors[2].Life=ActorLifeState.Dead;
            Assert.That(provider.ResolvePrimary(run,combat,PrimaryStatKind.Strength),Is.EqualTo(full));
        }
        private sealed class Rolls : IRandomStream
        {private readonly double[] values;
            public int Count;
            public Rolls(params double[] v){values=v;
            }public double NextUnitDouble()=>values[Count++];
            public uint NextBounded(uint bound)=>throw new Exception("Unexpected bounded draw");
            public uint NextUInt32()=>throw new Exception("Unexpected uint draw");
        }
        [TestCase(.05,.9,"P016.as")][TestCase(.9,.05,"P016.ev")][TestCase(.05,.05,"P016.as,P016.ev")][TestCase(.9,.9,"")]
        public void P016RollsIndependentlyInAuthoredOrder(double a,double b,string expected)
        {Prepare("P016");
            var random=new Rolls(a,b);
            var selected=new CatalogHitTakenActionPolicy(catalog,run).Select(EffectTrigger.OnHit,random);
            Assert.That(string.Join(",",selected.Select(x=>x.Id.Value)),Is.EqualTo(expected));
            Assert.That(random.Count,Is.EqualTo(2));
        }
        [Test] public void FatalHitStillConsumesBothP016DrawsAndDoesNotDebuffNextTarget()
        {
            Prepare("P016");
            combat.Actors[1].Hp=GameNumber.Parse("1","-9");
            var result=Find(r=>r.Combat.Actors[1].Life==ActorLifeState.Dead);
            var rng=Pcg32.Restore(result.Random.Combat.State,result.Random.Combat.Increment);
            Assert.That(result.Combat.Effects,Is.Empty);
            // Find the original deterministic seed and advance its ordinary hit/damage + two proc draws.
            bool matched=false;
            for(ulong seed=1;seed<10000;seed++){var q=SessionRandomState.Create(seed);
                var p=Pcg32.Restore(q.Combat.State,q.Combat.Increment);
                p.NextUnitDouble();
                p.NextUInt32();
                p.NextUnitDouble();
                p.NextUnitDouble();
                if(p.State==rng.State){matched=true;
                    break;
                }}Assert.That(matched,Is.True);
        }
        [Test] public void P020ClampsCommittedHpToTheReducedMaximum()
        {
            Prepare("P020");
            var hit=Find(r=>r.Combat.Effects.Count==1);
            var target=hit.Combat.Actors[1];
            var old=combat.Actors[1];
            var final=hit.Attacks[0].Result.Damage.FinalHp;
            Assert.That(target.Hp,Is.EqualTo(GameNumber.Min(final,target.MaxHp)));
            Assert.That(target.MaxHp.CompareTo(old.MaxHp),Is.LessThan(0));
            RoundtripAndContinue(hit);
        }
        [Test] public void P021DebuffsIncomingSourceRatherThanPrimary()
        {Prepare("P021");
            var hit=Find(r=>r.Combat.Effects.Count==1,3);
            Assert.That(hit.Combat.Effects[0].OwnerActorId,Is.EqualTo(3));
            Assert.That(hit.Combat.Effects[0].SourceActorId,Is.EqualTo(1));
            Assert.That(stats.Resolve(hit.Combat.Actors[2],hit.Combat).AttacksPerSecond,Is.LessThan(stats.Resolve(combat.Actors[2],combat).AttacksPerSecond));
            RoundtripAndContinue(hit);
        }
        [Test] public void P013StacksWithoutDrawAndKeepsSeparateExpiry()
        {Prepare("P013");
            var hit=Find(r=>r.Combat.Effects.Count==1,2);
            var next=hit.Combat.Copy();
            var life=new EffectLifetimeController(catalog,2);
            next=life.Apply(next,new ContentId("P013.str"),1,1);
            Assert.That(next.Effects.Count,Is.EqualTo(2));
            var provider=new CatalogHeroStatSnapshotProvider(catalog,balance);
            Assert.That(provider.ResolvePrimary(run,next,PrimaryStatKind.Strength),Is.EqualTo(provider.ResolvePrimary(run,combat,PrimaryStatKind.Strength).Multiply(GameNumber.Parse("121","-2"))));
            RoundtripAndContinue(new CombatTimelineResult(next,hit.Random,hit.Advance,hit.Attacks,hit.Reactions,hit.HitTakenActions));
        }
        private void RoundtripAndContinue(CombatTimelineResult hit)
        {
            var state=State(hit.Combat,hit.Random);
            var codec=new UnityJsonSaveCodec();
            var bytes=codec.Encode(state,catalog);
            var restored=codec.Decode(bytes,catalog,state.Versions);
            Assert.That(codec.Encode(restored,catalog),Is.EqualTo(bytes));
            var life=new EffectLifetimeController(catalog,2);
            var a=CombatTimeline.Advance(hit.Combat,hit.Random,new SimTime(6000000),100,stats,new NearestCombatTargetPolicy(),balance,0,1,HeroDownedAttackClockPolicy.PauseRemaining,effects:life,attackModifiers:new CatalogAttackModifierPolicy(catalog,run),hitTakenActions:new CatalogHitTakenActionPolicy(catalog,run));
            var b=CombatTimeline.Advance(restored.Combat,restored.Random,new SimTime(6000000),100,stats,new NearestCombatTargetPolicy(),balance,0,1,HeroDownedAttackClockPolicy.PauseRemaining,effects:life,attackModifiers:new CatalogAttackModifierPolicy(catalog,run),hitTakenActions:new CatalogHitTakenActionPolicy(catalog,run));
            Assert.That(a.Random.Combat.State,Is.EqualTo(b.Random.Combat.State));
            Assert.That(codec.Encode(State(a.Combat,a.Random),catalog),Is.EqualTo(codec.Encode(State(b.Combat,b.Random),catalog)));
            Assert.That(a.Advance.Status,Is.Not.EqualTo(AdvanceStatus.Faulted));
        }
        [Test] public void P023HealsOnlyMissingHpOnFatalConnectedHit()
        {Prepare("P023");
            combat.Actors[0].Hp=combat.Actors[0].MaxHp.Subtract(GameNumber.Parse("1","-6"));
            combat.Actors[1].Hp=GameNumber.Parse("1","-9");
            var r=Find(x=>x.Vitals.Any(v=>v.Healing));
            Assert.That(r.Combat.Actors[0].Hp,Is.EqualTo(combat.Actors[0].MaxHp));
            Assert.That(r.Vitals.Single(v=>v.Healing).Amount,Is.EqualTo(GameNumber.Parse("1","-6")));
            Assert.That(r.Combat.Actors[1].Life,Is.EqualTo(ActorLifeState.Dead));
        }
        [TestCase("P019")][TestCase("P025")][TestCase("P007")]
        public void ReflectUsesExplicitPacketBasisAndPreservesP007(string id)
        {Prepare(id);
            var r=Find(x=>x.Reactions.Count==1,3);
            var ratio=id=="P007"?GameNumber.Parse("2","-1"):GameNumber.Parse("5","-1");
            var expected=r.Attacks[0].Result.Damage.ResolvedDamage.Multiply(ratio);
            if(id!="P007")expected=CombatMath.ApplyBlock(expected,stats.Resolve(combat.Actors[2],combat).Block,balance);
            Assert.That(r.Reactions[0].TargetActorId,Is.EqualTo(3));
            Assert.That(r.Reactions[0].Damage,Is.EqualTo(expected));
            Assert.That(r.Attacks.Count,Is.EqualTo(1));
        }
        [Test] public void P025DeathCapturesBuffedDamageBeforeCleanupAndCannotRecurse()
        {Prepare("P025","P013");
            combat=new EffectLifetimeController(catalog,2).Apply(combat,new ContentId("P013.str"),1,1);
            combat.Actors[0].Hp=GameNumber.Parse("1","-9");
            var r=Find(x=>x.HeroWasDowned,3);
            Assert.That(r.Attacks.Count,Is.EqualTo(1));
            Assert.That(r.Reactions.Count,Is.EqualTo(2));
            var buffed=combat.Copy();
            buffed=new EffectLifetimeController(catalog,2).Apply(buffed,new ContentId("P013.str"),1,1);
            var captured=stats.Resolve(buffed.Actors[0],buffed).MaxDamage.Multiply(N(2));
            var expected=CombatMath.ApplyBlock(captured,stats.Resolve(combat.Actors[1],combat).Block.Multiply(GameNumber.Parse("5","-1")),balance);
            Assert.That(r.Reactions[1].Damage,Is.EqualTo(expected));
            Assert.That(r.Reactions[1].TargetActorId,Is.EqualTo(2));
            Assert.That(r.Combat.Effects.Any(e=>e.OwnerActorId==1),Is.False);
            RoundtripAndContinue(r);
        }
        [Test] public void MechanicalSelectorsChangeHashAndUnsupportedTupleFailsCompiler()
        {var hash=catalog.MechanicalHash;
            asset.effects.Single(x=>x.id=="P013.str").recipient=EffectRecipient.IncomingSource;
            Compile();
            Assert.That(catalog.MechanicalHash,Is.Not.EqualTo(hash));
            asset.effects.Single(x=>x.id=="P013.str").basis=EffectBasis.MaxDamage;
            Assert.Throws<NotSupportedException>(()=>Compile());
        }
        [TestCase("source")][TestCase("allocator")][TestCase("expiry")][TestCase("duplicate")][TestCase("stacks")]
        public void Schema7RejectsInvalidEffectState(string fault)
        {Prepare("P020");
            var r=Find(x=>x.Combat.Effects.Count==1);
            var state=State(r.Combat,r.Random);
            var dto=GameSnapshotDto.FromState(state,catalog.MechanicalHash);
            if(fault=="source")dto.effects[0].sourceActorId="999";
            if(fault=="allocator")dto.nextEffectSequence=dto.effects[0].instanceId;
            if(fault=="expiry")dto.pendingEvents=Array.Empty<ScheduledEventDto>();
            if(fault=="duplicate")dto.effects=new[]{dto.effects[0],dto.effects[0]};
            if(fault=="stacks")dto.effects[0].stacks=2;
            Assert.Throws<InvalidOperationException>(()=>dto.ToState(catalog,state.Versions));
        }
        [Test] public void P016EnemyLayerAndCooldownRoundtripUseRealHandlers()
        {
            Prepare("P016","P005");
            var hit=Find(r=>r.Combat.Effects.Count==2);
            var target=hit.Combat.Actors[1];
            Assert.That(stats.Resolve(target,hit.Combat).Evasion,Is.EqualTo(stats.Resolve(combat.Actors[1],combat).Evasion.Multiply(GameNumber.Parse("5","-1"))));
            Assert.That(stats.Resolve(target,hit.Combat).AttacksPerSecond,Is.LessThan(stats.Resolve(combat.Actors[1],combat).AttacksPerSecond));
            RoundtripAndContinue(hit);
        }
        [TestCase("P013.str",1UL)][TestCase("P020.debuff",2UL)][TestCase("P021.as",3UL)]
        public void OverlapExpiryAndStaleRevisionAffectOnlyTheirOwnInstance(string effectId,ulong owner)
        {
            Prepare("P013","P020","P021");
            var life=new EffectLifetimeController(catalog,2);
            var first=life.Apply(combat,new ContentId(effectId),1,owner);
            var scheduler=SimulationScheduler.Restore(new SimTime(500000),first.NextScheduleSequence,first.PendingEvents);
            Set(first,"Time",new SimTime(500000));
            var second=life.ApplyInPlace(first,scheduler,new ContentId(effectId),1,owner);
            var one=first.Effects[0];
            var original=first.PendingEvents.Single();
            var stale=new ScheduledEvent(original.Due,original.PhasePriority,original.Sequence,original.Kind,original.Owner,99,original.DefinitionId);
            life.HandleExpire(first,stale);
            Assert.That(first.Effects.Count,Is.EqualTo(2));
            life.HandleExpire(first,original);
            Assert.That(first.Effects.Count,Is.EqualTo(1));
            Assert.That(first.Effects[0].InstanceId,Is.EqualTo(second.InstanceId));
            Assert.That(second.ExpiresAt.Microseconds-one.ExpiresAt.Microseconds,Is.EqualTo(500000));
        }
        [Test] public void P013GuaranteedReactionConsumesNoProcDraw()
        {
            Prepare("P013");
            var rolls=new Rolls();
            var damage=new DamageResolution(N(10),N(1),N(1),N(10),false);
            var actions=new CatalogHitTakenActionPolicy(catalog,run).Resolve(combat.Actors[1],combat.Actors[0],damage,rolls);
            Assert.That(actions.Count,Is.EqualTo(1));
            Assert.That(rolls.Count,Is.Zero);
        }
        [Test] public void P021FatalIncomingHitKeepsEnemyEffectClockAndRoundtrips()
        {
            Prepare("P021");
            combat.Actors[0].Hp=GameNumber.Parse("1","-9");
            var hit=Find(r=>r.HeroWasDowned&&r.Combat.Effects.Count==1,3);
            Assert.That(hit.Combat.PendingEvents.Any(e=>e.Kind==ScheduledEventKind.EffectExpire),Is.True);
            Assert.That(hit.Combat.PausedEvents.Any(e=>e.Kind==ScheduledEventKind.EffectExpire),Is.False);
            RoundtripAndContinue(hit);
        }
        [Test] public void FrozenSnapshotRetainsCombatTimeEffectsAndEveryRngStream()
        {
            Prepare("P020");
            var hit=Find(r=>r.Combat.Effects.Count==1);
            var state=State(hit.Combat,hit.Random);
            state.Offline.Suspended=true;
            var codec=new UnityJsonSaveCodec();
            var bytes=codec.Encode(state,catalog);
            var restored=codec.Decode(bytes,catalog,state.Versions);
            Assert.That(restored.Combat.Time,Is.EqualTo(state.Combat.Time));
            Assert.That(restored.Combat.Effects[0].ExpiresAt,Is.EqualTo(state.Combat.Effects[0].ExpiresAt));
            Assert.That(restored.Random.Combat.State,Is.EqualTo(state.Random.Combat.State));
            Assert.That(restored.Random.Loot.State,Is.EqualTo(state.Random.Loot.State));
            Assert.That(restored.Random.Offers.State,Is.EqualTo(state.Random.Offers.State));
            Assert.That(restored.Random.Offline.State,Is.EqualTo(state.Random.Offline.State));
            Assert.That(codec.Encode(restored,catalog),Is.EqualTo(bytes));
        }
        [TestCase("maxhp")][TestCase("owner")][TestCase("cooldown")][TestCase("unknown")]
        public void Schema7RejectsInvalidReconstructionAndReferences(string fault)
        {
            Prepare("P020");
            var hit=Find(r=>r.Combat.Effects.Count==1);
            var state=State(hit.Combat,hit.Random);
            var dto=GameSnapshotDto.FromState(state,catalog.MechanicalHash);
            if(fault=="maxhp")dto.actors[1].maxHpCoefficient="999999";
            if(fault=="owner")dto.effects[0].ownerActorId="1";
            if(fault=="unknown")dto.effects[0].definitionId="missing.effect";
            if(fault=="cooldown")dto.powerCooldowns=new[]{new CooldownDto{effectId="P020.debuff",readyAt="1000000"}};
            Assert.Throws<InvalidOperationException>(()=>dto.ToState(catalog,state.Versions));
        }
        [Test] public void Schema7MismatchRejectsWithoutCompatibilityTransform()
        {
            Prepare("P014");
            var state=State(combat,SessionRandomState.Create(1));
            var codec=new UnityJsonSaveCodec();
            var bytes=codec.Encode(state,catalog);
            Assert.Throws<IncompatibleSaveException>(()=>codec.Decode(bytes,catalog,new VersionStamp(6,4,2,1,"content-expansion-v1")));
            asset.effects.Single(x=>x.id=="P014.str").magnitude=A("21");
            Compile();
            Assert.Throws<IncompatibleSaveException>(()=>codec.Decode(bytes,catalog,state.Versions));
        }
        [Test] public void P005CooldownIsSharedAcrossTargetsAndRestoresWithoutDraw()
        {
            Prepare("P005");
            var policy=new CatalogOnHitStunPolicy(catalog,run);
            var scheduler=new SimulationScheduler(combat.Time);
            var rolls=new Rolls(.01);
            policy.OnHeroHit(combat,scheduler,combat.Actors[1],stats.Resolve(combat.Actors[1],combat),rolls,0);
            var id=new ContentId("P005.stun");
            Assert.That(combat.PowerCooldowns[id],Is.EqualTo(new SimTime(1000000)));
            policy.OnHeroHit(combat,scheduler,combat.Actors[2],stats.Resolve(combat.Actors[2],combat),rolls,0);
            Assert.That(rolls.Count,Is.EqualTo(1));
            Assert.That(combat.Actors[2].StunnedUntil,Is.EqualTo(new SimTime(0)));
            Set(combat,"NextScheduleSequence",scheduler.NextSequence);
            combat.PendingEvents.AddRange(scheduler.CapturePending());
            var state=State(combat,SessionRandomState.Create(7));
            var codec=new UnityJsonSaveCodec();
            var restored=codec.Decode(codec.Encode(state,catalog),catalog,state.Versions);
            Assert.That(restored.Combat.PowerCooldowns[id],Is.EqualTo(combat.PowerCooldowns[id]));
            var ready=SimulationScheduler.Restore(new SimTime(1000000),restored.Combat.NextScheduleSequence,Array.Empty<ScheduledEvent>());
            var next=new Rolls(.01);
            policy.OnHeroHit(restored.Combat,ready,restored.Combat.Actors[2],stats.Resolve(combat.Actors[2],combat),next,0);
            Assert.That(next.Count,Is.EqualTo(1));
            Assert.That(restored.Combat.PowerCooldowns[id],Is.EqualTo(new SimTime(2000000)));
        }
        [Test] public void P012ExpMultiplierUsesExistingRewardPolicy()
        {
            Prepare("P012");
            var state=State(combat,SessionRandomState.Create(1));
            var encounter=catalog.Encounters[combat.EncounterId];
            var plan=new CatalogEncounterRewardPolicy(catalog,new ProceduralGearGenerator(catalog,balance)).Resolve(encounter,state,new Pcg32(12,13));
            Assert.That(plan.ExpGranted,Is.EqualTo(encounter.ExpBudget.Multiply(N(10))));
        }
        [Test] public void NewContextDoesNotChangeLegacyCatalogHash()
        {
            var source=AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
            var copy=UnityEngine.Object.Instantiate(source);
            try
            {
                var ops=new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation)));
                CE12PublicationTests.SliceFirstLocation(copy);
                var original=copy.Compile(ops,balance).MechanicalHash;
                foreach(var effect in copy.effects){effect.recipient=EffectRecipient.Legacy;
                    effect.basis=EffectBasis.Authored;
                }
                Assert.That(copy.Compile(ops,balance).MechanicalHash,Is.EqualTo(original));
            }
            finally{UnityEngine.Object.DestroyImmediate(copy);
            }
        }
        [Test] public void Schema7BossCycleAndEnemyDebuffRestoreTogether()
        {
            Prepare("P020");
            var boss=catalog.Enemies.Values.First(e=>!string.IsNullOrEmpty(e.BehaviorId.Value));
            combat.Actors[1].DefinitionId=boss.Id;
            combat.Actors.RemoveAt(2);
            combat.Actors[1].MaxHp=stats.Resolve(combat.Actors[1],combat).MaxHp;
            combat.Actors[1].Hp=combat.Actors[1].MaxHp;
            var hit=Find(r=>r.Combat.Effects.Count==1);
            var controller=new BossCycleController(catalog.BossCycles[boss.BehaviorId],2,3);
            var initialized=controller.Initialize(hit.Combat);
            var state=State(initialized,hit.Random);
            var codec=new UnityJsonSaveCodec();
            var bytes=codec.Encode(state,catalog);
            var loaded=codec.Decode(bytes,catalog,state.Versions);
            Assert.That(codec.Encode(loaded,catalog),Is.EqualTo(bytes));
            Assert.That(loaded.Combat.PendingEvents.Count(e=>e.Kind==ScheduledEventKind.BossTransition),Is.EqualTo(1));
            Assert.That(loaded.Combat.Effects.Count,Is.EqualTo(1));
        }
        [TestCase(ScheduledEventKind.PeriodicTick)][TestCase(ScheduledEventKind.Revive)]
        public void Schema7RejectsEventsWithoutEligibleHandlerOrLifecycle(ScheduledEventKind kind)
        {
            Prepare("P020");
            var state=State(combat,SessionRandomState.Create(1));
            var dto=GameSnapshotDto.FromState(state,catalog.MechanicalHash);
            dto.nextScheduleSequence="2";
            dto.pendingEvents=new[]{new ScheduledEventDto{due="1",sequence="1",priority=1,kind=(int)kind,ownerId="2",ownerRevision="1",definitionId=combat.Actors[1].DefinitionId.Value}};
            Assert.Throws<InvalidOperationException>(()=>dto.ToState(catalog,state.Versions));
        }
        [Test] public void CaptureRejectsInFlightCausalTransaction()
        {Prepare("P025","P023");
            var state=State(combat,SessionRandomState.Create(1));
            Set(state.Combat,"IsResolving",true);
            Assert.Throws<InvalidOperationException>(()=>GameSnapshotDto.FromState(state,catalog.MechanicalHash));
        }
    }
}
