using LangCo.Gameplay;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Dựng thanh "Làm đường" (mở bằng nút Ô đất) vào scene Game.
    /// Ảnh cắt từ Assets/UI/Shop/Shopchounity/SHOP ĐƯỜNG UNITY.png -> Assets/UI/Shop/Sprites/Duong.
    /// Bố cục đo từ "Shop đường (xem trước).png" (2048x1154, quy về khung cao 1080).
    /// </summary>
    public static partial class LangCoSceneBuilder
    {
        static readonly string[] RoadNames = { "Đường rơm", "Đường gạch", "Suối", "Đường đất" };
        static readonly string[] RoadButtons = { "Duong/btn_rom", "Duong/btn_gach", "Duong/btn_suoi", "Duong/btn_dat" };
        static readonly Vector4 RoadPillBorder = new Vector4(56, 0, 56, 0);
        static readonly Vector4 RoadTrayBorder = new Vector4(90, 90, 90, 90);

        class RoadSprites
        {
            public Sprite[] buttons;
            public Sprite tray, pillWhite, pillYellow, cancel, ok, erase;
        }

        /// <summary>Gọi trong lúc import (PrepareShopAssets) và lúc dựng (chỉ đọc).</summary>
        static RoadSprites LoadRoadSprites()
        {
            var r = new RoadSprites { buttons = new Sprite[RoadButtons.Length] };
            for (int i = 0; i < RoadButtons.Length; i++) r.buttons[i] = ShopSprite(RoadButtons[i]);
            r.tray = ShopSprite("Duong/tray", RoadTrayBorder);
            r.pillWhite = ShopSprite("Duong/pill_white", RoadPillBorder);
            r.pillYellow = ShopSprite("Duong/pill_yellow", RoadPillBorder);
            r.cancel = ShopSprite("Duong/btn_cancel");
            r.ok = ShopSprite("Duong/btn_ok");
            r.erase = ShopSprite("Duong/btn_erase"); // nút xoá đường (thùng rác)
            if (shopImportMode) { LoadPlaceSprites(); LoadUpgradeSprites(); LoadLandSprites(); LoadQuestSprites(); } // ảnh popup đặt / nâng cấp / mở đất / nhiệm vụ
            // Ảnh tách lớp (khung + ô đường) để dành cho lúc đặt đường lên map
            ShopSprite("Duong/slot_base");
            ShopSprite("Duong/tile_rom");
            ShopSprite("Duong/tile_gach");
            ShopSprite("Duong/tile_suoi");
            if (shopImportMode) PrepareRoadTextures();
            return r;
        }

        static void BuildRoadBar(RectTransform safe, GameHud hud, RectTransform[] hideWhileOpen)
        {
            var s = LoadRoadSprites();
            var labelColor = Hex("#4A2511");

            var root = Stretch(UI("RoadBar", safe));
            var bar = root.gameObject.AddComponent<RoadBar>();
            bar.hud = hud;
            bar.hideWhileOpen = hideWhileOpen;
            bar.pillNormal = s.pillWhite;
            bar.pillSelected = s.pillYellow;

            // Mọi thứ neo giữa-dưới màn hình
            var panel = UI("Panel", root);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0f);
            panel.anchoredPosition = Vector2.zero;
            panel.sizeDelta = new Vector2(1300f, 420f);
            panel.gameObject.AddComponent<CanvasGroup>();
            bar.panel = panel;

            // Khay nâu (4 nút, theo "Shop đường (xem trước)" mới): rộng 689, cao 254, cách đáy 26
            var tray = UI("Tray", panel);
            tray.anchorMin = tray.anchorMax = new Vector2(0.5f, 0f);
            tray.pivot = new Vector2(0.5f, 0f);
            tray.anchoredPosition = new Vector2(0f, 26f);
            tray.sizeDelta = new Vector2(689f, 254f);
            var trayImg = AddImage(tray, s.tray, Hex("#9C5E31"));
            if (s.tray)
            {
                trayImg.type = Image.Type.Sliced;
                trayImg.pixelsPerUnitMultiplier = 3f; // bo góc ~30 như thiết kế
            }

            // 3 nút loại đường + nhãn
            bar.options = new RoadBar.Option[RoadNames.Length];
            for (int i = 0; i < RoadNames.Length; i++)
            {
                float x = (i - (RoadNames.Length - 1) * 0.5f) * 162f;
                var btnRt = UI("Road_" + i, tray);
                btnRt.anchorMin = btnRt.anchorMax = new Vector2(0.5f, 1f);
                btnRt.pivot = new Vector2(0.5f, 0.5f);
                btnRt.anchoredPosition = new Vector2(x, -84f);
                btnRt.sizeDelta = SizeForWidth(s.buttons[i], 117f, 462f / 499f);
                AddImage(btnRt, s.buttons[i], Hex("#C8553D"));
                var btn = HudButton(btnRt);

                var pillRt = UI("Label_" + i, tray);
                pillRt.anchorMin = pillRt.anchorMax = new Vector2(0.5f, 0f);
                pillRt.pivot = new Vector2(0.5f, 0.5f);
                pillRt.anchoredPosition = new Vector2(x, 41f);
                pillRt.sizeDelta = new Vector2(120f, 36f);
                var pill = AddImage(pillRt, s.pillWhite, Hex("#FFF6E8"));
                MakeSliced(pill, 36f);
                var label = FitPill(pillRt, RoadNames[i], 19, labelColor, 18);

                bar.options[i] = new RoadBar.Option { displayName = RoadNames[i], button = btn, pill = pill, label = label };
            }

            // Nút Huỷ / Xác nhận hai bên khay: rộng 112, tâm cách giữa ±430, cao 158 từ đáy
            bar.cancelButton = SideButton(panel, "Cancel", s.cancel, -430f, Hex("#D8432F"));
            bar.confirmButton = SideButton(panel, "Confirm", s.ok, 430f, Hex("#5BAA3A"));
            // Nút xoá đường: sát bên trái nút X (cách tâm 125 = 1 nút + khe hở)
            bar.eraseButton = SideButton(panel, "Erase", s.erase, -430f - 125f, Hex("#C8553D"));

            // Dòng gợi ý phía trên khay: nền nâu sẫm trong mờ, chữ trắng
            var hint = UI("Hint", panel);
            hint.anchorMin = hint.anchorMax = new Vector2(0.5f, 0f);
            hint.pivot = new Vector2(0.5f, 0.5f);
            hint.anchoredPosition = new Vector2(0f, 328f);
            hint.sizeDelta = new Vector2(420f, 54f);
            var hintBg = AddImage(hint, s.pillWhite, Hex("#3E1E0E"));
            if (s.pillWhite) hintBg.color = new Color(0.36f, 0.2f, 0.11f, 0.85f); // tô sẫm ảnh nhãn trắng
            MakeSliced(hintBg, 54f);
            bar.hintText = FitPill(hint, "Chạm vào ô đất để đặt " + RoadNames[0], 21, Color.white, 28);

            BuildRoadLayer(bar);
        }

        /// <summary>Chữ trong nhãn bo tròn; nhãn tự rộng ra theo độ dài chữ.</summary>
        static Text FitPill(RectTransform pill, string text, int size, Color color, float padX)
        {
            var hlg = pill.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(Mathf.RoundToInt(padX), Mathf.RoundToInt(padX), 0, 2);
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = hlg.childControlHeight = true;
            hlg.childForceExpandWidth = hlg.childForceExpandHeight = true;
            var fit = pill.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            var t = DarkText(UI("Text", pill), text, size, TextAnchor.MiddleCenter, color);
            return t;
        }

        static Button SideButton(RectTransform panel, string name, Sprite sprite, float x, Color fallback)
        {
            var rt = UI(name, panel);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, 158f);
            rt.sizeDelta = SizeForWidth(sprite, 112f, 244f / 263f);
            AddImage(rt, sprite, fallback);
            return HudButton(rt);
        }

        // ---------------------------------------------------------------------
        // Đường trên map
        // ---------------------------------------------------------------------

        // Art gốc: Assets/UI/Shop/Duong/Đường.png (ô iso 2x của bạn). Đã tách sẵn vào Assets/Textures/Road:
        //   road_<loại>.png        mặt đường không viền, cân sáng để lặp liền mạch (lặp mỗi ô)
        //   road_<loại>_edge.png   ô có viền (suối: bờ 4 cạnh; đất: viền gạch)
        //   road_<loại>_mask.png   phần viền của từng cạnh (RGBA)
        //   road_<loại>_side0/1    2 mặt thành phía trước
        const string RoadTexDir = "Assets/Textures/Road";
        const string RoadShaderPath = "Assets/Shaders/RoadSurface.shader";
        const string RoadSideShaderPath = "Assets/Shaders/RoadSide.shader";
        // thứ tự khớp các nút trên thanh: rơm, gạch, suối, đất
        static readonly string[] RoadKinds = { "rom", "gach", "suoi", "dat" };
        // độ dày thành / chiều cao hình thoi, đo từ ô gốc
        static readonly float[] RoadSideHeights = { 0.049f, 0.0195f, 0.052f, 0.045f };
        // bề rộng dải viền (phần ô): gạch = khung mảnh, suối = bờ cát, đất = viền gạch
        // true = mặt đường phẳng, không viền/thành (yêu cầu của bạn)
        const bool RoadFlat = true;
        static readonly float[] RoadEdgeBands = { 0.18f, 0.08f, 0.30f, 0.09f }; // suối: bờ cát mờ rộng ~150/512 (30/11); đất: viền gạch ~46/512

        static void PrepareRoadTextures()
        {
            foreach (var k in RoadKinds)
            {
                RoadTexture($"road_{k}", TextureWrapMode.Repeat, false, true);
                RoadTexture($"road_{k}_edge", TextureWrapMode.Clamp, false, false);
                RoadTexture($"road_{k}_mask", TextureWrapMode.Clamp, true, false, linear: true);
                RoadTexture($"road_{k}_side0", TextureWrapMode.Clamp, true, true);
                RoadTexture($"road_{k}_side1", TextureWrapMode.Clamp, true, true);
            }
        }

        static void RoadTexture(string name, TextureWrapMode wrap, bool alpha, bool required, bool linear = false)
        {
            string path = $"{RoadTexDir}/{name}.png";
            if (!File.Exists(path)) { if (required) ShopMissing.Add(path); return; }
            if (AssetImporter.GetAtPath(path) == null) AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            var alphaSrc = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            if (ti.textureType == TextureImporterType.Default && ti.wrapMode == wrap && ti.mipmapEnabled
                && ti.alphaSource == alphaSrc && ti.sRGBTexture == !linear
                && ti.textureCompression == TextureImporterCompression.Uncompressed) return;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = !linear;          // mask là số liệu, không phải màu
            ti.alphaSource = alphaSrc;
            ti.alphaIsTransparency = alpha && !linear;
            ti.wrapMode = wrap;
            ti.mipmapEnabled = true;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 2;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }

        static void BuildRoadLayer(RoadBar bar)
        {
            var go = new GameObject("Roads"); // gốc toạ độ trùng map
            var layer = go.AddComponent<RoadLayer>();
            layer.bar = bar;
            layer.shader = AssetDatabase.LoadAssetAtPath<Shader>(RoadShaderPath);
            layer.sideShader = AssetDatabase.LoadAssetAtPath<Shader>(RoadSideShaderPath);
            layer.gridData = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Resources/land_zones.txt");
            Texture2D Tex(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{RoadTexDir}/{n}.png");

            // variation: trộn nhẹ để mảng lớn không lặp đều từng ô; gạch = 0 (hàng gạch phải thẳng mạch)
            float[] variation = { 0.5f, 0f, 0.4f, 0.5f };
            layer.styles = new RoadLayer.Style[RoadKinds.Length];
            for (int i = 0; i < RoadKinds.Length; i++)
            {
                string k = RoadKinds[i];
                layer.styles[i] = new RoadLayer.Style
                {
                    name = k,
                    texture = Tex($"road_{k}"),
                    // Theo yêu cầu 28/11: đường nằm phẳng sát đất, KHÔNG thành dày / khung / viền (trừ bờ cát của suối).
                    // Muốn bật lại: gán road_<loại>_edge + _mask (viền) và _side0/_side1 (thành).
                    // suối giữ bờ cát vàng mờ; đất có viền gạch (chỉ ở cạnh ngoài cùng, ô liền nhau không viền); rơm/gạch phẳng không viền
                    edgeTexture = RoadFlat && k != "suoi" && k != "dat" ? null : Tex($"road_{k}_edge"),
                    edgeMask = RoadFlat && k != "suoi" && k != "dat" ? null : Tex($"road_{k}_mask"),
                    side0 = RoadFlat ? null : Tex($"road_{k}_side0"),
                    side1 = RoadFlat ? null : Tex($"road_{k}_side1"),
                    sideHeight = RoadSideHeights[i],
                    edgeBand = RoadEdgeBands[i],
                    variation = variation[i],
                    tint = 0.04f,
                    columns = k == "gach" ? 9f : 0f, // ô gạch đã dóng đúng 9 cột
                    scramble = k == "dat" ? 1f : 0f, // đất: vân nứt tự nhiên -> trộn lớp xoay lệch, không lặp từng ô
                    round = k == "suoi" ? 0.5f : 0f, // suối: góc bo tròn -> đường bậc thang chéo thành dải uốn cong (30/11)
                };
            }
        }
    }
}
