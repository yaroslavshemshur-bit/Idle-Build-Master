using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    public sealed class R104PersistenceTests
    {
        string directory;
        BalanceCatalog balance;ContentCatalog content;
        readonly UnityJsonSaveCodec codec=new UnityJsonSaveCodec();
        [SetUp] public void Setup()
        {
            directory=Path.Combine(Path.GetTempPath(),"ibm-r104-"+Guid.NewGuid().ToString("N"));
            balance=R10Fixture.Balance();content=R10Fixture.Content(balance);
        }
        [TearDown] public void Cleanup()
        {
            string path=Path.GetFullPath(directory),root=Path.GetFullPath(Path.GetTempPath());
            if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(path).StartsWith("ibm-r104-",StringComparison.Ordinal))throw new InvalidOperationException("Unsafe cleanup target.");
            if(Directory.Exists(path))Directory.Delete(path,true);
        }
        GameSession Session(string profile="r10-synthetic")
        {
            var state=R10Fixture.State(content,GameNumber.Create(1,1000));
            if(profile!="r10-synthetic")state=new GameState(new AccountState(profile),state.Run,state.Combat,R10Fixture.Versions,state.Random,state.Offline);
            R10Fixture.Set(state.Account,"CompletedRunCount",1L);R10Fixture.Set(state.Account,"ResetUnlocked",true);R10Fixture.Set(state.Account,"ResetPoints",GameNumber.FromInt64(1000000));
            R10Fixture.Set(state.Run,"HighestResetDepth",50);state.Account.CollectionCounters[new ContentId("C001")]=100;
            return new GameSession(state,content);
        }
        SaveCoordinator Coordinator(ISaveStore store=null)=>new SaveCoordinator(codec,store??new FileSaveStore(directory),content,R10Fixture.Versions);
        byte[] Bytes(GameSession session)=>codec.Encode(session.CaptureAtSafePoint(),content);
        string[] Generations()=>Directory.GetFiles(directory,"save-*.bin").OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        void Tick(GameSession s,string op)=>s.Execute(new SetAutoPushCommand(op,s.ReadView().Revision,false));
        static IEnumerable<TestCaseData> FaultCases()
        {
            foreach(SaveWriteStage stage in Enum.GetValues(typeof(SaveWriteStage)))
                foreach(bool first in new[]{false,true})
                    if(!first||stage!=SaveWriteStage.BeforeDelete)yield return new TestCaseData(stage,first);
        }
        [TestCaseSource(nameof(FaultCases))]
        public void FaultMatrixPreservesCompleteGenerationAndResolvesPublication(SaveWriteStage stage,bool first)
        {
            bool armed=false;var store=new FileSaveStore(directory,(at,path)=>{if(armed&&at==stage)throw new IOException("Injected "+at);});
            var saves=Coordinator(store);var session=Session();
            if(!first)for(int i=0;i<3;i++){saves.Save(session);Tick(session,"seed-"+i);}
            byte[] previous=first?null:File.ReadAllBytes(Generations().Last());
            var intended=Bytes(session);armed=true;
            bool published=stage>=SaveWriteStage.AfterPublish;
            if(published)Assert.DoesNotThrow(()=>saves.Save(session));
            else Assert.Throws<IOException>(()=>saves.Save(session));
            Assert.That(saves.RecoveryRequired,Is.False);
            var fresh=Coordinator();
            if(first&&!published)
            {
                Assert.That(new FileSaveStore(directory).ReadCandidatesNewestFirst(),Is.Empty);
                Assert.Throws<SaveRecoveryRequiredException>(()=>fresh.RestoreOrThrow());
            }
            else
            {
                var restored=fresh.RestoreOrThrow();
                CollectionAssert.AreEqual(published?intended:previous,codec.Encode(restored,content));
                if(previous!=null)Assert.That(new FileSaveStore(directory).ReadCandidatesNewestFirst().Any(b=>b.SequenceEqual(previous)),Is.True);
            }
            // The original writer can retry a known uncommitted first attempt; a new
            // process with only a temp must explicitly report failed recovery.
            armed=false;Assert.DoesNotThrow(()=>saves.Save(session));
        }
        [Test] public void VerifiedWriterRechecksAReplacedBackupEvenWhenHeadIsUnchanged()
        {
            var saves = Coordinator();
            var session = Session();
            for (int i = 0; i < 3; i++)
            {
                Tick(session, "seed-" + i);
                saves.Save(session);
            }
            var files = Generations();
            var head = File.ReadAllBytes(files[2]);
            File.WriteAllBytes(files[0], Bytes(Session("foreign")));
            Assert.Throws<SaveRecoveryRequiredException>(() => saves.Save(session));
            Assert.That(saves.RecoveryRequired, Is.True);
            CollectionAssert.AreEqual(head, File.ReadAllBytes(files[2]));
        }

        [Test] public void ThreeRealGenerationsRotateOnFourthAndIgnoreTimestamps()
        {
            var saves=Coordinator();var session=Session();
            for(int i=0;i<4;i++)
            {
                saves.Save(session);Assert.That(Generations().Length,Is.EqualTo(Math.Min(i+1,3)));Tick(session,"step-"+i);
            }
            Assert.That(Path.GetFileName(Generations()[0]),Is.EqualTo("save-00000000000000000002.bin"));
            File.SetLastWriteTimeUtc(Generations()[0],DateTime.UtcNow.AddYears(1));
            Assert.That(Coordinator().RestoreOrThrow().Revision,Is.EqualTo(3));
        }
        [TestCase(false)] [TestCase(true)]
        public void MissingOrCorruptNewestRestoresPreviousAndPreservesEvidence(bool missing)
        {
            var s=Session();var saves=Coordinator();saves.Save(s);var original=Bytes(s);Tick(s,"next");saves.Save(s);
            string latest=Generations().Last();
            if(missing)File.Delete(latest);else File.WriteAllText(latest,"corrupt");
            File.WriteAllText(Path.Combine(directory,"save-00000000000000000003.bin.tmp-interrupted"),"partial");
            CollectionAssert.AreEqual(original,codec.Encode(Coordinator().RestoreOrThrow(),content));
            if(!missing)Assert.That(File.ReadAllText(latest),Is.EqualTo("corrupt"));
        }
        [TestCase("rules")] [TestCase("numeric")] [TestCase("schema")] [TestCase("envelope")]
        public void UnsupportedNewestNeverFallsBackOrOverwrites(string kind)
        {
            var s=Session();var saves=Coordinator();saves.Save(s);var state=s.CaptureAtSafePoint();
            var v=R10Fixture.Versions;
            state=new GameState(state.Account,state.Run,state.Combat,new VersionStamp(kind=="schema"?99:v.Schema,kind=="rules"?99:v.Rules,kind=="numeric"?99:v.Numeric,v.Rng,v.Content),state.Random,state.Offline);
            var bytes=codec.Encode(state,content);
            if(kind=="envelope")bytes=Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(bytes).Replace("IBM.LocalSave.JSON.v1","IBM.LocalSave.JSON.v99"));
            new FileSaveStore(directory).Commit(bytes);var names=Generations();var all=names.Select(File.ReadAllBytes).ToArray();
            Assert.Throws<IncompatibleSaveException>(()=>Coordinator().RestoreOrThrow());
            Assert.Throws<IncompatibleSaveException>(()=>Coordinator().Save(s));
            Assert.That(Generations(),Is.EqualTo(names));for(int i=0;i<names.Length;i++)CollectionAssert.AreEqual(all[i],File.ReadAllBytes(names[i]));
        }
        [TestCase(false)] [TestCase(true)]
        public void CandidateReadBackDetectsTruncationAndChecksumMutation(bool truncate)
        {
            bool armed=false;var store=new FileSaveStore(directory,(at,path)=>
            {if(armed&&at==SaveWriteStage.BeforeValidation){var b=File.ReadAllBytes(path);if(truncate)Array.Resize(ref b,b.Length/2);else b[b.Length/2]^=1;File.WriteAllBytes(path,b);}});
            var saves=Coordinator(store);var s=Session();saves.Save(s);var previous=Bytes(s);Tick(s,"new");armed=true;
            Assert.Throws<IOException>(()=>saves.Save(s));CollectionAssert.AreEqual(previous,codec.Encode(Coordinator().RestoreOrThrow(),content));Assert.That(Generations().Length,Is.EqualTo(1));
        }
        [Test] public void ForeignProfileIsNotAnAutomaticFallbackOrReplacement()
        {
            var s=Session();var saves=Coordinator();saves.Save(s);var old=File.ReadAllBytes(Generations()[0]);
            new FileSaveStore(directory).Commit(Bytes(Session("foreign")));
            Assert.Throws<SaveRecoveryRequiredException>(()=>Coordinator().RestoreOrThrow());
            Assert.Throws<SaveRecoveryRequiredException>(()=>saves.Save(s));CollectionAssert.AreEqual(old,File.ReadAllBytes(Generations()[0]));
        }
        [TestCase("temp")] [TestCase("invalid")] [TestCase("unknown")]
        public void ExistingUnrecoverableFilesAreNotANewProfile(string kind)
        {
            Directory.CreateDirectory(directory);string file=Path.Combine(directory,kind=="temp"?"save-1.bin.tmp-partial":kind=="invalid"?"save-00000000000000000001.bin":"save-bad.bin");
            File.WriteAllText(file,"keep");var saves=Coordinator();Assert.That(saves.HasExistingProfile,Is.True);
            Assert.Throws<SaveRecoveryRequiredException>(()=>saves.RestoreOrThrow());
            Assert.Throws<SaveRecoveryRequiredException>(()=>Coordinator().Save(Session()));Assert.That(File.ReadAllText(file),Is.EqualTo("keep"));
        }
        [Test] public void EmptyDirectoryIsNewButReadAccessFailureIsNotEmpty()
        {
            Assert.That(Coordinator().HasExistingProfile,Is.False);var s=Session();Coordinator().Save(s);
            using(var blocked=new FileStream(Generations()[0],FileMode.Open,FileAccess.Read,FileShare.None))
            {
                Assert.Throws<IOException>(()=>Coordinator().RestoreOrThrow());
                Assert.Throws<IOException>(()=>Coordinator().Save(s));
            }
            Assert.That(Generations().Length,Is.EqualTo(1));
        }
        [Test] public void ExclusiveWriterAndStaleCoordinatorCannotOverwriteNewerCommit()
        {
            var one=Coordinator();var s=Session();one.Save(s);var two=Coordinator();var other=new GameSession(two.RestoreOrThrow(),content);Tick(s,"pending-before-lock");
            using(var blocked=new FileStream(Path.Combine(directory,"save-writer.lock"),FileMode.Open,FileAccess.ReadWrite,FileShare.None))
                Assert.Throws<IOException>(()=>one.Save(s));
            Tick(other,"second-writer");two.Save(other);Tick(s,"first-writer");
            Assert.Throws<SaveRecoveryRequiredException>(()=>one.Save(s));Assert.That(one.RecoveryRequired,Is.True);
            Assert.That(Coordinator().RestoreOrThrow().RecentOperationIds.Contains("second-writer"),Is.True);
        }
        [Test] public void CorruptGenerationsDoNotDisplaceThreeVerifiedBackups()
        {
            var saves=Coordinator();var s=Session();for(int i=0;i<3;i++){saves.Save(s);Tick(s,"old-"+i);}
            string corrupt=Path.Combine(directory,"save-00000000000000000004.bin");File.WriteAllText(corrupt,"bad");
            saves=Coordinator();s=new GameSession(saves.RestoreOrThrow(),content);Tick(s,"recovery");saves.Save(s);
            Assert.That(File.ReadAllText(corrupt),Is.EqualTo("bad"));
            Assert.That(new FileSaveStore(directory).ReadCandidatesNewestFirst().Count(b=>TryDecode(b)),Is.EqualTo(3));
        }
        bool TryDecode(byte[] b){try{codec.Decode(b,content,R10Fixture.Versions);return true;}catch{return false;}}
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void PublishedExceptionCommitsPurchaseOrResetExactlyOnceAcrossRestart(int kind)
        {
            bool armed=false;var saves=Coordinator(new FileSaveStore(directory,(at,p)=>{if(armed&&at==SaveWriteStage.AfterPublish)throw new IOException("commit then exception");}));
            var s=Session();saves.Save(s);armed=true;GameCommand command;
            if(kind==0)command=new BuyStatUpgradeCommand("paid",s.ReadView().Revision,PrimaryStatKind.Strength);
            else if(kind==1)command=new PurchaseResetUpgradeCommand("paid",s.ReadView().Revision,s.CaptureAtSafePoint().Run.RunId,"exp",0,0);
            else if(kind==2)command=new ClaimCollectionCommand("paid",s.ReadView().Revision,"C001",1);
            else {var prep=s.ReadResetPreparation(balance);command=new ConfirmResetCommand("paid",s.ReadView().Revision,prep.RunId,prep.ContextId,Array.Empty<ContentId>(),"next-run",555,new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc));}
            var result=s.ExecutePersisted(command,saves.SaveSnapshot,balance);
            int slices=0;while(result.Status==CommandStatus.Pending&&slices++<10000)result=s.AdvanceResetPurchaseCalculation(8,saves.SaveSnapshot,balance)??result;
            Assert.That(result.Status,Is.EqualTo(CommandStatus.Applied),result.Reason);Assert.That(s.PersistenceRecoveryRequired,Is.False);
            var expected=Bytes(s);Assert.That(s.Execute(command,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            var restored=new GameSession(Coordinator().RestoreOrThrow(),content);CollectionAssert.AreEqual(expected,Bytes(restored));
            Assert.That(restored.Execute(command,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.AlreadyApplied));CollectionAssert.AreEqual(expected,Bytes(restored));
            if(kind==3){Assert.That(restored.CaptureAtSafePoint().Account.LastReset.OperationId,Is.EqualTo("paid"));Assert.That(restored.CaptureAtSafePoint().Random.RootSeed,Is.EqualTo(555));}
        }
        [Test] public void RenameDestinationConflictPreservesPreviousAndRequiresRecovery()
        {
            bool armed=false;var saves=Coordinator(new FileSaveStore(directory,(at,p)=>
            {if(armed&&at==SaveWriteStage.BeforePublish)File.WriteAllText(p.Substring(0,p.IndexOf(".tmp-",StringComparison.Ordinal)),"incomplete destination");}));
            var s=Session();saves.Save(s);var previous=Bytes(s);Tick(s,"blocked-move");armed=true;
            Assert.Throws<SaveRecoveryRequiredException>(()=>saves.Save(s));Assert.That(saves.RecoveryRequired,Is.True);
            CollectionAssert.AreEqual(previous,codec.Encode(Coordinator().RestoreOrThrow(),content));
            Assert.That(File.ReadAllText(Generations().Last()),Is.EqualTo("incomplete destination"));
        }
        [Test] public void AccessDeniedBeforeWritingKeepsOriginalAndCanRetry()
        {
            bool armed=false;var saves=Coordinator(new FileSaveStore(directory,(at,p)=>{if(armed&&at==SaveWriteStage.BeforeCreate)throw new UnauthorizedAccessException("injected access denial");}));
            var s=Session();saves.Save(s);var old=Bytes(s);Tick(s,"new");armed=true;
            Assert.Throws<UnauthorizedAccessException>(()=>saves.Save(s));CollectionAssert.AreEqual(old,codec.Encode(Coordinator().RestoreOrThrow(),content));
            armed=false;saves.Save(s);CollectionAssert.AreEqual(Bytes(s),codec.Encode(Coordinator().RestoreOrThrow(),content));
        }
        [Test] public void ChecksumValidButInvalidStateIsRejectedBeforeCreatingCandidate()
        {
            var s=Session();var saves=Coordinator();saves.Save(s);var files=Directory.GetFiles(directory).OrderBy(x=>x).ToArray();
            var invalid=s.CaptureAtSafePoint();R10Fixture.Set(invalid.Run,"Exp",GameNumber.FromInt64(-1));
            Assert.Catch(()=>saves.SaveSnapshot(invalid));Assert.That(Directory.GetFiles(directory).OrderBy(x=>x).ToArray(),Is.EqualTo(files));
            CollectionAssert.AreEqual(Bytes(s),codec.Encode(Coordinator().RestoreOrThrow(),content));
        }
        [Test] public void KnownProfileIdentityRejectsEvenASingleForeignGeneration()
        {
            Coordinator().Save(Session("foreign"));var bytes=File.ReadAllBytes(Generations()[0]);
            var saves=new SaveCoordinator(codec,new FileSaveStore(directory),content,R10Fixture.Versions,"expected");
            Assert.Throws<SaveRecoveryRequiredException>(()=>saves.RestoreOrThrow());
            CollectionAssert.AreEqual(bytes,File.ReadAllBytes(Generations()[0]));
        }
        [Test] public void ValidChecksumDoesNotMakeNegativeCurrencyAValidRecoveryCandidate()
        {
            var s=Session();Coordinator().Save(s);var invalid=s.CaptureAtSafePoint();R10Fixture.Set(invalid.Run,"Exp",GameNumber.FromInt64(-1));
            new FileSaveStore(directory).Commit(codec.Encode(invalid,content));
            CollectionAssert.AreEqual(Bytes(s),codec.Encode(Coordinator().RestoreOrThrow(),content));Assert.That(Generations().Length,Is.EqualTo(2));
        }        [Test] public void RootPublishesOnlyAfterCommitAndRetriesCheckpointBeforeAdvancing()
        {
            bool fail=false;var saves=Coordinator(new FileSaveStore(directory,(at,p)=>{if(fail&&at==SaveWriteStage.BeforePublish)throw new IOException("checkpoint failure");}));
            var s=Session();saves.Save(s);
            var go=new UnityEngine.GameObject("R104 isolated root");go.SetActive(false);
            try
            {
                var root=go.AddComponent<IBM.Presentation.GameRoot>();R10Fixture.Set(root,"Session",s);R10Fixture.Set(root,"Content",content);R10Fixture.Set(root,"Balance",balance);
                var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
                typeof(IBM.Presentation.GameRoot).GetField("_saves",flags).SetValue(root,saves);
                root.ConfigureGameplay(new WeightedPowerOfferPolicy(content,balance));
                int published=0;root.CombatPresented+=_=>published++;root.ViewChanged+=_=>published++;
                typeof(IBM.Presentation.GameRoot).GetField("_pendingMicroseconds",flags).SetValue(root,100000L);
                fail=true;var update=typeof(IBM.Presentation.GameRoot).GetMethod("Update",flags);
                var error=Assert.Throws<System.Reflection.TargetInvocationException>(()=>update.Invoke(root,null));Assert.That(error.InnerException,Is.TypeOf<IOException>());
                Assert.That(published,Is.Zero);long clock=s.CombatMicroseconds;
                Assert.Throws<IOException>(()=>root.Execute(new BuyStatUpgradeCommand("blocked",s.ReadView().Revision,PrimaryStatKind.Strength)));
                Assert.Throws<System.Reflection.TargetInvocationException>(()=>update.Invoke(root,null));Assert.That(s.CombatMicroseconds,Is.EqualTo(clock));Assert.That(published,Is.Zero);
                fail=false;update.Invoke(root,null);Assert.That(published,Is.Positive);
                CollectionAssert.AreEqual(Bytes(s),codec.Encode(Coordinator().RestoreOrThrow(),content));
            }
            finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test] public void UnreadablePublishedOutcomeFreezesSessionUntilExplicitRestore()
        {
            bool armed=false;FileStream blocked=null;
            var saves=Coordinator(new FileSaveStore(directory,(at,p)=>{if(armed&&at==SaveWriteStage.AfterPublish){blocked=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.None);throw new IOException("ambiguous");}}));
            var s=Session();saves.Save(s);armed=true;var c=new BuyStatUpgradeCommand("uncertain",s.ReadView().Revision,PrimaryStatKind.Strength);
            try
            {
                Assert.Throws<SaveRecoveryRequiredException>(()=>s.ExecutePersisted(c,saves.SaveSnapshot,balance));
                Assert.That(saves.RecoveryRequired&&s.PersistenceRecoveryRequired,Is.True);
                Assert.Throws<SaveRecoveryRequiredException>(()=>s.Execute(new SetAutoPushCommand("forbidden",s.ReadView().Revision,false)));
                Assert.Throws<SaveRecoveryRequiredException>(()=>saves.Save(s));
            }
            finally{blocked?.Dispose();}
            var restored=new GameSession(saves.RestoreOrThrow(),content);Assert.That(saves.RecoveryRequired,Is.False);
            Assert.That(restored.Execute(c,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
        }
    }
}