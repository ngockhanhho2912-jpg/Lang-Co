using System;
using LangCo.Shop;
using UnityEngine;

namespace LangCo.Gameplay
{
    /// <summary>
    /// Móc cho hướng dẫn chơi (TutorialManager, 06/12): hỏi trạng thái công trình, tìm khung đồng hồ / túi xu để chỉ tay,
    /// và vài "ưu đãi" chỉ dùng trong hướng dẫn (đặt miễn phí, tăng tốc ngay, sạp có lời ngay). Không đổi luật chơi thường.
    /// </summary>
    public partial class BuildingLayer
    {
        /// <summary>Hướng dẫn: lần đặt kế tiếp không trừ tiền, không trừ lượt mua nhà (tự tắt sau khi đặt).</summary>
        [NonSerialized] public bool tutorialFreeNext;
        /// <summary>Hướng dẫn: chạm đồng hồ là xây xong ngay, không mở popup tăng tốc.</summary>
        [NonSerialized] public bool tutorialInstantSpeedup;

        /// <summary>Đã đặt trên map (đang xây hoặc đã xong) ít nhất 1 công trình mã id.</summary>
        public bool TutorialHasPlaced(string id) => Find(id, false) != null;

        /// <summary>Số công trình mã id trên map (builtOnly: chỉ tính cái đã xây xong).</summary>
        public int TutorialCount(string id, bool builtOnly)
        {
            int n = 0;
            foreach (var b in buildings)
                if (b.item != null && b.item.id == id && (!builtOnly || (b.built && !b.constructing))) n++;
            return n;
        }

        /// <summary>Đã đặt công trình có mã bắt đầu bằng prefix (vd. "ruong").</summary>
        public bool TutorialHasPlacedPrefix(string prefix)
        {
            if (string.IsNullOrEmpty(prefix)) return false;
            foreach (var b in buildings) if (b.item != null && b.item.id.StartsWith(prefix)) return true;
            return false;
        }

        /// <summary>Có công trình mã id đã xây xong.</summary>
        public bool TutorialHasBuilt(string id) => Find(id, true) != null;

        /// <summary>Đang đặt (ghost) đúng công trình id (id trống = công trình bất kỳ, không tính dời nhà).</summary>
        public bool TutorialPlacing(string id) => ghost != null && !moving && (string.IsNullOrEmpty(id) || ghost.item.id == id);

        /// <summary>Khung đồng hồ (chạm để tăng tốc) của công trình id đang xây.</summary>
        public RectTransform TutorialTimer(string id)
        {
            foreach (var b in buildings) if (b.item.id == id && b.constructing && b.timer != null) return b.timer;
            return null;
        }

        /// <summary>Túi xu chờ thu trên công trình id.</summary>
        public RectTransform TutorialHarvest(string id)
        {
            foreach (var b in buildings) if (b.item.id == id && b.harvestUI != null) return b.harvestUI;
            return null;
        }

        /// <summary>Cho công trình id (đã xây) có lời ngay để người mới thử thu tiền, khỏi chờ hết chu kỳ.</summary>
        public void TutorialProfitNow(string id)
        {
            var b = Find(id, true);
            if (b == null || b.harvestReady) return;
            if (HasGrowth(b)) { ShowHarvest(b); return; }
            b.nextProfitUtc = DateTime.UtcNow;
        }

        /// <summary>Điểm giữa công trình id trên màn hình (để camera / tay chỉ), null nếu chưa có.</summary>
        public Vector3? TutorialWorldPos(string id)
        {
            var b = Find(id, false);
            if (b == null || b.renderer == null) return null;
            return b.renderer.bounds.center;
        }

        Building Find(string id, bool builtOnly)
        {
            foreach (var b in buildings)
                if (b.item != null && b.item.id == id && (!builtOnly || (b.built && !b.constructing))) return b;
            return null;
        }
    }
}
