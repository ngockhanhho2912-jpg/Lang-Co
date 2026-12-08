using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;

namespace LangCo.Shop
{
    /// <summary>
    /// Cổng thanh toán duy nhất của game — Unity IAP 5 (CH Play / App Store).
    /// Trong Unity Editor: bảng thanh toán giả lập của Unity (Fake Store) để thử.
    /// Trên điện thoại: bảng thanh toán thật, cần tạo sẵn các gói trên Google Play Console / App Store Connect
    /// với đúng mã sản phẩm (IapShop.ProductIds).
    ///
    /// Luồng 2 bước bắt buộc của IAP 5: PurchaseProduct → OnPurchasePending → trao thưởng + lưu game
    /// (handler Purchased trả true) → ConfirmPurchase. Chưa xác nhận thì store giao lại ở lần mở sau → không mất gói.
    /// </summary>
    public static class IapStore
    {
        /// <summary>
        /// true = Unity IAP thật (chốt 08/12): Android → bảng thanh toán Google Play, iOS → App Store
        /// (cửa hàng tự lo đăng nhập tài khoản), Unity Editor → bảng Fake Store của Unity (Mua / Huỷ, không mất tiền).
        /// false = bản Web (itch.io) / PC: không có cửa hàng, bấm mua chỉ báo <see cref="NoStoreMessage"/>.
        /// </summary>
#if UNITY_EDITOR || UNITY_ANDROID || UNITY_IOS
        public const bool UseRealStore = true;
#else
        public const bool UseRealStore = false;
#endif

        /// <summary>
        /// Chế độ THỬ (chỉ trong Unity Editor, bật/tắt ở menu Làng Cổ/Thanh toán: bảng thử mua): bấm mua chỉ hiện popup
        /// "Đăng nhập tài khoản", nút Đăng nhập bị khoá → KHÔNG mua được gì. Bản build (điện thoại / web) luôn tắt.
        /// </summary>
#if UNITY_EDITOR
        public const string TestModeKey = "LangCo.IapTestMode";
        public static bool TestMode
        {
            get => UnityEditor.EditorPrefs.GetBool(TestModeKey, true);
            set => UnityEditor.EditorPrefs.SetBool(TestModeKey, value);
        }
#else
        public static bool TestMode => false;
#endif

        /// <summary>Thông báo khi bấm mua ở bản không có cửa hàng (Web itch.io, PC).</summary>
        public const string NoStoreMessage = "Gói này chỉ mua được trên bản điện thoại (CH Play / App Store)";

        /// <summary>Giao dịch thành công. Trả về true khi đã trao thưởng và lưu game xong (lúc đó mới xác nhận với store).</summary>
        public delegate bool PurchaseHandler(string productId, string orderId);

        static PurchaseHandler purchased;
        /// <summary>Đăng ký nhận giao dịch; giao dịch đến trước khi có người nhận (vd. lúc đang ở menu) được giữ lại rồi giao ngay khi đăng ký.</summary>
        public static event PurchaseHandler Purchased
        {
            add { purchased += value; DeliverQueued(); }
            remove { purchased -= value; }
        }

        static StoreController store;
        static bool connected, productsReady;
        static readonly List<PendingOrder> queued = new List<PendingOrder>();
        static readonly Dictionary<string, Action<string>> waiting = new Dictionary<string, Action<string>>();

        public static bool Ready => !UseRealStore || (connected && productsReady);

        // ---------- Khởi tạo: chạy 1 lần khi mở game ----------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { store = null; connected = productsReady = false; queued.Clear(); waiting.Clear(); purchased = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static async void Init()
        {
            if (store != null || !UseRealStore) return; // Web / PC: không có cửa hàng, không khởi tạo Unity IAP
            try
            {
                store = UnityIAPServices.StoreController();

                // Đăng ký TẤT CẢ sự kiện trước Connect: giao dịch dở dang từ lần trước có thể đến ngay
                store.OnPurchasePending += OnPurchasePending;
                store.OnPurchaseConfirmed += OnPurchaseConfirmed;
                store.OnPurchaseFailed += OnPurchaseFailed;
                store.OnPurchaseDeferred += OnPurchaseDeferred;
                store.OnStoreConnected += OnStoreConnected;
                store.OnStoreDisconnected += f => { connected = false; Debug.LogWarning($"[Thanh toán] Mất kết nối cửa hàng: {f.Message}"); };
                store.OnProductsFetched += p => { productsReady = true; Debug.Log($"[Thanh toán] Đã tải {p.Count} gói từ cửa hàng"); };
                store.OnProductsFetchFailed += f => Debug.LogWarning($"[Thanh toán] Không tải được gói: {f.FailureReason}");
                store.OnPurchasesFetched += o => Debug.Log($"[Thanh toán] Đã kiểm tra giao dịch cũ ({o.ConfirmedOrders.Count} đã xác nhận, {o.PendingOrders.Count} chờ)");
                store.OnPurchasesFetchFailed += f => Debug.LogWarning($"[Thanh toán] Không kiểm tra được giao dịch cũ: {f.Message}");

                await store.Connect();
            }
            catch (Exception e) { Debug.LogWarning("[Thanh toán] Không khởi tạo được Unity IAP: " + e.Message); }
        }

        static void OnStoreConnected()
        {
            connected = true;
            var defs = new List<ProductDefinition>();
            foreach (var (id, consumable) in LangCo.Gameplay.IapShop.Products)
                defs.Add(new ProductDefinition(id, consumable ? ProductType.Consumable : ProductType.NonConsumable)); // gói 1 lần / túi nén mua nhiều lần
            store.FetchProducts(defs);
            store.FetchPurchases(); // giao dịch chưa xác nhận sẽ được giao lại qua OnPurchasePending
        }

        // ---------- API cho giao diện ----------

        /// <summary>Giá theo tiền tệ của người chơi lấy từ store; null = chưa có (dùng giá ghi sẵn).</summary>
        public static string LocalizedPrice(string productId)
        {
            if (!UseRealStore) return null; // Web / PC: hiện giá ghi sẵn theo thiết kế
#if UNITY_EDITOR
            return null; // Fake Store trả giá giả ($0.01…) → Editor giữ giá theo thiết kế
#else
            var p = Ready ? store.GetProductById(productId) : null;
            var s = p?.metadata?.localizedPriceString;
            return string.IsNullOrEmpty(s) ? null : s;
#endif
        }

        /// <summary>Giá số + mã tiền tệ (VND, USD...) của gói, cho Firebase tracking. false = chưa có (Editor / chưa tải gói).</summary>
        public static bool TryGetPrice(string productId, out double price, out string currency)
        {
            price = 0; currency = "";
#if UNITY_EDITOR
            return false;
#else
            if (!UseRealStore || !Ready) return false;
            var p = store.GetProductById(productId);
            if (p == null || p.metadata == null) return false;
            price = (double)p.metadata.localizedPrice;
            currency = p.metadata.isoCurrencyCode ?? "";
            return true;
#endif
        }

        /// <summary>Mở bảng thanh toán. done(lỗi): "" = người chơi huỷ, null = thành công, còn lại = thông báo lỗi.</summary>
        public static void Buy(string productId, Action<string> done)
        {
            if (TestMode) { done?.Invoke(""); return; } // chế độ thử: không bao giờ mua
            if (!UseRealStore) { done?.Invoke(NoStoreMessage); return; }
            if (!Ready) { done?.Invoke("Cửa hàng chưa sẵn sàng, bạn thử lại sau nhé"); return; }
            var p = store.GetProductById(productId);
            if (p == null || !p.availableToPurchase) { done?.Invoke("Gói này chưa có trên cửa hàng"); return; }
            waiting[productId] = done;
            store.PurchaseProduct(p);
        }

        // ---------- Sự kiện từ store ----------

        static string ProductOf(Order o) => o?.CartOrdered?.Items()?.FirstOrDefault()?.Product?.definition?.id;

        static void OnPurchasePending(PendingOrder order)
        {
            if (purchased == null) { if (!queued.Contains(order)) queued.Add(order); return; } // chưa vào màn chơi: giữ lại
            Process(order);
        }

        static void Process(PendingOrder order)
        {
            string id = ProductOf(order);
            string tx = order.Info?.TransactionID;
            bool granted = false;
            foreach (PurchaseHandler h in purchased.GetInvocationList())
            {
                try { granted |= h(id, tx); }
                catch (Exception e) { Debug.LogException(e); }
            }
            if (granted)
            {
                store.ConfirmPurchase(order); // đã trao thưởng + lưu game → xác nhận
                Finish(id, null);
            }
            else Debug.LogWarning($"[Thanh toán] Chưa trao được {id} — giữ giao dịch, store sẽ giao lại lần sau");
        }

        static void DeliverQueued()
        {
            if (purchased == null || queued.Count == 0) return;
            var list = new List<PendingOrder>(queued);
            queued.Clear();
            foreach (var o in list) Process(o);
        }

        static void OnPurchaseConfirmed(Order order)
        {
            if (order is FailedOrder f) Debug.LogWarning($"[Thanh toán] Xác nhận thất bại {ProductOf(order)}: {f.FailureReason} — {f.Details}");
        }

        static void OnPurchaseFailed(FailedOrder f)
        {
            string id = ProductOf(f);
            Debug.Log($"[Thanh toán] Không mua {id}: {f.FailureReason} — {f.Details}");
            string msg;
            switch (f.FailureReason)
            {
                case PurchaseFailureReason.UserCancelled: msg = ""; break;
                case PurchaseFailureReason.ProductUnavailable: msg = "Gói này hiện không bán"; break;
                case PurchaseFailureReason.ExistingPurchasePending: msg = "Giao dịch trước đang xử lý"; break;
                case PurchaseFailureReason.DuplicateTransaction: msg = "Bạn đã mua gói này rồi"; break;
                default: msg = "Thanh toán không thành công"; break;
            }
            Finish(id, msg);
        }

        static void OnPurchaseDeferred(DeferredOrder d)
        {
            // Chờ phụ huynh duyệt (iOS Ask to Buy) / thanh toán chậm (Google): KHÔNG trao thưởng, đợi OnPurchasePending
            Finish(ProductOf(d), "Giao dịch đang chờ duyệt — gói sẽ đến khi thanh toán xong");
        }

        static void Finish(string productId, string error)
        {
            if (productId == null || !waiting.TryGetValue(productId, out var cb)) return;
            waiting.Remove(productId);
            cb?.Invoke(error);
        }

        /// <summary>Khôi phục giao dịch (bắt buộc có nút này trên iOS). Mỗi gói khôi phục đi qua OnPurchasePending.</summary>
        public static void Restore(Action<bool, string> done)
        {
            if (!UseRealStore) { done?.Invoke(false, NoStoreMessage); return; }
            if (!connected) { done?.Invoke(false, "Cửa hàng chưa sẵn sàng, bạn thử lại sau nhé"); return; }
            store.RestoreTransactions((ok, err) =>
            {
                Debug.Log($"[Thanh toán] Khôi phục giao dịch: {(ok ? "xong" : "lỗi " + err)}");
                done?.Invoke(ok, ok ? null : "Chưa khôi phục được, bạn thử lại sau nhé"); // lỗi của store là tiếng Anh: chỉ ghi log
            });
        }
    }
}
