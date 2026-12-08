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
    public enum ZoneState
    {
        Owned = 0,      // đã sở hữu: sáng, không phủ màu
        Available = 1,  // kề khu đã có, mở được tiếp: phủ tối đậm
        Locked = 2      // đang khóa: phủ tối nhẹ
    }

    /// <summary>
    /// Các khu đất trên map (00–56), chia theo đúng ảnh map 3.
    /// Dữ liệu ô của từng khu nằm trong Resources/land_zones.txt (tạo từ ảnh, không sửa tay).
    /// Mỗi khu là 1 lớp phủ màu theo trạng thái. Chạm (không kéo) vào khu => sự kiện ZoneTapped.
    /// </summary>
    public class ZoneMap : MonoBehaviour
    {
        [Tooltip("File dữ liệu khu (Resources/land_zones.txt)")]
        public TextAsset data;
        [Tooltip("Material phủ màu (Sprite-Unlit-Default). Để trống sẽ tự tạo")]
        public Material material;
        [Tooltip("Shader LangCo/ZoneMultiply: nhân màu map bên dưới (map gốc mọi khu đều sáng)")]
        public Shader multiplyShader;
        [Tooltip("Chạm vào khu -> sự kiện ZoneTapped (tắt: mua đất bằng cột dấu +)")]
        public bool tapEnabled;

        [Header("Màu nhân theo trạng thái (đo từ map tối cũ: map tối / map sáng)")]
        public Color availableTint = new Color(0.648f, 0.589f, 0.465f, 1f);
        public Color lockedTint = new Color(0.815f, 0.789f, 0.731f, 1f);
        [Tooltip("Màu lóe lên khi chạm vào khu")]
        public Color tapFlash = new Color(1f, 0.97f, 0.85f, 0.35f);
        public float flashDuration = 0.45f;
        public int sortingOrder = -90;

        /// <summary>Gọi khi người chơi chạm vào 1 khu (số khu 0–56).</summary>
        public event Action<int> ZoneTapped;

        class Zone
        {
            public int id;
            public ZoneState state;
            public int tileCount;
            public readonly List<Vector2Int> tiles = new List<Vector2Int>();
            public readonly HashSet<int> neighbors = new HashSet<int>();
            public Mesh mesh;
            public MeshRenderer renderer;
            public Color[] colors;
            public float flash; // 1 -> 0
        }

        readonly List<Zone> zones = new List<Zone>();
        readonly Dictionary<int, int> tileToZone = new Dictionary<int, int>();
        Vector2 origin, axisA, axisB;
        Matrix4x4 worldToGrid;

        // chạm
        bool pressValid;
        Vector2 pressPos;
        readonly List<RaycastResult> raycastResults = new List<RaycastResult>();

        public int ZoneCount => zones.Count;
        public ZoneState GetState(int id) => zones[id].state;
        public int GetTileCount(int id) => zones[id].tileCount;
        public bool IsOwned(int id) => id >= 0 && id < zones.Count && zones[id] != null && zones[id].state == ZoneState.Owned;

        /// <summary>Đổi trạng thái khu rồi tính lại khu nào mua được (kề khu đã mở).</summary>
        public event Action StatesChanged;

        /// <summary>Các ô (lưới khu đất) của khu <paramref name="id"/> — dùng cho cây phủ khu chưa mua (LandForest).</summary>
        public IReadOnlyList<Vector2Int> Tiles(int id) => id >= 0 && id < zones.Count && zones[id] != null ? zones[id].tiles : (IReadOnlyList<Vector2Int>)Array.Empty<Vector2Int>();

        /// <summary>Tâm 1 ô của lưới khu đất (world).</summary>
        public Vector3 TileCenter(Vector2Int t) => transform.TransformPoint(origin + axisA * (t.x + 0.5f) + axisB * (t.y + 0.5f));

        /// <summary>Mở khu (sau khi mua).</summary>
        public void SetOwned(int id)
        {
            if (id < 0 || id >= zones.Count || zones[id] == null) return;
            zones[id].state = ZoneState.Owned;
            // Mua khu nào thì các khu chạm cạnh khu đó mới hiện ra (thành "mua được", có cột dấu +)
            foreach (int n in zones[id].neighbors) revealed.Add(n);
            RefreshAvailability();
        }

        public List<int> OwnedZones()
        {
            var l = new List<int>();
            foreach (var z in zones) if (z != null && z.state == ZoneState.Owned) l.Add(z.id);
            return l;
        }

        public List<int> RevealedZones() => new List<int>(revealed);

        /// <summary>Nạp lại trạng thái khu từ bản lưu (khu đã mở + khu đã hiện cột mua).</summary>
        public void LoadState(List<int> owned, List<int> shown)
        {
            if (owned == null || owned.Count == 0) return;
            foreach (var z in zones) if (z != null) z.state = ZoneState.Locked;
            foreach (int id in owned) if (id >= 0 && id < zones.Count && zones[id] != null) zones[id].state = ZoneState.Owned;
            revealed.Clear();
            if (shown != null) foreach (int id in shown) revealed.Add(id);
            RefreshAvailability();
        }

        // Khu được phép mua: lúc đầu = các khu "mua được" trong land_zones.txt (02–05, đúng ảnh phân khu của bạn);
        // sau đó thêm các khu kề khu vừa mua. (Khu 06, 33, 34 chạm khu 00 nhưng KHÔNG mở bán từ đầu.)
        readonly HashSet<int> revealed = new HashSet<int>();

        /// <summary>Khu chưa mở: đã được "hé lộ" = mua được (tối nhất), còn lại = khoá (tối vừa).</summary>
        public void RefreshAvailability()
        {
            foreach (var z in zones)
            {
                if (z == null || z.state == ZoneState.Owned) continue;
                z.state = revealed.Contains(z.id) ? ZoneState.Available : ZoneState.Locked;
            }
            foreach (var z in zones) if (z != null) ApplyColor(z);
            StatesChanged?.Invoke();
        }

        /// <summary>Tâm khu (world): ô của khu gần trọng tâm nhất (khu hình chữ L vẫn đặt trong khu).</summary>
        public Vector3 ZoneCenter(int id)
        {
            var z = zones[id];
            Vector2 sum = Vector2.zero;
            foreach (var t in z.tiles) sum += new Vector2(t.x + 0.5f, t.y + 0.5f);
            Vector2 c = sum / Mathf.Max(1, z.tiles.Count);
            Vector2 best = c; float bd = float.MaxValue;
            foreach (var t in z.tiles)
            {
                var p = new Vector2(t.x + 0.5f, t.y + 0.5f);
                float d = (p - c).sqrMagnitude;
                if (d < bd) { bd = d; best = p; }
            }
            return transform.TransformPoint(origin + axisA * best.x + axisB * best.y);
        }

        void FindNeighbors()
        {
            foreach (var z in zones)
            {
                if (z == null) continue;
                foreach (var t in z.tiles)
                    for (int k = 0; k < 4; k++)
                    {
                        int a = t.x + (k == 0 ? 1 : k == 1 ? -1 : 0), b = t.y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                        if (tileToZone.TryGetValue(Key(a, b), out int other) && other != z.id) z.neighbors.Add(other);
                    }
            }
        }

        void Awake()
        {
            if (data == null) data = Resources.Load<TextAsset>("land_zones");
            if (data == null) { Debug.LogError("[Khu] Thiếu Resources/land_zones.txt"); enabled = false; return; }
            if (multiplyShader == null) multiplyShader = Shader.Find("LangCo/ZoneMultiply");
            if (material == null)
                material = new Material(multiplyShader != null ? multiplyShader : Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            Parse(data.text);
            foreach (var z in zones) if (z != null) z.renderer.sharedMaterial = material;
            FindNeighbors();
            foreach (var z in zones) if (z != null && z.state == ZoneState.Available) revealed.Add(z.id);
            RefreshAvailability();
        }

        void OnEnable() => EnhancedTouchSupport.Enable();
        void OnDisable() => EnhancedTouchSupport.Disable();

        // ---------- API ----------

        public void SetState(int id, ZoneState state)
        {
            if (id < 0 || id >= zones.Count) return;
            zones[id].state = state;
            ApplyColor(zones[id]);
        }

        /// <summary>Khu chứa điểm world này, -1 nếu ngoài các khu.</summary>
        public int ZoneAt(Vector3 worldPos)
        {
            Vector3 local = transform.InverseTransformPoint(worldPos);
            Vector3 g = worldToGrid.MultiplyPoint3x4(new Vector3(local.x - origin.x, local.y - origin.y, 0f));
            int a = Mathf.FloorToInt(g.x), b = Mathf.FloorToInt(g.y);
            return tileToZone.TryGetValue(Key(a, b), out int id) ? id : -1;
        }

        public void Flash(int id)
        {
            if (id < 0 || id >= zones.Count) return;
            zones[id].flash = 1f;
            zones[id].renderer.enabled = true;
        }

        // ---------- Dữ liệu & lưới ----------

        static int Key(int a, int b) => (a + 1000) * 4096 + (b + 1000);

        Vector3 Corner(int a, int b) => origin + axisA * a + axisB * b;

        void Parse(string text)
        {
            var ci = CultureInfo.InvariantCulture;
            var lines = text.Split('\n');
            var verts = new List<Vector3>();
            var tris = new List<int>();
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                var parts = line.Split(' ');
                if (parts[0] == "grid")
                {
                    origin = new Vector2(float.Parse(parts[1], ci), float.Parse(parts[2], ci));
                    axisA = new Vector2(float.Parse(parts[3], ci), float.Parse(parts[4], ci));
                    axisB = new Vector2(float.Parse(parts[5], ci), float.Parse(parts[6], ci));
                    var m = Matrix4x4.identity;
                    m.SetColumn(0, new Vector4(axisA.x, axisA.y, 0, 0));
                    m.SetColumn(1, new Vector4(axisB.x, axisB.y, 0, 0));
                    worldToGrid = m.inverse;
                    continue;
                }
                if (parts[0] != "zone") continue;

                var zone = new Zone { id = int.Parse(parts[1], ci), state = (ZoneState)int.Parse(parts[2], ci) };
                verts.Clear(); tris.Clear();
                for (int i = 3; i < parts.Length; i++)
                {
                    // "a:b0-b1" = 1 dải ô liền nhau
                    int colon = parts[i].IndexOf(':');
                    int dash = parts[i].IndexOf('-', colon + 2);
                    int a = int.Parse(parts[i].Substring(0, colon), ci);
                    int b0 = int.Parse(parts[i].Substring(colon + 1, dash - colon - 1), ci);
                    int b1 = int.Parse(parts[i].Substring(dash + 1), ci);
                    for (int b = b0; b <= b1; b++) { tileToZone[Key(a, b)] = zone.id; zone.tiles.Add(new Vector2Int(a, b)); }
                    zone.tileCount += b1 - b0 + 1;

                    int v = verts.Count;
                    verts.Add(Corner(a, b0)); verts.Add(Corner(a + 1, b0));
                    verts.Add(Corner(a + 1, b1 + 1)); verts.Add(Corner(a, b1 + 1));
                    tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
                    tris.Add(v); tris.Add(v + 2); tris.Add(v + 3);
                }

                var go = new GameObject($"Zone_{zone.id:00}");
                go.transform.SetParent(transform, false);
                zone.mesh = new Mesh { name = go.name };
                zone.mesh.SetVertices(verts);
                zone.mesh.SetTriangles(tris, 0);
                zone.colors = new Color[verts.Count];
                zone.mesh.colors = zone.colors;
                zone.mesh.RecalculateBounds();
                go.AddComponent<MeshFilter>().sharedMesh = zone.mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = material;
                mr.sortingOrder = sortingOrder;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                zone.renderer = mr;

                while (zones.Count <= zone.id) zones.Add(null);
                zones[zone.id] = zone;
            }
        }

        Color BaseColor(ZoneState s) =>
            s == ZoneState.Available ? availableTint :
            s == ZoneState.Locked ? lockedTint : new Color(1f, 1f, 1f, 0f);

        void ApplyColor(Zone z)
        {
            Color c = BaseColor(z.state);
            if (z.flash > 0f)
            {
                float t = z.flash * z.flash;
                c = new Color(Mathf.Lerp(c.r, tapFlash.r, t), Mathf.Lerp(c.g, tapFlash.g, t),
                              Mathf.Lerp(c.b, tapFlash.b, t), Mathf.Lerp(c.a, tapFlash.a, t));
            }
            for (int i = 0; i < z.colors.Length; i++) z.colors[i] = c;
            z.mesh.colors = z.colors;
            z.renderer.enabled = c.a > 0.001f;
        }

        // ---------- Chạm vào khu ----------

        void Update()
        {
            var pointer = Pointer.current;
            if (pointer != null)
            {
                Vector2 pos = pointer.position.ReadValue();
                if (pointer.press.wasPressedThisFrame)
                {
                    pressValid = !IsOverUI(pos);
                    pressPos = pos;
                }
                if (pointer.press.isPressed && pressValid)
                {
                    float slop = Screen.dpi > 0 ? Screen.dpi * 0.1f : 15f;
                    if ((pos - pressPos).sqrMagnitude > slop * slop || Touch.activeTouches.Count > 1) pressValid = false;
                }
                if (pointer.press.wasReleasedThisFrame && pressValid)
                {
                    pressValid = false;
                    var cam = Camera.main;
                    if (cam != null)
                    {
                        var world = cam.ScreenToWorldPoint(new Vector3(pos.x, pos.y, 0f));
                        int id = ZoneAt(world);
                        if (id >= 0 && tapEnabled) OnTap(id);
                    }
                }
            }

            float dt = Time.unscaledDeltaTime;
            foreach (var z in zones)
            {
                if (z == null || z.flash <= 0f) continue;
                z.flash = Mathf.Max(0f, z.flash - dt / Mathf.Max(0.01f, flashDuration));
                ApplyColor(z);
            }
        }

        void OnTap(int id)
        {
            string state = zones[id].state == ZoneState.Owned ? "đã sở hữu"
                         : zones[id].state == ZoneState.Available ? "mở được" : "đang khóa";
            Debug.Log($"[Khu] Chạm khu {id:00} ({zones[id].tileCount} ô, {state})");
            Flash(id);
            ZoneTapped?.Invoke(id);
        }

        bool IsOverUI(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            raycastResults.Clear();
            es.RaycastAll(new PointerEventData(es) { position = screenPos }, raycastResults);
            return raycastResults.Count > 0;
        }
    }
}
