using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Domain;
namespace IBM.Application
{
    public static class EnemyPowerRules
    {
        public static IReadOnlyList<ContentId> Powers(ContentCatalog catalog,ActorState actor)=>catalog.Enemies[actor.DefinitionId].PowerIds.Concat(actor.ExtraPowers).Distinct().OrderBy(x=>x).ToArray();
        public static IReadOnlyList<ContentId> ActivePowers(ContentCatalog catalog, ActorState actor) =>
            Powers(catalog, actor).Where(power => power != actor.SealedPassive).ToArray();
        public static ContentId[] Roll(ContentCatalog catalog,EnemyDefinition enemy,IRandomStream random){var pool=catalog.Powers.Keys.Where(p=>!ReviewPowers.IsHeroOnly(p)&&!enemy.PowerIds.Contains(p)).OrderBy(p=>p).ToList();var result=new ContentId[2];for(int i=0;i<2;i++){int index=(int)random.NextBounded((uint)pool.Count);result[i]=pool[index];pool.RemoveAt(index);}return result;}
        public static void ValidateRoll(ContentCatalog catalog,ContentId enemy,IReadOnlyList<ContentId> powers){if(!catalog.Enemies.ContainsKey(enemy)||powers==null||powers.Count!=2||powers.Distinct().Count()!=2||powers.Any(p=>!catalog.Powers.ContainsKey(p)||ReviewPowers.IsHeroOnly(p)||catalog.Enemies[enemy].PowerIds.Contains(p)))throw new InvalidOperationException("Invalid saved boss Power roll.");}
        public static void Record(ContentCatalog catalog,RunState run,CombatState combat)
        {
            foreach(var actor in combat.Actors)if(!actor.IsHero&&actor.ExtraPowers.Length>0){ValidateRoll(catalog,actor.DefinitionId,actor.ExtraPowers);if(run.BossPowerRolls.TryGetValue(actor.DefinitionId,out var fixedRoll)&&!fixedRoll.SequenceEqual(actor.ExtraPowers))throw new InvalidOperationException("Boss powers changed within a run.");run.BossPowerRolls[actor.DefinitionId]=(ContentId[])actor.ExtraPowers.Clone();}
        }
        public static IReadOnlyList<ContentId> HitEffects(ContentCatalog catalog,ActorState actor)=>catalog.Enemies[actor.DefinitionId].OnHitEffects.Concat(ActivePowers(catalog,actor).SelectMany(p=>catalog.Powers[p].EffectIds).Where(e=>catalog.Effects[e].Trigger==EffectTrigger.OnHit)).Distinct().ToArray();
        public static IReadOnlyList<ContentId> Passives(ContentCatalog catalog,ActorState actor)=>catalog.Enemies[actor.DefinitionId].PassiveEffects.Concat(ActivePowers(catalog,actor).SelectMany(p=>catalog.Powers[p].EffectIds).Where(e=>catalog.Effects[e].Trigger==EffectTrigger.Passive&&catalog.Effects[e].Operation==EffectOperation.ModifyStat)).Distinct().ToArray();
    }
}
