using UnityEditor;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Ảnh của Giúp dân làng trong Assets/Resources/Help (chép từ Art/Nhanvat, Art/Dongvat; ảnh gốc giữ nguyên):
    /// - Portraits/: chân dung hiện to trong popup lời nhờ → không mipmap, không nén, tối đa 2048 (nét nhất).
    /// - People/, Animals/: nhân vật đứng nhỏ trên map → có mipmap (thu nhỏ vẫn mịn, không răng cưa), nén chất lượng cao;
    ///   người tối đa 2048, con vật tối đa 1024 (ảnh gốc 3–7 MB).
    /// </summary>
    public class LangCoHelpArtImport : AssetPostprocessor
    {
        const string Root = "Assets/Resources/Help/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root) || !assetPath.EndsWith(".png")) return;
            var ti = (TextureImporter)assetImporter;
            bool portrait = assetPath.Contains("/Portraits/");
            bool animal = assetPath.Contains("/Animals/") || assetPath.Contains("/Hide/") || assetPath.Contains("/Items/");
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = !portrait;
            ti.filterMode = portrait ? UnityEngine.FilterMode.Bilinear : UnityEngine.FilterMode.Trilinear;
            ti.npotScale = TextureImporterNPOTScale.None;
            int max = animal ? 1024 : 2048;
            ti.maxTextureSize = max;
            var d = ti.GetDefaultPlatformTextureSettings();
            d.maxTextureSize = max;
            d.textureCompression = portrait ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            ti.SetPlatformTextureSettings(d);
            foreach (var p in new[] { "Android", "iPhone", "Standalone", "WebGL" })
            {
                var s = ti.GetPlatformTextureSettings(p);
                if (!s.overridden) continue;
                s.overridden = false;
                ti.SetPlatformTextureSettings(s);
            }
        }
    }
}
