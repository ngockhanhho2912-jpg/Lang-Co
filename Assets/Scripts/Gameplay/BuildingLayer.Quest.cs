using System;
using System.Collections.Generic;
using LangCo.Analytics;
using LangCo.Shop;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.Gameplay
{
    /// <summary>Phần phục vụ Nhiệm vụ / Thành tích: truy vấn công trình, đặt công trình thưởng, tăng tốc.</summary>
    public partial class BuildingLayer
    {
        bool ghostFree;

        [Header("Tăng tốc")]
        [Tooltip("Chạm đồng hồ trên công trình đang xây: còn dưới số giây này thì xong ngay miễn phí (Excel: dưới 5 phút)")]
        public int freeSpeedupSeconds = 300;

        public struct PlacedInfo
        {
            public ShopItem item;
            public int a, b, level;
            public Vector2Int size;
            public bool built;
        }

        /// <summary>Mọi công trình đã đặt (kể cả đang xây).</summary>
        public IEnumerable<PlacedInfo> Placed()
        {
            foreach (var b in buildings)
                yield return new PlacedInfo { item = b.item, a = b.a, b = b.b, level = b.level, size = b.Size, built = b.built };
        }

        public int TotalPopulation => totalPop;
        public int TotalJobs => totalJobs;

        /// <summary>Gọi khi công trình miễn phí đang đặt được XÁC NHẬN đặt xuống (Kho dùng để trừ khỏi kho; huỷ thì không gọi).</summary>
        Action freePlaced;

        /// <summary>> 0: công trình đã xây được lấy lại từ Kho ở cấp này (đặt xuống là xong ngay).</summary>
        int ghostRestoreLevel;

        /// <summary>Đặt công trình được tặng (đổi xẻng / gói IAP / lấy từ Kho): không trừ tiền, không XP.
        /// restoreLevel > 0 = công trình người chơi đã cất vào kho từ map: giữ cấp, không phải xây lại.</summary>
        public bool BeginFreePlacement(ShopItem item, Action onPlaced = null, int restoreLevel = 0)
        {
            if (!BeginPlacement(item, false)) return false;
            ghostFree = true;
            freePlaced = onPlaced;
            ghostRestoreLevel = restoreLevel;
            if (bar != null && bar.priceText != null) bar.priceText.text = "Miễn phí";
            return true;
        }

        /// <summary>Tăng tốc: còn dưới freeSpeedupSeconds thì xong ngay (miễn phí).</summary>
        void SpeedUp(Building b)
        {
            if (b == null || !b.constructing) return;
            if (tutorialInstantSpeedup) { FinishSpeedUp(b, 0); return; } // hướng dẫn: chạm đồng hồ = xong ngay
            var shop = IapShop.Instance;
            if (shop != null)
            {
                // Popup "Tăng tốc": dưới freeSpeedupSeconds miễn phí, còn lâu hơn trả 1 nén / 10 phút (thiếu nén → popup Nén vàng)
                double total = b.upgradeTo > 0 ? ShopRules.UpgradeSeconds(b.item.Level(b.upgradeTo).cost) : b.item.buildSeconds;
                var art = b.item.icon != null ? b.item.icon : (b.renderer != null ? b.renderer.sprite : null);
                shop.ShowSpeedUp(b.item.displayName, art, () => (b.doneAtUtc - DateTime.UtcNow).TotalSeconds, total, freeSpeedupSeconds,
                                 cost => FinishSpeedUp(b, cost));
                return;
            }
            double left = (b.doneAtUtc - DateTime.UtcNow).TotalSeconds;
            if (left > freeSpeedupSeconds)
            {
                if (b.timerText != null) StartCoroutine(FlashTimer(b, $"Dưới {freeSpeedupSeconds / 60} phút mới tăng tốc được"));
                return;
            }
            FinishSpeedUp(b, 0);
        }

        /// <summary>1 công trình đang xây / nâng cấp — cho thẻ "Tăng tốc" trong cửa hàng.</summary>
        public struct SpeedTarget
        {
            public string name;
            public Sprite art;
            public Func<double> secondsLeft;
            public double total;
            public Action<int> finish;
        }

        /// <summary>Các công trình đang xây / nâng cấp, cái sắp xong trước lên đầu.</summary>
        public List<SpeedTarget> SpeedTargets()
        {
            var list = new List<SpeedTarget>();
            foreach (var b in buildings)
            {
                if (!b.constructing) continue;
                var bb = b;
                list.Add(new SpeedTarget
                {
                    name = bb.upgradeTo > 0 ? $"{bb.item.displayName} (lên cấp {bb.upgradeTo})" : bb.item.displayName,
                    art = bb.item.icon != null ? bb.item.icon : (bb.renderer != null ? bb.renderer.sprite : null),
                    secondsLeft = () => (bb.doneAtUtc - DateTime.UtcNow).TotalSeconds,
                    total = bb.upgradeTo > 0 ? ShopRules.UpgradeSeconds(bb.item.Level(bb.upgradeTo).cost) : bb.item.buildSeconds,
                    finish = cost => FinishSpeedUp(bb, cost),
                });
            }
            list.Sort((x, y) => x.secondsLeft().CompareTo(y.secondsLeft()));
            return list;
        }

        void FinishSpeedUp(Building b, int goldCost)
        {
            if (b == null || !b.constructing) return;
            if (goldCost > 0) Debug.Log($"[Công trình] Tăng tốc bằng {goldCost} nén vàng");
            // Firebase: nén vàng đã bị trừ ở popup Tăng tốc (IapShop) trước khi gọi tới đây
            Tracking.Speedup(b.item.id, Math.Max(0, (b.doneAtUtc - DateTime.UtcNow).TotalMinutes), goldCost);
            if (goldCost > 0 && hud != null) Tracking.Spend(TrkCurrency.Gold, goldCost, TrkReason.Speedup, b.item.id, hud.gold);
            b.doneAtUtc = DateTime.UtcNow;
            Debug.Log($"[Công trình] Tăng tốc {b.item.displayName}");
            SpedUp?.Invoke();
            UpdateConstruction(b);
        }

        System.Collections.IEnumerator FlashTimer(Building b, string text)
        {
            b.flashUntil = Time.unscaledTime + 1.8f;
            if (b.timerText != null) b.timerText.text = text;
            yield return new WaitForSecondsRealtime(1.8f);
        }
    }
}
