using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Domain;
namespace IBM.Application
{
    public sealed class CatalogEnemyStatsProvider:ICombatStatsProvider,ICombatStateStatsProvider
    {
        readonly ContentCatalog content;readonly BalanceCatalog balance;
        public CatalogEnemyStatsProvider(ContentCatalog content,BalanceCatalog balance){this.content=content;this.balance=balance;}
        public DerivedStats Resolve(ActorState actor)=>Resolve(actor,null);
        public DerivedStats Resolve(ActorState actor,CombatState combat)
        {
            var enemy=content.Enemies[actor.DefinitionId];
            if(!enemy.Primary.HasValue)return Scale(actor,new DerivedStats(enemy.MinDamage,enemy.MaxDamage,enemy.MaxHp,GameNumber.Zero,GameNumber.One,GameNumber.One,GameNumber.Zero,1000000d/enemy.AttackInterval.Microseconds));
            return Scale(actor,Resolver(actor,combat).ResolveDerived());
        }
        public PrimaryAttributes? ResolvePrimary(ActorState actor,CombatState combat)
        {
            if(!content.Enemies[actor.DefinitionId].Primary.HasValue)return null;
            var resolver = Resolver(actor, combat);
            var factor = GameNumber.FromInt64(EndlessProgression.IsBoss(actor) ? 2 : content.Enemies[actor.DefinitionId].CombatMultiplier);
            return new PrimaryAttributes(
                resolver.Resolve(CombatStat.Strength).Multiply(factor),
                resolver.Resolve(CombatStat.Vitality).Multiply(factor),
                resolver.Resolve(CombatStat.Agility).Multiply(factor),
                resolver.Resolve(CombatStat.Dexterity).Multiply(factor));
        }
        CombatStatResolver Resolver(ActorState actor,CombatState combat)
        {
            var enemy=content.Enemies[actor.DefinitionId];
            var mods=new List<StatModifier>();double frequency=1;var powers=EnemyPowerRules.ActivePowers(content,actor);
            bool Has(string id)=>powers.Contains(new ContentId(id));
            long Count(string key)=>actor.PowerCounters.TryGetValue(key,out var n)?n:0;
            var ratio=actor.MaxHp.IsZero?GameNumber.One:actor.Hp.Divide(actor.MaxHp);
            var passives=EnemyPowerRules.Passives(content,actor);
            foreach(var id in passives)
            {
                if(id==actor.SealedPassive)continue;
                var effect=content.Effects[id];
                if(effect.Basis==EffectBasis.AttackFrequency){frequency*=effect.Magnitude.ToBoundedDouble();continue;}
                var magnitude=effect.Magnitude;
                if(effect.Basis==EffectBasis.PrimaryMissingHp){var hero=combat?.Actors.Find(a=>a.IsHero);var missing=hero==null?GameNumber.Zero:GameNumber.One.Subtract(hero.Hp.Divide(hero.MaxHp));magnitude=GameNumber.One.Add(magnitude.Multiply(missing));}
                mods.Add(new StatModifier(effect.StatTarget,effect.StatKind,magnitude,effect.SourceStat));
            }
            foreach(var power in powers)foreach(var id in content.Powers[power].EffectIds)
            {
                var effect=content.Effects[id];if(effect.Operation!=EffectOperation.BalancePrimaries)continue;
                var p=enemy.Primary.Value;var values=new[]{p.Strength,p.Vitality,p.Agility,p.Dexterity};var order=new[]{0,1,2,3};Array.Sort(order,(a,b)=>values[a]==values[b]?a.CompareTo(b):values[a].CompareTo(values[b]));mods.Add(new StatModifier((CombatStat)order[0],StatModifierKind.Flat,values[order[1]].Multiply(effect.Magnitude)));
            }
            if(Has("N32")){mods.Add(new StatModifier(CombatStat.Block,StatModifierKind.Multiplier,GameNumber.One.Add(ratio)));frequency*=1+(1-ratio.ToBoundedDouble())*balance.Require(new ContentId("power.tune.N32.frequency"),BalanceValueKind.Number).Number.ToBoundedDouble();}
            if(Has("N47")){mods.Add(new StatModifier(CombatStat.Strength,StatModifierKind.Multiplier,GameNumber.One.Add(ratio.Multiply(GameNumber.FromInt64(4)))));mods.Add(new StatModifier(CombatStat.Agility,StatModifierKind.Multiplier,GameNumber.One.Add(GameNumber.One.Subtract(ratio).Multiply(GameNumber.FromInt64(4)))));}
            if(Has("N64")){int charges=actor.PowerCounters.Count(x=>x.Key.StartsWith("feast.",StringComparison.Ordinal)&&x.Value>(combat?.Time.Microseconds??0));mods.Add(new StatModifier(CombatStat.Vitality,StatModifierKind.Flat,enemy.Primary.Value.Vitality.Multiply(GameNumber.Create(15*charges,-2))));}
            if(Has("A02"))frequency*=1+.15*Count("momentum");
            if(Has("A03"))mods.Add(new StatModifier(CombatStat.Accuracy,StatModifierKind.Multiplier,GameNumber.One.Add(GameNumber.Create(Count("aim")*5,-1))));
            if(Has("N09")&&Count("stance")!=0)mods.Add(new StatModifier(Count("stance")==1?CombatStat.Block:CombatStat.Evasion,StatModifierKind.Multiplier,GameNumber.FromInt64(5)));
            int furyCharges=0, deftHandCharges=0;
            if(combat!=null)foreach(var active in combat.Effects)
            {
                if(active.OwnerActorId!=actor.InstanceId)continue;var effect=content.Effects[active.DefinitionId];if(effect.Operation!=EffectOperation.ModifyStat)continue;
                if(effect.Basis is EffectBasis.BlockAbsorption or EffectBasis.IncomingDamage)continue;
                if(effect.Id.Value=="N67.fury"){furyCharges+=active.Stacks;continue;}
                if(effect.Id.Value==EffectDefinition.DeftHandBuff){deftHandCharges+=active.Stacks;continue;}
                if(effect.Basis==EffectBasis.AttackFrequency){frequency*=effect.Magnitude.ToBoundedDouble();continue;}
                if (effect.Id.Value == EffectDefinition.KineticStrikeBuff)
                    mods.Add(new StatModifier(effect.StatTarget, effect.StatKind, effect.AdditiveMultiplier(active.Stacks)));
                else
                    for (int i = 0; i < active.Stacks; i++) mods.Add(effect.AuthoredModifier);
            }
            if(furyCharges>0)mods.Add(new StatModifier(CombatStat.Strength,StatModifierKind.Multiplier,GameNumber.One.Add(content.Effects[new ContentId("N67.fury")].Magnitude.Subtract(GameNumber.One).Multiply(GameNumber.FromInt64(furyCharges)))));
            if(deftHandCharges>0)
            {
                var effect=content.Effects[new ContentId(EffectDefinition.DeftHandBuff)];
                mods.Add(new StatModifier(effect.StatTarget,effect.StatKind,
                    effect.AdditiveMultiplier(Math.Min(deftHandCharges,EffectDefinition.DeftHandStackLimit))));
            }
            return new CombatStatResolver(enemy.Primary.Value,balance,mods,attackRateFactor:frequency);
        }
        DerivedStats Scale(ActorState actor,DerivedStats stats)
        {
            var enemy = content.Enemies[actor.DefinitionId];
            var campaignId = string.IsNullOrEmpty(enemy.SeasonalSource.Value) ? enemy.Id : enemy.SeasonalSource;
            stats = EndlessContent.Campaign(campaignId, stats, balance);
            if (enemy.CombatMultiplier > 1) return ScaleAll(stats, enemy.CombatMultiplier);
            if (!EndlessContent.IsEnemy(enemy.Id)) return stats;
            if(actor.EndlessLevel<1||actor.EndlessLevel>EndlessContent.MaxLevel)throw new InvalidOperationException("Invalid endless actor depth.");
            int tier=(actor.EndlessLevel-1)/10;
            var scaled = EndlessContent.Scale(stats,enemy.HpScale.Multiply(EndlessContent.Power(EndlessContent.Tune(balance,"hp.step",2),tier)),enemy.DamageScale.Multiply(EndlessContent.Power(EndlessContent.Tune(balance,"damage.step",14,-1),tier)));
            if (!EndlessProgression.IsBoss(actor)) return scaled;

            return ScaleAll(scaled, 2);
        }

        static DerivedStats ScaleAll(DerivedStats stats, int multiplier)
        {
            var factor = GameNumber.FromInt64(multiplier);
            return new DerivedStats(stats.MinDamage.Multiply(factor), stats.MaxDamage.Multiply(factor), stats.MaxHp.Multiply(factor),
                stats.Block.Multiply(factor), stats.Accuracy.Multiply(factor), stats.Evasion.Multiply(factor),
                stats.RegenPerSecond.Multiply(factor), stats.AttacksPerSecond * multiplier);
        }
    }
}
