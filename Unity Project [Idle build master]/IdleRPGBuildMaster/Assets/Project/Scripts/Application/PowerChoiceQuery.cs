using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    // Immutable content snapshot: presentation never reads or changes the save graph.
    public sealed class PowerDescriptionData
    {
        public string Id { get; }
        public IReadOnlyList<EffectDefinition> Effects { get; }
        public GameNumber ExpMultiplier { get; }
        internal PowerDescriptionData(PowerDefinition power, ContentCatalog catalog)
        {
            Id=power.Id.Value;
            var effects=new List<EffectDefinition>();
            foreach(var id in power.EffectIds)effects.Add(catalog.Effects[id]);
            Effects=effects.AsReadOnly();
            ExpMultiplier=catalog.PowerExpModifiers.TryGetValue(power.Id,out var exp)?exp.Multiplier:GameNumber.One;
        }
    }
    public static class PowerChoiceIdentity
    {
        public static string For(RunState run)
        {
            if(run.PendingPowerOffer.Count==0)return "";
            // Length prefixes avoid collisions even for authored IDs containing separators.
            var parts=new List<string>{run.RunId,run.ActivePowerOfferMilestoneId.Value};
            foreach(var id in run.PendingPowerOffer)parts.Add(id.Value);
            var result="";foreach(var part in parts)result+=part.Length+":"+part;
            return result;
        }
    }
    public sealed partial class GameSession
    {
        public PowerDescriptionData ReadPowerDescription(string id)
        {return new PowerDescriptionData(_catalog.Powers[new ContentId(id)],_catalog);}
    }
}
