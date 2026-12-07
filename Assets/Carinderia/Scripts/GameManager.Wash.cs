using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Chores done by hand (until staff take them over), as little mini-games:
    ///  - WASH a plate: rub the dirt off with the sponge (drag your finger over the spots), then hold BANLAWAN to
    ///    rinse it under the faucet; the clean plate goes to the rack and the next dirty one comes up.
    ///  - WIPE a table: rub the stains off with the basahan (rag).
    ///  - SWEEP: drag the walis over the crumbs and wrappers.
    ///  - RICE: wash the bigas (rub the cloudy water clear), then hold to pour water up to the line, then it cooks.
    /// Close any time: what's left stays dirty. Staff (the cleaner) do all of these for you.
    /// </summary>
    public partial class GameManager
    {
        public enum ChoreKind { Plate, Table, Sweep, Rice }
        public const int ScrubsPerPlate = 1;   // tests: Scrub() finishes one plate

        ChoreKind choreKind;
        System.Action choreDone;              // Table / Sweep: what finishing does
        readonly List<Vector3> choreSpots = new List<Vector3>();   // x, y (stage space), dirt 0..1
        bool choreRinsing;
        float choreRinse, choreLastRubSfx, plateDoneAt = -10f, washFinishedAt = -1f, choreSince;
        Vector2 chorePointer = new Vector2(-999f, -999f);
        bool choreDragging;
        int washTotal, washDone;
        const float RinseSeconds = 0.9f;

        static readonly Dictionary<string, Texture2D> washPics = new Dictionary<string, Texture2D>();
        static Texture2D WashPic(string n)
        {
            if (!washPics.TryGetValue(n, out var t)) { t = Resources.Load<Texture2D>("CarinderiaUI/cook_" + n); washPics[n] = t; }
            return t;
        }

        // ------------------------------------------------------------------ opening
        void OpenWashScreen()
        {
            washTotal = sinkPlates;
            washDone = 0;
            washFinishedAt = -1f;
            plateDoneAt = -10f;
            StartChore(ChoreKind.Plate, null);
            Sfx.Play("pour");
            if (Builder != null && Builder.Owner != null && Builder.HasPrepStations)
                Builder.Owner.Show(Builder.SinkSpot, Builder.SinkPos, "Wash");   // you, at the lababo
        }

        /// <summary>The player wipes a table: the rag mini-game (realistic), or straight away.</summary>
        public void PlayerWipeTable(DiningTable t)
        {
            if (t == null) return;
            if (!RealisticProgress || TutorialActive || ActiveModal != Modal.None || t.DirtyPlates > 0 || !t.stained) { WipeTable(t); return; }
            StartChore(ChoreKind.Table, () => WipeTable(t));
        }

        /// <summary>The player cooks rice: wash the bigas and measure the water first (realistic).</summary>
        public bool PlayerWashRice(System.Action thenCook)
        {
            if (!RealisticProgress || TutorialActive || ActiveModal != Modal.None) return false;
            StartChore(ChoreKind.Rice, thenCook);
            return true;
        }

        /// <summary>The player sweeps a mess: the walis mini-game (realistic), or straight away.</summary>
        public void PlayerSweep(GameObject item)
        {
            if (item == null) return;
            if (!RealisticProgress || TutorialActive || ActiveModal != Modal.None) { SweepLitter(item); return; }
            StartChore(ChoreKind.Sweep, () => SweepLitter(item));
        }

        void StartChore(ChoreKind kind, System.Action done)
        {
            choreKind = kind;
            choreDone = done;
            choreRinsing = false;
            choreRinse = 0f;
            choreSince = Time.unscaledTime;
            choreDragging = false;
            NewChoreSpots();
            ActiveModal = Modal.Wash;
        }

        /// <summary>Dirt for a fresh plate / table / floor: spots scattered over the middle of the stage.</summary>
        void NewChoreSpots()
        {
            choreSpots.Clear();
            int n = choreKind == ChoreKind.Plate || choreKind == ChoreKind.Rice ? 6 : choreKind == ChoreKind.Table ? 5 : 7;
            for (int i = 0; i < n; i++)
            {
                float a = i * 2.39996f + Random.value * 0.6f;   // golden-angle spread
                bool round = choreKind == ChoreKind.Plate || choreKind == ChoreKind.Rice;
                float d = round ? 30f + 55f * Mathf.Sqrt((i + 0.5f) / n) : 40f + 120f * Mathf.Sqrt((i + 0.5f) / n);
                choreSpots.Add(new Vector3(Mathf.Cos(a) * d * (round ? 1f : 1.6f), Mathf.Sin(a) * d * (choreKind == ChoreKind.Rice ? 0.4f : 0.7f), 1f));
            }
        }

        void CloseWashScreen()
        {
            bool plates = choreKind == ChoreKind.Plate;
            ActiveModal = Modal.None;
            if (Builder != null && Builder.Owner != null) Builder.Owner.Hide();
            if (plates && washDone > 0)
                Toast(Lang.T("Nahugasan ang " + washDone + " pinggan.", "Washed " + washDone + (washDone == 1 ? " plate." : " plates.")));
        }

        bool ChoreDirtGone { get { foreach (var s in choreSpots) if (s.z > 0.02f) return false; return true; } }

        /// <summary>For tests: finish the current plate (rub + rinse) at once.</summary>
        public void Scrub()
        {
            if (!Washing || sinkPlates <= 0 || washFinishedAt > 0f) return;
            for (int i = 0; i < choreSpots.Count; i++) choreSpots[i] = new Vector3(choreSpots[i].x, choreSpots[i].y, 0f);
            PlateDone();
        }

        /// <summary>For tests: finish whatever chore is open (table, sweep, rice: rub and pour done).</summary>
        public void Test_FinishChore()
        {
            if (ActiveModal != Modal.Wash) return;
            if (choreKind == ChoreKind.Plate) { Scrub(); return; }
            for (int i = 0; i < choreSpots.Count; i++) choreSpots[i] = new Vector3(choreSpots[i].x, choreSpots[i].y, 0f);
            FinishOtherChore();
        }

        public ChoreKind CurrentChore => choreKind;

        void PlateDone()
        {
            sinkPlates--;
            washDone++;
            plateDoneAt = Time.unscaledTime;
            Sfx.Play("clean");
            choreRinsing = false;
            choreRinse = 0f;
            if (sinkPlates <= 0) washFinishedAt = Time.unscaledTime;   // closes by itself in a moment
            else NewChoreSpots();
        }

        void FinishOtherChore()
        {
            var done = choreDone;
            choreDone = null;
            ActiveModal = Modal.None;
            done?.Invoke();
        }

        // ------------------------------------------------------------------ the screen
        void DrawWashScreen(float w)
        {
            if (washFinishedAt > 0f && Time.unscaledTime - washFinishedAt > 1.1f) { CloseWashScreen(); return; }
            bool plate = choreKind == ChoreKind.Plate;
            bool rice = choreKind == ChoreKind.Rice;
            bool twoStep = plate || rice;
            float pw = Mathf.Min(900f, w - 60f), ph = 600f;
            Rect r = new Rect(w / 2f - pw / 2f, VirtualHeight / 2f - ph / 2f + 20f, pw, ph);
            string title = plate ? Lang.T("Hugasan", "Wash the dishes") : rice ? Lang.T("Magsaing", "Cook rice") : choreKind == ChoreKind.Table ? Lang.T("Punasan ang mesa", "Wipe the table") : Lang.T("Walisin", "Sweep");
            string sub = plate ? Lang.T("Pinggan ", "Plate ") + Mathf.Min(washDone + 1, washTotal) + Lang.T(" ng ", " of ") + washTotal
                               : Lang.T("I-drag ang daliri sa dumi", "Drag your finger over the mess");
            if (UiKit.PanelWithHeader(r, title, sub, UiKit.Teal, "broom")) { if (plate) CloseWashScreen(); else { ActiveModal = Modal.None; choreDone = null; } return; }
            float pad = 30f, x = r.x + pad, lw = pw - 2f * pad, y = r.y + 100f;
            float t = Time.unscaledTime;

            var stage = new Rect(x, y, lw, 330f);
            GUI.Box(stage, GUIContent.none, UiKit.Slice(UiKit.Paper, 22f, 22, UiKit.CardEdge, 3f));
            Vector2 center = twoStep ? new Vector2(stage.x + 230f, stage.center.y + 6f) : stage.center;

            // ---- the thing being cleaned
            if (plate)
            {
                Tex(new Rect(stage.x + 20f, stage.y - 4f, 420f, 330f), WashPic("basin"));
                if (washFinishedAt < 0f) Tex(new Rect(center.x - 100f, center.y - 100f, 200f, 200f), WashPic("plate"));
            }
            else if (rice)
            {   // the kaldero with bigas; the water rises as you pour
                Tex(new Rect(center.x - 150f, center.y - 150f, 300f, 300f), WashPic("kaldero"));
                for (int i = 0; i < 28; i++)
                    Blob(new Vector2(center.x - 80f + Mathf.Repeat(i * 41.3f, 160f), center.y - 10f + Mathf.Repeat(i * 17.7f, 30f)), 9f, new Color(0.98f, 0.97f, 0.9f));
                if (choreRinsing)
                {
                    float k = Mathf.Clamp01(choreRinse / RinseSeconds);
                    GUI.color = new Color(0.6f, 0.82f, 1f, 0.55f);
                    GUI.DrawTexture(new Rect(center.x - 96f, center.y + 18f - k * 40f, 192f, 8f + k * 40f), Solid(Color.white));
                    GUI.color = Color.white;
                    GUI.DrawTexture(new Rect(center.x + 96f, center.y - 22f, 16f, 3f), Solid(UiKit.Red));   // the line to fill to
                }
            }
            else if (choreKind == ChoreKind.Table)
            {
                var top = new Rect(stage.x + 40f, stage.y + 30f, stage.width - 80f, stage.height - 60f);
                GUI.Box(top, GUIContent.none, UiKit.Slice(new Color(0.78f, 0.56f, 0.36f), 26f, 26, new Color(0.55f, 0.36f, 0.2f), 4f));
                for (int i = 1; i < 6; i++)   // wood grain
                    GUI.DrawTexture(new Rect(top.x + 20f, top.y + i * top.height / 6f, top.width - 40f, 2f), Solid(new Color(0.66f, 0.45f, 0.27f)));
            }
            else
            {
                var floor = new Rect(stage.x + 10f, stage.y + 10f, stage.width - 20f, stage.height - 20f);
                GUI.DrawTexture(floor, Solid(new Color(0.84f, 0.66f, 0.5f)));
                for (float tx = floor.x; tx < floor.xMax; tx += 80f)   // tiles
                    GUI.DrawTexture(new Rect(tx, floor.y, 2f, floor.height), Solid(new Color(0.7f, 0.52f, 0.38f)));
                for (float ty = floor.y; ty < floor.yMax; ty += 80f)
                    GUI.DrawTexture(new Rect(floor.x, ty, floor.width, 2f), Solid(new Color(0.7f, 0.52f, 0.38f)));
            }

            // ---- dirt: brown sauce on plates, stains on the table, crumbs and wrappers on the floor
            if (washFinishedAt < 0f && !choreRinsing)
                for (int i = 0; i < choreSpots.Count; i++)
                {
                    var s = choreSpots[i];
                    if (s.z <= 0.02f) continue;
                    var c = new Vector2(center.x + s.x, center.y + s.y);
                    if (choreKind == ChoreKind.Sweep && i % 3 == 0)
                    {   // a wrapper: a small tilted card
                        var m = GUI.matrix; var pv = new Vector3(c.x, c.y, 0f);
                        GUI.matrix = m * Matrix4x4.Translate(pv) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, i * 37f)) * Matrix4x4.Translate(-pv);
                        GUI.color = new Color(1f, 1f, 1f, s.z);
                        GUI.Box(new Rect(c.x - 22f, c.y - 14f, 44f, 28f), GUIContent.none, UiKit.Slice(i % 2 == 0 ? new Color(0.95f, 0.4f, 0.35f) : new Color(0.4f, 0.6f, 0.95f), 4f, 4));
                        GUI.color = Color.white;
                        GUI.matrix = m;
                    }
                    else
                    {
                        Color dc = rice ? new Color(0.85f, 0.85f, 0.82f) : choreKind == ChoreKind.Sweep ? new Color(0.55f, 0.4f, 0.25f) : choreKind == ChoreKind.Table ? new Color(0.42f, 0.25f, 0.12f) : new Color(0.55f, 0.36f, 0.2f);
                        float size = (twoStep ? 26f : 38f) + (i % 3) * 10f;
                        Blob(c, size, new Color(dc.r, dc.g, dc.b, 0.85f * s.z));
                        if (choreKind == ChoreKind.Sweep) Blob(c + new Vector2(14f, 8f), size * 0.5f, new Color(dc.r, dc.g, dc.b, 0.85f * s.z));
                    }
                }

            // ---- rubbing: drag over the dirt
            var e = Event.current;
            bool inStage = stage.Contains(e.mousePosition);
            if (washFinishedAt < 0f && !choreRinsing)
            {
                // Phones (browser): touch drags don't always arrive as GUI drag events, so the finger is also read
                // straight from the pointer every frame while it's held down.
                bool polled = false;
                Vector2 polledAt = default;
                if (e.type == EventType.Repaint && choreDragging && TapInput.Pointer(out Vector2 sp, out _, out bool held, out _) && held)
                {
                    polledAt = GUIUtility.ScreenToGUIPoint(new Vector2(sp.x, Screen.height - sp.y));
                    polled = (polledAt - chorePointer).sqrMagnitude > 4f;
                }
                if (e.type == EventType.Repaint && choreDragging && !(TapInput.Pointer(out _, out _, out bool still, out _) && still)) choreDragging = false;
                if ((e.type == EventType.MouseDown && inStage) || (e.type == EventType.MouseDrag && choreDragging) || polled)
                {
                    if (e.type == EventType.MouseDown) choreDragging = true;
                    Vector2 at = polled ? polledAt : e.mousePosition;
                    float moved = polled ? (at - chorePointer).magnitude : e.type == EventType.MouseDrag ? Mathf.Max(e.delta.magnitude, (at - chorePointer).magnitude) : 6f;
                    chorePointer = at;
                    bool hit = false;
                    for (int i = 0; i < choreSpots.Count; i++)
                    {
                        var s = choreSpots[i];
                        if (s.z <= 0f) continue;
                        var c = new Vector2(center.x + s.x, center.y + s.y);
                        if ((c - chorePointer).sqrMagnitude > 60f * 60f) continue;
                        s.z = Mathf.Max(0f, s.z - moved * 0.012f);
                        choreSpots[i] = s;
                        hit = true;
                    }
                    if (hit && t - choreLastRubSfx > 0.18f)
                    {
                        choreLastRubSfx = t;
                        Sfx.Play(choreKind == ChoreKind.Plate ? "clean" : "tap", 0.35f);
                    }
                    if (!polled) e.Use();   // never Use() a repaint
                    if (ChoreDirtGone)
                    {
                        choreDragging = false;
                        if (twoStep) { choreRinsing = true; choreRinse = 0f; Sfx.Play("serve", 0.5f); }
                        else { Sfx.Play("clean"); FinishOtherChore(); return; }
                    }
                }
                if (e.type == EventType.MouseUp) choreDragging = false;
            }

            // the tool under your finger: sponge, rag or broom
            bool showTool = choreDragging || (inStage && washFinishedAt < 0f && !choreRinsing);
            Vector2 tp = choreDragging ? chorePointer : (inStage ? e.mousePosition : center + new Vector2(Mathf.Cos(t * 2f) * 50f, Mathf.Sin(t * 2f) * 30f));
            if (washFinishedAt < 0f && !choreRinsing)
            {
                if (choreKind == ChoreKind.Plate) Tex(new Rect(tp.x - 48f, tp.y - 48f, 96f, 96f), WashPic("sponge"));
                else if (rice) Blob(tp, 70f, new Color(0.96f, 0.8f, 0.65f, 0.9f));   // your hand swishing the bigas
                else if (choreKind == ChoreKind.Table)
                {
                    GUI.Box(new Rect(tp.x - 44f, tp.y - 30f, 88f, 60f), GUIContent.none, UiKit.Slice(new Color(0.95f, 0.9f, 0.75f), 10f, 10, new Color(0.8f, 0.72f, 0.55f), 2f));
                    GUI.DrawTexture(new Rect(tp.x - 40f, tp.y - 6f, 80f, 3f), Solid(new Color(0.85f, 0.5f, 0.45f)));
                }
                else UiKit.DrawIcon(new Rect(tp.x - 46f, tp.y - 70f, 92f, 92f), "broom", new Color(0.55f, 0.38f, 0.2f));
                if (!showTool)   // a hint: a finger going round
                    GUI.Label(new Rect(stage.x, stage.yMax - 40f, stage.width, 34f), Lang.T("I-drag ang daliri sa dumi!", "Drag your finger over the dirt!"),
                              UiKit.Label(20, UiKit.Muted, TextAnchor.MiddleCenter, true));
            }
            // bubbles while rubbing a plate
            if (twoStep && choreDragging)
                for (int i = 0; i < 10; i++)
                {
                    float life = Mathf.Repeat(t * 1.6f + i / 10f, 1f);
                    Blob(new Vector2(tp.x - 60f + Mathf.Repeat(i * 37.7f, 120f), tp.y - life * 110f), 8f + life * 14f, new Color(1f, 1f, 1f, 0.75f * (1f - life)));
                }

            // ---- rinse (plates): hold under the faucet
            if (twoStep && choreRinsing && washFinishedAt < 0f)
            {
                var faucet = new Rect(center.x - 14f, stage.y + 6f, 28f, 46f);
                GUI.Box(faucet, GUIContent.none, UiKit.Slice(new Color(0.7f, 0.72f, 0.76f), 8f, 8));
                var btn = new Rect(stage.xMax - 330f, stage.y + 110f, 300f, 110f);
                bool holding = GUI.RepeatButton(btn, GUIContent.none, UiKit.Button(UiKit.Blue, 30));
                GUI.Label(btn, rice ? Lang.T("Hawakan: LAGYAN NG TUBIG", "Hold: ADD WATER") : Lang.T("Hawakan: BANLAWAN", "Hold: RINSE"),
                          UiKit.Label(rice ? 22 : 26, Color.white, TextAnchor.MiddleCenter, true));
                if (holding && e.type == EventType.Repaint) choreRinse += Time.unscaledDeltaTime;
                if (holding)
                    for (int i = 0; i < 8; i++)   // the water
                    {
                        float life = Mathf.Repeat(t * 3f + i / 8f, 1f);
                        Blob(new Vector2(center.x + Mathf.Sin(i * 1.7f) * 8f, faucet.yMax + life * (center.y - faucet.yMax)), 12f, new Color(0.6f, 0.82f, 1f, 0.8f));
                    }
                var bar = new Rect(btn.x, btn.yMax + 12f, btn.width, 18f);
                GUI.Box(bar, GUIContent.none, UiKit.Slice(UiKit.CardEdge, 9f, 9));
                GUI.Box(new Rect(bar.x, bar.y, Mathf.Max(18f, bar.width * Mathf.Clamp01(choreRinse / RinseSeconds)), bar.height), GUIContent.none, UiKit.Slice(UiKit.Blue, 9f, 9));
                if (choreRinse >= RinseSeconds) { if (plate) PlateDone(); else { Sfx.Play("pour"); FinishOtherChore(); return; } }
            }

            // ---- the rack: clean plates standing in a row
            if (plate)
            {
                var rack = new Rect(stage.xMax - 360f, stage.y + 60f, 330f, 220f);
                if (!choreRinsing) GUI.Box(new Rect(rack.x, rack.yMax - 26f, rack.width, 18f), GUIContent.none, UiKit.Slice(UiKit.CardEdge, 9f, 9));
                int shown = choreRinsing ? 0 : Mathf.Min(washDone, 10);
                float flyK = Mathf.Clamp01((t - plateDoneAt) / 0.45f);
                for (int i = 0; i < shown; i++)
                {
                    bool flying = i == shown - 1 && flyK < 1f;
                    Vector2 target = new Vector2(rack.x + 30f + i * 29f, rack.yMax - 110f);
                    Vector2 pos = flying ? Vector2.Lerp(center, target, flyK) - new Vector2(0f, Mathf.Sin(flyK * Mathf.PI) * 80f) : target;
                    var pr = new Rect(pos.x - 14f, pos.y - 60f, 28f, 120f);
                    if (flying) pr = new Rect(pos.x - Mathf.Lerp(95f, 14f, flyK), pos.y - Mathf.Lerp(95f, 60f, flyK), Mathf.Lerp(190f, 28f, flyK), Mathf.Lerp(190f, 120f, flyK));
                    var pt = WashPic("plate");
                    if (pt != null) GUI.DrawTexture(pr, pt, ScaleMode.StretchToFill);
                }
            }
            y += 346f;

            // ---- progress line and steps
            float left = 0f; foreach (var s in choreSpots) left += s.z;
            float pct = choreSpots.Count > 0 ? 1f - left / choreSpots.Count : 1f;
            var pb = new Rect(x, y, lw, 30f);
            GUI.Box(pb, GUIContent.none, UiKit.Slice(UiKit.CardEdge, 15f, 15));
            float fill = twoStep && choreRinsing ? 1f : pct;
            GUI.Box(new Rect(pb.x, pb.y, Mathf.Max(30f, pb.width * fill), pb.height), GUIContent.none, UiKit.Slice(UiKit.Teal, 15f, 15));
            string step = washFinishedAt > 0f ? Lang.T("Malinis lahat!", "All clean!")
                        : plate ? (choreRinsing ? Lang.T("2. Banlawan sa gripo", "2. Rinse under the faucet") : Lang.T("1. Kuskusin ang dumi gamit ang espongha", "1. Scrub the dirt off with the sponge"))
                        : rice ? (choreRinsing ? Lang.T("2. Lagyan ng tubig hanggang sa guhit", "2. Add water up to the line") : Lang.T("1. Hugasan ang bigas (kuskusin ang malabong tubig)", "1. Wash the rice (swish the cloudy water)"))
                        : choreKind == ChoreKind.Table ? Lang.T("Punasan ang mantsa gamit ang basahan", "Wipe the stains off with the rag")
                        : Lang.T("Walisin ang kalat", "Sweep up the mess");
            GUI.Label(pb, step, UiKit.Label(19, Color.white, TextAnchor.MiddleCenter, true));
            if (plate)
                GUI.Label(new Rect(x, y + 40f, lw, 30f), Lang.T("Malinis: ", "Clean: ") + washDone + " / " + washTotal + Lang.T("   ·   Tip: ang tagalinis ang maghuhugas", "   ·   Tip: a cleaner washes for you"),
                          UiKit.Label(17, UiKit.Muted, TextAnchor.MiddleCenter));
        }

        static void Tex(Rect r, Texture2D tex) { if (tex != null) GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit); }

        static void Blob(Vector2 c, float size, Color col)
        {
            var old = GUI.color;
            GUI.color = col;
            GUI.Box(new Rect(c.x - size / 2f, c.y - size / 2f, size, size), GUIContent.none, UiKit.Slice(Color.white, 8f, 8));
            GUI.color = old;
        }
    }
}
