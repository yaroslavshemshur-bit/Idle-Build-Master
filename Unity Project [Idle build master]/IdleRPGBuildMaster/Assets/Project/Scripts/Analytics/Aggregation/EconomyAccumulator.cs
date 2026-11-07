using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using IBM.Domain;

namespace IBM.Analytics
{
    // Preserve the game's rounded balances and sum confirmed flows exactly.
    internal sealed class EconomyAccumulator
    {
        const string Zero="0e0";
        readonly TelemetryState state;
        readonly Action<string> flush;
        public EconomyAccumulator(TelemetryState state,Action<string> flush){this.state=state;this.flush=flush;}
        static string Encode(GameNumber value)=>NumberEncoding.Encode(value);
        static string Negate(string value)=>value==Zero?Zero:value[0]=='-'?value.Substring(1):"-"+value;

        static string Sum(params string[] values)
        {
            var terms=new SortedDictionary<long,BigInteger>();
            foreach(var value in values)
            {
                if(value==Zero)continue;
                int separator=value.IndexOf('e');
                long exponent=long.Parse(value.Substring(separator+1),CultureInfo.InvariantCulture);
                terms.TryGetValue(exponent,out var coefficient);
                terms[exponent]=coefficient+BigInteger.Parse(value.Substring(0,separator),CultureInfo.InvariantCulture);
            }
            long origin=0;
            BigInteger total=0;
            foreach(var term in terms.Reverse())
            {
                if(term.Value.IsZero)continue;
                if(total.IsZero){origin=term.Key;total=term.Value;continue;}
                // Lower terms across this gap cannot cancel the high digits.
                decimal gap=(decimal)origin-term.Key;
                if(gap>128)return null;
                total=total*BigInteger.Pow(10,(int)gap)+term.Value;
                origin=term.Key;
            }
            if(total.IsZero)return Zero;
            while(origin<long.MaxValue&&total%10==0){total/=10;origin++;}
            string result=total.ToString(CultureInfo.InvariantCulture)+"e"+origin.ToString(CultureInfo.InvariantCulture);
            return result.Length<=100?result:null;
        }

        public void Add(string currency,GameNumber before,GameNumber after,string reason,bool discarded=false)
        {
            if(before==after)return;
            string start=Encode(before),end=Encode(after);
            bool income=after.CompareTo(before)>0;
            string delta=income?Sum(end,Negate(start)):Sum(start,Negate(end));
            string sink=(discarded?"discarded":"spent")+"|"+reason;
            if(delta!=null)Record(currency,start,end,(income?"earned|"+reason:sink,delta));
            else Record(currency,start,end,(sink,start),("earned|"+reason,end));
        }
        public void Spend(string currency,GameNumber before,GameNumber after,GameNumber amount,string reason)
            =>Confirmed(currency,before,after,amount,reason,true);
        public void Earn(string currency,GameNumber before,GameNumber after,GameNumber amount,string reason)
            =>Confirmed(currency,before,after,amount,reason,false);
        void Confirmed(string currency,GameNumber before,GameNumber after,GameNumber amount,string reason,bool spending)
        {
            if((spending?before.Subtract(amount):before.Add(amount))!=after)
                throw new InvalidOperationException("Confirmed wallet operation mismatch");
            if(amount.IsZero)return;
            string start=Encode(before),end=Encode(after),value=Encode(amount);
            string adjustment=Sum(end,Negate(start),spending?value:Negate(value));
            if(adjustment==null)throw new InvalidOperationException("Unrepresentable wallet rounding adjustment");
            Record(currency,start,end,((spending?"spent|":"earned|")+reason,value),
                (adjustment[0]=='-'?"discarded|adjustment":"earned|adjustment",adjustment.TrimStart('-')));
        }
        void Record(string currency,string before,string after,params (string Key,string Amount)[] changes)
        {
            if(state.Wallets.TryGetValue(currency,out var current))
            {
                if(current.After!=before)throw new InvalidOperationException("Wallet discontinuity");
                if(TryRecord(current,after,changes))return;
                flush(currency);
            }
            var window=new WalletWindow{Before=before,After=before,StartSeconds=state.EconomySeconds};
            if(!TryRecord(window,after,changes))throw new InvalidOperationException("Wallet operation exceeds the field budget");
            state.Wallets.Add(currency,window);
        }
        static bool TryRecord(WalletWindow window,string after,(string Key,string Amount)[] changes)
        {
            string earned=window.Earned,spent=window.Spent,discarded=window.Discarded;
            var updated=new Dictionary<string,FlowWindow>(StringComparer.Ordinal);
            foreach(var change in changes)
            {
                if(change.Amount==Zero)continue;
                if(change.Key.StartsWith("earned|",StringComparison.Ordinal))earned=Sum(earned,change.Amount);
                else if(change.Key.StartsWith("spent|",StringComparison.Ordinal))spent=Sum(spent,change.Amount);
                else discarded=Sum(discarded,change.Amount);
                if(earned==null||spent==null||discarded==null)return false;
                if(!updated.TryGetValue(change.Key,out var flow))
                    flow=window.Flows.TryGetValue(change.Key,out var old)?old.Copy():new FlowWindow();
                flow.Amount=Sum(flow.Amount,change.Amount);
                if(flow.Amount==null)return false;
                flow.Count++;updated[change.Key]=flow;
            }
            if(window.Flows.Count+updated.Keys.Count(key=>!window.Flows.ContainsKey(key))>32)return false;
            foreach(var flow in updated)window.Flows[flow.Key]=flow.Value;
            window.Earned=earned;window.Spent=spent;window.Discarded=discarded;window.After=after;
            return true;
        }
        public static void Validate(WalletWindow wallet)
        {
            if(Sum(wallet.Before,wallet.Earned,Negate(wallet.Spent),Negate(wallet.Discarded),Negate(wallet.After))!=Zero)
                throw new InvalidOperationException("Wallet invariant");
            foreach(string direction in new[]{"earned","spent","discarded"})
            {
                string total=direction=="earned"?wallet.Earned:direction=="spent"?wallet.Spent:wallet.Discarded;
                if(Sum(wallet.Flows.Where(x=>x.Key.StartsWith(direction+"|",StringComparison.Ordinal))
                    .Select(x=>x.Value.Amount).Append(Negate(total)).ToArray())!=Zero)
                    throw new InvalidOperationException("Wallet flow invariant");
            }
        }
    }
}
