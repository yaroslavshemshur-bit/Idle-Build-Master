using System;
using IBM.Domain;
namespace IBM.Application
{
    // The shipped schema-1 slice never advanced counters or granted Collection modifiers.
    // Do not infer claims for an externally populated legacy counter: preserve it for review.
    public sealed class CollectionsSaveCompatibility : ISaveCompatibilityHandler
    {
        public bool CanTransform(GameSnapshotDto saved,VersionStamp target,string hash)=>
            saved.schemaVersion==1&&target.Schema==2&&saved.rulesVersion==target.Rules&&
            saved.numericVersion==target.Numeric&&saved.rngVersion==target.Rng&&
            saved.contentVersion==target.Content&&saved.mechanicalHash==hash;
        public GameSnapshotDto Transform(GameSnapshotDto saved,VersionStamp target,string hash)
        {
            if(!CanTransform(saved,target,hash))throw new IncompatibleSaveException("Unsupported Collection migration.");
            if(saved.collectionCounters!=null)foreach(var counter in saved.collectionCounters)
                if(counter.value!="0")throw new IncompatibleSaveException("Legacy Collection counters need an explicit earned/claimed mapping; original save preserved.");
            saved.collectionClaims=Array.Empty<CountDto>();saved.collectionRulesVersion=CollectionRules.Version;saved.schemaVersion=2;return saved;
        }
    }
}
