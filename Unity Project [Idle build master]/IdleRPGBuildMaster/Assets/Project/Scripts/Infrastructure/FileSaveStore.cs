using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IBM.Application;

namespace IBM.Infrastructure
{
    public enum SaveWriteStage { BeforeCreate, DuringWrite, AfterFlush, BeforeValidation, AfterValidation,
        BeforePublish, AfterPublish, BeforePublishedRead, BeforeRotation, BeforeDelete, AfterRotation }

    // Immutable files retain the compatible v1 JSON payload and legacy generation names.
    public sealed class FileSaveStore : IVerifiedSaveStore
    {
        readonly string _directory;
        readonly object gate=new object();
        readonly Action<SaveWriteStage,string> fault;
        public FileSaveStore(string directory,Action<SaveWriteStage,string> faultInjection=null)
        {
            if(string.IsNullOrWhiteSpace(directory))throw new ArgumentException("Save directory required.");
            _directory=Path.GetFullPath(directory);fault=faultInjection;
        }
        string[] Files()
        {
            try{return Directory.GetFiles(_directory,"*",SearchOption.TopDirectoryOnly);}
            catch(DirectoryNotFoundException){return Array.Empty<string>();}
        }
        public bool HasArtifacts => Files().Any(p=>Path.GetFileName(p)!="save-writer.lock");
        public IReadOnlyList<byte[]> ReadCandidatesNewestFirst()
        {
            lock(gate)
            {
                var result=new List<byte[]>();
                foreach(var file in Generations().OrderByDescending(x=>x.generation))
                    result.Add(Read(file.path)); // Access/read failures are not corruption or an empty profile.
                return result;
            }
        }
        static byte[] Read(string path)
        {
            using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if(stream.Length>32*1024*1024)return Array.Empty<byte>(); // Invalid codec size; bounded allocation.
                var bytes=new byte[(int)stream.Length];int offset=0;
                while(offset<bytes.Length){int n=stream.Read(bytes,offset,bytes.Length-offset);if(n==0)throw new EndOfStreamException();offset+=n;}
                return bytes;
            }
        }
        void Step(SaveWriteStage stage,string path)=>fault?.Invoke(stage,path);
        public void Commit(byte[] snapshotBytes)=>CommitVerified(snapshotBytes,_=>{},null);
        public void CommitVerified(byte[] snapshotBytes,Action<byte[]> validate,Action<IReadOnlyList<byte[]>> preflight)
        {
            if(snapshotBytes==null||snapshotBytes.Length==0)throw new ArgumentException("Snapshot is empty.");
            if(validate==null)throw new ArgumentNullException(nameof(validate));
            lock(gate)
            {
                Directory.CreateDirectory(_directory);
                // Exclusive OS handle serializes separate store instances/processes too.
                using(var writer=new FileStream(Path.Combine(_directory,"save-writer.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
                {
                    preflight?.Invoke(ReadCandidatesNewestFirst());
                    var existing=Generations();
                    long generation=existing.Count==0?1:checked(existing.Max(x=>x.generation)+1);
                    string finalPath=Path.Combine(_directory,"save-"+generation.ToString("D20",CultureInfo.InvariantCulture)+".bin");
                    string temporary=finalPath+".tmp-"+Guid.NewGuid().ToString("N");
                    Step(SaveWriteStage.BeforeCreate,temporary);
                    using(var stream=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    {
                        int half=snapshotBytes.Length/2;
                        stream.Write(snapshotBytes,0,half);Step(SaveWriteStage.DuringWrite,temporary);
                        stream.Write(snapshotBytes,half,snapshotBytes.Length-half);stream.Flush(true);
                    }
                    Step(SaveWriteStage.AfterFlush,temporary);Step(SaveWriteStage.BeforeValidation,temporary);
                    Verify(temporary,snapshotBytes,validate);Step(SaveWriteStage.AfterValidation,temporary);
                    Step(SaveWriteStage.BeforePublish,temporary);
                    // One same-directory move, never overwrite the last complete generation.
                    File.Move(temporary,finalPath);
                    Step(SaveWriteStage.AfterPublish,finalPath);Step(SaveWriteStage.BeforePublishedRead,finalPath);
                    Verify(finalPath,snapshotBytes,validate);
                    // Publication is confirmed. Cleanup failure cannot revoke its success.
                    try
                    {
                        Step(SaveWriteStage.BeforeRotation,finalPath);
                        int valid=0;
                        foreach(var old in Generations().OrderByDescending(x=>x.generation))
                        {
                            try { validate(Read(old.path)); }
                            catch(Exception error) when(error is ArgumentException||error is InvalidOperationException||error is FormatException||error is OverflowException){continue;}
                            if(++valid<=3)continue;
                            Step(SaveWriteStage.BeforeDelete,old.path);File.Delete(old.path);
                        }
                        Step(SaveWriteStage.AfterRotation,finalPath);
                    }
                    catch(IOException) { }
                    catch(UnauthorizedAccessException) { }
                }
            }
        }
        static void Verify(string path,byte[] expected,Action<byte[]> validate)
        {
            var actual=Read(path);
            if(!actual.AsSpan().SequenceEqual(expected))throw new IOException("Save candidate read-back mismatch.");
            validate(actual);
        }
        List<(long generation,string path)> Generations()
        {
            var result=new List<(long generation,string path)>();
            foreach(var path in Files())
            {
                string name=Path.GetFileName(path);
                if(!name.StartsWith("save-",StringComparison.Ordinal)||!name.EndsWith(".bin",StringComparison.Ordinal))continue;
                if(!long.TryParse(name.Substring(5,name.Length-9),NumberStyles.None,CultureInfo.InvariantCulture,out long generation)||generation<=0)
                    throw new SaveRecoveryRequiredException("Unrecognized generation name; originals retained.");
                if(result.Any(x=>x.generation==generation))throw new SaveRecoveryRequiredException("Duplicate generation ordinal.");
                result.Add((generation,path));
            }
            return result;
        }
        // Pre-release policy explicitly selected by the owner: one fresh save epoch,
        // not migration. Only this store's own generations/temporary files are reset.
        public void PrepareDevelopmentSchema(int schema)
        {
            if(schema<1)throw new ArgumentOutOfRangeException(nameof(schema));
            Directory.CreateDirectory(_directory);
            string marker=Path.Combine(_directory,"development-schema.txt");
            if(File.Exists(marker)&&File.ReadAllText(marker)==schema.ToString(System.Globalization.CultureInfo.InvariantCulture))return;
            foreach(var old in Generations())File.Delete(old.path);
            foreach(var temporary in Directory.GetFiles(_directory,"save-*.bin.tmp-*",SearchOption.TopDirectoryOnly))File.Delete(temporary);
            File.WriteAllText(marker,schema.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

    }
}
