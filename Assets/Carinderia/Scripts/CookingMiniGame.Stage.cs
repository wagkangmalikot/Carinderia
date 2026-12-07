using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// The little animated scene in the cooking screen. The step's words decide the action:
    ///   chop  ("hiwa", "chop")              knife going up and down on the sangkalan, pieces piling up
    ///   fry   ("prito", "gisa", "toss")     kawali shaking, food hopping, oil popping, steam
    ///   stir  ("halo", "stir")              sandok going round in the kaldero
    ///   boil  ("pakulu", "simmer", ...)     bubbles and steam over the kaldero
    ///   add   (anything else)               the ingredient drops into the pot with a splash
    /// A good tap makes it bounce a little.
    /// </summary>
    public partial class CookingMiniGame
    {
        enum Action { Chop, Fry, Stir, Boil, Add, Sprinkle }

        static readonly Dictionary<string, Texture2D> pics = new Dictionary<string, Texture2D>();
        static Texture2D Pic(string name)
        {
            if (!pics.TryGetValue(name, out var t)) { t = Resources.Load<Texture2D>("CarinderiaUI/cook_" + name); pics[name] = t; }
            return t;
        }

        // Liquids and pastes can't be chopped or shown dropping as a piece.
        static readonly HashSet<string> Liquids = new HashSet<string>
            { "toyo", "suka", "mantika", "tomato_sauce", "sampalok", "bagoong", "lechon_sauce", "asukal", "mani", "lumpia_wrapper" };

        static Action ActionFor(string text)
        {
            string t = text.ToLowerInvariant();
            bool Has(params string[] words) { foreach (var w in words) if (t.Contains(w)) return true; return false; }
            if (Has("hiwa", "chop", "slice")) return Action.Chop;
            if (Has("budbod", "sprinkle")) return Action.Sprinkle;
            if (Has("prito", "fry", "gisa", "saute", "toss")) return Action.Fry;
            if (Has("halo", "stir")) return Action.Stir;
            if (Has("pakulu", "boil", "simmer", "palambot", "lumapot")) return Action.Boil;
            return Action.Add;
        }

        /// <summary>The solid ingredients of this dish (what gets chopped, what drops in).</summary>
        List<string> Solids()
        {
            var list = new List<string>();
            if (recipe != null)
                foreach (var id in recipe.ingredients.Keys) if (!Liquids.Contains(id)) list.Add(id);
            if (list.Count == 0 && recipe != null) list.AddRange(recipe.ingredients.Keys);
            return list;
        }

        /// <summary>The ingredient a step talks about ("Ilagay ang baboy" → baboy), else one by step number.</summary>
        string IngredientFor(string text, bool solidOnly)
        {
            if (recipe == null) return null;
            string t = text.ToLowerInvariant();
            foreach (var id in recipe.ingredients.Keys)
            {
                var ing = GameDatabase.GetIngredient(id);
                if (ing == null || (solidOnly && Liquids.Contains(id))) continue;
                if (t.Contains(ing.name.ToLowerInvariant()) || t.Contains(ing.nameEn.ToLowerInvariant()) || t.Contains(id)) return id;
            }
            var solids = Solids();
            return solids.Count > 0 ? solids[step % solids.Count] : null;
        }

        void DrawStage(Rect s, string stepText)
        {
            GUI.Box(s, GUIContent.none, UiKit.Slice(UiKit.Paper, 22f, 22, UiKit.CardEdge, 3f));
            if (string.IsNullOrEmpty(stepText))
            {   // done: the finished dish
                var dish = UiKit.DishPic(recipe.id);
                if (dish != null) GUI.DrawTexture(new Rect(s.center.x - 80f, s.y + 5f, 160f, 160f), dish, ScaleMode.ScaleToFit);
                return;
            }
            var act = ActionFor(stepText);
            // The knife, kawali, sandok and sprinkle move with YOUR hand (manualT advances as you swipe / shake / stir);
            // boiling and dropping in keep their own clock.
            float t = act == Action.Boil || act == Action.Add ? Time.unscaledTime : manualT;
            float bounce = Mathf.Max(0f, 1f - (Time.unscaledTime - resultTime) * 4f) * (lastHit ? 1f : 0.4f);   // a good step bounces
            var oldMatrix = GUI.matrix;
            var oldColor = GUI.color;
            switch (act)
            {
                case Action.Chop: DrawChop(s, t, bounce, stepText); break;
                case Action.Fry: DrawFry(s, t, bounce, stepText); break;
                case Action.Stir: DrawStir(s, t, bounce); break;
                case Action.Boil: DrawBoil(s, t, bounce); break;
                case Action.Sprinkle: DrawDrop(s, t, bounce, "asukal", true); break;
                default: DrawDrop(s, t, bounce, IngredientFor(stepText, true), false); break;
            }
            GUI.matrix = oldMatrix;
            GUI.color = oldColor;
        }

        /// <summary>Turns what's drawn next by angle degrees around a point (keeps the screen-fit scale in m).</summary>
        static void Rotate(Matrix4x4 m, float angle, Vector2 pivot)
        {
            var p = new Vector3(pivot.x, pivot.y, 0f);
            GUI.matrix = m * Matrix4x4.Translate(p) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, angle)) * Matrix4x4.Translate(-p);
        }

        static void Tex(Rect r, Texture2D tex) { if (tex != null) GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit); }

        static void Dot(Vector2 c, float size, Color col)
        {
            var old = GUI.color;
            GUI.color = col;
            GUI.Box(new Rect(c.x - size / 2f, c.y - size / 2f, size, size), GUIContent.none, UiKit.Slice(Color.white, 8f, 8));
            GUI.color = old;
        }

        /// <summary>A repeatable pseudo-random number in [0,1) for particle i at time slot k.</summary>
        static float Rand(int i, int k) => Mathf.Repeat(Mathf.Sin(i * 12.9898f + k * 78.233f) * 43758.547f, 1f);

        // ---- chop: knife on the sangkalan, pieces pile up on the right ----------------------------------------
        void DrawChop(Rect s, float t, float bounce, string text)
        {
            float cx = s.center.x;
            Tex(new Rect(cx - 150f, s.yMax - 200f, 300f, 300f), Pic("board"));   // board sits in the lower part
            string food = IngredientFor(text, true);
            var foodTex = food != null ? UiKit.IngredientPic(food) : null;
            float boardTop = s.yMax - 72f;
            if (foodTex != null) Tex(new Rect(cx - 120f, boardTop - 66f, 90f, 90f), foodTex);   // the whole one
            // chopped pieces: more and more while you work on this step
            int pieces = 1 + Mathf.Min(6, (int)((Time.time - stepStart) * 2.2f));
            var baseM = GUI.matrix;
            for (int i = 0; i < pieces && foodTex != null; i++)
            {
                float px = cx + 20f + (i % 3) * 30f + Rand(i, 1) * 6f, py = boardTop - 38f - (i / 3) * 14f;
                Rotate(baseM, Rand(i, 2) * 60f - 30f, new Vector2(px + 17f, py + 17f));
                Tex(new Rect(px, py, 34f, 34f), foodTex);
            }
            GUI.matrix = baseM;
            // the knife: quick up-and-down, edge landing just right of the whole ingredient
            float lift = Mathf.Abs(Mathf.Sin(t * 9f)) * 46f + bounce * 18f;
            float ang = -8f - Mathf.Abs(Mathf.Sin(t * 9f)) * 14f;
            var pivot = new Vector2(cx - 10f, boardTop - 60f - lift);
            Rotate(baseM, ang, pivot);
            Tex(new Rect(pivot.x - 70f, pivot.y - 70f, 170f, 170f), Pic("knife"));
            GUI.matrix = baseM;
            if (lift < 6f) Dot(new Vector2(cx + 30f, boardTop - 18f), 10f, new Color(1f, 1f, 1f, 0.8f));   // a little "tak!"
        }

        // ---- fry / saute / toss: kawali shaking, food hopping, oil popping ----------------------------------
        void DrawFry(Rect s, float t, float bounce, string text)
        {
            float cx = s.center.x + Mathf.Sin(t * 13f) * 9f;
            float panY = s.yMax - 170f;
            Tex(new Rect(cx - 140f, panY, 280f, 280f), Pic("kawali"));
            var solids = Solids();
            for (int i = 0; i < Mathf.Min(3, solids.Count); i++)
            {
                var tex = UiKit.IngredientPic(solids[(i + step) % solids.Count]);
                float hop = Mathf.Abs(Mathf.Sin(t * 6f + i * 1.7f)) * (26f + bounce * 30f);
                Tex(new Rect(cx - 75f + i * 50f, s.yMax - 98f - hop, 52f, 52f), tex);
            }
            for (int i = 0; i < 7; i++)   // oil popping
            {
                int k = (int)(t * 6f + i * 0.37f);
                float life = Mathf.Repeat(t * 6f + i * 0.37f, 1f);
                float px = cx - 100f + Rand(i, k) * 200f, py = s.yMax - 70f - life * 40f;
                Dot(new Vector2(px, py), 6f + Rand(i + 9, k) * 4f, new Color(1f, 0.85f, 0.35f, 1f - life));
            }
            Steam(s, cx, s.yMax - 110f, t, 4);
        }

        // ---- stir: sandok going round in the kaldero ---------------------------------------------------------
        void DrawStir(Rect s, float t, float bounce)
        {
            float cx = s.center.x;
            Tex(new Rect(cx - 140f, s.yMax - 210f, 280f, 280f), Pic("kaldero"));
            float a = t * (4f + bounce * 4f);
            var tip = new Vector2(cx + Mathf.Cos(a) * 55f, s.yMax - 112f + Mathf.Sin(a) * 12f);
            float ang = 10f + Mathf.Sin(a) * 18f;
            var baseM = GUI.matrix;
            Rotate(baseM, ang, tip);
            Tex(new Rect(tip.x - 35f, tip.y - 150f, 170f, 170f), Pic("sandok"));
            GUI.matrix = baseM;
            Bubbles(s, cx, t, 3);
            Steam(s, cx, s.yMax - 140f, t, 3);
        }

        // ---- boil / simmer: bubbles and steam ----------------------------------------------------------------
        void DrawBoil(Rect s, float t, float bounce)
        {
            float cx = s.center.x;
            float wob = bounce * Mathf.Sin(t * 40f) * 3f;
            Tex(new Rect(cx - 140f + wob, s.yMax - 210f, 280f, 280f), Pic("kaldero"));
            Bubbles(s, cx, t, 7);
            Steam(s, cx, s.yMax - 140f, t, 6);
        }

        // ---- add / pour / sprinkle: the ingredient drops into the pot ---------------------------------------
        void DrawDrop(Rect s, float t, float bounce, string ingredient, bool sprinkle)
        {
            float cx = s.center.x;
            Tex(new Rect(cx - 140f, s.yMax - 210f, 280f, 280f), Pic("kaldero"));
            float potTop = s.yMax - 118f;
            var tex = ingredient != null ? UiKit.IngredientPic(ingredient) : null;
            if (sprinkle)
            {
                if (tex != null) Tex(new Rect(cx + 40f, s.y + 2f, 70f, 70f), tex);   // the sugar jar, tipped
                for (int i = 0; i < 12; i++)
                {
                    float life = Mathf.Repeat(t * 1.6f + i / 12f, 1f);
                    Dot(new Vector2(cx + 45f - life * 40f + Rand(i, 3) * 20f, s.y + 60f + life * (potTop - s.y - 60f)), 6f,
                        new Color(1f, 1f, 1f, 1f - life * 0.6f));
                }
                return;
            }
            float ph = Mathf.Repeat(t * 0.9f, 1f);
            if (tex != null && ph < 0.8f)
            {
                float k = ph / 0.8f;
                float y = Mathf.Lerp(s.y - 10f, potTop - 40f, k * k);
                GUI.color = new Color(1f, 1f, 1f, k > 0.85f ? (1f - k) / 0.15f : 1f);
                Tex(new Rect(cx - 32f, y, 64f, 64f), tex);
                GUI.color = Color.white;
            }
            else
            {
                float k = (ph - 0.8f) / 0.2f;   // splash
                for (int i = 0; i < 6; i++)
                {
                    float dx = (i - 2.5f) * 14f * (1f + k), dy = -Mathf.Sin(k * Mathf.PI) * (14f + (i % 3) * 8f + bounce * 10f);
                    Dot(new Vector2(cx + dx, potTop - 6f + dy), 8f, new Color(0.62f, 0.45f, 0.3f, 1f - k));
                }
            }
            Bubbles(s, cx, t, 2);
        }

        void Bubbles(Rect s, float cx, float t, int n)
        {
            float surface = s.yMax - 112f;
            for (int i = 0; i < n; i++)
            {
                float life = Mathf.Repeat(t * 0.9f + i * 0.29f, 1f);
                int k = (int)(t * 0.9f + i * 0.29f);
                float px = cx - 70f + Rand(i, k) * 140f;
                Dot(new Vector2(px, surface + 6f - life * 8f), 6f + life * 10f, new Color(0.55f, 0.36f, 0.22f, 1f - life));
            }
        }

        void Steam(Rect s, float cx, float fromY, float t, int n)
        {
            for (int i = 0; i < n; i++)
            {
                float life = Mathf.Repeat(t * 0.5f + i / (float)n, 1f);
                float px = cx - 50f + i * (100f / Mathf.Max(1, n - 1)) + Mathf.Sin(t * 2f + i) * 8f;
                float py = fromY - life * 70f;
                if (py < s.y + 8f) continue;
                Dot(new Vector2(px, py), 14f + life * 14f, new Color(1f, 1f, 1f, 0.55f * (1f - life)));
            }
        }
    }
}
