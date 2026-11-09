using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Infrastructure;
using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class ActiveStateDisplayTests
    {
        ContentCatalog content;BalanceCatalog balance;GameState state;HeroScreenCatalog ui;PowerPresentationCatalog powers;
        static ContentId Id(string s)=>new ContentId(s);
        static GameNumber N(long n)=>GameNumber.FromInt64(n);
        static void Set(object o,string p,object v)=>o.GetType().GetProperty(p).SetValue(o,v);
        [SetUp] public void Setup()
        {
            balance=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
            var asset=AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
            content=asset.Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),balance);
            ui=AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>("Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset");
            powers=AssetDatabase.FindAssets("t:PowerPresentationCatalog").Select(g=>AssetDatabase.LoadAssetAtPath<PowerPresentationCatalog>(AssetDatabase.GUIDToAssetPath(g))).First();
            var run=new RunState("status-test",content.StartingStageId);var account=new AccountState("status-test");
            state=new GameState(account,run,new CombatState(),new VersionStamp(GameSnapshotDto.CurrentSchemaVersion,1,1,Pcg32.AlgorithmVersion,asset.contentVersion),SessionRandomState.Create(42),new OfflineAccountingState());
            var combat=new CatalogEncounterFactory(content,balance,0,1).Prepare(state).Combat;
            state=new GameState(account,run,combat,state.Versions,state.Random,state.Offline);
        }
        ActorState Hero=>state.Combat.Actors.Single(a=>a.IsHero);
        ActorState Enemy=>state.Combat.Actors.First(a=>!a.IsHero);
        HeroScreenData Read()=>new GameSession(state,content).ReadHeroScreen(balance,1);
        EffectData[] HeroEffects()=>Read().Actors.Single(a=>a.Hero).Effects.ToArray();
        EffectData Get(string id)=>Read().Actors.SelectMany(a=>a.Effects).Single(e=>e.Id==id);
        void Timed(string id,int count=1,ulong? owner=null,ulong? source=null)
        {for(int i=0;i<count;i++)state.Combat.Effects.Add(new EffectInstanceState{InstanceId=(ulong)state.Combat.Effects.Count+1,
            DefinitionId=Id(id),SourceActorId=source??Hero.InstanceId,OwnerActorId=owner??Hero.InstanceId,Stacks=1,CreatedAt=new SimTime(i*100000),ExpiresAt=new SimTime(1000000+i*100000)});}
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)]
        public void MomentumShowsActualChargesWithoutInventingATimer(int charges)
        {
            state.Run.OwnedPowers.Add(Id("A02"));Set(state.Combat,"Momentum",charges);
            var data=Read();var effects=data.Actors.Single(a=>a.Hero).Effects;
            Assert.That(effects.Count(e=>e.Id=="state.momentum"),Is.EqualTo(charges==0?0:1));
            if(charges>0){var e=effects.Single(e=>e.Id=="state.momentum");Assert.That(e.Stacks,Is.EqualTo(charges));Assert.That(e.RemainingSeconds,Is.Null);Assert.That(e.Amount.ToBoundedDouble(),Is.EqualTo(1+charges*.15).Within(1e-10));}
            Set(state.Combat,"Momentum",0);var baseline=Read();Assert.That(data.PrimaryParameters[2].Value,Is.EqualTo(baseline.PrimaryParameters[2].Value));
            Assert.That(data.Derived.AttacksPerSecond,Is.EqualTo(baseline.Derived.AttacksPerSecond*(1+charges*.15)).Within(1e-8));
        }
        [Test] public void AimIsBoundToALivingCurrentTarget()
        {
            state.Run.OwnedPowers.Add(Id("A03"));Set(state.Combat,"AimCharges",3);Set(state.Combat,"AimTarget",Enemy.InstanceId);
            var e=Get("state.aim");Assert.That(e.Amount,Is.EqualTo(GameNumber.Create(25,-1)));Assert.That(e.TargetId,Is.EqualTo(Enemy.InstanceId));
            Set(state.Combat,"AimTarget",999UL);Assert.That(HeroEffects().Any(x=>x.Id=="state.aim"),Is.False);
            Set(state.Combat,"AimTarget",Enemy.InstanceId);Enemy.Life=ActorLifeState.Dead;Assert.That(HeroEffects().Any(x=>x.Id=="state.aim"),Is.False);
        }
        [Test] public void IndependentFuryAndPainKeepDifferentStackingRulesAndDeadlines()
        {
            state.Run.OwnedPowers.UnionWith(new[]{Id("N67"),Id("P013")});Timed("N67.fury",10);Timed("P013.str",3);
            var fury=Get("N67.fury");var pain=Get("P013.str");
            Assert.That(fury.Stacks,Is.EqualTo(10));Assert.That(fury.Amount.ToBoundedDouble(),Is.EqualTo(2).Within(1e-10));
            Assert.That(fury.Deadlines.Select(x=>x.Seconds).Distinct().Count(),Is.EqualTo(10));
            Assert.That(pain.Amount.ToBoundedDouble(),Is.EqualTo(1.331).Within(1e-10));
            Set(state.Combat,"Time",new SimTime(1050000));Assert.That(Get("N67.fury").Stacks,Is.EqualTo(9));
            Assert.That(Get("N67.fury").Seconds,Is.EqualTo(.05).Within(1e-9));
        }
        public static IEnumerable<string> TimedIds=>new[]{"P005.stun","P013.str","P016.as","P016.ev","P020.debuff","P021.as","N02.breach","enemy.cast.slow","enemy.cast.focus","N57.acid","N49.tempo","N51.blind","N61.tempo","N63.hero","N63.enemy","enemy.cast.weaken","N67.fury"};
        [TestCaseSource(nameof(TimedIds))] public void EveryAuthoredTimedStateHasActualOwnerExpiryIconAndRemoval(string id)
        {
            Timed(id,owner:Enemy.InstanceId);var data=Read();var e=data.Actors.Single(a=>!a.Hero).Effects.Single(x=>x.Id==(id=="P005.stun"?"state.stun":id));
            Assert.That(e.OwnerId,Is.EqualTo(Enemy.InstanceId));Assert.That(e.Seconds,Is.EqualTo(1));Assert.That(ActiveStatePresentation.Icon(e.IconId,ui,powers),Is.Not.Null,id);
            Assert.That(ActiveStatePresentation.Name(e,ui),Does.Not.Contain(id));
            Set(state.Combat,"Time",new SimTime(1000001));Assert.That(Read().Actors.SelectMany(a=>a.Effects).Any(x=>x.Id==e.Id),Is.False);
        }
        [Test] public void SeparateBarriersDebtAndDeferralExposeTheirRealAmounts()
        {
            var blood = Hero.MaxHp.Multiply(GameNumber.Create(5, -1));
            var heal = Hero.MaxHp.Multiply(GameNumber.Create(1, -1));
            Set(state.Combat,"BloodBarrier",blood);Set(state.Combat,"HealBarrier",heal);Set(state.Combat,"GuardBarrier",Hero.MaxHp);
            state.Combat.DebtTicks.Add(1000000,N(12));state.Combat.DebtTicks.Add(2000000,N(8));Set(state.Combat,"DeferralUntil",new SimTime(5000000));Set(state.Combat,"DeferredFatal",true);
            Assert.That(Get("state.barrier.blood").Amount,Is.EqualTo(blood));Assert.That(Get("state.barrier.heal").Amount,Is.EqualTo(heal));
            Assert.That(Get("state.barrier.guard").Amount,Is.EqualTo(Hero.MaxHp.Subtract(blood).Subtract(heal)));
            Assert.That(Read().Actors.Single(actor=>actor.Hero).Barrier,Is.EqualTo(Hero.MaxHp));
            Assert.That(Get("state.barrier.blood").RemainingSeconds,Is.Null);
            Assert.That(Get("state.debt").Amount,Is.EqualTo(N(20)));Assert.That(Get("state.debt").Deadlines.Count,Is.EqualTo(2));Assert.That(Get("state.fatal").Seconds,Is.EqualTo(5));
            Set(state.Combat,"BloodBarrier",N(20));Assert.That(Get("state.barrier.blood").Amount,Is.EqualTo(N(20)));
        }
        [Test] public void FeastUsesRunBaselineAndFiveIndependentDeadlines()
        {
            state.Run.OwnedPowers.Add(Id("N64"));state.Combat.FeastExpiries.AddRange(new long[]{1000000,2000000,3000000,4000000,5000000});
            var e=Get("state.feast");Assert.That(e.Stacks,Is.EqualTo(5));Assert.That(e.Deadlines.Count,Is.EqualTo(5));
            Assert.That(e.Amount,Is.EqualTo(PrimaryStatProgression.Resolve(state.Run,balance,state.Account).Vitality.Multiply(GameNumber.Create(75,-2))));
        }
        [Test] public void RuntimeControlAndConditionalStatesHaveNoDuplicatesOrFalseTimers()
        {
            Enemy.StunnedUntil=new SimTime(2000000);Hero.StunnedUntil=new SimTime(1000000);Timed("P005.stun",owner:Enemy.InstanceId);
            Set(Enemy,"SilencedUntil",new SimTime(3000000));Set(Enemy,"ScarCap",N(400));Set(Enemy,"SealedPassive",Id("enemy.passive.guard"));
            Set(state.Combat,"Stance",1);Hero.PowerCounters["N03.until"]=3000000;Hero.PowerAmounts["N03.barrier"]=N(25);state.Run.OwnedPowers.Add(Id("N03"));
            var all=Read().Actors.SelectMany(a=>a.Effects).ToArray();Assert.That(all.Count(e=>e.Id=="state.stun"),Is.EqualTo(2));
            foreach(var id in new[]{"state.silence","state.scar","state.seal","state.cover","state.stance.block"})Assert.That(all.Any(e=>e.Id==id),Is.True,id);
            Assert.That(Get("state.scar").RemainingSeconds,Is.Null);Assert.That(all.Any(e=>e.Id=="state.stance.evasion"),Is.False);
        }
        [Test] public void EnemyClocksFreezeAtDowningAndProjectionCannotMutateSimulation()
        {
            Set(state.Combat,"Time",new SimTime(3000000));Set(state.Combat,"DownedStartedAt",new SimTime(500000));Hero.Life=ActorLifeState.Downed;
            Timed("P016.as",owner:Enemy.InstanceId);Enemy.StunnedUntil=new SimTime(2000000);
            var session=new GameSession(state,content);var codec=new UnityJsonSaveCodec();var before=codec.Encode(session.CaptureAtSafePoint(),content);
            for(int i=0;i<3;i++)Assert.That(session.ReadHeroScreen(balance,1).Actors.Single(a=>!a.Hero).Effects.Single(e=>e.Id=="P016.as").Seconds,Is.EqualTo(.5));
            CollectionAssert.AreEqual(before,codec.Encode(session.CaptureAtSafePoint(),content));
        }
        [Test] public void AllRuntimeAliasesResolveAndNineLocalesHaveStateLabels()
        {
            foreach(var id in ActiveStatePresentation.Icons.Keys)Assert.That(ActiveStatePresentation.Icon(id,ui,powers),Is.Not.Null,id);
            foreach(var lang in GameLocalization.SupportedLanguages){var table=GameLocalization.ReadTable(lang);foreach(var key in new[]{"state.kind.Charges","state.end.absorbed","state.fortify","state.exposed"})Assert.That(table.ContainsKey(key),Is.True,lang+":"+key);}
            foreach (var id in new[]{"N85","N86","N87"}) Assert.That(content.Powers.ContainsKey(Id(id)),Is.True,id);
        }
        [TestCase("HunterCharges","state.hunter")]
        [TestCase("MirrorHits","state.mirror")][TestCase("HeavyPhase","state.weapon.heavy")]
        [TestCase("Molts","state.molts")]
        [TestCase("SwingAttempts","state.swing")][TestCase("PrecisionAttempts","state.precision")]
        [TestCase("BuffCuts","state.cut")]
        public void RuntimeFieldsAppearOnlyWhenActuallyActive(string field,string id)
        {
            foreach(string power in new[]{"N03","N07","N15","A01","N60","N55"})state.Run.OwnedPowers.Add(Id(power));
            var property=state.Combat.GetType().GetProperty(field);object value=property.PropertyType==typeof(bool)?(object)true:
                property.PropertyType==typeof(GameNumber)?(object)N(25):(object)2;
            Set(state.Combat,field,value);
            if(field=="HunterCharges")Set(state.Combat,"AimTarget",Enemy.InstanceId);
            var e=Get(id);Assert.That(e.Stacks,Is.GreaterThan(0));Assert.That(ActiveStatePresentation.Icon(e.IconId,ui,powers),Is.Not.Null);
            Set(state.Combat,field,Activator.CreateInstance(property.PropertyType));
            if(field=="RepayRemaining")state.Combat.PendingEvents.Clear();
            Assert.That(HeroEffects().Any(x=>x.Id==id),Is.False);
        }
        [Test] public void HarvestUsesItsTimedOwnerState()
        {
            Hero.PowerCounters["harvest.until"]=5000000;
            Hero.PowerAmounts["harvest"]=N(25);
            Assert.That(Get("state.harvest").Amount,Is.EqualTo(N(25)));
            Set(state.Combat,"Time",new SimTime(5000000));
            Assert.That(HeroEffects().Any(effect=>effect.Id=="state.harvest"),Is.False);
        }
        [Test] public void HunterDoesNotRelabelOldChargesAfterTheTargetDies()
        {
            Set(state.Combat,"HunterCharges",3);Set(state.Combat,"AimTarget",Enemy.InstanceId);
            Assert.That(Get("state.hunter").TargetId,Is.EqualTo(Enemy.InstanceId));
            Enemy.Life=ActorLifeState.Dead;Assert.That(HeroEffects().Any(e=>e.Id=="state.hunter"),Is.False);
        }
        [Test] public void PerEnemyPreparationKeepsAllRecipientsAndNeverCreatesEnemyOwnedHeroCharges()
        {
            state.Run.OwnedPowers.Add(Id("N57"));Set(Enemy,"AcidHits",1);
            var second=Enemy.Copy();second.InstanceId=99;second.DistanceFromHero=9;Set(second,"AcidHits",2);state.Combat.Actors.Add(second);
            var data=Read();var progress=data.Actors.Single(a=>a.Hero).Effects.Where(e=>e.IconId=="state.acid.progress").ToArray();
            Assert.That(progress.Length,Is.EqualTo(2));Assert.That(progress.Select(e=>e.TargetId),Is.EquivalentTo(new[]{Enemy.InstanceId,99UL}));
            Assert.That(progress.Select(e=>e.Stacks),Is.EquivalentTo(new[]{1,2}));Assert.That(progress.Select(e=>e.Id).Distinct().Count(),Is.EqualTo(2));
            Assert.That(data.Actors.Where(a=>!a.Hero).SelectMany(a=>a.Effects).Any(e=>e.IconId=="state.acid.progress"),Is.False);
        }
        [Test] public void NumbersDoNotRoundMomentumAndPainIntoDifferentBonuses()
        {
            var previous=GameLocalization.Language;try{
                foreach(string lang in new[]{"ru","en"}){GameLocalization.SetLanguage(lang);Set(state.Combat,"Momentum",3);
                    Assert.That(ActiveStatePresentation.Summary(Get("state.momentum")),Does.Contain("+45%"));
                    Timed("P013.str",3);Assert.That(ActiveStatePresentation.Summary(Get("P013.str")),Does.Contain(lang=="ru"?"1,331":"1.331"));state.Combat.Effects.Clear();}
            }finally{GameLocalization.SetLanguage(previous);}
        }
        [Test] public void ChargePriorityKeepsActualMomentumWithinTheSingleHudRow()
        {
            Set(state.Combat,"Momentum",3);Set(state.Combat,"BloodBarrier",N(10));Set(state.Combat,"HealBarrier",N(20));Set(state.Combat,"GuardBarrier",N(30));Timed("N67.fury",10);
            state.Combat.FeastExpiries.Add(30000000);state.Combat.DebtTicks.Add(1000000,N(4));
            var effects=HeroEffects();Assert.That(effects.Length,Is.GreaterThan(4));Assert.That(effects.Take(4).Any(e=>e.Id=="state.momentum"),Is.True);
        }
        [Test] public void EveryDefinitionHasASemanticIconAndGeneratedSpritesHaveTransparentCorners()
        {
            foreach(var d in content.Effects.Values)Assert.That(ActiveStatePresentation.FeatureIcon(d,ui,powers),Is.Not.Null,d.Id.Value);
            foreach(var guid in AssetDatabase.FindAssets("t:Texture2D",new[]{"Assets/Project/Art/UI/StatusIcons"})){
                string path=AssetDatabase.GUIDToAssetPath(guid);var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.textureType,Is.EqualTo(TextureImporterType.Sprite));Assert.That(importer.maxTextureSize,Is.EqualTo(256));Assert.That(importer.mipmapEnabled,Is.False);
                var texture=new Texture2D(2,2);try{ImageConversion.LoadImage(texture,System.IO.File.ReadAllBytes(path));Assert.That(texture.GetPixel(0,0).a,Is.Zero);Assert.That(texture.GetPixel(texture.width-1,texture.height-1).a,Is.Zero);}finally{UnityEngine.Object.DestroyImmediate(texture);}
            }
        }
        [Test] public void HudPoolGrowsPastThreeWithoutReplacingExistingBindings()
        {
            var go=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/ActorHud.prefab"));
            try{var hud=go.GetComponent<ActorHudView>();var first=hud.effectIcons[0];hud.EnsureEffectSlots(4);hud.EnsureEffectSlots(4);
                Assert.That(hud.effectIcons.Length,Is.EqualTo(4));Assert.That(hud.effectCounts.All(t=>t!=null),Is.True);Assert.That(hud.effectIcons[0],Is.SameAs(first));Assert.That(hud.effectIcons.Distinct().Count(),Is.EqualTo(4));
                Assert.That(hud.effectIcons.Select(x=>((RectTransform)x.transform.parent).anchoredPosition.y).Distinct().Count(),Is.EqualTo(1));}
            finally{UnityEngine.Object.DestroyImmediate(go);}
        }
    }
}
