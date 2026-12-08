using System.Collections.Generic;
using UnityEngine;

namespace LangCo.Gameplay
{
    /// <summary>
    /// Dân làng đi trên ĐƯỜNG người chơi lát: chỉ đường rơm, gạch, đất (không đi trên suối, không đi chỗ chưa có đường,
    /// không đi xuyên công trình đặt trên đường). Đi theo lưới ô: +a = xuống-trái, +b = xuống-phải — luôn tiến về
    /// phía trước theo đúng hướng mặt của art, tới ngã thì đi thẳng hoặc rẽ trái/phải, không quay đầu. Hết đường
    /// thì mờ dần (vào nhà), người khác bước ra từ đầu đường. Số người tăng theo số ô đường.
    /// Art: Resources/Menu/People (cùng bộ nhân vật với màn Menu), tỉ lệ theo nhà tranh (người ≈ 0,4 bề ngang ô).
    /// </summary>
    public class RoadWalkers : MonoBehaviour
    {
        static readonly string[] WalkStyles = { "rom", "gach", "dat", "cau_tre", "bo_dat" }; // cầu tre + bờ đất bắc qua suối: đi qua được

        public RoadLayer roads;
        [Tooltip("Chiều cao người so với bề ngang 1 ô (nhà tranh 2x2: cổng rào ≈ 0,33 ô → người ≈ 0,39 ô)")]
        public float heightInCells = 0.39f;
        [Tooltip("Số ô đường cho mỗi người")] public int cellsPerWalker = 8;
        [Tooltip("Tối đa số người cùng lúc")] public int maxWalkers = 24;
        [Tooltip("Tốc độ đi (ô / giây)")] public Vector2 speedRange = new Vector2(0.45f, 0.65f);
        [Tooltip("Ảnh nhân vật quay mặt sang phải? Cả 11 nhân vật hiện tại quay sang TRÁI")] public bool spriteFacesRight = false;
        public float bpm = 100f;
        [Tooltip("Độ nhún mỗi bước (phần chiều cao người)")] public float bob = 0.04f;
        [Tooltip("Độ nghiêng lắc lư khi bước (độ)")] public float sway = 4f;
        public float fade = 0.6f;

        class Walker
        {
            public Transform root, body;
            public SpriteRenderer sr, shadow;
            public Vector2Int cell;
            public int dir = -1;
            public float t, speed, phase, alpha, wait;
            public bool leaving, active, retire;
        }

        readonly List<Walker> walkers = new List<Walker>();
        readonly List<Vector2Int> roadCells = new List<Vector2Int>();
        Sprite[] sprites;
        Material mat;
        Sprite shadowSprite;
        float rescan;

        void Start()
        {
            if (roads == null) roads = FindFirstObjectByType<RoadLayer>();
            sprites = Resources.LoadAll<Sprite>("Menu/People");
            if (roads == null || sprites == null || sprites.Length == 0) { enabled = false; return; }
            var bl = FindFirstObjectByType<BuildingLayer>();
            mat = bl != null && bl.spriteMaterial != null ? bl.spriteMaterial : new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            shadowSprite = UI.MenuWalkers.Shadow();
            roads.CellChanged += (a, b, o, n) => rescan = Mathf.Min(rescan, 0.3f);
        }

        bool Walkable(int a, int b)
        {
            int type = roads.GetCell(a, b);
            if (type == 0) return false;
            if (roads.cellLocked != null && roads.cellLocked(a, b)) return false; // có sạp / cây đặt trên đường
            string s = roads.StyleName(type);
            return System.Array.IndexOf(WalkStyles, s) >= 0;
        }

        void Rescan()
        {
            roadCells.Clear();
            for (int a = 0; a < RoadLayer.GridSize; a++)
            for (int b = 0; b < RoadLayer.GridSize; b++)
                if (roads.GetCell(a, b) != 0 && Walkable(a, b)) roadCells.Add(new Vector2Int(a, b));

            // Có đường dài ít nhất 2 bước mới có người (1–2 ô lẻ thì không ai đứng giữa đường)
            int wanted = 0;
            if (roadCells.Count >= 3) wanted = Mathf.Clamp(Mathf.CeilToInt(roadCells.Count / (float)cellsPerWalker), 1, maxWalkers);
            while (walkers.Count < wanted) walkers.Add(NewWalker());
            int active = 0;
            foreach (var w in walkers)
            {
                if (active < wanted) { w.retire = false; if (!w.active) { w.active = true; w.wait = Random.Range(0.1f, 1.5f); } active++; }
                else if (w.active) { w.retire = true; if (w.alpha > 0f) w.leaving = true; else { w.active = false; w.root.gameObject.SetActive(false); } } // bớt người: mờ đi
            }
        }

        /// <summary>
        /// Giúp dân làng — Kéo dân (KD, 08/12): người chơi giữ ngón tay lên 1 dân làng đang đi dạo trên đường →
        /// lấy người đó ra (ẩn ngay; một lúc sau người khác bước ra). Trả về ảnh + vị trí (ô lưới, tâm ô = +0,5).
        /// </summary>
        public bool TakeAt(Vector3 world, out Sprite sprite, out Vector2 grid)
        {
            sprite = null; grid = default;
            Walker best = null; float bestD = float.MaxValue;
            float pad = roads != null ? roads.CellWidth * 0.12f : 0.1f;
            foreach (var w in walkers)
            {
                if (!w.active || w.dir < 0 || w.leaving || w.alpha < 0.5f || !w.root.gameObject.activeSelf || w.sr.sprite == null) continue;
                var bnd = w.sr.bounds;
                if (world.x < bnd.min.x - pad || world.x > bnd.max.x + pad || world.y < bnd.min.y - pad || world.y > bnd.max.y + pad) continue;
                float d = ((Vector2)(world - bnd.center)).sqrMagnitude;
                if (d < bestD) { bestD = d; best = w; }
            }
            if (best == null) return false;
            sprite = best.sr.sprite;
            Vector2 c = best.cell;
            if (best.dir >= 0) c += (Vector2)StreetWalk.Dirs[best.dir] * best.t;
            grid = c + new Vector2(0.5f, 0.5f);
            best.alpha = 0f; best.leaving = false; best.dir = -1;
            best.root.gameObject.SetActive(false);
            best.wait = Random.Range(3f, 6f);
            return true;
        }

        Walker NewWalker()
        {
            var w = new Walker();
            w.root = new GameObject("Nguoi").transform;
            w.root.SetParent(transform, false);
            w.body = new GameObject("Body").transform;
            w.body.SetParent(w.root, false);
            var spr = new GameObject("Sprite").transform; // con của Body: Body xoay quanh bàn chân
            spr.SetParent(w.body, false);
            w.sr = spr.gameObject.AddComponent<SpriteRenderer>();
            w.sr.sharedMaterial = mat;
            var sh = new GameObject("Shadow").transform;
            sh.SetParent(w.root, false);
            w.shadow = sh.gameObject.AddComponent<SpriteRenderer>();
            w.shadow.sprite = shadowSprite; w.shadow.sharedMaterial = mat;
            w.root.gameObject.SetActive(false);
            return w;
        }

        void Spawn(Walker w)
        {
            w.dir = -1;
            if (roadCells.Count == 0) return;
            for (int tries = 0; tries < 50; tries++)
            {
                var c = roadCells[Random.Range(0, roadCells.Count)];
                // ưu tiên đầu đường (bước ra từ nhà / từ mép đường), đường còn dài phía trước
                if (tries < 30 && !StreetWalk.IsEntrance(Walkable, c)) continue;
                if (!StreetWalk.HasRun(Walkable, c, tries < 40 ? 2 : 1)) continue;
                if (walkers.Exists(o => o != w && o.active && o.alpha > 0f && o.cell == c)) continue;
                w.cell = c;
                w.dir = StreetWalk.FirstDir(Walkable, c);
                break;
            }
            if (w.dir < 0) { w.wait = 1f; return; }
            var used = new HashSet<Sprite>();
            foreach (var o in walkers) if (o != w && o.active && o.sr.sprite != null) used.Add(o.sr.sprite);
            Sprite pick; int guard = 0;
            do pick = sprites[Random.Range(0, sprites.Length)]; while (used.Contains(pick) && ++guard < 20);
            w.sr.sprite = pick;
            w.t = 0f; w.speed = Random.Range(speedRange.x, speedRange.y); w.phase = Random.value;
            w.leaving = false; w.alpha = 0f;
            w.sr.color = new Color(1f, 1f, 1f, 0f); w.shadow.color = new Color(0f, 0f, 0f, 0f);
            w.root.gameObject.SetActive(true);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            rescan -= dt;
            if (rescan <= 0f) { rescan = 1f; Rescan(); }

            float t0 = AudioManager.MusicTime;
            float beats = (t0 >= 0f ? t0 : Time.unscaledTime) * bpm / 60f;
            float cw = roads.CellWidth;
            float h = cw * heightInCells;

            foreach (var w in walkers)
            {
                if (!w.active) continue;
                if (w.wait > 0f) { w.wait -= dt; if (w.wait > 0f) continue; Spawn(w); if (w.dir < 0) continue; } // vừa xuất hiện: đặt vị trí + tỉ lệ ngay trong frame này (tránh 1 frame ảnh to nhấp nháy)
                if (w.dir < 0 && !w.leaving) { w.leaving = true; }

                if (w.leaving)
                {
                    w.alpha -= dt / fade;
                    if (w.alpha <= 0f)
                    {
                        w.alpha = 0f; w.leaving = false; w.dir = -1;
                        w.root.gameObject.SetActive(false);
                        if (w.retire) { w.active = false; continue; }
                        w.wait = Random.Range(0.5f, 3f); // nghỉ rồi người khác bước ra
                        continue;
                    }
                }
                else
                {
                    w.alpha = Mathf.Min(1f, w.alpha + dt / fade);
                    // đường dưới chân bị xoá / đặt công trình lên → mờ đi
                    var next = w.cell + StreetWalk.Dirs[w.dir];
                    if (!Walkable(w.cell.x, w.cell.y) || !Walkable(next.x, next.y)) w.leaving = true;
                    else
                    {
                        w.t += w.speed * dt;
                        while (w.t >= 1f && !w.leaving)
                        {
                            w.t -= 1f;
                            w.cell += StreetWalk.Dirs[w.dir];
                            int nd = StreetWalk.Next(Walkable, w.cell, w.dir);
                            if (nd < 0) { w.leaving = true; w.t = 0f; }
                            else w.dir = nd; // đi thẳng hoặc rẽ — không bao giờ quay đầu
                        }
                    }
                }

                Vector2 c = w.cell;
                if (!w.leaving && w.dir >= 0) c += (Vector2)StreetWalk.Dirs[w.dir] * w.t;
                w.root.position = roads.CellCorner(c.x + 0.5f, c.y + 0.5f);

                var sp = w.sr.sprite;
                float spriteH = sp != null ? sp.bounds.size.y : 1f;
                float k = h / Mathf.Max(0.0001f, spriteH);
                // dir 0 = +a = xuống-trái (đúng hướng ảnh), dir 1 = +b = xuống-phải → lật
                bool goingRight = w.dir == 1;
                w.root.localScale = new Vector3(goingRight == spriteFacesRight ? k : -k, k, 1f);

                bool walking = !w.leaving && w.dir >= 0;
                float s = (beats + w.phase) * Mathf.PI;
                float sprH = spriteH;
                w.body.localPosition = new Vector3(0f, walking ? Mathf.Abs(Mathf.Sin(s)) * bob * sprH : 0f, 0f);
                w.sr.transform.localPosition = new Vector3(0f, sprH * 0.5f, 0f); // ảnh có tâm ở giữa → đặt bàn chân tại gốc
                w.body.localEulerAngles = new Vector3(0f, 0f, walking ? Mathf.Sin(s) * sway : 0f);
                // bóng chân: elip dẹt rộng ~ ngang người
                float sw = sp != null ? sp.bounds.size.x : 1f;
                w.shadow.transform.localScale = new Vector3(sw * 0.9f / 0.64f, sprH * 0.1f / 0.32f, 1f);

                // Thứ tự vẽ như công trình: ô càng gần người xem (a + b lớn) càng vẽ sau
                int depth = w.cell.x + w.cell.y + (walking && w.t > 0.5f ? 1 : 0);
                int order = 10 + depth * 4 + 2;
                w.sr.sortingOrder = order;
                w.shadow.sortingOrder = order - 1;
                w.sr.color = new Color(1f, 1f, 1f, w.alpha);
                w.shadow.color = new Color(0.2f, 0.1f, 0.05f, 0.28f * w.alpha);
            }
        }
    }
}
