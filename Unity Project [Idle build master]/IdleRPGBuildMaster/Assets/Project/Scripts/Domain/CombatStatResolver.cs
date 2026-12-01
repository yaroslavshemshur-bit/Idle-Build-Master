using System;
using System.Collections.Generic;

namespace IBM.Domain
{
    public enum CombatStat
    {
        Strength, Vitality, Agility, Dexterity,
        MinDamage, MaxDamage, MaxHp, Block, Accuracy, Evasion,
        AttackSpeedRating, RegenPerSecond, AttackFrequency, ExperienceMultiplier,
        CriticalChance, CriticalDamage, PetDamageReduction
    }

    public enum StatModifierKind { Flat, Multiplier, Conversion, ReplaceMinimum }

    public readonly struct StatModifier
    {
        public CombatStat Target { get; }
        public StatModifierKind Kind { get; }
        public GameNumber Amount { get; }
        public CombatStat Source { get; }

        public StatModifier(CombatStat target, StatModifierKind kind, GameNumber amount, CombatStat source = default)
        {
            if (!Enum.IsDefined(typeof(CombatStat), target) || !Enum.IsDefined(typeof(StatModifierKind), kind) ||
                !Enum.IsDefined(typeof(CombatStat), source)) throw new ArgumentOutOfRangeException();
            Target = target; Kind = kind; Amount = amount; Source = source;
        }
    }

    // One chain per stat, reused across snapshots of the same provider. Each intermediate
    // value includes GameNumber's rounding for that exact multiplication.
    public sealed class StatMultiplierCache
    {
        private sealed class Chain
        {
            public GameNumber Input;
            public readonly List<(GameNumber factor, GameNumber value)> Steps = new List<(GameNumber, GameNumber)>();
        }

        private readonly Chain[] chains = new Chain[(int)CombatStat.PetDamageReduction + 1];

        internal GameNumber Apply(CombatStat stat, GameNumber input, List<StatModifier> modifiers)
        {
            lock (chains) return ApplyLocked(stat, input, modifiers);
        }

        private GameNumber ApplyLocked(CombatStat stat, GameNumber input, List<StatModifier> modifiers)
        {
            var chain = chains[(int)stat] ??= new Chain();
            if (chain.Input != input)
            {
                chain.Input = input;
                chain.Steps.Clear();
            }
            int index = 0;
            var value = input;
            foreach (var modifier in modifiers)
            {
                if (modifier.Target != stat || modifier.Kind != StatModifierKind.Multiplier) continue;
                if (index < chain.Steps.Count && chain.Steps[index].factor != modifier.Amount)
                    chain.Steps.RemoveRange(index, chain.Steps.Count - index);
                if (index == chain.Steps.Count)
                    chain.Steps.Add((modifier.Amount, value.Multiply(modifier.Amount)));
                value = chain.Steps[index++].value;
            }
            return value;
        }
    }

    // Resolves source stats completely before adding conversions to a target's pre-multiplier value.
    // A cycle in either a baseline dependency or an authored conversion is rejected at the entry point.
    public sealed class CombatStatResolver
    {
        private readonly StatMultiplierCache _multipliers;
        private readonly double _attackRateFactor;
        private readonly PrimaryAttributes _primary;
        private readonly BalanceCatalog _balance;
        private readonly string _minDamageBaseKey;
        private readonly GameNumber _minDamageAgilityFactor;
        private readonly List<StatModifier> _modifiers;
        private readonly Dictionary<CombatStat, GameNumber> _resolved = new Dictionary<CombatStat, GameNumber>();
        private readonly HashSet<CombatStat> _visiting = new HashSet<CombatStat>();

        public CombatStatResolver(PrimaryAttributes primary, BalanceCatalog balance, IEnumerable<StatModifier> modifiers, StatMultiplierCache multipliers = null, double attackRateFactor = 1, bool hero = false)
        {
            _attackRateFactor = attackRateFactor;
            _multipliers = multipliers;
            _primary = primary;
            _balance = balance ?? throw new ArgumentNullException(nameof(balance));
            _minDamageBaseKey = hero && balance.Contains(new ContentId("combat.hero.min_damage.base"))
                ? "hero.min_damage.base" : "min_damage.base";
            const string agilityFactorKey = "combat.hero.min_damage.agi_factor";
            if (hero && balance.Contains(new ContentId(agilityFactorKey)))
                _minDamageAgilityFactor = N(agilityFactorKey);
            _modifiers = modifiers == null ? new List<StatModifier>() : new List<StatModifier>(modifiers);
        }

        public GameNumber Resolve(CombatStat stat)
        {
            if (!Enum.IsDefined(typeof(CombatStat), stat)) throw new ArgumentOutOfRangeException(nameof(stat));
            if (_resolved.TryGetValue(stat, out var value)) return value;
            if (!_visiting.Add(stat)) throw new InvalidOperationException("Combat stat dependency cycle at " + stat + ".");
            try
            {
                value = Baseline(stat);
                foreach (var modifier in _modifiers)
                    if (modifier.Target == stat && modifier.Kind == StatModifierKind.Flat)
                        value = value.Add(modifier.Amount);
                foreach (var modifier in _modifiers)
                    if (modifier.Target == stat && modifier.Kind == StatModifierKind.Conversion)
                        value = value.Add(Resolve(modifier.Source).Multiply(modifier.Amount));
                if (_multipliers != null)
                    value = _multipliers.Apply(stat, value, _modifiers);
                else
                    foreach (var modifier in _modifiers)
                        if (modifier.Target == stat && modifier.Kind == StatModifierKind.Multiplier)
                            value = value.Multiply(modifier.Amount);
                _resolved.Add(stat, value);
                return value;
            }
            finally { _visiting.Remove(stat); }
        }

        public DerivedStats ResolveDerived()
        {
            var rating = GameNumber.Max(GameNumber.Zero, Resolve(CombatStat.AttackSpeedRating));
            double rate = rating.IsZero ? 0d : N("combat.attack_speed.rating_scale").Multiply(rating).Log2();
            rate = Math.Max(0d, rate) * _attackRateFactor + Resolve(CombatStat.AttackFrequency).ToBoundedDouble();
            if (double.IsNaN(rate) || double.IsInfinity(rate)) throw new InvalidOperationException("Attack speed cannot be represented.");
            // The ordinary maximum still depends on the ordinary minimum (including its conversions).
            // Replace the bounds only after both ordinary values and the final source stats are available.
            var minimum = Resolve(CombatStat.MinDamage);
            var maximum = Resolve(CombatStat.MaxDamage);
            GameNumber? replacement = null;
            foreach (var modifier in _modifiers)
            {
                if (modifier.Kind != StatModifierKind.ReplaceMinimum) continue;
                var source = Resolve(modifier.Source);
                replacement = replacement.HasValue ? GameNumber.Max(replacement.Value, source) : source;
            }
            if (replacement.HasValue)
            {
                minimum = replacement.Value;
                maximum = GameNumber.Max(maximum, minimum);
            }
            return new DerivedStats(minimum, maximum,
                Resolve(CombatStat.MaxHp), Resolve(CombatStat.Block), Resolve(CombatStat.Accuracy),
                Resolve(CombatStat.Evasion), Resolve(CombatStat.RegenPerSecond), rate,
                Resolve(CombatStat.CriticalChance), Resolve(CombatStat.CriticalDamage), Resolve(CombatStat.PetDamageReduction));
        }

        // Presentation reads this alongside Resolve; coefficients stay owned by the combat graph.
        public string DescribeBase(CombatStat stat,GameNumber? regenBase=null)
        {
            string C(string key)=>(key=="regen.base"&&regenBase.HasValue?regenBase.Value:N("combat."+key)).ToBoundedDouble().ToString("0.####",System.Globalization.CultureInfo.InvariantCulture);
            switch(stat)
            {
                case CombatStat.MinDamage:
                    return C(_minDamageBaseKey) + " + {Dexterity} × " + C("min_damage.dex_factor") +
                        (_minDamageAgilityFactor.IsZero ? "" : " + {Agility} × " + C("hero.min_damage.agi_factor"));
                case CombatStat.MaxDamage:return "{MinDamage} + {Strength} × "+C("max_damage.str_factor");
                case CombatStat.MaxHp:return C("max_hp.base")+" + {Vitality} × "+C("max_hp.vit_factor");
                case CombatStat.Block:return "{Strength} × "+C("block.str_factor")+" + {Vitality} × "+C("block.vit_factor");
                case CombatStat.Accuracy:return C("accuracy.base")+" + {Dexterity}";
                case CombatStat.Evasion:return C("evasion.base")+" + {Agility}";
                case CombatStat.RegenPerSecond:return C("regen.base")+" + {Vitality} × "+C("regen.vit_factor");
                case CombatStat.AttackSpeedRating:return C("attack_speed.base_rating")+" + {Agility} × "+C("attack_speed.agi_factor");
                case CombatStat.CriticalChance: return "0%";
                case CombatStat.CriticalDamage: return "200%";
                default:return "{"+stat+"}";
            }
        }
        public string DescribeFrequency(out GameNumber ratingScale,out GameNumber flatFrequency)
        {
            ratingScale=N("combat.attack_speed.rating_scale");
            flatFrequency=Resolve(CombatStat.AttackFrequency);
            return "max(0, log₂({AttackSpeedRatingScale} × max(0, {AttackSpeedRating}))) × "+
                _attackRateFactor.ToString("0.####",System.Globalization.CultureInfo.InvariantCulture)+" + {AttackFrequency}";
        }
        private GameNumber Baseline(CombatStat stat)
        {
            switch (stat)
            {
                case CombatStat.Strength: return _primary.Strength;
                case CombatStat.Vitality: return _primary.Vitality;
                case CombatStat.Agility: return _primary.Agility;
                case CombatStat.Dexterity: return _primary.Dexterity;
                case CombatStat.MinDamage:
                    var minimum = N("combat." + _minDamageBaseKey)
                        .Add(Resolve(CombatStat.Dexterity).Multiply(N("combat.min_damage.dex_factor")));
                    return _minDamageAgilityFactor.IsZero ? minimum :
                        minimum.Add(Resolve(CombatStat.Agility).Multiply(_minDamageAgilityFactor));
                case CombatStat.MaxDamage:
                    return Resolve(CombatStat.MinDamage).Add(Resolve(CombatStat.Strength).Multiply(N("combat.max_damage.str_factor")));
                case CombatStat.MaxHp:
                    return N("combat.max_hp.base").Add(Resolve(CombatStat.Vitality).Multiply(N("combat.max_hp.vit_factor")));
                case CombatStat.Block:
                    return Resolve(CombatStat.Strength).Multiply(N("combat.block.str_factor"))
                        .Add(Resolve(CombatStat.Vitality).Multiply(N("combat.block.vit_factor")));
                case CombatStat.Accuracy:
                    return N("combat.accuracy.base").Add(Resolve(CombatStat.Dexterity));
                case CombatStat.Evasion:
                    return N("combat.evasion.base").Add(Resolve(CombatStat.Agility));
                case CombatStat.AttackSpeedRating:
                    return N("combat.attack_speed.base_rating")
                        .Add(Resolve(CombatStat.Agility).Multiply(N("combat.attack_speed.agi_factor")));
                case CombatStat.AttackFrequency: return GameNumber.Zero;
                case CombatStat.ExperienceMultiplier: return GameNumber.One;
                case CombatStat.CriticalChance:
                case CombatStat.PetDamageReduction: return GameNumber.Zero;
                case CombatStat.CriticalDamage: return GameNumber.FromInt64(2);
                case CombatStat.RegenPerSecond:
                    return N("combat.regen.base").Add(Resolve(CombatStat.Vitality).Multiply(N("combat.regen.vit_factor")));
                default: throw new ArgumentOutOfRangeException(nameof(stat));
            }
        }

        private GameNumber N(string key) => _balance.Require(new ContentId(key), BalanceValueKind.Number).Number;
    }
}
