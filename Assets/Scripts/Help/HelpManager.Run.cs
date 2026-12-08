using System;
using System.Collections;
using System.Collections.Generic;
using LangCo.Analytics;
using LangCo.Gameplay;
using LangCo.Shop;
using LangCo.Tutorial;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using MB = LangCo.Gameplay.BuildingLayer.MapBuilding;

namespace LangCo.Help
{
    /// <summary>
    /// Chạy 10 kiểu thao tác của lời nhờ (docs mục 3) + lời nhờ ghép (HELP_35 chạm nhà → vẽ đường, HELP_37 tìm bé → vẽ đường,
    /// HELP_38 trồng cây + lát gạch). Lần đầu gặp mỗi kiểu: trưởng thôn hướng dẫn 1 câu (bấm Tiếp tục).
    /// Bấm X trên thanh việc = "Để sau": dừng, bong bóng vẫn còn.
    /// </summary>
    public partial class HelpManager
    {
        Live active;
        Coroutine runCo;
        Vector2 runStartPos;
        string runText;
        float runFactor = 1f;

        // Firebase: số liệu chi tiết của lần giúp đang chạy (-1 = không áp dụng cho kiểu thao tác này)
        float trkStart;
        int trkTaps = -1, trkTapsReq = -1, trkWrong = -1, trkHint = -1, trkCollected = -1, trkCollectReq = -1;
        float trkPathRatio = -1f;

        void TrackHelpComplete(HelpQuest q, bool repeat, float factor, bool gives, int xp, int happy)
        {
            Tracking.HelpComplete(new HelpResult
            {
                HelpId = q.id,
                ActionType = TrkGame.Actions(q.actions),
                Difficulty = TrkGame.Difficulty(q.difficulty),
                IsRepeat = repeat,
                IsRare = q.rare,
                DurationSeconds = Time.unscaledTime - trkStart,
                RewardPercent = factor * 100f,
                XpGiven = gives,
                Xp = xp,
                Happiness = happy,
                TapsDone = trkTaps,
                TapsRequired = trkTapsReq,
                PathRatio = trkPathRatio,
                WrongTaps = trkWrong,
                HintUsed = trkHint,
                CollectedCount = trkCollected,
                CollectRequired = trkCollectReq
            });
        }
        readonly List<HelpNpc> extras = new List<HelpNpc>();
        readonly Dictionary<int, HelpNpc> actorNpcs = new Dictionary<int, HelpNpc>();
        readonly List<object> lit = new List<object>();
        readonly List<Vector2Int> drawPath = new List<Vector2Int>();
        LineRenderer line;
        readonly List<float> collects = new List<float>();
        bool countCollects;
        readonly Dictionary<Vector2Int, int> cellOrigin = new Dictionary<Vector2Int, int>(); // ô đường đổi trong lúc làm: loại cũ
        bool watchingCells;
        TutorialOverlay tutOverlay;
        bool tutTapped;
        readonly List<RaycastResult> uiHits = new List<RaycastResult>();

        static readonly Color Good = new Color(0.25f, 0.62f, 0.2f);
        static readonly Color Bad = new Color(0.75f, 0.18f, 0.12f);

        // =====================================================================
        // Bắt đầu / dừng
        // =====================================================================

        void StartHelp(Live l)
        {
            if (active != null || l == null || l.npc == null) return;
            var q = catalog.Get(l.data.quest);
            if (q == null) return;
            if (!TargetsExist(l.data))
            {
                ui.Toast("Công trình trong lời nhờ không còn trên bản đồ nữa.", 3f);
                Tracking.HelpBubbleDropped(l.data.quest, "target_removed");
                RemoveLive(l, false);
                return;
            }
            if (camCtrl == null) camCtrl = FindFirstObjectByType<MapCameraController>();
            active = l;
            runStartPos = l.npc.GridPos;
            runText = l.data.guide;
            runFactor = 1f;
            trkStart = Time.unscaledTime;
            trkTaps = trkTapsReq = trkWrong = trkHint = trkCollected = trkCollectReq = -1;
            trkPathRatio = -1f;
            Tracking.HelpStart(q.id, TrkGame.Actions(q.actions), TrkGame.Difficulty(q.difficulty), state.levelDone.Contains(q.id),
                               Math.Max(0, (DateTime.UtcNow.Ticks - l.data.createdUtc) / (double)TimeSpan.TicksPerMinute));
            ui.ShowTaskBar(runText, () => { AudioManager.PlayClick(); StopHelp(); });

            // làm sáng công trình đích (chạm đúng nhà: không — lộ đáp án)
            lit.Clear();
            if (!q.actions.Contains(HelpAction.CN))
            {
                var list = buildings.HelpBuildings();
                for (int i = 0; i < l.data.targets.Count; i++) { var m = Find(l.data, i, list); if (m.HasValue) lit.Add(m.Value.handle); }
            }
            Debug.Log($"[Giúp dân] Bắt đầu giúp {q.id} {q.title}");
            runCo = StartCoroutine(Run(l, q));
        }

        /// <summary>"Để sau": dừng giữa chừng, bong bóng giữ nguyên, nhân vật về chỗ cũ.</summary>
        void StopHelp()
        {
            if (active == null) return;
            Debug.Log($"[Giúp dân] Để sau: {active.data.quest}");
            EndRun(false);
        }

        void EndRun(bool keepNpc)
        {
            if (runCo != null) { StopCoroutine(runCo); runCo = null; }
            if (buildings != null) { buildings.helpTapInterceptor = null; buildings.helpBlockTaps = false; buildings.helpUpgradeFactor = null; }
            if (camCtrl != null) camCtrl.paintMode = false;
            countCollects = false;
            counterLine = null;
            WatchCells(false);
            foreach (var h in lit) buildings.HelpTint(h, Color.white);
            lit.Clear();
            ClearLine();
            foreach (var e in extras) if (e != null) e.FadeOut();
            extras.Clear();
            actorNpcs.Clear();
            if (tutOverlay != null) tutOverlay.Hide();
            ui.HideTaskBar();
            if (active != null && active.npc != null && !keepNpc) active.npc.SetGridPos(runStartPos);
            active = null;
        }

        /// <summary>Mỗi khung hình: công trình đích nhấp nháy sáng.</summary>
        void UpdateRun()
        {
            if (active == null || lit.Count == 0) return;
            float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
            var c = Color.Lerp(Color.white, new Color(1f, 0.86f, 0.45f), k);
            foreach (var h in lit) buildings.HelpTint(h, c);
        }

        void OnCollected(ShopItem item, long profit)
        {
            if (countCollects && profit > 0) collects.Add(Time.unscaledTime);
        }

        // =====================================================================
        // Kịch bản từng lời nhờ
        // =====================================================================

        IEnumerator Run(Live l, HelpQuest q)
        {
            var b = l.data;
            yield return null;
            var t0 = b.targets.Count > 0 ? Target(b, 0) : null;
            if (t0.HasValue && !q.actions.Contains(HelpAction.CN) && !q.actions.Contains(HelpAction.VD))
                StartCoroutine(PanTo(t0.Value.bounds.center, 0.4f));

            switch (q.id)
            {
                case "HELP_35": // chạm đúng nhà chủ bò → vẽ đường dắt bò về
                    yield return Teach(HelpAction.CN);
                    yield return StageTap(b, new List<int> { 0 }, false);
                    yield return Teach(HelpAction.VD);
                    yield return StageDraw(b);
                    break;
                case "HELP_37": // tìm bé đang nấp → vẽ đường đưa về nhà
                    yield return Teach(HelpAction.CH);
                    yield return StageHide(b, false, true);
                    yield return Teach(HelpAction.VD);
                    yield return StageDraw(b);
                    break;
                case "HELP_38": // trồng cây + lát gạch bờ suối
                    yield return Teach(HelpAction.TC);
                    yield return Teach(HelpAction.LG);
                    yield return StageStreamSide(b);
                    break;
                default:
                {
                    var a = q.actions.Count > 0 ? q.actions[0] : HelpAction.CN;
                    yield return Teach(a);
                    switch (a)
                    {
                        case HelpAction.VD: yield return StageDraw(b); break;
                        case HelpAction.CN:
                            var idx = new List<int>();
                            for (int i = 0; i < b.targets.Count; i++) idx.Add(i);
                            yield return StageTap(b, idx, q.id == "HELP_30");
                            break;
                        case HelpAction.TC: yield return StageTrees(b); break;
                        case HelpAction.LG: yield return StageBricks(b); break;
                        case HelpAction.DS: yield return StageStream(b); break;
                        case HelpAction.NC: yield return StageUpgrade(b); break;
                        case HelpAction.TT: yield return StageCollect(b); break;
                        case HelpAction.DC: yield return StageMove(b); break;
                        case HelpAction.KD: yield return StageDrag(b); break;
                        case HelpAction.CH:
                            if (q.id == "HELP_25") yield return StageCat(b);
                            else if (q.id == "HELP_18" || q.id == "HELP_44") yield return StageHide(b, true, false);
                            else yield return StageCritters(b);
                            break;
                    }
                    break;
                }
            }

            runCo = null;
            Complete(runFactor, HomeOf(b));
        }

        MB? HomeOf(Bubble b)
        {
            for (int i = b.legs.Count - 1; i >= 0; i--) if (b.legs[i].end >= 0) return Target(b, b.legs[i].end);
            return b.targets.Count > 0 ? Target(b, 0) : null;
        }

        /// <summary>Dòng đếm luôn hiện trên thanh nhiệm vụ (vd. HELP_49 "Đã về tới nhà 2/4 người"); null = không có.</summary>
        string counterLine;
        string lastExtra;

        void Progress(string extra)
        {
            lastExtra = extra;
            string t = runText;
            if (!string.IsNullOrEmpty(counterLine)) t += "\n<b>" + counterLine + "</b>";
            if (!string.IsNullOrEmpty(extra)) t += "\n<b>" + extra + "</b>";
            ui.SetTaskText(t);
        }

        void Flash(string text) { ui.FlashTask(Talk(active != null ? active.data : null, text), runText); AudioManager.PlayClick(); }

        void NpcHop() { if (active != null && active.npc != null) active.npc.Hop(); }
        void NpcShake() { if (active != null && active.npc != null) active.npc.Shake(); }

        // =====================================================================
        // Hướng dẫn lần đầu
        // =====================================================================

        static string TeachText(HelpAction a)
        {
            switch (a)
            {
                case HelpAction.VD: return "Chạm 1 cái vào nhân vật đang nhấp nháy vàng để bắt đầu vẽ, rồi kéo ngón tay men theo những ô đường đã xây tới chỗ cần đến. Muốn sang bờ suối bên kia phải vẽ đi qua cầu, không lội qua suối. Kéo lùi lại để xoá bớt. Chưa chạm nhân vật thì kéo ngón tay là di chuyển bản đồ.";
                case HelpAction.CN: return "Đọc lời tả rồi chạm vào đúng công trình đó trên bản đồ. Nhà giống hệt nhau thì nhìn manh mối: cây bên cạnh, bờ suối, nhà hai bên.";
                case HelpAction.TC: return "Mở Cửa hàng, mua cây rồi đặt sát công trình đang sáng. Cây chỉ trồng được trên nền đất hoặc nền rơm, không trồng trên gạch.";
                case HelpAction.LG: return "Mở thanh Làm đường, chọn Gạch, tô vào các ô cần lát (lát được cả ô có công trình đứng trên) rồi bấm xác nhận.";
                case HelpAction.DS: return "Mở thanh Làm đường, chọn Suối, tô các ô liền nhau rồi bấm xác nhận.";
                case HelpAction.CH: return "Chạm thật nhanh vào từng thứ đang chạy quanh làng trước khi hết giờ.";
                case HelpAction.KD: return "Giữ ngón tay lên cư dân đang đi dạo (người nào cũng được), kéo rồi thả vào công trình đang sáng.";
                case HelpAction.NC: return "Chạm vào từng nhà đang sáng để nâng cấp — giá đã được giảm 20%. Mỗi nhà chỉ cần nâng 1 cấp; nâng xong nhà này thì sang nhà sáng còn lại.";
                case HelpAction.TT: return "Chạm thật nhanh vào các công trình đang có tiền để thu.";
                case HelpAction.DC: return "Chạm vào cây đang sáng, chọn Di chuyển rồi đặt nó ra xa nhà (hoặc cất vào kho).";
            }
            return "";
        }

        IEnumerator Teach(HelpAction a)
        {
            if (state.seen.Contains(a.ToString())) yield break;
            var o = Overlay();
            if (o == null) yield break;
            ui.SetTaskBarVisible(false);
            tutTapped = false;
            o.Show(TeachText(a), blockInput: false, tapToContinue: true, top: false, isTip: true, showSkip: false, noDim: true);
            o.LetMapThrough(); // người dùng 08/12: đang hiện hướng dẫn vẫn zoom / kéo bản đồ được
            while (!tutTapped && o.Visible) yield return null;
            Tracking.HelpTutorial(a.ToString(), false);
            o.Hide();
            ui.SetTaskBarVisible(true);
            yield return null; // cú chạm "Tiếp tục" không tính vào thao tác
        }

        TutorialOverlay Overlay()
        {
            if (tutOverlay != null) return tutOverlay;
            var cv = hud.GetComponentInParent<Canvas>();
            if (cv == null) return null;
            var seq = Resources.Load<TutorialSequence>(TutorialManager.SequencePath);
            var holder = new GameObject("HelpTutorial");
            holder.transform.SetParent(transform, false);
            tutOverlay = holder.AddComponent<TutorialOverlay>();
            tutOverlay.Build(cv.rootCanvas, hud.levelText != null ? hud.levelText.font : null,
                             seq != null ? seq.guideSprite : null, seq != null ? seq.guideName : "Trưởng thôn", seq != null ? seq.pointerSprite : null);
            tutOverlay.Tapped += () => tutTapped = true;
            tutOverlay.Hide();
            return tutOverlay;
        }

        // =====================================================================
        // Chạm / toạ độ
        // =====================================================================

        static Vector2 ScreenPos => Pointer.current != null ? Pointer.current.position.ReadValue() : Vector2.zero;
        static bool PressedNow => Pointer.current != null && Pointer.current.press.wasPressedThisFrame;
        static bool Held => Pointer.current != null && Pointer.current.press.isPressed;
        static bool ReleasedNow => Pointer.current != null && Pointer.current.press.wasReleasedThisFrame;
        static int Fingers => Touch.activeTouches.Count;

        bool OverUI(Vector2 p)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            uiHits.Clear();
            es.RaycastAll(new PointerEventData(es) { position = p }, uiHits);
            return uiHits.Count > 0;
        }

        static Vector3 World(Vector2 s)
        {
            var cam = Camera.main;
            if (cam == null) return Vector3.zero;
            var w = cam.ScreenToWorldPoint(new Vector3(s.x, s.y, 0f));
            w.z = 0f;
            return w;
        }

        /// <summary>Toạ độ ô (số thực) của 1 điểm thế giới (nghịch đảo RoadLayer.CellCorner).</summary>
        Vector2 GridOf(Vector3 w)
        {
            Vector3 o = roads.CellCorner(0f, 0f), A = roads.CellCorner(1f, 0f) - o, B = roads.CellCorner(0f, 1f) - o, d = w - o;
            float det = A.x * B.y - A.y * B.x;
            if (Mathf.Abs(det) < 1e-6f) return Vector2.zero;
            return new Vector2((d.x * B.y - d.y * B.x) / det, (A.x * d.y - A.y * d.x) / det);
        }

        Vector2Int CellOf(Vector2 screen)
        {
            var g = GridOf(World(screen));
            return new Vector2Int(Mathf.FloorToInt(g.x), Mathf.FloorToInt(g.y));
        }

        Vector2 tapStart;
        bool tapOk;

        /// <summary>Chạm nhả (không kéo) trên bản đồ.</summary>
        bool TappedMap(out Vector2 pos)
        {
            pos = ScreenPos;
            if (PressedNow) { tapOk = !OverUI(pos) && Fingers <= 1; tapStart = pos; }
            if (tapOk && Held)
            {
                float slop = Screen.dpi > 0 ? Screen.dpi * 0.12f : 18f;
                if ((pos - tapStart).sqrMagnitude > slop * slop || Fingers > 1) tapOk = false;
            }
            if (ReleasedNow && tapOk) { tapOk = false; return true; }
            return false;
        }

        /// <summary>Nhân vật gần nhất dưới ngón tay (khung ảnh nới rộng cho dễ chạm).</summary>
        HelpNpc HitNpc(IEnumerable<HelpNpc> list, Vector2 screen)
        {
            var w = World(screen);
            HelpNpc best = null; float bestD = float.MaxValue;
            float pad = roads.CellWidth * 0.25f;
            foreach (var n in list)
            {
                if (n == null || n.Gone) continue;
                var bb = n.SpriteBounds;
                bb.Expand(new Vector3(Mathf.Max(bb.size.x * 0.4f, pad), Mathf.Max(bb.size.y * 0.3f, pad), 100f));
                if (!bb.Contains(new Vector3(w.x, w.y, bb.center.z))) continue;
                float d = ((Vector2)bb.center - (Vector2)w).sqrMagnitude;
                if (d < bestD) { bestD = d; best = n; }
            }
            return best;
        }

        static int Gap(RectInt a, RectInt b)
        {
            int dx = Mathf.Max(0, Mathf.Max(a.xMin - (b.xMax - 1), b.xMin - (a.xMax - 1)));
            int dy = Mathf.Max(0, Mathf.Max(a.yMin - (b.yMax - 1), b.yMin - (a.yMax - 1)));
            return Mathf.Max(dx, dy);
        }

        MB? ByHandle(object h)
        {
            foreach (var m in buildings.HelpBuildings()) if (ReferenceEquals(m.handle, h)) return m;
            return null;
        }

        Vector2 FootCenter(RectInt f) => new Vector2(f.xMin + f.width * 0.5f, f.yMin + f.height * 0.5f);

        HelpNpc ActorNpc(Bubble b, int i)
        {
            if (actorNpcs.TryGetValue(i, out var n) && n != null) return n;
            var a = b.actors[i];
            n = HelpNpc.Create(npcRoot, roads, buildings.spriteMaterial, Resources.Load<Sprite>(a.sprite), a.animal, new Vector2Int(a.ca, a.cb));
            extras.Add(n);
            actorNpcs[i] = n;
            return n;
        }

        HelpNpc Spawn(string sprite, bool animal, Vector2 grid)
        {
            var n = HelpNpc.Create(npcRoot, roads, buildings.spriteMaterial, Resources.Load<Sprite>(sprite), animal ? HelpNpc.AnimalHeight : HelpNpc.PeopleHeight, grid);
            n.Bouncy = animal;
            extras.Add(n);
            return n;
        }

        /// <summary>Điểm ngẫu nhiên hợp lệ quanh tâm (cho gà chạy, người đi dạo).</summary>
        static Vector2 RandomSpot(Vector2 center, float radius, Func<int, int, bool> ok)
        {
            for (int i = 0; i < 40; i++)
            {
                var p = center + Random.insideUnitCircle * radius;
                if (ok(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y))) return p;
            }
            // quanh đó ít chỗ: dò từng vòng ra xa
            int cx = Mathf.FloorToInt(center.x), cy = Mathf.FloorToInt(center.y);
            for (int r = 1; r <= radius + 6; r++)
                for (int a = cx - r; a <= cx + r; a++)
                    for (int c = cy - r; c <= cy + r; c++)
                        if (Mathf.Max(Mathf.Abs(a - cx), Mathf.Abs(c - cy)) == r && ok(a, c)) return new Vector2(a + 0.5f, c + 0.5f);
            return center;
        }

        /// <summary>
        /// Ô gà / người chạy được: đất đã mở, không có công trình, và KHÔNG bị công trình nào che (người dùng 08/12:
        /// gà không được chạy ra sau nhà, người chơi phải thấy để chạm). Vải bay lơ lửng trên mái: chỉ cần trong đất đã mở.
        /// </summary>
        Func<int, int, bool> SeeOk(bool flying)
        {
            if (flying) return (a, c) => roads.IsLand(a, c);
            var list = buildings.HelpBuildings();
            var cache = new Dictionary<Vector2Int, bool>();
            return (a, c) =>
            {
                var k = new Vector2Int(a, c);
                if (cache.TryGetValue(k, out bool v)) return v;
                v = roads.IsLand(a, c) && !buildings.HelpCellBlocked(a, c, false) && Visible(k, list);
                cache[k] = v;
                return v;
            };
        }

        // =====================================================================
        // CN — Chạm đúng nhà
        // =====================================================================

        IEnumerator StageTap(Bubble b, List<int> idx, bool reveal)
        {
            var left = new List<int>(idx);
            int total = left.Count, wrong = 0;
            if (trkWrong < 0) trkWrong = 0;
            if (reveal && trkHint < 0) trkHint = 0;
            MB? tapped = null;
            buildings.helpTapInterceptor = m => { tapped = m; return true; };
            // nhiều thư (HELP_10, 30): thanh việc chỉ hiện lá thư đang giao, xong thư này thì sang thư kế (người dùng 08/12)
            string Letter(int i) => b.quest == "HELP_30" ? NamedDesc(b, i) : "nhà " + FullDesc(b, i);
            void ShowLetter()
            {
                if (total <= 1 || left.Count == 0) { Progress(null); return; }
                int k = idx.IndexOf(left[0]) + 1;
                ui.SetTaskText($"<b>Thư {k}/{total}</b> (đã giao {total - left.Count}/{total}): {Letter(left[0])}.");
            }
            ShowLetter();
            while (left.Count > 0)
            {
                if (tapped.HasValue)
                {
                    var m = tapped.Value; tapped = null;
                    var list = buildings.HelpBuildings();
                    int hit = left.FindIndex(i => { var t = Find(b, i, list); return t.HasValue && ReferenceEquals(t.Value.handle, m.handle); });
                    if (hit >= 0)
                    {
                        left.RemoveAt(hit);
                        NpcHop();
                        ui.FloatText(new Vector3(m.bounds.center.x, m.bounds.max.y, 0f),
                                     total > 1 && left.Count > 0 ? $"Đúng rồi! Sang thư {idx.IndexOf(left[0]) + 1}" : "Đúng rồi!", Good);
                        AudioManager.PlayReward();
                        if (!lit.Contains(m.handle)) lit.Add(m.handle);
                        ShowLetter();
                    }
                    else
                    {
                        wrong++;
                        trkWrong = Math.Max(0, trkWrong) + 1;
                        NpcShake();
                        bool sameKind = left.Exists(i => HelpClues.Look(b.targets[i]) == HelpClues.Look(m.item.id));
                        string say;
                        if (sameKind) say = "Nhà này trông giống nhưng chưa phải — nhìn kỹ dữ kiện phụ nhé!";
                        else if (total > 1) say = $"Chưa đúng rồi! Thư này gửi {Letter(left[0])}.";
                        else say = string.Format(HelpTexts.WrongTap[Random.Range(0, HelpTexts.WrongTap.Length)], FullDesc(b, left[0]));
                        Flash(say);
                        if (reveal && wrong >= 3 && left.Count > 0)
                        {
                            // HELP_30: sai quá 3 lần thì bác đưa thư chỉ luôn
                            wrong = 0;
                            trkHint = 1;
                            var t = Find(b, left[0], list);
                            if (t.HasValue)
                            {
                                if (!lit.Contains(t.Value.handle)) lit.Add(t.Value.handle);
                                StartCoroutine(PanTo(t.Value.bounds.center, 0.4f));
                                Flash("Để tôi chỉ cho: là công trình đang sáng kia kìa!");
                            }
                        }
                    }
                }
                yield return null;
            }
            buildings.helpTapInterceptor = null;
            yield return new WaitForSeconds(0.4f);
        }

        // =====================================================================
        // VD — Vẽ đường
        // =====================================================================

        IEnumerator StageDraw(Bubble b)
        {
            buildings.helpBlockTaps = true;
            if (camCtrl != null) camCtrl.paintMode = false; // chỉ khoá (vẽ) sau khi chạm vào nhân vật
            // sau khi chạm / tìm xong (HELP_35, 37): công trình đích sáng lên
            var all0 = buildings.HelpBuildings();
            foreach (var leg in b.legs)
            {
                var e = Find(b, leg.end, all0);
                if (e.HasValue && !lit.Contains(e.Value.handle)) lit.Add(e.Value.handle);
            }

            var ends = new List<Vector2Int>();
            int walking = 0;
            // 08/12: nhiều người / con vật (vd. HELP_49 4 người con cháu): đếm số đã về tới nơi, luôn hiện trên thanh nhiệm vụ
            int total = 0, arrived = 0;
            foreach (var leg in b.legs) if (leg.actor >= 0) total++;
            bool counting = total > 1;
            string unit = b.quest == "HELP_49" ? "Người con cháu đã về tới nhà" : "Đã tới nơi";
            void Count() { counterLine = counting ? $"{unit}: {arrived}/{total}" : null; Progress(lastExtra); }
            if (counting) { counterLine = $"{unit}: 0/{total}"; Progress(null); }
            for (int li = 0; li < b.legs.Count; li++)
            {
                var leg = b.legs[li];
                var who = leg.actor < 0 ? active.npc : ActorNpc(b, leg.actor);
                if (who == null) continue;
                who.Hop();
                who.Blink = true;
                yield return PanTo(who.transform.position, 0.35f);
                List<Vector2Int> done = null;
                yield return DrawLeg(b, leg, who, ends, p => done = p);
                who.Blink = false;
                if (camCtrl != null) camCtrl.paintMode = false;
                if (done == null) continue;
                ends.Add(done[done.Count - 1]);
                if (leg.shortest)
                {
                    var best = ShortestFor(b, leg, who.Cell);
                    if (best != null && best.Count > 0) trkPathRatio = Mathf.Max(trkPathRatio, (float)done.Count / best.Count);
                    if (best != null && done.Count > best.Count * catalog.longPathRatio)
                    {
                        runFactor = Mathf.Min(runFactor, 0.8f);
                        Flash($"Đường dài quá (đường ngắn nhất chỉ {best.Count} ô) — chỉ được 80% thưởng.");
                    }
                }
                walking++;
                bool isActor = leg.actor >= 0;
                who.FollowPath(done, 3.2f, () =>
                {
                    walking--;
                    if (isActor && counting && active != null) { arrived++; Count(); who.Hop(); }
                });
                ClearLine();
            }
            float wait = 0f;
            if (counting) Progress(walking > 0 ? "Đang đi về…" : null);
            while (walking > 0 && wait < 25f) { wait += Time.deltaTime; yield return null; }
            if (counting) { arrived = total; Count(); yield return new WaitForSeconds(0.6f); }
            counterLine = null;
            buildings.helpBlockTaps = false;
            if (camCtrl != null) camCtrl.paintMode = false;
        }

        List<Vector2Int> ShortestFor(Bubble b, Leg leg, Vector2Int start)
        {
            var list = buildings.HelpBuildings();
            var goals = new List<Func<Vector2Int, bool>>();
            foreach (int v in leg.via) { var m = Find(b, v, list); if (m.HasValue) { var f = m.Value.Foot; goals.Add(c => HelpPath.Adjacent(c, f)); } }
            var e = Find(b, leg.end, list);
            if (e.HasValue) { var f = e.Value.Foot; goals.Add(c => HelpPath.Adjacent(c, f)); }
            else if (leg.toStream) goals.Add(c => HelpPath.NextToWater(roads, c));
            return goals.Count == 0 ? null : HelpPath.Chain(roads, HelpPath.Around(roads, start, leg.brick), goals, leg.brick);
        }

        IEnumerator DrawLeg(Bubble b, Leg leg, HelpNpc who, List<Vector2Int> usedEnds, Action<List<Vector2Int>> ok)
        {
            // Người dùng 08/12: chạm 1 cái vào nhân vật (đang nhấp nháy vàng) để KHOÁ → lúc đó kéo 1 ngón là vẽ;
            // chưa khoá thì kéo 1 ngón là di chuyển bản đồ như thường. Chạm lại nhân vật = mở khoá.
            var start = who.Cell;
            var starts = HelpPath.Around(roads, start, leg.brick);
            drawPath.Clear();
            bool locked = false, drawing = false, pressOnWho = false;
            float timer = -1f;
            string who1 = leg.actor < 0 ? "nhân vật" : (b.actors[leg.actor].animal ? "con vật" : "người");
            string head = b.legs.Count > 1 ? $"Đường {b.legs.IndexOf(leg) + 1}/{b.legs.Count}: " : "";
            string idleText = head + $"chạm vào {who1} đang nhấp nháy vàng để bắt đầu vẽ";
            string lockText = head + $"kéo ngón tay từ {who1} men theo đường đã xây (chạm lại {who1} để kéo bản đồ)";
            Progress(idleText);
            while (true)
            {
                // HELP_45: 15 giây, hết giờ vẽ lại
                if (b.seconds > 0f && timer >= 0f)
                {
                    timer += Time.deltaTime;
                    Progress(lockText + $" · còn {Mathf.Max(0, Mathf.CeilToInt(b.seconds - timer))} giây");
                    if (timer > b.seconds)
                    {
                        Flash("Hết giờ rồi! Vẽ lại nhanh hơn nhé.");
                        drawPath.Clear(); drawing = false; timer = -1f;
                        if (starts.Count > 0) drawPath.Add(starts[0]);
                        Progress(lockText);
                    }
                }

                var pos = ScreenPos;
                if (!locked)
                {
                    if (TappedMap(out var tp) && HitNpc(new[] { who }, tp) != null && starts.Count > 0)
                    {
                        locked = true;
                        if (camCtrl != null) camCtrl.paintMode = true;
                        who.Hop();
                        if (drawPath.Count == 0) drawPath.Add(starts[0]);
                        if (b.seconds > 0f && timer < 0f) timer = 0f;
                        Progress(lockText);
                    }
                    RenderLine(null);
                    yield return null;
                    continue;
                }

                if (PressedNow && Fingers <= 1 && !OverUI(pos))
                {
                    var c = CellOf(pos);
                    pressOnWho = HitNpc(new[] { who }, pos) != null;
                    int at = drawPath.IndexOf(c);
                    if (drawPath.Count > 0 && (at >= 0 || HelpPath.Neighbors(c, drawPath[drawPath.Count - 1])))
                    {
                        // vẽ tiếp từ cuối đường (chạm lại giữa đường: cắt bớt từ đó)
                        if (at >= 0) drawPath.RemoveRange(at + 1, drawPath.Count - at - 1);
                        drawing = true;
                    }
                    else if (pressOnWho || Mathf.Max(Mathf.Abs(c.x - start.x), Mathf.Abs(c.y - start.y)) <= 1)
                    {
                        drawPath.Clear();
                        if (HelpPath.Walkable(roads, c.x, c.y, leg.brick) && Mathf.Abs(c.x - start.x) + Mathf.Abs(c.y - start.y) <= 1) drawPath.Add(c);
                        else if (starts.Count > 0) drawPath.Add(starts[0]);
                        drawing = drawPath.Count > 0;
                    }
                    else Flash("Vẽ tiếp từ cuối đường, hoặc kéo từ nhân vật để vẽ lại.");
                }
                if (drawing && Fingers > 1) drawing = false; // 2 ngón: kéo / zoom bản đồ
                if (drawing && Held) Extend(CellOf(pos), leg.brick);
                if (drawing && ReleasedNow)
                {
                    drawing = false;
                    if (pressOnWho && drawPath.Count <= 1)
                    {
                        // chạm lại nhân vật (không kéo): mở khoá để kéo bản đồ
                        locked = false;
                        if (camCtrl != null) camCtrl.paintMode = false;
                        Progress(idleText);
                    }
                    else
                    {
                        string err = CheckLeg(b, leg, usedEnds);
                        if (err == null) { RenderLine(null); ok(new List<Vector2Int>(drawPath)); yield break; }
                        if (err.Length > 0) { Flash(err); NpcShake(); }
                    }
                }
                RenderLine(drawing && Held ? World(pos) : (Vector3?)null);
                yield return null;
            }
        }

        bool crossPopup;

        /// <summary>
        /// 08/12: bước từ ô suối lên ô đất n: được nếu n cùng bờ với chỗ vừa xuống suối; sang bờ kia = băng qua suối → chặn.
        /// </summary>
        bool CrossesStream(Vector2Int last, Vector2Int n)
        {
            if (!HelpPath.IsWater(roads, last.x, last.y) || HelpPath.IsWater(roads, n.x, n.y)) return false;
            for (int i = drawPath.Count - 1; i >= 0; i--)
            {
                var p = drawPath[i];
                if (!HelpPath.IsWater(roads, p.x, p.y)) return !HelpPath.SameBank(roads, p, n);
            }
            return false; // bắt đầu từ dưới suối
        }

        bool StepOk(Vector2Int last, Vector2Int n, bool brick) => HelpPath.Walkable(roads, n.x, n.y, brick) && !CrossesStream(last, n);

        /// <summary>Người chơi vẽ lội qua suối sang bờ kia: popup nhắc phải đi qua cầu.</summary>
        IEnumerator CrossPopup()
        {
            if (crossPopup) yield break;
            crossPopup = true;
            var o = Overlay();
            if (o != null)
            {
                tutTapped = false;
                o.Show(Talk(active != null ? active.data : null, "Không lội qua suối được đâu! Muốn sang bờ bên kia thì vẽ đường đi qua cầu nhé."),
                       blockInput: false, tapToContinue: true, top: false, isTip: true, showSkip: false, noDim: true);
                o.LetMapThrough();
                float until = Time.unscaledTime + 4f;
                while (!tutTapped && o.Visible && Time.unscaledTime < until) yield return null;
                o.Hide();
            }
            else Flash("Không lội qua suối được — hãy vẽ đi qua cầu nhé!");
            yield return new WaitForSecondsRealtime(1.5f);
            crossPopup = false;
        }

        /// <summary>Kéo đường tới ô c: đi từng bước theo cạnh ô trên ô đi được; quay lại ô cũ = xoá bớt.</summary>
        void Extend(Vector2Int c, bool brick)
        {
            if (drawPath.Count == 0) return;
            for (int guard = 0; guard < 64 && drawPath[drawPath.Count - 1] != c; guard++)
            {
                int idx = drawPath.IndexOf(c);
                if (idx >= 0) { drawPath.RemoveRange(idx + 1, drawPath.Count - idx - 1); return; }
                var last = drawPath[drawPath.Count - 1];
                var d = c - last;
                var s1 = Mathf.Abs(d.x) >= Mathf.Abs(d.y) ? new Vector2Int(Math.Sign(d.x), 0) : new Vector2Int(0, Math.Sign(d.y));
                var s2 = s1.x != 0 ? new Vector2Int(0, Math.Sign(d.y)) : new Vector2Int(Math.Sign(d.x), 0);
                var n = last + s1;
                if (!StepOk(last, n, brick))
                {
                    bool crossed = CrossesStream(last, n);
                    n = last + s2;
                    if (s2 == Vector2Int.zero || !StepOk(last, n, brick))
                    {
                        if (crossed || (s2 != Vector2Int.zero && CrossesStream(last, n))) StartCoroutine(CrossPopup());
                        return;
                    }
                }
                int j = drawPath.IndexOf(n);
                if (j >= 0) drawPath.RemoveRange(j + 1, drawPath.Count - j - 1);
                else drawPath.Add(n);
            }
        }

        /// <summary>null = đúng; "" = chưa đủ để báo (vừa chạm 1 ô); còn lại = câu nhắc.</summary>
        string CheckLeg(Bubble b, Leg leg, List<Vector2Int> usedEnds)
        {
            if (drawPath.Count < 2) return "";
            var list = buildings.HelpBuildings();
            var last = drawPath[drawPath.Count - 1];
            foreach (int v in leg.via)
            {
                var m = Find(b, v, list);
                if (!m.HasValue) continue;
                var f = m.Value.Foot;
                if (!drawPath.Exists(c => HelpPath.Dist(c, f) <= 1)) return $"Đường phải đi ngang qua {m.Value.item.displayName} nữa.";
            }
            if (leg.anyShop)
            {
                if (!list.Exists(s => s.built && s.item.category == ShopCategory.ThuongMai && HelpPath.Adjacent(last, s.Foot))) return "Đường chưa tới sạp nào. Vẽ tiếp tới cạnh một sạp bất kỳ nhé!";
            }
            else if (leg.end >= 0)
            {
                var m = Find(b, leg.end, list);
                if (m.HasValue && !HelpPath.Adjacent(last, m.Value.Foot)) return $"Đường chưa tới {m.Value.item.displayName}. Vẽ tiếp từ cuối đường nhé!";
            }
            if (leg.toStream)
            {
                if (!HelpPath.NextToWater(roads, last) && !HelpPath.IsWater(roads, last.x, last.y)) return "Đường chưa tới bờ suối. Vẽ tiếp từ cuối đường nhé!";
                if (usedEnds.Exists(e => Mathf.Max(Mathf.Abs(e.x - last.x), Mathf.Abs(e.y - last.y)) < 2)) return "Chỗ này có trâu rồi, dắt con này ra chỗ khác bên suối nhé!";
            }
            return null;
        }

        /// <summary>Nét vẽ qua tâm các ô + đoạn nối tới ngón tay (tail) cho mượt.</summary>
        void RenderLine(Vector3? tail)
        {
            if (line == null)
            {
                var go = new GameObject("HelpPathLine");
                line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = buildings.spriteMaterial;
                line.useWorldSpace = true;
                line.numCapVertices = 4;
                line.numCornerVertices = 3;
                line.sortingOrder = 5000;
                line.startColor = line.endColor = new Color(1f, 0.93f, 0.4f, 0.92f);
            }
            line.widthMultiplier = roads.CellWidth * 0.16f;
            int n = drawPath.Count, extra = tail.HasValue && n > 0 ? 1 : 0;
            line.positionCount = n + extra;
            for (int i = 0; i < n; i++)
            {
                var p = roads.CellCorner(drawPath[i].x + 0.5f, drawPath[i].y + 0.5f);
                line.SetPosition(i, new Vector3(p.x, p.y, 0f));
            }
            if (extra > 0) line.SetPosition(n, new Vector3(tail.Value.x, tail.Value.y, 0f));
        }

        void ClearLine()
        {
            drawPath.Clear();
            if (line != null) { Destroy(line.gameObject); line = null; }
        }

        // =====================================================================
        // TC — Trồng cây
        // =====================================================================

        HashSet<object> TreeSnapshot()
        {
            var s = new HashSet<object>();
            foreach (var m in buildings.HelpBuildings()) if (IsTree(m)) s.Add(m.handle);
            return s;
        }

        int NewTrees(HashSet<object> before, Func<MB, bool> where, bool fruit)
        {
            int n = 0;
            foreach (var m in buildings.HelpBuildings())
                if (IsTree(m) && !before.Contains(m.handle) && (!fruit || IsFruit(m.item.id)) && where(m)) n++;
            return n;
        }

        IEnumerator StageTrees(Bubble b)
        {
            var before = TreeSnapshot();
            Func<MB, bool> where;
            if (b.quest == "HELP_43")
            {
                all = buildings.HelpBuildings();
                var path = GateToTemple() ?? new List<Vector2Int>();
                where = m => path.Exists(c => HelpPath.Dist(c, m.Foot) <= 1);
            }
            else
            {
                var h = Target(b, 0);
                if (!h.HasValue) yield break;
                var foot = h.Value.Foot;
                where = m => Gap(m.Foot, foot) == 1;
            }
            int need = Mathf.Max(1, b.count), last = -1;
            while (true)
            {
                if (!buildings.HelpPlacing)
                {
                    int n = Mathf.Min(need, NewTrees(before, where, b.fruit));
                    if (n != last)
                    {
                        if (n > last && last >= 0) NpcHop();
                        last = n;
                        Progress($"Đã trồng {n}/{need} cây");
                    }
                    if (n >= need) break;
                }
                yield return new WaitForSeconds(0.3f);
            }
        }

        // =====================================================================
        // LG / ĐS — Lát gạch, đào suối (đếm ô đổi trên thanh Làm đường, chỉ khi đã bấm xác nhận)
        // =====================================================================

        void WatchCells(bool on)
        {
            if (on == watchingCells || roads == null) return;
            watchingCells = on;
            cellOrigin.Clear();
            if (on) roads.CellChanged += OnCellChanged; else roads.CellChanged -= OnCellChanged;
        }

        void OnCellChanged(int a, int b, int old, int now)
        {
            var c = new Vector2Int(a, b);
            if (!cellOrigin.ContainsKey(c)) cellOrigin[c] = old;
        }

        bool RoadBarOpen => roads.bar != null && roads.bar.IsOpen;

        /// <summary>Ô mới thành kiểu style (trước đó không phải) thoả where.</summary>
        List<Vector2Int> NewCells(string style, Func<Vector2Int, bool> where)
        {
            var l = new List<Vector2Int>();
            foreach (var kv in cellOrigin)
            {
                var c = kv.Key;
                if (roads.StyleName(roads.GetCell(c.x, c.y)) == style && roads.StyleName(kv.Value) != style && where(c)) l.Add(c);
            }
            return l;
        }

        IEnumerator StageBricks(Bubble b)
        {
            WatchCells(true);
            var t = Target(b, 0);
            if (!t.HasValue) yield break;
            var foot = t.Value.Foot;
            if (b.quest == "HELP_16")
            {
                var ao = Target(b, 1);
                if (!ao.HasValue) yield break;
                var aoFoot = ao.Value.Foot;
                Progress("Đường gạch chưa nối liền");
                while (true)
                {
                    if (!RoadBarOpen && HelpPath.Shortest(roads, HelpPath.RoadsBeside(roads, foot, true), c => HelpPath.Adjacent(c, aoFoot), true) != null) break;
                    yield return new WaitForSeconds(0.4f);
                }
                yield break;
            }
            int need = Mathf.Max(1, b.count), last = -1;
            while (true)
            {
                if (!RoadBarOpen)
                {
                    int n = Mathf.Min(need, NewCells("gach", c => HelpPath.Dist(c, foot) <= 1).Count); // sát bên hoặc ngay dưới
                    if (n != last) { if (n > last && last >= 0) NpcHop(); last = n; Progress($"Đã lát {n}/{need} ô gạch"); }
                    if (n >= need) break;
                }
                yield return new WaitForSeconds(0.3f);
            }
        }

        IEnumerator StageStream(Bubble b)
        {
            WatchCells(true);
            int need = Mathf.Max(1, b.count), last = -1;
            while (true)
            {
                if (!RoadBarOpen)
                {
                    var fresh = new HashSet<Vector2Int>(NewCells("suoi", c => true));
                    int n = Mathf.Min(need, LargestGroup(fresh));
                    if (n != last) { if (n > last && last >= 0) NpcHop(); last = n; Progress($"Đã đào {n}/{need} ô suối liền nhau"); }
                    if (n >= need) break;
                }
                yield return new WaitForSeconds(0.3f);
            }
        }

        static int LargestGroup(HashSet<Vector2Int> cells)
        {
            var seen = new HashSet<Vector2Int>();
            var dirs = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
            int best = 0;
            foreach (var s in cells)
            {
                if (seen.Contains(s)) continue;
                int n = 0;
                var q = new Queue<Vector2Int>();
                q.Enqueue(s); seen.Add(s);
                while (q.Count > 0)
                {
                    var c = q.Dequeue(); n++;
                    foreach (var d in dirs) { var x = c + d; if (cells.Contains(x) && seen.Add(x)) q.Enqueue(x); }
                }
                best = Mathf.Max(best, n);
            }
            return best;
        }

        /// <summary>HELP_38: 2 cây + 2 ô gạch sát bờ suối.</summary>
        IEnumerator StageStreamSide(Bubble b)
        {
            WatchCells(true);
            var before = TreeSnapshot();
            Func<MB, bool> byWater = m =>
            {
                var f = m.Foot;
                for (int a = f.xMin; a < f.xMax; a++) for (int c = f.yMin; c < f.yMax; c++) if (HelpPath.NextToWater(roads, new Vector2Int(a, c))) return true;
                return false;
            };
            int need = Mathf.Max(1, b.count);
            string lastText = null;
            while (true)
            {
                if (!buildings.HelpPlacing && !RoadBarOpen)
                {
                    int t = Mathf.Min(need, NewTrees(before, byWater, false));
                    int g = Mathf.Min(need, NewCells("gach", c => HelpPath.NextToWater(roads, c)).Count);
                    string txt = $"Cây {t}/{need} · Gạch {g}/{need}";
                    if (txt != lastText) { if (lastText != null) NpcHop(); lastText = txt; Progress(txt); }
                    if (t >= need && g >= need) break;
                }
                yield return new WaitForSeconds(0.3f);
            }
        }

        // =====================================================================
        // NC — Nâng cấp (giảm 20% cho nhà đích)
        // =====================================================================

        IEnumerator StageUpgrade(Bubble b)
        {
            var list = buildings.HelpBuildings();
            var handles = new List<object>();
            var names = new List<string>();
            var startLevel = new Dictionary<object, int>();
            for (int i = 0; i < b.targets.Count; i++)
            {
                var m = Find(b, i, list);
                if (!m.HasValue) continue;
                handles.Add(m.Value.handle);
                names.Add(FullDesc(b, i));
                startLevel[m.Value.handle] = m.Value.level;
            }
            int need = handles.Count;
            if (need == 0) yield break;
            // 08/12: làm lần lượt từng nhà — chỉ tả + làm sáng + giảm giá nhà đang tới lượt; xong nhà này mới sang tả nhà kế
            int cur = -1;
            float f = catalog.upgradeDiscount;
            buildings.helpUpgradeFactor = m => cur >= 0 && cur < need && ReferenceEquals(m.handle, handles[cur]) ? f : 1f;
            buildings.helpTapInterceptor = m =>
            {
                int i = handles.IndexOf(m.handle);
                if (i < 0 || i == cur) return false;                 // nhà đang tới lượt / nhà khác: mở như thường
                Flash(i < cur ? $"Nhà này sửa xong rồi! Giờ nâng cấp nhà {names[cur]} nhé."
                              : $"Từ từ đã — nâng cấp nhà {names[cur]} trước nhé.");
                return true;
            };
            foreach (var h in handles) { lit.Remove(h); buildings.HelpTint(h, Color.white); }
            string head = need > 1 ? "Nâng cấp lần lượt {0} nhà, mỗi nhà lên 1 cấp, giảm 20% giá." : "Nâng cấp nhà lên 1 cấp, giảm 20% giá.";
            head = string.Format(head, need);
            while (cur < need)
            {
                // sang nhà kế
                cur++;
                if (cur >= need) break;
                var h = handles[cur];
                var mm = ByHandle(h);
                if (!mm.HasValue) continue; // nhà đã bị cất / dời mất: bỏ qua
                if (cur > 0) NpcHop();
                lit.Add(h);
                StartCoroutine(PanTo(mm.Value.bounds.center, 0.5f));
                runText = Talk(b, need > 1 ? $"{head}\nNhà {cur + 1}/{need}: nhà {names[cur]}" : $"{head}\nNhà {names[cur]}");
                Progress(need > 1 ? $"Đã nâng cấp {cur}/{need} nhà" : null);
                while (true)
                {
                    var m = ByHandle(h);
                    if (!m.HasValue || m.Value.upgrading || m.Value.level > startLevel[h]) break;
                    yield return new WaitForSeconds(0.3f);
                }
                lit.Remove(h);
                buildings.HelpTint(h, Color.white);
            }
            NpcHop();
            buildings.helpUpgradeFactor = null;
            buildings.helpTapInterceptor = null;
        }

        // =====================================================================
        // TT — Thu tiền nhanh
        // =====================================================================

        IEnumerator StageCollect(Bubble b)
        {
            int need = Mathf.Max(1, b.count);
            float window = b.seconds > 0f ? b.seconds : 10f;
            // 08/12: đủ sạp đang có tiền rồi mới bắt đầu tính giờ (lỡ thu bớt trước khi bấm Giúp thì chờ sạp có tiền lại)
            int Ready() { all = buildings.HelpBuildings(); int r = 0; foreach (var m in Shops()) if (m.ready) r++; return r; }
            for (int lastReady = -1; Ready() < need; )
            {
                int r = Ready();
                if (r != lastReady) { lastReady = r; Progress($"Chờ đủ {need} sạp có tiền (đang có {r})"); }
                yield return new WaitForSeconds(0.5f);
            }
            collects.Clear();
            countCollects = true;
            int last = -1;
            while (true)
            {
                float now = Time.unscaledTime;
                collects.RemoveAll(t => now - t > window);
                if (collects.Count != last)
                {
                    last = collects.Count;
                    if (last > 0) NpcHop();
                    Progress(last == 0 ? $"Thu {need} công trình trong {window:0} giây" : $"Đã thu {last}/{need} — nhanh lên, còn {Mathf.CeilToInt(window - (now - collects[0]))} giây!");
                }
                if (collects.Count >= need) break;
                yield return null;
            }
            trkCollected = collects.Count; trkCollectReq = need;
            countCollects = false;
            counterLine = null;
        }

        // =====================================================================
        // DC — Dời cây ra xa nhà
        // =====================================================================

        IEnumerator StageMove(Bubble b)
        {
            var h = Target(b, 0); var t = Target(b, 1);
            if (!h.HasValue || !t.HasValue) yield break;
            object hh = h.Value.handle, th = t.Value.handle;
            while (true)
            {
                if (!buildings.HelpPlacing)
                {
                    var ho = ByHandle(hh); var tr = ByHandle(th);
                    if (!tr.HasValue || !ho.HasValue || Gap(tr.Value.Foot, ho.Value.Foot) > 1) break; // dời xa / cất kho
                }
                yield return new WaitForSeconds(0.3f);
            }
        }

        // =====================================================================
        // KD — Kéo dân đi dạo thả vào công trình
        // =====================================================================

        IEnumerator StageDrag(Bubble b)
        {
            var t = Target(b, 0);
            if (!t.HasValue) yield break;
            var target = t.Value;
            buildings.helpBlockTaps = true;
            if (camCtrl != null) camCtrl.paintMode = true;
            var center = FootCenter(target.Foot);
            float radius = Mathf.Max(target.size.x, target.size.y) * 0.5f + 3.5f;
            Func<int, int, bool> ok = SeeOk(false);
            var walkers = new List<HelpNpc>();
            var roadWalkers = FindFirstObjectByType<RoadWalkers>();
            int need = Mathf.Max(1, b.count), done = 0;
            for (int i = 0; i < need; i++)
            {
                var n = Spawn("Menu/People/nhanvat_0" + Random.Range(1, 10), false, RandomSpot(center, radius, ok));
                n.Wander(center, radius, 0.6f, ok);
                walkers.Add(n);
            }
            Progress($"Đã đưa {done}/{need} khách vào");
            HelpNpc held = null;
            while (done < need)
            {
                var pos = ScreenPos;
                if (held == null && PressedNow && Fingers <= 1 && !OverUI(pos))
                {
                    held = HitNpc(walkers, pos);
                    // 08/12 (người dùng): dân làng đang đi dạo trên đường quanh đó cũng kéo được, không chỉ người nhiệm vụ đặt ra
                    if (held == null && roadWalkers != null && roadWalkers.TakeAt(World(pos), out var spr, out var g0))
                    {
                        held = HelpNpc.Create(npcRoot, roads, buildings.spriteMaterial, spr, HelpNpc.PeopleHeight, g0);
                        extras.Add(held);
                        walkers.Add(held);
                    }
                    if (held != null) { held.SortOverride = 6000; held.StopMoving(); held.Hop(); }
                }
                if (held != null)
                {
                    if (Held && Fingers <= 1) held.SetGridPos(GridOf(World(pos)));
                    if (!Held || Fingers > 1)
                    {
                        var g = held.GridPos;
                        var cell = new Vector2Int(Mathf.FloorToInt(g.x), Mathf.FloorToInt(g.y));
                        var m = buildings.HelpBuildingAt(pos);
                        bool into = (m.HasValue && ReferenceEquals(m.Value.handle, target.handle)) || HelpPath.Dist(cell, target.Foot) <= 1;
                        if (into)
                        {
                            held.Poof();
                            walkers.Remove(held);
                            done++;
                            NpcHop();
                            ui.FloatText(new Vector3(target.bounds.center.x, target.bounds.max.y, 0f), "+1 khách", Good);
                            AudioManager.PlayClick();
                            Progress($"Đã đưa {done}/{need} khách vào");
                        }
                        else
                        {
                            held.SortOverride = null;
                            if (!ok(cell.x, cell.y)) held.SetGridPos(RandomSpot(center, radius, ok));
                            held.Wander(center, radius, 0.6f, ok);
                            Flash($"Thả vào {target.item.displayName} đang sáng nhé!");
                        }
                        held = null;
                    }
                }
                yield return null;
            }
            buildings.helpBlockTaps = false;
            if (camCtrl != null) camCtrl.paintMode = false;
            yield return new WaitForSeconds(0.3f);
        }

        // =====================================================================
        // CH — Chạm nhanh
        // =====================================================================

        static string[] CritterArt(string quest)
        {
            switch (quest)
            {
                case "HELP_03": return new[] { "Animals/ga_mai", "Animals/ga_con" };
                case "HELP_05": return new[] { "Animals/ga_mai", "Animals/ga_trong", "Animals/ga_con" };
                case "HELP_23": return new[] { "Animals/ga_mai", "Animals/vit", "Animals/ga_trong" };
                case "HELP_27": return new[] { "Help/Items/vai_do", "Help/Items/vai_hong" };
            }
            return new[] { "Animals/ga_mai" };
        }

        /// <summary>Gà / vịt chạy lung tung, vải bay quanh công trình: chạm trúng đủ số trong thời gian.</summary>
        IEnumerator StageCritters(Bubble b)
        {
            var t = Target(b, 0);
            if (!t.HasValue) yield break;
            var target = t.Value;
            buildings.helpBlockTaps = true;
            bool cloth = b.quest == "HELP_27";
            var center = FootCenter(target.Foot);
            float radius = Mathf.Max(target.size.x, target.size.y) * 0.5f + 2.5f;
            Func<int, int, bool> ok = SeeOk(cloth);
            var art = CritterArt(b.quest);
            int need = Mathf.Max(1, b.count);
            float limit = b.seconds > 0f ? b.seconds : 20f;
            while (true)
            {
                var list = new List<HelpNpc>();
                for (int i = 0; i < need; i++)
                {
                    var n = Spawn(art[i % art.Length], true, RandomSpot(center, radius, ok));
                    if (cloth) { n.Floating = true; n.SortOverride = 6000 + i; }
                    n.Wander(center, radius, cloth ? 0.9f : 1.4f, ok);
                    list.Add(n);
                }
                int found = 0;
                float time = 0f;
                while (found < need && time < limit)
                {
                    time += Time.deltaTime;
                    Progress($"Đã bắt {found}/{need} · còn {Mathf.CeilToInt(limit - time)} giây");
                    if (TappedMap(out var pos))
                    {
                        var hit = HitNpc(list, pos);
                        if (hit != null) { hit.Poof(); list.Remove(hit); found++; AudioManager.PlayClick(); }
                    }
                    yield return null;
                }
                foreach (var n in list) if (n != null) n.FadeOut();
                trkTaps = found; trkTapsReq = need;
                if (found >= need) break;
                if (found > 0) { runFactor = Mathf.Min(runFactor, (float)found / need); Flash($"Hết giờ! Bắt được {found}/{need} — vẫn cảm ơn cháu."); yield return new WaitForSeconds(1f); break; }
                Flash("Hết giờ rồi! Thử lại nhé.");
                yield return new WaitForSeconds(1.2f);
            }
            buildings.helpBlockTaps = false;
        }

        /// <summary>
        /// Tìm người / con vật đang nấp (actors hidden). timed: có giờ (HELP_18, 44), hết giờ được thưởng theo số tìm thấy.
        /// keep: tìm thấy thì ở lại (HELP_37: bé đi theo đường vẽ về nhà).
        /// </summary>
        IEnumerator StageHide(Bubble b, bool timed, bool keep)
        {
            buildings.helpBlockTaps = true;
            var hid = new List<int>();
            for (int i = 0; i < b.actors.Count; i++) if (b.actors[i].hidden) hid.Add(i);
            int need = hid.Count;
            if (need == 0) { buildings.helpBlockTaps = false; yield break; }
            float limit = b.seconds;
            while (true)
            {
                var list = new List<HelpNpc>();
                // người dùng 08/12: không đứng im nấp kín — chạy loăng quăng lộ ra quanh chỗ trốn, không bị nhà che
                var see = SeeOk(false);
                foreach (int i in hid)
                {
                    actorNpcs.Remove(i);
                    var n = ActorNpc(b, i);
                    var a = b.actors[i];
                    var home = new Vector2(a.ca + 0.5f, a.cb + 0.5f);
                    if (!see(a.ca, a.cb)) n.SetGridPos(RandomSpot(home, 3f, see));
                    n.Wander(home, 2.5f, b.actors[i].animal ? 1.3f : 1.0f, see);
                    list.Add(n);
                }
                var index = new Dictionary<HelpNpc, int>();
                for (int k = 0; k < hid.Count; k++) index[list[k]] = hid[k];
                int found = 0;
                float time = 0f;
                while (found < need && (!timed || time < limit))
                {
                    time += Time.deltaTime;
                    Progress(timed ? $"Đã tìm thấy {found}/{need} · còn {Mathf.CeilToInt(limit - time)} giây" : $"Đã tìm thấy {found}/{need}");
                    if (TappedMap(out var pos))
                    {
                        var hit = HitNpc(list, pos);
                        if (hit != null)
                        {
                            list.Remove(hit);
                            found++;
                            AudioManager.PlayClick();
                            ui.FloatText(hit.Head, "Thấy rồi!", Good);
                            if (keep)
                            {
                                // HELP_37: bé về đứng trên đường (chỗ đã chọn) để vẽ đường đưa về nhà
                                var a = b.actors[index[hit]];
                                hit.StopMoving();
                                hit.SetGridPos(new Vector2(a.ca + 0.5f, a.cb + 0.5f));
                                hit.Hop();
                            }
                            else { hit.Poof(); actorNpcs.Remove(index[hit]); }
                        }
                    }
                    yield return null;
                }
                trkTaps = found; trkTapsReq = need;
                if (found >= need) break;
                foreach (var n in list) if (n != null) n.FadeOut();
                if (found > 0) { runFactor = Mathf.Min(runFactor, (float)found / need); Flash($"Hết giờ! Tìm được {found}/{need} — vẫn cảm ơn cháu."); yield return new WaitForSeconds(1f); break; }
                Flash("Hết giờ rồi! Chúng lại trốn mất, tìm lại nhé.");
                yield return new WaitForSeconds(1.2f);
            }
            buildings.helpBlockTaps = false;
            yield return new WaitForSeconds(0.3f);
        }

        /// <summary>HELP_25: mèo kẹt trên cây — chạm cây 5 lần để mèo nhảy xuống.</summary>
        IEnumerator StageCat(Bubble b)
        {
            var t = Target(b, 0);
            if (!t.HasValue) yield break;
            var tree = t.Value;
            buildings.helpBlockTaps = true;
            var c = FootCenter(tree.Foot);
            var cat = Spawn("Help/Animals/meo", true, c);
            cat.SortOverride = 6000;
            float catH = roads.CellWidth * HelpNpc.AnimalHeight;
            float baseY = roads.CellCorner(c.x, c.y).y;
            float top = tree.bounds.min.y + tree.bounds.size.y * 0.55f;
            cat.SpriteOffset = new Vector2(0f, Mathf.Max(0.6f, (top - baseY) / Mathf.Max(1e-4f, catH)));
            int need = Mathf.Max(1, b.count), n = 0;
            Progress($"Đã lay {n}/{need} lần");
            while (n < need)
            {
                if (TappedMap(out var pos))
                {
                    var m = buildings.HelpBuildingAt(pos);
                    if ((m.HasValue && ReferenceEquals(m.Value.handle, tree.handle)) || HitNpc(new[] { cat }, pos) != null)
                    {
                        n++;
                        cat.Shake();
                        AudioManager.PlayClick();
                        Progress($"Đã lay {n}/{need} lần");
                    }
                }
                yield return null;
            }
            cat.SpriteOffset = Vector2.zero;
            cat.SortOverride = null;
            cat.Hop();
            buildings.helpBlockTaps = false;
            yield return new WaitForSeconds(0.6f);
        }
    }
}
