using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using IBM.Analytics;

namespace IBM.Infrastructure
{
    public sealed class JsonlAnalyticsArchive:IAnalyticsArchive
    {
        public const long MaximumBytes=33554432,WarningBytes=25165824;
        const int MaximumPendingBytes=2097152;
        readonly string directory,path;readonly object gate=new object();
        sealed class Record {public AnalyticsEnvelope Envelope;public string Prefix;}
        readonly List<Record> pending=new List<Record>();Task worker;long pendingBytes;
        bool disposed;Exception workerError;
        long failedBatchRows;
        public bool Enabled {get;private set;}
        public bool Full {get;private set;}
        public long Bytes {get;private set;}
        public bool Warning=>Bytes>=WarningBytes;
        public JsonlAnalyticsArchive(string directory,bool consent=false)
        {
            this.directory=directory;path=Path.Combine(directory,"events.jsonl");Enabled=consent;
            if(consent&&File.Exists(path)){Bytes=new FileInfo(path).Length;Full=Bytes>=MaximumBytes;}
        }
        public void Append(AnalyticsEnvelope envelope)
        {
            if(!Enabled||disposed)return;
            lock(gate)
            {
                if(workerError!=null)throw new IOException("Local archive worker failed",workerError);
                string prefix="{\"created_utc\":"+CanonicalJson.Quote(DateTime.UtcNow.ToString("O",System.Globalization.CultureInfo.InvariantCulture))+",\"file_no\":1,";
                int size=Encoding.UTF8.GetByteCount(prefix)+envelope.Utf8Bytes;
                if(Full||Bytes+size>MaximumBytes){Full=true;throw new IOException("Local archive is full; recording stopped");}
                if(pendingBytes+size>MaximumPendingBytes)throw new IOException("Local archive backlog full");
                pending.Add(new Record{Envelope=envelope,Prefix=prefix});pendingBytes+=size;Bytes+=size;
            }
            if(pendingBytes>=65536)Flush();
        }
        public void Flush()
        {
            if(disposed||!Enabled)return;
            lock(gate)
            {
                if(workerError!=null)throw new IOException("Local archive worker failed",workerError);
                if(worker!=null&&!worker.IsCompleted||pending.Count==0)return;
                var batch=pending.ToArray();pending.Clear();pendingBytes=0;
                worker=Task.Run(()=>
                {
                    try
                    {
                        Directory.CreateDirectory(directory);
                        using(var stream=new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.Read))
                        {foreach(var record in batch){var bytes=Encoding.UTF8.GetBytes(record.Prefix+record.Envelope.Json.Substring(1)+"\n");stream.Write(bytes,0,bytes.Length);}stream.Flush(true);}
                    }
                    catch(Exception error){lock(gate){workerError=error;failedBatchRows+=batch.Length;}}
                });
            }
        }
        void Finish()
        {Flush();worker?.GetAwaiter().GetResult();Flush();worker?.GetAwaiter().GetResult();if(workerError!=null)throw new IOException("Archive incomplete",workerError);}
        public string Export(string destination,string manifest)
        {
            if(!Enabled)throw new InvalidOperationException("Local archive consent is disabled");try{Finish();}catch(IOException){/* Export the surviving prefix with explicit failure metadata. */}Directory.CreateDirectory(destination);
            string output=Path.Combine(destination,"events.jsonl");if(File.Exists(output)||File.Exists(Path.Combine(destination,"manifest.json")))throw new IOException("Export destination already contains an archive");
            if(File.Exists(path))File.Copy(path,output);else File.WriteAllText(output,"",new UTF8Encoding(false));
            string hash;using(var input=File.OpenRead(output))using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(input)).Replace("-","").ToLowerInvariant();
            var ranges=new SortedDictionary<string,long[]>(StringComparer.Ordinal);long unknown=0;
            const string needle="\"event_id\":\"";
            foreach(string line in File.ReadLines(output))
            {
                int start=line.IndexOf(needle,StringComparison.Ordinal);if(start<0){unknown++;continue;}start+=needle.Length;int end=line.IndexOf('"',start);
                if(end<start){unknown++;continue;}string id=line.Substring(start,end-start);int dash=id.LastIndexOf('-');
                if(dash<1||id.Length>100||!long.TryParse(id.Substring(dash+1),out long seq)){unknown++;continue;}
                string install=id.Substring(0,dash);
                if(!ranges.TryGetValue(install,out var range)){if(ranges.Count>=128){unknown++;continue;}range=new[]{seq,seq,0L};ranges.Add(install,range);}
                range[0]=Math.Min(range[0],seq);range[1]=Math.Max(range[1],seq);range[2]++;
            }
            bool terminated=true;using(var input=File.OpenRead(output))if(input.Length>0){input.Position=input.Length-1;terminated=input.ReadByte()==10;}
            string sequenceManifest=string.Join(",",System.Linq.Enumerable.Select(ranges,r=>"{\"installation_id\":"+CanonicalJson.Quote(r.Key)+",\"minimum\":"+r.Value[0]+",\"maximum\":"+r.Value[1]+",\"rows\":"+r.Value[2]+"}"));
            File.WriteAllText(Path.Combine(destination,"manifest.json"),manifest.Substring(0,manifest.Length-1)+",\"archive_sha256\":\""+hash+"\",\"bytes\":"+new FileInfo(output).Length+",\"archive_sequences\":["+sequenceManifest+"],\"unparsed_id_rows\":"+unknown+",\"last_row_terminated\":"+(terminated?"true":"false")+",\"worker_failed\":"+(workerError==null?"false":"true")+",\"failed_batch_rows_upper_bound\":"+failedBatchRows+"}",new UTF8Encoding(false));
            return destination;
        }
        public void Delete()
        {worker?.GetAwaiter().GetResult();lock(gate){pending.Clear();pendingBytes=0;if(File.Exists(path))File.Delete(path);Bytes=0;Full=false;workerError=null;failedBatchRows=0;}}
        public void Revoke(){try{Finish();}finally{Enabled=false;}}
        public void Dispose(){if(disposed)return;try{Finish();}finally{disposed=true;Enabled=false;}}
    }
}
