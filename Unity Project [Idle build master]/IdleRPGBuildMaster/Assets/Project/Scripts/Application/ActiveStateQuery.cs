using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Domain;

namespace IBM.Application
{
    public enum ActiveStateKind { Timed, Charges, Barrier, UntilCondition, PreparedAction }
    public enum StateDisposition { Neutral, Buff, Debuff }
    public readonly struct StateDeadline
    {
        public readonly double Seconds;
        public readonly GameNumber Amount;
        public readonly ulong InstanceId;
        public StateDeadline(double seconds,GameNumber amount=default,ulong instanceId=0){Seconds=seconds;Amount=amount;InstanceId=instanceId;}
    }
    public sealed partial class GameSession
    {
        // A detached read model. Never insert these entries into CombatState.Effects.
        List<EffectData> ReadActiveStates(ActorState actor,BalanceCatalog balance,ActorState target)
        {
            var c=_state.Combat;var run=_state.Run;var result=new List<EffectData>();
            if(!c.Active||actor.Life!=ActorLifeState.Alive)return result;
            long now=InspectionClock(c,actor.IsHero);
            double Left(long due)=>Math.Max(0,(due-now)/1000000d);
            bool Has(string id)=>run.OwnedPowers.Contains(new ContentId(id));
            GameNumber Tune(string key)=>balance.Require(new ContentId("power.tune."+key),BalanceValueKind.Number).Number;
            ulong hero=c.Actors.Find(a=>a.IsHero)?.InstanceId??0;
            string Source(ulong id){var a=c.Actors.Find(x=>x.InstanceId==id);return a==null?null:a.IsHero?"hero":a.DefinitionId.Value;}
            void Add(string id,string power,ActiveStateKind kind,StateDisposition disposition=StateDisposition.Neutral,
                int count=1,GameNumber amount=default,long due=0,string end="encounter",ulong linked=0,
                IReadOnlyList<StateDeadline> deadlines=null,long created=0,ulong source=0,string detail=null,string icon=null)
            {
                if(due>0&&due<=now)return;
                result.Add(new EffectData(id,count,due>0?Left(due):0,actor.InstanceId,created,0,Source(source==0?hero:source),
                    kind:kind,disposition:disposition,iconId:icon??id,nameId:power,endCondition:"state.end."+end,
                    detailId:detail,ownerId:actor.InstanceId,sourceActorId:source==0?hero:source,targetId:linked,
                    amount:amount,deadlines:deadlines??(due>0?Array.AsReadOnly(new[]{new StateDeadline(Left(due))}):null)));
            }
            foreach(var group in c.Effects.Where(e=>e.OwnerActorId==actor.InstanceId&&e.Stacks>0&&e.ExpiresAt.Microseconds>now)
                .GroupBy(e=>new{e.DefinitionId,e.SourceActorId}))
            {
                if(!_catalog.Effects.TryGetValue(group.Key.DefinitionId,out var d))continue;
                // Stun lives on ActorState; authored ApplyStatus must not produce a duplicate.
                if(d.Operation==EffectOperation.ApplyStatus)continue;
                var items=group.OrderBy(e=>e.ExpiresAt.Microseconds).ThenBy(e=>e.InstanceId).ToArray();
                var first=items[0];int stacks=items.Sum(e=>e.Stacks);
                var amount=d.StatKind==StatModifierKind.Multiplier?GameNumber.One:GameNumber.Zero;
                if (d.Id.Value == "N67.fury" || d.Id.Value == EffectDefinition.KineticStrikeBuff)
                    amount = d.AdditiveMultiplier(stacks);
                else if (d.Id.Value == EffectDefinition.DeftHandBuff)
                {
                    stacks = Math.Min(stacks, EffectDefinition.DeftHandStackLimit);
                    amount = d.AdditiveMultiplier(stacks);
                }
                else
                    foreach(var e in items)for(int i=0;i<e.Stacks;i++)amount=d.StatKind==StatModifierKind.Multiplier?amount.Multiply(d.Magnitude):amount.Add(d.Magnitude);
                var deadlines=items.Select(e=>new StateDeadline(Left(e.ExpiresAt.Microseconds),d.Magnitude,e.InstanceId)).ToArray();
                var disposition=d.Basis==EffectBasis.IncomingDamage?StateDisposition.Debuff:d.StatKind==StatModifierKind.Multiplier?
                    (d.Magnitude.CompareTo(GameNumber.One)<0?StateDisposition.Debuff:StateDisposition.Buff):
                    (d.Magnitude.CompareTo(GameNumber.Zero)<0?StateDisposition.Debuff:StateDisposition.Buff);
                // Use a group identity independent of whichever charge expires next.
                result.Add(new EffectData(d.Id.Value,stacks,deadlines[0].Seconds,group.Key.SourceActorId,0,
                    (first.ExpiresAt.Microseconds-first.CreatedAt.Microseconds)/1000000d,Source(group.Key.SourceActorId),d,
                    kind:d.Id.Value=="N67.fury"||d.Id.Value=="N68.focus"||d.Id.Value==EffectDefinition.KineticStrikeBuff?ActiveStateKind.Charges:ActiveStateKind.Timed,
                    disposition:disposition,ownerId:actor.InstanceId,sourceActorId:group.Key.SourceActorId,
                    amount:amount,deadlines:Array.AsReadOnly(deadlines)));
            }
            var authoredStun=c.Effects.Where(e=>e.OwnerActorId==actor.InstanceId&&e.DefinitionId.Value=="P005.stun"&&e.ExpiresAt.Microseconds>now).OrderByDescending(e=>e.ExpiresAt.Microseconds).FirstOrDefault();
            long stunUntil=Math.Max(actor.StunnedUntil.Microseconds,authoredStun?.ExpiresAt.Microseconds??0);
            if(stunUntil>now)Add("state.stun","P005.stun",ActiveStateKind.Timed,StateDisposition.Debuff,due:stunUntil,source:authoredStun?.SourceActorId??ulong.MaxValue);
            var powerLocks = actor.PowerCounters.Where(entry => entry.Value > now &&
                    entry.Key.StartsWith(ReviewPowers.ScorchingLock,StringComparison.Ordinal))
                .OrderBy(entry => entry.Value).ToArray();
            if (powerLocks.Length > 0)
                Add("state.scorching-lock",ReviewPowers.ScorchingBarrier,ActiveStateKind.Timed,StateDisposition.Debuff,
                    count:powerLocks.Length,due:powerLocks[0].Value);
            if(actor.SilencedUntil.Microseconds>now)Add("state.silence","N30",ActiveStateKind.Timed,StateDisposition.Debuff,due:actor.SilencedUntil.Microseconds);
            if(actor.PowerCounters.TryGetValue(MoltWard.Counter,out var wards) && wards > 0)
                Add("state.molts","N17",ActiveStateKind.Charges,StateDisposition.Buff,count:(int)wards,source:actor.InstanceId);
            if(!actor.ScarCap.IsZero)Add("state.scar","N13",ActiveStateKind.UntilCondition,StateDisposition.Debuff,amount:GameNumber.Min(actor.MaxHp,actor.ScarCap));
            if(!string.IsNullOrEmpty(actor.SealedPassive.Value))Add("state.seal","N59",ActiveStateKind.UntilCondition,StateDisposition.Debuff,detail:actor.SealedPassive.Value);
            var events=c.PendingEvents.Concat(c.PausedEvents).Where(e=>e.Owner.Value==actor.InstanceId&&e.Kind==ScheduledEventKind.PeriodicTick).ToArray();
            if(actor.BleedTicks>0)
            {
                var tick=events.Where(e=>e.DefinitionId.Value=="N40").OrderBy(e=>e.Due.Microseconds).FirstOrDefault();
                if(tick.DefinitionId.Value=="N40")Add("state.bleed","N40",ActiveStateKind.Timed,StateDisposition.Debuff,
                    actor.BleedTicks,actor.BleedPacket,tick.Due.Microseconds+(actor.BleedTicks-1)*1000000L,
                    deadlines:Array.AsReadOnly(Enumerable.Range(0,actor.BleedTicks).Select(i=>new StateDeadline(Left(tick.Due.Microseconds+i*1000000L),actor.BleedPacket)).ToArray()));
            }
            var cover = ReviewPowers.CoverAmount(actor,c.Time);
            if (!cover.IsZero) Add("state.cover","N03",ActiveStateKind.Barrier,StateDisposition.Buff,amount:cover,due:actor.PowerCounters[ReviewPowers.CoverUntil],end:"absorbed",source:actor.InstanceId);
            if (actor.PowerCounters.TryGetValue(ReviewPowers.ReserveBreath, out long breath) && breath > 0)
                Add("state.repay","N37",ActiveStateKind.PreparedAction,count:(int)breath,amount:GameNumber.FromInt64(5),end:"action",source:actor.InstanceId);
            if(!actor.IsHero)
            {
                long Counter(string key)=>actor.PowerCounters.TryGetValue(key,out var value)?value:0;
                GameNumber Amount(string key)=>actor.PowerAmounts.TryGetValue(key,out var value)?value:GameNumber.Zero;
                if(Counter("momentum")>0)Add("state.momentum","A02",ActiveStateKind.Charges,StateDisposition.Buff,(int)Counter("momentum"),GameNumber.One.Add(GameNumber.Create(15*Counter("momentum"),-2)),end:"hit",source:actor.InstanceId);
                if(Counter("aim")>0)Add("state.aim","A03",ActiveStateKind.Charges,StateDisposition.Buff,(int)Counter("aim"),GameNumber.One.Add(GameNumber.Create(5*Counter("aim"),-1)),end:"aim",linked:hero,source:actor.InstanceId);
                foreach(var pair in new[]{("state.barrier.blood","N06","blood"),("state.barrier.heal","N11","heal"),("state.barrier.guard","N42","guard")})if(!Amount(pair.Item3).IsZero)Add(pair.Item1,pair.Item2,ActiveStateKind.Barrier,StateDisposition.Buff,amount:Amount(pair.Item3),end:"absorb",source:actor.InstanceId);
                if(Counter("deferral.until")>now)Add(Counter("deferral.fatal")>0?"state.fatal":"state.deferral","N21",ActiveStateKind.Timed,StateDisposition.Buff,due:Counter("deferral.until"),source:actor.InstanceId);
                var repayments=actor.PowerAmounts.Where(x=>x.Key.StartsWith("debt.",StringComparison.Ordinal)).Select(x=>new StateDeadline(Left(long.Parse(x.Key.Substring(5),System.Globalization.CultureInfo.InvariantCulture)),x.Value)).ToArray();
                if(repayments.Length>0)Add("state.debt","N20",ActiveStateKind.PreparedAction,StateDisposition.Debuff,repayments.Length,repayments.Aggregate(GameNumber.Zero,(v,d)=>v.Add(d.Amount)),end:"payments",deadlines:repayments,source:actor.InstanceId);
                // Hero-owned counters belong to the hero; the linked target is explicit.
                if(_catalog.Enemies.TryGetValue(actor.DefinitionId,out var enemy)&&!string.IsNullOrEmpty(enemy.BehaviorId.Value)&&
                    _catalog.BossCycles.TryGetValue(enemy.BehaviorId,out var cycle))
                {
                    bool fort=c.Boss.PhaseId==cycle.FortifyPhaseId,exposed=c.Boss.PhaseId==cycle.ExposedPhaseId;
                    if(fort)Add("state.fortify","state.fortify",ActiveStateKind.UntilCondition,StateDisposition.Buff,
                        amount:GameNumber.FromInt64(Math.Max(0,cycle.FortifyBreakHits-c.Boss.Counter)),end:"hits",created:c.Boss.EnteredAt.Microseconds,source:actor.InstanceId);
                    if(exposed)Add("state.exposed","state.exposed",ActiveStateKind.Timed,StateDisposition.Debuff,
                        due:c.Boss.EnteredAt.Microseconds+cycle.ExposedDuration.Microseconds,created:c.Boss.EnteredAt.Microseconds,source:actor.InstanceId);
                }
                return Sort(result);
            }
            ulong targetId=target?.InstanceId??0;
            foreach(var progress in new[]{("state.swing","A01",c.SwingAttempts,3,0UL),("state.precision","N60",c.PrecisionAttempts,2,0UL),
                ("state.cut","N55",c.BuffCuts,3,targetId)})
                if(Has(progress.Item2)&&progress.Item3>0)
                    Add(progress.Item1,progress.Item2,ActiveStateKind.PreparedAction,count:progress.Item3,amount:GameNumber.FromInt64(progress.Item4),end:"action",linked:progress.Item5);
            foreach(var recipient in c.Actors.Where(a=>!a.IsHero&&a.Life==ActorLifeState.Alive))
                foreach(var progress in new[]{("state.acid.progress","N57",recipient.AcidHits,3),("state.seal.progress","N59",recipient.SealHits,5),
                    ("state.rhythm","N12",recipient.RhythmAttempts,2)})
                    if(Has(progress.Item2)&&progress.Item3>0&&(progress.Item2!="N59"||string.IsNullOrEmpty(recipient.SealedPassive.Value)))
                        Add(progress.Item1+"."+recipient.InstanceId,progress.Item2,ActiveStateKind.PreparedAction,count:progress.Item3,
                            amount:GameNumber.FromInt64(progress.Item4),end:"action",linked:recipient.InstanceId,icon:progress.Item1);
            if(c.DodgeStrikeReady.Microseconds>now)Add("state.dodge.cooldown","N56",ActiveStateKind.PreparedAction,due:c.DodgeStrikeReady.Microseconds,end:"cooldown");
            foreach(var cooldown in c.PowerCooldowns)
                if(cooldown.Value.Microseconds>now)Add("state.cooldown."+cooldown.Key.Value,cooldown.Key.Value.Split('.')[0],ActiveStateKind.PreparedAction,
                    due:cooldown.Value.Microseconds,end:"cooldown",detail:cooldown.Key.Value);
            if(c.Momentum>0)Add("state.momentum","A02",ActiveStateKind.Charges,StateDisposition.Buff,c.Momentum,
                GameNumber.One.Add(balance.Require(new ContentId("power.momentum.step.A02"),BalanceValueKind.Number).Number.Multiply(GameNumber.FromInt64(c.Momentum))),end:"hit");
            if(c.AimCharges>0&&c.AimTarget==targetId&&targetId!=0)Add("state.aim","A03",ActiveStateKind.Charges,StateDisposition.Buff,c.AimCharges,
                GameNumber.One.Add(balance.Require(new ContentId("power.aim.step.A03"),BalanceValueKind.Number).Number.Multiply(GameNumber.FromInt64(c.AimCharges))),end:"aim",linked:c.AimTarget);
            if(c.MirrorHits>0)Add("state.mirror","P024",ActiveStateKind.Charges,count:c.MirrorHits,end:"mirror");
            if(c.HunterCharges>0&&targetId!=0&&c.AimTarget==targetId)Add("state.hunter","N07",ActiveStateKind.PreparedAction,count:c.HunterCharges,amount:GameNumber.FromInt64(4),end:"target",linked:c.AimTarget);
            if(c.Stance!=0)Add(c.Stance==1?"state.stance.block":"state.stance.evasion","N09",ActiveStateKind.UntilCondition,StateDisposition.Buff,amount:GameNumber.FromInt64(5),end:"stance");
            foreach(var pair in new[]{("state.barrier.blood","N06",c.BloodBarrier),("state.barrier.heal","N11",c.HealBarrier),("state.barrier.guard","N42",c.GuardBarrier)})
                if(!pair.Item3.IsZero)Add(pair.Item1,pair.Item2,ActiveStateKind.Barrier,StateDisposition.Buff,amount:pair.Item3,end:"absorbed");
            var agile = HeroBarrierPool.AgileAmount(actor);
            if (!agile.IsZero) Add(HeroBarrierPool.Agile, "N86", ActiveStateKind.Barrier, StateDisposition.Buff, amount: agile, end: "absorbed", icon: "N86");
            long streak = ReviewPowers.Counter(actor, ReviewPowers.AgileStreak);
            if (Has("N86") && streak > 0)
                Add(ReviewPowers.AgileStreak, "N86", ActiveStateKind.Charges, StateDisposition.Buff, count: (int)streak, end: "hit", icon: "N86");
            if (ReviewPowers.AfterLowStart(c, actor))
                Add(ReviewPowers.LowStartReady, "N85", ActiveStateKind.UntilCondition, StateDisposition.Buff, amount: GameNumber.FromInt64(2), icon: "N85");
            if (ReviewPowers.HasRhythm(c, actor))
                Add(ReviewPowers.RhythmActive, "N87", ActiveStateKind.UntilCondition, StateDisposition.Buff, amount: GameNumber.Create(12, -1), end: "hp_loss", icon: "N87");
            var plate = ReviewPowers.PlateAmount(actor, c.Time);
            if (!plate.IsZero) Add("N72.plate", "N72", ActiveStateKind.Barrier, StateDisposition.Buff, amount: plate, due: actor.PowerCounters[ReviewPowers.PlateUntil], end: "absorbed");
            if (actor.PowerCounters.TryGetValue(ReviewPowers.Inspiration, out long inspired) && inspired == 1)
                Add(ReviewPowers.Inspiration, "N76", ActiveStateKind.UntilCondition, StateDisposition.Buff, amount: GameNumber.FromInt64(2), end: "hit");
            if (actor.PowerCounters.ContainsKey(ReviewPowers.LostHealth))
                Add(ReviewPowers.LostHealth, "N84", ActiveStateKind.UntilCondition, StateDisposition.Debuff, amount: GameNumber.Create(2,-1));
            if(actor.PowerCounters.TryGetValue("harvest.until",out var harvestUntil) &&
                actor.PowerAmounts.TryGetValue("harvest",out var harvest))
                Add("state.harvest","N28",ActiveStateKind.Timed,StateDisposition.Buff,amount:harvest,due:harvestUntil);
            if(Has("N15"))Add(c.HeavyPhase?"state.weapon.heavy":"state.weapon.light","N15",ActiveStateKind.PreparedAction,end:"next.hit",linked:c.HeavyTarget);
            if(c.Molts>0 && wards == 0)Add("state.molts","N17",ActiveStateKind.Charges,StateDisposition.Debuff,c.Molts,
                GameNumber.One.Subtract(Tune("N17.hp_loss").Multiply(GameNumber.FromInt64(c.Molts))));
            var feast=c.FeastExpiries.Where(t=>t>now).OrderBy(t=>t).Select(t=>new StateDeadline(Left(t))).ToArray();
            if(feast.Length>0)Add("state.feast","N64",ActiveStateKind.Charges,StateDisposition.Buff,feast.Length,
                PrimaryStatProgression.Resolve(run,balance,_state.Account).Vitality.Multiply(GameNumber.Create(15*feast.Length,-2)),due:c.FeastExpiries.Where(t=>t>now).Min(),end:"timers",deadlines:Array.AsReadOnly(feast));
            var debt=c.DebtTicks.Where(t=>t.Key>now).Select(t=>new StateDeadline(Left(t.Key),t.Value)).ToArray();
            if(debt.Length>0)Add("state.debt","N20",ActiveStateKind.PreparedAction,StateDisposition.Debuff,debt.Length,
                debt.Aggregate(GameNumber.Zero,(v,t)=>v.Add(t.Amount)),due:c.DebtTicks.First(t=>t.Key>now).Key,end:"payments",deadlines:Array.AsReadOnly(debt));
            if(c.DeferralUntil.Microseconds>now)Add(c.DeferredFatal?"state.fatal":"state.deferral","N21",ActiveStateKind.Timed,
                c.DeferredFatal?StateDisposition.Debuff:StateDisposition.Buff,due:c.DeferralUntil.Microseconds);
            var echoes=c.PendingEvents.Where(e=>e.Kind==ScheduledEventKind.PeriodicTick&&
                e.DefinitionId.Value.StartsWith("N19.",StringComparison.Ordinal)&&e.Due.Microseconds>now)
                .OrderBy(e=>e.Due.Microseconds).ToArray();
            if(echoes.Length>0)Add("state.echo","N19",ActiveStateKind.PreparedAction,count:echoes.Length,
                due:echoes[0].Due.Microseconds,end:"action",linked:echoes[0].Owner.Value,
                deadlines:echoes.Select(e=>new StateDeadline(Left(e.Due.Microseconds),instanceId:e.Sequence)).ToArray());
            if(Has("N39")&&!c.BoughtLife)
            {
                var price=GameNumber.Max(Tune("N39.minimum"),c.HarvestWallet.Multiply(Tune("N39.exp_share")));
                if(c.HarvestWallet.CompareTo(price)>=0)Add("state.ransom","N39",ActiveStateKind.PreparedAction,amount:price,end:"ransom");
            }
            return Sort(result);
        }
        static List<EffectData> Sort(List<EffectData> entries)
        {
            int Priority(EffectData e)=>e.Id=="state.stun"||e.Id=="state.silence"||e.Id=="state.fatal"?0:
                e.Disposition==StateDisposition.Debuff?1:e.Kind==ActiveStateKind.Charges||e.Id=="N67.fury"||e.Id=="P013.str"?2:
                e.Kind==ActiveStateKind.Timed?3:e.Kind==ActiveStateKind.Barrier?4:e.Kind==ActiveStateKind.UntilCondition?5:6;
            entries.Sort((a,b)=>{int p=Priority(a).CompareTo(Priority(b));
                if(p!=0)return p;p=StringComparer.Ordinal.Compare(a.Id,b.Id);return p!=0?p:a.SourceActorId.CompareTo(b.SourceActorId);});
            return entries;
        }
    }
}
