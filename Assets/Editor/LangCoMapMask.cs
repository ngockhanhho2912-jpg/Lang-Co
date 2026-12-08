using System.IO;
using LangCo.Shop;
using UnityEditor;
using UnityEngine;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Mặt nạ hình dạng ảnh công trình / cây (06/12) cho luật "rễ cây luôn chạm đất" trong BuildingLayer.
    /// Ảnh map không bật Read/Write nên lúc chạy game không đọc được pixel: editor đọc file PNG, thu về lưới thô
    /// (MaskW cột) rồi ghi vào ShopItem.mapMask. Tự chạy khi mở / biên dịch lại project nếu còn công trình chưa có mặt nạ;
    /// menu "Làng Cổ/Tạo lại mặt nạ ảnh công trình" để tạo lại hết (vd. sau khi thay ảnh).
    /// </summary>
    [InitializeOnLoad]
    static class LangCoMapMask
    {
        const string CatalogPath = "Assets/Data/ShopCatalog.asset";
        const int MaskW = 96;
        const float AlphaMin = 0.3f;

        static LangCoMapMask()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                Build(false);
            };
        }

        [MenuItem("Làng Cổ/Tạo lại mặt nạ ảnh công trình", priority = 33)]
        static void Rebuild() => Build(true);

        static void Build(bool force)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath);
            if (catalog == null) return;
            int made = 0;
            foreach (var it in catalog.items)
            {
                if (it == null || it.mapSprite == null) continue;
                bool ok = it.mapMask != null && it.mapMaskW > 0 && it.mapMask.Length == it.mapMaskW * it.mapMaskH;
                if (ok && !force) continue;
                if (Make(it)) made++;
            }
            if (made == 0) return;
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Mặt nạ ảnh] Đã tạo mặt nạ cho {made} công trình (luật rễ cây chạm đất)");
        }

        static bool Make(ShopItem it)
        {
            var s = it.mapSprite;
            string path = AssetDatabase.GetAssetPath(s.texture);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
            var img = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!img.LoadImage(File.ReadAllBytes(path))) { Object.DestroyImmediate(img); return false; }
            // sprite.rect tính theo ảnh đã import (có thể bị thu nhỏ) → đổi sang tỉ lệ rồi áp lên ảnh gốc
            float kx = img.width / (float)s.texture.width, ky = img.height / (float)s.texture.height;
            var r = s.rect;
            float rx = r.x * kx, ry = r.y * ky, rw = r.width * kx, rh = r.height * ky;
            int w = MaskW, h = Mathf.Clamp(Mathf.RoundToInt(MaskW * r.height / r.width), 8, 192);
            var mask = new byte[w * h];
            var px = img.GetPixels32();
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    // lấy alpha lớn nhất trong 3×3 điểm của ô lưới
                    byte best = 0;
                    for (int sy = 0; sy < 3 && best == 0; sy++)
                        for (int sx = 0; sx < 3; sx++)
                        {
                            int x = Mathf.Clamp(Mathf.FloorToInt(rx + (i + (sx + 0.5f) / 3f) * rw / w), 0, img.width - 1);
                            int y = Mathf.Clamp(Mathf.FloorToInt(ry + (j + (sy + 0.5f) / 3f) * rh / h), 0, img.height - 1);
                            if (px[y * img.width + x].a > AlphaMin * 255f) { best = 1; break; }
                        }
                    mask[j * w + i] = best;
                }
            Object.DestroyImmediate(img);
            it.mapMaskW = w; it.mapMaskH = h; it.mapMask = mask;
            return true;
        }
    }
}
