using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Menu "Làng Cổ/Build bản Web (itch.io)": chỉnh thiết lập WebGL hợp với itch.io, build vào thư mục
    /// "LangCo_Web" cạnh thư mục project rồi nén thành "LangCo_Web.zip" (index.html nằm ngay gốc zip),
    /// mở sẵn thư mục để kéo file zip lên itch.io.
    /// Không đổi Company / Product Name (đổi sẽ làm đổi chỗ lưu game trong Editor → mất bản lưu đang chơi thử).
    /// </summary>
    static class LangCoWebBuild
    {
        const string FolderName = "LangCo_Web";

        [MenuItem("Làng Cổ/Build bản Web (itch.io)", priority = 40)]
        static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Build bản Web", "Hãy dừng Play trước rồi bấm lại.", "OK");
                return;
            }
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            {
                EditorUtility.DisplayDialog("Thiếu module Web",
                    "Unity chưa cài module build cho Web.\n\n" +
                    "Mở Unity Hub → Installs → bản 6000.0.57f1 → ⚙ → Add modules → tick \"Web Build Support\" → Install.\n" +
                    "Cài xong mở lại project rồi bấm menu này lần nữa.", "OK");
                return;
            }

            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) { EditorUtility.DisplayDialog("Build bản Web", "Chưa có scene nào trong Build Settings.", "OK"); return; }

            string projectDir = Path.GetDirectoryName(Application.dataPath);
            string parent = Path.GetDirectoryName(projectDir);
            string outDir = Path.Combine(parent, FolderName);
            string zipPath = Path.Combine(parent, FolderName + ".zip");

            bool switching = EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL;
            if (!EditorUtility.DisplayDialog("Build bản Web (itch.io)",
                    "Sẽ build game cho trình duyệt và nén sẵn file để up lên itch.io:\n\n" +
                    $"• Thư mục build: {outDir}\n• File zip: {zipPath}\n\n" +
                    (switching ? "Lần đầu Unity phải chuyển sang nền tảng Web và nhập lại toàn bộ ảnh (có thể mất 10–30 phút).\n\n" : "") +
                    "Tiếp tục?", "Build", "Huỷ"))
                return;

            // ---- Thiết lập hợp với itch.io ----
            PlayerSettings.bundleVersion = string.IsNullOrEmpty(PlayerSettings.bundleVersion) || PlayerSettings.bundleVersion == "1.0" ? "1.0.0" : PlayerSettings.bundleVersion;
            PlayerSettings.defaultWebScreenWidth = 1280;   // màn ngang 16:9 như thiết kế
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.runInBackground = false;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli; // 08/12: Brotli nhỏ hơn Gzip ~15–20% (itch.io: zip < 200.000 KB)
            PlayerSettings.WebGL.decompressionFallback = true; // itch.io không gửi header nén → cần bật, nếu không game đứng ở màn tải
            PlayerSettings.WebGL.dataCaching = true;            // lần sau vào game nhanh hơn
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            AssetDatabase.SaveAssets();
            // 08/12: bỏ ép "không nén ảnh" của Build Settings (nếu có) — ảnh phải theo thiết lập từng ảnh
            if ((int)EditorUserBuildSettings.overrideTextureCompression != 0) // 0 = NoOverride
            {
                Debug.Log("[Build Web] Bỏ ép nén ảnh: " + EditorUserBuildSettings.overrideTextureCompression);
                EditorUserBuildSettings.overrideTextureCompression = default; // NoOverride
            }
            if (EditorUserBuildSettings.overrideMaxTextureSize != 0) EditorUserBuildSettings.overrideMaxTextureSize = 0;
            int shrunk = LimitTexturesForWeb();
            if (shrunk > 0) Debug.Log($"[Build Web] Giới hạn cỡ {shrunk} ảnh cho bản Web.");

            if (switching && !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            {
                EditorUtility.DisplayDialog("Build bản Web", "Không chuyển được sang nền tảng Web. Xem Console.", "OK");
                return;
            }

            // ---- Build ----
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            });
            var sum = report.summary;
            if (sum.result != BuildResult.Succeeded)
            {
                EditorUtility.DisplayDialog("Build bản Web thất bại",
                    $"Kết quả: {sum.result}, {sum.totalErrors} lỗi.\nMở Console (Ctrl+Shift+C) để xem lỗi đỏ, chụp gửi lại nhé.", "OK");
                return;
            }

            // ---- Nén zip: index.html nằm ngay gốc (itch.io yêu cầu) ----
            if (File.Exists(zipPath)) File.Delete(zipPath);
            ZipFile.CreateFromDirectory(outDir, zipPath, System.IO.Compression.CompressionLevel.Optimal, includeBaseDirectory: false);
            long bytes = new FileInfo(zipPath).Length;
            double mb = bytes / (1024.0 * 1024.0);
            long kb = (bytes + 1023) / 1024; // Windows hiện cỡ file theo KB này
            Debug.Log($"[Build Web] Xong: {zipPath} ({mb:F1} MB), build {sum.totalTime.TotalMinutes:F1} phút.");

            EditorUtility.RevealInFinder(zipPath);
            EditorUtility.DisplayDialog("Build bản Web xong 🎉",
                $"File để up: {Path.GetFileName(zipPath)} ({kb:N0} KB ≈ {mb:F1} MB)\n(đã mở thư mục chứa file)\n" +
                (kb >= 200000 ? "⚠ Vẫn từ 200.000 KB trở lên — báo lại để giảm tiếp.\n" : "") + "\n" +
                "Trên itch.io:\n" +
                "1. Kind of project: HTML\n" +
                "2. Upload file zip → tick \"This file will be played in the browser\"\n" +
                "3. Embed: 1280 × 720, bật Fullscreen button, Mobile friendly + Landscape\n" +
                "4. Để Draft, mở link xem thử rồi mới chuyển Public", "OK");
        }

        /// <summary>
        /// Giảm dung lượng bản Web (08/12, itch.io: mỗi file tối đa 200 MB): chỉ thêm thiết lập riêng cho WebGL,
        /// không đụng ảnh gốc / bản Android / Editor.
        /// • Icon công trình trong shop (Sprites/.../Items): ảnh gốc ~1500px nhưng chỉ hiện ~310px (thẻ shop / popup mua) → tối đa 512.
        /// • Ảnh khác tối đa 2048 (chỉ ảnh nền menu / màn tải 4K bị thu, game chạy khung 1280×720).
        /// </summary>
        static int LimitTexturesForWeb()
        {
            int changed = 0;
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" });
            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (!path.StartsWith("Assets/")) continue;
                    if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                    var def = ti.GetDefaultPlatformTextureSettings();
                    bool icon = path.Contains("/Sprites/") && path.Contains("/Items/");
                    int max = Mathf.Min(def.maxTextureSize, icon ? 512 : 2048);
                    var s = ti.GetPlatformTextureSettings("WebGL");
                    if (max == def.maxTextureSize && !s.overridden) continue; // không cần thu
                    if (s.overridden && s.maxTextureSize == max && s.format == def.format && s.textureCompression == def.textureCompression) continue;
                    s.overridden = true;
                    s.maxTextureSize = max;
                    s.format = def.format;                       // giữ nguyên kiểu ảnh như hiện tại, chỉ thu cỡ
                    s.textureCompression = def.textureCompression;
                    s.compressionQuality = def.compressionQuality;
                    ti.SetPlatformTextureSettings(s);
                    ti.SaveAndReimport();
                    changed++;
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            return changed;
        }
    }
}
