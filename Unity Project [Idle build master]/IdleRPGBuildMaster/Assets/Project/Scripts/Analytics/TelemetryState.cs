using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;

namespace IBM.Analytics
{
    // Separate versioned telemetry generation. Never written into the game save.
    public sealed class TelemetryState
    {
        public int Schema=2;
        public string Profile,Installation=Guid.NewGuid().ToString("N"),Run,Visit,Build="none",Factor="none",Fingerprint,LastCheckpointBuild,FactorFingerprint,ExpSpent="0e0";
        public long ReservedSequence,RunNo;
        public long VisitCount;
        public int LedgerVersion;
        public long LastRevision,LastSim,CreatedUtcTicks,LastVisitEndUtcTicks;
        public string LastExp,LastRp;public long LastDiamonds;
        public int OfferPool;
        public double AccountActive,RunActive,VisitActive,ActivitySeconds,CombatSeconds,DownedSeconds,ChoiceSeconds,IdleSeconds,StageSeconds,StageCombat,EconomySeconds,HealthSeconds,SaveSeconds;
        public string Stage,StageBuild="none",Mode="push";
        public long Clears,Downs,Skipped;
        public bool VisitOpen,ProfileObserved,VisitOriginKnown;
        public double EndlessActive,EndlessCombat;
        public long EndlessClears,EndlessDowns;
        public List<string> RecentOperations=new List<string>();
        public List<string> BossCheckpoints=new List<string>();
        public Dictionary<string,WalletWindow> Wallets=new Dictionary<string,WalletWindow>();
        public Dictionary<string,StatWindow> Stats=new Dictionary<string,StatWindow>();
        public Dictionary<string,GearWindow> Gear=new Dictionary<string,GearWindow>();
        public Dictionary<string,double> EarnedAt=new Dictionary<string,double>();
        public BossWindow Boss;
        public string DownId,Offer;
        public bool DownTimingKnown;
        public long DownSim;
        public string Preview;
        public string PreviewVisit;
        public List<string> ViewedScreens=new List<string>();
        public string CurrentScreen="none";
        public List<string> TutorialPhases=new List<string>();
        public Dictionary<string,double> TutorialStartedAt=new Dictionary<string,double>();
        public double LastMilestoneActive;
        public double NoProgress;
        public double OrdinaryWallSeconds;
        public Dictionary<string,DiagnosticWindow> Symptoms=new Dictionary<string,DiagnosticWindow>();
        public Dictionary<string,DiagnosticWindow> Rejections=new Dictionary<string,DiagnosticWindow>();
        public double OfferAt;
        public bool OfferTimeKnown;
        public List<StoredEvent> Outbox=new List<StoredEvent>();
        public List<StoredProvider> Providers=new List<StoredProvider>();
        public Dictionary<string,long> ProviderLosses=new Dictionary<string,long>();
        public long DroppedCore,Invalid,OmittedP1,Incomplete,ArchiveErrors;
        public long Emitted,PayloadBytes,StoreErrors,Recovered;
        public long VolumeStartEmitted;public double VolumeStartActive;public bool VolumeWarned;
        public bool CheckpointPending;
        public TelemetryState Copy()
        {
            var copy=(TelemetryState)MemberwiseClone();
            copy.RecentOperations=new List<string>(RecentOperations);copy.BossCheckpoints=new List<string>(BossCheckpoints);
            copy.ViewedScreens=new List<string>(ViewedScreens);copy.TutorialPhases=new List<string>(TutorialPhases);
            copy.TutorialStartedAt=new Dictionary<string,double>(TutorialStartedAt);
            copy.Wallets=Wallets.ToDictionary(x=>x.Key,x=>x.Value.Copy());copy.Stats=Stats.ToDictionary(x=>x.Key,x=>x.Value.Copy());copy.Gear=Gear.ToDictionary(x=>x.Key,x=>x.Value.Copy());
            copy.EarnedAt=new Dictionary<string,double>(EarnedAt);copy.Boss=Boss?.Copy();
            copy.Symptoms=Symptoms.ToDictionary(x=>x.Key,x=>x.Value.Copy());copy.Rejections=Rejections.ToDictionary(x=>x.Key,x=>x.Value.Copy());
            copy.Outbox=new List<StoredEvent>(Outbox);copy.Providers=new List<StoredProvider>(Providers);copy.ProviderLosses=new Dictionary<string,long>(ProviderLosses);return copy;
        }
    }
    public sealed class WalletWindow
    {
        public string Before,After,Earned="0e0",Spent="0e0",Discarded="0e0";
        public double StartSeconds;
        public Dictionary<string,FlowWindow> Flows=new Dictionary<string,FlowWindow>();
        public WalletWindow Copy(){var c=(WalletWindow)MemberwiseClone();c.Flows=Flows.ToDictionary(x=>x.Key,x=>x.Value.Copy());return c;}
    }
    public sealed class FlowWindow {public string Amount="0e0";public long Count;public FlowWindow Copy()=>(FlowWindow)MemberwiseClone();}
    public sealed class DiagnosticWindow {public string First,Second,Third;public long Count;public DiagnosticWindow Copy()=>(DiagnosticWindow)MemberwiseClone();}
    public sealed class StatWindow {public string Stat,BeforeBuild,AfterBuild,Cost="0e0",Mode;public long Start,End,Clicks;public StatWindow Copy()=>(StatWindow)MemberwiseClone();}
    public sealed class GearWindow {public string Source;public int Location,Rarity;public long Count,Named,Queued,Sold;public GearWindow Copy()=>(GearWindow)MemberwiseClone();}
    public sealed class BossWindow
    {
        public string Attempt,Id,Build,Phase,HpStart,HpEnd,MinMax,InitialMax,Direct="0e0",Reactive="0e0",Dot="0e0",MaxHp="0e0",Heal="0e0";
        public double StartedUtc,Active,Downed,WallSeconds,WallDowned,WallStartRatio,MinRatio=1;
        public long Downs,Resumes,Attempts,Hits,Incoming,PeakP013,PeakP020;
        public long WallDowns,WallRevives;
        public double WallRecoveryTotal,WallRecoveryMax;
        public bool BuildChanged,HasMechanic;
        public List<string> Phases=new List<string>();
        public BossWindow Copy(){var c=(BossWindow)MemberwiseClone();c.Phases=new List<string>(Phases);return c;}
    }
    public sealed class StoredParameter {public string Name,Text,Type;public long Integer;public double Number;}
    public sealed class StoredProvider {public string Id;public int Failures;public double Delay;public long Accepted,Rejected,Abandoned,Retries,Errors;}
    public sealed class StoredEvent
    {
        public string Name;public List<string> Recipients=new List<string>();public List<StoredParameter> Values=new List<StoredParameter>();
        internal static StoredEvent Capture(ProviderRouter.Entry e)
        {
            var result=new StoredEvent{Name=e.Payload.Name,Recipients=e.Pending.ToList()};
            foreach(var p in e.Payload.Values)
            {
                var v=new StoredParameter{Name=p.Key};
                if(p.Value is string s){v.Type="string";v.Text=s;}else if(p.Value is long l){v.Type="int";v.Integer=l;}else{v.Type="double";v.Number=(double)p.Value;}
                result.Values.Add(v);
            }
            return result;
        }
        internal ProviderRouter.Entry Restore()
        {
            var values=new Dictionary<string,object>();
            foreach(var p in Values)values.Add(p.Name,p.Type=="string"?(object)p.Text:p.Type=="int"?(object)p.Integer:p.Number);
            return new ProviderRouter.Entry{Payload=EventFactory.Create(Name,values),Pending=new HashSet<string>(Recipients,StringComparer.Ordinal)};
        }
    }
    public static class TelemetryStateCodec
    {
        public static byte[] Encode(TelemetryState state)
        {using(var stream=new MemoryStream()){new DataContractJsonSerializer(typeof(TelemetryState)).WriteObject(stream,state);return stream.ToArray();}}
        public static TelemetryState Decode(byte[] bytes)
        {
            if(bytes==null)return null;if(bytes.Length>8*1024*1024)throw new InvalidDataException("Telemetry state too large");
            using(var stream=new MemoryStream(bytes))
            {
                var result=(TelemetryState)new DataContractJsonSerializer(typeof(TelemetryState)).ReadObject(stream);
                if(result.TutorialStartedAt==null)result.TutorialStartedAt=new Dictionary<string,double>();
                if(result.Schema!=2||result.Outbox.Count>2000||result.RecentOperations.Count>1024||result.Wallets.Count>3||result.Stats.Count>4||result.Gear.Count>64||result.ReservedSequence<0||string.IsNullOrEmpty(result.Installation))throw new InvalidDataException("Telemetry bounds");
                return result;
            }
        }
    }
}
