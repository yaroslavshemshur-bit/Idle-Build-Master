using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Analytics
{
    internal static class EconomyAccumulator
    {
        static GameNumber N(string text)=>NumberEncoding.Decode(text);
        static string S(GameNumber value)=>NumberEncoding.Encode(value);
        static string Add(string a,GameNumber b)=>S(N(a).Add(b));
        public static void Add(TelemetryState state,string currency,GameNumber before,GameNumber after,string reason,bool discarded=false)
        {
            if(before==after)return;
            if(currency!="EXP"&&currency!="RP"&&currency!="diamonds")throw new ArgumentException("Unknown wallet");
            if(!state.Wallets.TryGetValue(currency,out var window))
            {window=new WalletWindow{Before=S(before),After=S(before)};state.Wallets.Add(currency,window);}
            if(N(window.After)!=before)throw new InvalidOperationException("Wallet discontinuity");
            var delta=after.Subtract(before);bool income=delta.Coefficient.Sign>0;
            if(!income)delta=GameNumber.Zero.Subtract(delta);
            string direction=income?"earned":discarded?"discarded":"spent";
            if(income)window.Earned=Add(window.Earned,delta);else if(discarded)window.Discarded=Add(window.Discarded,delta);else window.Spent=Add(window.Spent,delta);
            window.After=S(after);string key=direction+"|"+reason;
            if(!window.Flows.TryGetValue(key,out var flow))
            {if(window.Flows.Count>=32)throw new InvalidOperationException("Flow cardinality");flow=new FlowWindow();window.Flows.Add(key,flow);}
            flow.Amount=Add(flow.Amount,delta);flow.Count++;
        }
        public static void Validate(WalletWindow wallet)
        {if(N(wallet.Before).Add(N(wallet.Earned)).Subtract(N(wallet.Spent)).Subtract(N(wallet.Discarded))!=N(wallet.After))throw new InvalidOperationException("Wallet invariant");}
        public static void Spend(TelemetryState state,string currency,GameNumber before,GameNumber after,GameNumber amount,string reason)
        {
            if(amount.IsZero)return;
            if(before.Subtract(amount)!=after)throw new InvalidOperationException("Confirmed spend mismatch");
            if(!state.Wallets.TryGetValue(currency,out var w)){w=new WalletWindow{Before=S(before),After=S(before)};state.Wallets.Add(currency,w);}
            if(N(w.After)!=before)throw new InvalidOperationException("Spend discontinuity");
            w.After=S(after);w.Spent=Add(w.Spent,amount);string key="spent|"+reason;
            if(!w.Flows.TryGetValue(key,out var f)){f=new FlowWindow();w.Flows.Add(key,f);}f.Amount=Add(f.Amount,amount);f.Count++;
            PrecisionAdjustment(w,NumberEncoding.RoundingAdjustment(before,amount,after,true));
        }
        public static void Earn(TelemetryState state,string currency,GameNumber before,GameNumber after,GameNumber amount,string reason)
        {
            if(amount.IsZero)return;
            if(before.Add(amount)!=after)throw new InvalidOperationException("Confirmed income mismatch");
            if(!state.Wallets.TryGetValue(currency,out var w)){w=new WalletWindow{Before=S(before),After=S(before)};state.Wallets.Add(currency,w);}
            if(N(w.After)!=before)throw new InvalidOperationException("Income discontinuity");
            w.After=S(after);w.Earned=Add(w.Earned,amount);string key="earned|"+reason;
            if(!w.Flows.TryGetValue(key,out var f)){f=new FlowWindow();w.Flows.Add(key,f);}f.Amount=Add(f.Amount,amount);f.Count++;
            PrecisionAdjustment(w,NumberEncoding.RoundingAdjustment(before,amount,after,false));
        }
        static void PrecisionAdjustment(WalletWindow w,GameNumber adjustment)
        {
            if(adjustment.IsZero)return;bool earned=adjustment.Coefficient.Sign>0;
            var amount=earned?adjustment:GameNumber.Zero.Subtract(adjustment);
            if(earned)w.Earned=Add(w.Earned,amount);else w.Discarded=Add(w.Discarded,amount);
            string key=(earned?"earned":"discarded")+"|adjustment";
            if(!w.Flows.TryGetValue(key,out var f)){f=new FlowWindow();w.Flows.Add(key,f);}f.Amount=Add(f.Amount,amount);f.Count++;
        }
    }
}
