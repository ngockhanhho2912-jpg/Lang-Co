using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Ảnh trong Assets/Resources/IAP (cắt từ "SHOP NÉN VÀNG – POPUP MUA HÀNG UNITY.png"): tự đặt kiểu Sprite,
    /// không nén, có mipmap (giống các sprite UI khác) và viền 9-slice cho khung / nút / thẻ.
    /// </summary>
    class IapSpriteImport : AssetPostprocessor
    {
        static readonly string[] Folders = { "Assets/Resources/IAP/", "Assets/Resources/Level/", "Assets/Resources/Settings/", "Assets/Resources/Menu/", "Assets/Resources/Animals/" };

        // viền 9-slice theo pixel của ảnh cắt: (trái, dưới, phải, trên)
        static readonly Dictionary<string, Vector4> Borders = new Dictionary<string, Vector4>
        {
            { "frame", new Vector4(110, 150, 110, 110) },
            { "btn_red", new Vector4(100, 0, 100, 0) }, { "btn_red_pressed", new Vector4(100, 0, 100, 0) },
            { "btn_green", new Vector4(100, 0, 100, 0) }, { "btn_green_pressed", new Vector4(100, 0, 100, 0) },
            { "btn_cream", new Vector4(100, 0, 100, 0) }, { "btn_cream_pressed", new Vector4(100, 0, 100, 0) },
            { "btn_locked", new Vector4(100, 0, 100, 0) },
            { "badge_ribbon", new Vector4(50, 0, 50, 0) }, { "badge_green", new Vector4(45, 0, 45, 0) },
            { "timer_pill", new Vector4(60, 0, 60, 0) },
            { "bar_rail", new Vector4(52, 0, 52, 0) }, { "bar_fill", new Vector4(46, 0, 46, 0) },
            { "card_item", new Vector4(60, 60, 60, 60) }, { "box_balance", new Vector4(40, 40, 40, 40) },
            { "card_pack_hl", new Vector4(80, 80, 80, 80) },
            // Resources/Level (POPUP TIẾN TRÌNH LEVEL / POPUP LÊN CẤP UNITY)
            { "lv_frame", new Vector4(40, 60, 40, 250) },
            { "lv_bar_fill", new Vector4(54, 0, 54, 0) }, { "lv_bar_rail", new Vector4(66, 0, 66, 0) },
            { "up_band", new Vector4(40, 0, 40, 0) }, { "up_strip", new Vector4(40, 40, 40, 40) },
            { "up_btn_green", new Vector4(120, 0, 120, 0) }, { "lv_tab", new Vector4(100, 0, 100, 0) },
        };

        void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (System.Array.FindIndex(Folders, f => path.StartsWith(f)) < 0) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = true;
            ti.filterMode = FilterMode.Trilinear;
            ti.mipMapBias = -0.5f;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.maxTextureSize = 2048;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect; // 9-slice cần FullRect
            settings.spriteBorder = Borders.TryGetValue(name, out var b) ? b : Vector4.zero;
            ti.SetTextureSettings(settings);
        }
    }
}
