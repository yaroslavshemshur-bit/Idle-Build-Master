using System;
using System.Collections.Generic;
using IBM.Domain;
namespace IBM.Application
{
    // A guaranteed transfer packet has its own origin: no attack RNG, OnHit or recursive
    // counterattack. Only target mitigation is evaluated, once, before the next excess.
    public static class OverkillDamage
    {
        public static GameNumber Apply(CombatState combat,GameNumber packet,ICombatStatsProvider stats,
            ICombatTargetPolicy targets,BalanceCatalog balance,double alpha,List<CombatVitalFact> vitals=null)
        {
            ActorState hero=null;foreach(var a in combat.Actors)if(a.IsHero)hero=a;
            if(hero==null||hero.Life!=ActorLifeState.Alive)return GameNumber.Zero;
            while(packet.CompareTo(GameNumber.Zero)>0)
            {
                bool alive=false;foreach(var a in combat.Actors)if(!a.IsHero&&a.Life==ActorLifeState.Alive)alive=true;
                if(!alive){combat.Active=false;return packet;}
                ulong id=targets.ChooseTarget(hero,combat.Actors);ActorState target=null;
                foreach(var a in combat.Actors)if(a.InstanceId==id)target=a;
                if(target==null||target.IsHero||target.Life!=ActorLifeState.Alive)throw new InvalidOperationException("Invalid Overkill target.");
                var derived=stats is ICombatStateStatsProvider live?live.Resolve(target,combat):stats.Resolve(target);
                var damage=CombatMath.ResolveDamage(packet,derived.Block,target.Hp,target.MaxHp,balance);
                var hp=target.Hp;target.Hp=damage.FinalHp;target.RegenAnchorAt=combat.Time;target.RegenAnchorHp=target.Hp;
                if(damage.ActualHpLost.CompareTo(GameNumber.Zero)>0)vitals?.Add(new CombatVitalFact(id,damage.ActualHpLost,false,false,CombatEventOrigin.Overkill));
                if(!target.Hp.IsZero)return GameNumber.Zero;
                target.Life=ActorLifeState.Dead;
                packet=GameNumber.Max(GameNumber.Zero,damage.ResolvedDamage.Subtract(hp)).Multiply(ResetRules.FromDouble(alpha));
            }
            bool living=false;foreach(var a in combat.Actors)if(!a.IsHero&&a.Life==ActorLifeState.Alive)living=true;
            combat.Active=living;return GameNumber.Zero;
        }
    }
    public sealed partial class GameSession
    {
        internal CombatTimelineResult AtomicStep(Func<CombatTimelineResult> work)
        {
            var before = _state;
            int marker=BeginTelemetryTransaction();bool committed=false;
            try { var result=work();committed=true;return result; }
            catch { _state = before; resetSnapshot = null; throw; }
            finally { EndTelemetryTransaction(marker,committed); }
        }

        internal GameNumber ApplyOverkill(GameNumber packet,BalanceCatalog balance,ICombatTargetPolicy targets,List<CombatVitalFact> vitals)
        {
            var draft=_state.Copy();
            var stats=new CatalogCombatStatsProvider(draft.Run,_catalog,balance,new CatalogEnemyStatsProvider(_catalog,balance),draft.Account);
            var remaining=OverkillDamage.Apply(draft.Combat,packet,stats,targets,balance,ResetRules.OverkillFraction(draft.Account),vitals);
            ObserveDraft(draft);
            _state=draft;return remaining;
        }
    }
}
