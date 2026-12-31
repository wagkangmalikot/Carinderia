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
    ///   sign   pull up the rolling door, hang the sign on its nail, then swipe to turn it from SARADO to BUKAS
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

        // sign (signLift = how far the rolling door is up, signFlip = 0 SARADO .. 1 BUKAS)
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
                default: ResetSignTask(); break;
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
            bool inWorld = !IsKnownPanelTask(id) && Builder != null && Builder.HasGate && Cam != null;
            if (inWorld)
            {   // the door job happens on the real 3D door: just a small card with what to do
                var c = new Rect(w - 16f - Mathf.Min(600f, w - 32f), M + TopH + 8f, Mathf.Min(600f, w - 32f), 104f);
                GUI.Box(c, GUIContent.none, UiKit.Panel);
                UiKit.DrawIcon(new Rect(c.x + 18f, c.y + 18f, 40f, 40f), OpenTaskIcon(id), UiKit.Orange);
                GUI.Label(new Rect(c.x + 70f, c.y + 8f, c.width - 150f, 40f), OpenTaskName(id), UiKit.Label(22, UiKit.Brown, TextAnchor.MiddleLeft, true));
                GUI.Label(new Rect(c.x + 70f, c.y + 48f, c.width - 150f, 44f), OpenTaskHint(id), UiKit.Label(19, UiKit.DarkGreen, TextAnchor.MiddleLeft, true));
                if (GUI.Button(new Rect(c.xMax - 68f, c.y + 24f, 54f, 54f), GUIContent.none, UiKit.ButtonSmall(UiKit.Gray, 20))) { CancelOpenTask(); return; }
                UiKit.DrawIcon(new Rect(c.xMax - 58f, c.y + 34f, 34f, 34f), "close", Color.white);
                DrawSignTaskWorld(w, c);
                return;
            }
            var r = TaskDockRect(w);   // right side; the camera shows the real spot on the left (GameManager.Gate.cs)
            GUI.Box(r, GUIContent.none, UiKit.Panel);
            UiKit.DrawIcon(new Rect(r.x + 20f, r.y + 16f, 44f, 44f), OpenTaskIcon(id), UiKit.Orange);
            GUI.Label(new Rect(r.x + 76f, r.y + 10f, r.width - 160f, 40f), OpenTaskName(id), UiKit.Label(25, UiKit.Brown, TextAnchor.MiddleLeft, true));
            GUI.Label(new Rect(r.x + 76f, r.y + 48f, r.width - 160f, 30f), OpenTaskHint(id), UiKit.Label(18, UiKit.Muted, TextAnchor.MiddleLeft));
            if (GUI.Button(new Rect(r.xMax - 70f, r.y + 14f, 54f, 54f), GUIContent.none, UiKit.ButtonSmall(UiKit.Gray, 20))) { CancelOpenTask(); return; }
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

        static bool IsKnownPanelTask(string id) => id == "trays" || id == "tables" || id == "gas" || id == "float" || id == "sweep" || id == "wipe";

        // ---- the door job, done on the real 3D rolling door and sign (StallBuilder.Gate.cs)
        float signGrabCarry; Vector2 signGrabFinger;

        void DrawSignTaskWorld(float w, Rect card)
        {
            var e = Event.current;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f), t = Time.unscaledTime;
            // every tap on the 3D view belongs to this job (the card's close button has already had its turn)
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag || e.type == EventType.MouseUp) && !card.Contains(e.mousePosition)) e.Use();

            WorldToGui(Builder.GateBarWorldAt(0f), out Vector2 barLow);
            WorldToGui(Builder.GateBarWorldAt(1f), out Vector2 barHigh);
            WorldToGui(Builder.GateBarWorldAt(signLift), out Vector2 barNow);
            WorldToGui(Builder.GateNailWorld, out Vector2 nailG);
            WorldToGui(Builder.GateSignRestWorld, out Vector2 restG);
            WorldToGui(Builder.GateSignBoardWorld, out Vector2 boardG);
            float doorPx = Mathf.Max(60f, barLow.y - barHigh.y);

            if (e.type == EventType.Repaint && SignPointer(out Vector2 p, out bool pressed, out bool held))
            {
                bool onCard = card.Contains(p);
                if (otStep == 0)
                {   // grab the door anywhere and pull it up; past halfway it rolls the rest itself, else it drops
                    if (pressed && !onCard) { shutterHeld = true; shutterGrabY = p.y; shutterGrabLift = signLift; }
                    if (shutterHeld && held)
                    {
                        float before = signLift;
                        signLift = Mathf.Clamp01(shutterGrabLift + (shutterGrabY - p.y) / doorPx);
                        shutterRattle += Mathf.Abs(signLift - before) * 300f;
                    }
                    else
                    {
                        if (shutterHeld) { shutterHeld = false; shutterVel = signLift > 0.45f ? 0.6f : 0f; }
                        if (signLift > 0.45f) { shutterVel += 3f * dt; signLift += shutterVel * dt; }
                        else if (signLift > 0f)
                        {
                            shutterVel -= 4f * dt; signLift += shutterVel * dt;
                            if (signLift <= 0f) { signLift = 0f; shutterVel = 0f; Sfx.Play("tap", 0.6f); }
                        }
                        if (signLift > 0f) shutterRattle += Mathf.Abs(shutterVel) * dt * 300f;
                    }
                    if (shutterRattle > 26f) { shutterRattle = 0f; Sfx.Play("tap", 0.22f); }
                    if (signLift >= 1f) { signLift = 1f; otStep = 1; Sfx.Play("unlock", 0.5f); }
                }
                else if (otStep == 1)
                {   // pick the real sign up and carry it to the nail
                    if (pressed && !onCard && Vector2.Distance(p, boardG) < 130f) { signHeld = true; signGrabFinger = p; signGrabCarry = signCarry; Sfx.Play("tap", 0.4f); }
                    var along = nailG - restG;
                    if (signHeld && held)
                    {
                        float before = signCarry;
                        float k = Vector2.Dot(p - signGrabFinger, along) / Mathf.Max(1f, along.sqrMagnitude);
                        signCarry = Mathf.Clamp01(signGrabCarry + k);
                        signSwingVel += (signCarry - before) * 400f;   // carrying it makes it swing
                        if (signCarry > 0.9f) { signCarry = 1f; signHeld = false; signHung = true; otStep = 2; signSwingVel += 60f; Sfx.Play("serve", 0.5f); }
                    }
                    else
                    {
                        signHeld = false;
                        signCarry = Mathf.MoveTowards(signCarry, 0f, 2.5f * dt);   // let go: it drops back down
                    }
                }
                else if (otStep == 2)
                {   // swipe across the real sign to turn it round
                    if (pressed && !onCard) { signFlipping = true; signFlipStartX = p.x; signFlipStartAngle = signFlipAngle; signFlipSpeed = 0f; }
                    if (signFlipping && held)
                    {
                        float before = signFlipAngle;
                        signFlipAngle = Mathf.Clamp(signFlipStartAngle + Mathf.Abs(p.x - signFlipStartX) * 0.75f, 0f, 180f);
                        signFlipSpeed = (signFlipAngle - before) / Mathf.Max(dt, 0.001f);
                        signSwingVel += (signFlipAngle - before) * 0.15f;
                    }
                    else
                    {
                        if (signFlipping) { signFlipping = false; signFlipSpeed = signFlipAngle >= 90f || signFlipSpeed > 500f ? 1f : 0f; }
                        bool toOpen = signFlipSpeed > 0f;
                        signFlipAngle = Mathf.MoveTowards(signFlipAngle, toOpen ? 180f : 0f, (toOpen ? 620f : 380f) * dt);
                        if (signFlipAngle <= 0f) signFlipSpeed = 0f;
                    }
                    if (signFlipAngle >= 180f && !signFlipping) { otStep = 3; signDoneAt = t; signSwingVel += 70f; Sfx.Play("bell", 0.6f); }
                }
                else if (signDoneAt >= 0f && t - signDoneAt > 1.2f)
                { signDoneAt = -1f; Sfx.Play("unlock", 0.5f); FinishOpenTask(); return; }
                signFlip = signFlipAngle / 180f;
                if (otStep <= 1 && !signHeld && signCarry <= 0f) signSwing = Mathf.MoveTowards(signSwing, 0f, 60f * dt);
                else
                {
                    signSwingVel += (-55f * signSwing - 2.6f * signSwingVel) * dt;
                    signSwing = Mathf.Clamp(signSwing + signSwingVel * dt, -38f, 38f);
                }
            }

            // ---- cues drawn over the 3D view
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 5f);
            if (otStep == 0 && !shutterHeld)
            {
                float bob = Mathf.Abs(Mathf.Sin(t * 4f)) * 16f;
                Cue(new Vector2(barNow.x, barNow.y - 60f - bob), "^\n" + Lang.T("HILAHIN PATAAS", "PULL UP"));
            }
            else if (otStep == 1)
            {
                float rr = 46f + 10f * pulse;
                GUI.Box(new Rect(nailG.x - rr, nailG.y - rr, rr * 2f, rr * 2f), GUIContent.none,
                        UiKit.Slice(new Color(1f, 0.85f, 0.3f, 0.15f + 0.15f * pulse), rr, 20, new Color(1f, 0.7f, 0.2f, 0.9f), 4f));
                if (!signHeld) Cue(new Vector2(boardG.x, boardG.y - 90f), Lang.T("Hawakan ang karatula", "Grab the sign"));
            }
            else if (otStep == 2 && !signFlipping && signFlipAngle <= 0f)
                Cue(new Vector2(boardG.x + Mathf.Sin(t * 4f) * 16f, boardG.y + 90f), "<<  " + Lang.T("I-swipe para baligtarin", "Swipe to turn it") + "  >>");
            else if (otStep == 3)
                Cue(new Vector2(boardG.x, boardG.y + 90f), Lang.T("Bukas na!", "We're open!"));
        }

        /// <summary>A label with a soft dark backing, readable over the 3D scene.</summary>
        void Cue(Vector2 at, string text)
        {
            var st = UiKit.Label(24, Color.white, TextAnchor.MiddleCenter, true);
            var size = st.CalcSize(new GUIContent(text));
            var r = new Rect(at.x - size.x / 2f - 18f, at.y - size.y / 2f - 8f, size.x + 36f, size.y + 16f);
            GUI.Box(r, GUIContent.none, UiKit.Slice(new Color(0.15f, 0.1f, 0.06f, 0.6f), 16f, 16));
            GUI.Label(r, text, st);
        }

        string OpenTaskHint(string id)
        {
            switch (id)
            {
                case "trays": return Lang.T("I-drag ang bawat tray at sandok sa lugar nito sa counter", "Drag each tray and ladle to its place on the counter");
                case "tables": return Lang.T("I-drag ang plato at kubyertos sa bawat puwesto sa mesa", "Drag the plates and cutlery to each place on the table");
                case "gas": return otStep == 0 ? Lang.T("Ikutin ang balbula ng tangke - i-drag paikot", "Turn the tank valve - drag around it")
                                               : Lang.T("Pindutin nang matagal para sindihan ang kalan", "Hold to light the stove");
                case "float": return Lang.T("Ilagay ang " + GameDatabase.Peso(floatTarget) + " sa kaha, may barya para sa panukli",
                                           "Put " + GameDatabase.Peso(floatTarget) + " in the drawer, with coins for change");
                default: return otStep == 0 ? Lang.T("Hilahin pataas ang rolling door - i-drag pataas", "Drag up to roll the door up")
                                : otStep == 1 ? Lang.T("Dalhin ang karatula sa pako", "Carry the sign up to the nail")
                                : otStep == 2 ? Lang.T("I-swipe ang karatula: BUKAS!", "Swipe the sign to turn it: OPEN!")
                                              : Lang.T("Bukas na ang karinderya!", "The carinderia is open!");
            }
        }

        // ---- trays
        void DrawTraysTask(Rect a)
        {
            var e = Event.current;
            bool tables = openTaskDoing == "tables";   // the same job on the dining tables, with plates and cutlery
            // the wooden counter (or the tablecloth) with 4 woven mats to fill
            var counter = new Rect(a.x + a.width * 0.42f, a.y + 10f, a.width * 0.58f, a.height - 20f);
            var top = WashPic(tables ? "wipe_table" : "setup_counter");
            if (top != null) GUI.DrawTexture(counter, top, ScaleMode.ScaleAndCrop, true, 0f, Color.white, 0f, 16f);
            Rect Slot(int i) => new Rect(counter.x + 20f + (i % 2) * (counter.width - 40f) / 2f, counter.y + 20f + (i / 2) * (counter.height - 40f) / 2f,
                                         (counter.width - 60f) / 2f, (counter.height - 60f) / 2f);
            var mat = WashPic("setup_mat");
            for (int s = 0; s < 4; s++)
            {
                if (mat != null) GUI.DrawTexture(Slot(s), mat, ScaleMode.StretchToFill);
                if (trayDragIdx < 0) continue;
                bool free = true;
                foreach (var p in trayPlacedAt) if (p == s) free = false;
                if (free)   // while you carry something: the places it can go
                    GUI.Box(Slot(s), GUIContent.none, UiKit.Slice(new Color(1f, 0.9f, 0.4f, Slot(s).Contains(e.mousePosition) ? 0.4f : 0.12f),
                                                                  12f, 12, new Color(1f, 0.75f, 0.2f, 0.95f), 3f));
            }
            // the things to set out, in the space left of the counter (never over it)
            float side = Mathf.Min(150f, (a.width * 0.42f - 18f) / 2f);
            Rect Home(int i) => new Rect(a.x + (i % 2) * (side + 8f), a.y + 14f + (i / 2) * (side + 12f), side, side);
            int placed = 0;
            for (int i = 0; i < 4; i++)
            {
                if (trayPlacedAt[i] >= 0) { placed++; DrawCounterThing(Slot(trayPlacedAt[i]), i); continue; }
                if (i == trayDragIdx) continue;
                var h = Home(i);
                GUI.Box(h, GUIContent.none, UiKit.Slice(UiKit.Card, 14f, 14, UiKit.CardEdge, 2f));
                DrawCounterThing(new Rect(h.x + 6f, h.y + 4f, h.width - 12f, h.height - 32f), i);
                GUI.Label(new Rect(h.x, h.yMax - 28f, h.width, 24f),
                          tables ? (i < 2 ? Lang.T("Plato", "Plate") : Lang.T("Kubyertos", "Cutlery"))
                                 : (i < 2 ? Lang.T("Bandehado", "Tray") : Lang.T("Sandok", "Ladle")),
                          UiKit.Label(16, UiKit.Brown, TextAnchor.MiddleCenter, true));
                if (e.type == EventType.MouseDown && h.Contains(e.mousePosition)) { trayDragIdx = i; otDragPos = e.mousePosition; e.Use(); Sfx.Play("tap", 0.5f); }
            }
            if (trayDragIdx >= 0)
            {
                if (e.type == EventType.MouseDrag) { otDragPos = e.mousePosition; e.Use(); }
                DrawCounterThing(new Rect(otDragPos.x - 75f, otDragPos.y - 65f, 150f, 130f), trayDragIdx);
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

        /// <summary>The steel serving tray (bandehado) and the sandok; on the tables, a plate and the spoon and fork.
        /// Pictures from Tools/Blender/build_setup_view.py.</summary>
        void DrawCounterThing(Rect r, int i)
        {
            bool tables = openTaskDoing == "tables";
            var pic = WashPic(i < 2 ? (tables ? "wash_plate" : "setup_tray") : (tables ? "setup_cutlery" : "setup_ladle"));
            if (pic != null) GUI.DrawTexture(r, pic, ScaleMode.ScaleToFit);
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
        /// <summary>Change you can make: the money in bills and coins of P50 and under.</summary>
        int DrawerSmall { get { int t = 0; foreach (int v in drawer) if (v <= 50) t += v; return t; } }
        int SmallNeeded => Mathf.Min(floatTarget, Mathf.Max(100, floatTarget / 3));

        void DrawFloatTask(Rect a)
        {
            int total = DrawerTotal, left = floatTarget - total;
            // ---- money to tap, left side: 2 columns x 3 rows (the bills and coins themselves, no labels)
            float colW = a.width * 0.42f;
            float bw = Mathf.Min(160f, (colW - 30f) / 2f), bh = 78f;
            for (int i = 0; i < FloatMoney.Length; i++)
            {
                var br = new Rect(a.x + 10f + (i % 2) * (bw + 10f), a.y + 4f + (i / 2) * (bh + 10f), bw, bh);
                bool fits = FloatMoney[i] <= left;
                var oldc = GUI.color;
                GUI.color = fits ? Color.white : new Color(1f, 1f, 1f, 0.4f);
                GUI.Box(br, GUIContent.none, UiKit.Slice(new Color(1f, 0.98f, 0.92f), 16f, 16, fits ? new Color(0.45f, 0.7f, 0.35f) : UiKit.CardEdge, 3f));
                var pic = MoneyPic(FloatMoney[i]);
                if (pic != null) Tex(new Rect(br.x + 8f, br.y + 8f, br.width - 16f, br.height - 16f), pic);
                else GUI.Label(br, GameDatabase.Peso(FloatMoney[i]), UiKit.Label(22, UiKit.Brown, TextAnchor.MiddleCenter, true));
                GUI.color = oldc;
                if (GUI.Button(br, GUIContent.none, GUIStyle.none) && fits) { drawer.Add(FloatMoney[i]); Sfx.Play("coin", 0.6f); }
            }

            // ---- the cash drawer, right side: one slot per kind of money, like a real kaha
            var dr = new Rect(a.x + colW + 10f, a.y + 4f, a.width - colW - 20f, a.height - 150f);
            GUI.Box(dr, GUIContent.none, UiKit.Slice(new Color(0.35f, 0.24f, 0.16f), 14f, 14));
            int slots = FloatMoney.Length;
            float sw = (dr.width - 14f - (slots / 2 - 1) * 8f) / (slots / 2), sh = (dr.height - 22f) / 2f;
            for (int i = 0; i < slots; i++)
            {
                int v = FloatMoney[i], n = 0;
                foreach (int d in drawer) if (d == v) n++;
                var sr = new Rect(dr.x + 7f + (i % (slots / 2)) * (sw + 8f), dr.y + 7f + (i / (slots / 2)) * (sh + 8f), sw, sh);
                GUI.Box(sr, GUIContent.none, UiKit.Slice(new Color(0.25f, 0.17f, 0.11f), 10f, 10));
                var pic = MoneyPic(v);
                for (int k = 0; k < Mathf.Min(n, 5) && pic != null; k++)   // a little stack
                    Tex(new Rect(sr.x + 6f + k * 3f, sr.y + 8f - k * 3f + 10f, sr.width - 16f, sr.height - 40f), pic);
                if (n == 0 && pic != null) { var c = GUI.color; GUI.color = new Color(1f, 1f, 1f, 0.15f); Tex(new Rect(sr.x + 6f, sr.y + 18f, sr.width - 16f, sr.height - 40f), pic); GUI.color = c; }
                GUI.Label(new Rect(sr.x, sr.yMax - 26f, sr.width, 24f), n > 0 ? "x" + n : "-", UiKit.Label(18, n > 0 ? Color.white : new Color(1f, 1f, 1f, 0.4f), TextAnchor.MiddleCenter, true));
                if (n > 0 && GUI.Button(sr, GUIContent.none, GUIStyle.none)) { drawer.Remove(v); Sfx.Play("coin", 0.4f); }   // tap a slot to take one back out
            }
            if (drawer.Count == 0)
                GUI.Label(new Rect(dr.x, dr.yMax - 40f, dr.width, 34f), Lang.T("Tap ang pera sa kaliwa para ilagay", "Tap the money on the left to put it in"),
                          UiKit.Label(17, new Color(1f, 0.9f, 0.75f), TextAnchor.MiddleCenter, true));

            // ---- total, and the change rule: a drawer of only P100s can't give change
            int small = DrawerSmall, need = SmallNeeded;
            bool exact = left == 0, changeOk = small >= need;
            GUI.Label(new Rect(dr.x, dr.yMax + 4f, dr.width, 32f), GameDatabase.Peso(total) + " / " + GameDatabase.Peso(floatTarget),
                      UiKit.Label(26, exact ? UiKit.DarkGreen : left < 0 ? UiKit.Red : UiKit.Brown, TextAnchor.MiddleCenter, true));
            string status = left > 0 ? Lang.T("Kulang pa " + GameDatabase.Peso(left), GameDatabase.Peso(left) + " to go")
                          : left < 0 ? Lang.T("Sobra - tap ang isa sa kaha para ilabas", "Too much - tap one in the drawer to take it out")
                          : changeOk ? Lang.T("Sakto! May panukli na.", "Exact, with change ready!")
                          : Lang.T("Sakto, pero walang panukli! Kailangan ng " + GameDatabase.Peso(need) + " sa barya at maliliit.",
                                   "Exact, but no change! Keep " + GameDatabase.Peso(need) + " in coins and small bills.");
            GUI.Label(new Rect(dr.x - 10f, dr.yMax + 36f, dr.width + 20f, 44f), status,
                      UiKit.Label(16, left < 0 || (exact && !changeOk) ? UiKit.Red : exact ? UiKit.DarkGreen : UiKit.Muted, TextAnchor.UpperCenter, true));
            GUI.Label(new Rect(dr.x, dr.yMax + 80f, dr.width, 24f),
                      Lang.T("Panukli (P50 pababa): ", "Change (P50 and under): ") + GameDatabase.Peso(small) + " / " + GameDatabase.Peso(need),
                      UiKit.Label(15, changeOk ? UiKit.DarkGreen : UiKit.Muted, TextAnchor.MiddleCenter, true));

            // ---- helpers under the money, and "Done" when it's right (nothing closes by itself)
            float hy = a.y + 4f + 3f * (bh + 10f) + 4f, hw = bw * 2f + 10f;
            if (GUI.Button(new Rect(a.x + 10f, hy, hw * 0.6f, 52f), Lang.T("Ayusin mo na", "Fill it for me"), UiKit.ButtonH(52f, UiKit.Orange, 18)))
            { FillFloatForMe(); Sfx.Play("coin", 0.7f); }
            if (drawer.Count > 0 && GUI.Button(new Rect(a.x + 10f + hw * 0.6f + 8f, hy, hw * 0.4f - 8f, 52f), Lang.T("Ulitin", "Clear"), UiKit.ButtonH(52f, UiKit.Gray, 18)))
            { drawer.Clear(); Sfx.Play("tap"); }
            bool ready = exact && changeOk;
            var done = new Rect(a.x + 10f, hy + 62f, hw, 60f);
            bool prevEnabled = GUI.enabled;
            GUI.enabled = prevEnabled && ready;
            if (GUI.Button(done, ready ? Lang.T("Isara ang kaha", "Close the drawer") : Lang.T("Ayusin muna ang kaha", "Get the drawer right first"),
                           UiKit.ButtonH(60f, ready ? UiKit.Green : UiKit.Gray, 18)))
            { GUI.enabled = prevEnabled; Sfx.Play("register", 0.6f); FinishOpenTask(); return; }
            GUI.enabled = prevEnabled;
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

        // ---- opening up: roll up the shutter, hang the sign on its nail, flip it to BUKAS
        // Read straight from the pointer every frame (like the wash chore): on phones / the browser, touch drags
        // don't always arrive as GUI drag events, which is why the old sign couldn't be dragged.
        const float SignW = 300f, SignH = 118f, SignString = 56f, SignSnap = 60f;
        Vector2 signPos;                    // where the two strings meet (the loop that goes on the nail)
        Vector2 signGrab;                   // finger offset while holding the sign
        bool signHeld, signHung, signPrevHeld, signFlipping;
        float signSwing, signSwingVel;      // the sign swinging on its string (degrees)
        float signFlipAngle, signFlipStartX, signFlipStartAngle, signFlipSpeed;
        float shutterVel, shutterGrabY, shutterGrabLift, shutterRattle;
        bool shutterHeld;
        float signDoneAt;

        void ResetSignTask()
        {
            signLift = 0f; signFlip = 0f; signFlipAngle = 0f; signFlipSpeed = 0f;
            signHeld = signHung = signFlipping = shutterHeld = false;
            signPrevHeld = true;            // a finger still down from tapping the checklist doesn't count as a grab
            signSwing = -7f; signSwingVel = 0f; shutterVel = 0f; shutterRattle = 0f;
            signPos = new Vector2(-9999f, 0f);   // placed on the first frame (needs the panel's rect)
            signCarry = 0f;
            signDoneAt = -1f;
        }

        bool SignPointer(out Vector2 p, out bool pressed, out bool held)
        {
            p = default; pressed = held = false;
            if (quitPrompt) return false;   // paused: the sign can't be painted behind the pause box
            if (!TapInput.Pointer(out Vector2 sp, out _, out bool h, out _)) return false;
            p = GUIUtility.ScreenToGUIPoint(new Vector2(sp.x, Screen.height - sp.y));
            held = h; pressed = h && !signPrevHeld; signPrevHeld = h;
            return true;
        }

        static Matrix4x4 SignAbout(Vector2 p, float deg, float sx = 1f)
            => Matrix4x4.Translate(p) * Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 0f, deg), new Vector3(sx, 1f, 1f)) * Matrix4x4.Translate(-(Vector3)p);

        void SignLine(Vector2 p1, Vector2 p2, float th, Color c)
        {
            var d = p2 - p1; var m = GUI.matrix;
            GUI.matrix = m * SignAbout(p1, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            GUI.DrawTexture(new Rect(p1.x, p1.y - th / 2f, d.magnitude, th), Solid(c));
            GUI.matrix = m;
        }

        void DrawSignTask(Rect a)
        {
            var e = Event.current;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f), t = Time.unscaledTime;
            var nail = new Vector2(a.center.x + 90f, a.y + 40f);
            var rest = new Vector2(a.x + 30f + SignW / 2f, a.yMax - 16f - SignH - SignString);
            if (signPos.x < -9000f) signPos = rest;

            // keep the panel's taps to ourselves (the work is done from the polled pointer below)
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag || e.type == EventType.MouseUp) && a.Contains(e.mousePosition)) e.Use();

            // ---------------- input + physics, once a frame
            if (e.type == EventType.Repaint && SignPointer(out Vector2 p, out bool pressed, out bool held))
            {
                if (otStep == 0)
                {   // the rolling door: drag it up; let go past halfway and it rolls the rest itself, else it drops
                    float doorBottom = a.yMax - a.height * signLift;
                    if (pressed && a.Contains(p) && p.y < doorBottom + 30f) { shutterHeld = true; shutterGrabY = p.y; shutterGrabLift = signLift; }
                    if (shutterHeld && held)
                    {
                        float before = signLift;
                        signLift = Mathf.Clamp01(shutterGrabLift + (shutterGrabY - p.y) / (a.height * 0.85f));
                        shutterRattle += Mathf.Abs(signLift - before) * a.height;
                    }
                    else
                    {
                        if (shutterHeld) { shutterHeld = false; shutterVel = signLift > 0.45f ? 0.6f : 0f; }
                        if (signLift > 0.45f) { shutterVel += 3f * dt; signLift += shutterVel * dt; }
                        else if (signLift > 0f)
                        {
                            shutterVel -= 4f * dt; signLift += shutterVel * dt;
                            if (signLift <= 0f) { signLift = 0f; shutterVel = 0f; Sfx.Play("tap", 0.6f); }   // clank
                        }
                        if (signLift > 0f) shutterRattle += Mathf.Abs(shutterVel) * dt * a.height;
                    }
                    if (shutterRattle > 26f) { shutterRattle = 0f; Sfx.Play("tap", 0.22f); }
                    if (signLift >= 1f) { signLift = 1f; otStep = 1; Sfx.Play("unlock", 0.5f); }
                }
                else if (otStep == 1)
                {   // pick the sign up off the floor and hang its string on the nail
                    var hit = new Rect(signPos.x - SignW / 2f - 24f, signPos.y - 10f, SignW + 48f, SignString + SignH + 34f);
                    if (pressed && hit.Contains(p)) { signHeld = true; signGrab = signPos - p; Sfx.Play("tap", 0.4f); }
                    if (signHeld && held)
                    {
                        var to = p + signGrab;
                        float vx = (to.x - signPos.x) / Mathf.Max(dt, 0.001f);
                        signPos = to;
                        signSwingVel += -vx * 0.9f * dt * 60f * 0.02f;   // carrying it makes it swing
                        if (Vector2.Distance(signPos, nail) < SignSnap)
                        {
                            signPos = nail; signHeld = false; signHung = true; otStep = 2;
                            signSwingVel += 60f; Sfx.Play("serve", 0.5f);
                        }
                    }
                    else
                    {
                        signHeld = false;
                        signPos = Vector2.MoveTowards(signPos, rest, 1100f * dt);   // let go: it drops back down
                    }
                }
                else if (otStep == 2)
                {   // swipe across it to turn it round: past halfway (or a quick flick) and it turns to BUKAS
                    if (pressed && a.Contains(p)) { signFlipping = true; signFlipStartX = p.x; signFlipStartAngle = signFlipAngle; signFlipSpeed = 0f; }
                    if (signFlipping && held)
                    {
                        float before = signFlipAngle;
                        signFlipAngle = Mathf.Clamp(signFlipStartAngle + Mathf.Abs(p.x - signFlipStartX) * 0.75f, 0f, 180f);
                        signFlipSpeed = (signFlipAngle - before) / Mathf.Max(dt, 0.001f);
                        signSwingVel += (signFlipAngle - before) * 0.15f;
                    }
                    else
                    {
                        if (signFlipping) { signFlipping = false; signFlipSpeed = signFlipAngle >= 90f || signFlipSpeed > 500f ? 1f : 0f; }
                        bool toOpen = signFlipSpeed > 0f;
                        signFlipAngle = Mathf.MoveTowards(signFlipAngle, toOpen ? 180f : 0f, (toOpen ? 620f : 380f) * dt);
                        if (signFlipAngle <= 0f) signFlipSpeed = 0f;
                    }
                    if (signFlipAngle >= 180f && !signFlipping)
                    { otStep = 3; signDoneAt = t; signSwingVel += 70f; Sfx.Play("bell", 0.6f); }
                }
                else if (signDoneAt >= 0f && t - signDoneAt > 1.0f)
                {   // let it swing a moment so you see BUKAS, then done
                    signDoneAt = -1f; Sfx.Play("unlock", 0.5f); FinishOpenTask(); return;
                }
                signFlip = signFlipAngle / 180f;
                float restToNail = Mathf.Max(1f, Vector2.Distance(rest, nail));
                signCarry = signHung ? 1f : Mathf.Clamp01(1f - Vector2.Distance(signPos, nail) / restToNail);   // the 3D sign follows

                // the swing: a damped pendulum (leans against the wall while it's on the floor)
                if (otStep <= 1 && !signHeld) signSwing = Mathf.MoveTowards(signSwing, -7f, 60f * dt);
                else
                {
                    signSwingVel += (-55f * signSwing - 2.6f * signSwingVel) * dt;
                    signSwing = Mathf.Clamp(signSwing + signSwingVel * dt, -38f, 38f);
                }
            }

            // ---------------- drawing
            // the wall: painted hollow blocks
            GUI.Box(a, GUIContent.none, UiKit.Slice(new Color(0.93f, 0.88f, 0.76f), 14f, 14));
            var joint = new Color(0.7f, 0.64f, 0.52f, 0.45f);
            for (float y = a.y + 44f, row = 0; y < a.yMax - 14f; y += 44f, row++)
            {
                GUI.DrawTexture(new Rect(a.x + 6f, y, a.width - 12f, 2f), Solid(joint));
                for (float x = a.x + (row % 2 == 0 ? 60f : 120f); x < a.xMax - 10f; x += 120f)
                    GUI.DrawTexture(new Rect(x, y - 42f, 2f, 42f), Solid(joint));
            }
            GUI.DrawTexture(new Rect(a.x + 4f, a.yMax - 16f, a.width - 8f, 12f), Solid(UiKit.Wood));   // the counter ledge
            // the nail (glows to show where the sign goes)
            if (otStep == 1)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 5f), rr = SignSnap * (0.8f + 0.2f * pulse);
                GUI.Box(new Rect(nail.x - rr, nail.y - rr, rr * 2f, rr * 2f), GUIContent.none,
                        UiKit.Slice(new Color(1f, 0.85f, 0.3f, 0.12f + 0.12f * pulse), rr, 20, new Color(1f, 0.7f, 0.2f, 0.7f), 3f));
            }
            GUI.Box(new Rect(nail.x - 7f, nail.y - 5f, 14f, 14f), GUIContent.none, UiKit.Slice(new Color(0f, 0f, 0f, 0.25f), 7f, 7));
            GUI.Box(new Rect(nail.x - 7f, nail.y - 7f, 14f, 14f), GUIContent.none, UiKit.Slice(new Color(0.55f, 0.56f, 0.6f), 7f, 7, new Color(0.3f, 0.3f, 0.33f), 2f));

            // the sign
            {
                var m = GUI.matrix;
                GUI.matrix = m * SignAbout(signPos, signSwing);
                float cos = Mathf.Cos(signFlipAngle * Mathf.Deg2Rad), aw = Mathf.Abs(cos);
                bool open = cos < 0f;
                var board = new Rect(signPos.x - SignW / 2f, signPos.y + SignString, SignW, SignH);
                float hx = (SignW / 2f - 26f) * aw;
                var holeL = new Vector2(signPos.x - hx, board.y + 14f); var holeR = new Vector2(signPos.x + hx, board.y + 14f);
                var str = new Color(0.33f, 0.24f, 0.15f);
                SignLine(signPos, holeL, 3f, str); SignLine(signPos, holeR, 3f, str);
                // shadow on the wall
                var shadow = new Rect(signPos.x - SignW * Mathf.Max(aw, 0.04f) / 2f + 8f, board.y + 10f, SignW * Mathf.Max(aw, 0.04f), SignH);
                GUI.Box(shadow, GUIContent.none, UiKit.Slice(new Color(0f, 0f, 0f, 0.18f), 12f, 12));
                // the board itself, squeezed sideways as it turns
                GUI.matrix = GUI.matrix * SignAbout(board.center, 0f, Mathf.Max(aw, 0.03f));
                var frame = new Color(0.48f, 0.3f, 0.16f);
                GUI.Box(board, GUIContent.none, UiKit.Slice(aw < 0.12f ? frame * 0.8f : frame, 12f, 12, new Color(0.3f, 0.18f, 0.08f), 2f));
                var face = new Rect(board.x + 10f, board.y + 26f, board.width - 20f, board.height - 36f);
                Color paint = open ? new Color(0.16f, 0.55f, 0.27f) : new Color(0.8f, 0.17f, 0.13f);
                GUI.Box(face, GUIContent.none, UiKit.Slice(paint, 8f, 8, new Color(1f, 0.96f, 0.85f), 3f));
                GUI.Label(new Rect(face.x, face.y - 2f, face.width, face.height - 18f), open ? "BUKAS" : "SARADO", UiKit.Label(42, Color.white, TextAnchor.MiddleCenter, true));
                GUI.Label(new Rect(face.x, face.yMax - 26f, face.width, 22f), open ? Lang.T("Kain na po!", "Come in and eat!") : Lang.T("Balik po mamaya", "Please come back later"),
                          UiKit.Label(15, new Color(1f, 0.95f, 0.8f), TextAnchor.MiddleCenter, true));
                foreach (float hxs in new[] { board.x + 26f, board.xMax - 26f })   // the string holes
                    GUI.Box(new Rect(hxs - 5f, board.y + 9f, 10f, 10f), GUIContent.none, UiKit.Slice(new Color(0.2f, 0.12f, 0.05f), 5f, 5));
                GUI.matrix = m;
            }

            // the rolling door, over everything until it's up
            float housingH = 22f;
            if (otStep == 0)
            {
                float doorH = (a.height - housingH) * (1f - signLift);
                if (doorH > 1f)
                {
                    var door = new Rect(a.x + 4f, a.y + housingH, a.width - 8f, doorH);
                    GUI.BeginGroup(door);
                    var c1 = new Color(0.66f, 0.68f, 0.7f); var c2 = new Color(0.54f, 0.56f, 0.59f);
                    int k = 0;
                    for (float y = door.height; y > -18f; y -= 18f, k++)
                    {
                        GUI.DrawTexture(new Rect(0f, y - 18f, door.width, 18f), Solid(k % 2 == 0 ? c1 : c2));
                        GUI.DrawTexture(new Rect(0f, y - 18f, door.width, 2f), Solid(new Color(1f, 1f, 1f, 0.25f)));
                    }
                    GUI.DrawTexture(new Rect(0f, door.height - 16f, door.width, 16f), Solid(new Color(0.32f, 0.33f, 0.36f)));   // bottom bar
                    var handle = new Rect(door.width / 2f - 45f, door.height - 34f, 90f, 22f);
                    GUI.Box(handle, GUIContent.none, UiKit.Slice(new Color(0.22f, 0.22f, 0.24f), 10f, 10));
                    GUI.Box(new Rect(handle.x + 12f, handle.y + 6f, handle.width - 24f, 10f), GUIContent.none, UiKit.Slice(new Color(0.66f, 0.68f, 0.7f), 5f, 5));
                    if (!shutterHeld && signLift < 0.05f)
                    {   // a bouncing "pull up" cue
                        float bob = Mathf.Abs(Mathf.Sin(t * 4f)) * 14f;
                        GUI.Label(new Rect(0f, door.height - 110f - bob, door.width, 60f), "^\n" + Lang.T("HILAHIN PATAAS", "PULL UP"),
                                  UiKit.Label(24, Color.white, TextAnchor.MiddleCenter, true));
                    }
                    GUI.EndGroup();
                }
            }
            // the box the door rolls into
            GUI.Box(new Rect(a.x, a.y, a.width, housingH), GUIContent.none, UiKit.Slice(new Color(0.4f, 0.41f, 0.44f), 8f, 8));

            // cues for the other steps
            if (otStep == 1 && !signHeld)
                GUI.Label(new Rect(signPos.x - SignW / 2f, signPos.y - 34f, SignW, 30f), Lang.T("Hawakan at iakyat sa pako", "Grab it and hang it on the nail"),
                          UiKit.Label(17, UiKit.Brown, TextAnchor.MiddleCenter, true));
            if (otStep == 2 && !signFlipping && signFlipAngle <= 0f)
            {
                float nudge = Mathf.Sin(t * 4f) * 16f;
                GUI.Label(new Rect(nail.x - 200f + nudge, nail.y + SignString + SignH + 20f, 400f, 34f), "<<  " + Lang.T("I-swipe para baligtarin", "Swipe to turn it") + "  >>",
                          UiKit.Label(20, UiKit.Brown, TextAnchor.MiddleCenter, true));
            }
            if (otStep == 3)
                GUI.Label(new Rect(a.x, a.yMax - 64f, a.width * 0.4f, 44f), Lang.T("Bukas na!", "We're open!"), UiKit.Label(30, UiKit.DarkGreen, TextAnchor.MiddleCenter, true));
        }
    }
}
