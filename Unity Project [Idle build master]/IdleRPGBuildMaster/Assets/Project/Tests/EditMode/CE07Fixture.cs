using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;

namespace IBM.Tests.EditMode
{
    internal sealed class CE07Fixture : IDisposable
    {
        private readonly CE06Fixture _base;
        public readonly CE06Fixture.Fragment[] Fragments;
        public readonly BalanceCatalog Balance;
        public readonly ContentCatalog Catalog;
        public readonly StatAchievementUnlockPolicy Achievements;
        public GameContentAsset Asset=>_base.Asset;
        public VersionStamp Versions=>_base.Versions;
        public static ContentId Id(string id)=>new ContentId(id);
        public static GameNumber N(long n)=>GameNumber.FromInt64(n);
        public static readonly string[] PowerIds={"P020","P021","P022","P023","P024","P025"};
        public readonly string Probe;
        public CE07Fixture(CombatStat? temporary=null)
        {
            _base=new CE06Fixture();
            Fragments=PowerIds.Select(id=>CE05Fixture.Read<CE06Fixture.Fragment>("Docs/ContentExpansion/Staging/CE07/"+id+".json")).ToArray();
            var parameters=_base.Parameters.ToList();
            foreach(var p in Fragments.SelectMany(f=>f.balanceParameters))parameters.Add(new KeyValuePair<ContentId,BalanceValue>(Id(p.id),new BalanceValue(CE05Fixture.EnumValue<BalanceValueKind>(p.kind),GameNumber.Parse(p.coefficient,p.exponent))));
            Asset.effects=Asset.effects.Concat(Fragments.SelectMany(f=>f.effects).Select(CE05Fixture.ToEffect)).ToArray();
            Asset.powers=Asset.powers.Concat(Fragments.Select(f=>f.power)).ToArray();
            if(temporary.HasValue)
            {
                Probe="fixture.ce07."+temporary.Value;
                Asset.effects=Asset.effects.Concat(new[]{new EffectRecord{id=Probe+".effect",trigger=EffectTrigger.OnHitTaken,operation=EffectOperation.ModifyStat,
                    magnitude=new AuthoredNumber{coefficient="11",exponent="-1"},probability=1,statTarget=temporary.Value,statKind=StatModifierKind.Multiplier,recipient=EffectRecipient.Hero,durationSeconds=1}}).ToArray();
                Asset.powers=Asset.powers.Concat(new[]{new PowerRecord{id=Probe,effectIds=new[]{Probe+".effect"}}}).ToArray();
                parameters.Add(new KeyValuePair<ContentId,BalanceValue>(Id("power.offer.weight."+Probe),new BalanceValue(BalanceValueKind.Number,GameNumber.Zero)));
            }
            Balance=new BalanceCatalog(_base.Balance.Revision,parameters);Catalog=_base.Compile(Balance);
            Achievements=new StatAchievementUnlockPolicy(Catalog,Balance,true);
        }
        public void Dispose()=>_base.Dispose();
        public GameState State(params string[] owned)=>_base.State(owned);
        public GameState Battle(params string[] owned)=>BattleFrom(State(owned));
        public GameState BattleFrom(GameState state)
        {
            Set(state.Run,"SelectedStageId",Id("location-02.stage-03"));
            var prepared=new CatalogEncounterFactory(Catalog,Balance,0,3).Prepare(state);
            var copy=(GameState)typeof(GameState).GetMethod("Copy",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(state,null);
            Set(copy,"Combat",prepared.Combat);return copy;
        }
        public CatalogHeroStatSnapshotProvider Hero=>new CatalogHeroStatSnapshotProvider(Catalog,Balance);
        public CatalogCombatStatsProvider Stats(GameState state)=>new CatalogCombatStatsProvider(state.Run,Catalog,Balance,new CatalogEnemyStatsProvider(Catalog,Balance),state.Account);
        public static void Primary(GameState s,PrimaryStatKind k,long value)=>CE06Fixture.Primary(s,k,value);
        public static void Set(object o,string p,object v)=>CE06Fixture.Set(o,p,v);
        public void Schedule(CombatState c,SimTime at,params ulong[] ids)=>_base.Schedule(c,at,ids);
        public GameState WithCombat(GameState s,CombatTimelineResult r)=>_base.WithCombat(s,r);
        public GameState Randomize(GameState s,SessionRandomState r)=>_base.Randomize(s,r);
        public CombatTimelineResult Advance(GameState s,SimTime at,int budget=50)=>CombatTimeline.Advance(s.Combat,s.Random,at,budget,Stats(s),new NearestCombatTargetPolicy(),Balance,0,1,HeroDownedAttackClockPolicy.PauseRemaining,
            effects:new EffectLifetimeController(Catalog,2),attackModifiers:new CatalogAttackModifierPolicy(Catalog,s.Run),hitTakenActions:new CatalogHitTakenActionPolicy(Catalog,s.Run));
        public CombatTimelineResult Advance(GameSession session,SimTime at,int budget=50)
        {
            var s=session.CaptureAtSafePoint();return session.AdvanceCombat(at,budget,Stats(s),new NearestCombatTargetPolicy(),Balance,0,1,HeroDownedAttackClockPolicy.PauseRemaining,
                effects:new EffectLifetimeController(Catalog,2),attackModifiers:new CatalogAttackModifierPolicy(Catalog,s.Run),hitTakenActions:new CatalogHitTakenActionPolicy(Catalog,s.Run),achievements:Achievements);
        }
        public GameState Seeded(GameState s,ulong actor,Func<CombatTimelineResult,bool> predicate=null)
        {
            Schedule(s.Combat,s.Combat.Time,actor);
            for(ulong seed=1;seed<=8192;seed++)
            {
                var c=Randomize(s,SessionRandomState.Create(seed));var r=Advance(c,c.Combat.Time,1);
                if(r.Attacks.Count>0&&r.Attacks[0].Result.Hit&&(predicate==null||predicate(r)))return c;
            }
            throw new InvalidOperationException("No bounded action fixture seed");
        }
        public GameNumber Metric(GameState s,string id)
        {
            switch(id){case "P020":case "P021":return Hero.ResolvePrimary(s.Run,s.Combat,PrimaryStatKind.Vitality,s.Account);
                case "P022":return Hero.Resolve(s).RegenPerSecond;case "P023":return Hero.ResolvePrimary(s.Run,s.Combat,PrimaryStatKind.Dexterity,s.Account);
                case "P024":return Hero.Resolve(s).Evasion;default:return s.Account.CumulativeDamageTaken;}
        }
        public static long Threshold(string id)=>id=="P020"?1000:id=="P021"||id=="P025"?10000:id=="P023"?1000000:100000;
        public void Boundary(GameState s,string id,int delta=0)
        {
            switch(id){case "P020":case "P021":Primary(s,PrimaryStatKind.Vitality,Threshold(id)+delta);break;
                case "P022":Primary(s,PrimaryStatKind.Vitality,999990+delta*10);break;
                case "P023":Primary(s,PrimaryStatKind.Dexterity,1000000+delta);break;
                case "P024":Primary(s,PrimaryStatKind.Agility,99900+delta);break;
                default:Set(s.Account,"CumulativeDamageTaken",N(10000+delta));break;}
        }
    }
}
