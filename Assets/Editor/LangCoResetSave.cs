using System.IO;
using UnityEditor;
using UnityEngine;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Menu "Làng Cổ/Xóa bản lưu (chơi lại từ đầu)".
    /// Nếu đang Play: dừng Play trước (vì lúc thoát game tự lưu lại), xóa xong mới báo.
    /// </summary>
    [InitializeOnLoad]
    static class LangCoResetSave
    {
        const string PendingKey = "LangCo.ResetSavePending";

        static LangCoResetSave()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(PendingKey, false))
                {
                    SessionState.SetBool(PendingKey, false);
                    DeleteSaves();
                }
            };
        }

        [MenuItem("Làng Cổ/Xóa bản lưu (chơi lại từ đầu)")]
        static void ResetSave()
        {
            if (!EditorUtility.DisplayDialog("Xóa bản lưu",
                    "Xóa toàn bộ tiến trình (xu, vàng, cấp, đường, công trình, nhiệm vụ) và chơi lại từ đầu?",
                    "Xóa", "Thôi")) return;

            if (EditorApplication.isPlaying)
            {
                SessionState.SetBool(PendingKey, true);   // xóa sau khi đã thoát Play (lúc thoát game còn tự lưu 1 lần)
                EditorApplication.isPlaying = false;
                return;
            }
            DeleteSaves();
        }

        const string PendingShopKey = "LangCo.ResetShopPending";

        /// <summary>Chỉ làm mới cửa hàng (gói đã mua, đồng hồ gói, x2 lần đầu Túi nén) — giữ nguyên tiến trình chơi.</summary>
        [MenuItem("Làng Cổ/Cửa hàng: bán lại các gói (giữ tiến trình)")]
        static void ResetShop()
        {
            if (EditorApplication.isPlaying)
            {
                SessionState.SetBool(PendingShopKey, true); // lúc thoát Play game còn tự lưu 1 lần → sửa sau khi thoát
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += WaitThenResetShop;
                return;
            }
            DoResetShop();
        }

        static void WaitThenResetShop()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.delayCall += WaitThenResetShop; return; }
            if (!SessionState.GetBool(PendingShopKey, false)) return;
            SessionState.SetBool(PendingShopKey, false);
            DoResetShop();
        }

        static void DoResetShop()
        {
            string p = Path.Combine(Application.persistentDataPath, "langco_save.json");
            if (!File.Exists(p)) { EditorUtility.DisplayDialog("Cửa hàng", "Chưa có bản lưu — các gói vẫn đang bán.", "OK"); return; }
            string json = File.ReadAllText(p);
            string fresh = "\"iap\":" + JsonUtility.ToJson(new LangCo.Gameplay.IapShop.State());
            var m = System.Text.RegularExpressions.Regex.Match(json, "\"iap\":\\{[^{}]*\\}");
            json = m.Success ? json.Remove(m.Index, m.Length).Insert(m.Index, fresh) : json;
            File.WriteAllText(p, json);
            Debug.Log("[Cửa hàng] Đã bán lại tất cả các gói (tiến trình chơi giữ nguyên)");
            EditorUtility.DisplayDialog("Cửa hàng", "Đã bán lại tất cả các gói. Bấm Play để thử.", "OK");
        }

        static void DeleteSaves()
        {
            string dir = Application.persistentDataPath;
            int n = 0;
            foreach (var f in new[] { "langco_save.json", "langco_save.bak.json", "langco_save.json.tmp" })
            {
                string p = Path.Combine(dir, f);
                if (File.Exists(p)) { File.Delete(p); n++; }
            }
            Debug.Log($"[Lưu] Đã xóa bản lưu ({n} file) — bấm Play để chơi lại từ đầu");
            EditorUtility.DisplayDialog("Xóa bản lưu", "Đã xóa. Bấm Play để chơi lại từ đầu.", "OK");
        }
    }
}
