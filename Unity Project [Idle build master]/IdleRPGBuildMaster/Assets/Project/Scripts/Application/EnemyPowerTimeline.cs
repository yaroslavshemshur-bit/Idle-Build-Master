using System;
using System.Linq;
using IBM.Domain;
namespace IBM.Application
{
    public static partial class CombatTimeline
    {
        private sealed partial class OrdinaryAttackHandler
        {
            bool OwnerHas(ActorState owner,string id)
            {
                if (owner.IsHero) return Has(id);
                var power = new ContentId(id);
                return Abilities != null && EnemyPowerRules.HasActivePower(Abilities,owner,power) &&
                    !ReviewPowers.IsPowerBlocked(owner,power,_scheduler.Now);
            }
            long EC(ActorState a,string key)=>a.PowerCounters.TryGetValue(key,out var n)?n:0;
            long Inc(ActorState a,string key)=>a.PowerCounters[key]=EC(a,key)+1;
            GameNumber EA(ActorState a,string key)=>a.PowerAmounts.TryGetValue(key,out var n)?n:GameNumber.Zero;
            bool Ready(ActorState a,ContentId id,SimDuration cooldown)
            {
                if(a.PowerReady.TryGetValue(id,out var until)&&until.CompareTo(_scheduler.Now)>0)return false;
                if(cooldown.Microseconds>0)a.PowerReady[id]=_scheduler.Now.Add(cooldown);return true;
            }
            void EnemyTick(ActorState a,string power,SimTime due)=>ScheduleTick("enemy."+power,a,due);
            void EnsureEnemyPowers()
            {
                if(Abilities==null||_combat.Actors.Exists(a=>a.IsHero&&a.Life!=ActorLifeState.Alive))return;
                foreach(var a in _combat.Actors.Where(x=>!x.IsHero&&x.Life==ActorLifeState.Alive))
                {
                    if(EC(a,"started")==0){a.PowerCounters["started"]=1;
                        if(OwnerHas(a,"N03"))ReviewPowers.StartCover(a,new SimTime(_combat.Collections.StartedAt));
                        if(OwnerHas(a,"P006")||OwnerHas(a,"P010")){_scheduler.SuspendPending(e=>e.Kind==ScheduledEventKind.Attack&&e.Owner.Value==a.InstanceId);a.AttackClockRevision++;a.NextAttackAt=_scheduler.Now;_scheduler.Schedule(a.NextAttackAt,_attackPriority,ScheduledEventKind.Attack,new InstanceId(a.InstanceId),a.AttackClockRevision,a.DefinitionId);}}
                    foreach(var p in new[]{"N06","N48","N17"})if(OwnerHas(a,p)&&!_combat.PendingEvents.Exists(e=>e.Kind==ScheduledEventKind.PeriodicTick&&e.DefinitionId.Value=="enemy."+p&&e.Owner.Value==a.InstanceId))EnemyTick(a,p,_scheduler.Now.Add(SimDuration.FromSeconds(p=="N06"?1:p=="N48"?.5:5)));
                }
            }
            bool EnemyRedirect(ActorState defender)
            {
                if(defender.IsHero)return false;
                foreach(var power in EnemyPowerRules.TriggerPowers(Abilities,defender,_scheduler.Now))foreach(var id in Abilities.Powers[power].EffectIds){var effect=Abilities.Effects[id];if(effect.Operation==EffectOperation.RedirectAttack&&_random.NextUnitDouble()<effect.Probability)return true;}return false;
            }
            void EnemyChargedMirror(ActorState attacker,ActorState defender,DerivedStats stats,bool maximum,bool reserveBreath)
            {
                defender.PowerCounters["mirror"]=0;
                var bonus=HarvestBonus(attacker);
                if (reserveBreath) bonus=bonus.Add(stats.MinDamage.Multiply(GameNumber.Create(5,-1)));
                var hit=BasicAttackResolver.ResolveHit(1,stats,stats,attacker.Hp,GameNumber.Zero,_random,_balance,Has("P008"),maximumRoll:maximum,bonus:bonus,
                    adjustRoll:(roll,block)=>(Amplify(attacker,roll.Add(bonus)),block));
                hit=ProtectHero(attacker,hit,fromEnemy:false);Attacks.Add(new CombatAttackRecord(_scheduler.Now,attacker.InstanceId,attacker.InstanceId,hit,petInstanceId:extraAttackOwner));
                if(!hit.Damage.ActualHpLost.IsZero)RecordVital(new CombatVitalFact(attacker.InstanceId,hit.Damage.ActualHpLost,false,true));
                attacker.Hp=hit.Damage.FinalHp;attacker.RegenAnchorAt=_scheduler.Now;attacker.RegenAnchorHp=attacker.Hp;_combat.Momentum=0;_combat.AimCharges=0;
                _executingAttacker=0;
                if(attacker.Hp.IsZero){attacker.Life=ActorLifeState.Downed;ResolveDowning(attacker,_scheduler);}
                else if(extraAttackOwner==0){attacker.AttackClockRevision++;var interval=CombatMath.AttackInterval(ResolveStats(_stats,attacker,_combat));attacker.NextAttackAt=_scheduler.Now.Add(interval);_scheduler.Schedule(attacker.NextAttackAt,_attackPriority,ScheduledEventKind.Attack,new InstanceId(attacker.InstanceId),attacker.AttackClockRevision,attacker.DefinitionId);}
                FinishOrdinaryAttack(attacker);
            }
            void EnemyAttackPreparation(ActorState a,DerivedStats stats,DerivedStats targetStats,ref double chance,ref GameNumber block,ref bool maximum)
            {
                if(OwnerHas(a,"A01"))maximum=Inc(a,"swing")%3==0;
                if(OwnerHas(a,"N15")&&EC(a,"heavy")!=0){maximum=true;block=CombatMath.PierceBlock(block,CatalogAttackModifierPolicy.HeavyPierce,_balance);}
                var cap=_balance.Require(new ContentId("combat.hit.max"),BalanceValueKind.Number).Number;
                int excess=stats.Accuracy.CompareRatioTo(targetStats.Evasion,cap);
                if(OwnerHas(a,"N60")&&Inc(a,"precision")%2==0&&excess>0)chance=Math.Min(.99,stats.Accuracy.Divide(targetStats.Evasion).ToBoundedDouble());
                if(OwnerHas(a,"N44")&&excess>0)block=CombatMath.PierceBlock(block,
                    CatalogAttackModifierPolicy.ExcessPierce(stats.Accuracy,targetStats.Evasion,_balance),_balance);
            }
            SimDuration EnemyAttackInterval(ActorState a,SimDuration interval)
            {
                long result=interval.Microseconds;
                if(OwnerHas(a,"N15")&&EC(a,"heavy")==0)result=result*3/4;
                return new SimDuration(Math.Max(1,result));
            }
            void EnemyTriggered(ActorState source,ActorState target,EffectTrigger trigger,GameNumber damage)
            {
                if(Abilities==null||source.SilencedUntil.CompareTo(_scheduler.Now)>0)return;
                var ids=trigger==EffectTrigger.OnHit?EnemyPowerRules.TriggerHitEffects(Abilities,source,_scheduler.Now):EnemyPowerRules.TriggerPowers(Abilities,source,_scheduler.Now).SelectMany(p=>Abilities.Powers[p].EffectIds).Where(id=>Abilities.Effects[id].Trigger==trigger).Distinct().ToArray();
                foreach(var id in ids)
                {
                    var effect=Abilities.Effects[id];
                    if(trigger==EffectTrigger.OnHitTaken&&effect.Operation!=EffectOperation.ModifyStat)continue;
                    if(effect.Operation!=EffectOperation.ModifyStat&&effect.Operation!=EffectOperation.ApplyStatus&&effect.Operation!=EffectOperation.Heal)continue;
                    if(effect.Probability<1&&_random.NextUnitDouble()>=effect.Probability)continue;
                    if(!Ready(source,id,effect.Cooldown))continue;
                    var owner=effect.Recipient==EffectRecipient.HitTarget||effect.Recipient==EffectRecipient.IncomingSource?target:source;
                    switch(effect.Operation){
                        case EffectOperation.ModifyStat:if(effect.Duration.Microseconds>0&&ApplyStat(id,source,owner)&&owner.IsHero)source.DebuffedHero=true;break;
                        case EffectOperation.ApplyStatus:var beforeStun=target.StunnedUntil;EnemyStun(source,target,effect.Duration);if(target.StunnedUntil.CompareTo(beforeStun)>0)ScheduleDebuffEcho(source,target,id.Value);break;
                        case EffectOperation.Heal:EnemyHeal(source,damage.Multiply(effect.Magnitude));break;
                    }
                }
            }
            void EnemyOnConnectedHit(ActorState a,ActorState target,BasicAttackResult attack)
            {
                EnemyTriggered(a,target,EffectTrigger.OnHit,attack.Damage.ResolvedDamage);
                if(OwnerHas(a,"N02")&&EC(a,"breach."+target.InstanceId)==0){a.PowerCounters["breach."+target.InstanceId]=1;ApplyStat(new ContentId("N02.breach"),a,target);}
                if(OwnerHas(a,"N15"))a.PowerCounters["heavy"]=EC(a,"heavy")==0?1:0;
                if(OwnerHas(a,"N30")&&EC(a,"silence."+target.InstanceId)==0){a.PowerCounters["silence."+target.InstanceId]=1;ApplySilence(a,target);}
                if(OwnerHas(a,"N55")&&Inc(a,"cuts")%3==0)CutEnemyBuff(target);
                if(OwnerHas(a,"N59")&&Inc(a,"seal."+target.InstanceId)==5){var passives=(_attackModifiers as CatalogAttackModifierPolicy).HeroPassiveEffects();if(passives.Count>=2){var before=ResolveStats(_stats,target,_combat);target.SealedPassive=passives[0];Transition(target,before,ResolveStats(_stats,target,_combat));}}
                if(OwnerHas(a,"N07")){if(Inc(a,"hunt")==4){a.PowerCounters["hunt"]=0;EnemyPacket(a,target,target.MaxHp.Multiply(GameNumber.Create(4,-3)),true);}}
                if(OwnerHas(a,"N40")&&!attack.RolledDamage.IsZero&&attack.Damage.ResolvedDamage.CompareTo(attack.RolledDamage.Multiply(GameNumber.Create(1,-1)))<=0)ApplyBleed(a,target,attack.RolledDamage.Multiply(GameNumber.Create(1,-1)).Divide(GameNumber.FromInt64(3)));
            }
            void EnemyAfterAttack(ActorState a,ActorState target,BasicAttackResult attack)
            {
                if(Abilities==null)return;
                if(!a.IsHero){var before=ResolveStats(_stats,a,_combat);if(OwnerHas(a,"A03"))a.PowerCounters["aim"]=attack.Hit?0:Math.Min(3,EC(a,"aim")+1);if(!attack.Hit)a.PowerCounters["hunt"]=Math.Max(0,EC(a,"hunt")-1);Transition(a,before,ResolveStats(_stats,a,_combat));return;}
                if(target.IsHero||target.Life!=ActorLifeState.Alive)return;
                var prior=ResolveStats(_stats,target,_combat);
                if(attack.Hit){EnemyTriggered(target,a,EffectTrigger.OnHitTaken,attack.Damage.ResolvedDamage);target.PowerCounters["momentum"]=0;target.PowerCounters["mirror"]=Math.Min(3,EC(target,"mirror")+1);
                    if(OwnerHas(target,"N49"))RefreshStat("N49.tempo",target,target);
                    if(OwnerHas(target,"N51")&&EC(target,"wounded")==0&&!attack.Damage.ActualHpLost.IsZero){target.PowerCounters["wounded"]=1;RefreshStat("N51.blind",target,a);}
                    if (OwnerHas(target,"N57") && !_combat.Effects.Exists(e => e.OwnerActorId == a.InstanceId &&
                        e.DefinitionId.Value == EffectDefinition.AcidShellDebuff && e.ExpiresAt.CompareTo(_scheduler.Now) > 0) &&
                        Inc(target,"acid") % 3 == 0)
                        ApplyStat(new ContentId(EffectDefinition.AcidShellDebuff),target,a);
                    if(OwnerHas(target,"N09"))target.PowerCounters["stance"]=2;
                }else{
                    if(OwnerHas(target,"N09"))target.PowerCounters["stance"]=1;
                    if(OwnerHas(target,"N56")&&Ready(target,new ContentId("N56.dodge"),Abilities.Effects[new ContentId("N56.dodge")].Cooldown))EnemyPacket(target,a,prior.MinDamage.Multiply(GameNumber.Create(15,-1)));
                }
                Transition(target,prior,ResolveStats(_stats,target,_combat));
            }
            void FinishEnemyPowerAttack(ActorState a)
            {
                if(Abilities==null||a.Life!=ActorLifeState.Alive)return;
                var before=ResolveStats(_stats,a,_combat);
                if(OwnerHas(a,"A02"))a.PowerCounters["momentum"]=Math.Min(3,EC(a,"momentum")+1);
                if(OwnerHas(a,"N67")){var buffs=_combat.Effects.Where(e=>e.OwnerActorId==a.InstanceId&&e.DefinitionId.Value=="N67.fury").OrderBy(e=>e.InstanceId).ToArray();if(buffs.Length>=10)RemoveTimed(buffs[0]);ApplyStat(new ContentId("N67.fury"),a,a);}
                Transition(a,before,ResolveStats(_stats,a,_combat));
            }
            BasicAttackResult ProtectEnemy(ActorState a,BasicAttackResult attack)
            {
                var damage=attack.Damage.ResolvedDamage;
                damage=ReviewPowers.AbsorbCover(a,_scheduler.Now,damage);
                foreach(var key in new[]{"blood","heal","guard"}){var barrier=EA(a,key);a.PowerAmounts[key]=Absorb(ref damage,barrier);}
                if(OwnerHas(a,"N42")){var converted=attack.Damage.ResolvedDamage.Multiply(GameNumber.Create(1,-1));a.PowerAmounts["guard"]=EA(a,"guard").Add(converted);}
                if(OwnerHas(a,"N20")&&!damage.IsZero){var debt=damage.Multiply(GameNumber.Create(25,-2));var third=debt.Divide(GameNumber.FromInt64(3));damage=damage.Subtract(debt);for(int i=1;i<=3;i++){var due=_scheduler.Now.Add(SimDuration.FromSeconds(i));string key="debt."+due.Microseconds;if(!a.PowerAmounts.ContainsKey(key))EnemyTick(a,"N20",due);a.PowerAmounts[key]=EA(a,key).Add(i==3?debt.Subtract(third.Add(third)):third);}}
                var proposed=GameNumber.Max(GameNumber.Zero,a.Hp.Subtract(damage));
                var hp=EnemyPreventDeath(a,proposed);
                return new BasicAttackResult(true,attack.HitChance,new DamageResolution(attack.Damage.ResolvedDamage,proposed,hp,GameNumber.Max(GameNumber.Zero,a.Hp.Subtract(hp)),proposed.IsZero&&!hp.IsZero),attack.RolledDamage,attack.CriticalLevel);
            }
            GameNumber EnemyPreventDeath(ActorState a,GameNumber proposed)
            {
                var cutoff=a.MaxHp.Multiply(GameNumber.Create(2,-1));
                if(OwnerHas(a,"N21")&&EC(a,"deferral.used")==0&&a.Hp.CompareTo(cutoff)>=0&&proposed.CompareTo(cutoff)<0){a.PowerCounters["deferral.used"]=1;var due=_scheduler.Now.Add(SimDuration.FromSeconds(Tune("N21.grace_seconds").ToBoundedDouble()));a.PowerCounters["deferral.until"]=due.Microseconds;EnemyTick(a,"N21",due);}
                if(EC(a,"deferral.until")>_scheduler.Now.Microseconds&&proposed.IsZero){a.PowerCounters["deferral.fatal"]=1;return GameNumber.Min(a.Hp,GameNumber.One);}return proposed;
            }
            void EnemyHealing(ActorState a,GameNumber requested,GameNumber actual){if(Has("N79")&&EC(a,"N79.sealed")==0&&!actual.IsZero)a.PowerAmounts["N79.healed"]=EA(a,"N79.healed").Add(actual);if(OwnerHas(a,"N11"))a.PowerAmounts["heal"]=GameNumber.Min(a.MaxHp.Multiply(GameNumber.Create(1,-1)),EA(a,"heal").Add(GameNumber.Max(GameNumber.Zero,requested.Subtract(actual))));}
            void EnemyHeal(ActorState a,GameNumber requested){requested=ScaleEnemyHealing(a,requested);var previous=a.Hp;a.Hp=GameNumber.Min(a.MaxHp,a.Hp.Add(requested));a.RegenAnchorHp=a.Hp;a.RegenAnchorAt=_scheduler.Now;EnemyHealing(a,requested,a.Hp.Subtract(previous));}
            void EnemyPacket(ActorState source,ActorState target,GameNumber packet,bool ignoreBlock=false,bool deferred=false)
            {
                if(target.Life!=ActorLifeState.Alive)return;var damage=deferred?packet:ignoreBlock?Amplify(target,packet):Mitigate(source,target,packet,false);var previous=target.Hp;var proposed=GameNumber.Max(GameNumber.Zero,previous.Subtract(damage));
                if(target.IsHero){var hit=ProtectHero(target,new BasicAttackResult(true,1,new DamageResolution(damage,proposed,proposed,GameNumber.Min(previous,damage),false),packet),source:source);target.Hp=hit.Damage.FinalHp;}else target.Hp=EnemyPreventDeath(target,deferred?proposed:GameNumber.Max(GameNumber.Zero,previous.Subtract(ReviewPowers.AbsorbCover(target,_scheduler.Now,damage))));
                target.RegenAnchorHp=target.Hp;target.RegenAnchorAt=_scheduler.Now;if(previous.CompareTo(target.Hp)>0)RecordVital(new CombatVitalFact(target.InstanceId,previous.Subtract(target.Hp),false,target.IsHero,CombatEventOrigin.Periodic));
                if (target.IsHero && previous.CompareTo(target.Hp) > 0)
                    ReflectPetDamage(source, target, previous.Subtract(target.Hp));
                if(target.Hp.IsZero){if(target.IsHero){target.Life=ActorLifeState.Downed;ResolveDowning(target,_scheduler);EnemyKill(source,target);}else FinishEnemy(target);}
            }
            void EnemyStun(ActorState source,ActorState target,SimDuration duration)
            {
                StunActor(target,duration,source:source);
            }
            void ObserveEnemyBuffs(ActorState owner)
            {
                if (!OwnerHas(owner,"N16")) return;
                var buffs = _combat.Effects.Where(effect => effect.OwnerActorId == owner.InstanceId && Positive(effect)).ToArray();
                var feast = owner.PowerCounters.Where(entry => entry.Key.StartsWith("feast.",StringComparison.Ordinal) &&
                    entry.Value > _scheduler.Now.Microseconds).Select(entry => entry.Key).ToArray();
                int harvest = HarvestBonus(owner).IsZero ? 0 : 1;
                if (buffs.Length + feast.Length + harvest < 5) return;
                foreach (var buff in buffs) RemoveTimed(buff);
                foreach (var key in feast) owner.PowerCounters.Remove(key);
                owner.PowerCounters.Remove("harvest.until");
                owner.PowerAmounts.Remove("harvest");
                var hero = _combat.Actors.Find(actor => actor.IsHero);
                if (hero.Life == ActorLifeState.Alive) EnemyStun(owner,hero,SimDuration.FromSeconds(3));
            }
            void EnemyKill(ActorState a,ActorState victim)
            {
                if(a.IsHero)return;
                if(OwnerHas(a,"N21")&&EC(a,"deferral.until")>_scheduler.Now.Microseconds){a.PowerCounters["deferral.until"]=0;a.PowerCounters["deferral.fatal"]=0;EnemyHeal(a,a.MaxHp);}
                RefreshHarvest(a,victim);
                if (OwnerHas(a, "N64"))
                {
                    var before = ResolveStats(_stats, a, _combat);
                    var keys = a.PowerCounters.Keys.Where(k => k.StartsWith("feast.", StringComparison.Ordinal) &&
                        a.PowerCounters[k] > _scheduler.Now.Microseconds).ToArray();
                    if (keys.Length == 5) a.PowerCounters.Remove(keys.OrderBy(k => a.PowerCounters[k]).First());
                    var expiry = _scheduler.Now.Add(SimDuration.FromSeconds(30));
                    a.PowerCounters["feast." + _scheduler.Now.Microseconds] = expiry.Microseconds;
                    EnemyTick(a, "N64", expiry);
                    Transition(a, before, ResolveStats(_stats, a, _combat));
                }
            }
            void EnemyDeath(ActorState a,ActorState attacker)
            {
                if(a.IsHero||Abilities==null||attacker==null)return;
                foreach(var fury in _combat.Effects.Where(e=>e.OwnerActorId==a.InstanceId&&e.DefinitionId.Value=="N67.fury").ToArray())RemoveTimed(fury);
                a.PowerCounters["momentum"]=0;a.PowerCounters["aim"]=0;a.PowerAmounts["blood"]=a.PowerAmounts["heal"]=a.PowerAmounts["guard"]=GameNumber.Zero;
                a.PowerCounters.Remove(MoltWard.Counter);
                if(OwnerHas(a,"N13"))attacker.ScarCap=attacker.MaxHp.Subtract(attacker.MaxHp.Subtract(attacker.Hp).Multiply(GameNumber.Create(5,-1)));
                foreach(var power in EnemyPowerRules.TriggerPowers(Abilities,a,_scheduler.Now))foreach(var id in Abilities.Powers[power].EffectIds){var effect=Abilities.Effects[id];if(effect.Trigger==EffectTrigger.OnDeath&&effect.Operation==EffectOperation.DealDamage)EnemyPacket(a,attacker,ResolveStats(_stats,a,_combat).MaxDamage.Multiply(effect.Magnitude));}
            }
            void EnemyPowerTick(ScheduledEvent tick)
            {
                var a=Find(tick.Owner.Value);var hero=_combat.Actors.Find(x=>x.IsHero);if(a.Life!=ActorLifeState.Alive)return;
                if (a.SealedPassive.Value is "N06" or "N48" or "N17" &&
                    tick.DefinitionId.Value == "enemy." + a.SealedPassive.Value) return;
                string tickPower = tick.DefinitionId.Value switch
                {
                    "enemy.N06" => "N06", "enemy.N48" => "N48", "enemy.N17" => "N17", _ => null
                };
                if (tickPower != null && ReviewPowers.IsPowerBlocked(a,new ContentId(tickPower),_scheduler.Now))
                {
                    EnemyTick(a,tickPower,tick.Due.Add(SimDuration.FromSeconds(tickPower == "N06" ? 1 : tickPower == "N48" ? .5 : 5)));
                    return;
                }
                if (tick.DefinitionId.Value.StartsWith("enemy.N19.",StringComparison.Ordinal))
                {
                    if (ReviewPowers.IsPowerBlocked(a,new ContentId("N19"),_scheduler.Now)) return;
                    ReplayDebuff(a,hero,tick.DefinitionId.Value.Substring(10),tick);
                    return;
                }
                switch(tick.DefinitionId.Value){
                case "enemy.N06":var cost=a.Hp.Multiply(GameNumber.Create(5,-2));a.Hp=a.Hp.Subtract(cost);a.RegenAnchorHp=a.Hp;a.RegenAnchorAt=_scheduler.Now;a.PowerAmounts["blood"]=GameNumber.Min(a.MaxHp.Multiply(GameNumber.Create(5,-1)),EA(a,"blood").Add(a.MaxHp.Multiply(GameNumber.Create(2,-2))));EnemyTick(a,"N06",tick.Due.Add(SimDuration.FromSeconds(1)));break;
                case "enemy.N48":EnemyPacket(a,hero,a.MaxHp.Subtract(a.Hp).Multiply(GameNumber.Create(2,-2)));EnemyTick(a,"N48",tick.Due.Add(SimDuration.FromSeconds(.5)));break;
                case "enemy.N17":AddMoltWard(a,tick);break;
                case "enemy.N20":string key="debt."+tick.Due.Microseconds;var debt=EA(a,key);a.PowerAmounts.Remove(key);EnemyPacket(a,a,debt,ignoreBlock:true,deferred:true);break;
                case "enemy.N21":a.PowerCounters["deferral.until"]=0;if(EC(a,"deferral.fatal")!=0){a.Hp=GameNumber.Zero;FinishEnemy(a);}break;
                case "enemy.N40":if(EC(a,"bleed.left")>0){a.PowerCounters["bleed.left"]=EC(a,"bleed.left")-1;EnemyPacket(a,hero,EA(a,"bleed"),true);if(EC(a,"bleed.left")>0)EnemyTick(a,"N40",tick.Due.Add(SimDuration.FromSeconds(1)));}break;
                case "enemy.N19":break; // Retired one-shot echo.
                case "enemy.N37":break;
                case "enemy.N64":foreach(var k in a.PowerCounters.Keys.Where(k=>k.StartsWith("feast.",StringComparison.Ordinal)&&a.PowerCounters[k]<=_scheduler.Now.Microseconds).ToArray())a.PowerCounters.Remove(k);Transition(a,ResolveStats(_stats,a,_combat),ResolveStats(_stats,a,_combat));break;
                }
            }
        }
    }
}
