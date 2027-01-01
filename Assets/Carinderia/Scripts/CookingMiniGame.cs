using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Cooking by hand, the way it's really done at the kalan: every dish follows its real order of steps
    /// (CookingMiniGame.Recipes.cs) and each step is done with your finger.
    ///   Heat      turn the flame up and keep it high until the oil shimmers
    ///   Add       pick the RIGHT ingredient from the bowls and drag it in (the wrong one, or the right one too early, is a mistake)
    ///   Brown     toss / stir while it cooks, and say "Tama na!" when it's golden - too late and it burns
    ///   Pour      press and hold to pour; let go at the line (too much and it's ruined)
    ///   Boil      keep the flame in the band until it's cooked; some dishes must NOT be stirred now
    ///   Fry       drag left-right to toss the kawali   ·   Stir: circles in the pot   ·   Chop: swipe down
    ///   Sprinkle  shake up-down   ·   Wrap: swipe up to roll   ·   Skewer: swipe right to poke the stick through
    /// A step done well and in time = "Sakto!"; a mistake or too slow = a miss (the step still gets done).
    /// Stars: no misses = 3, one or two = 2, more = 1. Mastery gives more time per step.
    /// The panel sits on the right; the camera shows your stove and you at it on the left (GameManager.Gate.cs).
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

        List<CookStep> flow = new List<CookStep>();
        string[] steps = new string[0];
        public int StepCount => steps.Length;
        public string CurrentStep => step < steps.Length ? steps[step] : "";
        CookStep Cur => step < flow.Count ? flow[step] : null;

        // ---- the hand
        float progress;          // 0..1 for the current step
        float manualT;           // drives the stage animation (knife, kawali, sandok)
        bool dragging;
        Vector2 lastPos, dragFrom;
        int lastDir;             // for shakes/tosses: the last direction (-1 / +1)
        float lastAngle;         // for stirring
        float heat = 0.3f, heatDrift;   // the flame (Heat / Boil)
        Vector2 addPos;          // Add: where the dragged bowl is
        int addHeld = -1;        // Add: which bowl you're holding (-1 none)
        readonly List<string> bowls = new List<string>();
        bool stepMissed;         // a mistake was made during this step (it can still be finished)
        string warn = ""; float warnAt = -10f;   // a short "Hindi pa 'yan!" style message
        float doneness;          // Brown: 0 raw .. 1 burnt
        float lastMoveAt;        // Brown: when you last tossed/stirred
        float pourLevel; bool pouring;   // Pour
        float stirTurn;          // noStir: how much you've been stirring when you shouldn't
        float tossTurn;          // Fry: net turning of this drag around the pot (back-and-forth cancels out)
        Vector2 dragMin, dragMax;   // Fry: the box this drag has covered (flat = toss, round = circles)
        // Chop: each ingredient lies on the board and every cut takes a slice off it; done ones go in the bowl
        List<string> chopItems = new List<string>();
        int chopCuts; float lastCutAt, knifeX;
        int CutsPerItem => chopItems.Count > 1 ? 4 : 6;

        List<string> ChopItems()
        {
            var list = new List<string>();
            if (Cur == null || Cur.act != Action.Chop || recipe == null) return list;
            if (!string.IsNullOrEmpty(Cur.ing)) { list.Add(Cur.ing.Split('|')[0]); return list; }
            foreach (var id in Solids()) if (list.Count < 3) list.Add(id);   // washing and chopping: the dish's solid ingredients
            return list;
        }

        void ChopStroke()
        {
            int total = Mathf.Max(1, chopItems.Count) * CutsPerItem;
            chopCuts = Mathf.Min(total, chopCuts + 1);
            progress = chopCuts / (float)total;
            lastCutAt = Time.unscaledTime;
            manualT += 0.5f;
            Sfx.Play("tap", 0.5f);
            if (chopCuts % CutsPerItem == 0 && chopCuts < total) Sfx.Play("serve", 0.35f);   // into the bowl, next one
        }

        float StepTime(Action a)
        {
            float t = a == Action.Brown ? 22f : a == Action.Boil ? 10f : a == Action.Heat ? 8f : a == Action.Add || a == Action.Pour ? 9f : 7f;
            return t + masteryBonus * 25f;
        }

        public void Begin(RecipeDef r, Burner b, int masteryCount, bool withPrep = false)
        {
            recipe = r;
            // the guide keeps the short version so a first-timer isn't swamped; after that, the real recipe
            flow = GameManager.Instance != null && GameManager.Instance.TutorialActive ? ShortFlow(r) : FlowFor(r);
            if (withPrep) flow.Insert(0, new CookStep { act = Action.Chop, fil = "Hugasan at hiwain ang mga sangkap", en = "Wash and chop the ingredients" });
            steps = new string[flow.Count];
            for (int i = 0; i < flow.Count; i++) steps[i] = flow[i].Text;
            burner = b;
            step = 0;
            hits = 0;
            lastResult = "";
            doneAt = -1f;
            masteryBonus = Mathf.Min(0.12f, (masteryCount / 5) * 0.03f);
            food = b != null ? PotContents.For(b) : null;   // the real food in the pot, up close
            if (food != null) food.Begin();
            pourOrAdded.Clear();   // also after a cook you left halfway
            CoachNewCook(masteryCount);
            NextStep();
            GameManager.Instance.ActiveModal = Modal.MiniGame;
        }

        PotContents food;

        void NextStep()
        {
            stepStart = Time.unscaledTime;
            progress = 0f;
            dragging = false;
            addHeld = -1;
            lastDir = 0;
            heat = Cur != null && Cur.act == Action.Boil && Cur.hi <= LowHi ? 0.6f : 0.3f;   // a "lower the flame" step starts too high
            heatDrift = 0f;
            stepMissed = false;
            doneness = 0f;
            lastMoveAt = -10f;
            pourLevel = 0f; pouring = false;
            stirTurn = 0f;
            if (food != null && Cur != null && Cur.act == Action.Heat && !string.IsNullOrEmpty(Cur.ing))
                foreach (var id in Cur.ing.Split('|')) food.Pour(id, 1f);   // "heat the oil": the oil is in the pan first
            added.Clear();
            chopCuts = 0; lastCutAt = -10f; knifeX = -1f;
            chopItems = ChopItems();
            PickBowls();
            CoachNewStep();
        }

        // ---- Add: the right ingredient plus a few that don't go in yet (or at all)
        static readonly HashSet<string> NotFood = new HashSet<string> { "lpg", "supot", GameDatabase.SoftdrinksId, GameDatabase.GulamanId, GameDatabase.RiceIngredientId };
        readonly List<string> added = new List<string>();   // Add: what's already in the pot this step
        /// <summary>The ingredients this step needs ("kamatis|sibuyas" = both, in any order).</summary>
        List<string> Needed() { var l = new List<string>(); var c = Cur; if (c != null && !string.IsNullOrEmpty(c.ing)) l.AddRange(c.ing.Split('|')); return l; }
        List<string> Remaining() { var l = Needed(); l.RemoveAll(added.Contains); return l; }
        bool Accepts(string id) { var c = Cur; if (c == null || string.IsNullOrEmpty(c.ing)) return true; return Remaining().Contains(id); }
        string MainIng { get { var rem = Remaining(); return rem.Count > 0 ? rem[0] : Cur != null && !string.IsNullOrEmpty(Cur.ing) ? Cur.ing.Split('|')[0] : IngredientFor(CurrentStep, false); } }

        void PickBowls()
        {
            bowls.Clear();
            var c = Cur;
            if (c == null || c.act != Action.Add) return;
            var rights = Remaining();
            if (rights.Count == 0 && MainIng != null) rights.Add(MainIng);
            if (rights.Count == 0) return;
            // what's already in the pot from earlier steps never shows up again
            var usedBefore = new HashSet<string>();
            for (int i = 0; i < step && i < flow.Count; i++)
                if (!string.IsNullOrEmpty(flow[i].ing)) foreach (var u in flow[i].ing.Split('|')) usedBefore.Add(u);
            var others = new List<string>();
            foreach (var id in recipe.ingredients.Keys)   // the dish's own that go in LATER: the real trap
                if (!Accepts(id) && !usedBefore.Contains(id)) others.Add(id);
            foreach (var ing in GameDatabase.Ingredients)   // and a few that don't belong in this dish at all
                if (!NotFood.Contains(ing.id) && !Accepts(ing.id) && !usedBefore.Contains(ing.id) && !recipe.ingredients.ContainsKey(ing.id)
                    && !others.Contains(ing.id) && others.Count < 6) others.Add(ing.id);
            for (int i = 0; i < others.Count; i++) { int j = Random.Range(i, others.Count); var t = others[i]; others[i] = others[j]; others[j] = t; }
            bowls.AddRange(rights);
            for (int i = 0; i < others.Count && bowls.Count < Mathf.Max(4, rights.Count + 2); i++) bowls.Add(others[i]);
            for (int i = 0; i < bowls.Count; i++) { int j = Random.Range(i, bowls.Count); var t = bowls[i]; bowls[i] = bowls[j]; bowls[j] = t; }
        }

        Action CurrentAction => Cur != null ? Cur.act : Action.Add;
        float TimeLeft => Mathf.Max(0f, StepTime(CurrentAction) - (Time.unscaledTime - stepStart));
        bool InBand(float v) => Cur != null && v >= Cur.lo && v <= Cur.hi;

        void Warn(string text, bool mistake)
        {
            warn = text; warnAt = Time.unscaledTime;
            if (mistake) { stepMissed = true; Sfx.Play("wrong", 0.6f); }
        }

        void Update()
        {
            if (recipe == null) return;
            if (doneAt >= 0f) { if (Time.unscaledTime - doneAt >= ResultHold) Finish(); return; }
            if (step >= steps.Length) return;
            if (coachOpen) { stepStart = Time.unscaledTime; return; }   // reading the tip: nothing cooks, no time passes
            float dt = Time.unscaledDeltaTime;
            var a = CurrentAction;
            if (food != null)
            {   // what the flame and your hands do to the food you see
                food.Heat = a == Action.Boil || a == Action.Heat ? heat : a == Action.Brown || a == Action.Fry ? 0.8f : a == Action.Chop || a == Action.Wrap || a == Action.Skewer ? 0.2f : 0.55f;
                if (a == Action.Brown) food.Brown(Needed(), doneness);
                else if (a == Action.Boil) { food.CookAll(dt * 0.03f * heat); if (Cur.hi <= LowHi) food.Reduce(dt); }
                else if (a == Action.Fry) food.CookAll(dt * 0.04f);
                if (a == Action.Pour && Cur != null && !string.IsNullOrEmpty(Cur.ing))
                {
                    foreach (var id in Cur.ing.Split('|')) food.Pour(id, pourLevel / 0.75f);
                    food.PourStream(pouring ? Cur.ing.Split('|')[0] : null);
                }
                else food.PourStream(null);
            }
            if (a == Action.Boil || a == Action.Heat)
            {   // the flame wanders; keep it in the band
                heatDrift = Mathf.MoveTowards(heatDrift, Mathf.PerlinNoise(Time.unscaledTime * 0.6f, step) - 0.5f, dt);
                if (!dragging) heat = Mathf.Clamp01(heat + heatDrift * dt * 0.9f);
                if (InBand(heat)) progress += dt / (a == Action.Heat ? 1.8f : 3.2f);
            }
            else if (a == Action.Brown)
            {   // it cooks slowly by itself; moving the pan spreads the heat and browns it ~3x faster (so tossing matters),
                // but watch the bar - fast cooking also burns fast
                bool moving = Time.unscaledTime - lastMoveAt < 0.4f;
                float easy = GameManager.Instance != null && GameManager.Instance.EasyMode ? 0.8f : 1f;
                doneness += dt * (moving ? 0.15f : 0.045f) * easy;
                if (doneness >= 1f) { doneness = 1f; Warn(Lang.T("Nasunog!", "Burnt!"), true); CompleteStep(false); return; }
            }
            else if (a == Action.Pour && pouring)
            {
                pourLevel += dt * 0.34f;
                if (pourLevel >= 1f) { pourLevel = 1f; pouring = false; Warn(Lang.T("Sobra!", "Too much!"), true); CompleteStep(false); return; }
            }
            if (progress >= 1f) CompleteStep(TimeLeft > 0f);
            else if (TimeLeft <= 0f)
            {
                if (a == Action.Brown) Warn(Lang.T("Nasunog!", "Burnt!"), true);
                CompleteStep(false);   // too slow: it gets done anyway, but it's a miss
            }
        }

        void CompleteStep(bool hit)
        {
            if (food != null && Cur != null)
            {   // missed or not, the step's ingredient ends up in the pot
                if (Cur.act == Action.Add) foreach (var id in Remaining()) food.Add(id);
                if (Cur.act == Action.Pour && !string.IsNullOrEmpty(Cur.ing)) { foreach (var id in Cur.ing.Split('|')) food.Pour(id, Mathf.Max(pourLevel / 0.75f, 0.8f)); food.PourStream(null); }
                if (Cur.act == Action.Wrap && recipe != null && recipe.id == "turon") food.Add("lumpia_wrapper");
                if ((Cur.act == Action.Sprinkle || Cur.act == Action.Stir) && !string.IsNullOrEmpty(Cur.ing))
                    foreach (var id in Cur.ing.Split('|')) if (!pourOrAdded.Contains(id)) { food.Add(id); pourOrAdded.Add(id); }
            }
            hit = hit && !stepMissed;
            if (hit) hits++;
            Sfx.Play(hit ? "cook_good" : "cook_miss");
            lastResult = hit ? Lang.T("Sakto!", "Perfect!") : (Time.unscaledTime - warnAt < 0.6f && warn.Length > 0 ? warn : Lang.T("Sablay!", "Missed!"));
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
            stepMissed = false;
            coachOpen = false;
            CompleteStep(true);
        }

        float resultTime = -10f;
        bool lastHit;

        // ------------------------------------------------------------------ gestures
        /// <summary>Where the pot is on screen: the real kaldero in the 3D view (your avatar's pot), else low in the stage.</summary>
        Vector2 PotCenter(Rect stage)
        {
            var gm = GameManager.Instance;
            if (!BoardWork(CurrentAction) && burner != null && gm != null && gm.WorldToGui(PotWorld, out Vector2 p))
                return new Vector2(Mathf.Clamp(p.x, stage.x + 60f, stage.xMax - 60f), Mathf.Clamp(p.y, stage.y + 60f, stage.yMax - 60f));
            return new Vector2(stage.center.x, stage.yMax - 110f);
        }
        Rect DoneButton(Rect stage) => new Rect(stage.xMax - 196f, stage.y + 16f, 180f, 66f);   // inside the doneness card
        /// <summary>The ingredient bowls: a row along the bottom of the view, under your avatar.</summary>
        Vector2 BowlPos(Rect stage, int i)
        {
            float gap = Mathf.Min(130f, (stage.width - 120f) / Mathf.Max(1, bowls.Count));
            float x0 = stage.center.x - gap * (bowls.Count - 1) / 2f;
            return new Vector2(x0 + i * gap, stage.yMax - 64f);
        }

        void HandleGesture(Rect stage)
        {
            var e = Event.current;
            var a = CurrentAction;
            Vector2 m = e.mousePosition;
            Vector2 pot = PotCenter(stage);
            if (e.type == EventType.MouseDown && stage.Contains(m))
            {
                dragging = true;
                lastPos = dragFrom = m;
                dragMin = dragMax = m;
                tossTurn = 0f;
                lastAngle = Mathf.Atan2(m.y - pot.y, m.x - pot.x);
                switch (a)
                {
                    case Action.Add:
                        addHeld = -1;
                        for (int i = 0; i < bowls.Count; i++) if (Vector2.Distance(m, BowlPos(stage, i)) < 56f) addHeld = i;
                        addPos = m;
                        break;
                    case Action.Boil:
                    case Action.Heat:
                        if (m.y > KnobRect(stage).y - 30f) heat = KnobValue(stage, m);   // the knob; a drag in the pot is watched for stirring
                        break;
                    case Action.Brown:
                        if (DoneButton(stage).Contains(m))
                        {
                            dragging = false;
                            if (InBand(doneness)) { progress = 1f; }
                            else if (doneness < Cur.lo) Warn(Lang.T("Hilaw pa! Lutuin pa nang kaunti.", "Still raw! Cook it a bit more."), false);
                            e.Use();
                            return;
                        }
                        break;
                    case Action.Pour:
                        pouring = true;
                        Sfx.Play("pour", 0.5f);
                        { var ow = Owner; if (ow != null) ow.LeanIn(); }
                        break;
                }
                e.Use();
                return;
            }
            if (e.type == EventType.MouseUp && dragging)
            {
                dragging = false;
                if (a == Action.Add && addHeld >= 0)
                {
                    int held = addHeld;
                    string id = bowls[held];
                    addHeld = -1;
                    if (Vector2.Distance(m, pot) < 150f)
                    {
                        if (Accepts(id))
                        {   // in it goes; a step with two ingredients waits for the other one
                            added.Add(id);
                            bowls.RemoveAt(held);
                            Sfx.Play("pour", 0.6f);
                            var o = Owner;   // your avatar leans in and drops it into the pot
                            if (o != null) o.LeanIn();
                            if (food != null) { food.Add(id); pourOrAdded.Add(id); }
                            var need = Needed();
                            progress = need.Count == 0 || Remaining().Count == 0 ? 1f : added.Count / (float)need.Count;
                        }
                        else
                        {
                            bool later = recipe.ingredients.ContainsKey(id);
                            var ing = GameDatabase.GetIngredient(id);
                            string nm = ing != null ? ing.Name : id;
                            Warn(later ? Lang.T("Hindi pa ang " + nm + "! Mamaya pa 'yan.", "Not the " + nm + " yet! That goes in later.")
                                       : Lang.T("Walang " + nm + " sa " + recipe.name + "!", "There's no " + nm + " in " + recipe.name + "!"), true);
                        }
                    }
                }
                if (a == Action.Pour && pouring)
                {
                    pouring = false;
                    if (pourLevel >= 0.6f) { if (pourLevel > 0.85f) Warn(Lang.T("Medyo sobra.", "A bit too much."), true); progress = 1f; }
                }
                e.Use();
                return;
            }
            if (e.type != EventType.MouseDrag || !dragging) return;
            Vector2 d = m - lastPos;
            switch (a)
            {
                case Action.Chop:   // the knife follows your finger; a fast swipe down of 60+ px is one cut
                    knifeX = m.x;
                    if (m.y - dragFrom.y > 60f) { ChopStroke(); dragFrom = m; }
                    if (m.y < dragFrom.y) dragFrom = m;   // lifting the knife back up
                    break;
                case Action.Wrap:   // roll it up: swipe UP
                    if (dragFrom.y - m.y > 60f) { progress += 1f / 5f; manualT += 0.5f; dragFrom = m; Sfx.Play("tap", 0.35f); }
                    if (m.y > dragFrom.y) dragFrom = m;
                    break;
                case Action.Skewer: // push the stick through: swipe RIGHT
                    if (m.x - dragFrom.x > 70f) { progress += 1f / 4f; manualT += 0.5f; dragFrom = m; Sfx.Play("tap", 0.35f); }
                    if (m.x < dragFrom.x) dragFrom = m;
                    break;
                case Action.Fry:    // a toss = changing direction after 50+ px sideways
                case Action.Sprinkle:
                {
                    float along = a == Action.Fry ? m.x - dragFrom.x : m.y - dragFrom.y;
                    if (Mathf.Abs(along) > 50f)
                    {
                        int dir = along > 0 ? 1 : -1;
                        if (dir != lastDir) { progress += 1f / (a == Action.Fry ? 8f : 6f); manualT += 0.25f; Sfx.Play(a == Action.Fry ? "fry" : "tap", 0.3f); { var ow = Owner; if (ow != null) ow.Sway(); } if (food != null) food.Toss(); }
                        lastDir = dir;
                        dragFrom = m;
                    }
                    if (a == Action.Fry) WatchCircling(m, pot);
                    else WatchStirring(m, pot);
                    break;
                }
                case Action.Brown:  // any tossing / stirring keeps it cooking evenly
                    if (d.magnitude > 4f) { lastMoveAt = Time.unscaledTime; manualT += d.magnitude / 300f; { var ow = Owner; if (ow != null) ow.Sway(); } if (food != null) food.Stir(d.magnitude * 0.4f); }
                    break;
                case Action.Stir:   // two full turns around the pot
                {
                    float ang = Mathf.Atan2(m.y - pot.y, m.x - pot.x);
                    float delta = Mathf.Abs(Mathf.DeltaAngle(lastAngle * Mathf.Rad2Deg, ang * Mathf.Rad2Deg));
                    lastAngle = ang;
                    if (Vector2.Distance(m, pot) > 30f) { progress += Mathf.Min(delta, 40f) / 720f; manualT += delta / 360f; { var ow = Owner; if (ow != null) ow.Sway(); } if (food != null) food.Stir(Mathf.Min(delta, 40f)); }
                    break;
                }
                case Action.Boil:
                case Action.Heat:
                    if (dragFrom.y > KnobRect(stage).y - 30f) heat = KnobValue(stage, m);
                    else WatchStirring(m, pot);
                    break;
                case Action.Add:
                    if (addHeld >= 0) addPos = m;
                    break;
            }
            lastPos = m;
            e.Use();
        }

        /// <summary>Some steps must not be stirred (adobo while the vinegar cooks off, pinakbet's vegetables).</summary>
        void WatchStirring(Vector2 m, Vector2 pot)
        {
            float ang = Mathf.Atan2(m.y - pot.y, m.x - pot.x);
            float delta = Mathf.Abs(Mathf.DeltaAngle(lastAngle * Mathf.Rad2Deg, ang * Mathf.Rad2Deg));
            lastAngle = ang;
            if (food != null && Vector2.Distance(m, pot) < 200f) food.Stir(Mathf.Min(delta, 40f) * 0.6f);
            if (Cur == null || !Cur.noStir || Vector2.Distance(m, pot) > 160f) return;
            stirTurn += Mathf.Min(delta, 40f);
            if (stirTurn > 300f && !stepMissed)
                Warn(Lang.T("Huwag haluin habang kumukulo ang suka!", "Don't stir while the vinegar cooks off!"), true);
        }

        /// <summary>While tossing, only a real circle counts as stirring. A left-right toss across the pot, even a
        /// slightly curved one, stays a toss.</summary>
        void WatchCircling(Vector2 m, Vector2 pot)
        {
            float ang = Mathf.Atan2(m.y - pot.y, m.x - pot.x);
            float delta = Mathf.DeltaAngle(lastAngle * Mathf.Rad2Deg, ang * Mathf.Rad2Deg);
            lastAngle = ang;
            dragMin = Vector2.Min(dragMin, m);
            dragMax = Vector2.Max(dragMax, m);
            if (Vector2.Distance(m, pot) < 200f) tossTurn += Mathf.Clamp(delta, -40f, 40f);
            Vector2 box = dragMax - dragMin;
            if (box.y < Mathf.Max(70f, box.x * 0.5f) || Mathf.Abs(tossTurn) < 300f) return;
            if (food != null) food.Stir(Mathf.Min(Mathf.Abs(delta), 40f) * 0.6f);
            if (Cur != null && Cur.noStir && !stepMissed)
                Warn(Lang.T("Huwag haluin - madudurog ang gulay!", "Don't stir - the vegetables get mushy!"), true);
        }

        Rect KnobRect(Rect stage) => new Rect(stage.x + 28f, stage.yMax - 56f, stage.width - 56f, 34f);   // inside the flame card
        float KnobValue(Rect stage, Vector2 m) { var k = KnobRect(stage); return Mathf.Clamp01((m.x - k.x) / k.width); }

        string GestureHint(Action a)
        {
            switch (a)
            {
                case Action.Chop: return Lang.T("I-swipe PABABA nang paulit-ulit", "Swipe DOWN again and again");
                case Action.Fry: return Cur != null && Cur.noStir ? Lang.T("I-drag kaliwa at kanan. Bawal paikot!", "Drag left and right. No circles!")
                                                                  : Lang.T("I-drag kaliwa at kanan", "Drag left and right");
                case Action.Stir: return Lang.T("Gumuhit ng bilog sa kawali", "Draw circles in the wok");
                case Action.Boil: return Cur != null && Cur.noStir ? Lang.T("I-drag ang pihitan sa berde. Huwag haluin!", "Drag the knob into the green. Don't stir!")
                                                                   : Lang.T("I-drag ang pihitan sa berde", "Drag the flame knob into the green");
                case Action.Heat: return Lang.T("I-drag ang pihitan sa berde at hintayin", "Drag the flame knob into the green and wait");
                case Action.Brown: return Lang.T("Ikutin ang daliri, tapos \"Tama na!\" sa golden", "Move your finger in the wok, tap \"Done!\" at golden");
                case Action.Pour: return Lang.T("Pindutin nang matagal, bitawan sa berde", "Press and hold, let go in the green");
                case Action.Sprinkle: return Lang.T("I-drag taas at baba", "Drag up and down");
                case Action.Wrap: return Lang.T("I-swipe PATAAS", "Swipe UP");
                case Action.Skewer: return Lang.T("I-swipe PAKANAN", "Swipe RIGHT");
                default: return Lang.T("Hilahin ang tamang mangkok papunta sa kawali", "Drag the right bowl into the wok");
            }
        }

        // ------------------------------------------------------------------ drawing
        /// <summary>Prep work at the board (chop, wrap, skewer) still happens in a picture card; everything at the stove
        /// is done right on the 3D view, where your avatar cooks (GameManager.ApplyCookShot).</summary>
        static bool BoardWork(Action a) => a == Action.Chop || a == Action.Wrap || a == Action.Skewer;

        OwnerActor Owner => GameManager.Instance != null && GameManager.Instance.Builder != null ? GameManager.Instance.Builder.Owner : null;
        Vector3 PotWorld => burner != null ? burner.transform.position + Vector3.up * 0.25f : Vector3.zero;   // inside the kaldero

        public void DrawModal(float w)
        {
            var gm = GameManager.Instance;
            if (recipe == null) { gm.ActiveModal = Modal.None; return; }

            int steps = this.steps.Length;
            bool done = step >= steps;
            float top = gm.TaskDockRect(w).y;
            float t = Time.unscaledTime;

            // ---- Top strip: the dish, the step dots, what to do now (and next)
            var strip = new Rect(16f, top, w - 32f, 124f);
            GUI.Box(strip, GUIContent.none, UiKit.Slice(new Color(1f, 0.97f, 0.9f, 0.94f), 22f, 22, UiKit.Orange, 3f));
            string title = Lang.T("Nagluluto: ", "Cooking: ") + recipe.name + "   ·   " + Lang.T("Hakbang ", "Step ") + Mathf.Min(step + 1, steps) + "/" + steps;
            GUI.Label(new Rect(strip.x + 18f, strip.y + 6f, strip.width * 0.5f, 30f), title, UiKit.Label(19, UiKit.Orange, TextAnchor.MiddleLeft, true));
            float dot = Mathf.Min(26f, (strip.width * 0.42f - (steps - 1) * 6f) / Mathf.Max(1, steps));
            float dotsX = strip.xMax - 18f - (steps * dot + (steps - 1) * 6f);
            for (int i = 0; i < steps; i++)
            {
                var c = new Rect(dotsX + i * (dot + 6f), strip.y + 8f, dot, dot);
                Color fill = i < step ? UiKit.Green : i == step ? UiKit.Orange : UiKit.CardEdge;
                GUI.Box(c, GUIContent.none, UiKit.Slice(fill, dot / 2f, 14));
                if (i < step) UiKit.DrawIcon(new Rect(c.x + 4f, c.y + 4f, dot - 8f, dot - 8f), "check", Color.white);
            }
            string instr = !done ? this.steps[step] : Lang.T("Luto na!", "All done!");
            GUI.Label(new Rect(strip.x + 18f, strip.y + 36f, strip.width - 36f, 42f), instr,
                      GameManager.FitLabelPublic(UiKit.Label(26, UiKit.Brown, TextAnchor.MiddleCenter, true), instr, strip.width - 36f, 16));
            if (!done)
            {
                string how = CoachTitle(CurrentAction) + ":  " + GestureHint(CurrentAction);
                var pill = new Rect(strip.x + 12f, strip.y + 80f, strip.width - 24f, 36f);
                GUI.Box(pill, GUIContent.none, UiKit.Slice(UiKit.Orange, 18f, 18));
                GUI.Label(new Rect(pill.x + 10f, pill.y, pill.width - 20f, pill.height), how,
                          GameManager.FitLabelPublic(UiKit.Label(21, Color.white, TextAnchor.MiddleCenter, true), how, pill.width - 20f, 12));
            }

            if (!done && !ShowingResult)
            {   // what comes after, small and out of the way
                string next = step + 1 < steps ? Lang.T("Susunod: ", "Next: ") + this.steps[step + 1] : Lang.T("Huling hakbang na!", "Last step!");
                var st = GameManager.FitLabelPublic(UiKit.Label(15, Color.white, TextAnchor.MiddleCenter, true), next, w - 64f, 11);
                float nw = Mathf.Min(w - 40f, st.CalcSize(new GUIContent(next)).x + 30f);
                var nr = new Rect(w / 2f - nw / 2f, GameManager.VirtualHeight - 102f, nw, 26f);
                GUI.Box(nr, GUIContent.none, UiKit.Slice(new Color(0.25f, 0.15f, 0.08f, 0.75f), 13f, 13));
                GUI.Label(nr, next, st);
            }

            // ---- The stage: the whole 3D view under the strip (your avatar at the kalan in the middle)
            var view = new Rect(16f, strip.yMax + 8f, w - 32f, GameManager.VirtualHeight - strip.yMax - 8f - 108f);
            Rect stage = view;
            if (!done && BoardWork(CurrentAction))
            {   // the sangkalan: a picture card low in the middle, so you still see yourself working above it
                float cw = Mathf.Min(680f, view.width), ch = Mathf.Min(400f, view.height);
                stage = new Rect(view.center.x - cw / 2f, view.yMax - ch, cw, ch);
                DrawStage(stage, Cur);
            }
            else if (done)
            {
                var dish = UiKit.DishPic(recipe.id);
                if (dish != null) GUI.DrawTexture(new Rect(view.center.x - 90f, view.yMax - 300f, 180f, 180f), dish, ScaleMode.ScaleToFit);
            }
            if (!done && !ShowingResult)
            {
                DrawGestureOverlay(stage);
                if (!coachOpen) HandleGesture(stage);
                DrawCoachFinger(stage);
            }
            if (t - warnAt < 1.6f && warn.Length > 0)
            {   // the mistake / tip, high on the view so it doesn't cover you
                var st = UiKit.Label(22, Color.white, TextAnchor.MiddleCenter, true);
                float ww = Mathf.Min(700f, view.width - 40f);
                var wr = new Rect(view.center.x - ww / 2f, view.y + (CurrentAction == Action.Brown ? 142f : 84f), ww, 64f);   // under the doneness card
                GUI.Box(wr, GUIContent.none, UiKit.Slice(stepMissed ? UiKit.Red : UiKit.Blue, 18f, 18, Color.white, 3f));
                GUI.Label(wr, warn, st);
            }
            // "Sakto!" / "Sablay!" pops up over the pot
            float since = t - resultTime;
            if (since < 1.2f && !string.IsNullOrEmpty(lastResult) && !ShowingResult)
            {
                var oldc = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1.4f - since));
                float pop = 1f + 0.15f * Mathf.Max(0f, 1f - since * 5f);
                float bw = 300f * pop, bh = 50f * pop;
                Vector2 pc = PotCenter(view);
                GUI.Box(new Rect(pc.x - bw / 2f, Mathf.Max(view.y + (CurrentAction == Action.Brown ? 138f : 8f), pc.y - 150f - bh), bw, bh), lastResult, UiKit.ButtonH(bh, lastHit ? UiKit.Green : UiKit.Red, 22));
                GUI.color = oldc;
            }

            // ---- bottom: progress + time left, and the stars, on a small card
            var row = new Rect(w / 2f - 330f, GameManager.VirtualHeight - 72f, 660f, 60f);
            float starS = 32f, starsW = 3 * starS + 2 * 6f;
            if (!done && !ShowingResult)
            {
                DrawCard(row);
                var pb = new Rect(row.x + 46f, row.y + 9f, row.width - starsW - 90f, 22f);
                UiKit.DrawIcon(new Rect(row.x + 16f, row.y + 9f, 22f, 22f), "check", UiKit.DarkGreen);
                GUI.Box(pb, GUIContent.none, UiKit.Slice(UiKit.CardEdge, 11f, 11));
                float shown = CurrentAction == Action.Brown ? doneness : CurrentAction == Action.Pour ? pourLevel : progress;
                if (shown > 0.005f)
                    GUI.Box(new Rect(pb.x, pb.y, Mathf.Max(22f, pb.width * Mathf.Clamp01(shown)), pb.height), GUIContent.none, UiKit.Slice(UiKit.Green, 11f, 11));
                float tl = TimeLeft, total = StepTime(CurrentAction);
                var tb = new Rect(pb.x, pb.yMax + 8f, pb.width - 48f, 12f);
                UiKit.DrawIcon(new Rect(row.x + 16f, tb.y - 5f, 22f, 22f), "clock", tl < 2f ? UiKit.Red : UiKit.Orange);
                GUI.Box(tb, GUIContent.none, UiKit.Slice(UiKit.CardEdge, 6f, 6));
                GUI.Box(new Rect(tb.x, tb.y, Mathf.Max(12f, tb.width * Mathf.Clamp01(tl / total)), tb.height), GUIContent.none, UiKit.Slice(tl < 2f ? UiKit.Red : UiKit.Orange, 6f, 6));
                GUI.Label(new Rect(tb.xMax + 6f, tb.y - 7f, 44f, 26f), Mathf.CeilToInt(tl) + "s", UiKit.Label(15, tl < 2f ? UiKit.Red : UiKit.Muted, TextAnchor.MiddleRight, true));
                int misses = step - hits;
                int starsNow = misses <= 0 ? 3 : misses <= 2 ? 2 : 1;
                float sx0 = row.xMax - starsW - 16f;
                for (int i = 0; i < 3; i++)
                    UiKit.DrawIcon(new Rect(sx0 + i * (starS + 6f), row.y + 14f, starS, starS), "star", i < starsNow ? UiKit.Gold : UiKit.CardEdge);
            }

            if (!done && !ShowingResult) DrawCoachCard(new Rect(16f, strip.yMax + 8f, w - 32f, GameManager.VirtualHeight - strip.yMax - 16f));

            // ---- After the last step: the result (tap or wait to continue)
            if (ShowingResult)
            {
                Rect tap = new Rect(w / 2f - 330f, GameManager.VirtualHeight - 112f, 660f, 96f);
                int stc = StarsFor(hits, steps);
                Color c = stc == 3 ? UiKit.Green : stc == 2 ? UiKit.Gold : UiKit.Red;
                string msg = stc == 3 ? Lang.T("3 bituin! Napakasarap!", "3 stars! Delicious!")
                           : stc == 2 ? Lang.T("2 bituin! Masarap!", "2 stars! Tasty!")
                           : Lang.T("1 bituin. Kaya mo 'yan next time!", "1 star. You'll do better next time!");
                if (GUI.Button(tap, GUIContent.none, UiKit.Button(c, 30))) Tap();
                GUI.Label(new Rect(tap.x, tap.y + 8f, tap.width, 48f), msg, UiKit.Label(28, Color.white, TextAnchor.MiddleCenter, true));
                GUI.Label(new Rect(tap.x, tap.y + 56f, tap.width, 28f), Lang.T("Tap para ituloy", "Tap to continue"),
                          UiKit.Label(17, new Color(1f, 1f, 1f, 0.85f), TextAnchor.MiddleCenter));
            }
        }

        /// <summary>What to do with your finger, drawn over the stage (arrows, the flame knob, the bowls, the Done button).</summary>
        void DrawGestureOverlay(Rect stage)
        {
            var a = CurrentAction;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
            var hint = UiKit.Label(40, new Color(0.9f, 0.45f, 0.1f, 0.35f + 0.4f * pulse), TextAnchor.MiddleCenter, true);
            switch (a)
            {
                case Action.Chop:
                    GUI.Label(new Rect(stage.xMax - 120f, stage.y + 20f, 100f, 200f), "|\nv", hint);
                    break;
                case Action.Wrap:
                    GUI.Label(new Rect(stage.xMax - 120f, stage.y + 20f, 100f, 200f), "^\n|", hint);
                    break;
                case Action.Skewer:
                    GUI.Label(new Rect(stage.center.x - 160f, stage.y + 10f, 320f, 50f), "-  -  - >", hint);
                    break;
                case Action.Fry:
                    GUI.Label(new Rect(stage.center.x - 200f, stage.y + 10f, 400f, 50f), "<  -  -  >", hint);
                    break;
                case Action.Sprinkle:
                    GUI.Label(new Rect(stage.xMax - 120f, stage.y + 20f, 100f, 200f), "^\n|\nv", hint);
                    break;
                case Action.Stir:
                    GUI.Label(new Rect(stage.center.x - 160f, stage.y + 10f, 320f, 50f), "(  @  )", hint);
                    break;
                case Action.Boil:
                case Action.Heat:
                    DrawKnob(stage);
                    break;
                case Action.Brown:
                {
                    DrawDoneness(stage);
                    var bt = DoneButton(stage);
                    bool ready = InBand(doneness);
                    GUI.Box(bt, GUIContent.none, UiKit.ButtonH(bt.height, ready ? UiKit.Green : UiKit.Orange, 20));
                    GUI.Label(bt, Lang.T("Tama na!", "Done!"), UiKit.Label(24, Color.white, TextAnchor.MiddleCenter, true));
                    if (ready) GUI.Box(new Rect(bt.x - 5f, bt.y - 5f, bt.width + 10f, bt.height + 10f), GUIContent.none,
                                       UiKit.Slice(new Color(1f, 1f, 1f, 0f), 20f, 20, new Color(1f, 0.9f, 0.3f, 0.5f + 0.5f * pulse), 4f));
                    break;
                }
                case Action.Pour:
                {
                    // the measuring gauge: fill it up into the green, then let go
                    var card = new Rect(stage.xMax - 176f, stage.y, 176f, Mathf.Min(420f, stage.height - 20f));
                    DrawCard(card);
                    GUI.Label(new Rect(card.x, card.y + 10f, card.width, 26f), Lang.T("Sukat", "Measure"), UiKit.Label(18, UiKit.Brown, TextAnchor.MiddleCenter, true));
                    var g = new Rect(card.center.x - 26f, card.y + 46f, 52f, card.height - 104f);
                    DrawTrack(g);
                    float y1 = g.yMax - g.height * 0.6f, y2 = g.yMax - g.height * 0.85f;
                    GUI.Box(new Rect(g.x, y2, g.width, y1 - y2), GUIContent.none, UiKit.Slice(new Color(0.42f, 0.78f, 0.3f, 0.75f), 6f, 6));
                    float fill = g.height * Mathf.Clamp01(pourLevel);
                    if (fill > 2f)
                        GUI.Box(new Rect(g.x + 8f, g.yMax - fill, g.width - 16f, fill), GUIContent.none, UiKit.Slice(PourColor(MainIng), 8f, 8));
                    foreach (float mark in new[] { y1, y2 })
                        GUI.Box(new Rect(g.x - 14f, mark - 2f, g.width + 28f, 4f), GUIContent.none, UiKit.Slice(UiKit.DarkGreen, 2f, 2));
                    bool over = pourLevel > 0.85f, enough = pourLevel >= 0.6f;
                    DrawPill(card.center.x, card.yMax - 46f, over ? Lang.T("Sobra!", "Too much!") : enough ? Lang.T("Bitaw na!", "Let go!") : Lang.T("Sa berde", "To green"),
                             over ? UiKit.Red : enough ? UiKit.DarkGreen : UiKit.Blue);
                    if (!pouring && pourLevel < 0.05f)
                        GUI.Label(new Rect(stage.center.x - 200f, stage.y + 10f, 400f, 40f), Lang.T("Pindutin at hawakan", "Press and hold"), hint);
                    break;
                }
                case Action.Add:
                {
                    // what goes in now: a big card with its picture
                    string need = MainIng;
                    var needIng = need != null ? GameDatabase.GetIngredient(need) : null;
                    if (needIng != null)
                    {
                        var rem = Remaining();
                        var names = new List<string>();
                        foreach (var id in rem) { var g = GameDatabase.GetIngredient(id); if (g != null) names.Add(g.Name); }
                        if (names.Count == 0) names.Add(needIng.Name);
                        string label = Lang.T("Ilagay: ", "Put in: ") + string.Join(Lang.T(" at ", " and "), names.ToArray());
                        if (Needed().Count > 1 && added.Count > 0) label += Lang.T(" (isa pa)", " (one more)");
                        var cst = UiKit.Label(17, UiKit.Brown, TextAnchor.MiddleLeft, true);
                        float room = Mathf.Max(260f, stage.width / 2f - 60f);   // top-left, clear of your avatar and the bowls
                        float tw = Mathf.Min(room - 76f, cst.CalcSize(new GUIContent(label)).x);
                        var card = new Rect(stage.x + 10f, stage.y + 10f, tw + 76f, 62f);
                        GUI.Box(card, GUIContent.none, UiKit.Slice(new Color(1f, 0.95f, 0.75f), 18f, 18, UiKit.Orange, 3f));
                        var nt = UiKit.IngredientPic(need);
                        if (nt != null) GUI.DrawTexture(new Rect(card.x + 8f, card.y + 6f, 44f, 44f), nt, ScaleMode.ScaleToFit);
                        GUI.Label(new Rect(card.x + 58f, card.y, tw + 14f, card.height), label, cst);
                    }
                    bool showRight = firstCook || stepMissed || Time.unscaledTime - stepStart > 4f;   // new dish, stuck or wrong: point at it
                    for (int i = 0; i < bowls.Count; i++)
                    {
                        if (i == addHeld) continue;
                        if (showRight && Accepts(bowls[i]))
                        {
                            var bp = BowlPos(stage, i);
                            float rr = 60f + 6f * pulse;
                            GUI.Box(new Rect(bp.x - rr, bp.y - rr, rr * 2f, rr * 2f), GUIContent.none,
                                    UiKit.Slice(new Color(1f, 0.85f, 0.3f, 0.25f + 0.25f * pulse), rr, 24, new Color(1f, 0.6f, 0.1f, 0.9f), 4f));
                        }
                        DrawBowl(BowlPos(stage, i), bowls[i], pulse);
                    }
                    if (addHeld >= 0) DrawBowl(addPos, bowls[addHeld], 1f);
                    break;
                }
            }
        }

        /// <summary>The browning gauge, on its own card: raw -> golden -> burnt with the zones named, your marker
        /// and what it means under it; on the right the Done button, with how fast it's cooking under that.</summary>
        void DrawDoneness(Rect stage)
        {
            var card = new Rect(stage.x, stage.y, stage.width, 128f);
            DrawCard(card);

            var bar = new Rect(card.x + 24f, card.y + 42f, card.width - 248f, 34f);
            float lo = bar.x + bar.width * Cur.lo, hi = bar.x + bar.width * Cur.hi;
            var goldColor = new Color(0.98f, 0.68f, 0.13f);
            var burntColor = new Color(0.36f, 0.2f, 0.11f);

            // the zones' names above them
            var name = UiKit.Label(17, UiKit.Muted, TextAnchor.MiddleCenter, true);
            GUI.Label(new Rect(bar.x, card.y + 10f, lo - bar.x, 28f), Lang.T("Hilaw", "Raw"), name);
            GUI.Label(new Rect((lo + hi) / 2f - 80f, card.y + 10f, 160f, 28f), "Golden", UiKit.Label(19, UiKit.Orange, TextAnchor.MiddleCenter, true));
            GUI.Label(new Rect(hi, card.y + 10f, bar.xMax - hi, 28f), Lang.T("Sunog", "Burnt"), UiKit.Label(17, burntColor, TextAnchor.MiddleCenter, true));

            // one rounded track, the golden and burnt parts laid on it
            DrawTrack(bar);
            GUI.Box(new Rect(hi - 17f, bar.y, bar.xMax - hi + 17f, bar.height), GUIContent.none, UiKit.Slice(burntColor, 17f, 17));
            GUI.Box(new Rect(lo, bar.y, hi - lo, bar.height), GUIContent.none, UiKit.Slice(goldColor, 6f, 6));

            float mx = Mathf.Lerp(bar.x + 6f, bar.xMax - 6f, Mathf.Clamp01(doneness));
            GUI.Box(new Rect(mx - 8f, bar.y - 8f, 16f, bar.height + 16f), GUIContent.none, UiKit.Slice(Color.white, 8f, 8, UiKit.Brown, 3f));

            string st = doneness < Cur.lo ? Lang.T("Hilaw pa", "Still raw") : doneness <= Cur.hi ? Lang.T("GOLDEN - ngayon na!", "GOLDEN - now!") : Lang.T("Nasusunog!", "Burning!");
            Color pill = doneness < Cur.lo ? new Color(0.45f, 0.36f, 0.28f) : doneness <= Cur.hi ? UiKit.Green : UiKit.Red;
            var lst = UiKit.Label(19, Color.white, TextAnchor.MiddleCenter, true);
            float pw = lst.CalcSize(new GUIContent(st)).x + 36f;
            var pr = new Rect(Mathf.Clamp(mx - pw / 2f, bar.x, bar.xMax - pw), bar.yMax + 12f, pw, 32f);
            GUI.Box(pr, GUIContent.none, UiKit.Slice(pill, 16f, 16, Color.white, 2f));
            GUI.Label(pr, st, lst);

            var bt = DoneButton(stage);
            bool fast = Time.unscaledTime - lastMoveAt < 0.4f;
            var spd = new Rect(bt.x + 20f, bt.yMax + 10f, bt.width - 40f, 28f);
            GUI.Box(spd, GUIContent.none, UiKit.Slice(fast ? UiKit.Orange : UiKit.Gray, 14f, 14));
            GUI.Label(spd, fast ? Lang.T("x3 bilis!", "x3 faster!") : Lang.T("Mabagal", "Slow"), UiKit.Label(16, Color.white, TextAnchor.MiddleCenter, true));
        }

        /// <summary>The flame control, on its own card: what to do on the pill, the green zone to keep it in, your knob.</summary>
        void DrawKnob(Rect stage)
        {
            var k = KnobRect(stage);
            var card = new Rect(stage.x, k.y - 70f, stage.width, k.height + 90f);
            DrawCard(card);
            bool high = heat > Cur.hi, low = heat < Cur.lo;

            GUI.Label(new Rect(k.x, card.y + 14f, 160f, 32f), Lang.T("Mahina", "Low"), UiKit.Label(18, UiKit.Blue, TextAnchor.MiddleLeft, true));
            GUI.Label(new Rect(k.xMax - 160f, card.y + 14f, 160f, 32f), Lang.T("Malakas", "High"), UiKit.Label(18, UiKit.Red, TextAnchor.MiddleRight, true));

            DrawTrack(k);
            float zone = k.x + k.width * Cur.lo, zoneW = k.width * (Cur.hi - Cur.lo);
            GUI.Box(new Rect(zone, k.y, zoneW, k.height), GUIContent.none, UiKit.Slice(UiKit.Green, 8f, 8));
            float hx = Mathf.Lerp(k.x + 17f, k.xMax - 17f, Mathf.Clamp01(heat));
            GUI.Box(new Rect(hx - 17f, k.y - 9f, 34f, k.height + 18f), GUIContent.none,
                    UiKit.Slice(high ? UiKit.Red : low ? UiKit.Blue : UiKit.Orange, 14f, 14, Color.white, 4f));

            string heatText = CurrentAction == Action.Heat
                ? (low ? Lang.T("Lakasan pa ang apoy", "Turn it up") : Lang.T("Mainit na ang mantika...", "Oil heating up..."))
                : high ? Lang.T("Masyadong malakas!", "Too hot!") : low ? Lang.T("Mahina ang apoy", "Too low") : Lang.T("Sakto - kumukulo", "Just right - simmering");
            DrawPill(card.center.x, card.y + 12f, heatText, high && CurrentAction != Action.Heat ? UiKit.Red : low ? UiKit.Blue : UiKit.DarkGreen);
        }

        // ---- the look every cooking bar shares ----
        static void DrawCard(Rect r) => GUI.Box(r, GUIContent.none, UiKit.Slice(new Color(1f, 0.97f, 0.9f, 0.96f), 22f, 22, UiKit.Orange, 3f));

        static void DrawTrack(Rect r)
        {
            GUI.Box(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), GUIContent.none, UiKit.Slice(UiKit.Wood, 20f, 20));
            GUI.Box(r, GUIContent.none, UiKit.Slice(new Color(0.96f, 0.89f, 0.7f), 17f, 17));
        }

        static void DrawPill(float centerX, float y, string text, Color color)
        {
            var style = UiKit.Label(19, Color.white, TextAnchor.MiddleCenter, true);
            float w = style.CalcSize(new GUIContent(text)).x + 36f;
            var r = new Rect(centerX - w / 2f, y, w, 34f);
            GUI.Box(r, GUIContent.none, UiKit.Slice(color, 17f, 17, Color.white, 2f));
            GUI.Label(r, text, style);
        }

        void DrawBowl(Vector2 c, string id, float glow)
        {
            var r = new Rect(c.x - 50f, c.y - 50f, 100f, 100f);
            GUI.Box(r, GUIContent.none, UiKit.Slice(new Color(1f, 0.98f, 0.92f), 50f, 24, new Color(0.85f, 0.75f, 0.6f, 0.6f + 0.4f * glow), 3f));
            var tex = UiKit.IngredientPic(id);
            if (tex != null) GUI.DrawTexture(new Rect(r.x + 14f, r.y + 10f, 72f, 72f), tex, ScaleMode.ScaleToFit);
            var ing = GameDatabase.GetIngredient(id);
            string nm = ing != null ? ing.Name : id;   // the name, on up to two lines under the bowl
            GUI.Label(new Rect(r.x - 14f, r.yMax - 24f, r.width + 28f, 36f), nm, UiKit.Label(13, UiKit.Brown, TextAnchor.UpperCenter, true));
        }

        static Color PourColor(string id)
        {
            switch (id)
            {
                case "tubig": return new Color(0.55f, 0.75f, 0.95f);
                case "toyo": return new Color(0.25f, 0.14f, 0.07f);
                case "suka": return new Color(0.92f, 0.9f, 0.8f);
                case "tomato_sauce": return new Color(0.8f, 0.2f, 0.12f);
                case "mani": return new Color(0.75f, 0.5f, 0.25f);
                case "gata": return new Color(0.97f, 0.95f, 0.9f);
                case "mantika": return new Color(0.95f, 0.8f, 0.3f);
                default: return new Color(0.6f, 0.45f, 0.3f);
            }
        }

        Texture2D IngredientForStep()
        {
            string id = MainIng;
            return id != null ? UiKit.IngredientPic(id) : null;
        }

        public static int StarsFor(int hits) => hits >= 3 ? 3 : hits == 2 ? 2 : 1;

        /// <summary>With more than 3 steps: no misses = 3 stars, one or two = 2, more = 1 (long real recipes allow a slip).</summary>
        public static int StarsFor(int hits, int total)
        {
            if (total <= 3) return StarsFor(hits);
            int miss = total - hits;
            if (total <= 5) return miss <= 0 ? 3 : miss == 1 ? 2 : 1;
            return miss <= 0 ? 3 : miss <= 2 ? 2 : 1;
        }

        readonly HashSet<string> pourOrAdded = new HashSet<string>();

        void Finish()
        {
            if (food != null) { food.End(); food = null; }
            pourOrAdded.Clear();
            int stars = StarsFor(hits, steps.Length);
            doneAt = -1f;
            var r = recipe;
            recipe = null;
            GameManager.Instance.OnMiniGameFinished(r, burner, stars);
        }
    }
}
