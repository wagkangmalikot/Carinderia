using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Timing mini-game: one step per recipe step. A needle sweeps the bar; tap when it is in the green zone.
    /// 3 hits = 3 stars, 2 hits = 2 stars, otherwise 1 star. Recipe mastery widens the green zone.
    /// Each step is acted out above the bar (CookingMiniGame.Stage.cs): the knife chops on the board, the kawali
    /// tosses, the sandok stirs, the pot bubbles, ingredients drop in.
    /// With realistic prep, the first step is washing and chopping the ingredients.
    /// </summary>
    public partial class CookingMiniGame : MonoBehaviour
    {
        RecipeDef recipe;
        Burner burner;
        int step, hits;
        float zoneCenter, zoneWidth, speed, stepStart, masteryBonus;
        string lastResult = "";
        // After the last tap the panel stays up to show the result, then closes by itself (or on a tap)
        float doneAt = -1f;
        const float ResultHold = 1.8f, ResultMinShow = 0.45f;
        public bool ShowingResult => doneAt >= 0f;
        public int Hits => hits;

        string[] steps = new string[0];
        public int StepCount => steps.Length;
        public string CurrentStep => step < steps.Length ? steps[step] : "";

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
            needleFrozen = -1f;
            masteryBonus = Mathf.Min(0.12f, (masteryCount / 5) * 0.03f);
            NextStep();
            GameManager.Instance.ActiveModal = Modal.MiniGame;
        }

        void NextStep()
        {
            zoneCenter = Random.Range(0.25f, 0.75f);
            zoneWidth = 0.22f + masteryBonus - step * 0.03f;
            speed = 0.8f + step * 0.35f;
            stepStart = Time.time;
        }

        float needleFrozen = -1f;
        float Needle => needleFrozen >= 0f ? needleFrozen : Mathf.PingPong((Time.time - stepStart) * speed, 1f);

        void Update()
        {
            if (doneAt >= 0f && recipe != null && Time.unscaledTime - doneAt >= ResultHold) Finish();
        }

        /// <summary>The TAP! press (also used by tests).</summary>
        public void Tap()
        {
            if (recipe == null) return;
            if (doneAt >= 0f) { if (Time.unscaledTime - doneAt >= ResultMinShow) Finish(); return; }
            bool hit = Mathf.Abs(Needle - zoneCenter) <= zoneWidth / 2f;
            if (hit) hits++;
            Sfx.Play(hit ? "cook_good" : "cook_miss");
            lastResult = hit ? Lang.T("Sakto!", "Perfect!") : Lang.T("Sablay!", "Missed!");
            lastHit = hit;
            resultTime = Time.unscaledTime;
            step++;
            if (step >= steps.Length)
            {
                needleFrozen = Needle;      // keep the needle where it was tapped
                doneAt = Time.unscaledTime;
                if (StarsFor(hits, steps.Length) == 3) Sfx.Play("cook_perfect");
            }
            else NextStep();
        }

        float resultTime = -10f;
        bool lastHit;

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
                string t = i < step ? "" : (i + 1).ToString();
                if (i < step) UiKit.DrawIcon(new Rect(c.center.x - 13f, c.y + 7f, 26f, 26f), "check", Color.white);
                else GUI.Label(c, t, UiKit.Label(20, i == step ? Color.white : UiKit.Muted, TextAnchor.MiddleCenter, true));
            }
            y += 56f;

            // ---- Current instruction
            string instr = step < steps ? this.steps[step] : Lang.T("Luto na!", "All done!");
            GUI.Label(new Rect(x, y, lw, 40f), instr, UiKit.Label(28, UiKit.Brown, TextAnchor.MiddleCenter, true));
            y += 48f;

            // ---- The step, acted out (chop / fry / stir / boil / add)
            DrawStage(new Rect(x, y, lw, 170f), step < steps ? this.steps[step] : null);
            y += 182f;

            // ---- Timing bar: rounded track, green zone with a "perfect" centre, needle marker
            Rect bar = new Rect(x + 10f, y + 12f, lw - 20f, 54f);
            GUI.Box(bar, GUIContent.none, UiKit.Slice(UiKit.Paper, 27f, 27, UiKit.CardEdge, 4f));
            float zx = bar.x + (zoneCenter - zoneWidth / 2f) * bar.width, zw = zoneWidth * bar.width;
            GUI.Box(new Rect(zx, bar.y + 6f, zw, bar.height - 12f), GUIContent.none, UiKit.Slice(new Color(0.55f, 0.83f, 0.42f), 18f, 18));
            float pwid = Mathf.Max(10f, zw * 0.28f);
            GUI.Box(new Rect(bar.x + zoneCenter * bar.width - pwid / 2f, bar.y + 6f, pwid, bar.height - 12f), GUIContent.none,
                    UiKit.Slice(UiKit.Green, 8f, 8));
            float nx = bar.x + Needle * bar.width;
            GUI.Box(new Rect(nx - 7f, bar.y - 12f, 14f, bar.height + 24f), GUIContent.none, UiKit.Slice(UiKit.Brown, 7f, 7));
            GUI.Box(new Rect(nx - 13f, bar.y - 24f, 26f, 26f), GUIContent.none, UiKit.Slice(UiKit.Brown, 13f, 13));
            y += 96f;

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
                var pill = new Rect(sx0 + starsW + 30f, y + (starS - bh) / 2f, bw, bh);
                GUI.Box(pill, lastResult, UiKit.ButtonH(bh, lastHit ? UiKit.Green : UiKit.Red, 24));
                GUI.color = oldc;
            }
            if (masteryBonus > 0f)
                GUI.Label(new Rect(x, y + 8f, 260f, 30f), Lang.T("Bihasa: mas malapad", "Mastery: wider zone"), UiKit.Label(17, UiKit.Muted, TextAnchor.MiddleLeft));

            // ---- Big TAP button (after the last step: the result, tap or wait to continue)
            Rect tap = new Rect(x, r.yMax - 128f, lw, 100f);
            if (ShowingResult)
            {
                int st = StarsFor(hits, steps);
                Color c = st == 3 ? UiKit.Green : st == 2 ? UiKit.Gold : UiKit.Red;
                string msg = st == 3 ? Lang.T("3 bituin! Napakasarap!", "3 stars! Delicious!")
                           : st == 2 ? Lang.T("2 bituin! Masarap!", "2 stars! Tasty!")
                           : Lang.T("1 bituin. Kaya mo 'yan next time!", "1 star. You'll do better next time!");
                if (GUI.Button(tap, GUIContent.none, UiKit.Button(c, 30))) Tap();
                GUI.Label(new Rect(tap.x, tap.y + 8f, tap.width, 50f), msg, UiKit.Label(32, Color.white, TextAnchor.MiddleCenter, true));
                float left = Mathf.Clamp01(1f - (Time.unscaledTime - doneAt) / ResultHold);
                GUI.Label(new Rect(tap.x, tap.y + 56f, tap.width, 30f), Lang.T("Tap para ituloy", "Tap to continue"),
                          UiKit.Label(18, new Color(1f, 1f, 1f, 0.85f), TextAnchor.MiddleCenter));
                var oc = GUI.color; GUI.color = new Color(1f, 1f, 1f, 0.6f);
                GUI.DrawTexture(new Rect(tap.x + 30f, tap.yMax - 10f, (tap.width - 60f) * left, 4f), Texture2D.whiteTexture);
                GUI.color = oc;
                return;
            }
            if (GUI.Button(tap, GUIContent.none, UiKit.Button(UiKit.Orange, 34))) Tap();
            UiKit.DrawIcon(new Rect(tap.center.x - 92f, tap.y + 26f, 44f, 44f), "pot", Color.white);
            GUI.Label(new Rect(tap.center.x - 40f, tap.y, 160f, tap.height - 8f), "TAP!", UiKit.Label(36, Color.white, TextAnchor.MiddleLeft, true));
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
            needleFrozen = -1f;
            var r = recipe;
            recipe = null;
            GameManager.Instance.OnMiniGameFinished(r, burner, stars);
        }
    }
}
