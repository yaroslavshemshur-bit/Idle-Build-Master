using System;
using System.Collections.Generic;
using System.Numerics;
using IBM.Domain;

namespace IBM.Application
{
    public sealed class ResetUpgradeDefinition
    {
        public string Id { get; }
        public int Cap { get; }
        public string Gate { get; }
        public GameNumber BasePrice { get; }
        public GameNumber Ratio { get; }
        internal ResetUpgradeDefinition(string id, long price, long ratio, string gate, int cap = int.MaxValue)
        { Id=id; BasePrice=GameNumber.FromInt64(price); Ratio=GameNumber.FromInt64(ratio); Gate=gate; Cap=cap; }
        internal ResetUpgradeDefinition(string id, GameNumber price, GameNumber ratio, string gate,int cap=int.MaxValue)
        { Id=id; BasePrice=price; Ratio=ratio; Gate=gate; Cap=cap; }
    }

    public readonly struct ResetPurchaseQuote
    {
        public readonly int Count;
        public readonly GameNumber Cost;
        public readonly bool Approximate;
        public ResetPurchaseQuote(int count, GameNumber cost,bool approximate=false) { Count=count; Cost=cost; Approximate=approximate; }
    }

    // Account effects are totals at the purchased level; never incrementally re-granted.
    public static class ResetRules
    {
        public const int RulesVersion=4;
        public static readonly IReadOnlyList<ResetUpgradeDefinition> All=Array.AsReadOnly(new[] {
            new ResetUpgradeDefinition("exp",10,2,"always"),
            new ResetUpgradeDefinition("item-stats",10,2,"always"),
            new ResetUpgradeDefinition("str",25,5,"boss1"), new ResetUpgradeDefinition("vit",25,5,"boss1"),
            new ResetUpgradeDefinition("agi",25,5,"boss1"), new ResetUpgradeDefinition("dex",25,5,"boss1"),
            new ResetUpgradeDefinition("regen",100,10,"downed"),
            new ResetUpgradeDefinition("choices",500,1000,"boss1",4),
            new ResetUpgradeDefinition("powers",10000,100000,"reset"),
            new ResetUpgradeDefinition("compression",250,50,"boss2",9),
            new ResetUpgradeDefinition("equipment",GameNumber.FromInt64(1000),GameNumber.Create(15,-1),"equipment",40),
            new ResetUpgradeDefinition("overkill",10000,10,"boss3",299),
            new ResetUpgradeDefinition("limit",100000,100,"overkill",98),
            new ResetUpgradeDefinition("amp.str",1000000,50,"boss4"),
            new ResetUpgradeDefinition("amp.vit",1000000,50,"boss4"),
            new ResetUpgradeDefinition("amp.agi",1000000,50,"boss4"),
            new ResetUpgradeDefinition("amp.dex",1000000,50,"boss4") });
        public static ResetUpgradeDefinition Find(string id) { foreach(var d in All)if(d.Id==id)return d;return null; }
        public static int Level(AccountState a,string id)=>a!=null&&a.ResetUpgrades.TryGetValue(new ContentId(id),out long n)?checked((int)n):0;
        public static bool Accessible(AccountState a,ResetUpgradeDefinition d)
        {
            switch(d.Gate)
            {
                case "always": return true;
                case "reset": return a.CompletedRunCount>0;
                case "downed": return a.CompletedRunCount>0&&a.HeroWasDowned;
                case "equipment": return CollectionRules.PortableEquipUnlocked(a);
                case "overkill": return Level(a,"overkill")>0;
                default: return a.DefeatedBosses.Contains(new ContentId("location-0"+d.Gate.Substring(4)+".boss"));
            }
        }
        public static GameNumber Pow(GameNumber basis,long n)
        {
            if(n<0)throw new ArgumentOutOfRangeException(nameof(n));
            var result=GameNumber.One;
            while(n>0){if((n&1)!=0)result=result.Multiply(basis);n>>=1;if(n>0)basis=basis.Multiply(basis);}
            return result;
        }
        public static GameNumber RoundInteger(GameNumber value,bool up)
        {
            if(value.Coefficient.Sign<0)throw new ArgumentOutOfRangeException(nameof(value));
            if(value.Exponent>=0||value.IsZero)return value;
            if(value.Order<0)return up?GameNumber.One:GameNumber.Zero;
            var divisor=BigInteger.Pow(10,checked((int)-value.Exponent));
            var integer=BigInteger.DivRem(value.Coefficient,divisor,out var rem);
            return GameNumber.Create(integer+(up&&!rem.IsZero?1:0),0);
        }
        public static GameNumber Price(ResetUpgradeDefinition d,int level)=>RoundInteger(d.BasePrice.Multiply(Pow(d.Ratio,level)),true);
        public static ResetTotalCalculation BeginTotal(ResetUpgradeDefinition d,int level,int count)=>
            new ResetTotalCalculation(new ResetPriceSeries(d),level,count);
        public static ResetQuoteCalculation BeginQuote(AccountState a,ResetUpgradeDefinition d,int batch)=>
            new ResetQuoteCalculation(d,Level(a,d.Id),batch,a.ResetPoints);

        // Display only. Neither estimated count nor cost authorizes a purchase.
        public static GameNumber PreviewTotal(ResetUpgradeDefinition d,int level,int count)
        {
            if(level<0||count<0||count>d.Cap-level)throw new ArgumentOutOfRangeException(nameof(count));
            if(count==0)return GameNumber.Zero;
            if(count==1)return Price(d,level);
            return RoundInteger(d.BasePrice.Multiply(Pow(d.Ratio,level))
                .Multiply(Pow(d.Ratio,count).Subtract(GameNumber.One)).Divide(d.Ratio.Subtract(GameNumber.One)),true);
        }
        public static ResetPurchaseQuote PreviewQuote(AccountState a,ResetUpgradeDefinition d,int batch)
        {
            if(batch!=0&&batch!=1&&batch!=10)throw new ArgumentOutOfRangeException(nameof(batch));
            int level=Level(a,d.Id), max=d.Cap-level;
            if(batch!=0)max=Math.Min(max,batch);
            if(max==0||a.ResetPoints.IsZero||Price(d,level).CompareTo(a.ResetPoints)>0)return new ResetPurchaseQuote(0,GameNumber.Zero,true);
            var delta=d.Ratio.Subtract(GameNumber.One);
            double growth=d.Ratio.CompareTo(GameNumber.FromInt64(2))<=0?LogOnePlus(delta.ToBoundedDouble()):d.Ratio.Log2();
            if(growth<=0)
            {
                var first=Price(d,level);
                int nearConstant=first.Multiply(GameNumber.FromInt64(max)).CompareTo(a.ResetPoints)<=0?max:
                    Math.Max(1,(int)Math.Floor(a.ResetPoints.Divide(first).ToBoundedDouble()));
                return new ResetPurchaseQuote(nearConstant,PreviewTotal(d,level,nearConstant),nearConstant>1);
            }
            double x=a.ResetPoints.Log2()+delta.Log2()-d.BasePrice.Log2()-level*growth;
            double estimated=(x>64?x:LogOnePlus(Math.Pow(2,x)))/growth;
            int count=estimated>=max?max:Math.Max(1,(int)Math.Floor(Math.Max(0,estimated)));
            return new ResetPurchaseQuote(count,PreviewTotal(d,level,count),count>1);
        }
        static double LogOnePlus(double x)=>x<.0001?x*(1-x/2+x*x/3)/Math.Log(2):Math.Log(1+x,2);
        public static double AmplifierExponent(int n,ResetTuning tuning=null)
        {var t=tuning??ResetTuning.Baseline;return t.Scalar("effect.amplifier.cap")*(1-Math.Pow(t.Scalar("effect.amplifier.decay"),n));}
        public static double Retention(AccountState a)=>a==null?0:a.ResetTuning.Scalar("effect.retention.step")*Level(a,"equipment");
        public static double OverkillFraction(AccountState a)
        {var t=a?.ResetTuning??ResetTuning.Baseline;return Math.Min(t.Scalar("effect.overkill.cap"),1-Math.Pow(t.Scalar("effect.overkill.decay"),Level(a,"overkill")));}
        public static int OverkillLimit(AccountState a)=>Level(a,"overkill")==0?0:1+Level(a,"limit");
        public static GameNumber ExpFactor(AccountState a)=>ExpFactor(Level(a,"exp"),a?.ResetTuning);
        public static GameNumber ExpFactor(int level,ResetTuning tuning=null)
        {
            if(level<0)throw new ArgumentOutOfRangeException(nameof(level));
            var firstLevel=(tuning??ResetTuning.Baseline).Number("effect.exp");
            return GameNumber.One.Add(GameNumber.FromInt64(level).Multiply(firstLevel.Subtract(GameNumber.One)));
        }
        public static GameNumber DeathFactor(AccountState a)=>Pow((a?.ResetTuning??ResetTuning.Baseline).Number("effect.regen"),Level(a,"regen"));
        public static GameNumber DeathRecoveryRate(DerivedStats stats,BalanceCatalog balance,AccountState account) =>
            CombatMath.DeathRegenerationPerSecond(stats,balance).Multiply(DeathFactor(account)).Add(GameNumber.FromInt64(100));
        public static string StatSuffix(PrimaryStatKind stat)=>new[]{"str","vit","agi","dex"}[(int)stat];
        public static GameNumber AmplifierFactor(long count,int level,ResetTuning tuning=null)=>
            count<=1?GameNumber.One:FromDouble(Math.Pow(count,AmplifierExponent(level,tuning)));
        public static GameNumber Growth(long count,PrimaryStatKind stat,AccountState a)
        {
            if(count==0)return GameNumber.Zero;
            string id=StatSuffix(stat);
            return GameNumber.FromInt64(count)
                .Multiply(AmplifierFactor(count,Level(a,"amp."+id),a?.ResetTuning));
        }
        public static GameNumber FromDouble(double value)
        {
            string s=value.ToString("E16",System.Globalization.CultureInfo.InvariantCulture);
            int e=s.IndexOf('E');return GameNumber.Parse(s.Substring(0,e).Replace(".",""),(int.Parse(s.Substring(e+1),System.Globalization.CultureInfo.InvariantCulture)-16).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        public static GameNumber Reward(GameState state)=>EndlessProgression.Reward(state);
        public static void Validate(AccountState a,bool caps=true)
        {
            if(a.ResetPoints.Coefficient.Sign<0)throw new InvalidOperationException("Negative reset balance.");
            foreach(var p in a.ResetUpgrades){var d=a.ResetTuning.Find(p.Key.Value);if(d==null||p.Value<0||p.Value>(caps?d.Cap:int.MaxValue))throw new InvalidOperationException("Invalid reset upgrade level.");}
        }
    }

    public sealed class PurchaseResetUpgradeCommand:GameCommand
    {
        public string Id {get;}
        public int Batch {get;}
        public int ExpectedLevel {get;}
        public string RunId {get;}
        public PurchaseResetUpgradeCommand(string op,long revision,string run,string id,int batch,int level):base(op,revision)
        {RunId=run;Id=id;Batch=batch;ExpectedLevel=level;}
    }
    public sealed class RefundResetUpgradesCommand:GameCommand
    {
        public const int CrystalPrice=10;
        public const string AdPlacement="reset.refund";
        public string RunId {get;}
        public RefundResetUpgradesCommand(string op,long revision,string runId):base(op,revision)
        {RunId=runId;}
    }
    public sealed partial class GameSession
    {
        ResetScreenSnapshot resetSnapshot;
        long resetSnapshotRevision=-1;
        public ResetScreenSnapshot ReadResetScreen()
        {
            if (resetSnapshot != null && resetSnapshotRevision == _state.Revision) return resetSnapshot;
            if (resetSnapshot == null || !resetSnapshot.Matches(_state, PendingResetUpgradeId))
                resetSnapshot = new ResetScreenSnapshot(_state, PendingResetUpgradeId);
            resetSnapshotRevision = _state.Revision;
            return resetSnapshot;
        }
        string ValidateResetRefund(GameState draft,string runId)
        {
            if(draft.Run.RunId!=runId)return "StaleResetUpgrade";
            if(draft.Offline.Suspended)return "OfflineSettlementRequired";
            if(HasPendingResetPurchase)return "ResetCalculationPending";
            foreach(long level in draft.Account.ResetUpgrades.Values)
                if(level>0)return null;
            return "NoResetUpgrades";
        }

        string RefundResetUpgrades(GameState draft,string runId,IEquipmentTransitionPolicy transition,bool payWithCrystals)
        {
            var reason=ValidateResetRefund(draft,runId);
            if(reason!=null)return reason;
            var account=draft.Account;
            var rewards=account.Rewards;
            int price=RefundResetUpgradesCommand.CrystalPrice;
            if(payWithCrystals&&account.Advertisements.PendingFor(RefundResetUpgradesCommand.AdPlacement))return "AdPending";
            if(payWithCrystals&&rewards.Balance<price)return "InsufficientCrystals";
            bool live=RequiresBuildTransition(draft.Combat);
            if(live&&transition==null)return "LiveBuildPolicyRequired";

            try
            {
                var refund=GameNumber.Zero;
                foreach(var upgrade in account.ResetTuning.Upgrades)
                {
                    int level=ResetRules.Level(account,upgrade.Id);
                    if(level==0)continue;
                    var total=ResetRules.BeginTotal(upgrade,0,level);
                    while(!total.IsComplete)total.Advance(256);
                    refund=refund.Add(total.Cost);
                }
                account.ResetPoints=account.ResetPoints.Add(refund);
            }
            catch(ArithmeticException){return "PriceOutOfRange";}

            if(payWithCrystals)
            {
                rewards.Balance=AccountRewards.Debit(rewards.Balance,price);
                rewards.CrystalsSpent=Math.Min(rewards.CrystalsSpent,long.MaxValue-price)+price;
            }
            account.ResetUpgrades.Clear();
            if(live)transition.Apply(_state.Copy(),draft,RefundResetUpgradesCommand.AdPlacement);
            return null;
        }

        string PurchaseReset(GameState draft,PurchaseResetUpgradeCommand command,IEquipmentTransitionPolicy transition,BalanceCatalog balance)
        {
            var d=draft.Account.ResetTuning.Find(command.Id);
            if(d==null)return "UnknownResetUpgrade";
            if(draft.Run.RunId!=command.RunId||ResetRules.Level(draft.Account,d.Id)!=command.ExpectedLevel)return "StaleResetUpgrade";
            if(draft.Offline.Suspended)return "OfflineSettlementRequired";
            if(!ResetRules.Accessible(draft.Account,d))return "ResetUpgradeLocked";
            if(command.Batch!=0&&command.Batch!=1&&command.Batch!=10)return "InvalidResetBatch";
            if(!readyResetQuote.HasValue)return "ResetQuoteRequired";
            var q=readyResetQuote.Value;
            if(q.Count==0)return command.ExpectedLevel==d.Cap?"ResetUpgradeMax":"InsufficientResetPoints";
            if(q.Cost.Coefficient.Sign<=0||q.Count<0||q.Count>d.Cap-command.ExpectedLevel)return "InvalidResetQuote";
            if(draft.Account.ResetPoints.CompareTo(q.Cost)<0)return "InsufficientResetPoints";
            bool live=RequiresBuildTransition(draft.Combat)&&(d.Id=="regen"||d.Id=="item-stats"||d.Id=="str"||d.Id=="vit"||d.Id=="agi"||d.Id=="dex"||d.Id.StartsWith("amp.",StringComparison.Ordinal));
            if(live&&transition==null)return "LiveBuildPolicyRequired";
            draft.Account.ResetPoints=draft.Account.ResetPoints.Subtract(q.Cost);
            draft.Account.ResetUpgrades[new ContentId(d.Id)]=checked(command.ExpectedLevel+q.Count);
            if(d.Id=="regen")
            {
                if(balance==null)return "ResetBalanceRequired";
                var stats=new CatalogHeroStatSnapshotProvider(_catalog,balance).Resolve(draft);
                var remaining=stats.MaxHp;
                foreach(var actor in draft.Combat.Actors)if(actor.IsHero&&actor.Life==ActorLifeState.Downed)remaining=actor.MaxHp.Subtract(actor.Hp);
                var rate=ResetRules.DeathRecoveryRate(stats,balance,draft.Account);
                if(rate.Divide(GameNumber.FromInt64(1000000)).CompareTo(remaining)>0)return "RecoveryPrecisionUnsupported";
            }
            if(live)transition.Apply(_state.Copy(),draft,"reset."+d.Id);
            return null;
        }
    }
    public sealed class ResetScreenSnapshot
    {
        public readonly string RunId,Context;
        public readonly GameNumber Balance,Reward;
        public readonly bool CanReset,RefundAdPending;
        public readonly string PendingUpgradeId;
        public readonly IReadOnlyList<ResetUpgradeSnapshot> Upgrades;
        private readonly ResetTuning tuning;

        internal bool Matches(GameState state, string pendingUpgradeId)
        {
            var account = state.Account;
            if (tuning != account.ResetTuning || RunId != state.Run.RunId ||
                Balance != account.ResetPoints || CanReset != account.ResetUnlocked ||
                PendingUpgradeId != pendingUpgradeId || Reward != ResetRules.Reward(state) ||
                RefundAdPending != account.Advertisements.PendingFor(RefundResetUpgradesCommand.AdPlacement)) return false;
            foreach (var row in Upgrades)
                if (!row.Matches(account, state.Run)) return false;
            return true;
        }

        internal ResetScreenSnapshot(GameState s,string pendingUpgradeId=null)
        {
            tuning = s.Account.ResetTuning;
            PendingUpgradeId=pendingUpgradeId;
            RunId=s.Run.RunId;Balance=s.Account.ResetPoints;Reward=ResetRules.Reward(s);
            CanReset=s.Account.ResetUnlocked;var rows=new List<ResetUpgradeSnapshot>();
            RefundAdPending=s.Account.Advertisements.PendingFor(RefundResetUpgradesCommand.AdPlacement);
            string key=RunId+":"+Balance+":"+Reward+":"+CanReset+":"+pendingUpgradeId+":"+RefundAdPending;
            foreach(var d in s.Account.ResetTuning.Upgrades){var r=new ResetUpgradeSnapshot(s.Account,d,s.Run);rows.Add(r);key+=":"+r.Level+":"+r.Accessible+":"+r.StatPurchases;}
            Context=key;Upgrades=rows.AsReadOnly();
        }
    }
    public sealed class ResetUpgradeSnapshot
    {
        public readonly ResetUpgradeDefinition Definition;
        public readonly int Level;
        public readonly bool Accessible;
        public readonly IReadOnlyList<ResetPurchaseQuote> Quotes;
        public readonly ResetEffectValue Current;
        public readonly IReadOnlyList<ResetEffectValue> Next;
        public readonly IReadOnlyList<GameNumber> DisplayPrices;
        public readonly long StatPurchases;
        public readonly ResetEffectValue DisplayCurrent;
        public readonly IReadOnlyList<ResetEffectValue> DisplayNext;
        public readonly IReadOnlyList<int> PreviewCounts;
        private static readonly string[] StatSuffixes = { "str", "vit", "agi", "dex" };

        private static long PurchasedForAmplifier(RunState run, string id)
        {
            if (run == null || !id.StartsWith("amp.", StringComparison.Ordinal)) return 0;
            int index = Array.IndexOf(StatSuffixes, id.Substring(4));
            var stat = PrimaryStatProgression.Id((PrimaryStatKind)index);
            return run.PurchasedStats.TryGetValue(stat, out var count) ? count : 0;
        }

        internal bool Matches(AccountState account, RunState run) =>
            Level == ResetRules.Level(account, Definition.Id) &&
            Accessible == ResetRules.Accessible(account, Definition) &&
            StatPurchases == PurchasedForAmplifier(run, Definition.Id);

        internal ResetUpgradeSnapshot(AccountState a,ResetUpgradeDefinition d,RunState run)
        {
            Definition=d;Level=ResetRules.Level(a,d.Id);Accessible=ResetRules.Accessible(a,d);
            Current=ResetEffectValue.Resolve(a,d,Level);
            bool amplifier=d.Id.StartsWith("amp.",StringComparison.Ordinal);
            StatPurchases = PurchasedForAmplifier(run, d.Id);
            DisplayCurrent=amplifier?ResetEffectValue.Amplification(StatPurchases,Level,a.ResetTuning):Current;
            var quotes=new List<ResetPurchaseQuote>();var next=new List<ResetEffectValue>();var prices=new List<GameNumber>();
            var displayNext=new List<ResetEffectValue>();var counts=new List<int>();
            foreach(int batch in new[]{1,10,0})
            {
                var q=ResetRules.PreviewQuote(a,d,batch);quotes.Add(q);
                int count=q.Count>0?q.Count:Math.Min(d.Cap-Level,batch==10?10:1);
                prices.Add(q.Count>0?q.Cost:ResetRules.PreviewTotal(d,Level,count));next.Add(ResetEffectValue.Resolve(a,d,Level+count));
                counts.Add(count);displayNext.Add(amplifier?ResetEffectValue.Amplification(StatPurchases,Level+count,a.ResetTuning):next[next.Count-1]);
            }
            Quotes=quotes.AsReadOnly();Next=next.AsReadOnly();DisplayPrices=prices.AsReadOnly();
            DisplayNext=displayNext.AsReadOnly();PreviewCounts=counts.AsReadOnly();
        }
    }
    public enum ResetEffectKind{Count,Multiplier,Percent,Exponent}
    public readonly struct ResetEffectValue
    {
        public readonly ResetEffectKind Kind;
        public readonly GameNumber Value;
        ResetEffectValue(ResetEffectKind kind,GameNumber value){Kind=kind;Value=value;}
        internal static ResetEffectValue Amplification(long count,int level,ResetTuning tuning)=>
            new ResetEffectValue(ResetEffectKind.Multiplier,ResetRules.AmplifierFactor(count,level,tuning));
        internal static ResetEffectValue Resolve(AccountState a,ResetUpgradeDefinition d,int n)
        {
            var t=a.ResetTuning;
            switch(d.Id)
            {
                case "item-stats":return new ResetEffectValue(ResetEffectKind.Multiplier,EquipmentAffixRules.Factor(n));
                case "exp":return new ResetEffectValue(ResetEffectKind.Multiplier,ResetRules.ExpFactor(n,t));
                case "regen":return new ResetEffectValue(ResetEffectKind.Multiplier,ResetRules.Pow(t.Number("effect.regen"),n));
                case "str":case "vit":case "agi":case "dex":return new ResetEffectValue(ResetEffectKind.Multiplier,GameNumber.FromInt64(1L+n));
                case "choices":return new ResetEffectValue(ResetEffectKind.Count,GameNumber.FromInt64(3L+n));
                case "powers":return new ResetEffectValue(ResetEffectKind.Count,GameNumber.FromInt64(n));
                case "compression":return new ResetEffectValue(ResetEffectKind.Count,GameNumber.FromInt64(Math.Max(1,10-n)));
                case "equipment":return new ResetEffectValue(ResetEffectKind.Percent,t.Number("effect.retention.step").Multiply(GameNumber.FromInt64(n)));
                case "overkill":return new ResetEffectValue(ResetEffectKind.Percent,ResetRules.FromDouble(Math.Min(t.Scalar("effect.overkill.cap"),1-Math.Pow(t.Scalar("effect.overkill.decay"),n))));
                case "limit":return new ResetEffectValue(ResetEffectKind.Count,GameNumber.FromInt64(1L+n));
                default:return new ResetEffectValue(ResetEffectKind.Exponent,ResetRules.FromDouble(ResetRules.AmplifierExponent(n,t)));
            }
        }
    }
}
