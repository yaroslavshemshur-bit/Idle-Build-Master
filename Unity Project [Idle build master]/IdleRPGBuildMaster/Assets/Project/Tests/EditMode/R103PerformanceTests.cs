using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using IBM.Application;
using IBM.Domain;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    public sealed class R103PerformanceTests
    {
        [Test]
        public void RecordProductionSlicesAndCheapPreviews()
        {
            var rows=new List<string>();
            foreach(string id in new[]{"exp","str","powers","amp.str"})
            foreach(int count in new[]{1000000,int.MaxValue})
            {
                var d=ResetRules.Find(id);var budget=R103TestQuotes.Total(d,0,count);
                for(int repeat=0;repeat<3;repeat++)
                {
                    var job=new ResetQuoteCalculation(d,0,0,budget);int slices=0;double maxSlice=0;
                    var total=Stopwatch.StartNew();
                    while(!job.IsComplete&&slices++<10000)
                    {var step=Stopwatch.StartNew();job.Advance(8);step.Stop();maxSlice=Math.Max(maxSlice,step.Elapsed.TotalMilliseconds);}
                    total.Stop();Assert.That(job.IsComplete,Is.True);Assert.That(job.Result.Count,Is.EqualTo(count));
                    Assert.That(job.BudgetAfterPurchase,Is.EqualTo(GameNumber.Zero));
                    rows.Add(string.Format(CultureInfo.InvariantCulture,
                        "{{\"kind\":\"reset\",\"id\":\"{0}\",\"count\":{1},\"repeat\":{2},\"totalMs\":{3:F4},\"maxSliceMs\":{4:F4},\"slices\":{5},\"priceBudget\":8}}",
                        id,count,repeat,total.Elapsed.TotalMilliseconds,maxSlice,slices));
                }
            }
            foreach(int power in new[]{2,16})
            {
                var b=new BalanceCatalog("r103-benchmark",new[]{
                    new KeyValuePair<ContentId,BalanceValue>(new ContentId("primary.upgrade.cost.scale.strength"),new BalanceValue(BalanceValueKind.Integer,GameNumber.One)),
                    new KeyValuePair<ContentId,BalanceValue>(new ContentId("primary.upgrade.cost.power"),new BalanceValue(BalanceValueKind.Integer,GameNumber.FromInt64(power)))});
                var budget=StatPurchaseQuote.TotalCost(PrimaryStatKind.Strength,0,long.MaxValue,b);
                var job=new StatMaxCalculation(PrimaryStatKind.Strength,0,budget,b);int steps=0;double maxSlice=0;var total=Stopwatch.StartNew();
                while(!job.IsComplete&&steps++<64)
                {var step=Stopwatch.StartNew();job.Advance(1);step.Stop();maxSlice=Math.Max(maxSlice,step.Elapsed.TotalMilliseconds);}
                total.Stop();Assert.That(job.IsComplete,Is.True);Assert.That(job.Count,Is.EqualTo(long.MaxValue));
                rows.Add(string.Format(CultureInfo.InvariantCulture,"{{\"kind\":\"stat\",\"power\":{0},\"totalMs\":{1:F4},\"maxSliceMs\":{2:F4},\"slices\":{3},\"comparisonBudget\":1}}",
                    power,total.Elapsed.TotalMilliseconds,maxSlice,steps));
            }
            var account=new AccountState("r103-preview-benchmark");var watch=Stopwatch.StartNew();
            for(int i=0;i<100;i++)
            {R10Fixture.Set(account,"ResetPoints",GameNumber.FromInt64(1000+i));ResetRules.PreviewQuote(account,ResetRules.Find("exp"),0);}
            watch.Stop();
            string path=Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,"../../../Docs/UI/Verification/R10.3-ProductionPerformance-Final.json"));
            File.WriteAllText(path,string.Format(CultureInfo.InvariantCulture,
                "{{\"runtime\":\"Unity Editor {0}\",\"utc\":\"{1}\",\"rules\":2,\"numeric\":2,\"deviceEvidence\":false,\"allocationCaveat\":\"Mono allocation counter returned zero in probe; no zero-allocation claim\",\"preview100Ms\":{2:F4},\"samples\":[{3}]}}",
                UnityEngine.Application.unityVersion,DateTime.UtcNow.ToString("o"),watch.Elapsed.TotalMilliseconds,string.Join(",",rows)));
        }
    }
}
