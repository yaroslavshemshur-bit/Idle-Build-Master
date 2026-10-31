using IBM.Domain;
using UnityEngine;
namespace IBM.Authoring
{
    [CreateAssetMenu(fileName="ShopCatalog",menuName="Idle Build Master/Tuning/Shop")]
    public sealed class ShopCatalogAsset:ScriptableObject
    {
        public string revision="r13.1";
        public long[] statPrices={50,100,200,400,800};
        public long[] offlinePrices={10,20,30,100,200};
        public long[] carryPrices={200,2000};
        public int[] offlineHours={3,4,6,8,10,12};
        public int statFactorNumerator=3,statFactorDenominator=2;
        public ShopCatalog Compile()=>new ShopCatalog(revision,statPrices,offlinePrices,carryPrices,offlineHours,statFactorNumerator,statFactorDenominator);
    }
}
