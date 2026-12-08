using System.IO;
using System.Text.RegularExpressions;
using LangCo.Gameplay;
using LangCo.Shop;
using UnityEditor;
using UnityEngine;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Bảng thử mua (08/12). Trong Unity không bao giờ mất tiền thật (Fake Store / chế độ THỬ).
    /// - Chế độ THỬ (mặc định bật): bấm mua chỉ hiện popup "Đăng nhập", nút Đăng nhập bị khoá → không mua được.
    /// - "Bán lại": gói đã mua hiện lại trong cửa hàng (đồng hồ gói chạy lại). Phần thưởng đã nhận vẫn giữ.
    /// - Lúc Play sửa thẳng trong game + lưu; lúc không Play sửa trong file lưu.
    /// </summary>
    public class LangCoIapTester : EditorWindow
    {
        [MenuItem("Làng Cổ/Thanh toán: bảng thử mua (không mất tiền)")]
        static void Open() => GetWindow<LangCoIapTester>("Thử mua");

        static string SavePath => Path.Combine(Application.persistentDataPath, "langco_save.json");
        static readonly Regex IapBlock = new Regex("\"iap\":\\{[^{}]*\\}");

        void OnInspectorUpdate() => Repaint();

        void OnGUI()
        {
            EditorGUILayout.HelpBox("Trong Unity Editor KHÔNG BAO GIỜ trừ tiền thật — bảng Fake Store của Unity chỉ là giả lập.\n" +
                                    "Tiền thật chỉ trừ trên điện thoại, khi gói đã tạo trên Google Play Console / App Store.", MessageType.Info);

            bool test = IapStore.TestMode;
            bool nt = EditorGUILayout.ToggleLeft("Chế độ THỬ: bấm mua chỉ hiện popup Đăng nhập, nút Đăng nhập bị khoá — không mua được", test);
            if (nt != test) IapStore.TestMode = nt;
            EditorGUILayout.Space();

            var shop = Application.isPlaying ? FindFirstObjectByType<IapShop>() : null;
            var state = shop != null ? shop.state : ReadFileState();
            EditorGUILayout.LabelField(shop != null ? "Đang Play — sửa thẳng trong game" :
                                       state != null ? "Không Play — sửa trong file lưu" : "Chưa có bản lưu — các gói vẫn đang bán",
                                       EditorStyles.boldLabel);
            if (state == null && shop == null) return;

            foreach (var (id, title, productId) in IapShop.PackList)
            {
                bool bought = state.bought.Contains(id);
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(title, bought ? "ĐÃ MUA" : "đang bán");
                    GUI.enabled = bought;
                    if (GUILayout.Button("Bán lại", GUILayout.Width(80))) Apply(shop, id);
                    GUI.enabled = true;
                }
            }
            EditorGUILayout.LabelField("Túi nén vàng", state.goldFirstDone ? "đã nạp lần đầu" : "lần đầu x2");

            EditorGUILayout.Space();
            if (GUILayout.Button("Bán lại TẤT CẢ (kể cả x2 lần đầu Túi nén)", GUILayout.Height(28))) Apply(shop, null);
            EditorGUILayout.HelpBox("Bán lại chỉ làm gói hiện lại trong cửa hàng; vàng / tiền / công trình đã nhận vẫn giữ. " +
                                    "Muốn sạch hẳn thì dùng Làng Cổ/Xóa bản lưu. Đang mở cửa hàng thì đóng ra mở lại để thấy gói.", MessageType.None);
        }

        static void Apply(IapShop shop, string id)
        {
            if (shop != null)
            {
                IapShop.ResellInState(shop.state, id);
                var save = FindFirstObjectByType<SaveSystem>();
                if (save != null) save.Save();
            }
            else
            {
                string json = File.ReadAllText(SavePath);
                var m = IapBlock.Match(json);
                if (!m.Success) return;
                var s = JsonUtility.FromJson<IapShop.State>(m.Value.Substring("\"iap\":".Length));
                IapShop.ResellInState(s, id);
                json = json.Remove(m.Index, m.Length).Insert(m.Index, "\"iap\":" + JsonUtility.ToJson(s));
                File.WriteAllText(SavePath, json);
            }
            Debug.Log($"[Thanh toán THỬ] Đã bán lại {id ?? "tất cả các gói"}");
        }

        static IapShop.State ReadFileState()
        {
            if (!File.Exists(SavePath)) return null;
            var m = IapBlock.Match(File.ReadAllText(SavePath));
            return m.Success ? JsonUtility.FromJson<IapShop.State>(m.Value.Substring("\"iap\":".Length)) : new IapShop.State();
        }
    }
}
