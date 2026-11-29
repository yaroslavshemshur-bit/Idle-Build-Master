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

    // Power ID, then effect order. Independent bypass successes multiply the remaining absorption;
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
        public IReadOnlyList<ContentId> EnemyOnHit(ActorState enemy) => EnemyPowerRules.HitEffects(_content,enemy);
        public bool HasSeal { get; }
        public void ObserveSealHit(ActorState target)
        {
            if (!HasSeal || target.SealHits >= 5) return;
            var powers = EnemyPowerRules.Powers(_content,target);
            if (powers.Count < 2) return;
            if (++target.SealHits == 5 && !MoltWard.Consume(target)) target.SealedPassive = powers[0];
            if (target.SealHits == 5 && string.IsNullOrEmpty(target.SealedPassive.Value)) target.SealHits = 0;
        }

        public EffectDefinition Breach { get; }
        public GameNumber HunterFraction { get; }
        public bool HasMomentum { get; }
        public bool HasAim { get; }
        public bool HasHeavySwing { get; }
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
                    if (effect.Operation == EffectOperation.HunterMark) HunterFraction = effect.Magnitude;
                    if (effect.Operation == EffectOperation.HeavySwing) HasHeavySwing = true;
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

        public ulong ReplaceTarget(ActorState attacker, ulong selectedTargetId, IRandomStream random) =>
            ReplaceTarget(attacker,selectedTargetId,random,default);

        internal ulong ReplaceTarget(ActorState attacker, ulong selectedTargetId, IRandomStream random, SimTime now)
        {
            if (attacker == null || random == null) throw new ArgumentNullException();
            if(!attacker.IsHero&&EnemyPowerRules.TriggerPowers(_content,attacker,now).Contains(new ContentId("N58")))return selectedTargetId;
            if (!attacker.IsHero)
                foreach (var effect in _redirect)
                    if (Proc(effect, random, .95d)) return attacker.InstanceId;
            return selectedTargetId;
        }

        public GameNumber ModifyBlock(ActorState attacker, ActorState target,
            GameNumber effectiveBlock, IRandomStream random) => ModifyBlock(attacker,target,effectiveBlock,random,default);

        internal GameNumber ModifyBlock(ActorState attacker, ActorState target,GameNumber effectiveBlock,IRandomStream random,SimTime now)
        {
            if (attacker == null || target == null || random == null) throw new ArgumentNullException();
            var rating = effectiveBlock;
            var remaining = GameNumber.One;
            if (!attacker.IsHero && target.IsHero)
            {
                foreach (var powerId in EnemyPowerRules.TriggerPowers(_content,attacker,now))
                    foreach (var id in _content.Powers[powerId].EffectIds)
                    {
                        var effect = _content.Effects[id];
                        if (effect.Operation == EffectOperation.IgnoreBlock && Proc(effect, random))
                            ApplyBypass(effect, ref rating, ref remaining);
                    }
            }
            else if (attacker.IsHero && !target.IsHero)
                foreach (var effect in _ignoreBlock)
                    if (Proc(effect, random)) ApplyBypass(effect, ref rating, ref remaining);
            return CombatMath.PierceBlock(rating, GameNumber.One.Subtract(remaining), _content.Balance);
        }

        private static void ApplyBypass(EffectDefinition effect, ref GameNumber block, ref GameNumber remaining)
        {
            var factor = GameNumber.One.Subtract(effect.Magnitude);
            if (effect.Basis == EffectBasis.BlockAbsorption) remaining = remaining.Multiply(factor);
            else block = block.Multiply(factor);
        }

        internal static GameNumber HeavyPierce => GameNumber.Create(13, -2);
        internal static GameNumber KeenEdgePierce => GameNumber.Create(9, -2);
        internal static GameNumber ExcessPierce(GameNumber accuracy, GameNumber evasion, BalanceCatalog balance)
        {
            var cap = balance.Require(new ContentId("combat.hit.max"), BalanceValueKind.Number).Number;
            if (accuracy.CompareRatioTo(evasion, cap) <= 0) return GameNumber.Zero;
            var limit = GameNumber.Create(15, -2);
            var slope = balance.Require(new ContentId("power.tune.N44.penetration_slope"), BalanceValueKind.Number).Number;
            return accuracy.CompareRatioTo(evasion, cap.Add(limit.Divide(slope))) >= 0 ? limit :
                accuracy.Divide(evasion).Subtract(cap).Multiply(slope);
        }

        internal static GameNumber TimedBlock(ContentCatalog catalog, CombatState combat, ActorState actor, GameNumber block, BalanceCatalog balance)
        {
            if (catalog == null || block.IsZero) return block;
            bool acidApplied = false;
            foreach (var active in combat.Effects)
            {
                if (active.OwnerActorId != actor.InstanceId || active.ExpiresAt.CompareTo(combat.Time) <= 0) continue;
                var effect = catalog.Effects[active.DefinitionId];
                if (effect.Basis != EffectBasis.BlockAbsorption) continue;
                int stacks = active.Stacks;
                if (active.DefinitionId.Value == EffectDefinition.AcidShellDebuff)
                {
                    if (acidApplied || stacks == 0) continue;
                    acidApplied = true;
                    stacks = 1;
                }
                for (int i = 0; i < stacks; i++)
                    block = CombatMath.PierceBlock(block, GameNumber.One.Subtract(effect.Magnitude), balance);
            }
            return block;
        }

        internal static GameNumber AmplifyIncoming(ContentCatalog catalog, CombatState combat, ActorState actor, GameNumber damage)
        {
            if (catalog == null || damage.IsZero) return damage;
            foreach (var active in combat.Effects)
            {
                if (active.OwnerActorId != actor.InstanceId || active.ExpiresAt.CompareTo(combat.Time) <= 0) continue;
                var effect = catalog.Effects[active.DefinitionId];
                if (effect.Basis != EffectBasis.IncomingDamage) continue;
                for (int i = 0; i < active.Stacks; i++) damage = damage.Multiply(effect.Magnitude);
            }
            return damage;
        }

        // Exact expectation over independent proc outcomes; never draw or advance gameplay RNG.
        // Average the actual damage reduction, not the Block rating (the mitigation curve is nonlinear).
        public double PreviewReduction(GameNumber block,BalanceCatalog balance, Func<GameNumber,GameNumber> applyTimed = null)
        {
            return Expected(0,block,GameNumber.One,balance,applyTimed);
        }

        private double Expected(int index, GameNumber block, GameNumber remaining, BalanceCatalog balance, Func<GameNumber,GameNumber> applyTimed)
        {
            if (index == _ignoreBlock.Count)
            {
                var adjusted = CombatMath.PierceBlock(block,GameNumber.One.Subtract(remaining),balance);
                return CombatMath.PreviewBlockReduction(applyTimed == null ? adjusted : applyTimed(adjusted),balance);
            }
            var effect = _ignoreBlock[index];
            double probability = effect.Probability;
            double miss = probability < 1 ? (1-probability)*Expected(index+1,block,remaining,balance,applyTimed) : 0;
            ApplyBypass(effect,ref block,ref remaining);
            return miss + (probability > 0 ? probability*Expected(index+1,block,remaining,balance,applyTimed) : 0);
        }

        private static bool Proc(EffectDefinition effect, IRandomStream random, double cap=1d) =>
            effect.Probability >= 1d && cap >= 1d || effect.Probability > 0d &&
            random.NextUnitDouble() < Math.Min(effect.Probability,cap);
    }
}
