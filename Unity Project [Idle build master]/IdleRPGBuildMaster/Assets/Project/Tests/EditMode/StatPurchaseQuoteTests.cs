using System;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using NUnit.Framework;
using UnityEditor;
namespace IBM.Tests.EditMode
{
    public sealed class StatPurchaseQuoteTests
    {
        private BalanceCatalog Balance()=>AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
        [Test] public void PackageIsSumOfSequentialPurchases()
        {var b=Balance();foreach(PrimaryStatKind stat in Enum.GetValues(typeof(PrimaryStatKind))){var sum=GameNumber.Zero;for(long n=8;n<=17;n++)sum=sum.Add(PrimaryStatProgression.Cost(stat,n,b));Assert.That(StatPurchaseQuote.TotalCost(stat,7,10,b),Is.EqualTo(sum));}}
        [Test] public void MaxHonorsExactBudgetAndCannotAffordNextPurchase()
        {var b=Balance();var cost=StatPurchaseQuote.TotalCost(PrimaryStatKind.Strength,123,10000,b);Assert.That(StatPurchaseQuote.Affordable(PrimaryStatKind.Strength,123,cost,b),Is.EqualTo(10000));Assert.That(StatPurchaseQuote.Affordable(PrimaryStatKind.Strength,123,cost.Subtract(GameNumber.One),b),Is.EqualTo(9999));Assert.That(StatPurchaseQuote.Affordable(PrimaryStatKind.Strength,0,GameNumber.Zero,b),Is.Zero);}
        [Test] public void MaxRespectsLongPurchaseLimit()
        {var b=Balance();Assert.That(StatPurchaseQuote.Affordable(PrimaryStatKind.Strength,long.MaxValue-1,GameNumber.Parse("1","100"),b),Is.EqualTo(1));Assert.Throws<ArgumentOutOfRangeException>(()=>StatPurchaseQuote.TotalCost(PrimaryStatKind.Strength,long.MaxValue,1,b));}
    }
}
