using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.UI
{
    /// <summary>
    /// Dân làng đi lại trên sân màn Menu (ảnh trong Resources/Menu/People, cắt từ Art/Nhanvat/"Nhân vật.png").
    /// Lưới chéo các điểm đất trống (Resources/Menu/menu_walk.txt, tách tự động theo màu nền đất của bg_village):
    /// người chỉ đi xuống-trái / xuống-phải (luôn tiến về phía trước theo đúng hướng mặt), tới ngã thì đi thẳng
    /// hoặc rẽ, hết đường thì mờ dần, người khác bước ra từ đầu đường. Bước nhún khớp nhịp nhạc.
    /// Toạ độ theo ảnh nền thu nhỏ rộng 1600 px (cao 743,6), giống MenuBackgroundFx.
    /// </summary>
    public class MenuWalkers : MonoBehaviour
    {
        const float RefW = 1600f, RefH = 743.6f;

        [Tooltip("Số người đi lại cùng lúc (06/12: 8 → 13, ảnh nền đã xoá người đứng sẵn)")] public int count = 13;
        [Tooltip("Chiều cao người (px trên ảnh 1600). Đo theo nhà tranh: cổng rào ≈ 0,85 người")] public float height = 36f;
        [Tooltip("Tốc độ đi (ô lưới / giây; 1 ô ≈ 15,6 px)")] public Vector2 speedRange = new Vector2(0.85f, 1.15f);
        [Tooltip("Ảnh nhân vật quay mặt sang phải? Cả 11 nhân vật hiện tại quay sang TRÁI")] public bool spriteFacesRight = false;
        [Tooltip("Nhịp nhạc: mỗi nhịp 1 bước")] public float bpm = 100f;
        [Tooltip("Độ nhún mỗi bước (px trên ảnh 1600)")] public float bob = 1.4f;
        [Tooltip("Độ nghiêng lắc lư khi bước (độ)")] public float sway = 4f;
        [Tooltip("Thời gian hiện ra / mờ đi (giây)")] public float fade = 0.6f;

        class Walker
        {
            public RectTransform rt, body;
            public Image img, shadow;
            public Vector2Int cell;
            public int dir = -1;
            public float t, speed, phase, aspect, alpha, wait;
            public bool leaving;
        }

        float step = 7f, ox = 820f, oy = 410f;
        readonly HashSet<long> walk = new HashSet<long>();
        readonly List<Vector2Int> cells = new List<Vector2Int>(), entrances = new List<Vector2Int>();
        readonly List<Walker> walkers = new List<Walker>();
        Sprite[] sprites;
        RectTransform area;
        static Sprite shadowSprite;

        static long Key(int p, int q) => ((long)p << 32) ^ (uint)q;
        bool Walkable(int p, int q) => walk.Contains(Key(p, q));
        Vector2 Pos(Vector2 c) => new Vector2(ox + 2f * step * (c.x - c.y), oy + step * (c.x + c.y));

        void Start()
        {
            sprites = Resources.LoadAll<Sprite>("Menu/People");
            var data = Resources.Load<TextAsset>("Menu/menu_walk");
            if (sprites == null || sprites.Length == 0 || data == null) { enabled = false; return; }
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var line in data.text.Split('\n'))
            {
                var s = line.Trim().Split(' ');
                if (s.Length == 4 && s[0] == "lattice")
                { step = float.Parse(s[1], ci); ox = float.Parse(s[2], ci); oy = float.Parse(s[3], ci); }
                else if (s.Length == 2 && int.TryParse(s[0], out int p) && int.TryParse(s[1], out int q))
                { walk.Add(Key(p, q)); cells.Add(new Vector2Int(p, q)); }
            }
            foreach (var c in cells)
                if (StreetWalk.IsEntrance(Walkable, c) && StreetWalk.HasRun(Walkable, c, 4)) entrances.Add(c);

            area = new GameObject("Walkers", typeof(RectTransform)).GetComponent<RectTransform>();
            area.SetParent(transform, false);
            area.anchorMin = Vector2.zero; area.anchorMax = Vector2.one; area.offsetMin = area.offsetMax = Vector2.zero;

            for (int i = 0; i < count; i++)
            {
                var w = NewWalker();
                Spawn(w, anywhere: true); // lúc mở màn: rải đều trên sân
                w.alpha = 1f;
            }
        }

        Walker NewWalker()
        {
            var w = new Walker();
            w.rt = new GameObject("Nguoi", typeof(RectTransform)).GetComponent<RectTransform>();
            w.rt.SetParent(area, false);
            w.rt.pivot = new Vector2(0.5f, 0f);

            w.shadow = new GameObject("Shadow", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            w.shadow.rectTransform.SetParent(w.rt, false);
            w.shadow.sprite = Shadow(); w.shadow.raycastTarget = false;
            w.shadow.rectTransform.anchorMin = new Vector2(0.05f, -0.04f); w.shadow.rectTransform.anchorMax = new Vector2(0.95f, 0.07f);
            w.shadow.rectTransform.offsetMin = w.shadow.rectTransform.offsetMax = Vector2.zero;

            w.img = new GameObject("Body", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            w.body = w.img.rectTransform;
            w.body.SetParent(w.rt, false);
            w.body.anchorMin = Vector2.zero; w.body.anchorMax = Vector2.one; w.body.offsetMin = w.body.offsetMax = Vector2.zero;
            w.body.pivot = new Vector2(0.5f, 0f);
            w.img.raycastTarget = false; w.img.preserveAspect = true;
            walkers.Add(w);
            return w;
        }

        /// <summary>Đặt người vào đầu đường (lúc mở màn: chỗ bất kỳ còn đường dài phía trước), nhân vật khác người đang đi.</summary>
        void Spawn(Walker w, bool anywhere)
        {
            var pool = !anywhere && entrances.Count > 0 && Random.value < 0.8f ? entrances : cells;
            w.dir = -1;
            for (int tries = 0; tries < 40; tries++)
            {
                var c = pool[Random.Range(0, pool.Count)];
                if (!StreetWalk.HasRun(Walkable, c, 4)) continue;
                if (walkers.Exists(o => o != w && o.alpha > 0f && (o.cell - c).sqrMagnitude < 9)) continue; // không chồng lên người khác
                w.cell = c;
                w.dir = StreetWalk.FirstDir(Walkable, c);
                break;
            }
            var used = new HashSet<Sprite>();
            foreach (var o in walkers) if (o != w && o.img.sprite != null) used.Add(o.img.sprite);
            Sprite pick;
            int guard = 0;
            do pick = sprites[Random.Range(0, sprites.Length)]; while (used.Contains(pick) && ++guard < 30);
            w.img.sprite = pick;
            w.aspect = pick.rect.width / pick.rect.height;
            w.t = 0f;
            w.speed = Random.Range(speedRange.x, speedRange.y);
            w.phase = Random.value;
            w.leaving = false;
            w.alpha = 0f;
            w.wait = 0f;
        }

        void Update()
        {
            if (area == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            float t0 = AudioManager.MusicTime;
            float beats = (t0 >= 0f ? t0 : Time.unscaledTime) * bpm / 60f;
            float hPx = area.rect.height * height / RefH;

            foreach (var w in walkers)
            {
                if (w.wait > 0f) { w.wait -= dt; if (w.wait <= 0f) Spawn(w, anywhere: false); else continue; }

                if (w.leaving)
                {
                    w.alpha -= dt / fade;
                    if (w.alpha <= 0f) { w.alpha = 0f; w.wait = Random.Range(0.3f, 2f); }
                }
                else
                {
                    w.alpha = Mathf.Min(1f, w.alpha + dt / fade);
                    if (w.dir < 0) w.leaving = true;
                    else
                    {
                        w.t += w.speed * dt;
                        while (w.t >= 1f && !w.leaving)
                        {
                            w.t -= 1f;
                            w.cell += StreetWalk.Dirs[w.dir];
                            int nd = StreetWalk.Next(Walkable, w.cell, w.dir);
                            if (nd < 0) { w.leaving = true; w.t = 0f; } // hết đường: dừng lại rồi mờ đi
                            else w.dir = nd;                              // đi thẳng hoặc rẽ, không bao giờ quay đầu
                        }
                    }
                }

                Vector2 c = w.cell;
                if (!w.leaving && w.dir >= 0) c += (Vector2)StreetWalk.Dirs[w.dir] * w.t;
                var pos = Pos(c);
                w.rt.anchorMin = w.rt.anchorMax = new Vector2(pos.x / RefW, 1f - pos.y / RefH);
                w.rt.anchoredPosition = Vector2.zero;
                w.rt.sizeDelta = new Vector2(hPx * w.aspect, hPx);
                // dir 0 = xuống-phải, dir 1 = xuống-trái; ảnh quay mặt trái nên đi xuống-phải thì lật
                bool goingRight = w.dir == 0;
                w.rt.localScale = new Vector3(goingRight == spriteFacesRight ? 1f : -1f, 1f, 1f);

                bool walking = !w.leaving && w.dir >= 0;
                float s = (beats + w.phase) * Mathf.PI;
                w.body.anchoredPosition = new Vector2(0f, walking ? Mathf.Abs(Mathf.Sin(s)) * bob * area.rect.height / RefH : 0f);
                w.body.localEulerAngles = new Vector3(0f, 0f, walking ? Mathf.Sin(s) * sway : 0f);
                w.img.color = new Color(1f, 1f, 1f, w.alpha);
                w.shadow.color = new Color(0.2f, 0.1f, 0.05f, 0.28f * w.alpha);
            }

            // Người ở thấp hơn trên màn (gần hơn) vẽ sau
            walkers.Sort((a, b) => Depth(a).CompareTo(Depth(b)));
            for (int i = 0; i < walkers.Count; i++) walkers[i].rt.SetSiblingIndex(i);
        }

        float Depth(Walker w) => w.cell.x + w.cell.y + (w.dir >= 0 && !w.leaving ? w.t : 0f);

        /// <summary>Bóng mềm hình elip dưới chân (vẽ bằng code).</summary>
        public static Sprite Shadow()
        {
            if (shadowSprite != null) return shadowSprite;
            const int w = 64, h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f - w * 0.5f) / (w * 0.5f), dy = (y + 0.5f - h * 0.5f) / (h * 0.5f);
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - r) * Mathf.Clamp01(1f - r) * 1.6f);
            }
            tex.SetPixels(px); tex.Apply(false, true);
            return shadowSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
