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
            bool legacy = e.Recipient == EffectRecipient.Legacy;
            bool self = legacy || e.Recipient == EffectRecipient.Hero;
            bool supported = false;
            if (e.ChildEffectIds.Count != 0 || e.Magnitude.CompareTo(GameNumber.Zero) < 0) Fail(e);
            switch (e.Trigger)
            {
                case EffectTrigger.Passive:
                    supported = e.Operation == EffectOperation.ModifyStat && instant && e.Probability == 1 && self &&
                        (plain || e.Basis == EffectBasis.PrimaryMissingHp && e.StatTarget == CombatStat.Strength && e.StatKind == StatModifierKind.Multiplier);
                    break;
                case EffectTrigger.OnAttack:
                    supported = e.Operation == EffectOperation.IgnoreBlock && instant && plain &&
                        (legacy || e.Recipient == EffectRecipient.HitTarget) && e.Magnitude.CompareTo(GameNumber.One) <= 0;
                    break;
                case EffectTrigger.OnIncomingAttack:
                    supported = e.Operation == EffectOperation.RedirectAttack && instant && plain &&
                        (legacy || e.Recipient == EffectRecipient.IncomingSource);
                    break;
                case EffectTrigger.OnEncounterStart:
                    supported = e.Operation == EffectOperation.RepeatAttack && instant && plain && legacy;
                    break;
                case EffectTrigger.OnHitTaken:
                    supported = e.Operation == EffectOperation.DealDamage && instant &&
                        (legacy && plain || e.Recipient == EffectRecipient.IncomingSource && e.Basis == EffectBasis.RecipientMitigatedDamage) ||
                        e.Operation == EffectOperation.ModifyStat && e.Duration.Microseconds > 0 && e.Cooldown.Microseconds == 0 && plain &&
                        (self || e.Recipient == EffectRecipient.IncomingSource) ||
                        e.Operation == EffectOperation.RepeatAttack && instant && plain && legacy;
                    break;
                case EffectTrigger.OnHit:
                    supported = e.Operation == EffectOperation.ApplyStatus && e.Duration.Microseconds > 0 && e.Cooldown.Microseconds > 0 && plain &&
                        (legacy || e.Recipient == EffectRecipient.HitTarget) ||
                        e.Operation == EffectOperation.ModifyStat && e.Duration.Microseconds > 0 && e.Cooldown.Microseconds == 0 && plain &&
                        e.Recipient == EffectRecipient.HitTarget ||
                        e.Operation == EffectOperation.Heal && instant && e.Recipient == EffectRecipient.Hero && e.Basis == EffectBasis.ResolvedDamage;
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
