using System;
using System.Linq;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Presentation;
using NUnit.Framework;
using UnityEditor;

namespace IBM.Tests.EditMode
{
    // Loads the shipped asset unchanged. No clone, staged additions, or effect corrections.
    internal sealed class CE12Fixture
    {
        public readonly GameContentAsset Asset=AssetDatabase.LoadAssetAtPath<GameContentAsset>(CE12PublicationTests.AssetPath);
        public readonly ProductionCatalogBinding Binding;
        public ContentCatalog Catalog=>Binding.Content;
        public BalanceCatalog Balance=>Binding.Balance;
        public VersionStamp Versions=>Binding.Versions;
        public CE12Fixture()=>Binding=new ProductionCatalogBinding(Asset,AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>(CE12PublicationTests.BalancePath),ResetTuning.Compile(UnityEngine.Resources.Load<BalanceTuningAsset>("ResetBalanceTuning").Compile()));
        public static ContentId Id(string s)=>new ContentId(s);
        public static GameNumber N(long n)=>GameNumber.FromInt64(n);
        public static void Set(object o,string p,object v)=>o.GetType().GetProperty(p).SetValue(o,v);
        public GameState State(int location=1,params string[] powers)
        {
            var account=new AccountState("ce12-profile");account.UnlockedPowers.UnionWith(new[]{Id("P001"),Id("P002"),Id("P003")});
            Set(account,"ResetTuning",Binding.ResetTuning);Set(account,"ResetTuningHash",Binding.ResetTuning.Hash);
            var run=new RunState("ce12-run",Id("location-0"+location+".stage-01"));account.DiscoveredStages.Add(run.SelectedStageId);
            foreach(var l in Catalog.Locations.Values.Where(l=>l.Id.CompareTo(Id("location-0"+location))<0))
                foreach(var id in l.StageIds){var stage=Catalog.Stages[id];run.CompletedStages.Add(id);run.CompletedStageOrder.Add(id);if(stage.IsBossStage)account.DefeatedBosses.Add(id);else{run.StageRequiredClears[id]=10;run.StageEncounterRequirements[id]=10;}}
            foreach(var p in powers){run.OwnedPowers.Add(Id(p));account.UnlockedPowers.Add(Id(p));}
            return new GameState(account,run,new CombatState(),Versions,SessionRandomState.Create(1212),new OfflineAccountingState());
        }
        public GameState BossReady(int location,bool auto=true)
        {
            var s=State(location);var loc=Catalog.Locations[Id("location-0"+location)];
            foreach(var id in loc.StageIds){var stage=Catalog.Stages[id];if(stage.IsBossStage)continue;s.Run.CompletedStages.Add(id);s.Run.CompletedStageOrder.Add(id);s.Run.StageRequiredClears[id]=10;s.Run.StageEncounterRequirements[id]=10;}
            Set(s.Run,"SelectedStageId",loc.StageIds.Last());Set(s.Run,"AutoPush",auto);s.Account.DiscoveredStages.Add(s.Run.SelectedStageId);return s;
        }
        public void Strong(GameState s){CE06Fixture.Primary(s,PrimaryStatKind.Strength,1000000000000000000L);CE06Fixture.Primary(s,PrimaryStatKind.Vitality,1000000000000000L);CE06Fixture.Primary(s,PrimaryStatKind.Dexterity,1000000000000L);}
        public GameState Prepare(GameState s){Set(s,"Combat",new CatalogEncounterFactory(Catalog,Balance,0,3).Prepare(s).Combat);return s;}
        public GameState Cleared(GameState s){foreach(var a in s.Combat.Actors.Where(a=>!a.IsHero)){a.Hp=GameNumber.Zero;a.RegenAnchorHp=GameNumber.Zero;a.Life=ActorLifeState.Dead;}Set(s.Combat,"Active",false);return s;}
        public byte[] Encode(GameState s)=>Binding.Codec.Encode(s,Catalog);
        public GameState Reload(GameState s){var b=Encode(s);var loaded=Binding.Codec.Decode(b,Catalog,Versions);Assert.That(Encode(loaded),Is.EqualTo(b));Assert.That(loaded.RequiresVerifiedMigration,Is.False);return loaded;}
        public CatalogEncounterRewardPolicy Rewards=>new CatalogEncounterRewardPolicy(Catalog,new ProceduralGearGenerator(Catalog,Balance));
        public CatalogHeroStatSnapshotProvider Hero=>new CatalogHeroStatSnapshotProvider(Catalog,Balance);
        public CombatBuildTransition Transition=>new CombatBuildTransition(Hero,new RelativeCombatClockAdjustment(Balance,0,1));
        public CatalogCombatStatsProvider Stats(GameState s)=>new CatalogCombatStatsProvider(s.Run,Catalog,Balance,new CatalogEnemyStatsProvider(Catalog,Balance),s.Account);
        public CatalogGameplayLoop Loop(GameSession s)=>new CatalogGameplayLoop(s,Catalog,Balance,new NearestCombatTargetPolicy(),new WeightedPowerOfferPolicy(Catalog,Balance),Rewards,HeroDownedAttackClockPolicy.PauseRemaining,0,1,3,2,1000);
        public bool Accessible(GameSession s,string id)=>s.ReadWorldScreen().Locations.SelectMany(l=>l.Stages).Single(x=>x.Id==id).Accessible;
        public ConfirmResetCommand Reset(GameSession s,string op="reset")
        {var p=s.ReadResetPreparation(Balance);return new ConfirmResetCommand(op,s.ReadView().Revision,p.RunId,p.ContextId,Array.Empty<ContentId>(),"ce12-next-run",1213,new DateTime(2026,11,2,0,0,0,DateTimeKind.Utc));}
    }
}
