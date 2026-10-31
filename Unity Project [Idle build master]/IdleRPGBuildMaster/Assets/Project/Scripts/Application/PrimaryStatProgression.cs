using System;
using System.Numerics;
using IBM.Domain;

namespace IBM.Application
{
    public enum PrimaryStatKind { Strength, Vitality, Agility, Dexterity }

    public static class PrimaryStatProgression
    {
        public static ContentId Id(PrimaryStatKind stat)
        {
            switch (stat)
            {
                case PrimaryStatKind.Strength: return new ContentId("primary.strength");
                case PrimaryStatKind.Vitality: return new ContentId("primary.vitality");
                case PrimaryStatKind.Agility: return new ContentId("primary.agility");
                case PrimaryStatKind.Dexterity: return new ContentId("primary.dexterity");
                default: throw new ArgumentOutOfRangeException(nameof(stat));
            }
        }

        public static bool IsKnownId(ContentId id) =>
            id == Id(PrimaryStatKind.Strength) || id == Id(PrimaryStatKind.Vitality) ||
            id == Id(PrimaryStatKind.Agility) || id == Id(PrimaryStatKind.Dexterity);

        public static PrimaryAttributes Resolve(RunState run, BalanceCatalog balance,AccountState account=null)
        {
            if (run == null || balance == null) throw new ArgumentNullException(run == null ? nameof(run) : nameof(balance));
            return new PrimaryAttributes(Value(run, balance, PrimaryStatKind.Strength,account),
                Value(run, balance, PrimaryStatKind.Vitality,account), Value(run, balance, PrimaryStatKind.Agility,account),
                Value(run, balance, PrimaryStatKind.Dexterity,account));
        }

        public static GameNumber Cost(PrimaryStatKind stat, long nextPurchaseNumber, BalanceCatalog balance)
        {
            if (nextPurchaseNumber <= 0) throw new ArgumentOutOfRangeException(nameof(nextPurchaseNumber));
            CostParameters(stat,balance,out var scale,out int power);
            return GameNumber.Create(scale.Coefficient*BigInteger.Pow(new BigInteger(nextPurchaseNumber),power),scale.Exponent);
        }

        internal static void CostParameters(PrimaryStatKind stat,BalanceCatalog balance,out GameNumber scale,out int power)
        {
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            scale = balance.Require(new ContentId("primary.upgrade.cost.scale." + Suffix(stat)),
                BalanceValueKind.Integer).Number;
            if (scale.CompareTo(GameNumber.Zero) <= 0)
                throw new InvalidOperationException("Stat purchase cost scale must be positive.");
            var powerValue = balance.Require(new ContentId("primary.upgrade.cost.power"),
                BalanceValueKind.Integer).Number;
            double bounded = powerValue.ToBoundedDouble();
            if (bounded < 1 || bounded > 16 || Math.Truncate(bounded) != bounded)
                throw new InvalidOperationException("Stat purchase cost power is outside the supported integer range.");
            power = (int)bounded;
        }

        private static GameNumber Value(RunState run, BalanceCatalog balance, PrimaryStatKind stat,AccountState account)
        {
            var id = Id(stat);
            run.PurchasedStats.TryGetValue(id, out long bought);
            if (bought < 0) throw new InvalidOperationException("Negative purchased primary-stat count.");
            var starting = balance.Require(new ContentId("primary.start." + Suffix(stat)),
                BalanceValueKind.Integer).Number;
            if (starting.CompareTo(GameNumber.Zero) <= 0)
                throw new InvalidOperationException("Starting primary stat must be positive.");
            return starting.Add(ResetRules.Growth(bought,stat,account));
        }

        private static string Suffix(PrimaryStatKind stat)
        {
            switch (stat)
            {
                case PrimaryStatKind.Strength: return "strength";
                case PrimaryStatKind.Vitality: return "vitality";
                case PrimaryStatKind.Agility: return "agility";
                case PrimaryStatKind.Dexterity: return "dexterity";
                default: throw new ArgumentOutOfRangeException(nameof(stat));
            }
        }
    }

    public interface IPrimaryStatTransitionPolicy
    {
        void Apply(GameState before, GameState after, PrimaryStatKind changedStat);
    }
}
