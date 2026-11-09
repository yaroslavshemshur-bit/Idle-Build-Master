using System;

namespace IBM.Domain
{
    // Closed capability tuples for the approved pool. An operation allowlist alone is insufficient.
    public static class EffectCapabilities
    {
        public static void Validate(EffectDefinition e)
        {
            bool instant = e.Duration.Microseconds == 0 && e.Cooldown.Microseconds == 0;
            bool plain = e.Basis == EffectBasis.Authored;
            bool blockAbsorption = e.Basis == EffectBasis.BlockAbsorption;
            bool defensiveMultiplier = e.StatKind == StatModifierKind.Multiplier && e.StatTarget == CombatStat.Block && e.Magnitude.CompareTo(GameNumber.One) <= 0;
            bool legacy = e.Recipient == EffectRecipient.Legacy;
            bool self = legacy || e.Recipient == EffectRecipient.Hero;
            bool supported = false;
            if (e.ChildEffectIds.Count != 0 || e.Magnitude.CompareTo(GameNumber.Zero) < 0) Fail(e);
            if (e.StatKind == StatModifierKind.ReplaceMinimum && (e.Trigger != EffectTrigger.Passive || e.Operation != EffectOperation.ModifyStat ||
                e.StatTarget != CombatStat.MinDamage || e.Magnitude != GameNumber.One ||
                (e.SourceStat != CombatStat.Dexterity && e.SourceStat != CombatStat.Accuracy))) Fail(e);
            switch (e.Trigger)
            {
                case EffectTrigger.Passive:
                    if (e.Operation == EffectOperation.ReservePrimaries)
                    {
                        supported = instant && plain && self && e.Probability == 1 &&
                            (e.Magnitude == GameNumber.Create(15, -1) || e.Magnitude == GameNumber.FromInt64(2));
                        break;
                    }
                    if (e.Operation == EffectOperation.BalancePrimaries)
                    {
                        supported = instant && plain && self && e.Probability == 1 && e.Magnitude == GameNumber.Create(5,-1);
                        break;
                    }
                    supported = e.Operation == EffectOperation.ModifyStat && instant && e.Probability == 1 && self &&
                        (plain || e.Basis == EffectBasis.PrimaryMissingHp && e.StatTarget == CombatStat.Strength && e.StatKind == StatModifierKind.Multiplier);
                    break;
                case EffectTrigger.OnAttack:
                    if (e.Operation == EffectOperation.HunterMark)
                    {
                        supported = instant && plain && self && e.Probability == 1 && e.Magnitude == GameNumber.Create(4,-3);
                        break;
                    }
                    supported = e.Operation == EffectOperation.IgnoreBlock && instant && (plain || blockAbsorption) &&
                        (legacy || e.Recipient == EffectRecipient.HitTarget) && e.Magnitude.CompareTo(GameNumber.One) <= 0 ||
                        e.Operation == EffectOperation.RollDamageTwice && instant && plain && self &&
                        e.Probability == 1 && e.Magnitude == GameNumber.FromInt64(2) ||
                        e.Operation == EffectOperation.HeavySwing && instant && plain && self && e.Probability == 1 &&
                        e.Magnitude.CompareTo(GameNumber.Zero) > 0 && e.Magnitude.CompareTo(GameNumber.One) <= 0;
                    break;
                case EffectTrigger.OnIncomingAttack:
                    if (e.Operation == EffectOperation.SwitchStance)
                    {
                        supported = instant && plain && self && e.Probability == 1 && e.Magnitude == GameNumber.FromInt64(5);
                        break;
                    }
                    if (e.Operation == EffectOperation.Cover)
                    {
                        supported = instant && plain && self && e.Probability == 1 && e.Magnitude == GameNumber.Create(25,-2);
                        break;
                    }
                    supported = e.Operation == EffectOperation.RedirectAttack && instant && plain &&
                        (legacy || e.Recipient == EffectRecipient.IncomingSource) ||
                        e.Operation == EffectOperation.ChargedRedirect && instant && plain &&
                        e.Recipient == EffectRecipient.IncomingSource && e.Probability == 1 && e.Magnitude == GameNumber.FromInt64(3);
                    break;
                case EffectTrigger.OnEncounterStart:
                    supported = e.Operation == EffectOperation.RepeatAttack && instant && plain && legacy ||
                        e.Operation == EffectOperation.PeriodicBarrier && instant && plain && self && e.Magnitude == GameNumber.Create(5,-2);
                    break;
                case EffectTrigger.OnHitTaken:
                    supported = e.Operation == EffectOperation.DealDamage && instant &&
                        (legacy && plain || e.Recipient == EffectRecipient.IncomingSource &&
                            (e.Basis == EffectBasis.RecipientMitigatedDamage || e.Basis == EffectBasis.ResolvedDamage)) ||
                        e.Operation == EffectOperation.ModifyStat && e.Duration.Microseconds > 0 && e.Cooldown.Microseconds == 0 && plain &&
                        (self || e.Recipient == EffectRecipient.IncomingSource) ||
                        e.Operation == EffectOperation.RepeatAttack && instant && plain && legacy;
                    break;
                case EffectTrigger.OnHit:
                    supported = e.Operation == EffectOperation.ApplyStatus && e.Duration.Microseconds > 0 && e.Cooldown.Microseconds > 0 && plain &&
                        (legacy || e.Recipient == EffectRecipient.HitTarget) ||
                        e.Operation == EffectOperation.ModifyStat && e.Duration.Microseconds > 0 && e.Cooldown.Microseconds == 0 && (plain || blockAbsorption && defensiveMultiplier) &&
                        (e.Recipient == EffectRecipient.HitTarget || e.Recipient == EffectRecipient.Caster) ||
                        e.Operation == EffectOperation.Heal && instant && e.Recipient == EffectRecipient.Hero && e.Basis == EffectBasis.ResolvedDamage;
                    break;
                case EffectTrigger.CombatCondition:
                    supported = e.Operation == EffectOperation.ModifyStat && (plain || e.Basis == EffectBasis.AttackFrequency || blockAbsorption && defensiveMultiplier || e.Basis == EffectBasis.IncomingDamage && e.StatKind == StatModifierKind.Multiplier && e.Magnitude.CompareTo(GameNumber.One) >= 0) &&
                        e.Duration.Microseconds > 0 && e.Cooldown.Microseconds == 0 && e.Probability == 1 &&
                        (self || e.Recipient == EffectRecipient.HitTarget);
                    break;
                case EffectTrigger.OnEvade:
                    supported = e.Operation == EffectOperation.DealDamage && self && plain && e.Duration.Microseconds == 0 &&
                        (e.Cooldown.Microseconds == 200000 || e.Cooldown.Microseconds == 1000000) && e.Magnitude == GameNumber.Create(15,-1);
                    break;
                case EffectTrigger.OnDeath:
                    supported = e.Operation == EffectOperation.DealDamage && instant && e.Probability == 1 &&
                        e.Recipient == EffectRecipient.PrimaryEnemy && e.Basis == EffectBasis.MaxDamage;
                    break;
            }
            if (!supported) Fail(e);
        }
        private static void Fail(EffectDefinition e) => throw new NotSupportedException("Unsupported effect capability tuple: " + e.Id + " / " + e.Trigger + "/" + e.Operation + "/" + e.Recipient + "/" + e.Basis + "/" + e.Duration.Microseconds + "/" + e.Cooldown.Microseconds + "/" + e.Magnitude);
    }
}
