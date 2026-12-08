using System.Collections.Generic;
using LangCo.Shop;
using UnityEditor;
using UnityEngine;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Tên ngắn trên thẻ shop Dân cư (06/12, người dùng chọn "tên đặc điểm": bỏ chữ Nhà tranh / Nhà ngói vì ảnh đã cho thấy mái).
    /// Tự điền vào ShopItem.shortName khi mở / biên dịch lại project (chỉ điền ô còn trống — tên bạn tự sửa trong Inspector được giữ).
    /// Menu "Làng Cổ/Điền lại tên ngắn thẻ shop" để ghi đè lại theo bảng này.
    /// </summary>
    [InitializeOnLoad]
    static class LangCoShortNames
    {
        const string CatalogPath = "Assets/Data/ShopCatalog.asset";

        static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            { "nha_tranh_san_phoi", "Sân phơi" }, { "nha_tranh_dun_rom", "Đụn rơm" }, { "nha_tranh_chuong_ga", "Chuồng gà" },
            { "nha_tranh_3_gian", "Ba gian" }, { "nha_tranh_co_chai", "Có chái" }, { "nha_tranh_gian_bau", "Giàn bầu" },
            { "nha_tranh_gian_bep", "Gian bếp" }, { "nha_tranh_ao_vit", "Ao vịt" }, { "nha_ngoi_vuon_rau", "Vườn rau" },
            { "nha_ngoi_tuong_hoa", "Tường hoa" }, { "nha_ngoi_co_dan_ga", "Đàn gà" }, { "nha_ngoi_phoi_thoc", "Phơi thóc" },
            { "nha_ngoi_hang_cau", "Hàng cau" }, { "nha_ngoi_co_vai_tuong", "Vại tương" }, { "nha_ngoi_chu_l", "Chữ L" },
            { "nha_ngoi_tuong_bao", "Tường bao" }, { "nha_ngoi_chuong_trau", "Chuồng trâu" }, { "nha_ngoi_cong_gach", "Cổng gạch" },
            { "nha_vuon_cay_trai", "Vườn cây trái" }, { "nha_vuon_cay_canh", "Vườn cây cảnh" }, { "nha_co_be_can", "Bể cạn" },
            { "phu_ao_sen", "Phủ ao sen" }, { "dinh_co_nha_quan", "Dinh quan" },
        };

        static LangCoShortNames()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                Fill(false);
            };
        }

        [MenuItem("Làng Cổ/Điền lại tên ngắn thẻ shop", priority = 34)]
        static void Refill() => Fill(true);

        static void Fill(bool force)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath);
            if (catalog == null) return;
            int n = 0;
            foreach (var it in catalog.items)
            {
                if (it == null || !Names.TryGetValue(it.id, out var s)) continue;
                if (!force && !string.IsNullOrWhiteSpace(it.shortName)) continue;
                if (it.shortName == s) continue;
                it.shortName = s; n++;
            }
            if (n == 0) return;
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Shop] Điền tên ngắn cho {n} thẻ Dân cư");
        }
    }
}
