using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Timing mini-game: one step per recipe step. A needle sweeps the bar; tap when it is in the green zone.
    /// 3 hits = 3 stars, 2 hits = 2 stars, otherwise 1 star. Recipe mastery widens the green zone.
    /// </summary>
    public class CookingMiniGame : MonoBehaviour
    {
        RecipeDef recipe;
        Burner burner;
        int step, hits;
        float zoneCenter, zoneWidth, speed, stepStart, masteryBonus;
        string lastResult = "";

        public void Begin(RecipeDef r, Burner b, int masteryCount)
        {
            recipe = r;
            burner = b;
            step = 0;
            hits = 0;
            lastResult = "";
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

        float Needle => Mathf.PingPong((Time.time - stepStart) * speed, 1f);

        public void DrawModal(float w)
        {
            var gm = GameManager.Instance;
            if (recipe == null) { gm.ActiveModal = Modal.None; return; }

            float pw = 900f, ph = 520f;
            Rect r = new Rect(w / 2f - pw / 2f, GameManager.VirtualHeight / 2f - ph / 2f + 20f, pw, ph);
            gm.Panel(r);
            GUI.Box(r, GUIContent.none, gm.StyleBox);
            float x = r.x + 28, y = r.y + 18, lw = pw - 56;

            GUI.Label(new Rect(x, y, lw, 44), Lang.T("Nagluluto: ", "Cooking: ") + recipe.name, gm.StyleTitle); y += 54;
            GUI.Label(new Rect(x, y, lw, 36),
                Lang.T("Hakbang ", "Step ") + (step + 1) + "/" + recipe.Steps.Length + ": " + recipe.Steps[step], gm.StyleLabel); y += 50;

            // Bar with green zone and needle
            Rect bar = new Rect(x, y, lw, 56);
            var old = GUI.color;
            GUI.color = new Color(0.2f, 0.2f, 0.2f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = new Color(0.3f, 0.85f, 0.35f);
            float zx = bar.x + (zoneCenter - zoneWidth / 2f) * bar.width;
            GUI.DrawTexture(new Rect(zx, bar.y, zoneWidth * bar.width, bar.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(bar.x + Needle * bar.width - 4f, bar.y - 8f, 8f, bar.height + 16f), Texture2D.whiteTexture);
            GUI.color = old;
            y += 76;

            GUI.Label(new Rect(x, y, lw, 34),
                Lang.T("Sakto: ", "Hits: ") + hits + "   " + lastResult + (masteryBonus > 0f ? "   (mastery bonus)" : ""), gm.StyleLabel);

            if (GUI.Button(new Rect(x, r.yMax - 170, lw, 140), "TAP!", gm.StyleBigButton))
            {
                bool hit = Mathf.Abs(Needle - zoneCenter) <= zoneWidth / 2f;
                if (hit) hits++;
                Sfx.Play(hit ? "cook_good" : "cook_miss");
                lastResult = hit ? Lang.T("Sakto!", "Perfect!") : Lang.T("Sablay!", "Missed!");
                step++;
                if (step >= recipe.Steps.Length) Finish();
                else NextStep();
            }
        }

        public static int StarsFor(int hits) => hits >= 3 ? 3 : hits == 2 ? 2 : 1;

        void Finish()
        {
            int stars = StarsFor(hits);
            if (stars == 3) Sfx.Play("cook_perfect");
            var r = recipe;
            recipe = null;
            GameManager.Instance.OnMiniGameFinished(r, burner, stars);
        }
    }
}
