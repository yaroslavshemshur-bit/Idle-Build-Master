// Generated from the Google Play public licensing key for local Unity IAP receipt validation.
namespace UnityEngine.Purchasing.Security
{
    public class GooglePlayTangle
    {
        private static readonly byte[] data = System.Convert.FromBase64String("ujk3OAi6OTI6ujk5OO0adngb5tSZOoggpF3ZoZq+WFg5NNDhgJmCbgi6ORoINT4xEr5wvs81OTk5PTg7E+kQDQ0odutwFB7zQorwlv5hqVtqluHGkkCCrIgmAblcCp/Gtcxw07UzqHm1NJhKbfl+fnC5uCI3uynby9GINTxUfItQciwcWanKdNeNFnW7n4Ht6zpRKcu4pBnXR5whqEzoo0fzGVcLQmUTGbjbDc4qLBmfYeOxODjEJg31tW+paRsD0ubE78y1QD1leMAZuEsnWavTic+Mfr4pTtBAkmpFVx3O648WedXPSnoGeNk7Bf8MD7LVZzzjc1jRDGtvbUQK1lPm6r6O04aqtyjvGoMykibnrj2QchKxmcOA/xl5Mepnvzo7OTg5");
        private static readonly int[] order = new[] { 1, 7, 7, 13, 11, 7, 7, 7, 9, 10, 10, 13, 13, 13, 14 };
        private const int key = 56;
        public static readonly bool IsPopulated = true;
        public static byte[] Data() => Obfuscator.DeObfuscate(data, order, key);
    }
}
