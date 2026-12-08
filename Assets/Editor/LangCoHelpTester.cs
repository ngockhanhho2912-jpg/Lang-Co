using LangCo.Help;
using UnityEditor;
using UnityEngine;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Cửa sổ thử Giúp dân làng (07/12). Lúc Play:
    /// - "Chơi liên tục 50 lời nhờ": lần lượt HELP_01 → HELP_50, giúp xong cái này tự ra cái kế tiếp và tự mở popup;
    ///   lời nhờ làng chưa làm được (thiếu công trình / đường) tự bỏ qua, cuối cùng Console liệt kê lý do.
    /// - "Từ đây": chơi liên tục bắt đầu từ lời nhờ đó. "Sinh": chỉ ra đúng 1 lời nhờ.
    /// </summary>
    public class LangCoHelpTester : EditorWindow
    {
        Vector2 scroll;
        string filter = "";

        [MenuItem("Làng Cổ/Giúp dân: thử từng lời nhờ")]
        static void Open() => GetWindow<LangCoHelpTester>("Thử Giúp dân");

        void OnGUI()
        {
            var cat = HelpCatalog.Load();
            if (cat == null) { EditorGUILayout.HelpBox("Chưa có Resources/Help/HelpCatalog — chạy menu nhập từ Excel.", MessageType.Warning); return; }
            var hm = HelpManager.Instance;
            bool playing = Application.isPlaying && hm != null;
            if (!playing) EditorGUILayout.HelpBox("Bấm Play, rồi bấm \"Chơi liên tục 50 lời nhờ\" (hoặc nút Từ đây / Sinh ở từng dòng).", MessageType.Info);

            GUI.enabled = playing;
            if (playing && hm.ChainOn)
            {
                EditorGUILayout.HelpBox($"Đang chơi liên tục: {hm.ChainCurrent ?? "…"}  (đã xong {hm.ChainDone}, chưa đủ điều kiện {hm.ChainSkipped.Count})", MessageType.None);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Bỏ qua lời nhờ này", GUILayout.Height(26))) hm.DebugChainSkip();
                    if (GUILayout.Button("Dừng chơi liên tục", GUILayout.Height(26))) hm.DebugChainStop();
                }
            }
            else if (GUILayout.Button("▶  Chơi liên tục 50 lời nhờ (từ HELP_01)", GUILayout.Height(32))) hm.DebugPlayAll(0);

            if (playing && hm.ChainSkipped.Count > 0)
                EditorGUILayout.HelpBox("Đẩy xuống cuối — chưa đủ điều kiện (đủ rồi tự hiện):\n" + string.Join("\n", hm.ChainSkipped), MessageType.Warning);

            if (GUILayout.Button("Cho mọi sạp có tiền ngay (để thử HELP_36)")) hm.DebugShopsReady();

            using (new EditorGUILayout.HorizontalScope())
            {
                filter = EditorGUILayout.TextField("Lọc", filter);
                if (GUILayout.Button("Xoá hết bong bóng", GUILayout.Width(130))) hm.DebugClear();
            }
            GUI.enabled = true;

            scroll = EditorGUILayout.BeginScrollView(scroll);
            for (int i = 0; i < cat.quests.Count; i++)
            {
                var q = cat.quests[i];
                if (q == null) continue;
                string label = $"{q.id}  {q.title}  [{string.Join("+", q.actions)}]  Lv {q.level}{(q.rare ? "  (hiếm)" : "")}";
                if (filter.Length > 0 && label.ToLowerInvariant().IndexOf(filter.ToLowerInvariant()) < 0) continue;
                using (new EditorGUILayout.HorizontalScope())
                {
                    bool current = playing && hm.ChainOn && hm.ChainCurrent == q.id;
                    EditorGUILayout.LabelField((current ? "▶ " : "") + label);
                    GUI.enabled = playing;
                    if (GUILayout.Button("Từ đây", GUILayout.Width(56))) hm.DebugPlayAll(i);
                    if (GUILayout.Button("Sinh", GUILayout.Width(44))) hm.DebugSpawn(q.id);
                    GUI.enabled = true;
                }
            }
            EditorGUILayout.EndScrollView();
        }

        void OnInspectorUpdate() => Repaint();
    }
}
