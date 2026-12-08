using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Đọc file Excel "Kinh tế trong Game*.xlsx" (không cần cài thêm gì): mỗi tab -> danh sách dòng,
    /// mỗi dòng là {tên cột ở dòng 1 -> giá trị}. Ô công thức lấy giá trị đã tính sẵn mà Excel lưu trong file.
    /// </summary>
    public static class EconomyXlsx
    {
        public const string Folder = "Assets/Art/Buildings";

        /// <summary>File "Kinh tế trong Game*.xlsx" mới sửa gần nhất trong Assets/Art/Buildings (null nếu không có).</summary>
        public static string Find()
        {
            if (!Directory.Exists(Folder)) return null;
            return Directory.GetFiles(Folder, "*.xlsx")
                .Where(f => Path.GetFileName(f).StartsWith("Kinh t", StringComparison.OrdinalIgnoreCase) && !Path.GetFileName(f).StartsWith("~$"))
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();
        }

        /// <summary>Đọc thô: mỗi tab -> các dòng, mỗi dòng {số cột (0 = A) -> giá trị}. Dùng cho tab có tiêu đề không nằm ở dòng 1.</summary>
        public static Dictionary<string, List<Dictionary<int, string>>> ReadRaw(string path)
        {
            var raw = new Dictionary<string, List<Dictionary<int, string>>>();
            Read(path, raw);
            return raw;
        }

        public static Dictionary<string, List<Dictionary<string, string>>> Read(string path) => Read(path, null);

        static Dictionary<string, List<Dictionary<string, string>>> Read(string path, Dictionary<string, List<Dictionary<int, string>>> rawOut)
        {
            var result = new Dictionary<string, List<Dictionary<string, string>>>();
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
            {
                var ns = new XmlNamespaceManager(new NameTable());
                ns.AddNamespace("m", "http://schemas.openxmlformats.org/spreadsheetml/2006/main");
                ns.AddNamespace("p", "http://schemas.openxmlformats.org/package/2006/relationships");

                var shared = new List<string>();
                var ssDoc = Load(zip, "xl/sharedStrings.xml");
                if (ssDoc != null)
                    foreach (XmlNode si in ssDoc.SelectNodes("//m:si", ns))
                    {
                        var sb = new StringBuilder();
                        foreach (XmlNode t in si.SelectNodes(".//m:t", ns)) sb.Append(t.InnerText);
                        shared.Add(sb.ToString());
                    }

                var rels = new Dictionary<string, string>();
                foreach (XmlNode r in Load(zip, "xl/_rels/workbook.xml.rels").SelectNodes("//p:Relationship", ns))
                    rels[r.Attributes["Id"].Value] = r.Attributes["Target"].Value;

                var wb = Load(zip, "xl/workbook.xml");
                foreach (XmlNode sh in wb.SelectNodes("//m:sheet", ns))
                {
                    string name = sh.Attributes["name"].Value;
                    var idAttr = sh.Attributes["r:id"] ?? sh.Attributes.GetNamedItem("id", "http://schemas.openxmlformats.org/officeDocument/2006/relationships");
                    if (idAttr == null || !rels.TryGetValue(idAttr.Value, out var target)) continue;
                    target = target.TrimStart('/');
                    if (!target.StartsWith("xl/")) target = "xl/" + target;
                    var doc = Load(zip, target);
                    if (doc == null) continue;

                    var rows = new List<Dictionary<int, string>>();
                    foreach (XmlNode row in doc.SelectNodes("//m:sheetData/m:row", ns))
                    {
                        var cells = new Dictionary<int, string>();
                        foreach (XmlNode c in row.SelectNodes("m:c", ns))
                        {
                            var v = c.SelectSingleNode("m:v", ns);
                            var t = c.Attributes["t"]?.Value;
                            string val = null;
                            if (t == "s" && v != null) val = shared[int.Parse(v.InnerText, CultureInfo.InvariantCulture)];
                            else if (t == "inlineStr") val = c.InnerText;
                            else if (v != null) val = v.InnerText;
                            if (val != null) cells[Column(c.Attributes["r"].Value)] = val.Trim();
                        }
                        rows.Add(cells);
                    }
                    if (rows.Count == 0) continue;
                    if (rawOut != null) rawOut[name] = rows;

                    var header = rows[0];
                    var list = new List<Dictionary<string, string>>();
                    for (int i = 1; i < rows.Count; i++)
                    {
                        var d = new Dictionary<string, string>();
                        foreach (var kv in rows[i])
                            if (header.TryGetValue(kv.Key, out var h)) d[h] = kv.Value;
                        if (d.Count > 0) list.Add(d);
                    }
                    result[name] = list;
                }
            }
            return result;
        }

        static XmlDocument Load(ZipArchive zip, string entry)
        {
            var e = zip.GetEntry(entry);
            if (e == null) return null;
            var doc = new XmlDocument();
            using (var s = e.Open()) doc.Load(s);
            return doc;
        }

        static int Column(string cellRef)
        {
            int n = 0;
            foreach (char ch in cellRef)
            {
                if (!char.IsLetter(ch)) break;
                n = n * 26 + (char.ToUpperInvariant(ch) - 'A' + 1);
            }
            return n - 1;
        }

        public static double Num(Dictionary<string, string> row, string column)
        {
            if (row == null || !row.TryGetValue(column, out var s)) return 0;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : 0;
        }

        /// <summary>So tên công trình không phân biệt hoa thường / khoảng trắng / cách gõ dấu.</summary>
        public static string Key(string s) =>
            string.IsNullOrEmpty(s) ? "" : string.Join(" ", s.Normalize(NormalizationForm.FormC).ToLowerInvariant()
                .Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
    }
}
