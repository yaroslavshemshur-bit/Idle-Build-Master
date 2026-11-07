using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using IBM.Domain;

namespace IBM.Analytics
{
    public interface IAnalyticsClock { double MonotonicSeconds {get;} DateTime UtcNow {get;} }
    public sealed class SystemAnalyticsClock:IAnalyticsClock
    {
        readonly System.Diagnostics.Stopwatch watch=System.Diagnostics.Stopwatch.StartNew();
        public double MonotonicSeconds=>watch.Elapsed.TotalSeconds;
        public DateTime UtcNow=>DateTime.UtcNow;
    }
    public sealed class FakeClock:IAnalyticsClock
    {
        public double MonotonicSeconds {get;set;}
        public DateTime UtcNow {get;set;}=new DateTime(2026,11,5,0,0,0,DateTimeKind.Utc);
        public void Advance(double seconds){MonotonicSeconds+=seconds;UtcNow=UtcNow.AddSeconds(seconds);}
    }
    public static class NumberEncoding
    {
        public static string Encode(GameNumber n)=>n.Coefficient.ToString(CultureInfo.InvariantCulture)+"e"+n.Exponent.ToString(CultureInfo.InvariantCulture);
        public static GameNumber Decode(string s){var i=s.IndexOf('e');if(i<=0)throw new FormatException();return GameNumber.ParseCanonical(s.Substring(0,i),s.Substring(i+1));}
        public static GameNumber RoundingAdjustment(GameNumber before,GameNumber amount,GameNumber after,bool spending)
        {
            // Describe existing 34-digit wallet rounding without changing the wallet.
            // Use bounded integer alignment; extreme gaps cancel the unchanged large operand.
            if(before.IsZero&&amount.IsZero&&after.IsZero)return GameNumber.Zero;
            decimal low=Math.Min(before.IsZero?long.MaxValue:before.Exponent,Math.Min(amount.IsZero?long.MaxValue:amount.Exponent,after.IsZero?long.MaxValue:after.Exponent));
            decimal high=Math.Max(before.IsZero?long.MinValue:before.Exponent,Math.Max(amount.IsZero?long.MinValue:amount.Exponent,after.IsZero?long.MinValue:after.Exponent));
            if(high-low>128)
            {
                if(after==before)return spending?amount:GameNumber.Zero.Subtract(amount);
                if(!spending&&after==amount)return GameNumber.Zero.Subtract(before);
                throw new InvalidOperationException("Unrepresentable wallet rounding adjustment");
            }
            System.Numerics.BigInteger Scale(GameNumber n)=>n.IsZero?System.Numerics.BigInteger.Zero:n.Coefficient*System.Numerics.BigInteger.Pow(10,(int)(n.Exponent-low));
            var coefficient=Scale(after)-Scale(before)+(spending?Scale(amount):-Scale(amount));
            return GameNumber.Create(coefficient,(long)low);
        }
    }
    public sealed class FieldDefinition
    {
        public readonly string Name,Type;public readonly bool Required;
        public FieldDefinition(string name,string type,bool required){Name=name;Type=type;Required=required;}
    }
    public sealed class EventDefinition
    {
        public readonly string Name;public readonly bool Diagnostic;public readonly IReadOnlyList<FieldDefinition> Fields;
        public EventDefinition(string name,bool diagnostic,FieldDefinition[] fields){Name=name;Diagnostic=diagnostic;Fields=Array.AsReadOnly(fields);}
    }
    public static class Parameters
    {
        public static Dictionary<string,object> Of(params object[] pairs)
        {
            if(pairs.Length%2!=0)throw new ArgumentException("Key/value pairs required.");
            var result=new Dictionary<string,object>(StringComparer.Ordinal);
            for(int i=0;i<pairs.Length;i+=2)
            {
                object v=pairs[i+1];
                if(v is GameNumber n)v=NumberEncoding.Encode(n);
                else if(v is int i32)v=(long)i32;
                else if(v is bool b)v=b?1L:0L;
                result.Add((string)pairs[i],v??"none");
            }
            return result;
        }
    }
    public sealed class AnalyticsEnvelope
    {
        public string Name {get;}public string EventId=>(string)Values["event_id"];
        public bool Diagnostic {get;}public IReadOnlyDictionary<string,object> Values {get;}
        string json;
        public string Json=>json??(json=CanonicalJson.Event(Name,Values));
        public int Utf8Bytes {get;}
        internal AnalyticsEnvelope(string name,bool diagnostic,IDictionary<string,object> values)
        {
            Name=name;Diagnostic=diagnostic;Values=new ReadOnlyDictionary<string,object>(new Dictionary<string,object>(values));
            Utf8Bytes=CanonicalJson.MeasureEvent(name,Values);
        }
    }
    public static class EventFactory
    {
        static readonly Dictionary<string,EventDefinition> schema=EventSchema.All.ToDictionary(x=>x.Name,StringComparer.Ordinal);
        static readonly Dictionary<string,EventDefinition> legacy=EventSchema.ChangedSinceV2.ToDictionary(x=>x.Name,StringComparer.Ordinal);
        public static AnalyticsEnvelope Create(string name,IDictionary<string,object> values)
        {
            if(!schema.TryGetValue(name,out var definition)||name.Length>40)throw new ArgumentException("Unknown event: "+name);
            if(!values.TryGetValue("schema_v",out var version)||!(version is long v)||
                (v!=EventSchema.Version&&(v!=2||name=="endless_slice")))throw new ArgumentException("Schema version");
            if(v==2&&legacy.TryGetValue(name,out var oldDefinition))definition=oldDefinition;
            if(values.Count>25||values.Count!=definition.Fields.Count)throw new ArgumentException("Wrong parameter count: "+name);
            foreach(var field in definition.Fields)
            {
                if(!values.TryGetValue(field.Name,out var value)){if(field.Required)throw new ArgumentException("Missing "+field.Name);continue;}
                bool valid=field.Type=="string"?value is string str&&str.Length<=100:
                    field.Type=="int"?value is long:value is double d&&!double.IsNaN(d)&&!double.IsInfinity(d);
                if(!valid)throw new ArgumentException("Invalid "+name+"."+field.Name);
            }
            return new AnalyticsEnvelope(name,definition.Diagnostic,values);
        }
    }
    public static class CanonicalJson
    {
        static int QuoteBytes(string value)
        {
            int size=2+Encoding.UTF8.GetByteCount(value);
            foreach(char c in value)if(c=='"'||c=='\\'||c=='\n'||c=='\r'||c=='\t')size++;else if(c<32)size+=5;
            return size;
        }
        public static int MeasureEvent(string name,IReadOnlyDictionary<string,object> values)
        {
            int size=QuoteBytes(name)+25;bool first=true;
            foreach(var p in values)
            {if(!first)size++;first=false;size+=QuoteBytes(p.Key)+1+(p.Value is string s?QuoteBytes(s):Encoding.UTF8.GetByteCount(Convert.ToString(p.Value,CultureInfo.InvariantCulture)));}
            return size;
        }
        public static string Quote(string s)
        {
            var b=new StringBuilder("\"");foreach(char c in s)
            {switch(c){case '"':b.Append("\\\"");break;case '\\':b.Append("\\\\");break;case '\n':b.Append("\\n");break;case '\r':b.Append("\\r");break;case '\t':b.Append("\\t");break;default:if(c<32)b.Append("\\u"+((int)c).ToString("x4"));else b.Append(c);break;}}
            return b.Append('"').ToString();
        }
        public static string Event(string name,IReadOnlyDictionary<string,object> values)
        {
            var b=new StringBuilder("{\"name\":").Append(Quote(name)).Append(",\"parameters\":{");bool first=true;
            foreach(var p in values.OrderBy(x=>x.Key,StringComparer.Ordinal))
            {
                if(!first)b.Append(',');first=false;b.Append(Quote(p.Key)).Append(':');
                b.Append(p.Value is string s?Quote(s):Convert.ToString(p.Value,CultureInfo.InvariantCulture));
            }
            return b.Append("}}").ToString();
        }
    }
    public interface IAnalyticsStateStore
    {
        byte[] Read();void Write(byte[] data);void Delete();
        long ReserveSequence(string installation,long minimumExclusive,int count);
    }
    public interface IAnalyticsBackgroundStore
    {
        void Schedule(TelemetryState immutableState);void FlushPending();long FailureCount {get;}
    }
    public sealed class MemoryAnalyticsStore:IAnalyticsStateStore
    {
        public byte[] Data;public bool FailWrites;
        readonly Dictionary<string,long> reservations=new Dictionary<string,long>();
        public byte[] Read()=>Data==null?null:(byte[])Data.Clone();
        public void Write(byte[] data){if(FailWrites)throw new System.IO.IOException("Simulated storage failure");Data=(byte[])data.Clone();}
        public void Delete(){Data=null;}
        public long ReserveSequence(string installation,long minimumExclusive,int count)
        {if(FailWrites)throw new System.IO.IOException("Sequence reservation failed");reservations.TryGetValue(installation,out long prior);long next=checked(Math.Max(prior,minimumExclusive)+count);reservations[installation]=next;return next;}
    }
    public interface IAnalyticsArchive:IDisposable
    {
        bool Enabled {get;}long Bytes {get;}bool Full {get;}
        void Append(AnalyticsEnvelope envelope);void Flush();void Delete();string Export(string destination,string manifest);
    }
    public sealed class AnalyticsDiagnostics
    {
        public long Emitted,Invalid,DroppedCore,OmittedP1,IncompleteWindows,StoreErrors,ArchiveErrors,Recovered,PayloadBytes;
        public bool CheckpointPending;
        public long VolumeWarnings;
        public readonly Dictionary<string,long> ProviderLosses=new Dictionary<string,long>(StringComparer.Ordinal);
        public void Lost(string provider){ProviderLosses.TryGetValue(provider,out long n);ProviderLosses[provider]=n+1;}
    }
}
