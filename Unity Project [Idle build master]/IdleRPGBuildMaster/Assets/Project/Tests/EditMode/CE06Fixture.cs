using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    internal sealed class CE06Fixture : IDisposable
    {
        private readonly CE05Fixture _base;
        public readonly Fragment[] Fragments;
        public GameContentAsset Asset => _base.Asset;
        public readonly BalanceCatalog Balance;
        public readonly ContentCatalog Catalog;
        public readonly StatAchievementUnlockPolicy Achievements;
        public readonly IReadOnlyList<KeyValuePair<ContentId,BalanceValue>> Parameters;
        public readonly string SyntheticPower;
        public VersionStamp Versions => _base.Versions;
        public static ContentId Id(string id)=>new ContentId(id);
        public static void Set(object target,string field,object value)=>CE05Fixture.Set(target,field,value);
        public static GameNumber N(long n)=>GameNumber.FromInt64(n);
        public static readonly string[] PowerIds={"P014","P015","P016","P017","P018","P019"};
        public CE06Fixture(CombatStat? temporaryMetric=null,bool receivingMultiplier=false)
        {
            _base=new CE05Fixture();
            // Powers.md P009 is Accuracy x5; source YAML currently points at Block ordinal 7.
            // This correction is isolated to the compiled fixture; CE12 owns the production fix.
            Asset.effects.Single(e=>e.id=="P009.accuracy").statTarget=CombatStat.Accuracy;
            Fragments=PowerIds.Select(id=>CE05Fixture.Read<Fragment>("Docs/ContentExpansion/Staging/CE06/"+id+".json")).ToArray();
            var tuning=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset");
            var parameters=CE05Fixture.BaselineParameters(tuning).Select(p=>new KeyValuePair<ContentId,BalanceValue>(Id(p.id),
                new BalanceValue(p.kind,GameNumber.Parse(p.coefficient,p.exponent)))).ToList();
            var staged=_base.Fragments.SelectMany(p=>p.balanceParameters).Concat(Fragments.SelectMany(p=>p.balanceParameters));
            foreach(var p in staged)parameters.Add(new KeyValuePair<ContentId,BalanceValue>(Id(p.id),
                new BalanceValue(CE05Fixture.EnumValue<BalanceValueKind>(p.kind),GameNumber.Parse(p.coefficient,p.exponent))));
            Asset.effects=Asset.effects.Concat(Fragments.SelectMany(p=>p.effects).Select(CE05Fixture.ToEffect)).ToArray();
            Asset.powers=Asset.powers.Concat(Fragments.Select(p=>p.power)).ToArray();
            if(temporaryMetric.HasValue || receivingMultiplier)
            {
                // Isolated resolver/threshold probe only. Never supplied in the six production fragments.
                SyntheticPower="fixture.ce06."+(receivingMultiplier?"min-multiplier":temporaryMetric.Value.ToString());
                var effectId=SyntheticPower+".effect";
                Asset.effects=Asset.effects.Concat(new[]{new EffectRecord {id=effectId,
                    trigger=receivingMultiplier?EffectTrigger.Passive:EffectTrigger.OnHitTaken,operation=EffectOperation.ModifyStat,
                    magnitude=new AuthoredNumber{coefficient=receivingMultiplier?"5":"11",exponent="-1"},
                    probability=1,statTarget=receivingMultiplier?CombatStat.MinDamage:temporaryMetric.Value,
                    statKind=StatModifierKind.Multiplier,recipient=EffectRecipient.Hero,basis=EffectBasis.Authored,
                    durationSeconds=receivingMultiplier?0:1}}).ToArray();
                Asset.powers=Asset.powers.Concat(new[]{new PowerRecord{id=SyntheticPower,effectIds=new[]{effectId}}}).ToArray();
                parameters.Add(new KeyValuePair<ContentId,BalanceValue>(Id("power.offer.weight."+SyntheticPower),new BalanceValue(BalanceValueKind.Number,GameNumber.Zero)));
            }
            Parameters=parameters.AsReadOnly();Balance=new BalanceCatalog(tuning.Revision,parameters);
            Catalog=Compile(Balance);Achievements=new StatAchievementUnlockPolicy(Catalog,Balance);
        }
        public ContentCatalog Compile(BalanceCatalog balance)=>Asset.Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),balance);
        public void Dispose()=>_base.Dispose();
        public GameState State(params string[] owned)=>_base.State(10,owned);
        public CatalogHeroStatSnapshotProvider Hero=>new CatalogHeroStatSnapshotProvider(Catalog,Balance);
        public CatalogCombatStatsProvider Stats(GameState state)=>new CatalogCombatStatsProvider(state.Run,Catalog,Balance,new CatalogEnemyStatsProvider(Catalog,Balance),state.Account);
        public static void Primary(GameState state,PrimaryStatKind kind,long total)=>state.Run.PurchasedStats[PrimaryStatProgression.Id(kind)]=total-1;
        public void Boundary(GameState state,string power,int delta=0)
        {
            switch(power)
            {
                case "P014":Primary(state,PrimaryStatKind.Strength,1000+delta);break;
                case "P015":Primary(state,PrimaryStatKind.Agility,10000+delta);break;
                case "P016":Primary(state,PrimaryStatKind.Agility,1000+delta);break;
                case "P017":Primary(state,PrimaryStatKind.Dexterity,900+delta);break;
                case "P018":Primary(state,PrimaryStatKind.Strength,5);Primary(state,PrimaryStatKind.Vitality,1999+delta);break;
                case "P019":Primary(state,PrimaryStatKind.Strength,5);Primary(state,PrimaryStatKind.Vitality,19999+delta);break;
                default:throw new ArgumentException(power);
            }
        }
        public GameNumber Metric(GameState state,CombatStat stat)
        {
            if(stat==CombatStat.Strength)return Hero.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Strength,state.Account);
            if(stat==CombatStat.Agility)return Hero.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Agility,state.Account);
            return stat==CombatStat.Accuracy?Hero.Resolve(state).Accuracy:Hero.Resolve(state).Block;
        }
        public GameState BattleFrom(GameState state)
        {
            Set(state.Run,"SelectedStageId",Id("location-02.stage-03"));
            var prepared=new CatalogEncounterFactory(Catalog,Balance,0,3).Prepare(state);
            var copy=Copy(state);Set(copy,"Combat",prepared.Combat);return copy;
        }
        public GameState Battle(params string[] owned)
        {
            var state=State(owned);Primary(state,PrimaryStatKind.Vitality,10000);return BattleFrom(state);
        }
        public void Schedule(CombatState combat,SimTime at,params ulong[] actors)=>_base.Schedule(combat,at,actors);
        public CombatTimelineResult Advance(GameState state,SimTime to,int budget=50)=>CombatTimeline.Advance(
            state.Combat,state.Random,to,budget,Stats(state),new NearestCombatTargetPolicy(),Balance,0,1,
            HeroDownedAttackClockPolicy.PauseRemaining,effects:new EffectLifetimeController(Catalog,2),
            attackModifiers:new CatalogAttackModifierPolicy(Catalog,state.Run),hitTakenActions:new CatalogHitTakenActionPolicy(Catalog,state.Run));
        private static GameState Copy(GameState source)=>(GameState)typeof(GameState).GetMethod("Copy",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(source,null);
        public GameState WithCombat(GameState source,CombatTimelineResult result)
        {var copy=Copy(source);Set(copy,"Combat",result.Combat);Set(copy,"Random",result.Random);return copy;}
        public GameState Randomize(GameState state,SessionRandomState rng)
        {var copy=Copy(state);Set(copy,"Random",rng);return copy;}
        public SessionRandomState Seed(GameState state,ulong actorId,Func<Pcg32,bool> afterDamage=null)
        {
            var attacker=state.Combat.Actors.Single(a=>a.InstanceId==actorId);
            var target=state.Combat.Actors.Single(a=>a.InstanceId==(attacker.IsHero?2UL:1UL));
            var stats=Stats(state);double chance=CombatMath.HitChance(stats.Resolve(attacker,state.Combat),stats.Resolve(target,state.Combat),Balance);
            for(ulong seed=1;seed<=8192;seed++)
            {
                var rng=SessionRandomState.Create(seed);var p=Pcg32.Restore(rng.Combat.State,rng.Combat.Increment);
                if(p.NextUnitDouble()>=chance)continue;p.NextUInt32();
                if(afterDamage==null || afterDamage(p))return rng;
            }
            throw new InvalidOperationException("No bounded fixture seed");
        }
        [Serializable] public sealed class Fragment {public string sourceContract,section,contentId;public CE05Fixture.Effect[] effects;public PowerRecord power;public PowerExpModifierRecord[] powerExpModifiers;public CE05Fixture.Parameter[] balanceParameters;public Achievement achievement;public CE05Fixture.Localization localization;}
        [Serializable] public sealed class Achievement {public string id,stat,measurement,sourceContract,section;public AuthoredNumber threshold;public bool permanent,grantsOwnership,mutatesExistingOffer;public Labels labels;}
        [Serializable] public sealed class Labels {public string ru,en;}
    }
}
