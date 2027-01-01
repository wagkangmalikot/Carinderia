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
        public enum Action { Chop, Fry, Stir, Boil, Add, Sprinkle, Heat, Brown, Pour, Wrap, Skewer }

        static readonly Dictionary<string, Texture2D> pics = new Dictionary<string, Texture2D>();
        static Texture2D Pic(string name)
        {
            if (!pics.TryGetValue(name, out var t)) { t = Resources.Load<Texture2D>("CarinderiaUI/cook_" + name); pics[name] = t; }
            return t;
        }

        // Liquids and pastes can't be chopped or shown dropping as a piece.
        static readonly HashSet<string> Liquids = new HashSet<string>
            { "toyo", "suka", "mantika", "tomato_sauce", "sampalok", "bagoong", "lechon_sauce", "asukal", "mani", "lumpia_wrapper", "gata" };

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
            var cur = Cur;
            if (cur != null && !string.IsNullOrEmpty(cur.ing) && cur.ing != "tubig")
            {   // the step says which ingredient it's about
                string named = cur.ing.Split('|')[0];
                if (!solidOnly || !Liquids.Contains(named)) return named;
            }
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

        void DrawStage(Rect s, CookStep st)
        {
            string stepText = st != null ? st.Text : null;
            GUI.Box(s, GUIContent.none, UiKit.Slice(UiKit.Paper, 22f, 22, UiKit.CardEdge, 3f));
            if (st == null)
            {   // done: the finished dish
                var dish = UiKit.DishPic(recipe.id);
                if (dish != null) GUI.DrawTexture(new Rect(s.center.x - 80f, s.y + 5f, 160f, 160f), dish, ScaleMode.ScaleToFit);
                return;
            }
            var act = st.act;
            // The knife, kawali, sandok and sprinkle move with YOUR hand (manualT advances as you swipe / shake / stir);
            // boiling and dropping in keep their own clock.
            float t = act == Action.Boil ? Time.unscaledTime : manualT;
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
                case Action.Heat: DrawHeat(s, Time.unscaledTime); break;
                case Action.Brown: DrawBrown(s, t + Time.unscaledTime * 0.3f, stepText); break;
                case Action.Pour: DrawPour(s, Time.unscaledTime); break;
                case Action.Wrap: DrawWrap(s, t); break;
                case Action.Skewer: DrawSkewer(s, t); break;
                case Action.Add: DrawPotIdle(s, Time.unscaledTime); break;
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

        // ---- chop: the ingredient lies on the sangkalan and each cut takes a slice off it ----------------------
        Rect BoardRect(Rect s) => new Rect(s.center.x - Mathf.Min(230f, s.width / 2f - 20f), s.yMax - 130f, Mathf.Min(460f, s.width - 40f), 100f);

        void DrawChop(Rect s, float t, float bounce, string text)
        {
            var B = BoardRect(s);
            // the sangkalan: a thick wooden board with grain
            GUI.Box(new Rect(B.x + 6f, B.y + 14f, B.width, B.height), GUIContent.none, UiKit.Slice(new Color(0f, 0f, 0f, 0.18f), 20f, 20));
            GUI.Box(new Rect(B.x, B.y + 12f, B.width, B.height), GUIContent.none, UiKit.Slice(new Color(0.55f, 0.36f, 0.2f), 20f, 20));
            GUI.Box(B, GUIContent.none, UiKit.Slice(new Color(0.82f, 0.62f, 0.4f), 20f, 20, new Color(0.62f, 0.43f, 0.25f), 2f));
            for (int i = 1; i < 5; i++)
                GUI.Box(new Rect(B.x + 24f, B.y + i * B.height / 5f, B.width - 48f, 2f), GUIContent.none, UiKit.Slice(new Color(0.7f, 0.5f, 0.3f, 0.5f), 1f, 1));

            if (chopItems.Count == 0) return;
            int per = CutsPerItem, total = chopItems.Count * per;
            int idx = Mathf.Min(chopCuts / per, chopItems.Count - 1);
            bool allDone = chopCuts >= total;
            int cutsOn = allDone ? per : chopCuts - idx * per;

            // the bowl at the right end: finished ingredients, chopped
            var bowl = new Rect(B.xMax - 110f, B.y - 40f, 100f, 70f);
            GUI.Box(new Rect(bowl.x, bowl.y + 26f, bowl.width, 44f), GUIContent.none, UiKit.Slice(new Color(0.9f, 0.92f, 0.95f), 22f, 22, new Color(0.7f, 0.72f, 0.78f), 2f));
            int finished = allDone ? chopItems.Count : idx;
            for (int i = 0; i < finished; i++)
            {
                var ft = UiKit.IngredientPic(chopItems[i]);
                for (int k = 0; k < 3 && ft != null; k++)
                    GUI.DrawTextureWithTexCoords(new Rect(bowl.x + 14f + k * 24f + i * 6f, bowl.y + 16f - i * 8f, 24f, 24f), ft, new Rect(0.2f + k * 0.25f, 0.2f, 0.22f, 0.6f));
            }
            if (allDone) return;

            // the one being chopped: what's left of it, and the slices already cut
            var tex = UiKit.IngredientPic(chopItems[idx]);
            if (tex == null) return;
            float aspect = tex.width / (float)Mathf.Max(1, tex.height);
            float ih = 100f, iw = Mathf.Min(170f, ih * aspect);
            var item = new Rect(B.x + 40f, B.y - ih * 0.4f, iw, ih);
            float cutFrac = cutsOn / (float)per * 0.85f;   // each cut takes the next slice off the right end
            float left = 1f - cutFrac;
            GUI.BeginGroup(new Rect(item.x, item.y, item.width * left, item.height));
            GUI.DrawTexture(new Rect(0f, 0f, item.width, item.height), tex, ScaleMode.StretchToFill);
            GUI.EndGroup();
            float cutX = item.x + item.width * left;
            var baseM = GUI.matrix;
            float sliceW = item.width * 0.85f / per;
            for (int k = 0; k < cutsOn; k++)
            {   // slices fall over to the right of the cut, each a strip of the ingredient
                float u0 = 1f - (k + 1) * 0.85f / per;
                var sr = new Rect(cutX + 16f + (cutsOn - 1 - k) * (sliceW + 8f), item.y + 18f, sliceW, item.height * 0.8f);
                Rotate(baseM, 12f + Rand(k, idx) * 14f, sr.center);
                GUI.DrawTextureWithTexCoords(sr, tex, new Rect(u0, 0f, 0.85f / per, 1f));
                GUI.matrix = baseM;
            }
            if (chopCuts == 0 && idx == 0)   // just washed: water drops
                for (int i = 0; i < 5; i++) Dot(new Vector2(item.x + 20f + i * (item.width - 40f) / 4f, item.y + 20f + Rand(i, 4) * 50f), 8f, new Color(0.6f, 0.8f, 1f, 0.8f));

            // the knife: comes down right on the cut line after each stroke, then lifts again
            float since = Time.unscaledTime - lastCutAt;
            float lift = Mathf.Clamp01(since * 5f) * 30f + (dragging ? 0f : Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f)) * 6f);
            float kx = cutX - 6f;
            var pivot = new Vector2(kx, item.y - 4f - lift);
            Rotate(baseM, -6f - Mathf.Clamp01(since * 5f) * 10f, pivot);
            Tex(new Rect(pivot.x - 84f, pivot.y - 75f, 130f, 130f), Pic("knife"));
            GUI.matrix = baseM;
            if (since < 0.12f) Dot(new Vector2(cutX, item.yMax - 6f), 12f, new Color(1f, 1f, 1f, 0.9f));   // "tak!"
            var nm = GameDatabase.GetIngredient(chopItems[idx]);
            if (nm != null)
                GUI.Label(new Rect(B.x, B.yMax + 2f, B.width, 24f), Lang.T("Hinihiwa: ", "Chopping: ") + nm.Name + "  (" + (idx + 1) + "/" + chopItems.Count + ")",
                          UiKit.Label(16, UiKit.Brown, TextAnchor.MiddleCenter, true));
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

        // ---- heat: the empty kawali, oil starting to shimmer as the flame stays high ----------------------------
        void DrawHeat(Rect s, float t)
        {
            float cx = s.center.x, panY = s.yMax - 170f;
            Tex(new Rect(cx - 140f, panY, 280f, 280f), Pic("kawali"));
            float hot = Mathf.Clamp01(progress);
            for (int i = 0; i < 4 + (int)(hot * 10f); i++)   // the oil: little ripples, then pops
            {
                float life = Mathf.Repeat(t * (1.5f + hot * 3f) + i * 0.23f, 1f);
                int k = (int)(t * (1.5f + hot * 3f) + i * 0.23f);
                Dot(new Vector2(cx - 90f + Rand(i, k) * 180f, s.yMax - 78f - life * hot * 22f), 4f + hot * 5f, new Color(1f, 0.85f, 0.35f, (1f - life) * (0.35f + hot)));
            }
            if (hot > 0.6f) Steam(s, cx, s.yMax - 100f, t, 3);
        }

        // ---- brown: food in the kawali turning from raw to golden (and black if you wait too long) -------------
        void DrawBrown(Rect s, float t, string text)
        {
            float cx = s.center.x + Mathf.Sin(manualT * 13f) * 6f;
            Tex(new Rect(cx - 140f, s.yMax - 170f, 280f, 280f), Pic("kawali"));
            string food = IngredientFor(text, true);
            var tex = food != null ? UiKit.IngredientPic(food) : null;
            float dn = doneness;
            Color tint = dn < 0.7f ? Color.Lerp(Color.white, new Color(0.95f, 0.72f, 0.38f), dn / 0.7f)
                                   : Color.Lerp(new Color(0.95f, 0.72f, 0.38f), new Color(0.22f, 0.14f, 0.1f), (dn - 0.7f) / 0.3f);
            var old = GUI.color;
            GUI.color = tint;
            for (int i = 0; i < 4 && tex != null; i++)
            {
                float hop = Mathf.Abs(Mathf.Sin(manualT * 6f + i * 1.7f)) * 18f;
                Tex(new Rect(cx - 95f + i * 48f, s.yMax - 100f - hop, 54f, 54f), tex);
            }
            GUI.color = old;
            for (int i = 0; i < 6; i++)   // sizzling oil
            {
                int k = (int)(t * 6f + i * 0.37f);
                float life = Mathf.Repeat(t * 6f + i * 0.37f, 1f);
                Dot(new Vector2(cx - 100f + Rand(i, k) * 200f, s.yMax - 70f - life * 36f), 6f, new Color(1f, 0.85f, 0.35f, 1f - life));
            }
            if (Cur != null && dn > Cur.hi)   // smoke: it's burning
                for (int i = 0; i < 6; i++)
                {
                    float life = Mathf.Repeat(t * 0.6f + i / 6f, 1f);
                    Dot(new Vector2(cx - 60f + i * 24f + Mathf.Sin(t * 2f + i) * 10f, s.yMax - 110f - life * 90f), 18f + life * 22f, new Color(0.3f, 0.3f, 0.3f, 0.6f * (1f - life)));
                }
            else Steam(s, cx, s.yMax - 110f, t, 3);
        }

        // ---- pour: the bottle tips over the pot, a stream while you hold ---------------------------------------
        void DrawPour(Rect s, float t)
        {
            float cx = s.center.x - 30f;
            Tex(new Rect(cx - 140f, s.yMax - 210f, 280f, 280f), Pic("kaldero"));
            string id = MainIng;
            var col = PourColor(id);
            var bottle = new Rect(cx + 40f, s.y + 18f, 64f, 110f);
            var baseM = GUI.matrix;
            Rotate(baseM, pouring ? -115f : -35f, bottle.center);
            GUI.Box(bottle, GUIContent.none, UiKit.Slice(id == "tubig" ? new Color(0.7f, 0.85f, 1f, 0.9f) : col, 16f, 16, new Color(1f, 1f, 1f, 0.7f), 3f));
            var tex = id != null && id != "tubig" ? UiKit.IngredientPic(id) : null;
            if (tex != null) GUI.DrawTexture(new Rect(bottle.x + 8f, bottle.y + 30f, 48f, 48f), tex, ScaleMode.ScaleToFit);
            GUI.matrix = baseM;
            if (pouring)
            {
                float top = s.y + 70f, bottom = s.yMax - 120f;
                for (int i = 0; i < 10; i++)
                {
                    float k = Mathf.Repeat(t * 3f + i / 10f, 1f);
                    Dot(new Vector2(cx + 18f + Mathf.Sin(t * 20f + i) * 2f, Mathf.Lerp(top, bottom, k)), 12f, col);
                }
            }
            Bubbles(s, cx, t, 2 + (int)(pourLevel * 4f));
        }

        // ---- add: the pot waits; the bowls (drawn over this) hold the ingredients ------------------------------
        void DrawPotIdle(Rect s, float t)
        {
            float cx = s.center.x;
            Tex(new Rect(cx - 140f, s.yMax - 210f, 280f, 280f), Pic("kaldero"));
            Bubbles(s, cx, t, 3);
            Steam(s, cx, s.yMax - 140f, t, 2);
        }

        // ---- wrap: the lumpia wrapper rolls up around the saba ------------------------------------------------
        void DrawWrap(Rect s, float t)
        {
            float cx = s.center.x;
            Tex(new Rect(cx - 150f, s.yMax - 200f, 300f, 300f), Pic("board"));
            float roll = Mathf.Clamp01(progress);
            var wrapTex = UiKit.IngredientPic("lumpia_wrapper");
            var saba = UiKit.IngredientPic("saba");
            float h = Mathf.Lerp(120f, 40f, roll);
            var w = new Rect(cx - 70f, s.yMax - 90f - h, 140f, h);
            GUI.Box(w, GUIContent.none, UiKit.Slice(new Color(0.98f, 0.93f, 0.78f), 10f, 10, new Color(0.85f, 0.75f, 0.55f), 2f));
            if (wrapTex != null && roll < 0.2f) Tex(new Rect(cx - 40f, w.y + 4f, 80f, 60f), wrapTex);
            if (saba != null) Tex(new Rect(cx - 55f, s.yMax - 90f - 44f, 110f, 44f), saba);
        }

        // ---- skewer: the stick goes through the saba, one by one ----------------------------------------------
        void DrawSkewer(Rect s, float t)
        {
            float cx = s.center.x;
            Tex(new Rect(cx - 150f, s.yMax - 200f, 300f, 300f), Pic("board"));
            var saba = UiKit.IngredientPic("saba");
            int on = Mathf.Clamp((int)(progress * 4f), 0, 4);
            var old = GUI.color;
            GUI.color = new Color(0.95f, 0.72f, 0.38f);   // caramelized
            for (int i = 0; i < 3 && saba != null; i++) Tex(new Rect(cx - 110f + i * 70f, s.yMax - 140f, 64f, 44f), saba);
            GUI.color = old;
            float stickX = cx - 160f + on * 70f + Mathf.Repeat(manualT, 1f) * 10f;
            GUI.Box(new Rect(cx - 170f, s.yMax - 122f, stickX - (cx - 170f) + 40f, 6f), GUIContent.none, UiKit.Slice(new Color(0.85f, 0.7f, 0.45f), 3f, 3));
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
