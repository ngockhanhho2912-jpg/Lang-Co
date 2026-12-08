using System.Collections.Generic;
using LangCo.Shop;
using UnityEngine;

namespace LangCo.Gameplay
{
    /// <summary>
    /// Động vật trong làng (art: Art/Dongvat/"Động vật.png" → Resources/Animals) — chốt với người chơi 02/12:
    /// - Chỉ xuất hiện khi có đường người đi được (rơm / gạch / đất); không có đường (hoặc chỉ suối) thì không có.
    /// - KHÔNG đi lung tung như dân làng: mỗi đàn tụ lại 1 chỗ cố định ("điểm đến"), chỉ quanh quẩn trong ~nửa ô.
    ///   + Trâu / bò (kèm nghé / bê, hoặc xe bò): đứng gọn trên đường RƠM gần nhà dân cư, gần như đứng yên (chỉ thở).
    /// - Chỉ ở khu DÂN CƯ: không có động vật quanh công trình thương mại (chốt 02/12).
    ///   + Đàn gà (trống, mái, gà con), đàn vịt, lợn: tụ trên ô đường TRƯỚC 1 nhà dân cư đã xây.
    /// - Thưa: ~1 con / 15 ô đường, không quá số công trình đã xây (level đầu ít nhà → ít con); các đàn cách xa nhau.
    /// - Hướng mặt như dân làng: art quay trái, đi sang phải thì lật — không bao giờ đi lùi.
    /// </summary>
    public class RoadAnimals : MonoBehaviour
    {
        static readonly string[] WalkStyles = { "rom", "gach", "dat" };

        public RoadLayer roads;
        public BuildingLayer buildings;
        [Tooltip("Số ô đường cho mỗi con vật")] public int cellsPerAnimal = 15;
        [Tooltip("Hai đàn cách nhau ít nhất (ô)")] public int groupSpacing = 7;
        [Tooltip("Ảnh động vật quay mặt sang phải? Cả bộ hiện tại quay sang TRÁI")] public bool spriteFacesRight = false;
        [Tooltip("Tốc độ đi quanh quẩn (ô / giây)")] public float wanderSpeed = 0.25f;
        [Tooltip("Bán kính quanh quẩn quanh chỗ tụ (phần ô)")] public float wanderRadius = 0.45f;
        public float fade = 0.6f;

        // chiều cao theo bề ngang 1 ô (người = 0,39)
        static readonly Dictionary<string, float> Heights = new Dictionary<string, float>
        {
            { "trau", 0.36f }, { "nghe", 0.24f }, { "bo", 0.34f }, { "be", 0.24f }, { "xe_bo", 0.5f },
            { "lon", 0.17f }, { "ga_trong", 0.18f }, { "ga_mai", 0.135f }, { "ga_mai_mo", 0.12f }, { "ga_con", 0.11f }, { "vit", 0.155f }, // gà vịt to hơn ~20% (02/12) cho dễ thấy
        };

        enum Kind { Herd, Chicken, Duck, Pig }

        class Member
        {
            public Transform root, body;
            public SpriteRenderer sr, shadow;
            public Vector2 home, pos, target;   // toạ độ lưới (a, b), liên tục
            public float wait, phase, height;
            public bool faceRight, roams, pecks;
        }

        class Group
        {
            public Kind kind;
            public Vector2Int anchor;
            public Vector2Int houseA;          // góc chân móng của nhà mà đàn tụ trước
            public readonly List<Member> members = new List<Member>();
            public float alpha;
            public bool leaving;
            public int Animals => kind == Kind.Chicken ? 4 : kind == Kind.Duck ? 4 : members.Count;
        }

        readonly List<Group> groups = new List<Group>();
        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        Material mat;
        Sprite shadowSprite;
        float rescan;

        void Start()
        {
            if (roads == null) roads = FindFirstObjectByType<RoadLayer>();
            if (buildings == null) buildings = FindFirstObjectByType<BuildingLayer>();
            foreach (var s in Resources.LoadAll<Sprite>("Animals")) sprites[s.name] = s;
            if (roads == null || sprites.Count == 0) { enabled = false; return; }
            mat = buildings != null && buildings.spriteMaterial != null ? buildings.spriteMaterial : new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            shadowSprite = UI.MenuWalkers.Shadow();
            roads.CellChanged += (a, b, o, n) => rescan = Mathf.Min(rescan, 0.5f);
            rescan = 0.5f;
        }

        bool Walkable(int a, int b)
        {
            int type = roads.GetCell(a, b);
            if (type == 0) return false;
            if (roads.cellLocked != null && roads.cellLocked(a, b)) return false;
            string s = roads.StyleName(type);
            return s == WalkStyles[0] || s == WalkStyles[1] || s == WalkStyles[2];
        }

        bool IsStraw(int a, int b) => Walkable(a, b) && roads.StyleName(roads.GetCell(a, b)) == "rom";

        // ---------- Chọn chỗ tụ ----------

        void Rescan()
        {
            // ô đường đi được
            int roadCells = 0;
            var straw = new List<Vector2Int>();
            for (int a = 0; a < RoadLayer.GridSize; a++)
            for (int b = 0; b < RoadLayer.GridSize; b++)
            {
                if (roads.GetCell(a, b) == 0 || !Walkable(a, b)) continue;
                roadCells++;
                if (IsStraw(a, b)) straw.Add(new Vector2Int(a, b));
            }

            // nhà dân cư đã xây + ô đường ngay trước nhà (phía gần người xem: a hoặc b lớn hơn chân móng)
            var houses = new List<(Vector2Int a, List<Vector2Int> front)>();
            int built = 0;
            homeFeet.Clear(); shopFeet.Clear();
            if (buildings != null)
                foreach (var p in buildings.Placed())
                {
                    if (!p.built || p.item == null) continue;
                    built++;
                    var foot = new RectInt(p.a, p.b, p.size.x, p.size.y);
                    if (p.item.category == ShopCategory.ThuongMai) { shopFeet.Add(foot); continue; }
                    if (p.item.category != ShopCategory.DanCu) continue;
                    homeFeet.Add(foot);
                    var front = new List<Vector2Int>();
                    for (int i = 0; i < p.size.y; i++) { var c = new Vector2Int(p.a + p.size.x, p.b + i); if (Walkable(c.x, c.y) && !NearShop(c)) front.Add(c); }
                    for (int i = 0; i < p.size.x; i++) { var c = new Vector2Int(p.a + i, p.b + p.size.y); if (Walkable(c.x, c.y) && !NearShop(c)) front.Add(c); }
                    if (front.Count > 0) houses.Add((new Vector2Int(p.a, p.b), front));
                }
            // trâu bò: chỉ ô đường rơm gần nhà dân cư, xa sạp thương mại
            straw.RemoveAll(c => !NearHome(c) || NearShop(c));

            int budget = Mathf.Min(roadCells / Mathf.Max(1, cellsPerAnimal), built);

            // bỏ đàn không còn hợp lệ (đường bị xoá / nhà bị dỡ / có sạp mới xây cạnh)
            foreach (var g in groups)
            {
                if (g.leaving) continue;
                bool ok = g.kind == Kind.Herd ? IsStraw(g.anchor.x, g.anchor.y) && NearHome(g.anchor)
                                              : Walkable(g.anchor.x, g.anchor.y) && houses.Exists(h => h.a == g.houseA);
                if (NearShop(g.anchor)) ok = false;
                if (!ok) g.leaving = true;
            }
            int used = 0;
            foreach (var g in groups) if (!g.leaving) used += g.Animals;
            // ít đường / ít nhà đi → bớt đàn (bỏ đàn mới nhất trước)
            for (int i = groups.Count - 1; i >= 0 && used > budget; i--)
                if (!groups[i].leaving) { groups[i].leaving = true; used -= groups[i].Animals; }

            // thêm đàn mới cho đủ: xen kẽ trâu bò / gà / vịt / lợn
            var order = new[] { Kind.Chicken, Kind.Herd, Kind.Duck, Kind.Pig };
            int tries = 0;
            while (used < budget && tries++ < 12)
            {
                var kind = order[(groups.Count + tries) % order.Length];
                int cost = kind == Kind.Chicken || kind == Kind.Duck ? 4 : kind == Kind.Herd ? 2 : 1;
                if (used + cost > budget && used + 1 > budget) break;
                if (used + cost > budget) { kind = Kind.Pig; cost = 1; }
                Group g = kind == Kind.Herd ? NewHerd(straw) : NewYardGroup(kind, houses);
                if (g == null) continue;
                groups.Add(g);
                used += g.Animals;
            }
        }

        // Động vật chỉ ở khu dân cư, không ở chỗ có công trình thương mại (chốt 02/12)
        [Tooltip("Trâu bò đứng trong bán kính này (ô) quanh 1 nhà dân cư")] public int nearHomeCells = 4;
        [Tooltip("Không có động vật trong bán kính này (ô) quanh công trình thương mại")] public int awayFromShopCells = 2;
        readonly List<RectInt> homeFeet = new List<RectInt>(), shopFeet = new List<RectInt>();

        static int DistToRect(Vector2Int c, RectInt r)
        {
            int dx = c.x < r.xMin ? r.xMin - c.x : c.x >= r.xMax ? c.x - r.xMax + 1 : 0;
            int dy = c.y < r.yMin ? r.yMin - c.y : c.y >= r.yMax ? c.y - r.yMax + 1 : 0;
            return Mathf.Max(dx, dy);
        }

        bool NearHome(Vector2Int c) { foreach (var r in homeFeet) if (DistToRect(c, r) <= nearHomeCells) return true; return false; }
        bool NearShop(Vector2Int c) { foreach (var r in shopFeet) if (DistToRect(c, r) <= awayFromShopCells) return true; return false; }

        bool FarFromOthers(Vector2Int c)
        {
            foreach (var g in groups)
                if (!g.leaving && Mathf.Max(Mathf.Abs(g.anchor.x - c.x), Mathf.Abs(g.anchor.y - c.y)) < groupSpacing) return false;
            return true;
        }

        Group NewHerd(List<Vector2Int> straw)
        {
            if (straw.Count == 0) return null;
            for (int t = 0; t < 30; t++)
            {
                var c = straw[Random.Range(0, straw.Count)];
                if (!FarFromOthers(c)) continue;
                var g = new Group { kind = Kind.Herd, anchor = c };
                float r = Random.value;
                if (r < 0.15f) Add(g, "xe_bo", c, Vector2.zero, false);
                else if (r < 0.6f) { Add(g, "trau", c, Vector2.zero, false); if (Random.value < 0.6f && Neighbor(c, out var n)) Add(g, "nghe", n, Vector2.zero, false); }
                else { Add(g, "bo", c, Vector2.zero, false); if (Random.value < 0.6f && Neighbor(c, out var n)) Add(g, "be", n, Vector2.zero, false); }
                return g.members.Count > 0 ? g : null;
            }
            return null;
        }

        bool Neighbor(Vector2Int c, out Vector2Int n)
        {
            var opts = new[] { new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(-1, 0), new Vector2Int(0, -1) };
            foreach (var o in opts) if (IsStraw(c.x + o.x, c.y + o.y)) { n = c + o; return true; }
            n = c; return false;
        }

        Group NewYardGroup(Kind kind, List<(Vector2Int a, List<Vector2Int> front)> houses)
        {
            if (houses.Count == 0) return null;
            for (int t = 0; t < 30; t++)
            {
                var h = houses[Random.Range(0, houses.Count)];
                if (groups.Exists(o => !o.leaving && o.kind != Kind.Herd && o.houseA == h.a)) continue; // mỗi nhà 1 đàn
                var c = h.front[Random.Range(0, h.front.Count)];
                if (!FarFromOthers(c)) continue;
                var g = new Group { kind = kind, anchor = c, houseA = h.a };
                switch (kind)
                {
                    case Kind.Chicken:
                        Add(g, "ga_trong", c, new Vector2(-0.2f, 0.1f), true);
                        Add(g, "ga_mai", c, new Vector2(0.2f, -0.1f), true);
                        Add(g, "ga_mai_mo", c, new Vector2(0.15f, 0.25f), true, pecks: true);
                        Add(g, "ga_con", c, new Vector2(-0.1f, -0.25f), true);
                        break;
                    case Kind.Duck:
                        Add(g, "vit", c, Vector2.zero, true);
                        break;
                    default:
                        Add(g, "lon", c, Vector2.zero, true);
                        if (Random.value < 0.5f) Add(g, "lon", c, new Vector2(0.3f, -0.2f), true);
                        break;
                }
                return g;
            }
            return null;
        }

        void Add(Group g, string name, Vector2Int cell, Vector2 offset, bool roams, bool pecks = false)
        {
            if (!sprites.TryGetValue(name, out var sp)) return;
            var m = new Member { roams = roams, pecks = pecks, phase = Random.value, faceRight = Random.value < 0.5f };
            m.home = new Vector2(cell.x + 0.5f, cell.y + 0.5f) + offset;
            m.pos = m.target = m.home;
            m.wait = Random.Range(0.5f, 3f);
            m.height = Heights.TryGetValue(name, out var hh) ? hh : 0.15f;
            m.root = new GameObject("Animal_" + name).transform;
            m.root.SetParent(transform, false);
            m.body = new GameObject("Body").transform;
            m.body.SetParent(m.root, false);
            var spr = new GameObject("Sprite").transform;
            spr.SetParent(m.body, false);
            m.sr = spr.gameObject.AddComponent<SpriteRenderer>();
            m.sr.sprite = sp; m.sr.sharedMaterial = mat;
            var sh = new GameObject("Shadow").transform;
            sh.SetParent(m.root, false);
            m.shadow = sh.gameObject.AddComponent<SpriteRenderer>();
            m.shadow.sprite = shadowSprite; m.shadow.sharedMaterial = mat;
            g.members.Add(m);
        }

        // ---------- Mỗi frame ----------

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            rescan -= dt;
            if (rescan <= 0f) { rescan = 2f; Rescan(); }
            float cw = roads.CellWidth;

            for (int gi = groups.Count - 1; gi >= 0; gi--)
            {
                var g = groups[gi];
                g.alpha = Mathf.Clamp01(g.alpha + (g.leaving ? -dt : dt) / fade);
                if (g.leaving && g.alpha <= 0f)
                {
                    foreach (var m in g.members) if (m.root != null) Destroy(m.root.gameObject);
                    groups.RemoveAt(gi);
                    continue;
                }
                foreach (var m in g.members) UpdateMember(m, g.alpha, cw, dt);
            }
        }

        void UpdateMember(Member m, float alpha, float cw, float dt)
        {
            bool walking = false;
            if (m.roams)
            {
                var d = m.target - m.pos;
                if (d.magnitude > 0.01f)
                {
                    float step = wanderSpeed * dt;
                    m.pos = d.magnitude <= step ? m.target : m.pos + d.normalized * step;
                    walking = true;
                    // hướng mặt theo chiều ngang trên màn hình: +b = sang phải, +a = sang trái → x màn ∝ (b − a)
                    float sx = d.y - d.x;
                    if (Mathf.Abs(sx) > 0.001f) m.faceRight = sx > 0f;
                }
                else if ((m.wait -= dt) <= 0f)
                {
                    // điểm mới quanh chỗ tụ — chỉ đi NGANG hoặc XUỐNG màn hình (a + b không giảm): art nhìn từ phía trước,
                    // đi lên trên trông như đi lùi. Không có điểm nào thì đi ngang về phía chỗ tụ.
                    bool found = false;
                    for (int i = 0; i < 10 && !found; i++)
                    {
                        var cand = m.home + Random.insideUnitCircle * wanderRadius;
                        var dd = cand - m.pos;
                        if (dd.x + dd.y >= -0.02f && dd.magnitude > 0.08f) { m.target = cand; found = true; }
                    }
                    if (!found)
                    {
                        // trục ngang màn hình = (−1, +1) trong lưới (a giảm, b tăng = sang phải)
                        var h = new Vector2(-1f, 1f).normalized;
                        float side = Vector2.Dot(m.home - m.pos, h);
                        float dist = Random.Range(0.15f, wanderRadius) * (Mathf.Abs(side) > 0.05f ? Mathf.Sign(side) : (Random.value < 0.5f ? -1f : 1f));
                        m.target = m.pos + h * dist;
                    }
                    m.wait = Random.Range(1.5f, 5f);
                }
            }

            var sp = m.sr.sprite;
            float spriteH = sp != null ? sp.bounds.size.y : 1f, spriteW = sp != null ? sp.bounds.size.x : 1f;
            float k = cw * m.height / Mathf.Max(1e-5f, spriteH);
            m.root.position = roads.CellCorner(m.pos.x, m.pos.y);
            m.root.localScale = new Vector3(m.faceRight == spriteFacesRight ? k : -k, k, 1f);

            float t = Time.time + m.phase * 10f;
            if (walking)
            {
                float s = t * 9f;
                m.body.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(s)) * 0.05f * spriteH, 0f); // lạch bạch
                m.body.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(s) * 5f);
            }
            else
            {
                // đứng: thở nhẹ; gà mổ thóc (cúi đầu) thỉnh thoảng
                float breath = 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI * 2f / 3f);
                m.body.localPosition = Vector3.zero;
                float peck = m.pecks ? Mathf.Max(0f, Mathf.Sin(t * 2.3f)) * 8f : 0f;
                m.body.localEulerAngles = new Vector3(0f, 0f, peck);
                m.body.localScale = new Vector3(1f, 1f + 0.012f * breath, 1f);
            }
            m.sr.transform.localPosition = new Vector3(0f, spriteH * 0.5f, 0f);
            m.shadow.transform.localScale = new Vector3(spriteW * 0.85f / 0.64f, spriteH * 0.12f / 0.32f, 1f);

            int order = 12;
            if (roads.CellAt(m.root.position, out int ra, out int rb)) order = 10 + (ra + rb) * 4 + 2;
            m.sr.sortingOrder = order;
            m.shadow.sortingOrder = order - 1;
            m.sr.color = new Color(1f, 1f, 1f, alpha);
            m.shadow.color = new Color(0.2f, 0.1f, 0.05f, 0.25f * alpha);
        }
    }
}
