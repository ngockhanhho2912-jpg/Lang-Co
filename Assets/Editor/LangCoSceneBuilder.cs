using System.Collections.Generic;
using System.IO;
using System.Linq;
using LangCo.Gameplay;
using LangCo.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Menu "Làng Cổ" trên thanh menu của Unity.
    /// Tự dựng 3 scene MainMenu / Loading / Game từ các file PNG trong Assets/UI.
    /// File ảnh nào chưa có thì dùng khối màu tạm; khi có ảnh thật chỉ cần chạy lại menu.
    /// </summary>
    public static partial class LangCoSceneBuilder
    {
        const string ArtRoot = "Assets/UI";
        const string SceneDir = "Assets/Scenes";
        const string AudioLibraryPath = "Assets/Resources/AudioLibrary.asset";
        const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        static readonly Vector2 ReferenceResolution = new Vector2(1920, 1080);

        // Tên file ảnh (không có đuôi) cần đặt trong Assets/UI/...
        const string BgVillage = "bg_village";
        const string BgLoading = "bg_loading";
        const string Pagoda = "loading_pagoda";
        const string Logo = "logo_langco";
        const string BtnPlay = "btn_choi";
        const string TxtLoading = "txt_dangtai";
        const string BarBg = "bar_bg";
        const string BarFill = "bar_fill";

        // Màn chơi (Assets/UI/HUD)
        const string MapBg = "map_bg";
        const string HudLevel = "hud_level", HudBarDark = "hud_bar_dark", HudPlus = "hud_plus";
        const string IconGold = "icon_gold", IconCoin = "icon_coin", IconBuild = "icon_build";
        const string HudBarWood = "hud_bar_wood", HudBarBlue = "hud_bar_blue";
        const string IconHappy = "icon_happy", IconPeople = "icon_people", IconWork = "icon_work";
        const string BtnHouse = "btn_house", BtnShop = "btn_shop", BtnTile = "btn_tile";
        const string BtnCards = "btn_cards", BtnTrophy = "btn_trophy", BtnBox = "btn_box";
        const string BadgeRed = "badge_red", BadgeAlert = "badge_alert";

        const string UnlitSpriteMaterial = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";
        static readonly string[] FontDirs = { "Assets/Font", "Assets/Fonts" };

        static readonly string[] AllArt =
        {
            BgVillage, BgLoading, Pagoda, Logo, BtnPlay, TxtLoading, BarBg, BarFill,
            MapBg, HudLevel, HudBarDark, HudPlus, IconGold, IconCoin, IconBuild, HudBarWood, HudBarBlue,
            IconHappy, IconPeople, IconWork, BtnHouse, BtnShop, BtnTile, BtnCards, BtnTrophy, BtnBox, BadgeRed, BadgeAlert
        };
        static readonly HashSet<string> Backgrounds = new HashSet<string> { BgVillage, BgLoading, MapBg };
        static readonly HashSet<string> Sliced = new HashSet<string> { BarBg, BarFill };

        // Vị trí vầng mặt trời trên ảnh nền loading (tỉ lệ 0..1 theo ảnh nền, đo từ thiết kế).
        static readonly Vector2 SunAnchor = new Vector2(0.5f, 0.687f);

        static readonly Color Cream = Hex("#FBE3B0");
        static readonly Color Brick = Hex("#8E2A1C");

        // =====================================================================
        // Menu
        // =====================================================================

        [MenuItem("Làng Cổ/Dựng các scene UI (Menu, Loading, Game)", priority = 0)]
        public static void BuildAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Làng Cổ", "Hãy bấm Stop (thoát chế độ Play) trước khi dựng scene.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            string[] names = { SceneNames.MainMenu, SceneNames.Loading, SceneNames.Game };
            var existing = names.Where(n => File.Exists(ScenePath(n))).ToArray();
            if (existing.Length > 0 && !EditorUtility.DisplayDialog("Làng Cổ",
                    "Các scene sau đã có và sẽ bị dựng lại từ đầu (mọi chỉnh sửa tay trong đó sẽ mất):\n\n" +
                    string.Join("\n", existing.Select(ScenePath)),
                    "Dựng lại", "Hủy"))
                return;

            var art = PrepareArt(out var missing);
            ConfigurePlayer();
            EnsureAudioLibrary();
            if (!AssetDatabase.IsValidFolder(SceneDir)) AssetDatabase.CreateFolder("Assets", "Scenes");

            try
            {
                BuildMainMenu(art);
                BuildLoading(art);
                BuildGame(art);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                EditorUtility.DisplayDialog("Làng Cổ", "Dựng scene bị lỗi:\n\n" + e.Message +
                    "\n\nXem chi tiết trong tab Console.", "OK");
                return;
            }

            EditorBuildSettings.scenes = names.Select(n => new EditorBuildSettingsScene(ScenePath(n), true)).ToArray();
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(ScenePath(SceneNames.MainMenu));

            string msg = "Đã dựng xong MainMenu, Loading, Game và đưa vào Build Settings.\nBấm Play để chạy thử.";
            if (missing.Count > 0)
                msg += "\n\nChưa tìm thấy các ảnh sau (đang dùng khối màu tạm):\n" +
                       string.Join("\n", missing.Select(m => "• " + m + ".png")) +
                       "\n\nThêm ảnh vào Assets/UI rồi chạy lại menu này.";
            EditorUtility.DisplayDialog("Làng Cổ", msg, "OK");
        }

        [MenuItem("Làng Cổ/Dựng lại màn chơi (Game)", priority = 1)]
        public static void BuildGameOnly()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Làng Cổ", "Hãy bấm Stop (thoát chế độ Play) trước khi dựng scene.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (File.Exists(ScenePath(SceneNames.Game)) && !EditorUtility.DisplayDialog("Làng Cổ",
                    "Scene Game sẽ được dựng lại từ đầu (mọi chỉnh sửa tay trong đó sẽ mất).\nMenu và Loading giữ nguyên.",
                    "Dựng lại", "Hủy"))
                return;

            var art = PrepareArt(out var missing);
            try { BuildGame(art); }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                EditorUtility.DisplayDialog("Làng Cổ", "Dựng scene bị lỗi:\n\n" + e.Message + "\n\nXem chi tiết trong tab Console.", "OK");
                return;
            }

            string[] names = { SceneNames.MainMenu, SceneNames.Loading, SceneNames.Game };
            EditorBuildSettings.scenes = names.Where(n => File.Exists(ScenePath(n)))
                .Select(n => new EditorBuildSettingsScene(ScenePath(n), true)).ToArray();
            AssetDatabase.SaveAssets();

            var hudMissing = missing.Where(m => System.Array.IndexOf(GameArt, m) >= 0).ToList();
            string msg = "Đã dựng xong màn chơi (scene Game).\nMở scene Game rồi bấm Play để thử, hoặc chạy từ MainMenu.";
            if (hudMissing.Count > 0)
                msg += "\n\nChưa tìm thấy các ảnh sau:\n" + string.Join("\n", hudMissing.Select(m => "• " + m + ".png"));
            if (ShopMissing.Count > 0)
                msg += "\n\nShop: chưa tìm thấy " + ShopMissing.Count + " ảnh trong " + ShopArtRoot + ", ví dụ:\n" +
                       string.Join("\n", ShopMissing.Take(6).Select(m => "• " + m + ".png"));
            if (!HasCustomFont())
                msg += "\n\nChưa có font (.ttf/.otf) trong Assets/Font — đang dùng font tạm. Lưu ý: file .zip phải giải nén ra. Bỏ font vào đó rồi chạy lại menu này.";
            EditorUtility.DisplayDialog("Làng Cổ", msg, "OK");
        }

        static readonly string[] GameArt =
        {
            MapBg, HudLevel, HudBarDark, HudPlus, IconGold, IconCoin, IconBuild, HudBarWood, HudBarBlue,
            IconHappy, IconPeople, IconWork, BtnHouse, BtnShop, BtnTile, BtnCards, BtnTrophy, BtnBox, BadgeRed, BadgeAlert
        };

        [MenuItem("Làng Cổ/Mở cài đặt âm thanh (AudioLibrary)", priority = 20)]
        public static void SelectAudioLibrary()
        {
            var lib = EnsureAudioLibrary();
            Selection.activeObject = lib;
            EditorGUIUtility.PingObject(lib);
        }

        // =====================================================================
        // Scenes
        // =====================================================================

        static void BuildMainMenu(Dictionary<string, Sprite> art)
        {
            NewScene(Hex("#C98A5E"));
            var canvas = CreateCanvas();
            CreateBackground(canvas, art[BgVillage], Hex("#C98A5E"), kenBurns: true);
            var safe = CreateSafeArea(canvas);

            var logo = Place(UI("Logo", safe), new Vector2(0, 250), SizeForWidth(art[Logo], 1000, 3.5f));
            ArtOrPlaceholder(logo, art[Logo], Hex("#E88A2A"), "LÀNG CỔ", 150);
            var btnRt = Place(UI("PlayButton", safe), new Vector2(0, -320), SizeForWidth(art[BtnPlay], 500, 3.2f));
            var btnImg = ArtOrPlaceholder(btnRt, art[BtnPlay], Brick, "CHƠI", 70);
            var button = MakeButton(btnImg);
            btnRt.gameObject.AddComponent<ButtonJuice>(); // tiếng click

            canvas.gameObject.AddComponent<MainMenuController>().playButton = button;
            SaveScene(SceneNames.MainMenu);
        }

        static void BuildLoading(Dictionary<string, Sprite> art)
        {
            NewScene(Hex("#E39A68"));
            var canvas = CreateCanvas();
            var bg = CreateBackground(canvas, art[BgLoading], Hex("#E39A68"), kenBurns: false);
            float bgAspect = art[BgLoading] ? Aspect(art[BgLoading]) : 16f / 9f;

            // Quầng sáng mặt trời + ngôi chùa: con của ảnh nền nên luôn bám đúng vị trí trên ảnh.
            var glow = PlaceRelative(UI("SunGlow", bg), SunAnchor, 0.32f, 1f, bgAspect);
            AddImage(glow, null, new Color(1f, 0.87f, 0.62f, 0.6f));
            glow.gameObject.AddComponent<PulseGlow>();

            if (art[Pagoda])
            {
                var pagoda = PlaceRelative(UI("Pagoda", bg), SunAnchor, 0.17f, Aspect(art[Pagoda]), bgAspect);
                AddImage(pagoda, art[Pagoda], Color.white);
                pagoda.gameObject.AddComponent<FloatBob>();
            }

            var fogBack = AddFog(canvas, "FogBack", 150, 280, new Color(1f, 0.9f, 0.78f, 0.35f));
            fogBack.speed = 0.01f; fogBack.tiling = 1.2f; fogBack.minAlpha = 0.25f; fogBack.maxAlpha = 0.5f;
            var fogFront = AddFog(canvas, "FogFront", 30, 360, new Color(1f, 0.84f, 0.68f, 0.3f));
            fogFront.speed = -0.016f; fogFront.tiling = 1.7f; fogFront.minAlpha = 0.18f; fogFront.maxAlpha = 0.38f;
            fogFront.startOffset = 0.37f; fogFront.breathePeriod = 9f;

            var safe = CreateSafeArea(canvas);

            // Chữ "ĐANG TẢI" + 3 chấm
            var txt = Place(UI("LoadingText", safe), new Vector2(-24, -300), SizeForWidth(art[TxtLoading], 260, 6f));
            ArtOrPlaceholder(txt, art[TxtLoading], Color.clear, "ĐANG TẢI", 44, Cream);
            var dots = UI("Dots", txt);
            dots.anchorMin = dots.anchorMax = new Vector2(1f, 0.25f);
            dots.pivot = new Vector2(0f, 0.5f);
            dots.anchoredPosition = new Vector2(10f, 0f);
            dots.sizeDelta = new Vector2(66f, 20f);
            for (int i = 0; i < 3; i++)
            {
                var d = UI("Dot" + (i + 1), dots);
                d.anchorMin = d.anchorMax = new Vector2(0f, 0.5f);
                d.anchoredPosition = new Vector2(7f + i * 22f, 0f);
                d.sizeDelta = new Vector2(12f, 12f);
                AddImage(d, null, Cream);
            }
            dots.gameObject.AddComponent<LoadingDots>();

            // Thanh tiến trình
            var barSize = SizeForWidth(art[BarBg], 820, 12f);
            var barRt = Place(UI("LoadingBar", safe), new Vector2(0, -385), barSize);
            var barImg = AddImage(barRt, art[BarBg], Hex("#6B3518"));
            MakeSliced(barImg, barSize.y);

            float fillH = art[BarFill]
                ? art[BarFill].rect.height * (art[BarBg] ? barSize.y / art[BarBg].rect.height : barSize.y / art[BarFill].rect.height)
                : barSize.y * 0.7f;
            var fillRt = UI("Fill", barRt);
            fillRt.sizeDelta = new Vector2(barSize.x, fillH);
            var fillImg = AddImage(fillRt, art[BarFill], Hex("#F9B31B"));
            MakeSliced(fillImg, fillH);

            var bar = barRt.gameObject.AddComponent<LoadingBar>();
            bar.fill = fillRt;

            canvas.gameObject.AddComponent<LoadingScreenController>().bar = bar;
            SaveScene(SceneNames.Loading);
        }

        // Bố cục HUD đo từ ảnh mẫu (đơn vị canvas, khung tham chiếu cao 1080).
        static readonly Vector2 TopLeft = new Vector2(0f, 1f), TopRight = new Vector2(1f, 1f);
        static readonly Vector2 BottomLeft = new Vector2(0f, 0f), BottomRight = new Vector2(1f, 0f);
        const float CurrencyY = -99f, CurrencyBarWidth = 245f;
        const float StatRight = -131f, StatTopY = -99f, StatSpacing = 79f, StatBarWidth = 215f;

        static void BuildGame(Dictionary<string, Sprite> art)
        {
            // Import ảnh shop + cập nhật ShopCatalog TRƯỚC khi dựng gì (không import xen giữa lúc dựng)
            PrepareShopAssets();

            var cam = NewScene(Hex("#E9B46A"));

            // ---- Map (world) ----
            var mapGo = new GameObject("Map");
            if (LangCoMapTiler.HasSource)
            {
                // Map độ phân giải cao: ghép từ nhiều mảnh 2048px
                var tiles = LangCoMapTiler.Build(out _, out int mapHeight);
                foreach (var t in tiles)
                {
                    var go = new GameObject(t.name);
                    go.transform.SetParent(mapGo.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = t.mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = t.material;
                    mr.sortingOrder = -100;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                    mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                }
                cam.orthographicSize = mapHeight * 0.5f / LangCoMapTiler.PixelsPerUnit;
            }
            else
            {
                // Dự phòng: 1 ảnh map_bg trong Assets/UI
                var sr = mapGo.AddComponent<SpriteRenderer>();
                sr.sprite = art[MapBg];
                sr.sortingOrder = -100;
                var unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitSpriteMaterial);
                if (unlit) sr.sharedMaterial = unlit; // không cần đèn 2D
                cam.orthographicSize = art[MapBg] ? art[MapBg].bounds.extents.y : 5f;
            }
            cam.gameObject.AddComponent<MapCameraController>().map = mapGo.transform;
            // ---- HUD ----
            var canvas = CreateCanvas();
            var safe = CreateSafeArea(canvas);
            var hud = canvas.gameObject.AddComponent<GameHud>();
            float delay = 0.25f;
            float NextDelay() { float d = delay; delay += 0.06f; return d; }

            // Cấp độ
            var level = HudImage(safe, "Level", art[HudLevel], TopLeft, new Vector2(194, -150), 207);
            hud.levelButton = HudButton(level);
            BuildLevelBadge(level, hud); // vòng XP + số level (xem LangCoBuildingBuilder.cs)
            Slide(level, new Vector2(0, 320), NextDelay());

            // Tài nguyên
            hud.goldText = Currency(safe, "Gold", art, art[IconGold], 99, 395, "5", out hud.goldPlus, NextDelay());
            hud.coinText = Currency(safe, "Coin", art, art[IconCoin], 78, 740, "417.659", out hud.coinPlus, NextDelay());
            hud.builderText = Currency(safe, "Builders", art, art[IconBuild], 60, 1051, "3/3", out hud.builderPlus, NextDelay());

            // Chỉ số bên phải
            delay = 0.3f;
            hud.happinessText = Stat(safe, "Happiness", art, art[IconHappy], 70, 0, out hud.happinessFill, NextDelay());
            hud.populationText = Stat(safe, "Population", art, art[IconPeople], 58, 1, out hud.populationFill, NextDelay());
            hud.jobsText = Stat(safe, "Jobs", art, art[IconWork], 62, 2, out hud.jobsFill, NextDelay());

            // Nút tròn dưới trái
            delay = 0.35f;
            var house = RoundButton(safe, "Build", art[BtnHouse], BottomLeft, new Vector2(215, 151), 183, NextDelay(), out hud.buildButton);
            hud.shopButton = RoundButton(safe, "Shop", art[BtnShop], BottomLeft, new Vector2(418, 155), 183, NextDelay(), out _).GetComponent<Button>();
            hud.landButton = RoundButton(safe, "Land", art[BtnTile], BottomLeft, new Vector2(601, 142), 147, NextDelay(), out _).GetComponent<Button>();

            // Nút Xây dựng: người dùng bỏ hẳn dấu "!" và chấm đỏ số 7 (02/12). AlertBadge vẫn tạo nhưng TẮT —
            // StoragePopup lấy nó làm mẫu cho dấu "!" trên nút Kho.
            HudImage(house, "AlertBadge", art[BadgeAlert], new Vector2(0.5f, 0.5f), new Vector2(56, 80), 33).gameObject.SetActive(false);

            // Nút tròn dưới phải
            delay = 0.35f;
            hud.storageButton = RoundButton(safe, "Storage", art[BtnBox], BottomRight, new Vector2(-228, 168), 190, NextDelay(), out _).GetComponent<Button>();
            hud.achievementButton = RoundButton(safe, "Achievements", art[BtnTrophy], BottomRight, new Vector2(-392, 145), 147, NextDelay(), out _).GetComponent<Button>();
            hud.collectionButton = RoundButton(safe, "Collection", art[BtnCards], BottomRight, new Vector2(-539, 142), 147, NextDelay(), out _).GetComponent<Button>();

            // Thanh Làm đường (mở bằng nút Ô đất) — xem LangCoRoadBuilder.cs. Các nút tròn dưới màn ẩn đi khi mở.
            var bottomButtons = new[]
            {
                house, (RectTransform)hud.shopButton.transform, (RectTransform)hud.landButton.transform,
                (RectTransform)hud.storageButton.transform, (RectTransform)hud.achievementButton.transform,
                (RectTransform)hud.collectionButton.transform,
            };
            BuildRoadBar(safe, hud, bottomButtons);

            // Thanh đặt công trình (X / Xoay / V) + lớp công trình trên map — xem LangCoBuildingBuilder.cs
            var buildings = BuildPlacement(safe, hud, bottomButtons);

            // Shop xây dựng (mở bằng nút Xây dựng) — xem LangCoShopBuilder.cs
            BuildShop(canvas, safe, hud);
            var shopPanel = canvas.GetComponent<LangCo.Shop.ShopPanel>();
            if (shopPanel != null) shopPanel.buildings = buildings; // mua xong -> đặt lên map
            buildings.upgradePopup = lastUpgradePopup;              // chạm công trình đã xây -> popup nâng cấp
            buildings.gainTemplate = BuildGainTemplate(safe);       // "+1" cư dân / nhân viên bay lên
            buildings.residentIcon = art[IconPeople];
            buildings.workerIcon = art[IconWork];
            buildings.harvestTemplate = BuildProfitBubble(safe);    // bong bóng xu: chạm để thu lợi nhuận
            BuildLand(hud, Object.FindFirstObjectByType<RoadLayer>()); // khu đất + cột dấu + + mua đất
            BuildQuests(safe, hud, null); // thành tích + nhiệm vụ hằng ngày + lưu tiến trình (LangCoQuestBuilder.cs)
            LangCoFontStandard.Apply(canvas); // bộ cỡ chữ chuẩn cho popup (06/12) — xem LangCoFontStandard.cs

            SaveScene(SceneNames.Game);
        }

        /// <summary>Thanh tài nguyên: icon đè lên đầu trái, số căn phải, nút + ở đầu phải.</summary>
        static Text Currency(RectTransform parent, string name, Dictionary<string, Sprite> art, Sprite icon, float iconWidth,
                             float barLeft, string value, out Button plus, float delay)
        {
            var group = UI(name, parent);
            group.anchorMin = group.anchorMax = TopLeft;
            group.pivot = new Vector2(0f, 0.5f);
            group.anchoredPosition = new Vector2(barLeft, CurrencyY);
            group.sizeDelta = SizeForWidth(art[HudBarDark], CurrencyBarWidth, 4.66f);

            AddImage(Stretch(UI("Bar", group)), art[HudBarDark], Hex("#3B1E10"));

            var text = UI("Value", group);
            Stretch(text);
            text.offsetMin = new Vector2(iconWidth * 0.5f + 6f, 0f);
            text.offsetMax = new Vector2(-46f, 0f);
            var label = HudText(text, value, 30, TextAnchor.MiddleRight);

            var iconRt = UI("Icon", group);
            iconRt.anchorMin = iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.anchoredPosition = new Vector2(-5f, 3f);
            iconRt.sizeDelta = SizeForWidth(icon, iconWidth, 1f);
            AddImage(iconRt, icon, Hex("#C98A2E"));

            var plusRt = UI("Plus", group);
            plusRt.anchorMin = plusRt.anchorMax = new Vector2(1f, 0.5f);
            plusRt.anchoredPosition = new Vector2(-14f, 0f);
            plusRt.sizeDelta = SizeForWidth(art[HudPlus], 50f, 1f);
            plus = HudButton(plusRt, art[HudPlus], Hex("#4CAF50"));

            Slide(group, new Vector2(0, 260), delay);
            return label;
        }

        /// <summary>Thanh chỉ số bên phải: khung gỗ, ruột xanh dạng Filled, icon bên trái, số ở giữa.</summary>
        static Text Stat(RectTransform parent, string name, Dictionary<string, Sprite> art, Sprite icon, float iconWidth,
                         int row, out Image fill, float delay)
        {
            var group = UI(name, parent);
            group.anchorMin = group.anchorMax = TopRight;
            group.pivot = new Vector2(1f, 0.5f);
            group.anchoredPosition = new Vector2(StatRight, StatTopY - row * StatSpacing);
            group.sizeDelta = SizeForWidth(art[HudBarWood], StatBarWidth, 4.6f);

            AddImage(Stretch(UI("Frame", group)), art[HudBarWood], Hex("#B4783C"));

            var fillRt = UI("Fill", group);
            fillRt.anchorMin = new Vector2(0.055f, 0.19f);
            fillRt.anchorMax = new Vector2(0.945f, 0.81f);
            fillRt.offsetMin = fillRt.offsetMax = Vector2.zero;
            fill = AddImage(fillRt, art[HudBarBlue], Hex("#4FA3E0"));
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;

            var label = HudText(Stretch(UI("Value", group)), "100", 28, TextAnchor.MiddleCenter);

            var iconRt = UI("Icon", group);
            iconRt.anchorMin = iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.anchoredPosition = new Vector2(0f, 2f);
            iconRt.sizeDelta = SizeForWidth(icon, iconWidth, 1f);
            AddImage(iconRt, icon, Hex("#F2C230"));

            Slide(group, new Vector2(420, 0), delay);
            return label;
        }

        static RectTransform RoundButton(RectTransform parent, string name, Sprite sprite, Vector2 anchor, Vector2 pos,
                                         float width, float delay, out Button button)
        {
            var rt = HudImage(parent, name, sprite, anchor, pos, width);
            button = HudButton(rt);
            Slide(rt, new Vector2(0, -320), delay);
            return rt;
        }

        static RectTransform HudImage(RectTransform parent, string name, Sprite sprite, Vector2 anchor, Vector2 pos, float width)
        {
            var rt = UI(name, parent);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = SizeForWidth(sprite, width, 1f);
            AddImage(rt, sprite, Brick);
            return rt;
        }

        /// <summary>Biến Image sẵn có thành nút: nảy khi bấm + tiếng click.</summary>
        static Button HudButton(RectTransform rt)
        {
            var b = MakeButton(rt.GetComponent<Image>());
            rt.gameObject.AddComponent<ButtonBounce>();
            rt.gameObject.AddComponent<ButtonJuice>();
            return b;
        }

        static Button HudButton(RectTransform rt, Sprite sprite, Color fallback)
        {
            AddImage(rt, sprite, fallback);
            return HudButton(rt);
        }

        static void Slide(RectTransform rt, Vector2 fromOffset, float delay)
        {
            var s = rt.gameObject.AddComponent<HudSlideIn>();
            s.fromOffset = fromOffset;
            s.delay = delay;
        }

        static Text HudText(RectTransform rt, string text, int size, TextAnchor align)
        {
            var t = Label(rt, text, size, Color.white);
            t.font = HudFont();
            if (HasCustomFont()) t.fontStyle = FontStyle.Normal; // font đã đậm sẵn; để Bold Unity sẽ tự "tô đậm giả" làm nhoè chữ
            t.alignment = align;
            // Viền mảnh tỉ lệ theo cỡ chữ (viền dày cố định làm góc chữ nhỏ bị răng cưa, trông như tràn viền)
            // + bóng đổ nhẹ phía dưới cho chữ nổi khối như thiết kế.
            float d = Mathf.Clamp(size * 0.05f, 1.2f, 2.6f);
            var outline = rt.gameObject.AddComponent<Outline>();
            outline.effectColor = Hex("#3A1A0A");
            outline.effectDistance = new Vector2(d, -d);
            var shadow = rt.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.23f, 0.1f, 0.04f, 0.85f);
            shadow.effectDistance = new Vector2(0f, -d * 1.6f);
            return t;
        }

        /// <summary>Font đậm cho chữ trắng viền (ưu tiên bản ExtraBold); chưa có thì dùng font tạm của Unity.</summary>
        static Font HudFont() => FindFont("ExtraBold", "Black", "Bold") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        /// <summary>Font cho chữ nâu trong popup (ưu tiên SemiBold).</summary>
        static Font LabelFont() => FindFont("SemiBold", "Medium", "Bold") ?? HudFont();

        static bool HasCustomFont() => FindFont() != null;

        /// <summary>
        /// Tìm font trong Assets/Font hoặc Assets/Fonts (file .ttf/.otf, không đọc được .zip).
        /// Ưu tiên file có tên chứa độ đậm theo thứ tự; không có thì lấy file đầu tiên.
        /// </summary>
        static Font FindFont(params string[] preferredWeights)
        {
            var dirs = FontDirs.Where(AssetDatabase.IsValidFolder).ToArray();
            if (dirs.Length == 0) return null;
            var paths = AssetDatabase.FindAssets("t:Font", dirs).Select(AssetDatabase.GUIDToAssetPath).ToList();
            if (paths.Count == 0) return null;
            string pick = null;
            foreach (var w in preferredWeights)
            {
                pick = paths.FirstOrDefault(p => Path.GetFileNameWithoutExtension(p).EndsWith("-" + w, System.StringComparison.OrdinalIgnoreCase));
                if (pick != null) break;
            }
            return AssetDatabase.LoadAssetAtPath<Font>(pick ?? paths[0]);
        }

        // =====================================================================
        // Asset & project setup
        // =====================================================================

        static Dictionary<string, Sprite> PrepareArt(out List<string> missing)
        {
            var result = new Dictionary<string, Sprite>();
            missing = new List<string>();
            foreach (var name in AllArt)
            {
                string path = FindArt(name);
                if (path == null)
                {
                    result[name] = null;
                    missing.Add(name);
                    continue;
                }
                ConfigureTexture(path, Backgrounds.Contains(name), Sliced.Contains(name));
                result[name] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
            if (LangCoMapTiler.HasSource) missing.Remove(MapBg); // map lấy từ ArtSource, cắt mảnh
            return result;
        }

        static string FindArt(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets(name + " t:Texture2D", new[] { ArtRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path).Equals(name, System.StringComparison.OrdinalIgnoreCase))
                    return path;
            }
            return null;
        }

        static void ConfigureTexture(string path, bool isBackground, bool sliced)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            if (isBackground)
            {
                ti.mipmapEnabled = false;
                ti.filterMode = FilterMode.Bilinear;
            }
            else
            {
                // Nút/icon được vẽ nhỏ hơn ảnh gốc nhiều lần: cần mipmap để thu nhỏ mịn, không răng cưa/nhòe.
                // Bias âm để vẫn giữ độ sắc.
                ti.mipmapEnabled = true;
                ti.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
                ti.filterMode = FilterMode.Trilinear;
                ti.mipMapBias = -0.5f;
            }
            // Nút/icon: không nén để viền nét như ảnh gốc (ảnh nhỏ, tốn ít bộ nhớ). Ảnh nền: nén HQ.
            ti.textureCompression = isBackground ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = isBackground ? 4096 : 2048;
            if (sliced)
            {
                // Hai đầu bo tròn của thanh = nửa chiều cao ảnh
                ti.GetSourceTextureWidthAndHeight(out _, out int h);
                float b = Mathf.Max(1f, Mathf.Floor(h * 0.5f) - 1f);
                ti.spriteBorder = new Vector4(b, 0f, b, 0f);
            }
            ti.SaveAndReimport();
        }

        static void ConfigurePlayer()
        {
            // Điện thoại, chỉ màn hình ngang (tự xoay giữa 2 chiều ngang)
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
        }

        static AudioLibrary EnsureAudioLibrary()
        {
            var lib = AssetDatabase.LoadAssetAtPath<AudioLibrary>(AudioLibraryPath);
            if (lib) return lib;
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            lib = ScriptableObject.CreateInstance<AudioLibrary>();
            AssetDatabase.CreateAsset(lib, AudioLibraryPath);
            AssetDatabase.SaveAssets();
            return lib;
        }

        // =====================================================================
        // Helpers dựng scene
        // =====================================================================

        static string ScenePath(string name) => $"{SceneDir}/{name}.unity";

        static Camera NewScene(Color cameraColor)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = cameraColor;

            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            // Dùng file input của project (có sẵn action map "UI": Point, Click, Navigate...).
            // Không dùng AssignDefaultActions(): gọi lần thứ 2 trong cùng phiên Editor sẽ ném lỗi.
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            if (actions != null) es.GetComponent<InputSystemUIInputModule>().actionsAsset = actions;
            return cam;
        }

        static void SaveScene(string name) =>
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath(name));

        static RectTransform CreateCanvas()
        {
            var go = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.layer = LayerMask.NameToLayer("UI");
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f; // màn ngang: giữ chiều cao cố định, máy càng dài thì càng rộng
            return (RectTransform)go.transform;
        }

        /// <summary>Ảnh nền phủ kín màn hình, giữ đúng tỉ lệ (cắt bớt mép nếu cần).</summary>
        static RectTransform CreateBackground(RectTransform canvas, Sprite sprite, Color fallback, bool kenBurns)
        {
            var root = Stretch(UI("BackgroundRoot", canvas));
            if (kenBurns) root.gameObject.AddComponent<KenBurns>();
            var bg = Stretch(UI("Background", root));
            AddImage(bg, sprite, fallback);
            if (sprite)
            {
                var fit = bg.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = Aspect(sprite);
            }
            return bg;
        }

        static RectTransform CreateSafeArea(RectTransform canvas)
        {
            var safe = Stretch(UI("SafeArea", canvas));
            safe.gameObject.AddComponent<SafeArea>();
            return safe;
        }

        static RectTransform AddFogStrip(RectTransform parent, string name, float y, float height)
        {
            var rt = UI(name, parent);
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(0f, height);
            return rt;
        }

        static FogDrift AddFog(RectTransform parent, string name, float y, float height, Color color)
        {
            var rt = AddFogStrip(parent, name, y, height);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.color = color;
            raw.raycastTarget = false;
            return rt.gameObject.AddComponent<FogDrift>();
        }

        static RectTransform UI(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static RectTransform Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        static RectTransform Place(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Đặt theo tỉ lệ ảnh cha: tâm tại center (0..1), rộng = widthFrac × chiều rộng cha.</summary>
        static RectTransform PlaceRelative(RectTransform rt, Vector2 center, float widthFrac, float aspect, float parentAspect)
        {
            float heightFrac = widthFrac / aspect * parentAspect;
            rt.anchorMin = new Vector2(center.x - widthFrac / 2f, center.y - heightFrac / 2f);
            rt.anchorMax = new Vector2(center.x + widthFrac / 2f, center.y + heightFrac / 2f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        static float Aspect(Sprite s) => s.rect.width / s.rect.height;

        static Vector2 SizeForWidth(Sprite s, float width, float fallbackAspect) =>
            new Vector2(width, width / (s ? Aspect(s) : fallbackAspect));

        static Image AddImage(RectTransform rt, Sprite sprite, Color fallbackColor)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = sprite ? Color.white : fallbackColor;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Ảnh thật nếu có; nếu chưa có thì khối màu + chữ tạm.</summary>
        static Image ArtOrPlaceholder(RectTransform rt, Sprite sprite, Color placeholderColor, string label, int fontSize, Color? labelColor = null)
        {
            var img = AddImage(rt, sprite, placeholderColor);
            if (!sprite) Label(Stretch(UI("PlaceholderLabel", rt)), label, fontSize, labelColor ?? Color.white);
            return img;
        }

        static Text Label(RectTransform rt, string text, int size, Color color)
        {
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = text;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static Button MakeButton(Image target)
        {
            target.raycastTarget = true;
            var b = target.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None; // hiệu ứng do ButtonJuice đảm nhận
            b.targetGraphic = target;
            return b;
        }

        static void MakeSliced(Image img, float displayHeight)
        {
            if (!img.sprite || img.sprite.border == Vector4.zero) return;
            img.type = Image.Type.Sliced;
            img.fillCenter = true;
            // Để phần bo tròn ở 2 đầu hiển thị đúng bằng nửa chiều cao thanh
            img.pixelsPerUnitMultiplier = img.sprite.rect.height / displayHeight;
        }

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
    }
}
