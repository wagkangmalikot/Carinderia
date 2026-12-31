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
        // the rag leaves a wet streak where it went; the broom pushes the dirt along
        readonly List<Vector3> wipeTrail = new List<Vector3>();   // x, y, time
        Rect choreDustpan;
        const float RinseSeconds = 0.9f;
        // bigas is washed three times: swish, pour off the cloudy water, again
        public const int RiceWashes = 3;
        int riceWash;
        public int RiceWash => riceWash;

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
            washFinishedAt = -1f;   // left over from the last dish wash it shut every later chore (wipe, sweep, rice) at once
            choreRinsing = false;
            choreRinse = 0f;
            riceWash = 0;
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
            if (TaskDocked && IsChoreTask(openTaskDoing))
            {   // a morning sweep / wipe: dock right, the camera shows the real spot on the left
                r = TaskDockRect(w, ph); r.height = ph; pw = r.width;
            }
            string title = plate ? Lang.T("Hugasan", "Wash the dishes") : rice ? Lang.T("Magsaing", "Cook rice") : choreKind == ChoreKind.Table ? Lang.T("Punasan ang mesa", "Wipe the table") : Lang.T("Walisin", "Sweep");
            string sub = plate ? Lang.T("Pinggan ", "Plate ") + Mathf.Min(washDone + 1, washTotal) + Lang.T(" ng ", " of ") + washTotal
                               : Lang.T("I-drag ang daliri sa dumi", "Drag your finger over the mess");
            if (UiKit.PanelWithHeader(r, title, sub, UiKit.Teal, "broom")) { if (plate) CloseWashScreen(); else { ActiveModal = Modal.None; choreDone = null; } return; }
            float pad = 30f, x = r.x + pad, lw = pw - 2f * pad, y = r.y + 100f;
            float t = Time.unscaledTime;

            var stage = new Rect(x, y, lw, 330f);
            GUI.Box(stage, GUIContent.none, UiKit.Slice(UiKit.Paper, 22f, 22, UiKit.CardEdge, 3f));
            float sx = stage.width / 840f;   // the sink picture is laid out on an 840 x 330 stage
            Vector2 center = plate ? new Vector2(stage.x + 230f * sx, stage.y + 178f)
                           : rice ? new Vector2(stage.x + 230f, stage.center.y + 6f) : stage.center;

            // ---- the thing being cleaned
            if (plate)
            {   // the lababo: tiles, the steel sink and its faucet, the wooden board with the dish rack
                var sink = WashPic("wash_sink");
                var inner = new Rect(stage.x + 4f, stage.y + 4f, stage.width - 8f, stage.height - 8f);
                if (sink != null) GUI.DrawTexture(inner, sink, ScaleMode.StretchToFill, true, 0f, Color.white, 0f, 19f);
                if (washFinishedAt < 0f) Tex(new Rect(center.x - 125f, center.y - 125f, 250f, 250f), WashPic("wash_plate"));
            }
            else if (rice)
            {   // the rice cooker's inner pot: cloudy until you've washed it, then clear water up to the line
                var pot = new Rect(center.x - 170f, center.y - 160f, 340f, 340f);
                Tex(pot, WashPic("rice_pot"));
                float cloudy = 0f;
                if (!choreRinsing && choreSpots.Count > 0)
                {
                    foreach (var spot in choreSpots) cloudy += spot.z;
                    cloudy /= choreSpots.Count;
                }
                Layer(pot, WashPic("rice_cloudy"), cloudy * (1f - 0.22f * riceWash));   // each water is a little clearer
                if (choreRinsing) Layer(pot, WashPic("rice_water"), Mathf.Clamp01(choreRinse / RinseSeconds));
            }
            else if (choreKind == ChoreKind.Table)
            {   // the carinderia table: red-and-white checkered vinyl over the wood, like the 3D ones
                var top = new Rect(stage.x + 30f, stage.y + 22f, stage.width - 60f, stage.height - 44f);
                GUI.Box(new Rect(top.x + 6f, top.y + 10f, top.width, top.height), GUIContent.none, UiKit.Slice(new Color(0f, 0f, 0f, 0.18f), 18f, 18));
                GUI.Box(top, GUIContent.none, UiKit.Slice(new Color(0.98f, 0.95f, 0.92f), 14f, 14));
                float sq = 34f;
                GUI.BeginGroup(top);
                for (float gx = 0; gx < top.width; gx += sq)
                    for (float gy = 0; gy < top.height; gy += sq)
                    {
                        int k = ((int)(gx / sq) + (int)(gy / sq)) % 2;
                        if (k == 0) GUI.DrawTexture(new Rect(gx, gy, sq, sq), Solid(new Color(0.86f, 0.25f, 0.24f, 0.9f)));
                        else if (((int)(gx / sq)) % 2 == 0 || ((int)(gy / sq)) % 2 == 0) GUI.DrawTexture(new Rect(gx, gy, sq, sq), Solid(new Color(0.93f, 0.6f, 0.58f, 0.6f)));
                    }
                GUI.EndGroup();
                GUI.Box(new Rect(top.x, top.yMax - 8f, top.width, 8f), GUIContent.none, UiKit.Slice(new Color(0.7f, 0.18f, 0.17f), 4f, 4));   // the cloth's edge
                // the wet streaks the rag leaves behind (dry up after a moment)
                for (int i = wipeTrail.Count - 1; i >= 0; i--)
                {
                    float age = t - wipeTrail[i].z;
                    if (age > 0.9f) { wipeTrail.RemoveAt(i); continue; }
                    Blob(new Vector2(wipeTrail[i].x, wipeTrail[i].y), 70f, new Color(1f, 1f, 1f, 0.22f * (1f - age / 0.9f)));
                }
            }
            else
            {   // the sidewalk tiles out front, and the pandakot (dustpan) the dirt goes into
                var floor = new Rect(stage.x + 10f, stage.y + 10f, stage.width - 20f, stage.height - 20f);
                float tsz = 66f;
                GUI.BeginGroup(floor);
                for (float tx = 0; tx < floor.width; tx += tsz)
                    for (float ty = 0; ty < floor.height; ty += tsz)
                    {
                        int k = ((int)(tx / tsz) + (int)(ty / tsz)) % 2;
                        GUI.DrawTexture(new Rect(tx, ty, tsz, tsz), Solid(k == 0 ? new Color(0.86f, 0.62f, 0.48f) : new Color(0.93f, 0.8f, 0.66f)));
                        GUI.DrawTexture(new Rect(tx, ty, tsz, 2f), Solid(new Color(0.72f, 0.55f, 0.42f)));
                        GUI.DrawTexture(new Rect(tx, ty, 2f, tsz), Solid(new Color(0.72f, 0.55f, 0.42f)));
                    }
                GUI.EndGroup();
                choreDustpan = new Rect(floor.xMax - 150f, floor.yMax - 100f, 130f, 86f);
                var dp = choreDustpan;
                GUI.Box(new Rect(dp.x + 4f, dp.y + 8f, dp.width, dp.height), GUIContent.none, UiKit.Slice(new Color(0f, 0f, 0f, 0.2f), 14f, 14));
                GUI.Box(dp, GUIContent.none, UiKit.Slice(new Color(0.25f, 0.55f, 0.85f), 14f, 14, new Color(0.15f, 0.38f, 0.65f), 3f));
                GUI.Box(new Rect(dp.x + 10f, dp.y + 14f, dp.width - 30f, dp.height - 28f), GUIContent.none, UiKit.Slice(new Color(0.18f, 0.42f, 0.7f), 10f, 10));   // the scoop
                GUI.Box(new Rect(dp.xMax - 16f, dp.y - 50f, 14f, 70f), GUIContent.none, UiKit.Slice(new Color(0.2f, 0.48f, 0.78f), 7f, 7));        // the handle
                GUI.Label(new Rect(dp.x - 20f, dp.y - 26f, dp.width, 24f), Lang.T("Pandakot", "Dustpan"), UiKit.Label(15, UiKit.Brown, TextAnchor.MiddleCenter, true));
            }

            // ---- dirt: brown sauce on plates, stains on the table, crumbs and wrappers on the floor
            if (washFinishedAt < 0f && !choreRinsing)
                for (int i = 0; i < choreSpots.Count; i++)
                {
                    var s = choreSpots[i];
                    if (s.z <= 0.02f) continue;
                    var c = new Vector2(center.x + s.x, center.y + s.y);
                    if (choreKind == ChoreKind.Sweep) { DrawLitter(c, i, s.z); continue; }
                    if (choreKind == ChoreKind.Table) { DrawStain(c, i, s.z); continue; }
                    if (rice) { Puff(c, 62f + (i % 3) * 12f, new Color(1f, 0.99f, 0.93f, 0.9f * s.z)); continue; }   // still cloudy here
                    // what was left on the plate: sauce, rice, vegetables
                    float size = 76f + (i % 3) * 14f;
                    var m = GUI.matrix; Turn(c, i * 67f);
                    Layer(new Rect(c.x - size / 2f, c.y - size / 2f, size, size), WashPic("wash_dirt" + (i + washDone) % 4), s.z);
                    GUI.matrix = m;
                }

            // soap suds left wherever the sponge has been
            if (plate && washFinishedAt < 0f && !choreRinsing)
                for (int i = 0; i < choreSpots.Count; i++)
                {
                    var s = choreSpots[i];
                    float foam = Mathf.Clamp01((1f - s.z) * 1.6f);
                    for (int k = 0; k < 4; k++)
                    {
                        var at = new Vector2(center.x + s.x + Mathf.Cos(k * 2.4f + i) * (6f + k * 7f), center.y + s.y + Mathf.Sin(k * 2.4f + i) * (5f + k * 5f));
                        float size = 34f - k * 5f;
                        Layer(new Rect(at.x - size / 2f, at.y - size / 2f, size, size), WashPic("wash_bubble"), foam);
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
                if (e.type == EventType.Repaint && choreDragging && !quitPrompt && TapInput.Pointer(out Vector2 sp, out _, out bool held, out _) && held)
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
                    Vector2 push = chorePointer.x > -900f && e.type != EventType.MouseDown ? at - chorePointer : Vector2.zero;
                    chorePointer = at;
                    bool hit = false;
                    if (choreKind == ChoreKind.Table) { wipeTrail.Add(new Vector3(at.x, at.y, t)); if (wipeTrail.Count > 40) wipeTrail.RemoveAt(0); }
                    for (int i = 0; i < choreSpots.Count; i++)
                    {
                        var s = choreSpots[i];
                        if (s.z <= 0f) continue;
                        var c = new Vector2(center.x + s.x, center.y + s.y);
                        if (choreKind == ChoreKind.Sweep)
                        {   // the walis pushes the dirt the way you sweep; it's gone once it's in the pandakot
                            if ((c - chorePointer).sqrMagnitude > 70f * 70f || push.sqrMagnitude < 1f) continue;
                            var floorR = new Rect(stage.x + 24f, stage.y + 24f, stage.width - 48f, stage.height - 48f);
                            c += push * 0.9f;
                            c.x = Mathf.Clamp(c.x, floorR.x, floorR.xMax); c.y = Mathf.Clamp(c.y, floorR.y, floorR.yMax);
                            s.x = c.x - center.x; s.y = c.y - center.y;
                            if (choreDustpan.Contains(c)) { s.z = 0f; Sfx.Play("serve", 0.35f); }
                            choreSpots[i] = s;
                            hit = true;
                            continue;
                        }
                        if ((c - chorePointer).sqrMagnitude > 60f * 60f) continue;
                        s.z = Mathf.Max(0f, s.z - moved * (choreKind == ChoreKind.Table ? 0.006f : 0.012f));   // a stain needs a few passes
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
                        if (rice && ++riceWash < RiceWashes) { NewChoreSpots(); Sfx.Play("pour"); }   // fresh water, wash again
                        else if (twoStep) { choreRinsing = true; choreRinse = 0f; Sfx.Play("serve", 0.5f); }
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
                if (choreKind == ChoreKind.Plate) Tex(new Rect(tp.x - 65f, tp.y - 65f, 130f, 130f), WashPic("wash_sponge"));
                else if (rice) Tex(new Rect(tp.x - 56f, tp.y - 100f, 208f, 208f), WashPic("rice_hand"));   // your hand swishing the bigas
                else if (choreKind == ChoreKind.Table) DrawRag(tp, t);
                else DrawWalis(tp, t);
                if (!showTool)   // a hint: a finger going round
                {
                    var hint = new Rect(stage.x, stage.yMax - 40f, stage.width, 34f);
                    if (plate)
                    {   // on the tiles under the rack, on a pill so it can be read
                        hint = new Rect(stage.x + 645f * sx - 170f, stage.yMax - 46f, 340f, 38f);
                        GUI.Box(hint, GUIContent.none, UiKit.Slice(UiKit.Paper, 19f, 19, UiKit.CardEdge, 2f));
                    }
                    GUI.Label(hint, Lang.T("I-drag ang daliri sa dumi!", "Drag your finger over the dirt!"),
                              UiKit.Label(plate ? 18 : 20, plate ? UiKit.Brown : UiKit.Muted, TextAnchor.MiddleCenter, true));
                }
            }
            // rings in the water round your fingers
            if (rice && choreDragging && !choreRinsing)
                for (int i = 0; i < 6; i++)
                {
                    float a = t * 5f - i * 0.55f;
                    Puff(tp + new Vector2(Mathf.Cos(a) * 46f, Mathf.Sin(a) * 22f), 26f - i * 3f, new Color(1f, 1f, 1f, 0.7f - i * 0.1f));
                }
            // bubbles while rubbing a plate
            if (plate && choreDragging)
                for (int i = 0; i < 10; i++)
                {
                    float life = Mathf.Repeat(t * 1.6f + i / 10f, 1f);
                    float size = 12f + life * 20f;
                    var at = new Vector2(tp.x - 60f + Mathf.Repeat(i * 37.7f, 120f), tp.y - life * 110f);
                    Layer(new Rect(at.x - size / 2f, at.y - size / 2f, size, size), WashPic("wash_bubble"), 1f - life);
                }

            // ---- rinse (plates): hold under the faucet
            if (twoStep && choreRinsing && washFinishedAt < 0f)
            {
                var btn = new Rect(stage.xMax - 330f, stage.y + 110f, 300f, 110f);
                bool holding = GUI.RepeatButton(btn, GUIContent.none, UiKit.Button(UiKit.Blue, 30));
                GUI.Label(btn, rice ? Lang.T("Hawakan: LAGYAN NG TUBIG", "Hold: ADD WATER") : Lang.T("Hawakan: BANLAWAN", "Hold: RINSE"),
                          UiKit.Label(rice ? 22 : 26, Color.white, TextAnchor.MiddleCenter, true));
                if (holding && e.type == EventType.Repaint) choreRinse += Time.unscaledDeltaTime;
                if (rice)
                {   // the tabo, pouring into the pot while you hold the button
                    var lip = new Vector2(center.x + 36f, stage.y + 96f);
                    if (holding)
                        for (int i = 0; i < 14; i++)
                        {
                            float life = Mathf.Repeat(t * 2.5f + i / 14f, 1f);
                            Puff(new Vector2(lip.x - 34f * life, Mathf.Lerp(lip.y, center.y - 4f, life * life)), 20f - life * 5f, new Color(0.55f, 0.8f, 1f, 0.95f));
                        }
                    Tex(new Rect(lip.x - 14f, lip.y - 99f, 150f, 150f), WashPic("rice_tabo"));
                }
                else if (holding)
                {   // water running from the faucet onto the plate, and splashing off it
                    float top = stage.y + 78f, wobble = Mathf.Sin(t * 37f) * 1.5f;
                    Tex2(new Rect(center.x - 100f + wobble, top, 200f, center.y - top + 8f), WashPic("wash_stream"));
                    for (int i = 0; i < 12; i++)
                    {
                        float life = Mathf.Repeat(t * 2.6f + i / 12f, 1f);
                        float side = i % 2 == 0 ? 1f : -1f, far = 20f + (i * 13 % 46);
                        var at = new Vector2(center.x + side * far * life, center.y - Mathf.Sin(life * Mathf.PI) * 24f + life * 10f);
                        Puff(at, 16f - life * 8f, new Color(0.75f, 0.9f, 1f, 0.95f * (1f - life)));
                    }
                }
                var bar = new Rect(btn.x, btn.yMax + 12f, btn.width, 18f);
                GUI.Box(bar, GUIContent.none, UiKit.Slice(UiKit.CardEdge, 9f, 9));
                GUI.Box(new Rect(bar.x, bar.y, Mathf.Max(18f, bar.width * Mathf.Clamp01(choreRinse / RinseSeconds)), bar.height), GUIContent.none, UiKit.Slice(UiKit.Blue, 9f, 9));
                if (choreRinse >= RinseSeconds) { if (plate) PlateDone(); else { Sfx.Play("pour"); FinishOtherChore(); return; } }
            }

            // ---- the rack: clean plates standing in a row
            if (plate)
            {
                int shown = choreRinsing ? 0 : Mathf.Min(washDone, 10);
                float flyK = Mathf.Clamp01((t - plateDoneAt) / 0.45f);
                for (int i = 0; i < shown; i++)
                {
                    bool flying = i == shown - 1 && flyK < 1f;
                    Vector2 target = new Vector2(stage.x + (510f + i * 29f) * sx, stage.y + 156f);   // between the rack's wires
                    Vector2 pos = flying ? Vector2.Lerp(center, target, flyK) - new Vector2(0f, Mathf.Sin(flyK * Mathf.PI) * 80f) : target;
                    float size = flying ? Mathf.Lerp(250f, 128f, flyK) : 128f;
                    Tex(new Rect(pos.x - size / 2f, pos.y - size / 2f, size, size), WashPic(flying ? "wash_plate" : "wash_stand"));
                }
            }
            y += 346f;

            // ---- progress line and steps
            float left = 0f; foreach (var s in choreSpots) left += s.z;
            float pct = choreSpots.Count > 0 ? 1f - left / choreSpots.Count : 1f;
            var pb = new Rect(x, y, lw, 30f);
            GUI.Box(pb, GUIContent.none, UiKit.Slice(UiKit.CardEdge, 15f, 15));
            float fill = twoStep && choreRinsing ? 1f : rice ? (riceWash + pct) / RiceWashes : pct;
            GUI.Box(new Rect(pb.x, pb.y, Mathf.Max(30f, pb.width * fill), pb.height), GUIContent.none, UiKit.Slice(UiKit.Teal, 15f, 15));
            string step = washFinishedAt > 0f ? Lang.T("Malinis lahat!", "All clean!")
                        : plate ? (choreRinsing ? Lang.T("2. Banlawan sa gripo", "2. Rinse under the faucet") : Lang.T("1. Kuskusin ang dumi gamit ang espongha", "1. Scrub the dirt off with the sponge"))
                        : rice ? (choreRinsing ? Lang.T("2. Lagyan ng tubig hanggang sa guhit", "2. Add water up to the line") : Lang.T("1. Hugasan ang bigas, hugas ", "1. Wash the rice, wash ") + Mathf.Min(riceWash + 1, RiceWashes) + Lang.T(" ng ", " of ") + RiceWashes)
                        : choreKind == ChoreKind.Table ? Lang.T("Punasan ang mantsa at kanin gamit ang basahan", "Wipe the stains and rice off with the rag")
                        : Lang.T("Walisin ang kalat papunta sa pandakot", "Sweep the mess into the dustpan");
            GUI.Label(pb, step, UiKit.Label(19, Color.white, TextAnchor.MiddleCenter, true));
            if (plate)
                GUI.Label(new Rect(x, y + 40f, lw, 30f), Lang.T("Malinis: ", "Clean: ") + washDone + " / " + washTotal + Lang.T("   ·   Tip: ang tagalinis ang maghuhugas", "   ·   Tip: a cleaner washes for you"),
                          UiKit.Label(17, UiKit.Muted, TextAnchor.MiddleCenter));
        }

        static void Tex(Rect r, Texture2D tex) { if (tex != null) GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit); }
        static void Tex2(Rect r, Texture2D tex) { if (tex != null) GUI.DrawTexture(r, tex, ScaleMode.StretchToFill); }

        static void Layer(Rect r, Texture2D tex, float alpha)
        {
            if (tex == null || alpha <= 0.01f) return;
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            Tex(r, tex);
            GUI.color = old;
        }

        static Texture2D softDot;

        /// <summary>A round blot with soft edges (milky water, ripples, drops).</summary>
        static void Puff(Vector2 c, float size, Color col)
        {
            if (softDot == null)
            {
                const int n = 64;
                softDot = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = new Vector2(x + 0.5f - n / 2f, y + 0.5f - n / 2f).magnitude / (n / 2f);
                        softDot.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * 2f)));
                    }
                softDot.Apply();
            }
            var old = GUI.color;
            GUI.color = col;
            GUI.DrawTexture(new Rect(c.x - size / 2f, c.y - size / 2f, size, size), softDot);
            GUI.color = old;
        }

        static void Turn(Vector2 at, float deg) => GUI.matrix = GUI.matrix * Matrix4x4.Translate(at) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, deg)) * Matrix4x4.Translate(-(Vector3)at);

        /// <summary>Table mess: a splotch of adobo sauce, spilled rice, a softdrink ring, a fish bone.</summary>
        void DrawStain(Vector2 c, int i, float a)
        {
            switch (i % 4)
            {
                case 0:   // sauce: an uneven splotch with drips
                    for (int k = 0; k < 6; k++)
                        Blob(c + new Vector2(Mathf.Cos(k * 1.9f + i) * 14f, Mathf.Sin(k * 2.3f + i) * 10f), 26f + (k % 3) * 8f, new Color(0.38f, 0.22f, 0.1f, 0.8f * a));
                    Blob(c + new Vector2(26f, 14f), 10f, new Color(0.38f, 0.22f, 0.1f, 0.8f * a));
                    break;
                case 1:   // spilled rice grains
                    for (int k = 0; k < 9; k++)
                    {
                        var g = c + new Vector2(Mathf.Cos(k * 2.4f + i) * (8f + k * 3f), Mathf.Sin(k * 2.4f + i) * (6f + k * 2f));
                        var m = GUI.matrix; Turn(g, k * 40f);
                        GUI.Box(new Rect(g.x - 6f, g.y - 3f, 12f, 6f), GUIContent.none, UiKit.Slice(new Color(1f, 1f, 0.96f, a), 3f, 3, new Color(0.85f, 0.83f, 0.75f, a), 1f));
                        GUI.matrix = m;
                    }
                    break;
                case 2:   // a sticky softdrink ring
                    GUI.Box(new Rect(c.x - 30f, c.y - 22f, 60f, 44f), GUIContent.none, UiKit.Slice(new Color(0f, 0f, 0f, 0f), 22f, 20, new Color(0.45f, 0.25f, 0.12f, 0.6f * a), 5f));
                    Blob(c + new Vector2(20f, 18f), 12f, new Color(0.45f, 0.25f, 0.12f, 0.5f * a));
                    break;
                default:  // a fish bone and crumbs
                {
                    var m = GUI.matrix; Turn(c, 20f + i * 30f);
                    GUI.Box(new Rect(c.x - 26f, c.y - 2f, 52f, 4f), GUIContent.none, UiKit.Slice(new Color(0.95f, 0.93f, 0.85f, a), 2f, 2));
                    for (int k = -2; k <= 2; k++)
                        GUI.Box(new Rect(c.x + k * 9f - 1f, c.y - 9f, 2f, 18f), GUIContent.none, UiKit.Slice(new Color(0.95f, 0.93f, 0.85f, a), 1f, 1));
                    GUI.matrix = m;
                    Blob(c + new Vector2(-24f, 16f), 7f, new Color(0.6f, 0.4f, 0.2f, a));
                    Blob(c + new Vector2(18f, -14f), 6f, new Color(0.6f, 0.4f, 0.2f, a));
                    break;
                }
            }
        }

        /// <summary>Sidewalk mess: dust, a dry leaf, a candy wrapper, a bottle cap.</summary>
        void DrawLitter(Vector2 c, int i, float a)
        {
            if (a <= 0f) return;
            switch (i % 4)
            {
                case 0:   // a little pile of dust and sand
                    for (int k = 0; k < 10; k++)
                        Blob(c + new Vector2(Mathf.Cos(k * 2.1f + i) * (4f + k * 2.2f), Mathf.Sin(k * 2.1f + i) * (3f + k * 1.4f)), 6f + (k % 3) * 3f, new Color(0.5f, 0.4f, 0.3f, 0.85f));
                    break;
                case 1:   // a dry leaf with its vein
                {
                    var m = GUI.matrix; Turn(c, i * 47f);
                    GUI.Box(new Rect(c.x - 22f, c.y - 10f, 44f, 20f), GUIContent.none, UiKit.Slice(i % 2 == 0 ? new Color(0.62f, 0.5f, 0.2f) : new Color(0.45f, 0.55f, 0.22f), 10f, 10, new Color(0.35f, 0.28f, 0.12f), 1f));
                    GUI.Box(new Rect(c.x - 20f, c.y - 1f, 40f, 2f), GUIContent.none, UiKit.Slice(new Color(0.35f, 0.28f, 0.12f), 1f, 1));
                    GUI.matrix = m;
                    break;
                }
                case 2:   // a twisted candy wrapper
                {
                    var m = GUI.matrix; Turn(c, i * 31f);
                    var col = i % 2 == 0 ? new Color(0.95f, 0.4f, 0.35f) : new Color(0.98f, 0.8f, 0.25f);
                    GUI.Box(new Rect(c.x - 12f, c.y - 9f, 24f, 18f), GUIContent.none, UiKit.Slice(col, 5f, 5, Color.white, 1f));
                    GUI.Box(new Rect(c.x - 22f, c.y - 6f, 10f, 12f), GUIContent.none, UiKit.Slice(col * 0.9f, 3f, 3));
                    GUI.Box(new Rect(c.x + 12f, c.y - 6f, 10f, 12f), GUIContent.none, UiKit.Slice(col * 0.9f, 3f, 3));
                    GUI.matrix = m;
                    break;
                }
                default:  // a bottle cap
                    GUI.Box(new Rect(c.x - 11f, c.y - 11f, 22f, 22f), GUIContent.none, UiKit.Slice(new Color(0.85f, 0.15f, 0.15f), 11f, 11, new Color(0.95f, 0.9f, 0.85f), 3f));
                    break;
            }
        }

        /// <summary>The basahan: a folded striped cloth that tilts as you wipe.</summary>
        void DrawRag(Vector2 p, float t)
        {
            var m = GUI.matrix;
            Turn(p, -12f + Mathf.Sin(t * 9f) * (choreDragging ? 8f : 2f));
            var r = new Rect(p.x - 46f, p.y - 30f, 92f, 60f);
            GUI.Box(new Rect(r.x + 4f, r.y + 6f, r.width, r.height), GUIContent.none, UiKit.Slice(new Color(0f, 0f, 0f, 0.2f), 10f, 10));
            GUI.Box(r, GUIContent.none, UiKit.Slice(new Color(0.78f, 0.85f, 0.9f), 10f, 10, new Color(0.55f, 0.65f, 0.72f), 2f));
            for (int k = 0; k < 3; k++)
                GUI.Box(new Rect(r.x + 6f, r.y + 12f + k * 16f, r.width - 12f, 4f), GUIContent.none, UiKit.Slice(new Color(0.45f, 0.58f, 0.75f), 2f, 2));
            GUI.Box(new Rect(r.x, r.y + r.height * 0.5f - 1f, r.width, 2f), GUIContent.none, UiKit.Slice(new Color(0.55f, 0.65f, 0.72f), 1f, 1));   // the fold
            GUI.matrix = m;
        }

        /// <summary>The walis tingting: a fan of thin sticks tied to a handle; the tips are where your finger is.</summary>
        void DrawWalis(Vector2 p, float t)
        {
            var m = GUI.matrix;
            float sway = choreDragging ? Mathf.Sin(t * 14f) * 10f : 0f;
            Turn(p, 25f + sway);
            var tie = new Vector2(p.x, p.y - 95f);
            for (int k = -9; k <= 9; k++)   // the sticks
            {
                var m2 = GUI.matrix; Turn(tie, k * 2.6f);
                GUI.Box(new Rect(tie.x - 1.5f, tie.y, 3f, 95f), GUIContent.none, UiKit.Slice(k % 2 == 0 ? new Color(0.62f, 0.5f, 0.3f) : new Color(0.7f, 0.58f, 0.36f), 1f, 1));
                GUI.matrix = m2;
            }
            GUI.Box(new Rect(tie.x - 14f, tie.y - 6f, 28f, 14f), GUIContent.none, UiKit.Slice(new Color(0.85f, 0.2f, 0.2f), 5f, 5));   // the plastic tie
            GUI.Box(new Rect(tie.x - 7f, tie.y - 90f, 14f, 88f), GUIContent.none, UiKit.Slice(new Color(0.55f, 0.4f, 0.22f), 6f, 6));   // the handle
            GUI.matrix = m;
            if (choreDragging)   // dust kicked up
                for (int k = 0; k < 5; k++)
                {
                    float life = Mathf.Repeat(t * 2.5f + k / 5f, 1f);
                    Blob(p + new Vector2(-20f + k * 10f, -life * 30f), 6f + life * 8f, new Color(0.6f, 0.5f, 0.4f, 0.5f * (1f - life)));
                }
        }

        static void Blob(Vector2 c, float size, Color col)
        {
            var old = GUI.color;
            GUI.color = col;
            GUI.Box(new Rect(c.x - size / 2f, c.y - size / 2f, size, size), GUIContent.none, UiKit.Slice(Color.white, 8f, 8));
            GUI.color = old;
        }
    }
}
