using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Domain;

namespace IBM.Application
{
    public interface ICombatAttackModifierPolicy
    {
        ulong ReplaceTarget(ActorState attacker, ulong selectedTargetId, IRandomStream random);
        GameNumber ModifyBlock(ActorState attacker, ActorState target,
            GameNumber effectiveBlock, IRandomStream random);
    }

    // Power ID, then effect order. Independent bypass successes multiply remaining Block;
    // the first successful redirect wins. RNG draws stop after a successful redirect.
    public sealed class CatalogAttackModifierPolicy : ICombatAttackModifierPolicy
    {
        private readonly List<EffectDefinition> _redirect = new List<EffectDefinition>();
        private readonly List<EffectDefinition> _ignoreBlock = new List<EffectDefinition>();

        private readonly ContentCatalog _content;
        private readonly HashSet<ContentId> _owned;
        public ContentCatalog Content => _content;
        public bool Owns(string id) => _owned.Contains(new ContentId(id));
        public IReadOnlyList<ContentId> HeroPassiveEffects(){var result=new List<ContentId>();foreach(var p in _owned)foreach(var id in _content.Powers[p].EffectIds){var effect=_content.Effects[id];if(effect.Trigger==EffectTrigger.Passive&&effect.Operation==EffectOperation.ModifyStat)result.Add(id);}result.Sort();return result;}
        public bool HasStance {get;}
        public bool HasRhythm {get;}
        public bool HasExcessPierce {get;}
        public bool HasDodgeStrike {get;}
        public bool HasAcid {get;}
        public bool HasPrecision {get;}
        public bool HasSilence { get; }
        public bool HasGuardBarrier { get; }
        public bool HasHarvest { get; }
        public IReadOnlyList<ContentId> EnemyOnHit(ActorState enemy) => EnemyPowerRules.HitEffects(_content,enemy);
        public bool HasSeal { get; }
        public void ObserveSealHit(ActorState target)
        {
            if (!HasSeal || target.SealHits >= 5) return;
            var passives = EnemyPowerRules.Passives(_content,target);
            if (passives.Count < 2) return;
            if (++target.SealHits == 5) target.SealedPassive = passives[0];
        }

        public EffectDefinition Breach { get; }
        public GameNumber CoverLimit { get; }
        public GameNumber HunterFraction { get; }
        public bool HasMomentum { get; }
        public bool HasAim { get; }
        public double HeavySwingDelay { get; }
        public bool RollDamageTwice { get; }
        public int MirrorHitThreshold { get; }

        public CatalogAttackModifierPolicy(ContentCatalog catalog, RunState run)
        {
            if (catalog == null || run == null) throw new ArgumentNullException("Catalog and run are required.");
            _content = catalog;
            _owned = new HashSet<ContentId>(run.OwnedPowers);
            HasStance = run.OwnedPowers.Contains(new ContentId("N09"));
            HasRhythm = run.OwnedPowers.Contains(new ContentId("N12"));
            HasExcessPierce = run.OwnedPowers.Contains(new ContentId("N44"));
            HasDodgeStrike = run.OwnedPowers.Contains(new ContentId("N56"));
            HasAcid = run.OwnedPowers.Contains(new ContentId("N57"));
            HasPrecision = run.OwnedPowers.Contains(new ContentId("N60"));
            HasSilence = run.OwnedPowers.Contains(new ContentId("N30"));
            HasGuardBarrier = run.OwnedPowers.Contains(new ContentId("N42"));
            HasHarvest = run.OwnedPowers.Contains(new ContentId("N28"));
            HasSeal = run.OwnedPowers.Contains(new ContentId("N59"));
            var ids = new List<ContentId>(run.OwnedPowers);
            ids.Sort();
            foreach (var id in ids)
            {
                if (!catalog.Powers.TryGetValue(id, out var power))
                    throw new InvalidOperationException("Unknown owned Power: " + id);
                if (id.Value == "A02") HasMomentum = true;
                if (id.Value == "A03") HasAim = true;
                foreach (var effectId in power.EffectIds)
                {
                    var effect = catalog.Effects[effectId];
                    if (effectId.Value == "N02.breach") Breach = effect;
                    if (effect.Operation == EffectOperation.Cover) CoverLimit = effect.Magnitude;
                    if (effect.Operation == EffectOperation.HunterMark) HunterFraction = effect.Magnitude;
                    if (effect.Operation == EffectOperation.HeavySwing) HeavySwingDelay = effect.Magnitude.ToBoundedDouble();
                    if (effect.Operation == EffectOperation.RollDamageTwice) RollDamageTwice = true;
                    if (effect.Operation == EffectOperation.ChargedRedirect)
                        MirrorHitThreshold = checked((int)effect.Magnitude.ToBoundedDouble());
                    if (effect.Operation == EffectOperation.RedirectAttack)
                    {
                        if (effect.Trigger != EffectTrigger.OnIncomingAttack)
                            throw new NotSupportedException("Incoming-attack replacement has the wrong trigger.");
                        _redirect.Add(effect);
                    }
                    if (effect.Operation == EffectOperation.IgnoreBlock)
                    {
                        if (effect.Trigger != EffectTrigger.OnAttack ||
                            effect.Magnitude.CompareTo(GameNumber.Zero) < 0 ||
                            effect.Magnitude.CompareTo(GameNumber.One) > 0)
                            throw new NotSupportedException("Block bypass needs an authored OnAttack ratio effect.");
                        _ignoreBlock.Add(effect);
                    }
                }
            }
        }

        public ulong ReplaceTarget(ActorState attacker, ulong selectedTargetId, IRandomStream random)
        {
            if (attacker == null || random == null) throw new ArgumentNullException();
            if(!attacker.IsHero&&EnemyPowerRules.Powers(_content,attacker).Contains(new ContentId("N58")))return selectedTargetId;
            if (!attacker.IsHero)
                foreach (var effect in _redirect)
                    if (Proc(effect, random, .95d)) return attacker.InstanceId;
            return selectedTargetId;
        }

        public GameNumber ModifyBlock(ActorState attacker, ActorState target,
            GameNumber effectiveBlock, IRandomStream random)
        {
            if (attacker == null || target == null || random == null) throw new ArgumentNullException();
            if (!attacker.IsHero && target.IsHero)
            {
                foreach (var powerId in EnemyPowerRules.Powers(_content,attacker))
                    foreach (var id in _content.Powers[powerId].EffectIds)
                    { var effect = _content.Effects[id]; if (effect.Operation == EffectOperation.IgnoreBlock && Proc(effect, random)) effectiveBlock = ApplyBypass(effectiveBlock,effect); }
                return effectiveBlock;
            }
            if (!attacker.IsHero || target.IsHero) return effectiveBlock;
            foreach (var effect in _ignoreBlock)
                if (Proc(effect, random))
                    effectiveBlock = ApplyBypass(effectiveBlock,effect);
            return effectiveBlock;
        }

        static GameNumber ApplyBypass(GameNumber block,EffectDefinition effect)=>block.Multiply(GameNumber.One.Subtract(effect.Magnitude));

        // Exact expectation over independent proc outcomes; never draw or advance gameplay RNG.
        // Average the actual damage reduction, not the Block rating (the mitigation curve is nonlinear).
        public double PreviewReduction(GameNumber block,BalanceCatalog balance)
        {
            return Expected(0,block,balance);
        }
        double Expected(int index,GameNumber block,BalanceCatalog balance)
        {
            if(index==_ignoreBlock.Count)return CombatMath.PreviewBlockReduction(block,balance);
            var effect=_ignoreBlock[index];double p=effect.Probability;
            double miss=p<1?(1-p)*Expected(index+1,block,balance):0;
            return miss+(p>0?p*Expected(index+1,ApplyBypass(block,effect),balance):0);
        }

        private static bool Proc(EffectDefinition effect, IRandomStream random, double cap=1d) =>
            effect.Probability >= 1d && cap >= 1d || effect.Probability > 0d &&
            random.NextUnitDouble() < Math.Min(effect.Probability,cap);
    }
}
