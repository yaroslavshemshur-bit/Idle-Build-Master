using System;
using IBM.Application;

namespace IBM.Presentation.UI
{
    public sealed class CombatParticipantPresentation
    {
        public ActorData Actor {get;}
        public bool EncounterEnded {get;}
        public bool EncounterChanged {get;}
        public Action<EffectData> InspectEffect {get;}
        public bool Terminal=>EncounterEnded||EncounterChanged||Actor.Life==ActorLifeState.Dead;
        public CombatParticipantPresentation(ActorData actor,bool ended,bool changed,Action<EffectData> inspect)
        {Actor=actor;EncounterEnded=ended;EncounterChanged=changed;InspectEffect=inspect;}
    }
}
