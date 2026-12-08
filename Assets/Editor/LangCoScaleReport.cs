using System.Globalization;
using System.IO;
using System.Text;
using LangCo.Shop;
using UnityEditor;
using UnityEngine;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Menu "Làng Cổ/Báo cáo tỷ lệ công trình + nhân vật" (mục 3, 06/12) — CHỈ ĐỌC, không sửa gì.
    /// Công trình không phải prefab: BuildingLayer vẽ sprite ShopItem.mapSprite, scale = bề ngang ảnh / 320 px mỗi ô × mapScale
    /// (BuildingLayer.Layout). Nhân vật (người đi đường, người bán) cao 0,39 bề ngang ô (RoadWalkers / BuildingLayer.Vendor).
    /// Xuất bảng ra Console + ArtSource/bao_cao_ty_le.csv (mở bằng Excel).
    /// Đơn vị "ô" = bề ngang 1 ô thoi (0,4065 unit trên map; ô cao 0,2032 unit, tỉ lệ 2:1).
    /// </summary>
    static class LangCoScaleReport
    {
        const string CatalogPath = "Assets/Data/ShopCatalog.asset";
        const float ArtPixelsPerCell = 320f;   // = BuildingLayer.artPixelsPerCell
        const float PersonCells = 0.39f;       // = RoadWalkers.heightInCells = BuildingLayer.vendorHeightInCells

        static readonly string[] CategoryName = { "Dân cư", "Thương mại", "Cộng đồng", "Trang trí" };

        [MenuItem("Làng Cổ/Báo cáo tỷ lệ công trình + nhân vật", priority = 32)]
        static void Report()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath);
            if (catalog == null) { EditorUtility.DisplayDialog("Làng Cổ", "Không thấy " + CatalogPath, "OK"); return; }
            var ci = CultureInfo.InvariantCulture;
            var csv = new StringBuilder("Tên;Loại;Footprint;mapScale;Rộng (ô);Cao (ô);Bề ngang footprint (ô);Rộng/footprint;Cao / nhân vật;Pivot Y;Ghi chú\n");
            var log = new StringBuilder();
            foreach (var it in catalog.items)
            {
                var s = it.mapSprite;
                string cat = CategoryName[Mathf.Clamp((int)it.category, 0, 3)];
                if (s == null) { csv.AppendLine($"{it.displayName};{cat};{it.footprint.x}x{it.footprint.y};;;;;;;;THIẾU ẢNH"); continue; }
                float ms = it.mapScale > 0f ? it.mapScale : 1f;
                // bounds của sprite (Unity cắt theo vùng có hình nếu Mesh Type = Tight; ở đây lấy rect để khớp cách BuildingLayer tính)
                float w = s.rect.width / ArtPixelsPerCell * ms, h = s.rect.height / ArtPixelsPerCell * ms;
                float fpW = (it.footprint.x + it.footprint.y) * 0.5f;     // bề ngang thoi footprint tính theo ô
                float fill = w / Mathf.Max(0.01f, fpW);
                float vsPerson = h / PersonCells;
                float pivotY = s.pivot.y / Mathf.Max(1f, s.rect.height);
                string note = fill > 1.05f ? "TRÀN footprint" : fill < 0.85f ? "HỤT footprint" : "";
                if (Mathf.Abs(s.pivot.x / s.rect.width - 0.5f) > 0.02f || pivotY > 0.05f) note += (note.Length > 0 ? ", " : "") + "PIVOT lệch";
                csv.AppendLine(string.Join(";", it.displayName, cat, $"{it.footprint.x}x{it.footprint.y}", ms.ToString("0.##", ci),
                    w.ToString("0.00", ci), h.ToString("0.00", ci), fpW.ToString("0.0", ci), fill.ToString("0.00", ci),
                    vsPerson.ToString("0.0", ci), pivotY.ToString("0.000", ci), note));
                log.AppendLine($"{it.displayName,-26} {cat,-10} {it.footprint.x}x{it.footprint.y}  rộng {w:0.00} ô ({fill:P0} footprint)  cao {h:0.00} ô = {vsPerson:0.0} người  {note}");
            }
            csv.AppendLine($"Nhân vật (người đi đường / người bán);Nhân vật;-;-;-;{PersonCells.ToString("0.00", ci)};-;-;1.0;-;cao theo code, không theo ảnh");

            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "ArtSource", "bao_cao_ty_le.csv");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, csv.ToString(), new UTF8Encoding(true));
            Debug.Log($"[Tỷ lệ] 1 ô rộng 0,4065 unit · nhân vật cao {PersonCells} ô\n{log}\nĐã ghi {path}");
            EditorUtility.RevealInFinder(path);
        }
    }
}
