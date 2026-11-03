using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Domain;

namespace IBM.Application
{
    public sealed class IncompatibleSaveException : InvalidOperationException
    {
        public IncompatibleSaveException(string message) : base(message) { }
    }
    public interface ISaveCodec
    {
        byte[] Encode(GameState snapshot, ContentCatalog catalog);
        GameState Decode(byte[] bytes, ContentCatalog catalog, VersionStamp expectedVersions);
    }

    public interface ISaveStore
    {
        IReadOnlyList<byte[]> ReadCandidatesNewestFirst();
        void Commit(byte[] snapshotBytes);
    }

    // A release that changes saved balance or mechanics must explicitly supply one of these.
    public interface ISaveCompatibilityHandler
    {
        bool CanTransform(GameSnapshotDto saved, VersionStamp target, string targetMechanicalHash);
        GameSnapshotDto Transform(GameSnapshotDto saved, VersionStamp target, string targetMechanicalHash);
    }

    // Stores implementing this port serialize preflight, read-back and publication.
    public interface IVerifiedSaveStore : ISaveStore
    {
        bool HasArtifacts { get; }
        void CommitVerified(byte[] bytes, Action<byte[]> validate, Action<IReadOnlyList<byte[]>> preflight);
    }
    public sealed class SaveRecoveryRequiredException : InvalidOperationException
    {
        public SaveRecoveryRequiredException(string message, Exception inner=null):base(message,inner) { }
    }
    public sealed class SaveCoordinator
    {
        readonly ISaveCodec _codec;
        readonly ISaveStore _store;
        readonly ContentCatalog _catalog;
        readonly VersionStamp _versions;
        readonly object gate=new object();
        byte[] head;
        byte[][] verifiedGenerations;
        long headRevision;
        string profile;
        bool initialized;
        private volatile bool recoveryRequired;
        public bool RecoveryRequired { get => recoveryRequired; private set => recoveryRequired = value; }
        public bool HasExistingProfile => (_store as IVerifiedSaveStore)?.HasArtifacts ?? _store.ReadCandidatesNewestFirst().Count!=0;
        public SaveCoordinator(ISaveCodec codec,ISaveStore store,ContentCatalog catalog,VersionStamp versions,string expectedProfileId=null)
        {
            _codec=codec??throw new ArgumentNullException(nameof(codec));
            _store=store??throw new ArgumentNullException(nameof(store));
            _catalog=catalog??throw new ArgumentNullException(nameof(catalog));_versions=versions;profile=expectedProfileId;
        }
        public void Save(GameSession session)
        {
            if(session==null)throw new ArgumentNullException(nameof(session));
            SaveSnapshot(session.CaptureAtSafePoint());
        }
        static bool Same(byte[] a,byte[] b)=>a==null?b==null:b!=null&&a.AsSpan().SequenceEqual(b);
        static bool SameCandidates(IReadOnlyList<byte[]> a,IReadOnlyList<byte[]> b)=>a.Count==b.Count&&a.Zip(b,Same).All(x=>x);
        GameState Select(IReadOnlyList<byte[]> candidates,out byte[] selected, List<byte[]> validated = null)
        {
            selected=null;GameState state=null;
            foreach(var bytes in candidates)
            {
                GameState decoded;
                try { decoded=_codec.Decode(bytes,_catalog,_versions); }
                catch(IncompatibleSaveException) { if(state==null)throw; else continue; }
                catch(Exception error) when(error is ArgumentException||error is InvalidOperationException||error is FormatException||error is OverflowException)
                {continue;}
                validated?.Add(bytes);
                if(state==null){state=decoded;selected=bytes;}
                else if(state.Account.ProfileId!=decoded.Account.ProfileId)
                    throw new SaveRecoveryRequiredException("Save generations contain different profiles.");
            }
            if(state==null)throw new SaveRecoveryRequiredException("Existing save has no valid published generation; originals retained.");
            if(profile!=null&&profile!=state.Account.ProfileId)throw new SaveRecoveryRequiredException("Save profile changed.");
            return state;
        }
        public void SaveSnapshot(GameState snapshot)
        {
            lock(gate)
            {
                if(RecoveryRequired)throw new SaveRecoveryRequiredException("Storage outcome unresolved. Restore before continuing.");
                if(snapshot==null)throw new ArgumentNullException(nameof(snapshot));
                if(profile!=null&&profile!=snapshot.Account.ProfileId)throw new SaveRecoveryRequiredException("Snapshot belongs to another profile.");
                var bytes=_codec.Encode(snapshot,_catalog);
                var decoded=_codec.Decode(bytes,_catalog,_versions);
                if(decoded.Account.ProfileId!=snapshot.Account.ProfileId||decoded.Revision!=snapshot.Revision)
                    throw new InvalidOperationException("Codec changed snapshot identity.");
                var validated = new List<byte[]> { bytes };
                IReadOnlyList<byte[]> before;
                try
                {
                    before=_store.ReadCandidatesNewestFirst();
                    byte[] current=null;
                    if (verifiedGenerations != null && SameCandidates(before, verifiedGenerations))
                    {
                        current = before[0];
                        validated.AddRange(before);
                        if (headRevision > snapshot.Revision)
                            throw new SaveRecoveryRequiredException("Refusing a stale snapshot.");
                    }
                    else if(before.Count>0)
                    {
                        var prior=Select(before,out current,validated);
                        if(prior.Account.ProfileId!=snapshot.Account.ProfileId||prior.Revision>snapshot.Revision)
                            throw new SaveRecoveryRequiredException("Refusing a foreign profile or stale snapshot.");
                    }
                    else if(!initialized&&HasExistingProfile)throw new SaveRecoveryRequiredException("Unpublished or unrecognized save artifacts require recovery.");
                    if(initialized&&!Same(current,head))throw new SaveRecoveryRequiredException("Disk changed outside this save writer.");
                    head=current;profile=snapshot.Account.ProfileId;initialized=true;
                }
                catch {RecoveryRequired=true;throw;}
                try
                {
                    if(_store is IVerifiedSaveStore verified)
                        verified.CommitVerified(bytes,candidate=>
                        {
                            // Preflight and rotation may reread the same verified generations.
                            foreach (var known in validated)
                                if (Same(known, candidate)) return;
                            var candidateState=_codec.Decode(candidate,_catalog,_versions);
                            if(candidateState.Account.ProfileId!=snapshot.Account.ProfileId)throw new SaveRecoveryRequiredException("Candidate profile mismatch.");
                        },current=>
                        {
                            if(!SameCandidates(before,current))throw new SaveRecoveryRequiredException("Concurrent save writer changed disk.");
                        });
                    else _store.Commit(bytes);
                }
                catch(Exception failure)
                {
                    IReadOnlyList<byte[]> after;
                    try {after=_store.ReadCandidatesNewestFirst();}
                    catch(Exception readFailure){RecoveryRequired=true;throw new SaveRecoveryRequiredException("Commit outcome cannot be read.",new AggregateException(failure,readFailure));}
                    if(after.Count>0&&Same(after[0],bytes)){Accept(bytes,snapshot.Account.ProfileId);return;}
                    if(SameCandidates(before,after)&&!(failure is SaveRecoveryRequiredException))throw;
                    RecoveryRequired=true;throw new SaveRecoveryRequiredException("Commit outcome differs from both expected and previous snapshot.",failure);
                }
                // A successful return alone is insufficient for unverified adapters.
                try
                {
                    var after=_store.ReadCandidatesNewestFirst();
                    if(after.Count==0||!Same(after[0],bytes))throw new SaveRecoveryRequiredException("Store did not publish the intended snapshot.");
                    Accept(bytes,snapshot.Account.ProfileId);
                    // Only retain the bounded rotation if every published file was validated for this profile.
                    // Re-read and compare every byte on the next commit, including backups.
                    if (after.Count <= 3 && after.All(candidate => validated.Any(known => Same(known, candidate))))
                    {
                        var generations = new byte[after.Count][];
                        generations[0] = head;
                        for (int i = 1; i < after.Count; i++) generations[i] = (byte[])after[i].Clone();
                        verifiedGenerations = generations;
                        headRevision = snapshot.Revision;
                    }
                }
                catch(Exception error){RecoveryRequired=true;throw new SaveRecoveryRequiredException("Published snapshot could not be confirmed.",error);}
            }
        }
        void Accept(byte[] bytes,string id){verifiedGenerations=null;head=(byte[])bytes.Clone();profile=id;initialized=true;}
        public GameState RestoreOrThrow()
        {
            lock(gate)
            {
                try
                {
                    var state=Select(_store.ReadCandidatesNewestFirst(),out var selected);
                    Accept(selected,state.Account.ProfileId);RecoveryRequired=false;
                    if(state.RequiresVerifiedMigration){SaveSnapshot(state);state.RequiresVerifiedMigration=false;}
                    return state;
                }
                catch {RecoveryRequired=true;throw;}
            }
        }
    }
}