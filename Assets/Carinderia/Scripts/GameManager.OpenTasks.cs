using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// The morning checklist done by hand (not just a progress bar). The camera goes to the spot, you stand there,
    /// and a panel at the bottom has the job:
    ///   sweep  drag the broom over the dirt out front (the sweep chore)
    ///   wipe   rub the stains off the counter (the wipe chore)
    ///   trays  drag each tray and sandok onto its place on the counter
    ///   gas    turn the tank valve open (drag around the knob), then hold to light the stove
    ///   float  tap bills and coins to put them in the cash drawer until it's the exact starting change
    ///   sign   drag the sign up onto the hook, then swipe to flip it from SARADO to BUKAS
    /// </summary>
    public partial class GameManager
    {
        /// <summary>What's in the cash drawer today, per coin/bill (value -> how many). Change comes out of it, payments
        /// go into it, and any of them can run out (PaymentController.Barya.cs).</summary>
        public readonly Dictionary<int, int> Cash = new Dictionary<int, int>();
        public int CashCount(int v) => Cash.TryGetValue(v, out int n) ? n : 0;
        public void AddCash(int v, int n = 1) => Cash[v] = Mathf.Max(0, CashCount(v) + n);
        public int CashTotal { get { int s = 0; foreach (var kv in Cash) s += kv.Key * kv.Value; return s; } }
        /// <summary>The usual starting change when the cashier (or day 1) sets out the drawer: P590.</summary>
        public void SetDefaultFloat()
        {
            Cash.Clear();
            AddCash(100, 2); AddCash(50, 4); AddCash(20, 5); AddCash(10, 5); AddCash(5, 6); AddCash(1, 10);
        }
        bool floatSetToday;

        // ---- shared
        bool openTaskManual;                 // a hands-on task is up (finished by FinishOpenTask, not a timer)
        int otStep;                          // step within the task (gas, sign)
        bool otDragging;
        Vector2 otDragPos;

        // trays: 4 things to set out, 4 places on the counter
        readonly int[] trayPlacedAt = new int[4];   // -1 = not yet placed, else slot index
        int trayDragIdx = -1;

        // gas
        float valveTurned, valveLastAngle;
        float igniteHeld;
        const float ValveNeeded = 300f, IgniteSeconds = 1.0f;

        // float (starting change)
        int floatTarget;
        readonly List<int> drawer = new List<int>();
        static readonly int[] FloatMoney = { 100, 50, 20, 10, 5, 1 };

        // sign
        float signLift, signFlip;

        static readonly Dictionary<int, Texture2D> moneyPics = new Dictionary<int, Texture2D>();
        static Texture2D MoneyPic(int v)
        {
            if (!moneyPics.TryGetValue(v, out var t)) { t = Resources.Load<Texture2D>("CarinderiaUI/money_" + v); moneyPics[v] = t; }
            return t;
        }

        static bool IsChoreTask(string id) => id == "sweep" || id == "wipe";

        /// <summary>Set up the hands-on part of a task (after the camera has moved there).</summary>
        void BeginManualTask(string id)
        {
            openTaskManual = true;
            otStep = 0;
            otDragging = false;
            switch (id)
            {
                case "sweep": StartChore(ChoreKind.Sweep, () => FinishOpenTask()); break;
                case "wipe": StartChore(ChoreKind.Table, () => FinishOpenTask()); break;
                case "trays": case "tables": for (int i = 0; i < trayPlacedAt.Length; i++) trayPlacedAt[i] = -1; trayDragIdx = -1; break;
                case "gas": valveTurned = 0f; igniteHeld = 0f; break;
                case "float":
                    drawer.Clear();
                    floatTarget = 100 * Random.Range(3, 6);   // a round P300, P400 or P500 of starting change
                    break;
                default: signLift = 0f; signFlip = 0f; break;
            }
        }

        /// <summary>The hands-on part is done: tick it off and go back to the list.</summary>
        void FinishOpenTask()
        {
            if (openTaskDoing == null) return;
            if (openTaskDoing == "float")
            {   // today's drawer: exactly the bills and coins you put in (a good mix makes change easier)
                Cash.Clear();
                if (drawer.Count > 0) foreach (var v in drawer) AddCash(v);
                else SetDefaultFloat();
                floatSetToday = true;
            }
            openTaskManual = false;
            openTaskEnds = 0f;            // UpdateOpenTask ticks it off on the next frame
        }

        void CancelOpenTask()
        {
            openTaskManual = false;
            openTaskDoing = null;
            openTaskActing = false;
            if (Builder != null && Builder.Owner != null) Builder.Owner.Hide();
            if (Rig != null) Rig.SetView(CameraView.Overview);
            if (CurrentPhase == Phase.Prep) ActiveModal = Modal.OpenChecklist;
        }

        /// <summary>For tests: do the hands-on part of whatever task is up.</summary>
        public void Test_FinishOpenTask()
        {
            if (openTaskDoing == null) return;
            if (IsChoreTask(openTaskDoing) && ActiveModal == Modal.Wash) { Test_FinishChore(); return; }
            FinishOpenTask();
        }

        public string CurrentOpenTask => openTaskDoing;

        // ------------------------------------------------------------------ the panel
        void DrawManualOpenTask(float w)
        {
            string id = openTaskDoing;
            float pw = Mathf.Min(920f, w - 30f), ph = 470f;
            var r = new Rect(w / 2f - pw / 2f, VirtualHeight - ph - 16f, pw, ph);
            GUI.Box(r, GUIContent.none, UiKit.Panel);
            UiKit.DrawIcon(new Rect(r.x + 20f, r.y + 16f, 44f, 44f), OpenTaskIcon(id), UiKit.Orange);
            GUI.Label(new Rect(r.x + 76f, r.y + 10f, r.width - 160f, 40f), OpenTaskName(id), UiKit.Label(25, UiKit.Brown, TextAnchor.MiddleLeft, true));
            GUI.Label(new Rect(r.x + 76f, r.y + 48f, r.width - 160f, 30f), OpenTaskHint(id), UiKit.Label(18, UiKit.Muted, TextAnchor.MiddleLeft));
            if (GUI.Button(new Rect(r.xMax - 70f, r.y + 14f, 54f, 54f), GUIContent.none, UiKit.Button(UiKit.Gray, 20))) { CancelOpenTask(); return; }
            UiKit.DrawIcon(new Rect(r.xMax - 60f, r.y + 24f, 34f, 34f), "close", Color.white);
            var area = new Rect(r.x + 20f, r.y + 90f, r.width - 40f, r.height - 106f);
            switch (id)
            {
                case "trays": case "tables": DrawTraysTask(area); break;
                case "gas": DrawGasTask(area); break;
                case "float": DrawFloatTask(area); break;
                default: DrawSignTask(area); break;
            }
        }

        string OpenTaskHint(string id)
        {
            switch (id)
            {
                case "trays": return Lang.T("I-drag ang bawat tray at sandok sa lugar nito sa counter", "Drag each tray and ladle to its place on the counter");
                case "tables": return Lang.T("I-drag ang plato at kubyertos sa bawat puwesto sa mesa", "Drag the plates and cutlery to each place on the table");
                case "gas": return otStep == 0 ? Lang.T("Ikutin ang balbula ng tangke - i-drag paikot", "Turn the tank valve - drag around it")
                                               : Lang.T("Pindutin nang matagal para sindihan ang kalan", "Hold to light the stove");
                case "float": return Lang.T("Tap ang pera hanggang " + GameDatabase.Peso(floatTarget) + " ang laman ng kaha (o \"Ayusin mo na\")",
                                           "Tap the money until the drawer has " + GameDatabase.Peso(floatTarget) + " (or \"Fill it for me\")");
                default: return otStep == 0 ? Lang.T("I-drag pataas ang karatula sa sabitan", "Drag the sign up onto the hook")
                                            : Lang.T("I-swipe pakanan para baligtarin: BUKAS!", "Swipe right to flip it: OPEN!");
            }
        }

        // ---- trays
        void DrawTraysTask(Rect a)
        {
            var e = Event.current;
            // the counter with 4 empty places
            var counter = new Rect(a.x + a.width * 0.42f, a.y + 10f, a.width * 0.58f, a.height - 20f);
            GUI.Box(counter, GUIContent.none, UiKit.Slice(new Color(0.62f, 0.4f, 0.24f), 16f, 16));
            Rect Slot(int i) => new Rect(counter.x + 20f + (i % 2) * (counter.width - 40f) / 2f, counter.y + 20f + (i / 2) * (counter.height - 40f) / 2f,
                                         (counter.width - 60f) / 2f, (counter.height - 60f) / 2f);
            for (int s = 0; s < 4; s++)
                GUI.Box(Slot(s), GUIContent.none, UiKit.Slice(new Color(1f, 1f, 1f, 0.18f), 12f, 12, new Color(1f, 1f, 1f, 0.6f), 2f));
            // the things to set out
            Rect Home(int i) => new Rect(a.x + 10f + (i % 2) * 150f, a.y + 14f + (i / 2) * 160f, 136f, 136f);
            Texture2D Pic(int i) => WashPic(i < 2 ? "plate" : "sandok");
            int placed = 0;
            for (int i = 0; i < 4; i++)
            {
                if (trayPlacedAt[i] >= 0) { placed++; Tex(Slot(trayPlacedAt[i]), Pic(i)); continue; }
                if (i == trayDragIdx) continue;
                var h = Home(i);
                GUI.Box(h, GUIContent.none, UiKit.Slice(UiKit.Card, 14f, 14, UiKit.CardEdge, 2f));
                Tex(new Rect(h.x + 10f, h.y + 10f, h.width - 20f, h.height - 20f), Pic(i));
                if (e.type == EventType.MouseDown && h.Contains(e.mousePosition)) { trayDragIdx = i; otDragPos = e.mousePosition; e.Use(); Sfx.Play("tap", 0.5f); }
            }
            if (trayDragIdx >= 0)
            {
                if (e.type == EventType.MouseDrag) { otDragPos = e.mousePosition; e.Use(); }
                Tex(new Rect(otDragPos.x - 68f, otDragPos.y - 68f, 136f, 136f), Pic(trayDragIdx));
                if (e.type == EventType.MouseUp)
                {
                    for (int s = 0; s < 4; s++)
                    {
                        bool taken = false;
                        foreach (var p in trayPlacedAt) if (p == s) taken = true;
                        if (!taken && Slot(s).Contains(e.mousePosition)) { trayPlacedAt[trayDragIdx] = s; Sfx.Play("serve", 0.6f); break; }
                    }
                    trayDragIdx = -1;
                    e.Use();
                    int n = 0; foreach (var p in trayPlacedAt) if (p >= 0) n++;
                    if (n == 4) FinishOpenTask();
                }
            }
            GUI.Label(new Rect(a.x, a.yMax - 30f, a.width * 0.4f, 30f), placed + " / 4", UiKit.Label(20, UiKit.Brown, TextAnchor.MiddleCenter, true));
        }

        // ---- gas
        static Texture2D LpgPic;
        void DrawGasTask(Rect a)
        {
            var e = Event.current;
            // the tank with its gauge
            var tank = new Rect(a.x + 20f, a.y + 10f, 220f, a.height - 20f);
            Tex(tank, LpgPic ?? (LpgPic = Resources.Load<Texture2D>("CarinderiaUI/ing_lpg")));
            GUI.Label(new Rect(tank.x, tank.yMax - 34f, tank.width, 30f), Lang.T("Laman: ", "Level: ") + Mathf.RoundToInt(GasPercent * 100f) + "%",
                      UiKit.Label(20, GasPercent < 0.2f ? UiKit.Red : UiKit.DarkGreen, TextAnchor.MiddleCenter, true));
            var c = new Vector2(a.x + a.width * 0.58f, a.center.y);
            float rad = Mathf.Min(120f, a.height * 0.42f);
            if (otStep == 0)
            {
                // the valve knob: drag round it (either way) to open
                GUI.Box(new Rect(c.x - rad, c.y - rad, rad * 2f, rad * 2f), GUIContent.none, UiKit.Slice(new Color(0.78f, 0.12f, 0.1f), rad, (int)rad));
                GUI.Box(new Rect(c.x - rad * 0.35f, c.y - rad * 0.35f, rad * 0.7f, rad * 0.7f), GUIContent.none, UiKit.Slice(new Color(0.55f, 0.08f, 0.06f), rad * 0.35f, (int)(rad * 0.35f)));
                var m = GUI.matrix;
                Vector3 vc = c;   // turn the valve handle in GUI space (RotateAroundPivot is off when the GUI is scaled)
                GUI.matrix = m * Matrix4x4.Translate(vc) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, valveTurned)) * Matrix4x4.Translate(-vc);
                GUI.DrawTexture(new Rect(c.x - 14f, c.y - rad + 8f, 28f, rad - 8f), Solid(new Color(0.95f, 0.92f, 0.85f)));
                GUI.matrix = m;
                if (e.type == EventType.MouseDown && Vector2.Distance(e.mousePosition, c) < rad * 1.4f)
                { otDragging = true; valveLastAngle = Mathf.Atan2(e.mousePosition.y - c.y, e.mousePosition.x - c.x) * Mathf.Rad2Deg; e.Use(); }
                else if (e.type == EventType.MouseDrag && otDragging)
                {
                    float ang = Mathf.Atan2(e.mousePosition.y - c.y, e.mousePosition.x - c.x) * Mathf.Rad2Deg;
                    float d = Mathf.Abs(Mathf.DeltaAngle(valveLastAngle, ang));
                    valveLastAngle = ang;
                    valveTurned += Mathf.Min(d, 40f);
                    if (Random.value < 0.15f) Sfx.Play("tap", 0.25f);
                    e.Use();
                    if (valveTurned >= ValveNeeded) { otStep = 1; otDragging = false; Sfx.Play("pour", 0.6f); }
                }
                else if (e.type == EventType.MouseUp) otDragging = false;
                var bar = new Rect(c.x - rad, c.y + rad + 10f, rad * 2f, 16f);
                GUI.Box(bar, GUIContent.none, UiKit.Slice(UiKit.CardEdge, 8f, 8));
                GUI.Box(new Rect(bar.x, bar.y, Mathf.Max(16f, bar.width * Mathf.Clamp01(valveTurned / ValveNeeded)), bar.height), GUIContent.none, UiKit.Slice(UiKit.Orange, 8f, 8));
            }
            else
            {
                // hold the igniter: the flame grows
                var btn = new Rect(c.x - 150f, c.y + 40f, 300f, 90f);
                bool held = GUI.RepeatButton(btn, Lang.T("SINDIHAN", "LIGHT IT"), UiKit.Button(UiKit.Red, 30));
                if (e.type == EventType.Repaint)
                {
                    igniteHeld = held ? igniteHeld + Time.unscaledDeltaTime : Mathf.Max(0f, igniteHeld - Time.unscaledDeltaTime * 2f);
                    if (held && Random.value < 0.08f) Sfx.Play("tap", 0.3f);
                }
                float k = Mathf.Clamp01(igniteHeld / IgniteSeconds);
                float fl = 30f + 70f * k + Mathf.Sin(Time.unscaledTime * 20f) * 6f * k;
                GUI.Box(new Rect(c.x - fl * 0.5f, c.y - 10f - fl, fl, fl), GUIContent.none, UiKit.Slice(new Color(0.25f, 0.5f, 1f, 0.3f + 0.6f * k), fl * 0.5f, 20));
                GUI.Box(new Rect(c.x - fl * 0.25f, c.y - 10f - fl * 0.6f, fl * 0.5f, fl * 0.5f), GUIContent.none, UiKit.Slice(new Color(1f, 0.8f, 0.3f, k), fl * 0.25f, 12));
                GUI.DrawTexture(new Rect(c.x - 110f, c.y - 6f, 220f, 14f), Solid(new Color(0.2f, 0.2f, 0.22f)));
                if (k >= 1f) { Sfx.Play("sizzle", 0.5f); FinishOpenTask(); }
            }
        }

        // ---- float (starting change)
        int DrawerTotal { get { int s = 0; foreach (var v in drawer) s += v; return s; } }

        /// <summary>Simple version: TAP a bill or coin to drop it in the drawer, tap one in the drawer to take it
        /// back. A round target (P300 / P400 / P500), a big "kulang / sobra" line, and an "Ayusin mo na" button
        /// that puts in a good mix for you. Done as soon as it's exact.</summary>
        void DrawFloatTask(Rect a)
        {
            int total = DrawerTotal, left = floatTarget - total;
            // money to tap, left side: 2 columns x 3 rows of big buttons
            float bw = Mathf.Min(150f, (a.width * 0.42f - 30f) / 2f), bh = 74f;
            for (int i = 0; i < FloatMoney.Length; i++)
            {
                var br = new Rect(a.x + 10f + (i % 2) * (bw + 10f), a.y + 4f + (i / 2) * (bh + 10f), bw, bh);
                bool fits = FloatMoney[i] <= left;
                GUI.color = fits ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                if (GUI.Button(br, GUIContent.none, UiKit.Button(fits ? UiKit.Green : UiKit.Gray, 20)) && fits)
                {
                    drawer.Add(FloatMoney[i]);
                    Sfx.Play("coin", 0.6f);
                    if (DrawerTotal == floatTarget) { GUI.color = Color.white; FinishOpenTask(); return; }
                }
                var pic = MoneyPic(FloatMoney[i]);
                if (pic != null) Tex(new Rect(br.x + 8f, br.y + 8f, br.width - 16f, bh - 34f), pic);
                GUI.Label(new Rect(br.x, br.yMax - 28f, br.width, 24f), "+" + GameDatabase.Peso(FloatMoney[i]), UiKit.Label(18, Color.white, TextAnchor.MiddleCenter, true));
                GUI.color = Color.white;
            }
            // the drawer, right side
            var dr = new Rect(a.x + a.width * 0.42f + 10f, a.y + 4f, a.width * 0.58f - 20f, a.height - 120f);
            GUI.Box(dr, GUIContent.none, UiKit.Slice(new Color(0.35f, 0.24f, 0.16f), 14f, 14));
            if (drawer.Count == 0)
                GUI.Label(dr, Lang.T("Tap ang pera sa kaliwa\npara ilagay dito", "Tap the money on the left\nto put it here"), UiKit.Label(20, new Color(1f, 0.9f, 0.75f), TextAnchor.MiddleCenter));
            int cols = Mathf.Max(1, Mathf.FloorToInt((dr.width - 16f) / 66f));
            for (int i = 0; i < drawer.Count; i++)
            {
                var cr = new Rect(dr.x + 10f + (i % cols) * 66f, dr.y + 10f + (i / cols) * 42f, 62f, 36f);
                if (cr.yMax > dr.yMax) break;
                var pic = MoneyPic(drawer[i]);
                if (GUI.Button(cr, pic != null ? GUIContent.none : new GUIContent(GameDatabase.Peso(drawer[i])), GUIStyle.none))
                { drawer.RemoveAt(i); Sfx.Play("coin", 0.4f); break; }   // tap to take it back out
                if (pic != null) Tex(cr, pic);
            }
            // total and what's missing
            string status = left == 0 ? Lang.T("Sakto!", "Exact!")
                          : left > 0 ? Lang.T("Kulang pa " + GameDatabase.Peso(left), GameDatabase.Peso(left) + " to go")
                          : Lang.T("Sobra ng " + GameDatabase.Peso(-left) + " - tap para ilabas", GameDatabase.Peso(-left) + " too much - tap one to take it out");
            GUI.Label(new Rect(dr.x, dr.yMax + 4f, dr.width, 34f), GameDatabase.Peso(total) + " / " + GameDatabase.Peso(floatTarget),
                      UiKit.Label(26, left == 0 ? UiKit.DarkGreen : left < 0 ? UiKit.Red : UiKit.Brown, TextAnchor.MiddleCenter, true));
            GUI.Label(new Rect(dr.x, dr.yMax + 36f, dr.width, 26f), status, UiKit.Label(18, left < 0 ? UiKit.Red : UiKit.Muted, TextAnchor.MiddleCenter, true));
            // helpers, under the money buttons
            float hy = a.y + 4f + 3f * (bh + 10f) + 4f, hw = bw * 2f + 10f;
            if (GUI.Button(new Rect(a.x + 10f, hy, hw * 0.62f, 52f), Lang.T("Ayusin mo na", "Fill it for me"), UiKit.Button(UiKit.Orange, 19)))
            {
                FillFloatForMe();
                Sfx.Play("coin", 0.7f);
                FinishOpenTask();
                return;
            }
            if (drawer.Count > 0 && GUI.Button(new Rect(a.x + 10f + hw * 0.62f + 8f, hy, hw * 0.38f - 8f, 52f), Lang.T("Ulitin", "Clear"), UiKit.Button(UiKit.Gray, 18)))
            { drawer.Clear(); Sfx.Play("tap"); }
        }

        /// <summary>A good starting mix for the target: a few hundreds, fifties and twenties, coins for the rest.</summary>
        void FillFloatForMe()
        {
            drawer.Clear();
            int left = floatTarget;
            void Put(int v, int n) { for (int k = 0; k < n && v <= left; k++) { drawer.Add(v); left -= v; } }
            Put(100, Mathf.Max(0, floatTarget / 100 - 2));   // keep P200 in smaller money for making change
            Put(50, 2);
            Put(20, 3);
            Put(10, 3);
            Put(5, 4);
            foreach (int v in FloatMoney) while (v <= left) { drawer.Add(v); left -= v; }
        }

        // ---- the BUKAS sign
        void DrawSignTask(Rect a)
        {
            var e = Event.current;
            var hook = new Vector2(a.center.x, a.y + 20f);
            GUI.DrawTexture(new Rect(hook.x - 120f, hook.y - 6f, 240f, 8f), Solid(UiKit.Wood));
            GUI.DrawTexture(new Rect(hook.x - 4f, hook.y, 8f, 24f), Solid(new Color(0.5f, 0.5f, 0.52f)));
            float sw = 300f, sh = 120f;
            float lowY = a.yMax - sh - 10f, highY = hook.y + 30f;
            float sy = Mathf.Lerp(lowY, highY, signLift);
            var sr = new Rect(hook.x - sw / 2f, sy, sw, sh);
            if (otStep == 0)
            {
                if (e.type == EventType.MouseDown && sr.Contains(e.mousePosition)) { otDragging = true; otDragPos = e.mousePosition; e.Use(); }
                else if (e.type == EventType.MouseDrag && otDragging)
                {
                    signLift = Mathf.Clamp01(signLift + (otDragPos.y - e.mousePosition.y) / (lowY - highY));
                    otDragPos = e.mousePosition;
                    e.Use();
                    if (signLift >= 0.97f) { signLift = 1f; otStep = 1; otDragging = false; Sfx.Play("tap"); }
                }
                else if (e.type == EventType.MouseUp) otDragging = false;
            }
            else
            {
                if (e.type == EventType.MouseDown && a.Contains(e.mousePosition)) { otDragging = true; otDragPos = e.mousePosition; e.Use(); }
                else if (e.type == EventType.MouseDrag && otDragging)
                {
                    signFlip = Mathf.Clamp01(signFlip + Mathf.Max(0f, e.mousePosition.x - otDragPos.x) / 260f);
                    otDragPos = e.mousePosition;
                    e.Use();
                    if (signFlip >= 1f) { otDragging = false; Sfx.Play("unlock", 0.6f); FinishOpenTask(); }
                }
                else if (e.type == EventType.MouseUp) otDragging = false;
            }
            if (otStep == 1) GUI.DrawTexture(new Rect(hook.x - 2f, hook.y + 20f, 4f, sy - hook.y - 20f), Solid(new Color(0.4f, 0.3f, 0.2f)));
            float sx = Mathf.Abs(Mathf.Cos(signFlip * Mathf.PI));   // flipping over
            bool open = signFlip > 0.5f;
            var face = new Rect(hook.x - sw * sx / 2f, sy, Mathf.Max(4f, sw * sx), sh);
            GUI.Box(face, GUIContent.none, UiKit.Slice(open ? UiKit.DarkGreen : UiKit.Red, 14f, 14, Color.white, 4f));
            if (sx > 0.3f) GUI.Label(face, open ? "BUKAS" : "SARADO", UiKit.Label(44, Color.white, TextAnchor.MiddleCenter, true));
        }
    }
}
