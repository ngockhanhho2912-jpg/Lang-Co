using UnityEditor;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Ảnh người hướng dẫn (Assets/Art/Nhanvat/nhanvathuongdan*.png) hiện rất to trên màn hình
    /// (cao ~1350/1080 màn hình), nên phải import nét nhất: không nén, không mipmap, tối đa 4096.
    /// Áp dụng cả khi thay file mới (bản 3x) và tự sửa file đang có lúc mở Editor.
    /// </summary>
    [InitializeOnLoad]
    public class LangCoGuideArtImport : AssetPostprocessor
    {
        const string Folder = "Assets/Art/Nhanvat/";
        const string Prefix = "nhanvathuongdan";

        static bool IsGuide(string path) =>
            path.StartsWith(Folder) && System.IO.Path.GetFileName(path).StartsWith(Prefix) && path.EndsWith(".png");

        static LangCoGuideArtImport()
        {
            EditorApplication.delayCall += () =>
            {
                foreach (var guid in AssetDatabase.FindAssets(Prefix + " t:Texture2D", new[] { Folder.TrimEnd('/') }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!IsGuide(path)) continue;
                    var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (ti != null && !IsGood(ti)) { Apply(ti); ti.SaveAndReimport(); }
                }
            };
        }

        void OnPreprocessTexture()
        {
            if (!IsGuide(assetPath)) return;
            Apply((TextureImporter)assetImporter);
        }

        static bool IsGood(TextureImporter ti)
        {
            var d = ti.GetDefaultPlatformTextureSettings();
            return ti.textureType == TextureImporterType.Sprite && !ti.mipmapEnabled
                && ti.maxTextureSize >= 4096 && d.maxTextureSize >= 4096
                && d.textureCompression == TextureImporterCompression.Uncompressed
                && !ti.GetPlatformTextureSettings("Android").overridden
                && !ti.GetPlatformTextureSettings("Standalone").overridden
                && !ti.GetPlatformTextureSettings("WebGL").overridden
                && !ti.GetPlatformTextureSettings("iPhone").overridden;
        }

        static void Apply(TextureImporter ti)
        {
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.filterMode = UnityEngine.FilterMode.Bilinear;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = 4096;
            ti.textureCompression = TextureImporterCompression.Uncompressed;

            var d = ti.GetDefaultPlatformTextureSettings();
            d.maxTextureSize = 4096;
            d.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SetPlatformTextureSettings(d);

            // bỏ ghi đè riêng từng nền tảng (Standalone/WebGL đang để nén) để dùng thiết lập mặc định ở trên
            foreach (var p in new[] { "Android", "Standalone", "WebGL", "iPhone" })
            {
                var s = ti.GetPlatformTextureSettings(p);
                if (!s.overridden) continue;
                s.overridden = false;
                ti.SetPlatformTextureSettings(s);
            }
        }
    }
}
