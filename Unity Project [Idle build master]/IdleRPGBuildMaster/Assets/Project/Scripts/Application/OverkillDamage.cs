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
        internal CombatTimelineResult AtomicStep(Func<CombatTimelineResult> work, bool stageDamage, out DamageCheckpoint checkpoint)
        {
            checkpoint = null;
            var before = _state;
            try
            {
                var result = work();
                if (stageDamage && result != null && before.Combat.Active && _state.Combat.Active &&
                    ReferenceEquals(before.Combat.InspectionIdentity, _state.Combat.InspectionIdentity) &&
                    _state.Account.CumulativeDamageTaken != before.Account.CumulativeDamageTaken &&
                    _state.Revision - before.Revision == 1)
                {
                    checkpoint = new DamageCheckpoint(this, before, _state, result);
                    _state = before;
                }
                return result;
            }
            catch { _state = before; resetSnapshot = null; throw; }
        }

        // Readers keep seeing the previous safe point until this exact generation is on disk.
        public sealed class DamageCheckpoint
        {
            private readonly GameSession session;
            private readonly GameState previous;
            private readonly GameState next;
            private bool persisted;
            public long Revision => next.Revision;
            public CombatTimelineResult Result { get; }

            internal DamageCheckpoint(GameSession session, GameState previous, GameState next, CombatTimelineResult result)
            {
                this.session = session;
                this.previous = previous;
                this.next = next;
                Result = result;
            }

            public void Persist(SaveCoordinator saves)
            {
                saves.SaveSnapshot(next);
                persisted = true;
            }

            public void Publish()
            {
                if (!persisted) throw new InvalidOperationException("Combat checkpoint has not been persisted.");
                if (!ReferenceEquals(session._state, previous))
                {
                    session.PersistenceRecoveryRequired = true;
                    throw new SaveRecoveryRequiredException("Session changed during combat checkpoint. Restore the published generation.");
                }
                session._state = next;
            }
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
