using System;
using System.Collections.Generic;

namespace IBM.Application
{
    // Static formation distance is part of the encounter snapshot. Other Powers may replace
    // the selected target after this baseline choice.
    public sealed class NearestCombatTargetPolicy : ICombatTargetPolicy
    {
        public ulong ChooseTarget(ActorState attacker, IReadOnlyList<ActorState> actors)
        {
            if (attacker == null || actors == null) throw new ArgumentNullException();
            ActorState selected = null;
            foreach (var actor in actors)
            {
                if (actor.Life != ActorLifeState.Alive || actor.IsHero == attacker.IsHero) continue;
                if (selected == null || actor.DistanceFromHero < selected.DistanceFromHero ||
                    (actor.DistanceFromHero == selected.DistanceFromHero && actor.InstanceId < selected.InstanceId))
                    selected = actor;
            }
            if (selected == null) throw new InvalidOperationException("There is no living opposing target.");
            return selected.InstanceId;
        }
    }
}
