using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Presentation.UI
{
    // UI clock only. Group damage by actor and critical level, with a separate bucket for healing.
    public sealed class DamageNumberAccumulator
    {
        sealed class Bucket{public ulong actor;public bool healing;public int criticalLevel;public GameNumber total;public double due;}
        readonly List<Bucket> pending=new List<Bucket>();readonly double window;
        public event Action<ulong,GameNumber,bool> Shown;
        public event Action<ulong,GameNumber,bool,int> DetailedShown;
        public DamageNumberAccumulator(double window){if(window<=0)throw new ArgumentOutOfRangeException(nameof(window));this.window=window;}
        public void Add(ulong actor,GameNumber amount,bool healing,double now,bool reduced,int criticalLevel=0)
        {
            if(amount.CompareTo(GameNumber.Zero)<=0)return;
            Tick(now);
            if(!reduced){Publish(actor,amount,healing,criticalLevel);return;}
            foreach(var b in pending)if(b.actor==actor&&b.healing==healing&&b.criticalLevel==criticalLevel){b.total=b.total.Add(amount);return;}
            pending.Add(new Bucket{actor=actor,healing=healing,criticalLevel=criticalLevel,total=amount,due=now+window});
        }
        public void Tick(double now){for(int i=0;i<pending.Count;){if(pending[i].due<=now)Emit(i);else i++;}}
        public void Flush(ulong actor){for(int i=0;i<pending.Count;){if(pending[i].actor==actor)Emit(i);else i++;}}
        public void FlushAll(){while(pending.Count>0)Emit(0);}
        public void Clear()=>pending.Clear();
        void Emit(int i){var b=pending[i];pending.RemoveAt(i);Publish(b.actor,b.total,b.healing,b.criticalLevel);}
        void Publish(ulong actor,GameNumber amount,bool healing,int criticalLevel)
        {
            DetailedShown?.Invoke(actor,amount,healing,criticalLevel);
            Shown?.Invoke(actor,amount,healing);
        }
    }
}
