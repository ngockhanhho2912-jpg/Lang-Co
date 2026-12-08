using System;
using System.Collections.Generic;
using LangCo.Gameplay;
using UnityEngine;
using Random = UnityEngine.Random;

namespace LangCo.Help
{
    /// <summary>
    /// Nhân vật / con vật / đồ vật của Giúp dân làng trên map (cùng tỉ lệ, cách xếp lớp như dân đi đường RoadWalkers).
    /// Vị trí tính theo toạ độ ô số thực (chân đứng). Các kiểu:
    /// - đứng thở, thỉnh thoảng quay; nhảy / lắc đầu / nhảy mừng / vẫy rồi mờ đi;
    /// - đi theo đường người chơi vẽ (FollowPath); đi lang thang quanh 1 chỗ (Wander: gà chạy, người đi dạo);
    /// - bị kéo theo ngón tay (SetGridPos); nấp sau nhà (SortOverride thấp hơn nhà); bay (vải: không bóng, lơ lửng);
    /// - "bụp" khi bị chạm trúng (Poof).
    /// </summary>
    public class HelpNpc : MonoBehaviour
    {
        public const float PeopleHeight = 0.42f;   // người: hơi to hơn dân đi đường (0,39 ô) để dễ thấy
        public const float AnimalHeight = 0.36f;

        RoadLayer roads;
        Transform body;
        SpriteRenderer sr, shadow;
        Vector2 pos;                 // toạ độ ô (số thực) của chân
        float phase, alpha, thankT = -1f, shakeT = -1f, hopT = -1f, nextTurn, poofT = -1f;
        bool leaving, facingRight;
        float heightCells;

        public Vector2Int Cell => new Vector2Int(Mathf.FloorToInt(pos.x), Mathf.FloorToInt(pos.y));
        public Vector2 GridPos => pos;
        /// <summary>Đỉnh đầu (toạ độ thế giới) — chỗ đặt bong bóng "!".</summary>
        public Vector3 Head => sr != null ? new Vector3(transform.position.x, sr.bounds.max.y, 0f) : transform.position;
        public Bounds SpriteBounds => sr != null ? sr.bounds : new Bounds(transform.position, Vector3.one * 0.1f);
        public bool Gone => this == null || leaving || poofT >= 0f;

        /// <summary>Thứ tự vẽ cố định (nấp sau nhà / bay trên mái); null = theo ô.</summary>
        public int? SortOverride;
        /// <summary>Lơ lửng (vải bay): không bóng, nhấp nhô.</summary>
        public bool Floating;
        /// <summary>Lật / dịch ảnh ra mép (nấp sau nhà, chỉ lộ nửa người).</summary>
        public Vector2 SpriteOffset;
        /// <summary>Nhấp nháy vàng (nhân vật / con vật người chơi cần chạm hoặc vẽ đường từ đó).</summary>
        public bool Blink;
        /// <summary>Con vật trong lời nhờ: nhảy tưng tưng liên tục cho dễ thấy (người dùng 08/12).</summary>
        public bool Bouncy;

        public static HelpNpc Create(Transform parent, RoadLayer roads, Material mat, Sprite sprite, bool animal, Vector2Int cell)
        {
            var n = Create(parent, roads, mat, sprite, animal ? AnimalHeight : PeopleHeight, new Vector2(cell.x + 0.5f, cell.y + 0.5f));
            n.Bouncy = animal; // con vật: nhảy tưng tưng cho dễ tìm
            return n;
        }

        public static HelpNpc Create(Transform parent, RoadLayer roads, Material mat, Sprite sprite, float heightCells, Vector2 gridPos)
        {
            var go = new GameObject("NguoiNhoGiup");
            go.transform.SetParent(parent, false);
            var n = go.AddComponent<HelpNpc>();
            n.roads = roads;
            n.pos = gridPos;
            n.heightCells = heightCells;
            n.body = new GameObject("Body").transform;
            n.body.SetParent(go.transform, false);
            var spr = new GameObject("Sprite").transform;
            spr.SetParent(n.body, false);
            n.sr = spr.gameObject.AddComponent<SpriteRenderer>();
            n.sr.sharedMaterial = mat;
            n.sr.sprite = sprite;
            var sh = new GameObject("Shadow").transform;
            sh.SetParent(go.transform, false);
            n.shadow = sh.gameObject.AddComponent<SpriteRenderer>();
            n.shadow.sprite = UI.MenuWalkers.Shadow();
            n.shadow.sharedMaterial = mat;
            n.phase = Random.value * 10f;
            n.facingRight = Random.value < 0.5f;
            n.nextTurn = Time.time + Random.Range(3f, 7f);
            n.Layout();
            return n;
        }

        /// <summary>Đúng rồi: nhảy 1 cái.</summary>
        public void Hop() => hopT = 0f;
        /// <summary>Sai rồi: lắc đầu.</summary>
        public void Shake() => shakeT = 0f;
        /// <summary>Giúp xong: nhảy mừng 3 cái rồi mờ đi.</summary>
        public void ThankAndLeave() { thankT = 0f; celebrate = false; StopMoving(); }
        /// <summary>Nhảy mừng liên tục (đứng trước nhà, chờ người chơi nhận thưởng).</summary>
        public void Celebrate(bool on) { celebrate = on; if (on) thankT = 0f; else thankT = -1f; }
        /// <summary>Bị chạm trúng (chạm nhanh): phồng lên rồi biến mất.</summary>
        public void Poof() { poofT = 0f; StopMoving(); }
        /// <summary>Mờ đi luôn (huỷ lời nhờ giữa chừng).</summary>
        public void FadeOut() { leaving = true; StopMoving(); }

        /// <summary>Mờ đi rồi hiện ra ở ô khác (vd. trước cửa nhà đích). Xong gọi onArrived.</summary>
        public void MoveTo(Vector2Int to, Action onArrived) { StopMoving(); teleportTo = new Vector2(to.x + 0.5f, to.y + 0.5f); teleporting = true; arrived = onArrived; }

        /// <summary>Đi lần lượt qua các ô (đường người chơi vẽ), tốc độ ô/giây.</summary>
        public void FollowPath(List<Vector2Int> cells, float speed, Action onArrived)
        {
            StopMoving();
            path = new List<Vector2>();
            foreach (var c in cells) path.Add(new Vector2(c.x + 0.5f, c.y + 0.5f));
            pathSpeed = speed; arrived = onArrived;
        }

        /// <summary>Đi lang thang quanh tâm (bán kính ô) trên các ô ok(a, b).</summary>
        public void Wander(Vector2 center, float radius, float speed, Func<int, int, bool> ok)
        {
            StopMoving();
            wanderCenter = center; wanderRadius = radius; wanderSpeed = speed; wanderOk = ok; wandering = true; wanderTarget = pos;
        }

        /// <summary>Kéo theo ngón tay (toạ độ ô số thực).</summary>
        public void SetGridPos(Vector2 p) { StopMoving(); pos = p; }

        public void StopMoving() { path = null; wandering = false; teleporting = false; }

        bool celebrate, teleporting, wandering;
        Vector2 teleportTo, wanderCenter, wanderTarget;
        float wanderRadius, wanderSpeed, pathSpeed, pause;
        Func<int, int, bool> wanderOk;
        List<Vector2> path;
        Action arrived;

        void Update()
        {
            float dt = Time.deltaTime;
            if (thankT >= 0f)
            {
                thankT += dt;
                if (!celebrate && thankT > 1.5f) leaving = true;
            }
            if (poofT >= 0f)
            {
                poofT += dt;
                alpha = Mathf.Max(0f, 1f - poofT / 0.35f);
                if (poofT > 0.35f) { Destroy(gameObject); return; }
            }
            else if (teleporting)
            {
                alpha -= dt / 0.35f;
                if (alpha <= 0f)
                {
                    alpha = 0f; teleporting = false; pos = teleportTo;
                    facingRight = false; // ảnh quay sang trái → nhìn ra phía người chơi
                    var cb = arrived; arrived = null; cb?.Invoke();
                }
            }
            else if (leaving)
            {
                alpha -= dt / 0.6f;
                if (alpha <= 0f) { Destroy(gameObject); return; }
            }
            else alpha = Mathf.Min(1f, alpha + dt / 0.5f);

            if (path != null) StepPath(dt);
            else if (wandering) StepWander(dt);
            else if (Time.time >= nextTurn && thankT < 0f) { facingRight = !facingRight; nextTurn = Time.time + Random.Range(3f, 7f); }

            if (hopT >= 0f) { hopT += dt; if (hopT > 0.4f) hopT = -1f; }
            if (shakeT >= 0f) { shakeT += dt; if (shakeT > 0.5f) shakeT = -1f; }
            Layout();
        }

        void StepPath(float dt)
        {
            if (path.Count == 0)
            {
                path = null;
                var cb = arrived; arrived = null; cb?.Invoke();
                return;
            }
            var to = path[0];
            var d = to - pos;
            float step = pathSpeed * dt;
            Face(d);
            if (d.magnitude <= step) { pos = to; path.RemoveAt(0); }
            else pos += d.normalized * step;
        }

        void StepWander(float dt)
        {
            if (pause > 0f) { pause -= dt; return; }
            var d = wanderTarget - pos;
            if (d.magnitude < 0.05f)
            {
                // chọn điểm mới trong vòng tròn, trên ô hợp lệ
                for (int i = 0; i < 12; i++)
                {
                    var p = wanderCenter + Random.insideUnitCircle * wanderRadius;
                    if (wanderOk == null || wanderOk(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y))) { wanderTarget = p; break; }
                }
                pause = Random.Range(0f, 0.6f);
                return;
            }
            float step = wanderSpeed * dt;
            Face(d);
            var next = d.magnitude <= step ? wanderTarget : pos + d.normalized * step;
            if (wanderOk != null && !wanderOk(Mathf.FloorToInt(next.x), Mathf.FloorToInt(next.y))) { wanderTarget = pos; return; }
            pos = next;
        }

        /// <summary>Hướng đi trên màn hình: +a = xuống-trái, +b = xuống-phải.</summary>
        void Face(Vector2 d)
        {
            float screenX = d.y - d.x;
            if (Mathf.Abs(screenX) > 0.01f) facingRight = screenX > 0f;
        }

        void Layout()
        {
            if (roads == null || sr == null) return;
            transform.position = roads.CellCorner(pos.x, pos.y);
            var sp = sr.sprite;
            float spriteH = sp != null ? sp.bounds.size.y : 1f, spriteW = sp != null ? sp.bounds.size.x : 1f;
            float k = roads.CellWidth * heightCells / Mathf.Max(1e-4f, spriteH);
            // ảnh nhân vật quay mặt sang trái; facingRight thì lật
            float poof = poofT >= 0f ? 1f + poofT * 1.6f : 1f;
            transform.localScale = new Vector3((facingRight ? -k : k) * poof, k * poof, 1f);

            float t = Time.time + phase;
            float lift = 0f, tilt = 0f, squash = 0f;
            if (thankT >= 0f) lift = Mathf.Abs(Mathf.Sin(thankT * Mathf.PI * 2f)) * 0.25f * spriteH;        // nhảy mừng
            else if (hopT >= 0f) lift = Mathf.Sin(hopT / 0.4f * Mathf.PI) * 0.18f * spriteH;
            else if (Bouncy && !Floating) { float bt = Mathf.Repeat(t * 1.6f, 1f); lift = Mathf.Sin(bt * Mathf.PI) * 0.45f * spriteH; squash = bt < 0.08f || bt > 0.92f ? -0.06f : 0f; } // nhảy tưng tưng
            else if (path != null || (wandering && pause <= 0f)) lift = Mathf.Abs(Mathf.Sin(t * 9f)) * 0.06f * spriteH; // bước đi
            else squash = (0.5f - 0.5f * Mathf.Cos(t * Mathf.PI * 2f / 2.6f)) * 0.025f;                    // thở
            if (Floating) { lift = spriteH * (0.9f + 0.25f * Mathf.Sin(t * 2.2f)); tilt = Mathf.Sin(t * 1.7f) * 12f; }
            if (shakeT >= 0f) tilt = Mathf.Sin(shakeT * 40f) * 6f * (1f - shakeT / 0.5f);
            body.localPosition = new Vector3(SpriteOffset.x * spriteW, lift + SpriteOffset.y * spriteH, 0f);
            body.localScale = new Vector3(1f - squash * 0.5f, 1f + squash, 1f);
            body.localEulerAngles = new Vector3(0f, 0f, tilt);
            sr.transform.localPosition = new Vector3(0f, spriteH * 0.5f, 0f); // bàn chân ở gốc
            shadow.transform.localScale = new Vector3(spriteW * 0.9f / 0.64f, spriteH * 0.1f / 0.32f, 1f);

            int order = SortOverride ?? 10 + (Mathf.FloorToInt(pos.x) + Mathf.FloorToInt(pos.y)) * 4 + 2;
            sr.sortingOrder = order;
            shadow.sortingOrder = order - 1;
            if (Blink)
            {
                float bk = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f);
                sr.color = new Color(1f, 1f - 0.15f * bk, 1f - 0.75f * bk, alpha);
                body.localScale *= 1f + 0.06f * bk;
            }
            else sr.color = new Color(1f, 1f, 1f, alpha);
            shadow.enabled = !Floating;
            shadow.color = new Color(0.2f, 0.1f, 0.05f, 0.28f * alpha);
        }
    }
}
