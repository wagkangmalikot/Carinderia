using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Cooking by hand: one step per recipe step, and each step is done with your finger, the way it's really done.
    ///   chop      swipe DOWN across the board again and again (each swipe is a knife stroke)
    ///   gisa/fry  drag LEFT-RIGHT to toss the kawali
    ///   halo      drag in CIRCLES inside the kaldero
    ///   pakulo    keep the flame in the green zone (drag the knob) until it's simmered
    ///   ilagay    drag the ingredient INTO the pot
    ///   budbod    shake UP-DOWN over the pot
    /// Finish a step before its timer runs out = "Sakto!"; too slow = "Sablay!" (the step still gets done).
    /// Stars as before: no misses = 3, one = 2, more = 1. Mastery gives more time per step.
    /// The pictures (CookingMiniGame.Stage.cs) follow your hand: the knife only chops when you swipe.
    /// With realistic prep, the first step is washing and chopping the ingredients.
    /// </summary>
    public partial class CookingMiniGame : MonoBehaviour
    {
        RecipeDef recipe;
        Burner burner;
        int step, hits;
        float stepStart, masteryBonus;
        string lastResult = "";
        // After the last step the panel stays up to show the result, then closes by itself (or on a tap)
        float doneAt = -1f;
        const float ResultHold = 1.8f, ResultMinShow = 0.45f;
        public bool ShowingResult => doneAt >= 0f;
        public int Hits => hits;

        string[] steps = new string[0];
        public int StepCount => steps.Length;
        public string CurrentStep => step < steps.Length ? steps[step] : "";

        // ---- the hand
        float progress;          // 0..1 for the current step
        float manualT;           // drives the stage animation (knife, kawali, sandok)
        bool dragging;
        Vector2 lastPos, dragFrom;
        int lastDir;             // for shakes/tosses: the last direction (-1 / +1)
        float lastAngle;         // for stirring
        float heat = 0.3f, heatDrift;   // for simmering: where the flame is, and where it wants to drift
        Vector2 addPos;          // for adding: where the dragged ingredient is
        bool addHeld;

        float StepTime(Action a) => (a == Action.Boil ? 9f : a == Action.Add ? 6f : 7f) + masteryBonus * 25f;

        public void Begin(RecipeDef r, Burner b, int masteryCount, bool withPrep = false)
        {
            recipe = r;
            var list = new System.Collections.Generic.List<string>();
            if (withPrep) list.Add(Lang.T("Hugasan at hiwain ang mga sangkap", "Wash and chop the ingredients"));
            list.AddRange(r.Steps);
            steps = list.ToArray();
            burner = b;
            step = 0;
            hits = 0;
            lastResult = "";
            doneAt = -1f;
            masteryBonus = Mathf.Min(0.12f, (masteryCount / 5) * 0.03f);
            NextStep();
            GameManager.Instance.ActiveModal = Modal.MiniGame;
        }

        void NextStep()
        {
            stepStart = Time.unscaledTime;
            progress = 0f;
            dragging = addHeld = false;
            lastDir = 0;
            heat = 0.3f;
            heatDrift = 0f;
        }

        Action CurrentAction => ActionFor(CurrentStep);
        float TimeLeft => Mathf.Max(0f, StepTime(CurrentAction) - (Time.unscaledTime - stepStart));

        void Update()
        {
            if (recipe == null) return;
            if (doneAt >= 0f) { if (Time.unscaledTime - doneAt >= ResultHold) Finish(); return; }
            if (step >= steps.Length) return;
            if (CurrentAction == Action.Boil)
            {   // the flame wanders; keep it in the green band for the pot to simmer
                heatDrift = Mathf.MoveTowards(heatDrift, Mathf.PerlinNoise(Time.unscaledTime * 0.6f, step) - 0.5f, Time.unscaledDeltaTime);
                if (!dragging) heat = Mathf.Clamp01(heat + heatDrift * Time.unscaledDeltaTime * 0.9f);
                if (heat > 0.42f && heat < 0.7f) progress += Time.unscaledDeltaTime / 3f;
            }
            if (progress >= 1f) CompleteStep(TimeLeft > 0f);
            else if (TimeLeft <= 0f) CompleteStep(false);   // too slow: it gets done anyway, but it's a miss
        }

        void CompleteStep(bool hit)
        {
            if (hit) hits++;
            Sfx.Play(hit ? "cook_good" : "cook_miss");
            lastResult = hit ? Lang.T("Sakto!", "Perfect!") : Lang.T("Sablay!", "Too slow!");
            lastHit = hit;
            resultTime = Time.unscaledTime;
            step++;
            if (step >= steps.Length)
            {
                doneAt = Time.unscaledTime;
                if (StarsFor(hits, steps.Length) == 3) Sfx.Play("cook_perfect");
            }
            else NextStep();
        }

        /// <summary>Tests and the result screen: finish the current step right away (counts as done in time),
        /// or after the last step, continue.</summary>
        public void Tap()
        {
            if (recipe == null) return;
            if (doneAt >= 0f) { if (Time.unscaledTime - doneAt >= ResultMinShow) Finish(); return; }
            CompleteStep(true);
        }

        float resultTime = -10f;
        bool lastHit;

        // ------------------------------------------------------------------ gestures
        void HandleGesture(Rect stage)
        {
            var e = Event.current;
            var a = CurrentAction;
            Vector2 m = e.mousePosition;
            Vector2 pot = new Vector2(stage.center.x, stage.yMax - 110f);
            if (e.type == EventType.MouseDown && stage.Contains(m))
            {
                dragging = true;
                lastPos = dragFrom = m;
                lastAngle = Mathf.Atan2(m.y - pot.y, m.x - pot.x);
                if (a == Action.Add) { addHeld = Vector2.Distance(m, AddStart(stage)) < 90f; addPos = m; }
                if (a == Action.Boil) heat = KnobValue(stage, m);
                e.Use();
                return;
            }
            if (e.type == EventType.MouseUp && dragging)
            {
                dragging = false;
                if (a == Action.Add && addHeld)
                {
                    addHeld = false;
                    if (Vector2.Distance(m, pot) < 140f) { progress = 1f; Sfx.Play("pour", 0.6f); }
                }
                e.Use();
                return;
            }
            if (e.type != EventType.MouseDrag || !dragging) return;
            Vector2 d = m - lastPos;
            switch (a)
            {
                case Action.Chop:   // a stroke = a fast swipe down of 60+ px
                    if (m.y - dragFrom.y > 60f) { progress += 1f / 7f; manualT += 0.5f; dragFrom = m; Sfx.Play("tap", 0.4f); }
                    if (m.y < dragFrom.y) dragFrom = m;   // lifting the knife back up
                    break;
                case Action.Fry:    // a toss = changing direction after 50+ px sideways
                case Action.Sprinkle:
                {
                    float along = a == Action.Fry ? m.x - dragFrom.x : m.y - dragFrom.y;
                    if (Mathf.Abs(along) > 50f)
                    {
                        int dir = along > 0 ? 1 : -1;
                        if (dir != lastDir) { progress += 1f / (a == Action.Fry ? 8f : 6f); manualT += 0.25f; Sfx.Play(a == Action.Fry ? "fry" : "tap", 0.3f); }
                        lastDir = dir;
                        dragFrom = m;
                    }
                    break;
                }
                case Action.Stir:   // two full turns around the pot
                {
                    float ang = Mathf.Atan2(m.y - pot.y, m.x - pot.x);
                    float delta = Mathf.Abs(Mathf.DeltaAngle(lastAngle * Mathf.Rad2Deg, ang * Mathf.Rad2Deg));
                    lastAngle = ang;
                    if (Vector2.Distance(m, pot) > 30f) { progress += Mathf.Min(delta, 40f) / 720f; manualT += delta / 360f; }
                    break;
                }
                case Action.Boil:
                    heat = KnobValue(stage, m);
                    break;
                case Action.Add:
                    if (addHeld) addPos = m;
                    break;
            }
            lastPos = m;
            e.Use();
        }

        Rect KnobRect(Rect stage) => new Rect(stage.x + 40f, stage.yMax - 56f, stage.width - 80f, 36f);
        float KnobValue(Rect stage, Vector2 m) { var k = KnobRect(stage); return Mathf.Clamp01((m.x - k.x) / k.width); }
        Vector2 AddStart(Rect stage) => new Vector2(stage.x + 90f, stage.y + 90f);

        string GestureHint(Action a)
        {
            switch (a)
            {
                case Action.Chop: return Lang.T("I-swipe PABABA nang paulit-ulit para maghiwa", "Swipe DOWN again and again to chop");
                case Action.Fry: return Lang.T("I-drag PAKALIWA-PAKANAN para igisa", "Drag LEFT-RIGHT to toss the pan");
                case Action.Stir: return Lang.T("Ikutin ang daliri sa kaldero para haluin", "Drag in CIRCLES in the pot to stir");
                case Action.Boil: return Lang.T("Panatilihin ang apoy sa berde - i-drag ang pihitan", "Keep the flame in the green - drag the knob");
                case Action.Sprinkle: return Lang.T("Iwisik: i-drag PATAAS-PABABA", "Sprinkle: shake UP-DOWN");
                default: return Lang.T("I-drag ang sangkap sa kaldero", "Drag the ingredient into the pot");
            }
        }

        // ------------------------------------------------------------------ drawing
        public void DrawModal(float w)
        {
            var gm = GameManager.Instance;
            if (recipe == null) { gm.ActiveModal = Modal.None; return; }

            int steps = this.steps.Length;
            float pw = Mathf.Min(980f, w - 60f), ph = 770f;
            Rect r = new Rect(w / 2f - pw / 2f, GameManager.VirtualHeight / 2f - ph / 2f + 24f, pw, ph);
            UiKit.PanelWithHeader(r, Lang.T("Nagluluto: ", "Cooking: ") + recipe.name,
                                  Lang.T("Hakbang ", "Step ") + Mathf.Min(step + 1, steps) + Lang.T(" ng ", " of ") + steps,
                                  UiKit.Orange, "pot", false);
            float pad = 32f, x = r.x + pad, lw = pw - 2f * pad, y = r.y + 112f;

            // ---- Step chips: done (green check) / current (orange) / to do (grey)
            float chipW = Mathf.Min(220f, (lw - (steps - 1) * 12f) / steps);
            float chipsX = r.center.x - (steps * chipW + (steps - 1) * 12f) / 2f;
            for (int i = 0; i < steps; i++)
            {
                var c = new Rect(chipsX + i * (chipW + 12f), y, chipW, 40f);
                Color fill = i < step ? UiKit.Green : i == step ? UiKit.Orange : UiKit.CardEdge;
                GUI.Box(c, GUIContent.none, UiKit.Slice(fill, 20f, 20));
                if (i < step) UiKit.DrawIcon(new Rect(c.center.x - 13f, c.y + 7f, 26f, 26f), "check", Color.white);
                else GUI.Label(c, (i + 1).ToString(), UiKit.Label(20, i == step ? Color.white : UiKit.Muted, TextAnchor.MiddleCenter, true));
            }
            y += 56f;

            // ---- Current instruction + how to do it
            bool done = step >= steps;
            string instr = !done ? this.steps[step] : Lang.T("Luto na!", "All done!");
            GUI.Label(new Rect(x, y, lw, 40f), instr, UiKit.Label(28, UiKit.Brown, TextAnchor.MiddleCenter, true));
            y += 42f;
            if (!done) GUI.Label(new Rect(x, y, lw, 30f), GestureHint(CurrentAction), UiKit.Label(19, UiKit.Orange, TextAnchor.MiddleCenter, true));
            y += 36f;

            // ---- The stage: do the step here with your finger
            var stage = new Rect(x, y, lw, 300f);
            DrawStage(stage, done ? null : this.steps[step]);
            if (!done && !ShowingResult)
            {
                DrawGestureOverlay(stage);
                HandleGesture(stage);
            }
            y += 312f;

            // ---- progress + time left
            if (!done)
            {
                var pb = new Rect(x + 10f, y, lw - 20f, 26f);
                GUI.Box(pb, GUIContent.none, UiKit.Slice(UiKit.CardEdge, 13f, 13));
                GUI.Box(new Rect(pb.x, pb.y, Mathf.Max(26f, pb.width * Mathf.Clamp01(progress)), pb.height), GUIContent.none, UiKit.Slice(UiKit.Green, 13f, 13));
                float tl = TimeLeft, total = StepTime(CurrentAction);
                var tb = new Rect(x + 10f, y + 32f, lw - 20f, 10f);
                GUI.Box(tb, GUIContent.none, UiKit.Slice(UiKit.Paper, 5f, 5));
                GUI.Box(new Rect(tb.x, tb.y, Mathf.Max(10f, tb.width * tl / total), tb.height), GUIContent.none, UiKit.Slice(tl < 2f ? UiKit.Red : UiKit.Orange, 5f, 5));
            }
            y += 52f;

            // ---- Stars earned so far + result pill
            float starS = 46f, starsW = 3 * starS + 2 * 10f, sx0 = r.center.x - starsW / 2f;
            for (int i = 0; i < 3; i++)
                UiKit.DrawIcon(new Rect(sx0 + i * (starS + 10f), y, starS, starS), "star", i < hits ? UiKit.Gold : UiKit.CardEdge);
            float since = Time.unscaledTime - resultTime;
            if ((since < 1.2f || ShowingResult) && !string.IsNullOrEmpty(lastResult))
            {
                var oldc = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, ShowingResult ? 1f : Mathf.Clamp01(1.4f - since));
                float pop = 1f + 0.15f * Mathf.Max(0f, 1f - since * 5f);
                float bw = 220f * pop, bh = 48f * pop;
                GUI.Box(new Rect(sx0 + starsW + 30f, y + (starS - bh) / 2f, bw, bh), lastResult, UiKit.ButtonH(bh, lastHit ? UiKit.Green : UiKit.Red, 24));
                GUI.color = oldc;
            }
            if (masteryBonus > 0f)
                GUI.Label(new Rect(x, y + 8f, 260f, 30f), Lang.T("Bihasa: mas mahabang oras", "Mastery: more time"), UiKit.Label(17, UiKit.Muted, TextAnchor.MiddleLeft));

            // ---- After the last step: the result (tap or wait to continue)
            if (ShowingResult)
            {
                Rect tap = new Rect(x, r.yMax - 110f, lw, 90f);
                int st = StarsFor(hits, steps);
                Color c = st == 3 ? UiKit.Green : st == 2 ? UiKit.Gold : UiKit.Red;
                string msg = st == 3 ? Lang.T("3 bituin! Napakasarap!", "3 stars! Delicious!")
                           : st == 2 ? Lang.T("2 bituin! Masarap!", "2 stars! Tasty!")
                           : Lang.T("1 bituin. Kaya mo 'yan next time!", "1 star. You'll do better next time!");
                if (GUI.Button(tap, GUIContent.none, UiKit.Button(c, 30))) Tap();
                GUI.Label(new Rect(tap.x, tap.y + 6f, tap.width, 50f), msg, UiKit.Label(32, Color.white, TextAnchor.MiddleCenter, true));
                GUI.Label(new Rect(tap.x, tap.y + 52f, tap.width, 30f), Lang.T("Tap para ituloy", "Tap to continue"),
                          UiKit.Label(18, new Color(1f, 1f, 1f, 0.85f), TextAnchor.MiddleCenter));
            }
        }

        /// <summary>What to do with your finger, drawn over the stage (arrows, the flame knob, the ingredient to drag).</summary>
        void DrawGestureOverlay(Rect stage)
        {
            var a = CurrentAction;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
            var hint = UiKit.Label(40, new Color(0.9f, 0.45f, 0.1f, 0.35f + 0.4f * pulse), TextAnchor.MiddleCenter, true);
            switch (a)
            {
                case Action.Chop:
                    GUI.Label(new Rect(stage.xMax - 140f, stage.y + 20f, 100f, 200f), "|\nv", hint);
                    break;
                case Action.Fry:
                    GUI.Label(new Rect(stage.center.x - 200f, stage.y + 10f, 400f, 50f), "<  -  -  >", hint);
                    break;
                case Action.Sprinkle:
                    GUI.Label(new Rect(stage.xMax - 140f, stage.y + 20f, 100f, 200f), "^\n|\nv", hint);
                    break;
                case Action.Stir:
                    GUI.Label(new Rect(stage.center.x - 160f, stage.y + 10f, 320f, 50f), "(  @  )", hint);
                    break;
                case Action.Boil:
                {
                    var k = KnobRect(stage);
                    GUI.Box(k, GUIContent.none, UiKit.Slice(new Color(0.95f, 0.85f, 0.7f), 18f, 18));
                    GUI.Box(new Rect(k.x + k.width * 0.42f, k.y, k.width * 0.28f, k.height), GUIContent.none, UiKit.Slice(new Color(0.55f, 0.83f, 0.42f), 14f, 14));
                    float hx = k.x + heat * k.width;
                    GUI.Box(new Rect(hx - 18f, k.y - 8f, 36f, k.height + 16f), GUIContent.none, UiKit.Slice(heat > 0.7f ? UiKit.Red : heat < 0.42f ? UiKit.Blue : UiKit.Orange, 12f, 12));
                    // the heat word sits on its own coloured pill, so it reads over the pot (brown on brown was invisible)
                    string heatText = heat > 0.7f ? Lang.T("Masyadong malakas!", "Too hot!") : heat < 0.42f ? Lang.T("Mahina ang apoy", "Too low") : Lang.T("Sakto - kumukulo", "Just right - simmering");
                    var heatStyle = UiKit.Label(22, Color.white, TextAnchor.MiddleCenter, true);
                    float tw = heatStyle.CalcSize(new GUIContent(heatText)).x + 36f;
                    var pill = new Rect(k.center.x - tw / 2f, k.y - 50f, tw, 40f);
                    GUI.Box(pill, GUIContent.none, UiKit.Slice(heat > 0.7f ? UiKit.Red : heat < 0.42f ? UiKit.Blue : UiKit.DarkGreen, 20f, 20, Color.white, 3f));
                    GUI.Label(pill, heatText, heatStyle);
                    break;
                }
                case Action.Add:
                {
                    var tex = IngredientForStep();
                    Vector2 at = addHeld ? addPos : AddStart(stage);
                    var ir = new Rect(at.x - 50f, at.y - 50f, 100f, 100f);
                    if (!addHeld) GUI.Box(new Rect(ir.x - 6f, ir.y - 6f, ir.width + 12f, ir.height + 12f), GUIContent.none, UiKit.Slice(new Color(1f, 0.9f, 0.5f, 0.5f + 0.4f * pulse), 20f, 20));
                    if (tex != null) GUI.DrawTexture(ir, tex, ScaleMode.ScaleToFit);
                    else GUI.Box(ir, GUIContent.none, UiKit.Slice(UiKit.Orange, 20f, 20));
                    break;
                }
            }
        }

        Texture2D IngredientForStep()
        {
            string id = IngredientFor(CurrentStep, false);
            return id != null ? UiKit.IngredientPic(id) : null;
        }

        public static int StarsFor(int hits) => hits >= 3 ? 3 : hits == 2 ? 2 : 1;

        /// <summary>With more than 3 steps (prep added): no misses = 3 stars, one miss = 2, more = 1.</summary>
        public static int StarsFor(int hits, int total)
        {
            if (total <= 3) return StarsFor(hits);
            int miss = total - hits;
            return miss <= 0 ? 3 : miss == 1 ? 2 : 1;
        }

        void Finish()
        {
            int stars = StarsFor(hits, steps.Length);
            doneAt = -1f;
            var r = recipe;
            recipe = null;
            GameManager.Instance.OnMiniGameFinished(r, burner, stars);
        }
    }
}
