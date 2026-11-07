using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace IBM.Analytics
{
    public enum ProviderState { Initializing, Ready, Unavailable, Closed }
    public enum SubmitResult { AcceptedBySdk, RetryLater, Rejected }
    public readonly struct ProviderCapabilities
    {
        public readonly int MaxParameters,MaxStringLength;
        public readonly bool ProductionDestination;
        public ProviderCapabilities(int parameters=25,int strings=100,bool productionDestination=false){MaxParameters=parameters;MaxStringLength=strings;ProductionDestination=productionDestination;}
    }
    public readonly struct ProviderContext
    {
        public readonly string ProfileId,Environment;public readonly long Generation;
        readonly Func<long,bool> current;
        readonly Func<long,Action,bool> post;
        public ProviderContext(string profile,string environment,long generation,Func<long,bool> isCurrent,Func<long,Action,bool> post=null)
        {ProfileId=profile;Environment=environment;Generation=generation;current=isCurrent;this.post=post;}
        public bool IsCurrent=>current!=null&&current(Generation);
        public bool TryPost(Action completion)=>IsCurrent&&post!=null&&post(Generation,completion);
    }
    public interface IAnalyticsProvider
    {
        string ProviderId {get;}ProviderCapabilities Capabilities {get;}ProviderState State {get;}
        void Initialize(in ProviderContext context);SubmitResult TrySubmit(AnalyticsEnvelope envelope);
        void SetCollectionEnabled(bool enabled);void Shutdown();
    }
    public sealed class RecordingProvider:IAnalyticsProvider
    {
        public string ProviderId {get;}public ProviderCapabilities Capabilities=>new ProviderCapabilities(25,100);
        public ProviderState State {get;private set;}=ProviderState.Initializing;
        public readonly List<AnalyticsEnvelope> Events=new List<AnalyticsEnvelope>();
        public bool Enabled {get;private set;}
        public Func<AnalyticsEnvelope,SubmitResult> Submit;
        public RecordingProvider(string id){ProviderId=id;}
        public void Initialize(in ProviderContext context){State=context.IsCurrent?ProviderState.Ready:ProviderState.Closed;}
        public SubmitResult TrySubmit(AnalyticsEnvelope envelope)
        {if(!Enabled)return SubmitResult.Rejected;var result=Submit?.Invoke(envelope)??SubmitResult.AcceptedBySdk;if(result==SubmitResult.AcceptedBySdk)Events.Add(envelope);return result;}
        public void SetCollectionEnabled(bool value){Enabled=value;}
        public void Shutdown(){Enabled=false;State=ProviderState.Closed;}
    }
    public sealed class ProviderRouter:IDisposable
    {
        public const int MaximumBytes=2097152,MaximumEvents=2000;
        sealed class Recipient
        {
            public IAnalyticsProvider Provider;public bool Enabled;public int Failures;public double Next;
            public long Accepted,Rejected,Abandoned,Retries,Errors;
        }
        internal sealed class Entry
        {
            public AnalyticsEnvelope Payload;public HashSet<string> Pending;public double Created;
            // Persisted typed parameter records carry field/type tags and null defaults.
            // Account for their bounded wire overhead, not just the smaller canonical JSON.
            public int Bytes=>Payload.Utf8Bytes+128+Payload.Values.Count*80+Pending.Sum(x=>32+System.Text.Encoding.UTF8.GetByteCount(x));
        }
        readonly List<Recipient> recipients=new List<Recipient>();
        readonly List<Entry> queue=new List<Entry>();
        readonly IAnalyticsClock clock;readonly AnalyticsDiagnostics diagnostics;
        readonly object completionGate=new object();readonly Queue<Action> completions=new Queue<Action>();
        int cursor,serializedBytes;bool disposed;long generation=1;
        public int Count=>queue.Count;
        public int Bytes=>serializedBytes;
        public double OldestAge=>queue.Count==0?0:Math.Max(0,clock.MonotonicSeconds-queue[0].Created);
        public bool HasRecipients=>recipients.Any(x=>x.Enabled);
        public bool IsReady(string id)
        {try{return recipients.Any(x=>x.Enabled&&x.Provider.ProviderId==id&&x.Provider.State==ProviderState.Ready);}catch(Exception){return false;}}
        internal string DescribeState(string id)
        {
            var recipient = recipients.Find(x => x.Provider.ProviderId == id);
            if (recipient == null) return "local_only";
            if (!recipient.Enabled) return "disabled";
            try { return recipient.Provider.State.ToString().ToLowerInvariant(); }
            catch (Exception) { return "unavailable"; }
        }
        public ProviderRouter(IAnalyticsClock clock,AnalyticsDiagnostics diagnostics){this.clock=clock;this.diagnostics=diagnostics;}
        public void Register(IAnalyticsProvider provider,string profile,string environment,bool enabled)
        {
            if(disposed)throw new ObjectDisposedException(nameof(ProviderRouter));
            if(string.IsNullOrWhiteSpace(provider.ProviderId)||provider.ProviderId.Length>64||recipients.Any(x=>x.Provider.ProviderId==provider.ProviderId)||recipients.Count>=16)throw new ArgumentException("Provider registration");
            if(provider.Capabilities.MaxParameters<25||provider.Capabilities.MaxStringLength<100)throw new ArgumentException("Provider capabilities");
            if(provider.Capabilities.ProductionDestination&&environment!="prod"&&environment!="dev")throw new ArgumentException("Internal/bot profiles cannot route to production");
            var r=new Recipient{Provider=provider,Enabled=enabled};recipients.Add(r);
            try{var context=new ProviderContext(profile,environment,generation,g=>!disposed&&g==generation,PostCompletion);provider.SetCollectionEnabled(enabled);provider.Initialize(in context);}
            catch(Exception){r.Errors++;r.Failures++;r.Next=clock.MonotonicSeconds+1;}
        }
        public void SetEnabled(string provider,bool enabled)
        {
            var recipient=recipients.Single(x=>x.Provider.ProviderId==provider);recipient.Enabled=enabled;
            try{recipient.Provider.SetCollectionEnabled(enabled);}catch(Exception){recipient.Errors++;}
            if(!enabled)
            {
                foreach(var entry in queue)
                {
                    int before=entry.Bytes;if(entry.Pending.Remove(provider)){diagnostics.Lost(provider);recipient.Abandoned++;}
                    serializedBytes+=entry.Bytes-before;if(entry.Pending.Count==0)serializedBytes-=entry.Bytes;
                }
                queue.RemoveAll(x=>x.Pending.Count==0);
            }
        }
        public bool EnqueueGroup(IReadOnlyList<AnalyticsEnvelope> payloads)
        {
            if(disposed||payloads.Count==0)return false;
            var ids=recipients.Where(x=>x.Enabled).Select(x=>x.Provider.ProviderId).ToArray();
            if(ids.Length==0)return true;
            var entries=payloads.Select(x=>new Entry{Payload=x,Pending=new HashSet<string>(ids,StringComparer.Ordinal),Created=clock.MonotonicSeconds}).ToArray();
            int bytes=entries.Sum(x=>x.Bytes);
            while(queue.Count+entries.Length>MaximumEvents||Bytes+bytes>MaximumBytes)
            {
                int optional=queue.FindIndex(x=>x.Payload.Diagnostic);
                if(optional<0)break;
                serializedBytes-=queue[optional].Bytes;Drop(queue[optional]);queue.RemoveAt(optional);
            }
            if(queue.Count+entries.Length>MaximumEvents||Bytes+bytes>MaximumBytes)
            {
                foreach(var e in entries)Drop(e);
                diagnostics.IncompleteWindows++;diagnostics.CheckpointPending=true;return false;
            }
            queue.AddRange(entries);serializedBytes+=bytes;return true;
        }
        void Drop(Entry e)
        {
            if(e.Payload.Diagnostic)diagnostics.OmittedP1++;else diagnostics.DroppedCore++;
            foreach(var id in e.Pending){diagnostics.Lost(id);var r=recipients.FirstOrDefault(x=>x.Provider.ProviderId==id);if(r!=null)r.Abandoned++;}
        }
        public int Pump(int maxSubmissions=4,double budgetMilliseconds=0.2)
        {
            if(disposed||recipients.Count==0)return 0;
            int submitted=0,visited=0;var timer=Stopwatch.StartNew();
            for(int i=0;i<4&&timer.Elapsed.TotalMilliseconds<budgetMilliseconds;i++)
            {
                Action completion;lock(completionGate){if(completions.Count==0)break;completion=completions.Dequeue();}
                try{completion();}catch(Exception){diagnostics.Invalid++;}
            }
            while(submitted<Math.Min(4,maxSubmissions)&&visited<recipients.Count*4)
            {
                if(timer.Elapsed.TotalMilliseconds>=budgetMilliseconds)break;
                var recipient=recipients[cursor++%recipients.Count];visited++;
                if(!recipient.Enabled||clock.MonotonicSeconds<recipient.Next)continue;
                try{if(recipient.Provider.State!=ProviderState.Ready)continue;}catch(Exception){recipient.Errors++;Backoff(recipient);continue;}
                var entry=queue.FirstOrDefault(x=>x.Pending.Contains(recipient.Provider.ProviderId));
                if(entry==null)continue;
                submitted++;
                SubmitResult result;
                try{result=recipient.Provider.TrySubmit(entry.Payload);}catch(Exception){recipient.Errors++;result=SubmitResult.RetryLater;}
                if(result==SubmitResult.RetryLater){recipient.Retries++;Backoff(recipient);continue;}
                if(result!=SubmitResult.AcceptedBySdk&&result!=SubmitResult.Rejected)result=SubmitResult.Rejected;
                recipient.Failures=0;recipient.Next=0;
                int beforeBytes=entry.Bytes;entry.Pending.Remove(recipient.Provider.ProviderId);serializedBytes+=entry.Bytes-beforeBytes;
                if(result==SubmitResult.Rejected){recipient.Rejected++;diagnostics.Lost(recipient.Provider.ProviderId);}else recipient.Accepted++;
                if(entry.Pending.Count==0){serializedBytes-=entry.Bytes;queue.Remove(entry);}
            }
            return submitted;
        }
        bool PostCompletion(long token,Action completion)
        {
            if(completion==null)return false;
            lock(completionGate)
            {
                if(disposed||token!=generation)return false;
                if(completions.Count>=64){diagnostics.Invalid++;return false;}
                completions.Enqueue(completion);return true;
            }
        }
        void Backoff(Recipient r)
        {
            r.Failures=Math.Min(16,r.Failures+1);
            r.Next=clock.MonotonicSeconds+Math.Min(300,Math.Pow(2,r.Failures-1));
        }
        internal IReadOnlyList<Entry> Capture()=>queue;
        internal List<StoredProvider> CaptureProviders()=>recipients.Select(r=>new StoredProvider{Id=r.Provider.ProviderId,Failures=r.Failures,Delay=Math.Max(0,r.Next-clock.MonotonicSeconds),Accepted=r.Accepted,Rejected=r.Rejected,Abandoned=r.Abandoned,Retries=r.Retries,Errors=r.Errors}).ToList();
        internal void RestoreProviders(IEnumerable<StoredProvider> saved)
        {
            foreach(var s in saved)
            {
                var r=recipients.FirstOrDefault(x=>x.Provider.ProviderId==s.Id);if(r==null)continue;
                r.Failures=Math.Max(0,Math.Min(16,s.Failures));r.Next=clock.MonotonicSeconds+Math.Max(0,Math.Min(300,s.Delay));
                r.Accepted=s.Accepted;r.Rejected=s.Rejected;r.Abandoned=s.Abandoned;r.Retries=s.Retries;r.Errors=s.Errors;
            }
        }
        public string ManifestRecipients()
        {
            return "["+string.Join(",",recipients.Select(r=>
            {
                string status;try{status=r.Provider.State.ToString();}catch(Exception){status="error";}
                return "{\"provider_id\":"+CanonicalJson.Quote(r.Provider.ProviderId)+",\"enabled\":"+(r.Enabled?"true":"false")+",\"state\":"+CanonicalJson.Quote(status)+",\"accepted_by_sdk\":"+r.Accepted+",\"rejected\":"+r.Rejected+",\"abandoned\":"+r.Abandoned+",\"retries\":"+r.Retries+",\"exceptions\":"+r.Errors+",\"pending\":"+queue.Count(e=>e.Pending.Contains(r.Provider.ProviderId))+"}";
            }))+ "]";
        }
        internal void Restore(IEnumerable<Entry> saved)
        {
            foreach(var entry in saved)
            {
                entry.Pending.RemoveWhere(id=>{bool remove=!recipients.Any(x=>x.Enabled&&x.Provider.ProviderId==id);if(remove)diagnostics.Lost(id);return remove;});
                if(entry.Pending.Count==0)continue;
                if(queue.Count>=MaximumEvents||Bytes+entry.Bytes>MaximumBytes){Drop(entry);continue;}
                entry.Created=clock.MonotonicSeconds;queue.Add(entry);serializedBytes+=entry.Bytes;
            }
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;generation++;
            lock(completionGate)completions.Clear();
            foreach(var r in recipients)try{r.Provider.Shutdown();}catch(Exception){diagnostics.Lost(r.Provider.ProviderId);}
            recipients.Clear();queue.Clear();serializedBytes=0;
        }
    }
}
