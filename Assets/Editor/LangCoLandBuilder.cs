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
    /// Mở rộng đất + bong bóng thu lợi nhuận.
    /// Ảnh cắt từ Assets/UI/Shop/Shopchounity/POPUP MỞ RỘNG ĐẤT UNITY.png -> Sprites/MoDat
    /// (sign_pole/sign_head = cột dấu + tách thân/biển, bubble_base + bubble_coin = bong bóng xu, land_block = ảnh lô đất).
    /// Bố cục popup đo từ "Popup mở rộng đất (xem trước).png"; khung/tiêu đề/nút đóng/nút giá dùng lại ảnh popup mua.
    /// Map: ArtSource/map_bg.png nay có MỌI khu sáng; khu mua được / khoá do ZoneMap nhân tối (shader ZoneMultiply).
    /// </summary>
    public static partial class LangCoSceneBuilder
    {
        static LandPopup lastLandPopup;
        static long[] landCoinPrices = new long[0];

        class LandSprites { public Sprite pole, head, bubble, bubbleCoin, block; }

        /// <summary>Gọi trong lúc import (PrepareShopAssets) và lúc dựng (chỉ đọc).</summary>
        static LandSprites LoadLandSprites()
        {
            var l = new LandSprites
            {
                pole = WorldPivotSprite("MoDat/sign_pole", 0.5f, -1f), // chốt ở đáy (chân cột chạm đất)
                head = WorldPivotSprite("MoDat/sign_head", 0.5f, 0.5f),
                bubble = ShopSprite("MoDat/bubble_base"),
                bubbleCoin = ShopSprite("MoDat/bubble_coin"),
                block = ShopSprite("MoDat/land_block"),
            };
            return l;
        }

        /// <summary>Ảnh đặt trên map với chốt riêng. pivotY &lt; 0 = sát đáy ảnh (bỏ lề 6px của dao cắt).</summary>
        static Sprite WorldPivotSprite(string rel, float pivotX, float pivotY)
        {
            string path = $"{ShopArtRoot}/{rel}.png";
            if (!File.Exists(path)) { if (shopImportMode) ShopMissing.Add(rel); return null; }
            if (!shopImportMode) return AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (AssetImporter.GetAtPath(path) == null) AssetDatabase.ImportAsset(path);
            ConfigureTexture(path, false, false);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.GetSourceTextureWidthAndHeight(out _, out int h);
            var st = new TextureImporterSettings();
            ti.ReadTextureSettings(st);
            st.spriteAlignment = (int)SpriteAlignment.Custom;
            st.spritePivot = new Vector2(pivotX, pivotY < 0f ? 6f / Mathf.Max(1, h) : pivotY);
            ti.SetTextureSettings(st);
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>Đọc giá từng khu (tab "Khu đất": ID LAND_xx, "Giá (tiền đồng)").</summary>
        static void PrepareLandData()
        {
            string path = EconomyXlsx.Find();
            if (path == null) return;
            try
            {
                var book = EconomyXlsx.Read(path);
                List<Dictionary<string, string>> rows = null;
                foreach (var kv in book) if (EconomyXlsx.Key(kv.Key) == EconomyXlsx.Key("Khu đất")) rows = kv.Value;
                if (rows == null) { Debug.LogWarning("[Đất] Excel thiếu tab \"Khu đất\""); return; }
                var prices = new SortedDictionary<int, long>();
                foreach (var r in rows)
                {
                    if (!r.TryGetValue("ID", out var id) || !id.StartsWith("LAND_")) continue;
                    if (int.TryParse(id.Substring(5), out int z)) prices[z] = (long)EconomyXlsx.Num(r, "Giá (tiền đồng)");
                }
                int max = 0; foreach (var k in prices.Keys) max = Mathf.Max(max, k + 1);
                landCoinPrices = new long[max];
                foreach (var kv in prices) landCoinPrices[kv.Key] = kv.Value;
                Debug.Log($"[Đất] Nạp giá {prices.Count} khu đất từ {Path.GetFileName(path)}");
            }
            catch (System.Exception e) { Debug.LogError($"[Đất] Không đọc được {path}: {e.Message}"); }
        }

        // ---------------------------------------------------------------------

        /// <summary>Popup "Mở rộng" (dựng cùng shop để dùng chung ảnh khung / nút).</summary>
        static LandPopup BuildLandPopup(RectTransform safe, ShopSprites a)
        {
            var l = LoadLandSprites();
            var root = Stretch(UI("LandPopup", safe));
            var p = root.gameObject.AddComponent<LandPopup>();
            p.anim = Popup(root, out var window);
            window.anchorMin = window.anchorMax = new Vector2(0.5f, 0.5f);
            window.anchoredPosition = new Vector2(0f, 0f);
            window.sizeDelta = new Vector2(825f, 570f);
            var frame = SlicedImage(Stretch(UI("Frame", window)), a.themes[0].frameSmall, 1f, Hex("#F7E6C4"));
            frame.color = Color.white;
            frame.raycastTarget = true;

            var title = UI("Title", window);
            title.anchorMin = new Vector2(0f, 1f);
            title.anchorMax = new Vector2(1f, 1f);
            title.anchoredPosition = new Vector2(0f, -38f);
            title.sizeDelta = new Vector2(-260f, 60f);
            BigTitle(title, "Mở rộng", 48);

            p.closeButton = CloseButton(window, a.close, new Vector2(-67f, -43f), 62f);

            var box = UI("Box", window);
            Stretch(box);
            box.offsetMin = new Vector2(16f, 13f);
            box.offsetMax = new Vector2(-16f, -110f);
            SlicedImage(box, a.buyBox, 1f, Hex("#FFF8EA"));

            var img = PlaceTopLeft(UI("Land", window), Vector2.zero, SizeForWidth(l.block, 200f, 864f / 651f));
            img.anchorMin = img.anchorMax = new Vector2(0.5f, 1f);
            img.pivot = new Vector2(0.5f, 0.5f);
            img.anchoredPosition = new Vector2(0f, -226f);
            AddImage(img, l.block, Hex("#7ACC4A")).preserveAspect = true;

            var q = UI("Question", window);
            q.anchorMin = q.anchorMax = new Vector2(0.5f, 1f);
            q.anchoredPosition = new Vector2(0f, -397f);
            q.sizeDelta = new Vector2(700f, 60f);
            p.question = DarkText(q, "Mua lô đất này?", 40, TextAnchor.MiddleCenter, ShopDark);

            // 2 nút giá: tâm cách giữa ±176, tâm cao 492 từ mép trên (PriceButton đặt ở y = -98 trong khung chứa)
            var btns = UI("Buttons", window);
            btns.anchorMin = btns.anchorMax = btns.pivot = new Vector2(0f, 1f);
            btns.anchoredPosition = new Vector2(0f, -394f);
            btns.sizeDelta = new Vector2(825f, 0f);
            p.goldButton = PriceButton(btns, "GoldButton", 412.5f - 176f, a.btnYellow, Hex("#F5C033"), a.icons.ingot, 62f, false, out p.goldPriceText);
            p.coinButton = PriceButton(btns, "CoinButton", 412.5f + 176f, a.btnGreen, Hex("#6DAA3A"), a.icons.coin, 50f, true, out p.coinPriceText);

            root.SetAsLastSibling();
            root.gameObject.SetActive(false);
            return p;
        }

        /// <summary>Lớp khu đất (ZoneMap, nhân tối khu chưa mở) + LandManager (cột dấu +, mua đất).</summary>
        static void BuildLand(GameHud hud, RoadLayer roads)
        {
            var l = LoadLandSprites();
            var zgo = new GameObject("Zones"); // gốc toạ độ trùng map
            var zm = zgo.AddComponent<ZoneMap>();
            zm.data = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Resources/land_zones.txt");
            zm.multiplyShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/ZoneMultiply.shader");
            zm.sortingOrder = -90; // trên map (-100) + đường (-95), dưới công trình

            var lgo = new GameObject("Land");
            var lm = lgo.AddComponent<LandManager>();
            lm.zones = zm;
            lm.roads = roads;
            lm.hud = hud;
            lm.popup = lastLandPopup;
            lm.buildings = Object.FindFirstObjectByType<BuildingLayer>();
            lm.signPole = l.pole;
            lm.signHead = l.head;
            lm.coinPrices = landCoinPrices;
            var unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitSpriteMaterial);
            if (unlit) lm.spriteMaterial = unlit;
        }

        /// <summary>Bong bóng xu (thu lợi nhuận): nền + đồng xu; chốt ở đỉnh đuôi để chạm nóc công trình.</summary>
        static RectTransform BuildProfitBubble(RectTransform safe)
        {
            var l = LoadLandSprites();
            var rt = UI("ProfitBubbleTemplate", safe);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = SizeForWidth(l.bubble, 128f, 748f / 800f);
            var img = AddImage(rt, l.bubble, Hex("#FFF6E8"));
            img.raycastTarget = true;
            var coin = UI("Coin", rt);
            coin.anchorMin = coin.anchorMax = new Vector2(0.5f, 0.56f); // tâm đồng xu trong bong bóng (theo bản gộp)
            coin.sizeDelta = new Vector2(68f, 68f);
            AddImage(coin, l.bubbleCoin, Hex("#8B5A2B")).preserveAspect = true;
            rt.gameObject.AddComponent<Button>().targetGraphic = img;
            rt.gameObject.AddComponent<LangCo.UI.ButtonBounce>();
            rt.SetAsFirstSibling();
            rt.gameObject.SetActive(false);
            return rt;
        }
    }
}
