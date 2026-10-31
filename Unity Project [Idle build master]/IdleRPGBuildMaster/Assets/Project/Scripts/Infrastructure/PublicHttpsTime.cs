using System;
using System.Collections;
using System.Globalization;
using IBM.Application;
using UnityEngine;
using UnityEngine.Networking;
namespace IBM.Infrastructure
{
    public static class PublicHttpsTime
    {
        public const string DefaultEndpoint="https://timeapi.io/api/time/current/zone?timeZone=UTC";
        [Serializable] sealed class Response {public string dateTime;public string timeZone;}
        public static long Parse(string json)
        {
            var response=JsonUtility.FromJson<Response>(json);
            if(response==null||response.timeZone!="UTC"||!DateTime.TryParse(response.dateTime,CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out var utc))throw new FormatException("Invalid UTC response.");
            return utc.Ticks;
        }
        public static long ValidateResponse(string json,long status,string age,string cache,string httpDate)
        {
            if(status!=200||json==null||json.Length>4096||!string.IsNullOrEmpty(age)&&age!="0"||
                string.Equals(cache,"HIT",StringComparison.OrdinalIgnoreCase))throw new FormatException("Cached or invalid response.");
            long utc=Parse(json);
            if(!DateTimeOffset.TryParse(httpDate,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var date)||
                Math.Abs(date.UtcDateTime.Ticks-utc)>2*TimeSpan.TicksPerSecond)throw new FormatException("Stale response.");
            return utc;
        }
        public static IEnumerator Fetch(string endpoint,string nonce,Action<long,string> result,Action<string> diagnostic=null)
        {
            if(!Uri.TryCreate(endpoint,UriKind.Absolute,out var uri)||uri.Scheme!="https"||!string.IsNullOrEmpty(uri.UserInfo))
            {result(0,"TimeEndpointUnavailable");yield break;}
            // Unique URL + no-cache; response is tied to this request instance and generation.
            // Public API does not echo a nonce. TLS authenticates the origin, not a reward ledger.
            string url=endpoint+(endpoint.Contains("?")?"&":"?")+"requestId="+Uri.EscapeDataString(nonce);
            using(var request=UnityWebRequest.Get(url))
            {
                request.timeout=10;request.redirectLimit=0;
                request.SetRequestHeader("Cache-Control","no-cache, no-store");request.SetRequestHeader("Pragma","no-cache");
                var operation=request.SendWebRequest();
                while(!operation.isDone)yield return null;
                if(request.result!=UnityWebRequest.Result.Success){diagnostic?.Invoke(request.result+" HTTP "+request.responseCode+": "+request.error);result(0,ClassifyFailure(request.result,request.responseCode,UnityEngine.Application.internetReachability));yield break;}
                long utc=0;string error=null;
                try
                {
                    utc=ValidateResponse(request.downloadHandler.text,request.responseCode,request.GetResponseHeader("Age"),
                        request.GetResponseHeader("CF-Cache-Status"),request.GetResponseHeader("Date"));
                }
                catch(Exception e) when(e is FormatException||e is ArgumentException||e is OverflowException){error="TimeResponseInvalid";}
                result(utc,error);
            }
        }
        public static string ClassifyFailure(UnityWebRequest.Result result,long status,NetworkReachability reachability)
        {
            // HTTP proves a response was received. DNS/TLS/timeout errors alone do not
            // prove the device is offline; only explicit lack of reachability does.
            if(status!=0||result==UnityWebRequest.Result.ProtocolError||result==UnityWebRequest.Result.DataProcessingError)return "TimeServiceUnavailable";
            return reachability==NetworkReachability.NotReachable?"NetworkRequired":"TimeServiceUnavailable";
        }
    }
}
