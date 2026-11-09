using System;

namespace IBM.Domain
{
    public readonly struct BasicAttackResult
    {
        public bool Hit { get; }
        public double HitChance { get; }
        public GameNumber RolledDamage { get; }
        public DamageResolution Damage { get; }
        public BasicAttackResult(bool hit, double hitChance, DamageResolution damage, GameNumber rolledDamage = default)
        { Hit = hit; HitChance = hitChance; Damage = damage; RolledDamage = rolledDamage; }
    }

    // One ordinary direct attack. Target selection, stat snapshots, Crit and triggered effects
    // are explicit caller responsibilities so they cannot silently alter this RNG order.
    public static class BasicAttackResolver
    {
        public static BasicAttackResult Resolve(DerivedStats attacker, DerivedStats target, GameNumber targetHp,
            GameNumber effectiveBlock, IRandomStream random, BalanceCatalog balance,
            Func<DamageResolution, GameNumber?> fatalPrevention = null,
            Func<GameNumber, GameNumber, (GameNumber damage, GameNumber block)> adjustRoll = null)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            double chance = CombatMath.HitChance(attacker, target, balance);
            if (random.NextUnitDouble() >= chance)
                return new BasicAttackResult(false, chance, default);
            return ResolveHit(chance, attacker, target, targetHp, effectiveBlock, random, balance, false, fatalPrevention, adjustRoll:adjustRoll);
        }

        public static BasicAttackResult ResolveHit(double chance, DerivedStats attacker, DerivedStats target,
            GameNumber targetHp, GameNumber effectiveBlock, IRandomStream random, BalanceCatalog balance,
            bool rollTwice, Func<DamageResolution, GameNumber?> fatalPrevention = null, bool maximumRoll = false, GameNumber bonus = default,
            Func<GameNumber, GameNumber, (GameNumber damage, GameNumber block)> adjustRoll = null)
        {
            var roll = maximumRoll ? attacker.MaxDamage : CombatMath.RollDamage(attacker, random);
            if (rollTwice && !maximumRoll) roll = GameNumber.Max(roll, CombatMath.RollDamage(attacker, random));
            var outgoing = roll.Add(bonus);
            if (adjustRoll != null) (outgoing, effectiveBlock) = adjustRoll(roll, effectiveBlock);
            var damage = CombatMath.ResolveDamage(outgoing, effectiveBlock,
                targetHp, target.MaxHp, balance, fatalPrevention);
            return new BasicAttackResult(true, chance, damage, outgoing);
        }
    }
}
