using System;
using System.Collections;
using System.Diagnostics;
using IBM.Application;
using IBM.Infrastructure;
using NUnit.Framework;
using UnityEngine.TestTools;
namespace IBM.Tests.EditMode
{
    // Invoked explicitly by class filter. Real public HTTPS; no account or persistentDataPath.
    public sealed class R12LiveTimeTests
    {
        [UnityTest]public IEnumerator PublicEndpointReturnsFreshUtcTwice()
        {
            long prior=0;
            for(int i=0;i<2;i++)
            {
                long utc=0;string error=null,diagnostic=null;var timer=Stopwatch.StartNew();
                yield return PublicHttpsTime.Fetch(PublicHttpsTime.DefaultEndpoint,Guid.NewGuid().ToString("N"),(value,failure)=>{utc=value;error=failure;},value=>diagnostic=value);
                Assert.That(error,Is.Null,diagnostic);Assert.That(utc,Is.GreaterThan(prior));Assert.That(timer.Elapsed.Ticks,Is.LessThanOrEqualTo(RewardTime.MaximumRequestTicks));prior=utc;
                TestContext.WriteLine("Public HTTPS UTC="+new DateTime(utc,DateTimeKind.Utc).ToString("O")+" RTT="+timer.Elapsed.TotalMilliseconds+"ms");
            }
        }
    }
}
