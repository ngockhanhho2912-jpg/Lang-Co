using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace LangCo.Gameplay
{
    /// <summary>
    /// Camera xem map: kéo để di chuyển, chụm 2 ngón (hoặc cuộn chuột) để zoom.
    /// Camera luôn bị giới hạn trong khung ảnh map, không bao giờ lộ ra ngoài mép.
    /// Thao tác bắt đầu trên nút/HUD sẽ không làm di chuyển map.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class MapCameraController : MonoBehaviour
    {
        [Tooltip("Object chứa map (1 ảnh hoặc nhiều mảnh ghép); camera bị giới hạn trong khung của nó")]
        public Transform map;

        [Header("Zoom")]
        [Tooltip("Zoom gần nhất: gấp bao nhiêu lần so với khi thấy trọn map. " +
                 "12 = mỗi ô đất hình thoi rộng ~1/7 màn hình (theo ảnh mẫu)")]
        public float closestZoom = 12f;
        [Tooltip("Zoom xa nhất: thấy bao nhiêu phần map (1 = vừa khít map, chỉ kéo được 1 chiều). " +
                 "Nhỏ hơn 1 thì lúc nào cũng kéo được cả 4 hướng. Lúc vào game camera ở mức này")]
        [Range(0.3f, 1f)] public float farthestVisible = 0.8f;
        [Tooltip("Mỗi nấc cuộn chuột zoom bao nhiêu")]
        public float scrollStep = 0.15f;

        [Header("Di chuyển")]
        [Tooltip("Độ trượt sau khi thả tay (càng lớn càng nhanh dừng)")]
        public float inertiaDamping = 5f;

        /// <summary>
        /// Đang vẽ (làm đường): 1 ngón / chuột trái dành cho vẽ, KHÔNG kéo map.
        /// Di map bằng 2 ngón (chụm vẫn zoom) hoặc chuột phải / chuột giữa.
        /// </summary>
        [HideInInspector] public bool paintMode;

        Camera cam;
        Bounds bounds;
        float minSize, maxSize, lastAspect;
        Vector3 velocity;
        readonly HashSet<int> uiTouches = new HashSet<int>();
        bool mouseDragging;
        Vector2 lastMousePos;
        readonly List<RaycastResult> raycastResults = new List<RaycastResult>();

        void Awake() => cam = GetComponent<Camera>();
        void OnEnable() => EnhancedTouchSupport.Enable();
        void OnDisable() => EnhancedTouchSupport.Disable();

        void Start()
        {
            cam.orthographic = true;
            if (map != null) bounds = MapBounds(map);
            RecalculateLimits();
            cam.orthographicSize = maxSize; // vào game ở mức xa nhất
            transform.position = new Vector3(bounds.center.x, bounds.center.y, transform.position.z);
            Clamp();
        }

        /// <summary>Khung bao trọn mọi mảnh ảnh của map.</summary>
        static Bounds MapBounds(Transform root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(root.position, Vector3.one);
            var b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        void RecalculateLimits()
        {
            lastAspect = cam.aspect;
            // Kích thước khi thấy trọn map (theo chiều nào chạm mép trước)
            float fitSize = Mathf.Min(bounds.extents.y, bounds.extents.x / cam.aspect);
            maxSize = fitSize * farthestVisible;        // xa nhất: chừa chỗ để kéo cả 4 hướng
            minSize = fitSize / Mathf.Max(1f, closestZoom); // gần nhất
            cam.orthographicSize = Mathf.Clamp(cam.orthographicSize, minSize, maxSize);
        }

        void LateUpdate()
        {
            if (map == null) return;
            if (!Mathf.Approximately(cam.aspect, lastAspect)) RecalculateLimits();

            float dt = Time.unscaledDeltaTime;
            var touches = ActiveMapTouches();

            if (touches.Count >= 2) Pinch(touches[0], touches[1]);
            else if (touches.Count == 1 && !paintMode) Drag(touches[0].screenPosition - touches[0].delta, touches[0].screenPosition, dt);
            else if (touches.Count == 1) velocity = Vector3.zero; // đang vẽ đường bằng 1 ngón
            else if (!HandleMouse(dt)) Glide(dt);

            HandleKeyboardZoom(dt);
            Clamp();
        }

        /// <summary>
        /// Zoom bằng phím (để test trong Device Simulator — ở đó chuột chỉ giả 1 ngón tay,
        /// không chụm 2 ngón được và con lăn chuột không vào game). E / + : gần hơn, Q / - : xa hơn.
        /// </summary>
        void HandleKeyboardZoom(float dt)
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            float dir = 0f;
            if (kb.eKey.isPressed || kb.equalsKey.isPressed || kb.numpadPlusKey.isPressed) dir -= 1f;
            if (kb.qKey.isPressed || kb.minusKey.isPressed || kb.numpadMinusKey.isPressed) dir += 1f;
            if (dir == 0f) return;
            // Zoom quanh tâm màn hình, tốc độ đều theo thời gian
            cam.orthographicSize = Mathf.Clamp(cam.orthographicSize * Mathf.Exp(dir * 1.5f * dt), minSize, maxSize);
        }

        // ---------- Cảm ứng ----------

        readonly List<Touch> mapTouches = new List<Touch>(4);

        List<Touch> ActiveMapTouches()
        {
            mapTouches.Clear();
            foreach (var t in Touch.activeTouches)
            {
                if (t.phase == TouchPhase.Began && IsOverUI(t.screenPosition)) uiTouches.Add(t.touchId);
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                {
                    uiTouches.Remove(t.touchId);
                    continue;
                }
                if (!uiTouches.Contains(t.touchId)) mapTouches.Add(t);
            }
            return mapTouches;
        }

        void Pinch(Touch a, Touch b)
        {
            Vector2 pa = a.screenPosition, pb = b.screenPosition;
            Vector2 prevA = pa - a.delta, prevB = pb - b.delta;
            float prevDist = Vector2.Distance(prevA, prevB);
            float curDist = Vector2.Distance(pa, pb);
            if (prevDist < 1f || curDist < 1f) return;

            Vector3 anchorBefore = ScreenToWorld((prevA + prevB) * 0.5f);
            cam.orthographicSize = Mathf.Clamp(cam.orthographicSize * prevDist / curDist, minSize, maxSize);
            Vector3 anchorAfter = ScreenToWorld((pa + pb) * 0.5f);
            transform.position += anchorBefore - anchorAfter; // điểm giữa 2 ngón đứng yên dưới tay
            velocity = Vector3.zero;
        }

        void Drag(Vector2 from, Vector2 to, float dt)
        {
            Vector3 move = ScreenToWorld(from) - ScreenToWorld(to);
            transform.position += move;
            if (dt > 0f) velocity = Vector3.Lerp(velocity, move / dt, 0.5f);
        }

        void Glide(float dt)
        {
            if (velocity.sqrMagnitude < 0.0001f) { velocity = Vector3.zero; return; }
            transform.position += velocity * dt;
            velocity *= Mathf.Exp(-inertiaDamping * dt);
        }

        // ---------- Chuột (Editor / PC) ----------

        bool HandleMouse(float dt)
        {
            var mouse = Mouse.current;
            if (mouse == null) return false;
            Vector2 pos = mouse.position.ReadValue();

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f && !IsOverUI(pos))
            {
                Vector3 before = ScreenToWorld(pos);
                float factor = Mathf.Pow(1f - scrollStep, Mathf.Sign(scroll));
                cam.orthographicSize = Mathf.Clamp(cam.orthographicSize * factor, minSize, maxSize);
                transform.position += before - ScreenToWorld(pos); // zoom về phía con trỏ
            }

            // Đang vẽ đường: chuột trái để vẽ, kéo map bằng chuột phải / giữa
            bool pressed = paintMode ? mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame
                                     : mouse.leftButton.wasPressedThisFrame;
            bool held = paintMode ? mouse.rightButton.isPressed || mouse.middleButton.isPressed
                                  : mouse.leftButton.isPressed;
            if (pressed) mouseDragging = !IsOverUI(pos);
            if (!held) mouseDragging = false;

            if (mouseDragging)
            {
                Drag(lastMousePos, pos, dt);
                lastMousePos = pos;
                return true;
            }
            lastMousePos = pos;
            return false;
        }

        // ---------- Tiện ích ----------

        Vector3 ScreenToWorld(Vector2 screen)
        {
            var p = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f));
            p.z = 0f;
            return p;
        }

        bool IsOverUI(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            raycastResults.Clear();
            es.RaycastAll(new PointerEventData(es) { position = screenPos }, raycastResults);
            return raycastResults.Count > 0;
        }

        void Clamp()
        {
            float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
            var p = transform.position;
            float minX = bounds.min.x + halfW, maxX = bounds.max.x - halfW;
            float minY = bounds.min.y + halfH, maxY = bounds.max.y - halfH;
            float x = minX <= maxX ? Mathf.Clamp(p.x, minX, maxX) : bounds.center.x;
            float y = minY <= maxY ? Mathf.Clamp(p.y, minY, maxY) : bounds.center.y;
            if (!Mathf.Approximately(x, p.x)) velocity.x = 0f;
            if (!Mathf.Approximately(y, p.y)) velocity.y = 0f;
            transform.position = new Vector3(x, y, p.z);
        }
    }
}
