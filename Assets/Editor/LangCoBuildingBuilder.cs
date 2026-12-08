using System.Collections.Generic;
using System.IO;
using LangCo.Gameplay;
using LangCo.Shop;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Công trình trên map: ảnh trong Assets/Art/Buildings/{DanCu,ThuongMai,CongDong,TrangTri}/&lt;id&gt;.png
    /// (đã cắt + thu nhỏ từ file gốc ở ArtSource/Buildings, tỉ lệ 320 px = bề ngang 1 ô, đáy ảnh = chân công trình).
    /// Kích thước chân móng lấy theo "Kinh tế trong Game - Kích thước.pdf".
    /// </summary>
    public static partial class LangCoSceneBuilder
    {
        const string BuildingArtRoot = "Assets/Art/Buildings";
        const int BuildingArtPad = 4;              // lề trong suốt quanh ảnh (px)
        const float BuildingArtPixelsPerCell = 320f;
        const float BuildingPPU = 787.3f;           // 320 px / 0.40646 (bề ngang 1 ô trong world) -> scale ~1

        // Kích thước (ô) theo bảng PDF. "1x2": ảnh vẽ chiều dài theo trục chéo lên-phải.
        static readonly Dictionary<string, string> BuildingSizes = new Dictionary<string, string>
        {
            // Thương mại
            { "sap_rau_tuoi", "1x2" }, { "sap_rau_cu", "1x2" }, { "sap_to_he", "1x2" }, { "sap_nong_nia", "1x2" },
            { "sap_hoa_qua", "1x2" }, { "quay_thit_cho", "1x2" }, { "sap_trau_cau", "1x2" }, { "sap_quat", "1x2" },
            { "chum", "2x2" }, { "sap_chieu", "1x2" }, { "dieu_cay", "1x2" }, { "hang_ruou", "2x2" },
            { "hang_gia_cam", "2x2" }, { "ruong", "3x3" }, { "hang_vai", "2x2" }, { "hang_xen", "1x2" },
            { "hang_nuoc_che", "2x2" },
            // Cộng đồng
            { "cong_lang", "2x2" }, { "ao_lang", "2x2" }, { "gieng_lang", "2x2" }, { "thuy_dinh", "3x3" },
            { "mieu", "2x2" }, { "dinh_lang", "3x3" }, { "chua_lang", "3x3" },
        };

        // Thời gian xây (phút) — "Kinh tế trong Game.xlsx", tab Kích thước, cột F. Trang trí: 1 phút.
        static readonly Dictionary<string, int> BuildMinutesTable = new Dictionary<string, int>
        {
            // Dân cư RES_01..23
            { "nha_tranh_san_phoi", 1 }, { "nha_tranh_dun_rom", 1 }, { "nha_tranh_chuong_ga", 1 }, { "nha_tranh_3_gian", 1 },
            { "nha_tranh_co_chai", 4 }, { "nha_tranh_gian_bau", 2 }, { "nha_tranh_gian_bep", 4 }, { "nha_tranh_ao_vit", 60 },
            { "nha_ngoi_vuon_rau", 2 }, { "nha_ngoi_tuong_hoa", 2 }, { "nha_ngoi_co_dan_ga", 60 }, { "nha_ngoi_phoi_thoc", 4 },
            { "nha_ngoi_hang_cau", 60 }, { "nha_ngoi_co_vai_tuong", 4 }, { "nha_ngoi_chu_l", 60 }, { "nha_ngoi_tuong_bao", 60 },
            { "nha_ngoi_chuong_trau", 60 }, { "nha_ngoi_cong_gach", 120 }, { "nha_vuon_cay_trai", 60 }, { "nha_vuon_cay_canh", 120 },
            { "nha_co_be_can", 120 }, { "phu_ao_sen", 120 }, { "dinh_co_nha_quan", 120 },
            // Thương mại SHOP_01..17
            { "sap_rau_tuoi", 1 }, { "sap_rau_cu", 1 }, { "sap_to_he", 2 }, { "sap_nong_nia", 2 }, { "sap_hoa_qua", 2 },
            { "quay_thit_cho", 2 }, { "sap_trau_cau", 4 }, { "sap_quat", 4 }, { "chum", 4 }, { "sap_chieu", 60 },
            { "dieu_cay", 4 }, { "hang_ruou", 60 }, { "hang_gia_cam", 60 }, { "ruong", 120 }, { "hang_vai", 60 },
            { "hang_xen", 120 }, { "hang_nuoc_che", 60 },
            // Cộng đồng COMM_01..07
            { "cong_lang", 60 }, { "ao_lang", 60 }, { "gieng_lang", 120 }, { "thuy_dinh", 120 }, { "mieu", 120 },
            { "dinh_lang", 120 }, { "chua_lang", 120 },
        };

        /// <summary>
        /// Nạp bảng nâng cấp 10 cấp từ các tab "... - Nâng cấp" của file Excel (khớp theo tên công trình).
        /// Excel là nguồn chuẩn: sửa Excel, lưu, dựng lại màn chơi là số trong game đổi theo.
        /// </summary>
        static void ApplyUpgradeTables(ShopCatalog catalog)
        {
            string path = EconomyXlsx.Find();
            if (path == null) { Debug.LogWarning("[Nâng cấp] Không thấy file \"Kinh tế trong Game*.xlsx\" trong " + EconomyXlsx.Folder); return; }
            Dictionary<string, List<Dictionary<string, string>>> book;
            try { book = EconomyXlsx.Read(path); }
            catch (System.Exception e) { Debug.LogError($"[Nâng cấp] Không đọc được {path}: {e.Message} (đang mở trong Excel?)"); return; }

            var tabs = new[] { "Dân cư - Nâng cấp", "Thương mại - Nâng cấp", "Cộng đồng - Nâng cấp", "Trang trí - Nâng cấp" };
            int filled = 0;
            var notFound = new List<string>();
            for (int c = 0; c < tabs.Length; c++)
            {
                List<Dictionary<string, string>> rows = null;
                foreach (var kv in book) if (EconomyXlsx.Key(kv.Key) == EconomyXlsx.Key(tabs[c])) rows = kv.Value;
                if (rows == null) { Debug.LogWarning($"[Nâng cấp] Excel thiếu tab \"{tabs[c]}\""); continue; }

                var byName = new Dictionary<string, SortedDictionary<int, ShopLevel>>();
                foreach (var r in rows)
                {
                    if (!r.TryGetValue("Tên công trình", out var name)) continue;
                    int lv = (int)EconomyXlsx.Num(r, "Cấp");
                    if (lv < 1) continue;
                    var l = new ShopLevel
                    {
                        cost = (long)EconomyXlsx.Num(r, "Giá nâng lên cấp này (tiền đồng)"),
                        population = (int)EconomyXlsx.Num(r, "Dân số"),
                        happiness = (int)EconomyXlsx.Num(r, "Hài lòng"),
                        profit = (long)EconomyXlsx.Num(r, "Lợi nhuận mỗi lượt"),
                        profitMinutes = (int)EconomyXlsx.Num(r, "Chu kỳ thu (phút)"),
                        jobs = (int)EconomyXlsx.Num(r, "Nhân viên"),
                    };
                    string k = EconomyXlsx.Key(name);
                    if (!byName.TryGetValue(k, out var levels)) byName[k] = levels = new SortedDictionary<int, ShopLevel>();
                    levels[lv] = l;
                }

                foreach (var it in catalog.items)
                {
                    if (it == null || (int)it.category != c) continue;
                    if (!byName.TryGetValue(EconomyXlsx.Key(it.displayName), out var levels)) { notFound.Add(it.displayName); continue; }
                    it.levels = new List<ShopLevel>(levels.Values);
                    // Thẻ shop / popup mua hiển thị số gốc: luôn lấy theo cấp 1 của Excel để không lệch với gameplay
                    var l1 = it.levels[0];
                    if (it.category == ShopCategory.ThuongMai)
                    {
                        it.profit = l1.profit; it.jobs = l1.jobs;
                        if (l1.profitMinutes > 0) it.profitSeconds = l1.profitMinutes * 60;
                    }
                    else if (it.category == ShopCategory.DanCu) it.population = l1.population;
                    else it.happiness = l1.happiness;
                    filled++;
                }
            }
            Debug.Log($"[Nâng cấp] Nạp bảng nâng cấp cho {filled} công trình từ {Path.GetFileName(path)}" +
                      (notFound.Count > 0 ? $" — không thấy trong Excel: {string.Join(", ", notFound)}" : ""));
        }

        // ---------------------------------------------------------------------
        // Huy hiệu level (vòng XP) + bảng level từ Excel
        // ---------------------------------------------------------------------

        // TẠM tách từ hud_level.png của bạn (vòng xanh + số "1" vẽ dính trong ảnh): nền không cung/không số + vòng xanh đầy.
        // Khi bạn gửi bản tách lớp thì thay 2 file này (cùng tên) là xong.
        const string HudLevelBase = "Assets/UI/HUD/hud_level_base.png", HudLevelRing = "Assets/UI/HUD/hud_level_ring.png";
        static int[] levelXp = new int[0];
        static int[] levelHouses = new int[0];
        static long[] levelCoins = new long[0];
        static int[] levelGold = new int[0];

        static Sprite HudExtraSprite(string path)
        {
            if (!File.Exists(path)) return null;
            if (shopImportMode)
            {
                if (AssetImporter.GetAtPath(path) == null) AssetDatabase.ImportAsset(path);
                ConfigureTexture(path, false, false);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>Gọi trong PrepareShopAssets: import ảnh huy hiệu + đọc tab "Level XP".</summary>
        static void PrepareLevelData()
        {
            HudExtraSprite(HudLevelBase);
            HudExtraSprite(HudLevelRing);
            string path = EconomyXlsx.Find();
            if (path == null) return;
            try
            {
                var book = EconomyXlsx.Read(path);
                List<Dictionary<string, string>> rows = null;
                foreach (var kv in book) if (EconomyXlsx.Key(kv.Key) == EconomyXlsx.Key("Level XP")) rows = kv.Value;
                if (rows == null) { Debug.LogWarning("[Level] Excel thiếu tab \"Level XP\""); return; }
                var byLevel = new SortedDictionary<int, Dictionary<string, string>>();
                foreach (var r in rows) { int lv = (int)EconomyXlsx.Num(r, "Level"); if (lv >= 1) byLevel[lv] = r; }
                int max = 0; foreach (var k in byLevel.Keys) max = Mathf.Max(max, k);
                levelXp = new int[max]; levelCoins = new long[max]; levelGold = new int[max]; levelHouses = new int[max];
                foreach (var kv in byLevel)
                {
                    levelXp[kv.Key - 1] = (int)EconomyXlsx.Num(kv.Value, "XP cần để lên level này");
                    // Cột D "Thưởng khi lên cấp (xu + nén vàng)" (01/12), dạng "50.000 + 1": dòng level L = thưởng khi
                    // lên từ L lên L+1 (S(L) tính từ L → L+1). Mảng levelCoins[i] = thưởng khi lên level i+1.
                    // (Cột "Thưởng tiền đồng / nén vàng" là thưởng xây hết công trình của tiến trình — LevelPopups.)
                    if (kv.Key < max && ParseLevelUpReward(kv.Value, out long c, out int g))
                    {
                        levelCoins[kv.Key] = c;
                        levelGold[kv.Key] = g;
                    }
                    // lượt mua nhà dân cư bằng tiền đồng trong level (cột F, thêm 30/11); thiếu cột thì mặc định 2
                    int houses = (int)EconomyXlsx.Num(kv.Value, "Lượt mua nhà dân cư bằng tiền đồng trong level");
                    levelHouses[kv.Key - 1] = houses > 0 ? houses : 2;
                }
                Debug.Log($"[Level] Nạp {max} level từ {Path.GetFileName(path)} (lên level 2 cần {(max > 1 ? levelXp[1] : 0)} XP)");
            }
            catch (System.Exception e) { Debug.LogError($"[Level] Không đọc được {path}: {e.Message} (đang mở trong Excel?)"); }
        }

        /// <summary>Đọc ô "Thưởng khi lên cấp (xu + nén vàng)" dạng "66.900 + 1" (dấu chấm = phân cách nghìn).</summary>
        static bool ParseLevelUpReward(Dictionary<string, string> row, out long coin, out int gold)
        {
            coin = 0; gold = 0;
            string cell = null;
            foreach (var kv in row)
                if (EconomyXlsx.Key(kv.Key).StartsWith(EconomyXlsx.Key("Thưởng khi lên cấp"))) { cell = kv.Value; break; }
            if (string.IsNullOrEmpty(cell)) return false;
            var parts = cell.Split('+');
            string Digits(string s) { var sb = new System.Text.StringBuilder(); foreach (char ch in s) if (char.IsDigit(ch)) sb.Append(ch); return sb.ToString(); }
            long.TryParse(Digits(parts[0]), out coin);
            if (parts.Length > 1) int.TryParse(Digits(parts[1]), out gold);
            return coin > 0 || gold > 0;
        }

        /// <summary>Huy hiệu level: nền + vòng xanh (Filled Radial, đầy theo XP) + số level. Không có ảnh tách thì giữ ảnh cũ.</summary>
        static void BuildLevelBadge(RectTransform level, GameHud hud)
        {
            hud.xpToReach = levelXp;
            hud.levelCoinReward = levelCoins;
            hud.levelGoldReward = levelGold;
            hud.housesPerLevel = levelHouses;
            var baseSprite = HudExtraSprite(HudLevelBase);
            var ringSprite = HudExtraSprite(HudLevelRing);
            if (baseSprite == null || ringSprite == null) return;
            level.GetComponent<Image>().sprite = baseSprite;

            var ring = Stretch(UI("XpRing", level));
            var ri = AddImage(ring, ringSprite, Color.green);
            ri.type = Image.Type.Filled;
            ri.fillMethod = Image.FillMethod.Radial360;
            ri.fillOrigin = (int)Image.Origin360.Top;
            ri.fillClockwise = true;
            ri.fillAmount = 0f;
            hud.levelRing = ri;

            // Số level đặt đúng chỗ số "1" trong ảnh gốc (tâm ~ (352,360) / 709x741), màu nâu của số gốc
            var num = UI("LevelNumber", level);
            num.anchorMin = num.anchorMax = new Vector2(352f / 709f, 1f - 362f / 741f);
            num.sizeDelta = new Vector2(80f, 60f);
            hud.levelText = DarkText(num, "1", 46, TextAnchor.MiddleCenter, Hex("#7A3A0E"));
            hud.levelText.font = HudFont();
        }

        /// <summary>Mẫu "+1" bay lên (icon người / cặp + số nhỏ bên dưới), tắt sẵn, nằm dưới mọi HUD.</summary>
        static RectTransform BuildGainTemplate(RectTransform safe)
        {
            var rt = UI("GainTemplate", safe);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(80f, 80f);
            rt.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var ic = UI("Icon", rt);
            ic.anchorMin = ic.anchorMax = new Vector2(0.5f, 1f);
            ic.pivot = new Vector2(0.5f, 1f);
            ic.anchoredPosition = Vector2.zero;
            ic.sizeDelta = new Vector2(50f, 50f);
            AddImage(ic, null, Color.white).preserveAspect = true;
            var t = UI("Plus", rt);
            t.anchorMin = t.anchorMax = new Vector2(0.5f, 0f);
            t.pivot = new Vector2(0.5f, 0f);
            t.anchoredPosition = Vector2.zero;
            t.sizeDelta = new Vector2(80f, 32f);
            HudText(t, "+1", 24, TextAnchor.MiddleCenter);
            rt.SetAsFirstSibling();
            rt.gameObject.SetActive(false);
            return rt;
        }

        /// <summary>
        /// Giá nén vàng của nhà dân cư thường khi đã hết lượt mua bằng tiền đồng (tab Dân cư, cột K).
        /// Ô ghi chữ ("Luôn mua bằng nén vàng") = nhà vàng -> bỏ qua. Thiếu cột: tính theo Hệ số (giá ÷ 10.000, tối thiểu 2).
        /// </summary>
        static void ApplyHouseQuotaGold(ShopCatalog catalog)
        {
            string path = EconomyXlsx.Find();
            Dictionary<string, string> byName = new Dictionary<string, string>();
            if (path != null)
            {
                try
                {
                    var book = EconomyXlsx.Read(path);
                    foreach (var kv in book)
                    {
                        if (EconomyXlsx.Key(kv.Key) != EconomyXlsx.Key("Dân cư")) continue;
                        foreach (var r in kv.Value)
                            if (r.TryGetValue("Tên công trình", out var n) && r.TryGetValue("Giá nén vàng khi hết lượt mua bằng tiền đồng", out var k))
                                byName[EconomyXlsx.Key(n)] = k;
                    }
                }
                catch (System.Exception e) { Debug.LogError($"[Dân cư] Không đọc được {path}: {e.Message}"); }
            }
            int n2 = 0;
            foreach (var it in catalog.items)
            {
                if (it == null || it.category != ShopCategory.DanCu) continue;
                it.outOfQuotaGold = 0;
                if (it.PaidWithGold) continue;
                if (byName.TryGetValue(EconomyXlsx.Key(it.displayName), out var v) && double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var g))
                    it.outOfQuotaGold = (int)g;
                else
                    it.outOfQuotaGold = Mathf.Max(2, Mathf.CeilToInt(it.price / 10000f)); // Hệ số B23 / B24
                n2++;
            }
            Debug.Log($"[Dân cư] Giá nén vàng khi hết lượt: {n2} nhà thường" + (byName.Count == 0 ? " (Excel chưa có cột K -> tính theo hệ số)" : ""));
        }

        /// <summary>XP mỗi lần thu lợi nhuận của công trình Thương mại (tab Thương mại, cột "Lợi nhuận XP mỗi lượt (cấp 1)").</summary>
        static void ApplyCommerceProfitXp(ShopCatalog catalog)
        {
            string path = EconomyXlsx.Find();
            var byName = new Dictionary<string, int>();
            if (path != null)
            {
                try
                {
                    foreach (var kv in EconomyXlsx.Read(path))
                    {
                        if (EconomyXlsx.Key(kv.Key) != EconomyXlsx.Key("Thương mại")) continue;
                        foreach (var r in kv.Value)
                            if (r.TryGetValue("Tên công trình", out var n))
                                byName[EconomyXlsx.Key(n)] = (int)EconomyXlsx.Num(r, "Lợi nhuận XP mỗi lượt (cấp 1)");
                    }
                }
                catch (System.Exception e) { Debug.LogError($"[Thương mại] Không đọc được {path}: {e.Message}"); }
            }
            int n2 = 0;
            foreach (var it in catalog.items)
            {
                if (it == null || it.category != ShopCategory.ThuongMai) continue;
                it.profitXp = byName.TryGetValue(EconomyXlsx.Key(it.displayName), out var xp) ? xp : 0;
                if (it.profitXp > 0) n2++;
            }
            Debug.Log($"[Thương mại] XP mỗi lần thu lợi nhuận: {n2} công trình");
        }

        static int BuildMinutes(string id) => BuildMinutesTable.TryGetValue(id, out int m) ? m : 1;

        static string BuildingSize(ShopCategory c, int index, string id)
        {
            if (BuildingSizes.TryGetValue(id, out var s)) return s;
            if (c == ShopCategory.TrangTri) return "1x1";
            if (c == ShopCategory.DanCu) return index < 15 ? "2x2" : "3x3"; // RES_01–15: 2x2, RES_16–23: 3x3 (số ô chiếm thật)
            return "2x2";
        }

        /// <summary>
        /// Kích thước GHI trong popup. 06/12: nhà Dân cư phóng to trên map (Map Scale) nên trông như 3x3 / 5x5 —
        /// người dùng chọn chỉ đổi chữ hiển thị; số ô chiếm thật (footprint) giữ 2x2 / 3x3 để không phá làng đã xây.
        /// </summary>
        static string DisplaySize(ShopCategory c, string realSize)
        {
            if (c != ShopCategory.DanCu) return realSize;
            return realSize == "2x2" ? "3x3" : realSize == "3x3" ? "5x5" : realSize;
        }

        /// <summary>"1x2" -> (2, 1): cạnh dài theo trục a (chéo lên-phải), đúng hướng vẽ của các sạp.</summary>
        static Vector2Int ParseFootprint(string s)
        {
            var p = s.Split('x');
            int x = 1, y = 1;
            if (p.Length == 2) { int.TryParse(p[0], out x); int.TryParse(p[1], out y); }
            return new Vector2Int(Mathf.Max(1, Mathf.Max(x, y)), Mathf.Max(1, Mathf.Min(x, y)));
        }

        /// <summary>Import + cài đặt ảnh công trình (chỉ gọi lúc PrepareShopAssets). Lúc dựng scene chỉ đọc.</summary>
        static Sprite BuildingSprite(string dir, string id)
        {
            string path = $"{BuildingArtRoot}/{dir}/{id}.png";
            if (!File.Exists(path))
            {
                if (shopImportMode) ShopMissing.Add(path);
                return null;
            }
            if (!shopImportMode) return AssetDatabase.LoadAssetAtPath<Sprite>(path);

            if (AssetImporter.GetAtPath(path) == null) AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.GetSourceTextureWidthAndHeight(out int w, out int h);
            var pivot = new Vector2(0.5f, h > 0 ? BuildingArtPad / (float)h : 0f); // giữa-đáy (chân công trình)

            var st = new TextureImporterSettings();
            ti.ReadTextureSettings(st);
            bool ok = ti.textureType == TextureImporterType.Sprite && ti.spriteImportMode == SpriteImportMode.Single
                      && st.spriteAlignment == (int)SpriteAlignment.Custom && Vector2.Distance(st.spritePivot, pivot) < 1e-4f
                      && Mathf.Approximately(ti.spritePixelsPerUnit, BuildingPPU) && ti.mipmapEnabled
                      && st.spriteMeshType == SpriteMeshType.FullRect && ti.maxTextureSize == 1024
                      && ti.textureCompression == TextureImporterCompression.CompressedHQ;
            if (!ok)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.ReadTextureSettings(st);
                st.spriteAlignment = (int)SpriteAlignment.Custom;
                st.spritePivot = pivot;
                st.spriteMeshType = SpriteMeshType.FullRect; // lật gương (xoay) giữ đúng tâm
                st.spritePixelsPerUnit = BuildingPPU;
                ti.SetTextureSettings(st);
                ti.spritePixelsPerUnit = BuildingPPU;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = true;          // map thu nhỏ rất xa -> cần mipmap cho khỏi răng cưa
                ti.filterMode = FilterMode.Trilinear;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = 1024;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>Ghi ảnh map + kích thước chân móng vào 1 công trình (không đụng mapScale/mapOffset bạn đã chỉnh).</summary>
        /// <summary>Ảnh các giai đoạn lớn dần: &lt;id&gt;.png (giai đoạn 1), &lt;id&gt;_2.png, &lt;id&gt;_3.png... Chỉ 1 ảnh thì trả về rỗng.</summary>
        static List<Sprite> GrowthSprites(string dir, string id)
        {
            var list = new List<Sprite>();
            for (int k = 2; k <= 9; k++)
            {
                if (!File.Exists($"{BuildingArtRoot}/{dir}/{id}_{k}.png")) break;
                if (list.Count == 0) list.Add(BuildingSprite(dir, id));
                list.Add(BuildingSprite(dir, $"{id}_{k}"));
            }
            return list;
        }


        // Ruộng (29/11): gieo mạ -> cấy -> lúa non -> lúa chín trong đúng 2 tiếng (3 lần chuyển, mỗi lần 40 phút), chín thì thu hoạch
        const int GrowthCycleSeconds = 2 * 60 * 60;

        static void ApplyMapData(ShopItem it, int index, Sprite mapSprite, List<Sprite> growth = null)
        {
            it.mapSprite = mapSprite;
            it.growthStages = growth ?? new List<Sprite>();
            if (it.growthStages.Count > 1) it.growthStageSeconds = GrowthCycleSeconds / (it.growthStages.Count - 1);
            string real = BuildingSize(it.category, index, it.id);
            it.footprint = ParseFootprint(real);
            it.size = DisplaySize(it.category, real);
            if (it.mapScale <= 0f) it.mapScale = 1f;
        }

        // ---------------------------------------------------------------------
        // Thanh đặt công trình + lớp công trình
        // ---------------------------------------------------------------------

        // Ảnh cắt từ Assets/UI/Shop/Shopchounity/POPUP ĐẶT CÔNG TRÌNH UNITY.png -> Sprites/DatCongTrinh.
        // Bố cục đo từ "Popup đặt công trình (xem trước).png" (4096x2328, quy về khung cao 1080).

        static readonly Vector4 PlaceFrameBorder = new Vector4(110, 130, 110, 110);
        static readonly Vector4 PlaceLabelBorder = new Vector4(110, 0, 110, 0);
        static readonly Vector4 PlaceTimerBorder = new Vector4(150, 0, 150, 0);
        static readonly string[] PlaceLabels = { "label_dancu", "label_thuongmai", "label_congdong", "label_trangtri" };
        const float PlaceFrameW = 568f, PlaceFrameH = 306f;

        class PlaceSprites
        {
            public Sprite frame, cancel, rotate, ok, time, coin, timer;
            public Sprite[] labels;
        }

        /// <summary>Gọi trong lúc import (PrepareShopAssets) và lúc dựng (chỉ đọc).</summary>
        static PlaceSprites LoadPlaceSprites()
        {
            var p = new PlaceSprites
            {
                frame = ShopSprite("DatCongTrinh/frame", PlaceFrameBorder),
                cancel = ShopSprite("DatCongTrinh/btn_cancel"),
                rotate = ShopSprite("DatCongTrinh/btn_rotate"),
                ok = ShopSprite("DatCongTrinh/btn_ok"),
                time = ShopSprite("DatCongTrinh/icon_time"),
                coin = ShopSprite("DatCongTrinh/icon_coin"),
                timer = ShopSprite("DatCongTrinh/timer_pill", PlaceTimerBorder),
                labels = new Sprite[PlaceLabels.Length],
            };
            for (int i = 0; i < PlaceLabels.Length; i++) p.labels[i] = ShopSprite("DatCongTrinh/" + PlaceLabels[i], PlaceLabelBorder);
            return p;
        }

        static BuildingLayer BuildPlacement(RectTransform safe, GameHud hud, RectTransform[] hideWhileOpen)
        {
            var s = LoadPlaceSprites();
            var dark = Hex("#3E1E0E");

            var root = Stretch(UI("PlacePopup", safe));
            var bar = root.gameObject.AddComponent<PlaceBar>();
            bar.hideWhileOpen = hideWhileOpen;

            // Khung: giữa-đáy màn hình, 568 x 306
            var panel = UI("Panel", root);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0f);
            panel.anchoredPosition = new Vector2(0f, 11f);
            panel.sizeDelta = new Vector2(PlaceFrameW, PlaceFrameH);
            panel.gameObject.AddComponent<CanvasGroup>();
            bar.panel = panel;
            var frame = AddImage(panel, s.frame, Hex("#FFF6E8"));
            if (s.frame) { frame.type = Image.Type.Sliced; frame.pixelsPerUnitMultiplier = s.frame.rect.height / PlaceFrameH; }
            frame.raycastTarget = true; // chạm vào khung không xuyên xuống map

            // Nhãn tên công trình đè lên mép trên khung, đổi màu theo mục, tự rộng theo tên
            var title = UI("Title", panel);
            title.anchorMin = title.anchorMax = new Vector2(0.5f, 1f);
            title.pivot = new Vector2(0.5f, 0.5f);
            title.anchoredPosition = new Vector2(0f, -10f);
            title.sizeDelta = new Vector2(237f, 85f);
            bar.titleImage = AddImage(title, s.labels[0], Hex("#7B1E22"));
            if (s.labels[0]) { bar.titleImage.type = Image.Type.Sliced; bar.titleImage.pixelsPerUnitMultiplier = s.labels[0].rect.height / 85f; }
            bar.titleSprites = s.labels;
            var tl = title.gameObject.AddComponent<HorizontalLayoutGroup>();
            tl.padding = new RectOffset(34, 34, 0, 6);
            tl.childAlignment = TextAnchor.MiddleCenter;
            tl.childControlWidth = tl.childControlHeight = true;
            tl.childForceExpandWidth = tl.childForceExpandHeight = true;
            title.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var titleTextRt = UI("Text", title);
            bar.titleText = HudText(titleTextRt, "Nhà lớn", 38, TextAnchor.MiddleCenter);
            titleTextRt.gameObject.AddComponent<LayoutElement>().minWidth = 237f - 68f;

            // Hàng thời gian xây + giá
            var row = UI("Info", panel);
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 0f);
            row.pivot = new Vector2(0.5f, 0.5f);
            row.anchoredPosition = new Vector2(0f, 223f);
            row.sizeDelta = new Vector2(PlaceFrameW - 40f, 60f);
            var rl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            rl.spacing = 56f;
            rl.childAlignment = TextAnchor.MiddleCenter;
            rl.childControlWidth = rl.childControlHeight = true;
            rl.childForceExpandWidth = rl.childForceExpandHeight = false;
            bar.timeText = InfoGroup(row, "Time", s.time, new Vector2(43f, 54f), "50 phút", dark, out _);
            bar.priceText = InfoGroup(row, "Price", s.coin, new Vector2(44f, 44f), "220.000", dark, out bar.priceIcon);
            bar.coinIcon = s.coin;
            bar.goldIcon = ShopSprite("Common/icon_ingot");

            // 3 nút: Huỷ / Xoay / Xác nhận
            bar.cancelButton = PlaceButton(panel, "Cancel", s.cancel, -175f, Hex("#D8432F"));
            bar.rotateButton = PlaceButton(panel, "Rotate", s.rotate, 0f, Hex("#3B86D0"));
            bar.confirmButton = PlaceButton(panel, "Confirm", s.ok, 175f, Hex("#5BAA3A"));

            // Báo lỗi ("Vướng công trình khác"...): khung tối phía trên popup
            var msg = TimerPill(panel, "Message", s.timer, "Vướng công trình khác", 26, 60f);
            msg.anchorMin = msg.anchorMax = new Vector2(0.5f, 1f);
            msg.pivot = new Vector2(0.5f, 0f);
            msg.anchoredPosition = new Vector2(0f, 50f);
            bar.messageRoot = msg.gameObject;
            bar.messageText = msg.GetComponentInChildren<Text>();

            // Khung thời gian trên công trình đang xây ("54 giây") — bản mẫu, nằm dưới mọi HUD
            var timer = TimerPill(safe, "BuildTimerTemplate", s.timer, "54 giây", 40, 89f);
            timer.anchorMin = timer.anchorMax = new Vector2(0.5f, 0.5f);
            timer.pivot = new Vector2(0.5f, 0f);
            timer.SetAsFirstSibling();
            timer.gameObject.SetActive(false);

            var go = new GameObject("Buildings"); // gốc toạ độ trùng map
            var layer = go.AddComponent<BuildingLayer>();
            layer.roads = Object.FindFirstObjectByType<RoadLayer>();
            layer.bar = bar;
            layer.hud = hud;
            layer.timerTemplate = timer;

            layer.coinIcon = s.coin;
            layer.constructionShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/BuildingGray.shader");
            layer.artPixelsPerCell = BuildingArtPixelsPerCell;
            var unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitSpriteMaterial);
            if (unlit) layer.spriteMaterial = unlit;
            return layer;
        }

        /// <summary>[icon][chữ] xếp ngang, tự rộng theo chữ.</summary>
        static Text InfoGroup(RectTransform row, string name, Sprite icon, Vector2 iconSize, string text, Color color, out Image iconImg)
        {
            var g = UI(name, row);
            var h = g.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 12f;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            var ic = UI("Icon", g);
            iconImg = AddImage(ic, icon, Hex("#8B5A2B"));
            iconImg.preserveAspect = true;
            var le = ic.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = iconSize.x;
            le.preferredHeight = iconSize.y;
            return DarkText(UI("Text", g), text, 38, TextAnchor.MiddleLeft, color);
        }

        static Button PlaceButton(RectTransform panel, string name, Sprite sprite, float x, Color fallback)
        {
            var rt = UI(name, panel);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, 104f);
            rt.sizeDelta = SizeForWidth(sprite, 130f, 484f / 522f);
            AddImage(rt, sprite, fallback);
            return HudButton(rt);
        }

        /// <summary>Khung tối bo tròn + chữ kem, tự rộng theo chữ.</summary>
        static RectTransform TimerPill(RectTransform parent, string name, Sprite sprite, string text, int size, float height)
        {
            var rt = UI(name, parent);
            rt.sizeDelta = new Vector2(200f, height);
            var img = AddImage(rt, sprite, Hex("#3E1E0E"));
            if (sprite) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = sprite.rect.height / height; }
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            int pad = Mathf.RoundToInt(height * 0.5f);
            h.padding = new RectOffset(pad, pad, 0, Mathf.RoundToInt(height * 0.08f)); // đáy khung có viền dày hơn
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = true;
            rt.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            DarkText(UI("Text", rt), text, size, TextAnchor.MiddleCenter, Hex("#FFF3DC"));
            return rt;
        }
    }
}
