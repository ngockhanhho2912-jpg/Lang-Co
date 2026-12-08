using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace LangCo.Gameplay
{
    /// <summary>
    /// Đường trên map. Khi thanh Làm đường đang mở (chọn loại 1 lần, không cần mở lại):
    /// kéo ngón tay / chuột trái = vẽ liền 1 mạch; chạm = đặt 1 ô. Nút thùng rác = chế độ xoá (chạm/kéo để xoá).
    /// Lúc này di map bằng 2 ngón hoặc chuột phải/giữa. X = huỷ mọi thay đổi từ lúc mở, V = giữ lại.
    /// Mỗi loại đường là 1 mesh các ô; shader RoadSurface lo phần texture liền mạch + viền ngoài.
    /// Không tốn tiền (theo yêu cầu).
    /// </summary>
    public class RoadLayer : MonoBehaviour
    {
        [Serializable]
        public class Style
        {
            public string name;
            [Tooltip("Mặt đường không viền (lặp mỗi ô)")] public Texture2D texture;
            [Tooltip("Ô có viền (bờ suối, viền gạch...). Để trống = loại này không có viền mặt trên")]
            public Texture2D edgeTexture;
            [Tooltip("Mask RGBA: phần viền của cạnh trên-trái / trên-phải / dưới-trái / dưới-phải")]
            public Texture2D edgeMask;
            [Tooltip("Bề rộng dải viền (phần của 1 ô) — đoạn đầu cạnh lấy đối xứng khi đường chạy tiếp")]
            public float edgeBand = 0.18f;
            [Tooltip("Thành dày dưới-trái / dưới-phải")] public Texture2D side0, side1;
            [Tooltip("Độ dày thành so với chiều cao ô (đo từ art)")] public float sideHeight = 0.05f;
            [Tooltip("Chống lặp đều từng ô (0 = dùng nguyên 1 ô art)")]
            [Range(0, 1)] public float variation = 0.5f;
            [Range(0, 0.2f)] public float tint = 0.04f;
            [Tooltip("Gạch: số cột gạch trong 1 ô; mỗi cột lệch ngẫu nhiên để không lặp theo ô (0 = tắt)")]
            public float columns;
            [Tooltip("Chống lặp mạnh cho vân tự nhiên (đất): trộn lớp xoay lệch theo vùng (0 = tắt)")]
            [Range(0, 1)] public float scramble;
            [Tooltip("Bo tròn góc (phần ô): đường bậc thang chéo thành dải uốn cong. 0 = góc vuông")]
            [Range(0, 0.5f)] public float round;
            [Tooltip("Dòng chảy (ô / giây) — suối; 0 = mặc định (suối 0,15, đường khác đứng yên)")] public float flow;
        }

        public RoadBar bar;
        public Shader shader;
        public Shader sideShader;
        public int sideSortingOrder = -96;
        [Tooltip("Thứ tự: 0 Đường rơm, 1 Đường gạch, 2 Suối, 3 Đường đất (khớp các nút trên thanh)")]
        public Style[] styles;
        [Tooltip("Dữ liệu lưới + khu đất (Resources/land_zones.txt)")]
        public TextAsset gridData;
        [Tooltip("Chỉ cho đặt đường trong các khu đất (00–56)")]
        public bool onlyInsideZones = true;
        [Tooltip("Chỉ khu đã mở (sáng nhất trên map, trạng thái 0 trong land_zones.txt) mới được làm đường / xây")]
        public bool onlyOwnedZones = true;
        public int sortingOrder = -95;

        /// <summary>Đổi đường ở 1 ô: (a, b, loại cũ, loại mới); loại 0 = trống, 1.. = styles[loại-1].</summary>
        public event Action<int, int, int, int> CellChanged;

        const int Size = 256;  // bảng ô (đủ cho lưới 0–130 x 0–121, lệch +1)
        public const int GridSize = Size;

        /// <summary>Tên loại đường (rom / gach / suoi / dat) của mã loại (1..), "" nếu trống.</summary>
        public string StyleName(int type) =>
            styles == null ? "" : type >= 1 && type <= styles.Length ? styles[type - 1].name
            : type == BridgeType ? "cau_tre" : type == BankType ? "bo_dat" : "";

        // ---------- Bắc qua suối (02/12) ----------
        // Đặt đường gạch lên ô suối rộng đúng 1 ô = CẦU TRE; đường đất = BỜ ĐẤT; đường rơm không bắc được.
        // Ô vẫn vẽ là suối bên dưới (nước liền mạch) + hình cầu / bờ đè lên. Xoá ô đó = trả lại suối.

        /// <summary>Mã ô cầu tre / bờ đất (sau các loại đường thường).</summary>
        public int BridgeType => styles.Length + 1;
        public int BankType => styles.Length + 2;
        bool IsCrossing(int t) => t == BridgeType || t == BankType;

        bool IsWater(int a, int b)
        {
            int t = GetCell(a, b);
            return t != 0 && (t == StyleIndex("suoi") || IsCrossing(t));
        }

        /// <summary>Hướng bắc qua ô suối (a, b): 0 = theo trục a, 1 = theo trục b, -1 = suối rộng hơn 1 ô (không bắc được).</summary>
        int CrossAxis(int a, int b)
        {
            bool spanA = !IsWater(a - 1, b) && !IsWater(a + 1, b);
            bool spanB = !IsWater(a, b - 1) && !IsWater(a, b + 1);
            return spanA ? 0 : spanB ? 1 : -1;
        }

        readonly Dictionary<int, SpriteRenderer> crossings = new Dictionary<int, SpriteRenderer>();
        Sprite bridgeSprite, bankSprite;
        Material crossingMaterial;
        [Tooltip("Thứ tự vẽ hình cầu tre / bờ đất: trên mặt đường, dưới công trình và người đi")]
        public int crossingSortingOrder = -94;

        Sprite CrossingSprite(int type)
        {
            if (type == BridgeType) return bridgeSprite != null ? bridgeSprite : bridgeSprite = LoadCrossing("Road/cau_tre");
            return bankSprite != null ? bankSprite : bankSprite = LoadCrossing("Road/bo_dat");
        }

        static Sprite LoadCrossing(string path)
        {
            var tex = Resources.Load<Texture2D>(path);
            if (tex == null) { Debug.LogWarning($"[Đường] Thiếu ảnh {path}"); return null; }
            // Ảnh 512x512: ô thoi rộng 512, tâm ô cách mép trên 228 px (ArtSource/Crossing.cs)
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, (tex.height - 228f * tex.height / 512f) / tex.height), 100f);
        }

        /// <summary>Tạo / cập nhật / gỡ hình cầu tre + bờ đất theo bảng ô.</summary>
        void SyncCrossings()
        {
            var keep = new HashSet<int>();
            float cellW = Mathf.Abs(axisA.x) * 2f;
            for (int a = 0; a < Size - 2; a++)
                for (int b = 0; b < Size - 2; b++)
                {
                    int t = cells[Index(a, b)];
                    if (!IsCrossing(t)) continue;
                    int i = Index(a, b);
                    keep.Add(i);
                    var sprite = CrossingSprite(t);
                    if (sprite == null) continue;
                    if (!crossings.TryGetValue(i, out var sr) || sr == null)
                    {
                        var go = new GameObject($"Crossing ({a},{b})");
                        go.transform.SetParent(transform, false);
                        sr = go.AddComponent<SpriteRenderer>();
                        if (crossingMaterial == null)
                        {
                            var sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                            if (sh != null) crossingMaterial = new Material(sh) { name = "Crossing" };
                        }
                        if (crossingMaterial != null) sr.sharedMaterial = crossingMaterial;
                        sr.sortingOrder = crossingSortingOrder;
                        crossings[i] = sr;
                    }
                    sr.sprite = sprite;
                    sr.flipX = CrossAxis(a, b) == 1; // ảnh vẽ bắc theo trục a (xuống-trái); suối chảy hướng kia thì lật
                    sr.transform.localPosition = (Vector3)(origin + axisA * (a + 0.5f) + axisB * (b + 0.5f));
                    float k = cellW / Mathf.Max(1e-4f, sprite.bounds.size.x);
                    sr.transform.localScale = new Vector3(k, k, 1f);
                }
            var drop = new List<int>();
            foreach (var kv in crossings) if (!keep.Contains(kv.Key)) drop.Add(kv.Key);
            foreach (int i in drop) { if (crossings[i] != null) Destroy(crossings[i].gameObject); crossings.Remove(i); }
        }
        byte[] cells = new byte[Size * Size];
        byte[] snapshot;
        readonly HashSet<int> land = new HashSet<int>();
        readonly Dictionary<int, List<int>> zoneTiles = new Dictionary<int, List<int>>();
        Vector2 origin, axisA, axisB;
        Matrix4x4 worldToGrid;

        Texture2D occ;
        Color32[] occPixels;
        Mesh[] meshes, sideMeshes;
        Material[] materials;
        bool dirty;

        [Tooltip("Ghi log từng thao tác vẽ đường ra Console (để dò lỗi)")]
        public bool debugLog = true;

        MapCameraController camCtrl;
        bool stroking, strokeMoved, warnedOutside, wasPainting;
        int strokeA, strokeB;
        readonly List<RaycastResult> raycastResults = new List<RaycastResult>();

        public int GetCell(int a, int b) => Inside(a, b) ? cells[Index(a, b)] : 0;

        // ---------- Sân lót dưới công trình (chỉ để HIỂN THỊ, người / con vật không coi là đường) ----------
        // Ảnh công trình vẽ nghiêng dốc hơn ô map nên hở đất ở 2 góc chân móng (02/12). Lót ô đường dưới chân,
        // loại đường = loại người chơi đặt nhiều nhất quanh công trình (không tính suối); quanh không có đường thì lót đất.

        /// <summary>Chân móng các công trình cần lót (lớp công trình gán). Gọi <see cref="RefreshPads"/> khi thay đổi.</summary>
        public Func<IEnumerable<RectInt>> padAreas;
        readonly byte[] pads = new byte[Size * Size];

        /// <summary>Tính lại sân lót (công trình đặt / di chuyển / phá / cất kho).</summary>
        public void RefreshPads() => dirty = true;

        /// <summary>Loại đường đang hiện ở ô: đường thật, không có thì sân lót.</summary>
        int Shown(int a, int b)
        {
            if (!Inside(a, b)) return 0;
            int i = Index(a, b);
            if (IsCrossing(cells[i])) return StyleIndex("suoi"); // dưới cầu tre / bờ đất vẫn là nước
            return cells[i] != 0 ? cells[i] : pads[i];
        }

        void ComputePads()
        {
            Array.Clear(pads, 0, pads.Length);
            if (padAreas == null || styles == null) return;
            int water = StyleIndex("suoi"), fallback = StyleIndex("dat");
            var count = new int[styles.Length + 1];
            foreach (var r in padAreas())
            {
                Array.Clear(count, 0, count.Length);
                // vòng ô bao quanh chân móng (cả 4 góc chéo)
                for (int a = r.xMin - 1; a <= r.xMax; a++)
                    for (int b = r.yMin - 1; b <= r.yMax; b++)
                    {
                        if (a >= r.xMin && a < r.xMax && b >= r.yMin && b < r.yMax) continue;
                        int t = GetCell(a, b);
                        if (t > 0 && t != water && t <= styles.Length) count[t]++;
                    }
                int best = 0;
                for (int t = 1; t < count.Length; t++) if (count[t] > (best > 0 ? count[best] : 0)) best = t;
                if (best == 0) best = fallback;
                if (best <= 0) continue;
                for (int a = r.xMin; a < r.xMax; a++)
                    for (int b = r.yMin; b < r.yMax; b++)
                        if (Inside(a, b)) pads[Index(a, b)] = (byte)best;
            }
        }

        /// <summary>Ô có công trình đứng trên -> không vẽ/xoá đường ở đó (lớp công trình gán).</summary>
        public Func<int, int, bool> cellLocked;

        /// <summary>Luật đổi ô dưới công trình: (a, b, loại mới) → câu báo nếu không được, null = được (lớp công trình gán).</summary>
        public Func<int, int, int, string> cellRule;

        /// <summary>Ô nằm trong khu đất ĐÃ MỞ (người chơi chỉ được làm đường / xây ở đây).</summary>
        public bool IsLand(int a, int b) => Inside(a, b) && land.Contains(Index(a, b));

        /// <summary>
        /// Ô trống nằm ở góc lõm của đường bo tròn (2 ô kề vuông góc cùng loại) -> vẽ thêm cung đắp ở góc đó.
        /// Ô có công trình đứng thì không đắp.
        /// </summary>
        bool IsFilletCell(int a, int b, int type)
        {
            if (!Inside(a, b) || cells[Index(a, b)] != 0 || pads[Index(a, b)] != 0) return false;
            if (cellLocked != null && cellLocked(a, b)) return false;
            bool a0 = GetCell(a - 1, b) == type, a1 = GetCell(a + 1, b) == type; // GetCell ngoài bảng = 0
            bool b0 = GetCell(a, b - 1) == type, b1 = GetCell(a, b + 1) == type;
            return (a0 && b0) || (a0 && b1) || (a1 && b0) || (a1 && b1);
        }

        /// <summary>Lưu: mọi ô có đường, mỗi ô = (a * 256 + b) * 16 + loại.</summary>
        public List<int> SaveCells()
        {
            var list = new List<int>();
            for (int a = 0; a < Size - 2; a++)
                for (int b = 0; b < Size - 2; b++)
                {
                    int t = cells[Index(a, b)];
                    if (t != 0) list.Add((a * Size + b) * 16 + t);
                }
            return list;
        }

        /// <summary>Nạp lại đường từ bản lưu (gọi sau khi đã mở lại các khu đất).</summary>
        public void LoadCells(List<int> saved)
        {
            if (saved == null) return;
            Array.Clear(cells, 0, cells.Length);
            foreach (int v in saved)
            {
                int t = v % 16, i = v / 16, a = i / Size, b = i % Size;
                if (Inside(a, b) && t > 0 && t <= styles.Length + 2) cells[Index(a, b)] = (byte)t; // + cầu tre, bờ đất
            }
            dirty = true;
        }

        /// <summary>Ô đất đã mở gần (a, b) nhất.</summary>
        public bool NearestLand(int a, int b, out int na, out int nb)
        {
            na = a; nb = b;
            int best = int.MaxValue;
            foreach (int i in land)
            {
                int la = i / Size, lb = i % Size;
                int d = (la - a) * (la - a) + (lb - b) * (lb - b);
                if (d < best) { best = d; na = la; nb = lb; }
            }
            return best != int.MaxValue;
        }

        /// <summary>Mở thêm 1 khu đất (sau khi mua) -> được làm đường / xây trong khu đó.</summary>
        public void SetZoneOwned(int zone, bool owned)
        {
            if (!zoneTiles.TryGetValue(zone, out var tiles)) return;
            foreach (var t in tiles) { if (owned) land.Add(t); else land.Remove(t); }
        }

        /// <summary>Góc trên của ô (a, b) — toạ độ world. Corner(a+1,b) là góc trái, Corner(a,b+1) góc phải.</summary>
        public Vector3 CellCorner(float a, float b) => transform.TransformPoint(origin + axisA * a + axisB * b);

        /// <summary>Bề ngang 1 ô hình thoi (world).</summary>
        public float CellWidth => Mathf.Abs(axisA.x) * 2f * transform.lossyScale.x;

        /// <summary>Loại đường (theo bảng styles, tính từ 1) của tên loại, 0 nếu không có.</summary>
        public int StyleIndex(string styleName)
        {
            if (styles != null)
                for (int i = 0; i < styles.Length; i++) if (styles[i].name == styleName) return i + 1;
            return 0;
        }

        static bool Inside(int a, int b) => a >= 0 && b >= 0 && a < Size - 2 && b < Size - 2;
        static int Index(int a, int b) => a * Size + b;

        void Awake()
        {
            if (gridData == null) gridData = Resources.Load<TextAsset>("land_zones");
            if (gridData == null || shader == null || styles == null || styles.Length == 0)
            {
                Debug.LogError("[Đường] Thiếu land_zones.txt / shader / styles");
                enabled = false;
                return;
            }
            Parse(gridData.text);

            occ = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "RoadOccupancy"
            };
            occPixels = new Color32[Size * Size];

            meshes = new Mesh[styles.Length];
            sideMeshes = new Mesh[styles.Length];
            var mats = new List<Material>();
            for (int i = 0; i < styles.Length; i++)
            {
                var s = styles[i];
                var mat = new Material(shader) { name = "Road_" + s.name };
                mat.SetTexture("_MainTex", s.texture);
                mat.SetTexture("_EdgeTex", s.edgeTexture);
                mat.SetTexture("_EdgeMask", s.edgeMask);
                mat.SetFloat("_HasEdge", s.edgeTexture != null && s.edgeMask != null ? 1f : 0f);
                mat.SetFloat("_EdgeBand", s.edgeBand);
                mat.SetTexture("_Occ", occ);
                mat.SetFloat("_OccSize", Size);
                mat.SetFloat("_Type", i + 1);
                mat.SetFloat("_Variation", s.variation);
                mat.SetFloat("_Tint", s.tint);
                mat.SetFloat("_ColumnCount", s.columns);
                mat.SetFloat("_Scramble", s.scramble);
                mat.SetFloat("_Round", s.round);
                mat.SetFloat("_Flow", s.flow > 0f ? s.flow : s.name == "suoi" ? 0.15f : 0f); // suối chảy (02/12)
                mats.Add(mat);
                meshes[i] = NewRenderer("Road_" + s.name, sortingOrder, mat);

                // thành phía trước: 1 mesh, 2 submesh (dưới-trái / dưới-phải)
                if (sideShader != null && s.side0 != null && s.side1 != null)
                {
                    var m0 = new Material(sideShader) { name = "RoadSide0_" + s.name, mainTexture = s.side0 };
                    var m1 = new Material(sideShader) { name = "RoadSide1_" + s.name, mainTexture = s.side1 };
                    mats.Add(m0); mats.Add(m1);
                    sideMeshes[i] = NewRenderer("RoadSide_" + s.name, sideSortingOrder, m0, m1);
                }
            }
            materials = mats.ToArray();

            if (bar != null)
            {
                bar.Opened += () => snapshot = (byte[])cells.Clone();
                bar.Cancelled += Revert;
                bar.Confirmed += _ => snapshot = null;
            }
            Rebuild();
            if (debugLog) Debug.Log($"[Đường] Sẵn sàng: {land.Count} ô đất, {styles.Length} loại đường, shader {(shader.isSupported ? "OK" : "KHÔNG chạy được")}");
        }

        void OnEnable() => EnhancedTouchSupport.Enable();
        void OnDisable() => EnhancedTouchSupport.Disable();

        void OnDestroy()
        {
            if (occ != null) Destroy(occ);
            if (materials != null) foreach (var m in materials) if (m != null) Destroy(m);
            if (meshes != null) foreach (var m in meshes) if (m != null) Destroy(m);
            if (sideMeshes != null) foreach (var m in sideMeshes) if (m != null) Destroy(m);
        }

        Mesh NewRenderer(string name, int order, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.sortingOrder = order;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return mesh;
        }

        // ---------- API ----------

        /// <summary>Đặt loại đường cho 1 ô (0 = gỡ). Trả về false nếu ô không hợp lệ.</summary>
        public bool SetCell(int a, int b, int type)
        {
            if (!Inside(a, b) || type < 0 || type > styles.Length + 2) return false;
            if (type != 0 && onlyInsideZones && !land.Contains(Index(a, b))) return false;
            // người dùng 08/12: đổi được ô gạch / đất / suối ngay cả khi có công trình đứng trên (mọi công trình)
            int i = Index(a, b);
            int old = cells[i];
            if (old == type) return true;
            cells[i] = (byte)type;
            dirty = true;
            CellChanged?.Invoke(a, b, old, type);
            return true;
        }

        public bool CellAt(Vector3 worldPos, out int a, out int b)
        {
            Vector3 local = transform.InverseTransformPoint(worldPos);
            Vector3 g = worldToGrid.MultiplyPoint3x4(new Vector3(local.x - origin.x, local.y - origin.y, 0f));
            a = Mathf.FloorToInt(g.x);
            b = Mathf.FloorToInt(g.y);
            return Inside(a, b);
        }

        void Revert()
        {
            if (snapshot == null) return;
            cells = snapshot;
            snapshot = null;
            dirty = true;
        }

        // ---------- Chạm ----------

        void Update()
        {
            bool painting = bar != null && bar.IsOpen;
            if (camCtrl == null && Camera.main != null) camCtrl = Camera.main.GetComponent<MapCameraController>();
            // 1 ngón / chuột trái = vẽ, không kéo map. Chỉ đổi lúc mở/đóng thanh (lớp công trình cũng dùng cờ này).
            if (camCtrl != null && painting != wasPainting) camCtrl.paintMode = painting;
            wasPainting = painting;
            if (painting) HandlePaint();
            else stroking = false;
            if (dirty) Rebuild();
        }

        // Kéo = vẽ (hoặc xoá) liền 1 mạch; chạm = 1 ô. Chế độ xoá bật bằng nút thùng rác.
        // Ô đầu tiên chỉ đặt khi ngón tay rời ô đó hoặc nhấc tay -> chụm 2 ngón để zoom không vẽ nhầm.
        void HandlePaint()
        {
            var pointer = Pointer.current;
            if (pointer == null) return;
            Vector2 pos = pointer.position.ReadValue();
            bool multiTouch = Touch.activeTouches.Count > 1;

            if (pointer.press.wasPressedThisFrame)
            {
                strokeMoved = false;
                warnedOutside = false;
                stroking = false;
                if (IsOverUI(pos)) { if (debugLog) Debug.Log($"[Đường] Chạm bị UI chặn: {raycastResults[0].gameObject.name}"); return; }
                if (multiTouch) return;
                if (!CellUnder(pos, out strokeA, out strokeB)) { if (debugLog) Debug.Log($"[Đường] Chạm ngoài lưới ô (màn hình {pos})"); return; }
                stroking = true;
                if (debugLog) Debug.Log($"[Đường] Nhấn tại ô ({strokeA},{strokeB}) — {pointer.GetType().Name}");
            }
            if (!stroking) return;
            if (multiTouch)
            {
                stroking = false; // ngón thứ 2 chạm vào = đang zoom/di map, thôi vẽ
                return;
            }

            int type = bar.Erasing ? 0 : bar.Selected + 1; // 0 = xoá (nút thùng rác)
            if (pointer.press.isPressed)
            {
                if (CellUnder(pos, out int a, out int b) && (a != strokeA || b != strokeB))
                {
                    if (!strokeMoved) Paint(strokeA, strokeB, type); // ô bắt đầu
                    strokeMoved = true;
                    PaintLine(strokeA, strokeB, a, b, type);
                    strokeA = a; strokeB = b;
                }
            }
            if (!pointer.press.wasReleasedThisFrame) return;
            stroking = false;
            if (!strokeMoved) Paint(strokeA, strokeB, type); // chạm (không kéo) = 1 ô
        }

        bool CellUnder(Vector2 screenPos, out int a, out int b)
        {
            a = b = -1;
            var cam = Camera.main;
            return cam != null && CellAt(cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, 0f)), out a, out b);
        }

        void Paint(int a, int b, int type)
        {
            // Bắc qua suối: gạch → cầu tre, đất → bờ đất (chỉ suối rộng 1 ô); rơm không bắc được; xoá cầu/bờ → trả lại suối
            int cur = GetCell(a, b), suoi = StyleIndex("suoi");
            if (type != cur && cellRule != null)
            {
                string rule = cellRule(a, b, type); // 08/12: cây / trang trí chỉ đứng trên nền đất hoặc rơm
                if (rule != null)
                {
                    if (!warnedOutside && bar != null) bar.ShowMessage(rule);
                    warnedOutside = true;
                    return;
                }
            }
            if (type == 0 && IsCrossing(cur)) type = suoi;
            else if (type != 0 && type != suoi && cur != 0 && (cur == suoi || IsCrossing(cur)))
            {
                string why = null;
                if (type == StyleIndex("gach")) type = BridgeType;
                else if (type == StyleIndex("dat")) type = BankType;
                else why = "Dùng đường gạch (cầu tre) hoặc đường đất (bờ đất) để bắc qua suối";
                if (why == null && CrossAxis(a, b) < 0) why = "Chỉ bắc qua được suối rộng 1 ô";
                if (why != null)
                {
                    if (!warnedOutside && bar != null) bar.ShowMessage(why);
                    warnedOutside = true;
                    return;
                }
            }
            if (SetCell(a, b, type))
            {
                if (debugLog) Debug.Log(type == 0 ? $"[Đường] Xoá ô ({a},{b})" : $"[Đường] Đặt {StyleName(type)} tại ô ({a},{b})");
                return;
            }
            if (warnedOutside) return;
            warnedOutside = true;
            Debug.Log($"[Đường] Ô ({a},{b}) nằm ngoài các khu đất hoặc đang có công trình — không đặt/xoá được");
        }

        /// <summary>Vẽ các ô từ (a0,b0) tới (a1,b1), bước từng cạnh (không nối chéo góc) để đường luôn liền.</summary>
        void PaintLine(int a0, int b0, int a1, int b1, int type)
        {
            int da = Math.Abs(a1 - a0), db = Math.Abs(b1 - b0);
            int sa = a1 > a0 ? 1 : -1, sb = b1 > b0 ? 1 : -1;
            int a = a0, b = b0;
            for (int i = 0; i < da + db; i++)
            {
                // đi theo trục còn "nợ" nhiều hơn so với đường thẳng lý tưởng
                if ((2 * (Math.Abs(a - a0)) + 1) * db < (2 * (Math.Abs(b - b0)) + 1) * da) a += sa;
                else b += sb;
                Paint(a, b, type);
            }
        }

        bool IsOverUI(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            raycastResults.Clear();
            es.RaycastAll(new PointerEventData(es) { position = screenPos }, raycastResults);
            return raycastResults.Count > 0;
        }

        // ---------- Dựng hình ----------

        void Rebuild()
        {
            dirty = false;
            ComputePads();
            // bảng ô cho shader (lệch +1 để ô -1 vẫn đọc được = trống). Sân lót vẽ như đường cùng loại → liền mạch với đường kề
            for (int a = 0; a < Size - 2; a++)
                for (int b = 0; b < Size - 2; b++)
                    occPixels[(b + 1) * Size + (a + 1)] = new Color32((byte)Shown(a, b), 0, 0, 255);
            occ.SetPixels32(occPixels);
            occ.Apply(false);

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int t = 0; t < styles.Length; t++)
            {
                verts.Clear(); uvs.Clear(); tris.Clear();
                byte type = (byte)(t + 1);
                for (int a = 0; a < Size - 2; a++)
                    for (int b = 0; b < Size - 2; b++)
                    {
                        if (Shown(a, b) != type && !(styles[t].round > 0f && IsFilletCell(a, b, type))) continue;
                        int v = verts.Count;
                        verts.Add(Corner(a, b)); verts.Add(Corner(a + 1, b));
                        verts.Add(Corner(a + 1, b + 1)); verts.Add(Corner(a, b + 1));
                        uvs.Add(new Vector2(a, b)); uvs.Add(new Vector2(a + 1, b));
                        uvs.Add(new Vector2(a + 1, b + 1)); uvs.Add(new Vector2(a, b + 1));
                        tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
                        tris.Add(v); tris.Add(v + 2); tris.Add(v + 3);
                    }
                var m = meshes[t];
                m.Clear();
                m.SetVertices(verts);
                m.SetUVs(0, uvs);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();

                if (sideMeshes[t] != null) BuildSides(sideMeshes[t], type, styles[t].sideHeight);
            }
            SyncCrossings();
        }

        /// <summary>Thành dày dưới 2 cạnh phía trước, chỉ ở cạnh lộ ra (ô trước mặt không cùng loại).</summary>
        void BuildSides(Mesh m, byte type, float heightFrac)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris0 = new List<int>();
            var tris1 = new List<int>();
            // chiều cao hình thoi 1 ô = đỉnh trên -> đỉnh dưới
            var down = new Vector3(0f, -heightFrac * Mathf.Abs(axisA.y + axisB.y), 0f);
            for (int a = 0; a < Size - 2; a++)
                for (int b = 0; b < Size - 2; b++)
                {
                    if (Shown(a, b) != type) continue;
                    Vector3 bottom = Corner(a + 1, b + 1);
                    if (Shown(a + 1, b) != type) AddSide(verts, uvs, tris0, Corner(a + 1, b), bottom, down); // dưới-trái
                    if (Shown(a, b + 1) != type) AddSide(verts, uvs, tris1, Corner(a, b + 1), bottom, down); // dưới-phải
                }
            m.Clear();
            m.subMeshCount = 2;
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris0, 0);
            m.SetTriangles(tris1, 1);
            m.RecalculateBounds();
        }

        static void AddSide(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 from, Vector3 to, Vector3 down)
        {
            int v = verts.Count;
            verts.Add(from); verts.Add(to); verts.Add(to + down); verts.Add(from + down);
            uvs.Add(new Vector2(0, 1)); uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(0, 0));
            tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
            tris.Add(v); tris.Add(v + 2); tris.Add(v + 3);
        }

        Vector3 Corner(int a, int b) => origin + axisA * a + axisB * b;

        void Parse(string text)
        {
            var ci = CultureInfo.InvariantCulture;
            foreach (var raw in text.Split('\n'))
            {
                var parts = raw.Trim().Split(' ');
                if (parts[0] == "grid" && parts.Length >= 7)
                {
                    origin = new Vector2(float.Parse(parts[1], ci), float.Parse(parts[2], ci));
                    axisA = new Vector2(float.Parse(parts[3], ci), float.Parse(parts[4], ci));
                    axisB = new Vector2(float.Parse(parts[5], ci), float.Parse(parts[6], ci));
                    var mtx = Matrix4x4.identity;
                    mtx.SetColumn(0, new Vector4(axisA.x, axisA.y, 0, 0));
                    mtx.SetColumn(1, new Vector4(axisB.x, axisB.y, 0, 0));
                    worldToGrid = mtx.inverse;
                }
                else if (parts[0] == "zone")
                {
                    // "zone <số khu> <trạng thái 0 đã mở / 1 mở được / 2 khoá> a:b0-b1 ..."
                    int id = int.Parse(parts[1], ci);
                    bool owned = int.Parse(parts[2], ci) == 0;
                    var tiles = new List<int>();
                    for (int i = 3; i < parts.Length; i++)
                    {
                        int colon = parts[i].IndexOf(':');
                        int dash = parts[i].IndexOf('-', colon + 2);
                        int a = int.Parse(parts[i].Substring(0, colon), ci);
                        int b0 = int.Parse(parts[i].Substring(colon + 1, dash - colon - 1), ci);
                        int b1 = int.Parse(parts[i].Substring(dash + 1), ci);
                        for (int b = b0; b <= b1; b++) if (Inside(a, b)) tiles.Add(Index(a, b));
                    }
                    zoneTiles[id] = tiles;
                    if (owned || !onlyOwnedZones) foreach (var t in tiles) land.Add(t);
                }
            }
        }
    }
}
