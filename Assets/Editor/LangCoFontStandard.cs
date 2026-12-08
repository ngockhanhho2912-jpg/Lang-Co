using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using LangCo.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Chuẩn hoá cỡ chữ các popup trong scene Game theo bộ UiFont (chốt 06/12):
    /// tiêu đề 60 · nội dung 38 · nút 42 · số liệu 40 · chú thích (sàn) 32 · badge 28; tự co không dưới 28.
    ///
    /// - Menu "Làng Cổ/Chữ popup: chuẩn hoá cỡ chữ": sửa thẳng scene Game đang có (không dựng lại, không mất chỉnh tay khác),
    ///   ghi Undo nên Ctrl+Z được. Chạy lại bao nhiêu lần cũng ra cùng kết quả.
    /// - LangCoSceneBuilder.BuildGame cũng gọi Apply() ở cuối, nên "Dựng lại màn chơi" vẫn ra đúng cỡ mới.
    /// - Menu "Làng Cổ/Chữ popup: kiểm tra tràn chữ": dò mọi chữ trong Canvas (cả popup đang ẩn; khi đang Play thì cả popup dựng
    ///   bằng code đang mở) và báo ra Console: chữ nhỏ hơn sàn, chữ bị cắt, chữ tràn khỏi khung / khỏi popup, hai chữ đè nhau.
    ///
    /// Popup dựng bằng code (Cài đặt, Kho, Level, Lên cấp, IAP) đã dùng UiFont trực tiếp trong script của chúng.
    /// Thẻ trong Shop bị ShopPanel thu nhỏ ~0,88 lúc chạy nên cỡ thiết kế ở đây = cỡ chuẩn / 0,88.
    /// </summary>
    [InitializeOnLoad]
    public static class LangCoFontStandard
    {
        const string GameScenePath = "Assets/Scenes/Game.unity";
        const float ShopCardScale = 0.88f; // = ShopPanel.maxCardScale

        static int Card(int size) => Mathf.RoundToInt(size / ShopCardScale);

        // Bấm Play khi scene Game chưa chuẩn hoá cỡ chữ → hỏi và chuẩn hoá luôn (06/12: lần đầu quên chạy menu, chữ vẫn bé)
        static LangCoFontStandard()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s != PlayModeStateChange.ExitingEditMode) return;
                var scene = SceneManager.GetActiveScene();
                if (scene.path != GameScenePath) return;
                var canvas = scene.GetRootGameObjects().Select(g => g.GetComponent<Canvas>()).FirstOrDefault(c => c != null);
                var probe = canvas != null ? canvas.transform.Find("SafeArea/DailyQuestPopup/Window/Title") : null;
                var t = probe != null ? probe.GetComponent<Text>() : null;
                if (t == null || t.fontSize == UiFont.Title) return;
                if (!EditorUtility.DisplayDialog("Làng Cổ", "Scene Game chưa được chuẩn hoá cỡ chữ popup (chữ vẫn cỡ cũ).\nChuẩn hoá ngay rồi chạy?", "Chuẩn hoá", "Bỏ qua"))
                    return;
                int n = Apply(canvas.transform);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[Cỡ chữ] Đã chuẩn hoá {n} chữ trong scene Game trước khi Play.");
            };
        }

        /// <summary>1 luật: đường dẫn (tính từ SafeArea, '*' = 1 tên bất kỳ) → cỡ chữ, tự co (min > 0), chỉnh khung.</summary>
        class Rule
        {
            public Regex path;
            public int size;
            public int fitMin;          // > 0: bật tự co (Best Fit) từ size xuống fitMin
            public float lineSpacing;   // > 0: đặt lại giãn dòng
            public Action<RectTransform> rect; // chỉnh khung (vị trí / kích thước) nếu cần
            public string pattern;
        }

        static Rule R(string pattern, int size, int fitMin = 0, Action<RectTransform> rect = null, float lineSpacing = 0f) => new Rule
        {
            pattern = pattern,
            path = new Regex("^" + string.Join("/", pattern.Split('/').Select(p => p == "*" ? "[^/]+" : p.Replace("*", "[^/]*"))) + "$"),
            size = size, fitMin = fitMin, rect = rect, lineSpacing = lineSpacing,
        };

        static void Pos(RectTransform rt, float? x, float? y) =>
            rt.anchoredPosition = new Vector2(x ?? rt.anchoredPosition.x, y ?? rt.anchoredPosition.y);
        static void Size(RectTransform rt, float? w, float? h) =>
            rt.sizeDelta = new Vector2(w ?? rt.sizeDelta.x, h ?? rt.sizeDelta.y);

        static readonly Rule[] Rules =
        {
            // ---------------- Shop xây dựng ----------------
            R("Shop/Window/Title", UiFont.Title),
            R("Shop/Window/Tabs/*/Visual/Badge/Count", UiFont.Badge),
            R("Shop/Window/Scroll/Content/CardTemplate/Card/Name", Card(42), Card(32), rt => Size(rt, null, 82f)), // = ShopCard.ApplyDesignFonts
            R("Shop/Window/Scroll/Content/CardTemplate/Card/Stats/*/Value", Card(40)),
            R("Shop/Window/Scroll/Content/CardTemplate/Price/Value", Card(44)),

            // ---------------- Popup mua / nâng cấp (cùng khung) ----------------
            R("BuyPopup/Window/Title", UiFont.Title, 44, rt => { Pos(rt, null, -44f); Size(rt, null, 98f); }),
            R("UpgradePopup/Window/Title", UiFont.Title, 44, rt => { Pos(rt, null, -44f); Size(rt, null, 98f); }),
            R("BuyPopup/Window/Rarity/Text", UiFont.Caption, 0, rt => RarityTag(rt)),
            R("UpgradePopup/Window/Rarity/Text", UiFont.Caption, 0, rt => RarityTag(rt)),
            R("*/Window/Card/BuildingLevel", UiFont.Body),
            R("*/Window/Card/Size/Text", UiFont.Badge),
            R("BuyPopup/Window/Row*/Label", UiFont.Body),
            R("BuyPopup/Window/Row*/Value/Value", UiFont.Body),
            R("UpgradePopup/Window/StatRow/Label", UiFont.Body),
            R("UpgradePopup/Window/StatRow/Value/Value", UiFont.Body),
            R("UpgradePopup/Window/StatRow/Value/Delta", UiFont.Body),
            R("UpgradePopup/Window/*Xp/Content/Text", UiFont.Caption),
            R("BuyPopup/Window/BuyBox/MuaLabel/Text", UiFont.Caption),
            R("UpgradePopup/Window/UpgradeBox/UpgradeLabel/Text", UiFont.Caption, 0,
              rt => { if (rt.parent is RectTransform pill) Size(pill, Mathf.Max(pill.sizeDelta.x, 380f), null); }),
            R("*/Window/*Box/InstantLabel", UiFont.Caption),
            R("*/Window/*Box/TimeLabel", UiFont.Caption),
            R("*/Window/*Box/*Button/Value", UiFont.Number),

            // ---------------- Mở rộng đất ----------------
            R("LandPopup/Window/Title", UiFont.Title),
            R("LandPopup/Window/Buttons/*/Value", UiFont.Number),
            // Question đang 40 (> nội dung 38): giữ nguyên

            // ---------------- Nhiệm vụ hàng ngày ----------------
            // (tiêu đề + đồng hồ đè nhau: sửa bố cục ở mục 2; ở đây chỉ nới khung đồng hồ cho chữ 32)
            R("DailyQuestPopup/Window/Title", UiFont.Title),
            R("DailyQuestPopup/Window/Timer/Text", UiFont.Caption, 0,
              rt => { if (rt.parent is RectTransform pill) Size(pill, Mathf.Max(pill.sizeDelta.x, 290f), null); }),
            R("DailyQuestPopup/Window/AllDone/Title", UiFont.Body, UiFont.Caption, rt => Size(rt, 740f, 62f)),
            R("DailyQuestPopup/Window/AllDone/Reward*/Text", UiFont.Number),
            R("DailyQuestPopup/Window/Bar/Label", UiFont.Caption),
            R("DailyQuestPopup/Window/Card*/Bar/Label", UiFont.Caption, 0, rt => { if (rt.parent is RectTransform bar) Pos(bar, null, -200f); }),
            R("DailyQuestPopup/Window/Card*/Shovel/Text", UiFont.Number, 0, rt => { if (rt.parent is RectTransform sh) Pos(sh, null, -256f); }),
            // Mô tả nhiệm vụ: tối đa 2 dòng, tự co 38 → 28; icon nhỏ lại / dời lên để có chỗ
            R("DailyQuestPopup/Window/Card*/Text", UiFont.Body, UiFont.MinReadable, rt =>
            {
                Pos(rt, null, -137f); Size(rt, 315f, 84f);
                var icon = rt.parent != null ? rt.parent.Find("Icon") as RectTransform : null;
                if (icon != null) { Pos(icon, null, -56f); Size(icon, 80f, 80f); }
            }, lineSpacing: 0.8f),
            R("DailyQuestPopup/Window/Footer", UiFont.Caption, 0, null, lineSpacing: 1.1f),

            // ---------------- Thành tích ----------------
            R("AchievementPopup/Window/Title", UiFont.Title),
            R("AchievementPopup/Window/Panel/Empty", UiFont.Body),
            R("AchievementPopup/Window/Panel/Viewport/Content/RowTemplate/Title", UiFont.Body, UiFont.MinReadable,
              rt => { rt.offsetMin = new Vector2(rt.offsetMin.x, -78f); rt.offsetMax = new Vector2(rt.offsetMax.x, -8f); }),
            R("AchievementPopup/Window/Panel/Viewport/Content/RowTemplate/BarHolder/Bar/Label", UiFont.Caption),
            R("AchievementPopup/Window/Panel/Viewport/Content/RowTemplate/Reward/Text", UiFont.Number, UiFont.MinReadable, rt => Size(rt, null, 56f)),
            // Claim ("Lấy phần thưởng!") đang 42 = cỡ nút: giữ nguyên

            // ---------------- Thanh đặt công trình / làm đường (HUD) ----------------
            R("PlacePopup/Panel/Message/Text", UiFont.Caption),
            R("RoadBar/Panel/Hint/Text", 30),
            R("RoadBar/Panel/Tray/Label_*/Text", UiFont.Badge, 0, rt => RoadLabel(rt)),

            // ---------------- HUD ----------------
            R("DailyButton/Time", UiFont.Badge),
        };

        /// <summary>Nhãn độ hiếm ("Huyền thoại" dài nhất): rộng 190, dời xuống dưới tiêu đề 60.</summary>
        static void RarityTag(RectTransform text)
        {
            if (!(text.parent is RectTransform tag)) return;
            Size(tag, Mathf.Max(tag.sizeDelta.x, 190f), null);
            Pos(tag, null, -112f);
        }

        /// <summary>Khay làm đường: 4 nhãn chữ 28 cần rộng hơn → giãn nút cách nhau 172 (cũ 162), khay rộng 729 (cũ 689).</summary>
        static void RoadLabel(RectTransform text)
        {
            if (!(text.parent is RectTransform pill) || !(pill.parent is RectTransform tray)) return;
            const float spacing = 172f;
            int count = 0;
            for (int i = 0; tray.Find("Road_" + i) != null; i++) count = i + 1;
            if (!int.TryParse(pill.name.Substring(pill.name.LastIndexOf('_') + 1), out int idx)) return;
            float x = (idx - (count - 1) * 0.5f) * spacing;
            Pos(pill, x, null);
            Size(pill, null, 44f);
            var hlg = pill.GetComponent<HorizontalLayoutGroup>();
            if (hlg != null) { Undo.RecordObject(hlg, "Chuẩn hoá cỡ chữ"); hlg.padding = new RectOffset(12, 12, 0, 2); }
            if (tray.Find("Road_" + idx) is RectTransform btn) { Undo.RecordObject(btn, "Chuẩn hoá cỡ chữ"); Pos(btn, x, null); }
            Undo.RecordObject(tray, "Chuẩn hoá cỡ chữ");
            Size(tray, Mathf.Max(tray.sizeDelta.x, 689f + (count - 1) * (spacing - 162f)), null);
        }

        // =====================================================================
        // Áp dụng
        // =====================================================================

        [MenuItem("Làng Cổ/Chữ popup: chuẩn hoá cỡ chữ", priority = 30)]
        static void ApplyMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Làng Cổ", "Hãy bấm Stop (thoát chế độ Play) trước.", "OK");
                return;
            }
            var scene = SceneManager.GetActiveScene();
            if (scene.path != GameScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(GameScenePath);
            }
            var canvas = scene.GetRootGameObjects().Select(g => g.GetComponent<Canvas>()).FirstOrDefault(c => c != null);
            if (canvas == null)
            {
                EditorUtility.DisplayDialog("Làng Cổ", "Không thấy Canvas trong scene Game.", "OK");
                return;
            }
            var log = new StringBuilder();
            int n = Apply(canvas.transform, log);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Cỡ chữ] Đã chuẩn hoá {n} chữ trong scene Game:\n{log}");
            EditorUtility.DisplayDialog("Làng Cổ",
                $"Đã chuẩn hoá {n} chữ trong scene Game và lưu scene.\n\n" +
                "Bấm Play, mở từng popup rồi chạy menu \"Làng Cổ/Chữ popup: kiểm tra tràn chữ\" để dò chữ tràn / đè.\n" +
                "Muốn quay lại: Ctrl+Z (trước khi đóng Unity).", "OK");
        }

        /// <summary>Áp bộ cỡ chữ cho mọi chữ dưới Canvas/SafeArea. Trả về số chữ đã đổi.</summary>
        public static int Apply(Transform canvas, StringBuilder log = null)
        {
            var safe = canvas.Find("SafeArea");
            if (safe == null) return 0;
            Undo.RegisterFullObjectHierarchyUndo(safe.gameObject, "Chuẩn hoá cỡ chữ"); // Ctrl+Z trả lại cả khung đã dời
            int changed = 0;
            foreach (var t in safe.GetComponentsInChildren<Text>(true))
            {
                string path = RelPath(t.transform, safe);
                var rule = Rules.FirstOrDefault(r => r.path.IsMatch(path));
                if (rule == null) continue;

                Undo.RecordObject(t, "Chuẩn hoá cỡ chữ");
                Undo.RecordObject(t.rectTransform, "Chuẩn hoá cỡ chữ");
                if (t.rectTransform.parent != null) Undo.RecordObject(t.rectTransform.parent, "Chuẩn hoá cỡ chữ");
                int old = t.fontSize;
                rule.rect?.Invoke(t.rectTransform);
                if (rule.lineSpacing > 0f) t.lineSpacing = rule.lineSpacing;
                if (rule.fitMin > 0) UiFont.Fit(t, rule.size, rule.fitMin);
                else
                {
                    t.fontSize = rule.size;
                    if (t.resizeTextForBestFit) { t.resizeTextMaxSize = rule.size; t.resizeTextMinSize = UiFont.MinFor(rule.size); }
                }
                EditorUtility.SetDirty(t);
                changed++;
                log?.AppendLine($"  {path}: {old} → {rule.size}" + (rule.fitMin > 0 ? $" (tự co tới {rule.fitMin})" : ""));
            }
            return changed;
        }

        static string RelPath(Transform t, Transform root)
        {
            var parts = new List<string>();
            for (var p = t; p != null && p != root; p = p.parent) parts.Add(p.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        // =====================================================================
        // Kiểm tra tràn / đè
        // =====================================================================

        class Info
        {
            public Text text;
            public string path;
            public Transform popup;   // con trực tiếp của Canvas / SafeArea chứa chữ này
            public Rect glyphs;       // khung mực chữ (toạ độ canvas)
            public bool visible;
        }

        [MenuItem("Làng Cổ/Chữ popup: kiểm tra tràn chữ", priority = 31)]
        static void CheckMenu()
        {
            var problems = Check(out int total);
            foreach (var (msg, ctx) in problems) Debug.LogWarning("[Cỡ chữ] " + msg, ctx);
            string mode = Application.isPlaying ? "đang Play: đã dò cả popup dựng bằng code đang mở" : "chế độ Edit: popup dựng bằng code chỉ dò được khi Play và mở popup";
            Debug.Log($"[Cỡ chữ] Đã dò {total} chữ ({mode}). Vấn đề: {problems.Count}.");
            EditorUtility.DisplayDialog("Làng Cổ", problems.Count == 0
                ? $"Đã dò {total} chữ: không có chữ tràn / đè / bị cắt / nhỏ hơn sàn.\n\n({mode})"
                : $"Đã dò {total} chữ: có {problems.Count} chỗ cần xem — chi tiết ở Console (bấm vào dòng để chọn object).\n\n({mode})", "OK");
        }

        static List<(string, UnityEngine.Object)> Check(out int total)
        {
            var problems = new List<(string, UnityEngine.Object)>();
            var infos = new List<Info>();
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;
                foreach (var go in scene.GetRootGameObjects())
                {
                    var canvas = go.GetComponent<Canvas>();
                    if (canvas == null) continue;
                    foreach (var t in go.GetComponentsInChildren<Text>(true))
                        if (!string.IsNullOrEmpty(t.text)) infos.Add(Measure(t, canvas.transform));
                }
            }
            total = infos.Count;
            const float Tol = 4f;

            foreach (var i in infos)
            {
                var t = i.text;
                var gen = new TextGenerator();
                var st = t.GetGenerationSettings(t.rectTransform.rect.size);
                st.scaleFactor = 1f;
                gen.Populate(t.text, st);
                int used = t.resizeTextForBestFit ? gen.fontSizeUsedForBestFit : t.fontSize;
                bool hud = !IsPopup(i.popup);
                if (used < UiFont.MinReadable && !hud)
                    problems.Add(($"Chữ nhỏ {used} (< sàn {UiFont.MinReadable}): {i.path}  \"{Short(t.text)}\"", t));
                if (t.verticalOverflow == VerticalWrapMode.Truncate)
                {
                    // dựng lại ở cùng cỡ nhưng không cắt: nhiều đỉnh hơn = bản thật đang bị cắt mất chữ
                    var full = st;
                    full.resizeTextForBestFit = false;
                    full.fontSize = used;
                    full.verticalOverflow = VerticalWrapMode.Overflow;
                    var gen2 = new TextGenerator();
                    gen2.Populate(t.text, full);
                    if (gen.vertexCount < gen2.vertexCount)
                        problems.Add(($"Chữ bị CẮT (khung không đủ chỗ kể cả khi tự co): {i.path}  \"{Short(t.text)}\"", t));
                }
                if (!i.visible) continue;

                // tràn khỏi khung của chính nó (theo chiều ngang)
                var own = WorldRect(t.rectTransform);
                if (i.glyphs.xMin < own.xMin - Tol || i.glyphs.xMax > own.xMax + Tol)
                    problems.Add(($"Chữ TRÀN ngang khỏi khung ({i.glyphs.width:0} > {own.width:0}): {i.path}  \"{Short(t.text)}\"", t));

                // tràn khỏi khung popup (Window)
                var win = FindWindow(t.transform, i.popup);
                if (win != null && !hud)
                {
                    var w = WorldRect(win);
                    if (i.glyphs.xMin < w.xMin - Tol || i.glyphs.xMax > w.xMax + Tol || i.glyphs.yMin < w.yMin - Tol || i.glyphs.yMax > w.yMax + Tol)
                        problems.Add(($"Chữ tràn ra NGOÀI popup: {i.path}  \"{Short(t.text)}\"", t));
                }
            }

            // hai chữ đè nhau trong cùng 1 khung (băng chuyền IAP có nhiều khung chồng mép nhau: tính riêng từng khung)
            foreach (var g in infos.Where(x => x.visible && x.popup != null)
                                   .GroupBy(x => (Transform)FindWindow(x.text.transform, x.popup) ?? x.popup))
            {
                var list = g.ToList();
                for (int a = 0; a < list.Count; a++)
                    for (int b = a + 1; b < list.Count; b++)
                    {
                        var A = list[a]; var B = list[b];
                        if (A.text.transform.IsChildOf(B.text.transform) || B.text.transform.IsChildOf(A.text.transform)) continue;
                        var r = Intersect(A.glyphs, B.glyphs);
                        if (r.width > 2f && r.height > 2f)
                            problems.Add(($"Hai chữ ĐÈ nhau: {A.path} \"{Short(A.text.text)}\"  ×  {B.path} \"{Short(B.text.text)}\"", A.text));
                    }
            }
            return problems;
        }

        static Info Measure(Text t, Transform canvas)
        {
            var info = new Info { text = t };
            // popup = con trực tiếp của Canvas (popup dựng bằng code) hoặc của SafeArea (popup trong scene)
            Transform popup = null, safe = canvas.Find("SafeArea");
            for (var p = t.transform; p != null && p != canvas; p = p.parent)
                if (p.parent == canvas || p.parent == safe) { popup = p; break; }
            info.popup = popup;
            info.path = RelPath(t.transform, canvas);
            // "đang hiện" = mọi object từ popup xuống tới chữ đều bật (popup đang ẩn trong Edit vẫn được dò)
            bool vis = t.enabled;
            for (var p = t.transform; vis && p != null && p != popup; p = p.parent) vis &= p.gameObject.activeSelf;
            info.visible = vis && popup != null && !popup.name.EndsWith("Template");

            var gen = new TextGenerator();
            var st = t.GetGenerationSettings(t.rectTransform.rect.size);
            st.scaleFactor = 1f;
            gen.Populate(t.text, st);
            var verts = gen.verts;
            if (verts.Count == 0) { info.visible = false; return info; }
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            for (int v = 0; v < verts.Count; v++)
            {
                var wp = t.rectTransform.TransformPoint(verts[v].position);
                var cp = canvas.InverseTransformPoint(wp);
                min = Vector2.Min(min, cp); max = Vector2.Max(max, cp);
            }
            info.glyphs = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return info;
        }

        static bool IsPopup(Transform popup) =>
            popup != null && (popup.name.Contains("Popup") || popup.name == "Shop" || popup.name.StartsWith("Iap") || popup.name == "Carousel");

        static RectTransform FindWindow(Transform t, Transform popup)
        {
            for (var p = t; p != null && p != popup; p = p.parent)
                if (p.name == "Window" && p is RectTransform rt) return rt;
            return null;
        }

        static Rect WorldRect(RectTransform rt)
        {
            var canvas = rt.GetComponentInParent<Canvas>(true);
            var root = canvas != null ? canvas.rootCanvas.transform : rt.root;
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            Vector2 a = root.InverseTransformPoint(c[0]), b = root.InverseTransformPoint(c[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        static Rect Intersect(Rect a, Rect b)
        {
            float x0 = Mathf.Max(a.xMin, b.xMin), y0 = Mathf.Max(a.yMin, b.yMin);
            float x1 = Mathf.Min(a.xMax, b.xMax), y1 = Mathf.Min(a.yMax, b.yMax);
            return x1 > x0 && y1 > y0 ? Rect.MinMaxRect(x0, y0, x1, y1) : Rect.zero;
        }

        static string Short(string s)
        {
            s = s.Replace("\n", " ");
            return s.Length > 40 ? s.Substring(0, 40) + "…" : s;
        }
    }
}
