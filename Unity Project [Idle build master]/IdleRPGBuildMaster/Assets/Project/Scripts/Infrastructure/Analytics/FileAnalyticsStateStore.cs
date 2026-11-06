using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using IBM.Analytics;
using System.Threading;
using System.Threading.Tasks;

namespace IBM.Infrastructure
{
    // Two atomic generations with checksums. Corrupt newest falls back to retained previous.
    public sealed class FileAnalyticsStateStore:IAnalyticsStateStore,IAnalyticsBackgroundStore
    {
        readonly string directory,path;
        readonly object gate=new object();TelemetryState pending;Task worker;long failures;
        public long FailureCount=>Interlocked.Read(ref failures);
        public FileAnalyticsStateStore(string directory){this.directory=directory;path=Path.Combine(directory,"telemetry.state");}
        static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");}
        static byte[] Load(string file)
        {
            if(!File.Exists(file))return null;
            var bytes=File.ReadAllBytes(file);if(bytes.Length<65)throw new InvalidDataException("Truncated telemetry generation");
            string expected=Encoding.ASCII.GetString(bytes,0,64);var payload=new byte[bytes.Length-65];Buffer.BlockCopy(bytes,65,payload,0,payload.Length);
            if(Hash(payload)!=expected)throw new InvalidDataException("Telemetry checksum mismatch");return payload;
        }
        public byte[] Read()
        {
            FlushPending();
            try{return Load(path)??Load(path+".previous");}
            catch(InvalidDataException){var backup=Load(path+".previous");if(backup==null)throw;return backup;}
        }
        public void Schedule(TelemetryState immutableState)
        {
            lock(gate)
            {
                pending=immutableState;
                if(worker!=null&&!worker.IsCompleted)return;
                worker=Task.Run(()=>
                {
                    while(true)
                    {
                        TelemetryState next;lock(gate){next=pending;pending=null;if(next==null){worker=null;return;}}
                        try{Write(TelemetryStateCodec.Encode(next));}catch(Exception){Interlocked.Increment(ref failures);}
                    }
                });
            }
        }
        public void FlushPending(){Task active;lock(gate)active=worker;active?.GetAwaiter().GetResult();}
        public void Write(byte[] bytes)
        {
            Directory.CreateDirectory(directory);string temporary=path+".next";
            using(var stream=new FileStream(temporary,FileMode.Create,FileAccess.Write,FileShare.None))
            {var header=Encoding.ASCII.GetBytes(Hash(bytes)+"\n");stream.Write(header,0,header.Length);stream.Write(bytes,0,bytes.Length);stream.Flush(true);}
            if(File.Exists(path))File.Replace(temporary,path,path+".previous");else File.Move(temporary,path);
        }
        public long ReserveSequence(string installation,long minimumExclusive,int count)
        {
            Directory.CreateDirectory(directory);string reservation=Path.Combine(directory,"sequence.reserve");
            long prior=0;
            if(File.Exists(reservation))
            {
                string[] fields=File.ReadAllText(reservation).Split('|');
                if(fields.Length!=3||Hash(Encoding.UTF8.GetBytes(fields[0]+"|"+fields[1]))!=fields[2]||!long.TryParse(fields[1],out prior))throw new InvalidDataException("Sequence reservation corrupt; issuance stopped");
                if(fields[0]!=installation)prior=0;
            }
            long next=checked(Math.Max(prior,minimumExclusive)+count);string body=installation+"|"+next.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string temporary=reservation+".next";
            using(var stream=new FileStream(temporary,FileMode.Create,FileAccess.Write,FileShare.None))
            {byte[] bytes=Encoding.UTF8.GetBytes(body+"|"+Hash(Encoding.UTF8.GetBytes(body)));stream.Write(bytes,0,bytes.Length);stream.Flush(true);}
            if(File.Exists(reservation))File.Replace(temporary,reservation,null);else File.Move(temporary,reservation);
            return next;
        }
        public void Delete(){FlushPending();foreach(string suffix in new[]{"",".previous",".next"})if(File.Exists(path+suffix))File.Delete(path+suffix);}
    }
}
