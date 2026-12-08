using System.Collections.Generic;
using System.IO;
using LangCo.Tutorial;
using UnityEditor;
using UnityEngine;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Tạo kịch bản hướng dẫn (06/12): Resources/Tutorial/TutorialSequence.asset + các bước (Steps/) + mẹo (Tips/),
    /// lời thoại nháp tiếng Việt — sửa thẳng trong Inspector. Tự tạo khi mở project nếu chưa có (không ghi đè bản đã sửa).
    /// Menu:
    ///   Làng Cổ/Hướng dẫn: tạo lại kịch bản (ghi đè lời thoại)
    ///   Làng Cổ/Hướng dẫn: chơi lại từ đầu (đang Play)
    ///   Làng Cổ/Hướng dẫn: bỏ qua / đánh dấu đã xong (đang Play)
    /// </summary>
    [InitializeOnLoad]
    static class LangCoTutorialBuilder
    {
        const string Dir = "Assets/Resources/Tutorial";
        const string SeqPath = Dir + "/TutorialSequence.asset";
        const string GuidePath = "Assets/Art/Nhanvat/nhanvathuongdan.png";

        const string House = "nha_tranh_san_phoi", Stall = "sap_rau_tuoi";
        /// <summary>Tăng số này mỗi khi thêm / bớt / đổi thứ tự bước — mở Unity sẽ tự dựng lại kịch bản.</summary>
        const int DraftVersion = 3; // 3 (07/12): tăng tốc qua popup Tăng tốc thật (chạm đồng hồ → nút Miễn phí), không còn "chạm là xong"

        static LangCoTutorialBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                EnsureButtons();
                var seq = AssetDatabase.LoadAssetAtPath<TutorialSequence>(SeqPath);
                if (seq == null) Build(false);
                else if (seq.version < DraftVersion) Build(true); // kịch bản đổi cấu trúc (thêm / bớt bước): dựng lại theo bản nháp mới
                else EnsureGuide(seq);
            };
        }

        [MenuItem("Làng Cổ/Hướng dẫn: tạo lại kịch bản (ghi đè lời thoại)", priority = 40)]
        static void Rebuild()
        {
            if (!EditorUtility.DisplayDialog("Tạo lại kịch bản hướng dẫn",
                    "Ghi đè lời thoại + điều kiện của mọi bước / mẹo theo bản nháp?\nLời thoại bạn đã sửa trong Inspector sẽ mất.", "Ghi đè", "Huỷ")) return;
            Build(true);
        }

        [MenuItem("Làng Cổ/Hướng dẫn: chơi lại từ đầu (đang Play)", priority = 41)]
        static void Replay() => TutorialManager.Instance?.Restart();

        [MenuItem("Làng Cổ/Hướng dẫn: bỏ qua - đánh dấu đã xong (đang Play)", priority = 42)]
        static void MarkDone() => TutorialManager.Instance?.MarkDone();

        // ----- Test như người mới: tự sao lưu save của bạn, xoá, test xong khôi phục -----

        const string BackupName = "langco_save_truoc_test_huong_dan.json";
        const string PendingTestKey = "LangCo.TutorialTestPending"; // 1 = sao lưu + xoá, 2 = khôi phục

        static string SaveDir => Application.persistentDataPath;

        [MenuItem("Làng Cổ/Hướng dẫn: TEST như người mới (tự sao lưu save rồi xoá)", priority = 43)]
        static void TestAsNewPlayer()
        {
            if (File.Exists(Path.Combine(SaveDir, BackupName)) &&
                !EditorUtility.DisplayDialog("Test hướng dẫn", "Đã có bản sao lưu từ lần test trước (chưa khôi phục).\n" +
                                             "Tiếp tục sẽ GIỮ bản sao lưu cũ đó và chỉ xoá save hiện tại. Tiếp tục?", "Tiếp tục", "Thôi")) return;
            RunAfterPlay(1);
        }

        [MenuItem("Làng Cổ/Hướng dẫn: khôi phục save cũ sau khi test", priority = 44)]
        static void RestoreAfterTest()
        {
            if (!File.Exists(Path.Combine(SaveDir, BackupName)))
            {
                EditorUtility.DisplayDialog("Khôi phục save", "Không có bản sao lưu nào để khôi phục.", "OK");
                return;
            }
            RunAfterPlay(2);
        }

        /// <summary>Đang Play thì dừng trước (lúc thoát game tự lưu 1 lần), xong mới sửa file save.</summary>
        static void RunAfterPlay(int job)
        {
            if (!EditorApplication.isPlaying) { DoJob(job); return; }
            SessionState.SetInt(PendingTestKey, job);
            EditorApplication.playModeStateChanged += AfterStop;
            EditorApplication.isPlaying = false;
        }

        static void AfterStop(PlayModeStateChange s)
        {
            if (s != PlayModeStateChange.EnteredEditMode) return;
            EditorApplication.playModeStateChanged -= AfterStop;
            int job = SessionState.GetInt(PendingTestKey, 0);
            SessionState.SetInt(PendingTestKey, 0);
            if (job != 0) DoJob(job);
        }

        static void DoJob(int job)
        {
            string save = Path.Combine(SaveDir, "langco_save.json");
            string backup = Path.Combine(SaveDir, BackupName);
            if (job == 1)
            {
                if (File.Exists(save) && !File.Exists(backup)) File.Copy(save, backup);
                foreach (var f in new[] { "langco_save.json", "langco_save.bak.json", "langco_save.json.tmp" })
                {
                    string p = Path.Combine(SaveDir, f);
                    if (File.Exists(p)) File.Delete(p);
                }
                Debug.Log("[Hướng dẫn] Đã sao lưu save → " + backup + " và xoá save. Bấm Play để test như người mới.");
                EditorUtility.DisplayDialog("Test hướng dẫn",
                    "Đã sao lưu save của bạn và xoá save.\nBấm Play để chơi như người mới.\n\nTest xong: menu Làng Cổ → Hướng dẫn: khôi phục save cũ sau khi test.", "OK");
            }
            else
            {
                File.Copy(backup, save, true);
                File.Delete(backup);
                string bak = Path.Combine(SaveDir, "langco_save.bak.json");
                if (File.Exists(bak)) File.Delete(bak); // bản dự phòng của lần test, không phải của bạn
                Debug.Log("[Hướng dẫn] Đã khôi phục save cũ của bạn.");
                EditorUtility.DisplayDialog("Khôi phục save", "Đã trả lại save cũ của bạn. Bấm Play để chơi tiếp làng của bạn.", "OK");
            }
        }

        [MenuItem("Làng Cổ/Hướng dẫn: chơi lại từ đầu (đang Play)", true)]
        [MenuItem("Làng Cổ/Hướng dẫn: bỏ qua - đánh dấu đã xong (đang Play)", true)]
        static bool PlayingOnly() => Application.isPlaying && TutorialManager.Instance != null;

        // ------------------------------------------------------------------

        static void Build(bool overwrite)
        {
            Directory.CreateDirectory(Dir + "/Steps");
            Directory.CreateDirectory(Dir + "/Tips");
            AssetDatabase.Refresh();

            var seq = AssetDatabase.LoadAssetAtPath<TutorialSequence>(SeqPath);
            if (seq == null)
            {
                seq = ScriptableObject.CreateInstance<TutorialSequence>();
                AssetDatabase.CreateAsset(seq, SeqPath);
            }
            EnsureGuide(seq);

            seq.steps.Clear();
            int n = 0;
            foreach (var d in Steps())
            {
                n++;
                string path = $"{Dir}/Steps/{n:00}_{d.id}.asset";
                var s = AssetDatabase.LoadAssetAtPath<TutorialStep>(path);
                bool fresh = s == null;
                if (fresh) { s = ScriptableObject.CreateInstance<TutorialStep>(); AssetDatabase.CreateAsset(s, path); }
                if (fresh || overwrite) { EditorUtility.CopySerialized(d, s); s.name = Path.GetFileNameWithoutExtension(path); EditorUtility.SetDirty(s); }
                seq.steps.Add(s);
                Object.DestroyImmediate(d);
            }
            seq.tips.Clear();
            foreach (var d in Tips())
            {
                string path = $"{Dir}/Tips/{d.id}.asset";
                var t = AssetDatabase.LoadAssetAtPath<TutorialTip>(path);
                bool fresh = t == null;
                if (fresh) { t = ScriptableObject.CreateInstance<TutorialTip>(); AssetDatabase.CreateAsset(t, path); }
                if (fresh || overwrite) { EditorUtility.CopySerialized(d, t); t.name = d.id; EditorUtility.SetDirty(t); }
                seq.tips.Add(t);
                Object.DestroyImmediate(d);
            }
            seq.version = DraftVersion;
            RemoveOrphans(seq);
            EditorUtility.SetDirty(seq);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Hướng dẫn] Kịch bản: {seq.steps.Count} bước, {seq.tips.Count} mẹo → {SeqPath}");
        }

        /// <summary>Xoá file bước / mẹo không còn trong kịch bản (đổi số thứ tự khi chèn bước).</summary>
        static void RemoveOrphans(TutorialSequence seq)
        {
            var keep = new HashSet<string>();
            foreach (var s in seq.steps) if (s != null) keep.Add(AssetDatabase.GetAssetPath(s));
            foreach (var t in seq.tips) if (t != null) keep.Add(AssetDatabase.GetAssetPath(t));
            foreach (var guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { Dir + "/Steps", Dir + "/Tips" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!keep.Contains(p)) AssetDatabase.DeleteAsset(p);
            }
        }

        /// <summary>Nút xanh dương / xanh lá (cùng kiểu nút giá shop): Sprite, viền 9-slice 30px hai bên.</summary>
        static void EnsureButtons()
        {
            foreach (var p in new[] { Dir + "/btn_blue.png", Dir + "/btn_green.png" })
            {
                var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                if (imp == null) continue;
                var border = new Vector4(30f, 0f, 30f, 0f);
                if (imp.textureType == TextureImporterType.Sprite && imp.spriteBorder == border) continue;
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.spriteBorder = border;
                imp.SaveAndReimport();
            }
        }

        /// <summary>Ảnh người hướng dẫn: nhập dạng Sprite rồi gắn vào kịch bản.</summary>
        static void EnsureGuide(TutorialSequence seq)
        {
            if (seq == null || seq.guideSprite != null) return;
            var imp = AssetImporter.GetAtPath(GuidePath) as TextureImporter;
            if (imp == null) return;
            if (imp.textureType != TextureImporterType.Sprite || imp.spriteImportMode != SpriteImportMode.Single)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.maxTextureSize = 1024;
                imp.SaveAndReimport();
            }
            seq.guideSprite = AssetDatabase.LoadAssetAtPath<Sprite>(GuidePath);
            EditorUtility.SetDirty(seq);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ bản nháp

        static TutorialStep S(string id, string text, TutorialDone done, TutorialTarget target = TutorialTarget.None, string param = null,
                              int amount = 0, bool block = true, DialogPlace dialog = DialogPlace.Bottom, TutorialNeeds needs = TutorialNeeds.Nothing,
                              string rewind = null, TutorialSkip skip = TutorialSkip.Never, string skipParam = null,
                              TutorialAction action = TutorialAction.None, bool checkpoint = false)
        {
            var s = ScriptableObject.CreateInstance<TutorialStep>();
            s.id = id; s.text = text; s.done = done; s.target = target; s.param = param; s.skipId = skipParam; s.amount = amount;
            s.blockInput = block; s.dialog = dialog; s.needs = needs; s.rewindTo = rewind; s.skip = skip;
            s.action = action; s.checkpoint = checkpoint;
            return s;
        }

        static IEnumerable<TutorialStep> Steps()
        {
            // --- mở đầu
            yield return S("chao", "Chào mừng bạn về Làng Cổ! Tôi là Trưởng thôn. Làng mình còn vắng vẻ lắm, bạn cùng tôi dựng lại làng nhé!",
                           TutorialDone.Tap, checkpoint: true);
            yield return S("keo_ban_do", "Dùng một ngón tay kéo để đi quanh làng, chụm hai ngón để phóng to, thu nhỏ. Bạn thử kéo bản đồ xem nào!",
                           TutorialDone.CameraMoved, block: false);

            // --- nhà đầu tiên
            const string sh1 = "mo_shop_nha";
            yield return S(sh1, "Làng cần có người ở. Bấm nút Xây dựng để mở cửa hàng công trình.",
                           TutorialDone.ShopOpened, TutorialTarget.HudBuild, skip: TutorialSkip.IfPlaced, skipParam: House, checkpoint: true);
            yield return S("tab_dan_cu", "Mục Dân cư có các ngôi nhà cho dân làng ở.",
                           TutorialDone.ShopCategory, TutorialTarget.ShopTab, "DanCu", needs: TutorialNeeds.Shop, rewind: sh1,
                           skip: TutorialSkip.IfPlaced, skipParam: House);
            yield return S("chon_nha", "Chọn ngôi nhà tranh Sân phơi này.",
                           TutorialDone.BuyPopupOpened, TutorialTarget.ShopCard, House, needs: TutorialNeeds.Shop, rewind: sh1, skip: TutorialSkip.IfPlaced);
            yield return S("mua_nha", "Bấm nút giá để mua. Căn nhà đầu tiên tôi tặng bạn, không mất xu đâu!",
                           TutorialDone.PlacementStarted, TutorialTarget.BuyButton, House, needs: TutorialNeeds.BuyPopup, rewind: sh1,
                           skip: TutorialSkip.IfPlaced, action: TutorialAction.FreeNextBuilding);
            yield return S("dat_nha", "Kéo ngôi nhà tới chỗ bạn thích, nút Xoay để đổi hướng. Nhà ngả đỏ là chỗ đó không đặt được. Ưng rồi thì bấm nút dấu tích.",
                           TutorialDone.Placed, TutorialTarget.PlaceConfirm, House, block: false, dialog: DialogPlace.Top,
                           needs: TutorialNeeds.Placing, rewind: sh1, skip: TutorialSkip.IfPlaced);
            yield return S("tang_toc_nha", "Thợ xây đang dựng nhà. Mỗi công trình đang xây cần 1 thợ. Chạm vào đồng hồ để tăng tốc.",
                           TutorialDone.SpeedUpOpened, TutorialTarget.BuildTimer, House, skip: TutorialSkip.IfBuilt, checkpoint: true);
            yield return S("mien_phi_nha", "Còn dưới 5 phút nên được tăng tốc miễn phí. Bấm nút Miễn phí nhé! (Lâu hơn thì trả nén vàng.)",
                           TutorialDone.Built, TutorialTarget.SpeedUpButton, House, needs: TutorialNeeds.SpeedPopup, rewind: "tang_toc_nha",
                           skip: TutorialSkip.IfBuilt);
            yield return S("sao_level", "Xây xong được sao kinh nghiệm! Đủ sao thì lên cấp, mở khoá thêm nhiều công trình mới. Bấm vào ngôi sao để xem tiến trình.",
                           TutorialDone.LevelProgressOpened, TutorialTarget.HudLevel);
            {
                var lp = S("xem_tien_trinh", "Đây là tiến trình: mỗi cấp mở thêm công trình mới, xây đủ công trình của cấp sẽ được nhận thưởng. Xem xong thì bấm nút đóng.",
                           TutorialDone.LevelProgressClosed, TutorialTarget.LevelProgressClose, block: false, needs: TutorialNeeds.Nothing);
                lp.noDim = true; // để nhìn rõ popup tiến trình
                yield return lp;
            }

            // --- làm đường
            const string rd = "mo_lam_duong";
            yield return S(rd, "Sạp hàng phải đặt trên đường. Bấm nút này để làm đường.",
                           TutorialDone.RoadBarOpened, TutorialTarget.HudLand, skip: TutorialSkip.IfPlaced, skipParam: Stall, checkpoint: true);
            yield return S("chon_duong_rom", "Chọn Đường rơm.",
                           TutorialDone.RoadSelected, TutorialTarget.RoadOption, Stall, amount: 0, needs: TutorialNeeds.RoadBar, rewind: rd,
                           skip: TutorialSkip.IfPlaced, dialog: DialogPlace.Top);
            yield return S("trai_duong", "Chạm hoặc kéo ngón tay qua các ô đất để trải đường. Trải ít nhất 6 ô liền nhau nhé!",
                           TutorialDone.RoadCells, TutorialTarget.None, Stall, amount: 6, block: false, dialog: DialogPlace.Top,
                           needs: TutorialNeeds.RoadBar, rewind: rd, skip: TutorialSkip.IfPlaced);
            yield return S("xong_duong", "Đẹp lắm! Bấm nút dấu tích để làm xong đường.",
                           TutorialDone.RoadConfirmed, TutorialTarget.RoadConfirm, Stall, needs: TutorialNeeds.RoadBar, rewind: rd,
                           skip: TutorialSkip.IfPlaced, dialog: DialogPlace.Top);

            // --- sạp hàng
            const string sh2 = "mo_shop_sap";
            yield return S(sh2, "Giờ dựng một sạp hàng để kiếm xu. Mở cửa hàng nào!",
                           TutorialDone.ShopOpened, TutorialTarget.HudBuild, Stall, skip: TutorialSkip.IfPlaced, checkpoint: true);
            yield return S("tab_thuong_mai", "Chọn mục Thương mại.",
                           TutorialDone.ShopCategory, TutorialTarget.ShopTab, "ThuongMai", needs: TutorialNeeds.Shop, rewind: sh2, skip: TutorialSkip.IfPlaced, skipParam: Stall);
            yield return S("chon_sap", "Chọn Sạp rau tươi.",
                           TutorialDone.BuyPopupOpened, TutorialTarget.ShopCard, Stall, needs: TutorialNeeds.Shop, rewind: sh2, skip: TutorialSkip.IfPlaced);
            yield return S("mua_sap", "Sạp này tôi cũng tặng bạn. Bấm mua nhé!",
                           TutorialDone.PlacementStarted, TutorialTarget.BuyButton, Stall, needs: TutorialNeeds.BuyPopup, rewind: sh2,
                           skip: TutorialSkip.IfPlaced, action: TutorialAction.FreeNextBuilding);
            yield return S("dat_sap", "Kéo sạp lên đoạn đường vừa làm (sạp phải nằm trọn trên đường) rồi bấm nút dấu tích.",
                           TutorialDone.Placed, TutorialTarget.PlaceConfirm, Stall, block: false, dialog: DialogPlace.Top,
                           needs: TutorialNeeds.Placing, rewind: sh2, skip: TutorialSkip.IfPlaced);
            yield return S("tang_toc_sap", "Chạm vào đồng hồ trên sạp để tăng tốc.",
                           TutorialDone.SpeedUpOpened, TutorialTarget.BuildTimer, Stall, skip: TutorialSkip.IfBuilt, checkpoint: true);
            yield return S("mien_phi_sap", "Bấm Miễn phí để sạp xây xong ngay.",
                           TutorialDone.Built, TutorialTarget.SpeedUpButton, Stall, needs: TutorialNeeds.SpeedPopup, rewind: "tang_toc_sap",
                           skip: TutorialSkip.IfBuilt);
            yield return S("thu_tien", "Sạp đã có lời! Khi túi xu hiện trên sạp, chạm vào để thu tiền.",
                           TutorialDone.Collected, TutorialTarget.Harvest, Stall, action: TutorialAction.ProfitNow);

            // --- nhiệm vụ hằng ngày
            const string dq = "mo_nhiem_vu";
            yield return S(dq, "Mỗi ngày làng có 3 nhiệm vụ mới. Bấm vào cuốn lịch để xem.",
                           TutorialDone.DailyOpened, TutorialTarget.HudCalendar, checkpoint: true);
            yield return S("giai_thich_nhiem_vu", "Làm xong nhiệm vụ để nhận xẻng. Gom đủ xẻng sẽ đổi được công trình vàng quý hiếm! Nhiệm vụ làm mới lúc 0 giờ mỗi ngày.",
                           TutorialDone.Tap, needs: TutorialNeeds.Daily, rewind: dq);
            yield return S("dong_nhiem_vu", "Bấm nút đóng để quay lại làng.",
                           TutorialDone.DailyClosed, TutorialTarget.DailyClose);

            // --- thành tích
            const string ach = "mo_thanh_tich";
            yield return S(ach, "Còn đây là Thành tích: các thử thách lớn trên đường xây làng. Bấm vào chiếc cúp để xem.",
                           TutorialDone.AchievementOpened, TutorialTarget.HudMedal, checkpoint: true);
            yield return S("giai_thich_thanh_tich", "Thử thách nào làm xong sẽ sáng lên, bấm Nhận để lấy xu và nén vàng.",
                           TutorialDone.Tap, needs: TutorialNeeds.Achievement, rewind: ach);
            yield return S("dong_thanh_tich", "Bấm nút đóng nhé.",
                           TutorialDone.AchievementClosed, TutorialTarget.AchievementClose);

            // --- kết thúc
            yield return S("ket_thuc", "Bạn học xong rồi! Tôi tặng bạn {coins} xu và {gold} nén vàng. Cứ xây làng thật đẹp nhé, muốn xem lại thì vào Cài đặt.",
                           TutorialDone.Tap, checkpoint: true);
        }

        static TutorialTip T(string id, string text, TipTrigger trigger, string param = null, int amount = 0,
                             TutorialTarget target = TutorialTarget.None, DialogPlace dialog = DialogPlace.Bottom)
        {
            var t = ScriptableObject.CreateInstance<TutorialTip>();
            t.id = id; t.text = text; t.trigger = trigger; t.param = param; t.amount = amount; t.target = target; t.dialog = dialog;
            return t;
        }

        static IEnumerable<TutorialTip> Tips()
        {
            yield return T("meo_nang_cap", "Chạm vào công trình đã xây để nâng cấp (thêm dân, thêm lời), dời chỗ hoặc cất vào Kho.",
                           TipTrigger.UpgradePopupOpened);
            yield return T("meo_len_cap", "Lên cấp rồi! Bấm vào cuốn sách để xem công trình mới mở và phần thưởng khi xây đủ.",
                           TipTrigger.LevelAtLeast, amount: 2, target: TutorialTarget.HudCollection);
            yield return T("meo_kho", "Kho đang có công trình chờ bạn! Bấm vào chiếc hộp để lấy ra đặt lên làng.",
                           TipTrigger.StorageHasItem, target: TutorialTarget.HudStorage);
            yield return T("meo_mo_dat", "Đất chật rồi? Chạm vào cột biển ở khu đất bên cạnh để mua thêm đất mà xây.",
                           TipTrigger.LevelAtLeast, amount: 3);
            yield return T("meo_ruong", "Ruộng lúa lớn dần theo thời gian. Lúa chín thì chạm vào ruộng để thu hoạch.",
                           TipTrigger.PlacedIdPrefix, param: "ruong");
            yield return T("meo_het_luot", "Bạn đã dùng hết lượt mua nhà bằng xu ở cấp này. Nhà dân cư giờ tính bằng nén vàng, lên cấp sẽ có lượt mới.",
                           TipTrigger.HouseQuotaEmpty, target: TutorialTarget.HudBuild);
            yield return T("meo_xeng", "Bạn có xẻng rồi! Gom đủ xẻng trong Nhiệm vụ hằng ngày để đổi công trình vàng.",
                           TipTrigger.HasShovels, target: TutorialTarget.HudCalendar);
            yield return T("meo_nen_vang", "Sắp hết nén vàng? Bấm vào giỏ hàng để mua thêm.",
                           TipTrigger.GoldBelow, amount: 5, target: TutorialTarget.HudShop);
        }
    }
}
