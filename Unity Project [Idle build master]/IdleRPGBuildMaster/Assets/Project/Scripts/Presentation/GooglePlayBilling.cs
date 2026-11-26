using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using IBM.Application;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.Purchasing.Security;

namespace IBM.Presentation
{
    // Google Play orders are fulfilled through GameRoot's persisted commands before IAP confirms them.
    internal sealed class GooglePlayBilling : INoAdsBillingProvider, IBundleBillingProvider, IDisposable
    {
        readonly GameRoot root;
        readonly PurchasingController controller;
        readonly string store;
        readonly Dictionary<string, PendingOrder> pending = new Dictionary<string, PendingOrder>();
        readonly HashSet<string> fetched = new HashSet<string>();
        readonly HashSet<string> checkoutInFlight = new HashSet<string>();
        readonly CrossPlatformValidator validator;
        bool disposed;

        public bool Available => !disposed && validator != null && fetched.Count > 0;

        public GooglePlayBilling(GameRoot root)
        {
            this.root = root;
            store = UnityIAPServices.GetDefaultStore();
            validator = CreateValidator();
            controller = new PurchasingController(store);
            controller.OnProductsFetched += OnProductsFetched;
            controller.OnProductsFetchFailed += OnProductsFetchFailed;
            controller.OnPurchasesFetched += OnPurchasesFetched;
            controller.OnPurchasePending += OnPurchasePending;
            controller.OnPurchaseFailed += OnPurchaseFailed;
            controller.OnStoreDisconnected += OnStoreDisconnected;
        }

        public void Start() => _ = Connect();

        static CrossPlatformValidator CreateValidator()
        {
            // Unity's receipt obfuscator generates GooglePlayTangle in the game's assembly.
            var type = Type.GetType("UnityEngine.Purchasing.Security.GooglePlayTangle, Assembly-CSharp");
            var data = type?.GetMethod("Data", BindingFlags.Public | BindingFlags.Static);
            if (data?.Invoke(null, null) is byte[] key && key.Length > 0)
                return new CrossPlatformValidator(key, UnityEngine.Application.identifier);
            Debug.LogWarning("[IBM.IAP] Generate GooglePlayTangle from the Play license key before enabling paid purchases.");
            return null;
        }

        async Task Connect()
        {
            try
            {
                await controller.Connect();
                var products = new List<ProductDefinition>();
                products.Add(new ProductDefinition(NoAdsBilling.ProductId, ProductType.NonConsumable));
                foreach (var bundle in StoreBundle.All)
                    products.Add(new ProductDefinition(bundle.ProductId, ProductType.NonConsumable));
                foreach (var pack in StoreCrystalPack.All)
                    products.Add(new ProductDefinition(pack.ProductId, ProductType.Consumable));
                if (!disposed) controller.FetchProducts(products, store);
            }
            catch (Exception error) { Debug.LogWarning("[IBM.IAP] Connect: " + error.Message); }
        }

        void OnProductsFetched(string name, List<Product> products)
        {
            if (name != store || disposed) return;
            fetched.Clear();
            foreach (var product in products)
                if (product.availableToPurchase) fetched.Add(product.definition.id);
            root.NotifyRealMoneyStoreChanged();
            controller.FetchPurchases(store);
        }

        void OnProductsFetchFailed(string name, ProductFetchFailed error) =>
            Debug.LogWarning("[IBM.IAP] Product fetch failed: " + error.FailureReason);

        void OnStoreDisconnected(string name, StoreConnectionFailureDescription error)
        {
            fetched.Clear();
            root.NotifyRealMoneyStoreChanged();
            Debug.LogWarning("[IBM.IAP] Store disconnected: " + error.message);
        }

        void OnPurchaseFailed(string name, FailedOrder order)
        {
            var items = order.CartOrdered?.Items();
            if (items != null && items.Count == 1)
                checkoutInFlight.Remove(items[0].Product?.definition?.id);
            root.NotifyRealMoneyStoreChanged();
            Debug.LogWarning("[IBM.IAP] Checkout failed: " + order.FailureReason);
        }

        void OnPurchasesFetched(string name, Orders orders)
        {
            if (name != store || disposed) return;
            foreach (var order in orders.ConfirmedOrders)
            {
                if (TryVerifiedProduct(order, out var productId, out var transactionId))
                    Deliver(productId, transactionId);
            }
            foreach (var order in orders.PendingOrders) OnPurchasePending(name, order);
        }

        void OnPurchasePending(string name, PendingOrder order)
        {
            if (name != store || disposed) return;
            if (!TryVerifiedProduct(order, out var productId, out var transactionId))
            {
                Debug.LogWarning("[IBM.IAP] Order validation failed; purchase remains unconfirmed.");
                return;
            }
            checkoutInFlight.Remove(productId);
            root.NotifyRealMoneyStoreChanged();
            pending[transactionId] = order;
            Tick();
        }

        bool TryVerifiedProduct(Order order, out string productId, out string transactionId)
        {
            productId = transactionId = null;
            if (validator == null || order?.Info == null || string.IsNullOrEmpty(order.Info.Receipt)) return false;
            var items = order.CartOrdered?.Items();
            if (items == null || items.Count != 1 || items[0]?.Product?.definition == null || items[0].Quantity != 1) return false;
            productId = items[0].Product.definition.id;
            if (productId != NoAdsBilling.ProductId && StoreBundle.Find(productId) == null && StoreCrystalPack.Find(productId) == null)
                return false;
            try
            {
                string expectedProduct = productId;
                var receipt = validator.Validate(order.Info.Receipt).OfType<GooglePlayReceipt>()
                    .SingleOrDefault(r => r.productID == expectedProduct && r.purchaseState == GooglePurchaseState.Purchased);
                if (receipt == null || string.IsNullOrEmpty(receipt.purchaseToken)) return false;
                if (!string.IsNullOrEmpty(order.Info.TransactionID) && order.Info.TransactionID != receipt.purchaseToken)
                    return false;
                transactionId = "GooglePlay:" + receipt.purchaseToken;
                return transactionId.Length <= 2048;
            }
            catch (Exception error)
            {
                Debug.LogWarning("[IBM.IAP] Receipt validation: " + error.GetType().Name);
                return false;
            }
        }

        bool Deliver(string productId, string transactionId)
        {
            if (root.Session == null || root.PersistenceRecoveryRequired) return false;
            string profile = root.Session.CurrentProfileId;
            if (productId == NoAdsBilling.ProductId)
                return root.Billing?.CreditVerified(new VerifiedStoreEntitlement(profile, productId)) == true;
            if (StoreBundle.Find(productId) != null && root.OwnsBundle(productId)) return true;
            if (StoreBundle.Find(productId) == null && StoreCrystalPack.Find(productId) == null) return false;
            var purchase = StoreBundle.Find(productId) != null
                ? VerifiedCrystalPurchase.ForBundle(profile, transactionId, productId)
                : new VerifiedCrystalPurchase(profile, transactionId, StoreCrystalPack.Find(productId).Crystals);
            try
            {
                var result = root.CreditVerifiedCrystalPurchase(purchase);
                return result.Status == CommandStatus.Applied || result.Reason == "PurchaseAlreadyCredited";
            }
            catch (Exception error)
            {
                Debug.LogWarning("[IBM.IAP] Delivery: " + error.GetType().Name);
                return false;
            }
        }

        public void Tick()
        {
            if (disposed || pending.Count == 0) return;
            foreach (var entry in pending.ToArray())
            {
                if (!TryVerifiedProduct(entry.Value, out var productId, out var transactionId) ||
                    !Deliver(productId, transactionId)) continue;
                pending.Remove(entry.Key);
                controller.ConfirmPurchase(entry.Value);
            }
        }

        public bool CanBuy(string productId) => Available && fetched.Contains(productId) && !checkoutInFlight.Contains(productId);
        public string Price(string productId) =>
            controller.GetProductById(productId, store)?.metadata?.localizedPriceString;

        void StartPurchase(string productId)
        {
            if (!CanBuy(productId)) return;
            checkoutInFlight.Add(productId);
            root.NotifyRealMoneyStoreChanged();
            controller.PurchaseProduct(productId, store);
        }

        public Task<VerifiedStoreEntitlement> Purchase(string profileId, string productId)
        {
            StartPurchase(productId);
            return Task.FromResult<VerifiedStoreEntitlement>(null);
        }

        public Task<VerifiedStoreEntitlement> Restore(string profileId, string productId)
        {
            if (!disposed) controller.FetchPurchases(store);
            return Task.FromResult<VerifiedStoreEntitlement>(null);
        }

        public Task<VerifiedCrystalPurchase> PurchaseOrRestore(string profileId, string productId)
        {
            StartPurchase(productId);
            return Task.FromResult<VerifiedCrystalPurchase>(null);
        }

        public void BuyCrystals(string productId) => StartPurchase(productId);

        public void Dispose()
        {
            disposed = true;
            controller.OnProductsFetched -= OnProductsFetched;
            controller.OnProductsFetchFailed -= OnProductsFetchFailed;
            controller.OnPurchasesFetched -= OnPurchasesFetched;
            controller.OnPurchasePending -= OnPurchasePending;
            controller.OnPurchaseFailed -= OnPurchaseFailed;
            controller.OnStoreDisconnected -= OnStoreDisconnected;
        }
    }
}
