using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Menu "Làng Cổ/Build bản APK (Android)" (08/12): build file APK cài thẳng lên điện thoại để chơi thử.
    /// Ra file "LangCo_Android/LangCo.apk" cạnh thư mục project. Ký bằng khoá debug của Unity (cài thử được,
    /// chưa lên CH Play được — lên store cần keystore riêng + bản .aab).
    /// Màn ngang (xoay được 2 chiều ngang), IL2CPP + ARM64 (máy Android đời mới đều chạy được).
    /// Không đổi Company / Product Name (đổi sẽ làm đổi chỗ lưu game trong Editor → mất bản lưu đang chơi thử).
    /// </summary>
    static class LangCoAndroidBuild
    {
        const string FolderName = "LangCo_Android";
        const string DefaultId = "com.langco.langco";

        [MenuItem("Làng Cổ/Build bản APK (Android)", priority = 41)]
        static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Build APK", "Hãy dừng Play trước rồi bấm lại.", "OK");
                return;
            }
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                EditorUtility.DisplayDialog("Thiếu module Android",
                    "Unity chưa cài module build cho Android.\n\n" +
                    "Mở Unity Hub → Installs → bản 6000.0.57f1 → ⚙ → Add modules → tick \"Android Build Support\" " +
                    "(tick luôn 2 mục con: OpenJDK và Android SDK & NDK Tools) → Install.\n" +
                    "Cài xong tắt Unity, mở lại project rồi bấm menu này lần nữa.", "OK");
                return;
            }

            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) { EditorUtility.DisplayDialog("Build APK", "Chưa có scene nào trong Build Settings.", "OK"); return; }

            string projectDir = Path.GetDirectoryName(Application.dataPath);
            string outDir = Path.Combine(Path.GetDirectoryName(projectDir), FolderName);
            string apkPath = Path.Combine(outDir, "LangCo.apk");

            bool switching = EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android;
            if (!EditorUtility.DisplayDialog("Build bản APK (Android)",
                    "Sẽ build file APK để cài lên điện thoại:\n\n" +
                    $"• File: {apkPath}\n\n" +
                    (switching ? "Lần đầu Unity phải chuyển sang nền tảng Android và nhập lại toàn bộ ảnh (có thể mất 10–30 phút).\n\n" : "") +
                    "Tiếp tục?", "Build", "Huỷ"))
                return;

            // ---- Thiết lập Android ----
            string id = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android);
            if (string.IsNullOrEmpty(id) || id.StartsWith("com.DefaultCompany") || id.StartsWith("com.Company"))
                PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, DefaultId);
            if (string.IsNullOrEmpty(PlayerSettings.bundleVersion)) PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.Android.bundleVersionCode = Mathf.Max(1, PlayerSettings.Android.bundleVersionCode);

            // màn ngang, xoay được cả 2 chiều ngang
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            if ((int)PlayerSettings.Android.minSdkVersion < 23) PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel23;
            EditorUserBuildSettings.buildAppBundle = false; // ra .apk (không phải .aab)
            AssetDatabase.SaveAssets();
            // 08/12: bản APK trước vẫn 237 MB dù đã đặt ASTC → bỏ ép "không nén ảnh" của Build Settings (nếu có)
            if ((int)EditorUserBuildSettings.overrideTextureCompression != 0) // 0 = NoOverride
            {
                Debug.Log("[Build APK] Bỏ ép nén ảnh: " + EditorUserBuildSettings.overrideTextureCompression);
                EditorUserBuildSettings.overrideTextureCompression = default; // NoOverride
            }
            if (EditorUserBuildSettings.overrideMaxTextureSize != 0) EditorUserBuildSettings.overrideMaxTextureSize = 0;
            int changed = CompressTexturesForAndroid();
            if (changed > 0) Debug.Log($"[Build APK] Đặt nén ASTC cho {changed} ảnh trên Android.");

            if (switching && !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
            {
                EditorUtility.DisplayDialog("Build APK", "Không chuyển được sang nền tảng Android. Xem Console.", "OK");
                return;
            }

            // ---- Build ----
            Directory.CreateDirectory(outDir);
            if (File.Exists(apkPath)) File.Delete(apkPath);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            });
            var sum = report.summary;
            if (sum.result != BuildResult.Succeeded)
            {
                EditorUtility.DisplayDialog("Build APK thất bại",
                    $"Kết quả: {sum.result}, {sum.totalErrors} lỗi.\nMở Console (Ctrl+Shift+C) để xem lỗi đỏ, chụp gửi lại nhé.", "OK");
                return;
            }

            double mb = new FileInfo(apkPath).Length / (1024.0 * 1024.0);
            Debug.Log($"[Build APK] Xong: {apkPath} ({mb:F1} MB), build {sum.totalTime.TotalMinutes:F1} phút.");
            EditorUtility.RevealInFinder(apkPath);
            EditorUtility.DisplayDialog("Build APK xong 🎉",
                $"File: {Path.GetFileName(apkPath)} ({mb:F1} MB)\n(đã mở thư mục chứa file)\n\n" +
                "Cài lên điện thoại:\n" +
                "1. Chép file LangCo.apk sang điện thoại (cáp USB, Zalo, Google Drive...)\n" +
                "2. Mở file trên điện thoại → cho phép \"Cài ứng dụng không rõ nguồn\" nếu máy hỏi\n" +
                "3. Cài xong mở game Làng Cổ", "OK");
        }

        /// <summary>
        /// Giảm dung lượng APK (08/12): ảnh chiếm ~99% bản build, phần lớn đang không nén (RGBA32, 4 byte/điểm ảnh).
        /// Chỉ thêm thiết lập riêng cho Android: nén ASTC 5x5 (~5 bit/điểm ảnh, nhỏ ~6 lần, ảnh giữ nguyên kích thước,
        /// mọi máy Android 64-bit đều đọc được). Không đụng file ảnh gốc, không đổi thiết lập PC / Web.
        /// Bỏ qua ảnh "Read/Write" (script đọc điểm ảnh) cho an toàn.
        /// </summary>
        static int CompressTexturesForAndroid()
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
                    if (ti.isReadable) continue;
                    if (ti.textureType != TextureImporterType.Sprite && ti.textureType != TextureImporterType.Default) continue;
                    var def = ti.GetDefaultPlatformTextureSettings();
                    var s = ti.GetPlatformTextureSettings("Android");
                    if (s.overridden && s.format == TextureImporterFormat.ASTC_5x5 && s.maxTextureSize == def.maxTextureSize) continue;
                    s.overridden = true;
                    s.format = TextureImporterFormat.ASTC_5x5;
                    s.maxTextureSize = def.maxTextureSize; // giữ nguyên cỡ ảnh như hiện tại
                    s.compressionQuality = 50;
                    ti.SetPlatformTextureSettings(s);
                    ti.SaveAndReimport();
                    changed++;
                    if (i % 20 == 0) EditorUtility.DisplayProgressBar("Build APK", $"Đặt nén ảnh cho Android ({i}/{guids.Length})", (float)i / guids.Length);
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                EditorUtility.ClearProgressBar();
            }
            return changed;
        }
    }
}
