using System.Collections.Generic;
using UnityEngine;

namespace LangCo.Shop
{
    /// <summary>
    /// Danh sách công trình của Shop xây dựng (Assets/Data/ShopCatalog.asset).
    /// Lưu ý: class này PHẢI nằm trong file trùng tên (ShopCatalog.cs) thì Unity mới lưu được thành asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Làng Cổ/Shop Catalog", fileName = "ShopCatalog")]
    public class ShopCatalog : ScriptableObject
    {
        [Tooltip("Phiên bản bảng giá đã nạp (menu dựng scene tự quản lý). Đừng sửa tay.")]
        public int dataVersion;
        public List<ShopItem> items = new List<ShopItem>();

        public List<ShopItem> Of(ShopCategory category)
        {
            var list = new List<ShopItem>();
            foreach (var it in items) if (it != null && it.category == category) list.Add(it);
            return list;
        }
    }
}
