using System.Collections.Generic;
using LangCo.Shop;
using UnityEngine;

namespace LangCo.Gameplay
{
    /// <summary>
    /// "Rễ cây luôn chạm đất" (06/12): cây / đồ trang trí không được đặt ở ô mà phần gốc (hàng điểm ảnh dưới cùng của nó)
    /// rơi lên hình một công trình — vì khi đó hoặc rễ đè lên nhà, hoặc gốc bị nhà che như lơ lửng trên mái.
    /// Hình dạng ảnh lấy từ ShopItem.mapMask (editor LangCoMapMask tạo sẵn; ảnh không bật Read/Write).
    /// </summary>
    public partial class BuildingLayer
    {
        const string RootsMessage = "Gốc cây phải nằm trên đất trống, đặt lùi ra khỏi nhà";
        readonly List<Vector3> rootPoints = new List<Vector3>();

        /// <summary>Ô thô của mặt nạ ảnh tại điểm thế giới w (false nếu ngoài ảnh hoặc chưa có mặt nạ).</summary>
        static bool MaskOpaque(Building o, Vector3 w)
        {
            var it = o.item;
            var r = o.renderer;
            var s = r != null ? r.sprite : null;
            if (s == null || it.mapMask == null || it.mapMaskW <= 0 || it.mapMask.Length != it.mapMaskW * it.mapMaskH) return false;
            Vector3 local = r.transform.InverseTransformPoint(w);
            if (r.flipX) local.x = -local.x;
            float u = (local.x * s.pixelsPerUnit + s.pivot.x) / s.rect.width;
            float v = (local.y * s.pixelsPerUnit + s.pivot.y) / s.rect.height;
            if (u < 0f || v < 0f || u >= 1f || v >= 1f) return false;
            return it.mapMask[(int)(v * it.mapMaskH) * it.mapMaskW + (int)(u * it.mapMaskW)] != 0;
        }

        /// <summary>Các điểm gốc / rễ của cây: những ô có hình ở dải dưới cùng (5% chiều cao) của ảnh, đổi ra toạ độ thế giới.</summary>
        void CollectRootPoints(Building t)
        {
            rootPoints.Clear();
            var it = t.item;
            var r = t.renderer;
            var s = r != null ? r.sprite : null;
            if (s == null || it.mapMask == null || it.mapMaskW <= 0 || it.mapMask.Length != it.mapMaskW * it.mapMaskH)
            {
                if (r != null) rootPoints.Add(r.transform.position); // chưa có mặt nạ: lấy đúng điểm gốc
                return;
            }
            int w = it.mapMaskW, h = it.mapMaskH;
            int j0 = -1;
            for (int j = 0; j < h && j0 < 0; j++)
                for (int i = 0; i < w; i++)
                    if (it.mapMask[j * w + i] != 0) { j0 = j; break; }
            if (j0 < 0) return;
            int j1 = Mathf.Min(h - 1, j0 + Mathf.Max(1, Mathf.RoundToInt(h * 0.05f)));
            for (int i = 0; i < w; i++)
                for (int j = j0; j <= j1; j++)
                {
                    if (it.mapMask[j * w + i] == 0) continue;
                    float px = (i + 0.5f) / w * s.rect.width - s.pivot.x;
                    float py = (j + 0.5f) / h * s.rect.height - s.pivot.y;
                    var local = new Vector3(px / s.pixelsPerUnit * (r.flipX ? -1f : 1f), py / s.pixelsPerUnit, 0f);
                    rootPoints.Add(r.transform.TransformPoint(local));
                    break; // mỗi cột 1 điểm (điểm thấp nhất)
                }
        }

        /// <summary>true nếu có điểm gốc / rễ của cây rơi lên hình một công trình khác (không tính cây / đồ trang trí khác).</summary>
        bool RootsOnBuilding(Building t)
        {
            if (t.renderer == null) return false;
            CollectRootPoints(t);
            if (rootPoints.Count == 0) return false;
            foreach (var o in buildings)
                if (o != t && o.renderer != null && !IsDecor(o.item) && RootsHit(o)) return true;
            return false;
        }

        /// <summary>Công trình (không phải trang trí) đang đặt / dời có đè lên gốc cây nào đã trồng không.</summary>
        bool TreeRootsUnder(Building house)
        {
            foreach (var t in buildings)
            {
                if (t == house || t.renderer == null || !IsDecor(t.item)) continue;
                if (!t.renderer.bounds.Intersects(house.renderer.bounds)) continue;
                CollectRootPoints(t);
                if (RootsHit(house)) return true;
            }
            return false;
        }

        bool RootsHit(Building o)
        {
            var ob = o.renderer.bounds;
            foreach (var p in rootPoints)
            {
                if (p.x < ob.min.x || p.x > ob.max.x || p.y < ob.min.y || p.y > ob.max.y) continue;
                if (MaskOpaque(o, p)) return true;
            }
            return false;
        }
    }
}
