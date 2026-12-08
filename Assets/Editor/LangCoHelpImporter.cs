using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Xml;
using LangCo.Help;
using UnityEditor;
using UnityEngine;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Đọc tab "Gameplay giúp dân" trong "Kinh tế trong Game.xlsx" (thư mục gốc dự án) → Assets/Resources/Help/HelpCatalog.asset.
    /// Chỉ ghi đè danh sách lời nhờ; luật chung (số bong bóng, phút sinh...) giữ nguyên giá trị trong asset.
    /// Tự chạy 1 lần khi chưa có asset; menu "Làng Cổ/Giúp dân: nhập 50 lời nhờ từ Excel" để nhập lại sau khi sửa Excel.
    /// </summary>
    [InitializeOnLoad]
    public static class LangCoHelpImporter
    {
        const string ExcelName = "Kinh tế trong Game.xlsx";
        const string SheetName = "Gameplay giúp dân";
        const string AssetPath = "Assets/Resources/Help/HelpCatalog.asset";
        const string VersionKey = "LangCo.HelpImporter.Version";
        const int Version = 4; // tăng khi cách đọc đổi (2: HELP_44 gà trống, 4: level 3–10 tăng dần) → tự nhập lại 1 lần

        static LangCoHelpImporter()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                // chưa có asset, hoặc file Excel vừa được sửa (mới hơn asset) → nhập lại
                string xlsx = Path.Combine(Directory.GetParent(Application.dataPath).FullName, ExcelName);
                string asset = Path.Combine(Directory.GetParent(Application.dataPath).FullName, AssetPath);
                if (AssetDatabase.LoadAssetAtPath<HelpCatalog>(AssetPath) == null ||
                    (File.Exists(xlsx) && File.Exists(asset) && File.GetLastWriteTimeUtc(xlsx) > File.GetLastWriteTimeUtc(asset)) ||
                    EditorPrefs.GetInt(VersionKey, 0) < Version)
                {
                    Import(false);
                    EditorPrefs.SetInt(VersionKey, Version);
                }
            };
        }

        [MenuItem("Làng Cổ/Giúp dân: nhập 50 lời nhờ từ Excel")]
        static void ImportMenu() => Import(true);

        [MenuItem("Làng Cổ/Giúp dân: sinh bong bóng ngay (Play)")]
        static void SpawnNow()
        {
            if (!Application.isPlaying || HelpManager.Instance == null) { Debug.Log("[Giúp dân] Bấm Play trước"); return; }
            HelpManager.Instance.DebugSpawnNow();
        }

        static void Import(bool verbose)
        {
            string path = Path.Combine(Directory.GetParent(Application.dataPath).FullName, ExcelName);
            if (!File.Exists(path)) { Debug.LogWarning("[Giúp dân] Không thấy file " + path); return; }
            List<HelpQuest> list;
            try { list = Read(path); }
            catch (Exception e) { Debug.LogError("[Giúp dân] Đọc Excel lỗi (đóng file trong Excel rồi thử lại?): " + e.Message); return; }
            if (list.Count == 0) { Debug.LogWarning("[Giúp dân] Tab \"" + SheetName + "\" không có dòng HELP_ nào"); return; }

            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
            var cat = AssetDatabase.LoadAssetAtPath<HelpCatalog>(AssetPath);
            if (cat == null) { cat = ScriptableObject.CreateInstance<HelpCatalog>(); AssetDatabase.CreateAsset(cat, AssetPath); }
            Undo.RecordObject(cat, "Nhập lời nhờ");
            AssignLevels(list);
            cat.quests = list;
            EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();
            try { File.SetLastWriteTimeUtc(Path.Combine(Directory.GetParent(Application.dataPath).FullName, AssetPath), DateTime.UtcNow); } catch (Exception) { }
            Debug.Log($"[Giúp dân] Đã nhập {list.Count} lời nhờ từ \"{ExcelName}\" → {AssetPath}");
            if (verbose) EditorGUIUtility.PingObject(cat);
        }

        // ------------------------------------------------------------------ đọc xlsx (zip + xml)

        static List<HelpQuest> Read(string path)
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var zip = new ZipArchive(fs, ZipArchiveMode.Read);

            var shared = new List<string>();
            var ss = Xml(zip, "xl/sharedStrings.xml");
            if (ss != null) foreach (XmlNode si in ss.DocumentElement.ChildNodes) if (si.LocalName == "si") shared.Add(SiText(si));

            // tên tab → file sheet
            var wb = Xml(zip, "xl/workbook.xml");
            var rels = Xml(zip, "xl/_rels/workbook.xml.rels");
            string rid = null;
            foreach (XmlNode n in wb.GetElementsByTagName("sheet"))
                if (n.Attributes["name"]?.Value == SheetName)
                    rid = n.Attributes["r:id"]?.Value ?? n.Attributes.GetNamedItem("id", "http://schemas.openxmlformats.org/officeDocument/2006/relationships")?.Value;
            if (rid == null) throw new Exception("không có tab \"" + SheetName + "\"");
            string target = null;
            foreach (XmlNode n in rels.DocumentElement.ChildNodes) if (n.Attributes?["Id"]?.Value == rid) target = n.Attributes["Target"].Value;
            target = target.TrimStart('/');
            if (!target.StartsWith("xl/")) target = "xl/" + target;

            var sheet = Xml(zip, target);
            var result = new List<HelpQuest>();
            foreach (XmlNode row in sheet.GetElementsByTagName("row"))
            {
                var cells = new Dictionary<string, string>();
                foreach (XmlNode c in row.ChildNodes)
                {
                    if (c.LocalName != "c") continue;
                    string r = c.Attributes["r"]?.Value ?? "";
                    string col = r.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
                    string t = c.Attributes["t"]?.Value;
                    string v = null;
                    foreach (XmlNode ch in c.ChildNodes)
                    {
                        if (ch.LocalName == "v") v = ch.InnerText;
                        else if (ch.LocalName == "is") v = SiText(ch);
                    }
                    if (v == null) continue;
                    if (t == "s" && int.TryParse(v, out int idx) && idx < shared.Count) v = shared[idx];
                    cells[col] = v.Trim();
                }
                if (!cells.TryGetValue("A", out var id) || !id.StartsWith("HELP_")) continue;
                result.Add(ToQuest(id, cells));
            }
            return result;
        }

        /// <summary>
        /// Người dùng 07/12: cả 50 lời nhờ nằm trong Lv 3–10, level đầu chơi nhanh nên ít lời nhờ, về sau nhiều dần.
        /// Chia theo thứ tự HELP_01 → 50: Lv 3: 4, Lv 4: 4, Lv 5: 5, Lv 6: 6, Lv 7: 6, Lv 8: 7, Lv 9: 8, Lv 10: 10 (cột Lv trong Excel bỏ qua).
        /// </summary>
        static readonly int[] PerLevel = { 4, 4, 5, 6, 6, 7, 8, 10 };

        static void AssignLevels(List<HelpQuest> list)
        {
            int lv = 3, left = PerLevel[0], k = 0;
            foreach (var q in list)
            {
                while (left == 0 && k < PerLevel.Length - 1) { k++; lv++; left = PerLevel[k]; }
                q.level = lv;
                if (left > 0) left--;
            }
        }

        static HelpQuest ToQuest(string id, Dictionary<string, string> c)
        {
            string Get(string k) => c.TryGetValue(k, out var v) ? v : "";
            var q = new HelpQuest { id = id };
            q.level = Mathf.RoundToInt(Num(Get("B"), 3f));
            string name = Get("C");
            q.rare = name.Contains("Hiếm");
            int open = name.LastIndexOf('('), close = name.LastIndexOf(')');
            q.character = open >= 0 && close > open ? name.Substring(open + 1, close - open - 1).Trim() : "";
            string title = open >= 0 ? name.Substring(0, open) : name;
            title = title.Replace("– Hiếm", "").Replace("- Hiếm", "").Trim().TrimEnd('–', '-').Trim();
            q.title = title;
            q.request = Get("D");
            q.guide = Get("E");
            foreach (var part in Get("F").Split('+'))
            {
                string code = part.Trim().ToUpperInvariant().Replace("Đ", "D");
                if (Enum.TryParse(code, out HelpAction a)) q.actions.Add(a);
                else if (code.Length > 0) Debug.LogWarning($"[Giúp dân] {id}: không hiểu thao tác \"{part}\"");
            }
            string d = Get("G");
            q.difficulty = d.StartsWith("Khó") ? HelpDifficulty.Kho : d.StartsWith("Vừa") ? HelpDifficulty.Vua : HelpDifficulty.De;
            float h = Num(Get("H"), 0.05f);
            q.happiness = Mathf.RoundToInt(h <= 1f ? h * 100f : h);
            q.xpAtUnlock = Mathf.RoundToInt(Num(Get("I"), 0f));
            // người dùng 07/12: bỏ nhiệm vụ nhặt trứng, thay bằng lạc gà trống (Excel còn chữ "trứng" thì dùng bản này)
            if (id == "HELP_44" && (q.title + q.request + q.guide).ToLowerInvariant().Contains("trứng"))
            {
                q.title = "Gà trống sổng chuồng";
                q.character = "bà nuôi gà";
                q.request = "Sáng nay quên cài chuồng, 5 con gà trống nhà tôi chạy đi trốn khắp làng rồi! Cháu tìm giúp tôi với.";
                q.guide = "Tìm và chạm 5 con gà trống nấp quanh làng trong 45 giây.";
            }
            return q;
        }

        static float Num(string s, float fallback) =>
            float.TryParse(s.Replace(",", "."), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f) ? f : fallback;

        static string SiText(XmlNode si)
        {
            // <si><t>..</t></si> hoặc nhiều đoạn <r><t>..</t></r>; bỏ phần phiên âm <rPh>
            var sb = new System.Text.StringBuilder();
            foreach (XmlNode n in si.ChildNodes)
            {
                if (n.LocalName == "t") sb.Append(n.InnerText);
                else if (n.LocalName == "r") foreach (XmlNode t in n.ChildNodes) if (t.LocalName == "t") sb.Append(t.InnerText);
            }
            return sb.ToString();
        }

        static XmlDocument Xml(ZipArchive zip, string name)
        {
            var e = zip.GetEntry(name);
            if (e == null) return null;
            using var s = e.Open();
            var doc = new XmlDocument();
            doc.Load(s);
            return doc;
        }
    }
}
