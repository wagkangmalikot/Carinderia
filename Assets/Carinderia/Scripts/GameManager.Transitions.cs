using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Little bits of show:
    ///  - The title screen comes in: the logo drops and bounces, the buttons slide up one by one, and dishes float
    ///    up behind it like steam.
    ///  - Going to the next day: the screen goes to night (moon and stars, "Pahinga muna..."), the day number flips,
    ///    the sun comes up ("Magandang umaga!"), and the new morning fades in. The day actually starts while it's dark.
    /// </summary>
    public partial class GameManager
    {
        // ------------------------------------------------------------------ title screen intro
        float menuShownAt = -10f;
        static readonly string[] MenuFloatDishes = { "adobo", "sinigang", "menudo", "pinakbet", "tinola", "bicolexpress", "tortangtalong", "caldereta", "pancit", "bananacue", "turon", "lechonkawali", "karekare" };

        static float EaseOutBack(float k) { const float c = 1.7f; k -= 1f; return 1f + (c + 1f) * k * k * k + c * k * k; }
        static float EaseOut(float k) => 1f - (1f - k) * (1f - k);

        /// <summary>How far a menu row is into its slide-in (0..1), row i coming in a little after row i-1.</summary>
        float MenuIn(int i) => Mathf.Clamp01((Time.unscaledTime - menuShownAt - 0.55f - i * 0.12f) / 0.35f);

        /// <summary>A menu button's rect while it slides up and fades in; sets GUI.color (call MenuInEnd after).</summary>
        Rect MenuRow(Rect r, int i)
        {
            float k = MenuIn(i);
            var c = GUI.color; c.a = k; GUI.color = c;
            return new Rect(r.x, r.y + (1f - EaseOut(k)) * 60f, r.width, r.height);
        }
        static void MenuInEnd() { var c = GUI.color; c.a = 1f; GUI.color = c; }

        /// <summary>Logo position: drops in with a bounce, then bobs gently.</summary>
        Rect MenuLogoRect(Rect r)
        {
            float t = Time.unscaledTime - menuShownAt;
            float k = Mathf.Clamp01(t / 0.8f);
            float drop = (1f - EaseOutBack(k)) * -(r.yMax + 40f);
            float bob = k >= 1f ? Mathf.Sin(t * 1.6f) * 6f : 0f;
            float s = k >= 1f ? 1f + Mathf.Sin(t * 1.6f + 1f) * 0.012f : 1f;
            var c = r.center;
            return new Rect(c.x - r.width * s / 2f, c.y - r.height * s / 2f + drop + bob, r.width * s, r.height * s);
        }

        /// <summary>Dishes drifting up behind the menu, like steam off the pots.</summary>
        void DrawMenuFloaters(float w)
        {
            float t = Time.unscaledTime - menuShownAt;
            float appear = Mathf.Clamp01((t - 0.3f) / 1f);
            for (int i = 0; i < 9; i++)
            {
                var tex = UiKit.DishPic(MenuFloatDishes[i % MenuFloatDishes.Length]);
                if (tex == null) continue;
                float speed = 0.05f + (i % 3) * 0.02f;
                float life = Mathf.Repeat(t * speed + i * 0.137f, 1f);
                float x = Mathf.Repeat(i * 0.29f + 0.05f, 1f) * (w - 160f) + 40f + Mathf.Sin(t * 0.7f + i) * 30f;
                float y = VirtualHeight + 40f - life * (VirtualHeight + 220f);
                float size = 90f + (i % 4) * 22f;
                float a = appear * 0.55f * Mathf.Sin(life * Mathf.PI);
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, a);
                var m = GUI.matrix;
                var pivot = new Vector3(x + size / 2f, y + size / 2f, 0f);
                GUI.matrix = m * Matrix4x4.Translate(pivot) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.8f + i) * 12f)) * Matrix4x4.Translate(-pivot);
                GUI.DrawTexture(new Rect(x, y, size, size), tex, ScaleMode.ScaleToFit);
                GUI.matrix = m;
                GUI.color = old;
            }
        }

        // ------------------------------------------------------------------ next day: night, then sunrise
        const float DayTransSeconds = 3.4f, DayTransActAt = 0.65f;
        float dayTransAt = -10f;
        int dayTransFrom, dayTransTo;
        bool dayTransActed;
        System.Action dayTransAction;
        public bool DayTransitionActive => Time.unscaledTime - dayTransAt < DayTransSeconds;

        /// <summary>The "Next day" button: the day starts behind the night-to-morning animation.</summary>
        void BeginNextDay()
        {
            if (DayTransitionActive) return;
            PlayDayTransition(Data.day - 1, Data.day, StartDay);   // Data.day is already the new day after closing
        }

        public void PlayDayTransition(int from, int to, System.Action atNight)
        {
            dayTransAt = Time.unscaledTime;
            dayTransFrom = from;
            dayTransTo = to;
            dayTransActed = false;
            dayTransAction = atNight;
            Sfx.Play("day_end", 0.6f);
        }

        /// <summary>Drawn last, over everything. Runs the day change once the screen is fully dark.</summary>
        void DrawDayTransition(float w)
        {
            float t = Time.unscaledTime - dayTransAt;
            if (t >= DayTransSeconds) return;
            if (!dayTransActed && t >= DayTransActAt)
            {
                dayTransActed = true;
                dayTransAction?.Invoke();
            }
            var e = Event.current;
            if (e.isMouse || e.type == EventType.ScrollWheel) e.Use();   // nothing underneath takes taps meanwhile

            float h = VirtualHeight;
            float fadeIn = Mathf.Clamp01(t / DayTransActAt);
            float fadeOut = Mathf.Clamp01((DayTransSeconds - t) / 0.7f);
            float cover = Mathf.Min(fadeIn, fadeOut);
            float dawn = Mathf.Clamp01((t - 1.7f) / 0.9f);   // night -> morning
            var old = GUI.color;

            // sky: deep night blue warming to a sunrise orange
            Color night = new Color(0.08f, 0.1f, 0.24f), morning = new Color(0.98f, 0.7f, 0.42f);
            GUI.color = new Color(1f, 1f, 1f, cover);
            GUI.DrawTexture(new Rect(-2000f, -2000f, 6000f, 6000f), Solid(Color.Lerp(night, morning, dawn)));
            // a lighter band near the bottom at dawn (the horizon glow)
            if (dawn > 0f)
            {
                GUI.color = new Color(1f, 0.9f, 0.6f, cover * dawn * 0.7f);
                GUI.DrawTexture(new Rect(-2000f, h * 0.62f, 6000f, h), Solid(Color.white));
            }

            // stars, twinkling, fading as the sun comes up
            for (int i = 0; i < 40; i++)
            {
                float sx = Mathf.Repeat(i * 0.6180339f, 1f) * w;
                float sy = Mathf.Repeat(i * 0.4142f + 0.1f, 1f) * h * 0.6f;
                float tw = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (2f + i % 5) + i);
                float sz = 3f + (i % 3) * 2f;
                Circle(new Vector2(sx, sy), sz, new Color(1f, 1f, 0.9f, cover * (1f - dawn) * (0.4f + 0.6f * tw)));
            }

            // the moon goes down, the sun comes up
            float moonK = Mathf.Clamp01(t / 1.8f);
            Vector2 moon = new Vector2(w * 0.72f, Mathf.Lerp(h * 0.42f, h * 0.18f, EaseOut(Mathf.Clamp01(t / 0.9f))) + Mathf.Max(0f, t - 1.4f) * 260f);
            Circle(moon, 120f, new Color(1f, 0.97f, 0.82f, cover * (1f - dawn)));
            Circle(moon + new Vector2(28f, -18f), 104f, new Color(Color.Lerp(night, morning, dawn).r, Color.Lerp(night, morning, dawn).g, Color.Lerp(night, morning, dawn).b, cover * (1f - dawn)));   // crescent
            if (dawn > 0f)
            {
                Vector2 sun = new Vector2(w * 0.5f, Mathf.Lerp(h + 120f, h * 0.62f, EaseOut(dawn)));
                for (int g = 3; g >= 1; g--) Circle(sun, 170f + g * 60f, new Color(1f, 0.85f, 0.4f, cover * 0.12f * g));
                Circle(sun, 170f, new Color(1f, 0.78f, 0.25f, cover));
            }

            // words: "Pahinga muna..." at night; the day number flips; "Magandang umaga!" at dawn
            float flip = Mathf.Clamp01((t - 1.05f) / 0.4f);
            string nightLine = Lang.T("Gabi na... pahinga muna", "Night time... rest a bit");
            string dawnLine = Lang.T("Magandang umaga!", "Good morning!") + (TodayEvent != DayEvent.None && dayTransActed ? "  " + EventName(TodayEvent) : "");
            GUI.color = new Color(1f, 1f, 1f, cover);
            GUI.Label(new Rect(0f, h * 0.28f, w, 50f), dawn > 0.3f ? dawnLine : nightLine,
                      UiKit.Label(34, dawn > 0.3f ? new Color(0.45f, 0.22f, 0.08f) : new Color(0.85f, 0.88f, 1f), TextAnchor.MiddleCenter, true));
            string dayText = Lang.T("Araw ", "Day ") + (flip < 0.5f ? dayTransFrom : dayTransTo);
            float sy2 = Mathf.Abs(Mathf.Cos(flip * Mathf.PI));          // squash to nothing, then grow back: a flip
            float pop = flip >= 1f ? 1f + 0.08f * Mathf.Max(0f, 1f - (t - 1.45f) * 3f) : 1f;
            var m = GUI.matrix;
            var pivot = new Vector3(w / 2f, h * 0.42f, 0f);
            GUI.matrix = m * Matrix4x4.Translate(pivot) * Matrix4x4.Scale(new Vector3(pop, Mathf.Max(0.02f, sy2) * pop, 1f)) * Matrix4x4.Translate(-pivot);
            GUI.Label(new Rect(0f, h * 0.42f - 60f, w, 120f), dayText,
                      UiKit.Label(96, dawn > 0.3f ? new Color(0.5f, 0.22f, 0.06f) : Color.white, TextAnchor.MiddleCenter, true));
            GUI.matrix = m;
            if (flip >= 1f && t < 1.5f && !dayTransPopPlayed) { dayTransPopPlayed = true; Sfx.Play("unlock", 0.6f); }
            if (dawn > 0f && !dayTransBellPlayed) { dayTransBellPlayed = true; Sfx.Play("bell", 0.5f); }
            if (t < 0.1f) { dayTransPopPlayed = false; dayTransBellPlayed = false; }
            GUI.color = old;
        }
        bool dayTransPopPlayed, dayTransBellPlayed;

        static readonly System.Collections.Generic.Dictionary<Color, Texture2D> solids = new System.Collections.Generic.Dictionary<Color, Texture2D>();
        static Texture2D Solid(Color c)
        {
            if (solids.TryGetValue(c, out var t) && t != null) return t;
            if (solids.Count > 64) solids.Clear();
            t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            solids[c] = t;
            return t;
        }

        static Texture2D circleTex;
        static void Circle(Vector2 c, float size, Color col)
        {
            if (circleTex == null)
            {
                const int n = 128;
                circleTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                        circleTex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * n / 4f)));
                    }
                circleTex.Apply();
            }
            var old = GUI.color;
            GUI.color = col;
            GUI.DrawTexture(new Rect(c.x - size / 2f, c.y - size / 2f, size, size), circleTex);
            GUI.color = old;
        }
    }
}
