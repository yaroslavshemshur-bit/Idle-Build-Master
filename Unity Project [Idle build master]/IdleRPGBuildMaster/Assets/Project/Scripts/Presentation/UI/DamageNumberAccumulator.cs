using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Presentation.UI
{
    // UI clock only. Damage and healing have independent buckets per actor.
    public sealed class DamageNumberAccumulator
    {
        sealed class Bucket{public ulong actor;public bool healing;public GameNumber total;public double due;}
        readonly List<Bucket> pending=new List<Bucket>();readonly double window;
        public event Action<ulong,GameNumber,bool> Shown;
        public DamageNumberAccumulator(double window){if(window<=0)throw new ArgumentOutOfRangeException(nameof(window));this.window=window;}
        public void Add(ulong actor,GameNumber amount,bool healing,double now,bool reduced)
        {
            if(amount.CompareTo(GameNumber.Zero)<=0)return;
            Tick(now);
            if(!reduced){Shown?.Invoke(actor,amount,healing);return;}
            foreach(var b in pending)if(b.actor==actor&&b.healing==healing){b.total=b.total.Add(amount);return;}
            pending.Add(new Bucket{actor=actor,healing=healing,total=amount,due=now+window});
        }
        public void Tick(double now){for(int i=0;i<pending.Count;){if(pending[i].due<=now)Emit(i);else i++;}}
        public void Flush(ulong actor){for(int i=0;i<pending.Count;){if(pending[i].actor==actor)Emit(i);else i++;}}
        public void FlushAll(){while(pending.Count>0)Emit(0);}
        public void Clear()=>pending.Clear();
        void Emit(int i){var b=pending[i];pending.RemoveAt(i);Shown?.Invoke(b.actor,b.total,b.healing);}
    }
}
