using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// The game's cozy UI look: chunky rounded buttons with a white outline and a drop shadow,
    /// cream panels and pills, the Fredoka font and line icons. Button/panel images are drawn
    /// in code (any colour, no import settings); icons and the font come from Resources/CarinderiaUI.
    /// Sizes are in the virtual 720-px-tall GUI space used by GameManager.
    /// </summary>
    public static class UiKit
    {
        // ---- Palette ----------------------------------------------------------------------------
        public static readonly Color Brown = Hex(0x5A3A22);
        public static readonly Color Muted = Hex(0x9A6A4E);
        public static readonly Color Cream = Hex(0xFFF6E5);
        public static readonly Color Paper = Hex(0xFFF1DA);
        public static readonly Color Card = Hex(0xFFFDF6);
        public static readonly Color CardEdge = Hex(0xE7D6BA);
        public static readonly Color Green = Hex(0x6CC24A);
        public static readonly Color DarkGreen = Hex(0x3E9B3A);
        public static readonly Color Orange = Hex(0xFFA62B);
        public static readonly Color Red = Hex(0xE8584A);
        public static readonly Color Blue = Hex(0x4FA3E3);
        public static readonly Color Teal = Hex(0x3CC1B5);
        public static readonly Color Yellow = Hex(0xFFC93C);
        public static readonly Color Purple = Hex(0x9B7BE3);
        public static readonly Color Gray = Hex(0xB49A82);
        public static readonly Color Wood = Hex(0x7A4A2A);
        public static readonly Color Gold = Hex(0xD9A04A);
        public static readonly Color Pink = Hex(0xE86FA0);
        public static readonly Color YellowText = Hex(0x6A4210);
        static readonly Color White = Color.white;
        static readonly Color ShadowCol = new Color(0.27f, 0.16f, 0.08f, 0.35f);

        public static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        // ---- Fonts --------------------------------------------------------------------------------
        static Font semi, bold;
        static bool fontsTried;
        public static Font Semi { get { LoadFonts(); return semi; } }
        public static Font Bold { get { LoadFonts(); return bold; } }

        static void LoadFonts()
        {
            if (fontsTried) return;
            fontsTried = true;
            semi = Resources.Load<Font>("CarinderiaUI/Fredoka-SemiBold");
            bold = Resources.Load<Font>("CarinderiaUI/Fredoka-Bold") ?? semi;
        }

        // ---- Icons --------------------------------------------------------------------------------
        static readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();

        public static Texture2D Icon(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (!icons.TryGetValue(name, out var t))
            {
                t = Resources.Load<Texture2D>("CarinderiaUI/icon_" + name);
                icons[name] = t;
            }
            return t;
        }

        static readonly Dictionary<string, Texture2D> ingredientPics = new Dictionary<string, Texture2D>();

        /// <summary>Rendered 3D model of an ingredient (Tools/Blender/build_ingredients.py), or null.</summary>
        static readonly Dictionary<string, Texture2D> dishPics = new Dictionary<string, Texture2D>();
        /// <summary>Picture of a cooked dish (Resources/CarinderiaUI/dish_&lt;id&gt;.png, from Tools/Blender/build_dishes.py).</summary>
        public static Texture2D DishPic(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (!dishPics.TryGetValue(id, out var t)) { t = Resources.Load<Texture2D>("CarinderiaUI/dish_" + id); dishPics[id] = t; }
            return t;
        }

        public static Texture2D IngredientPic(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (!ingredientPics.TryGetValue(id, out var t))
            {
                t = Resources.Load<Texture2D>("CarinderiaUI/ing_" + id);
                ingredientPics[id] = t;
            }
            return t;
        }

        /// <summary>Draws a white line icon tinted with the given colour (or a coloured icon as is).</summary>
        public static void DrawIcon(Rect r, string name, Color? tint = null)
        {
            var tex = Icon(name);
            if (tex == null) return;
            var old = GUI.color;
            if (tint.HasValue) GUI.color = new Color(tint.Value.r, tint.Value.g, tint.Value.b, tint.Value.a * old.a);
            GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit, true);
            GUI.color = old;
        }

        // ---- Rounded-rect textures ---------------------------------------------------------------
        const int TexSize = 128;
        static readonly Dictionary<string, Texture2D> texCache = new Dictionary<string, Texture2D>();

        /// <summary>
        /// A rounded rectangle with an optional outline and a drop shadow below it, drawn with a
        /// signed-distance function so the edges are smooth. pressed = shadow mostly gone, body lowered.
        /// </summary>
        static Texture2D RoundTex(Color fill, Color outline, float radius, float outlineW, float shadow, Color shadowCol, bool pressed = false)
        {
            string key = ColorUtility.ToHtmlStringRGBA(fill) + ColorUtility.ToHtmlStringRGBA(outline) + radius + "_" + outlineW + "_" + shadow + "_" + pressed;
            if (texCache.TryGetValue(key, out var cached) && cached != null) return cached;

            int n = TexSize;
            var px = new Color32[n * n];
            float bodyShift = pressed ? shadow * 0.7f : 0f;          // pressed: body moves down
            float sh = pressed ? shadow * 0.3f : shadow;
            // Body occupies y in [shadow, n] (texture y grows upward), shadow is the body moved down by sh.
            float bx0 = 1f, bx1 = n - 1f, by0 = shadow + 1f - bodyShift, by1 = n - 1f - bodyShift;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float dS = Sdf(fx, fy + sh, bx0, by0, bx1, by1, radius);
                    float dB = Sdf(fx, fy, bx0, by0, bx1, by1, radius);
                    float dI = Sdf(fx, fy, bx0 + outlineW, by0 + outlineW, bx1 - outlineW, by1 - outlineW, Mathf.Max(1f, radius - outlineW));
                    Color c = new Color(0, 0, 0, 0);
                    c = Over(c, shadowCol, Cov(dS) * (sh > 0.01f ? 1f : 0f));
                    c = Over(c, outline, Cov(dB));
                    c = Over(c, fill, Cov(dI));
                    px[y * n + x] = c;
                }
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "UiKit " + key };
            tex.SetPixels32(px);
            tex.Apply();
            texCache[key] = tex;
            return tex;
        }

        static float Sdf(float px, float py, float x0, float y0, float x1, float y1, float r)
        {
            float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f;
            float hx = (x1 - x0) * 0.5f - r, hy = (y1 - y0) * 0.5f - r;
            float qx = Mathf.Abs(px - cx) - hx, qy = Mathf.Abs(py - cy) - hy;
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        static float Cov(float d) => Mathf.Clamp01(0.5f - d);

        static Color Over(Color under, Color top, float cov)
        {
            float a = top.a * cov;
            float outA = a + under.a * (1f - a);
            if (outA <= 0.0001f) return new Color(0, 0, 0, 0);
            Color c = (top * a + under * under.a * (1f - a)) / outA;
            c.a = outA;
            return c;
        }

        static Color Lighter(Color c, float k) => Color.Lerp(c, Color.white, k);

        // ---- Styles ---------------------------------------------------------------------------------
        // Buttons: radius 26, white outline 5, shadow 7 -> 9-slice borders keep the corners crisp.
        const float BtnRadius = 26f, BtnOutline = 5f, BtnShadow = 7f;
        static readonly Dictionary<string, GUIStyle> styles = new Dictionary<string, GUIStyle>();

        /// <summary>A chunky button in any colour. Text is white unless the fill is light.</summary>
        public static GUIStyle Button(Color fill, int fontSize = 22, Color? text = null)
        {
            string key = "btn" + ColorUtility.ToHtmlStringRGB(fill) + fontSize + (text.HasValue ? ColorUtility.ToHtmlStringRGB(text.Value) : "");
            if (styles.TryGetValue(key, out var st)) return st;
            Color tc = text ?? (Luma(fill) > 0.72f ? Brown : White);
            st = new GUIStyle(GUI.skin.button)
            {
                font = Bold,
                fontSize = fontSize,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                border = new RectOffset(30, 30, 30, 37),
                padding = new RectOffset(12, 12, 6, 6 + (int)BtnShadow),
                margin = new RectOffset(0, 0, 0, 0),
            };
            st.normal.background = RoundTex(fill, White, BtnRadius, BtnOutline, BtnShadow, ShadowCol);
            st.hover.background = RoundTex(Lighter(fill, 0.08f), White, BtnRadius, BtnOutline, BtnShadow, ShadowCol);
            st.active.background = RoundTex(Color.Lerp(fill, Color.black, 0.06f), White, BtnRadius, BtnOutline, BtnShadow, ShadowCol, true);
            st.onNormal.background = st.normal.background;
            st.onHover.background = st.hover.background;
            st.onActive.background = st.active.background;
            st.normal.textColor = st.hover.textColor = st.active.textColor = st.onNormal.textColor = st.onHover.textColor = st.onActive.textColor = tc;
            styles[key] = st;
            return st;
        }

        /// <summary>Same look as Button for short buttons (under ~66 px): smaller corners, outline and shadow, so the
        /// 9-slice borders don't overlap and break the shape.</summary>
        public static GUIStyle ButtonSmall(Color fill, int fontSize = 18, Color? text = null)
        {
            string key = "btns" + ColorUtility.ToHtmlStringRGB(fill) + fontSize + (text.HasValue ? ColorUtility.ToHtmlStringRGB(text.Value) : "");
            if (styles.TryGetValue(key, out var st)) return st;
            Color tc = text ?? (Luma(fill) > 0.72f ? Brown : White);
            const float r = 14f, o = 3f, sh = 4f;
            st = new GUIStyle(GUI.skin.button)
            {
                font = Bold,
                fontSize = fontSize,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                border = new RectOffset(17, 17, 17, 21),
                padding = new RectOffset(8, 8, 3, 3 + (int)sh),
                margin = new RectOffset(0, 0, 0, 0),
            };
            st.normal.background = RoundTex(fill, White, r, o, sh, ShadowCol);
            st.hover.background = RoundTex(Lighter(fill, 0.08f), White, r, o, sh, ShadowCol);
            st.active.background = RoundTex(Color.Lerp(fill, Color.black, 0.06f), White, r, o, sh, ShadowCol, true);
            st.onNormal.background = st.normal.background;
            st.onHover.background = st.hover.background;
            st.onActive.background = st.active.background;
            st.normal.textColor = st.hover.textColor = st.active.textColor = st.onNormal.textColor = st.onHover.textColor = st.onActive.textColor = tc;
            styles[key] = st;
            return st;
        }

        /// <summary>Picks Button or ButtonSmall from the button's height.</summary>
        public static GUIStyle ButtonFor(Rect r, Color fill, int fontSize = 22) => ButtonH(r.height, fill, fontSize);
        public static GUIStyle ButtonH(float height, Color fill, int fontSize = 22) => height < 66f ? ButtonSmall(fill, Mathf.Min(fontSize, 20)) : Button(fill, fontSize);

        /// <summary>A tiny count or "new" tag (too short for a button's corners).</summary>
        public static void Tag(Rect r, string text, Color fill, int fontSize = 14)
        {
            GUI.Box(r, GUIContent.none, Slice(fill, r.height / 2f - 1f, Mathf.FloorToInt(r.height / 2f) - 1));
            GUI.Label(r, text, Label(fontSize, Color.white, TextAnchor.MiddleCenter, true));
        }

        static float Luma(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;

        /// <summary>Cream pill (top bar counters, holding / earnings).</summary>
        public static GUIStyle Pill => Cached("pill", () => Box(Cream, White, 26f, 5f, 5f, new RectOffset(28, 28, 28, 33), 20, TextAnchor.MiddleLeft, Brown, new RectOffset(16, 16, 4, 9)));

        /// <summary>Big cream panel for popups.</summary>
        public static GUIStyle Panel => Cached("panel", () => Box(Paper, White, 40f, 7f, 10f, new RectOffset(44, 44, 44, 54), 22, TextAnchor.UpperLeft, Brown, new RectOffset(24, 24, 18, 24)));

        /// <summary>Small card: list rows, speech bubbles, world labels.</summary>
        public static GUIStyle CardBox => Cached("card", () =>
        {
            var s = Box(Card, Card, 14f, 0f, 4f, new RectOffset(16, 16, 16, 19), 18, TextAnchor.MiddleCenter, Brown, new RectOffset(8, 8, 4, 8));
            s.normal.background = RoundTex(Card, Card, 14f, 0f, 4f, CardEdge);
            return s;
        });

        /// <summary>Dark translucent strip for messages/hints.</summary>
        public static GUIStyle Message => Cached("msg", () =>
        {
            var s = Box(new Color(0.35f, 0.23f, 0.13f, 0.86f), new Color(0.35f, 0.23f, 0.13f, 0.86f), 22f, 0f, 0f, new RectOffset(24, 24, 24, 24), 21, TextAnchor.MiddleCenter, Cream, new RectOffset(18, 18, 4, 4));
            return s;
        });

        public static GUIStyle Label(int size, Color color, TextAnchor align = TextAnchor.UpperLeft, bool boldFont = false)
        {
            string key = "lbl" + size + ColorUtility.ToHtmlStringRGBA(color) + align + boldFont;
            if (styles.TryGetValue(key, out var st)) return st;
            st = new GUIStyle(GUI.skin.label) { font = boldFont ? Bold : Semi, fontSize = size, alignment = align, wordWrap = true, clipping = TextClipping.Clip };
            st.normal.textColor = st.hover.textColor = color;
            styles[key] = st;
            return st;
        }

        static GUIStyle Box(Color fill, Color outline, float radius, float outlineW, float shadow, RectOffset border, int fontSize, TextAnchor align, Color text, RectOffset padding)
        {
            var s = new GUIStyle(GUI.skin.box) { font = Semi, fontSize = fontSize, alignment = align, wordWrap = true, border = border, padding = padding };
            s.normal.background = RoundTex(fill, outline, radius, outlineW, shadow, ShadowCol);
            s.normal.textColor = text;
            return s;
        }

        static GUIStyle Cached(string key, System.Func<GUIStyle> make)
        {
            if (!styles.TryGetValue(key, out var s)) { s = make(); styles[key] = s; }
            return s;
        }

        /// <summary>A 9-sliced rounded fill (no text). border = corner size kept unstretched.</summary>
        public static GUIStyle Slice(Color fill, float radius, int border, Color? outline = null, float outlineW = 0f)
        {
            string key = "slice" + ColorUtility.ToHtmlStringRGBA(fill) + radius + border + (outline.HasValue ? ColorUtility.ToHtmlStringRGBA(outline.Value) : "") + outlineW;
            return Cached(key, () =>
            {
                var st = new GUIStyle(GUI.skin.box) { border = new RectOffset(border, border, border, border), padding = new RectOffset(0, 0, 0, 0) };
                st.normal.background = RoundTex(fill, outline ?? fill, radius, outlineW, 0f, ShadowCol);
                return st;
            });
        }

        /// <summary>Plain filled rounded bar (progress bars, patience).</summary>
        public static void Bar(Rect r, float fill, Color c)
        {
            GUI.Box(r, GUIContent.none, Slice(CardEdge, 4f, 5));
            if (fill <= 0f) return;
            var fr = new Rect(r.x, r.y, Mathf.Max(Mathf.Min(r.height, 10f), r.width * Mathf.Clamp01(fill)), r.height);
            GUI.Box(fr, GUIContent.none, Slice(c, 4f, 5));
        }

        // ---- Widgets ---------------------------------------------------------------------------------
        /// <summary>Icon-over-label square button (HUD). Returns true when tapped.</summary>
        public static bool IconButton(Rect r, string label, Color fill, string icon, string badge = null, Color? badgeColor = null,
                                      bool selected = false, int fontSize = 19)
        {
            var st = Button(fill, fontSize);
            if (selected)   // a brown ring around the chosen one
                GUI.Box(new Rect(r.x - 6f, r.y - 6f, r.width + 12f, r.height + 4f), GUIContent.none, Slice(Brown, BtnRadius + 4f, 32));
            bool hit = GUI.Button(r, GUIContent.none, st);
            Color tc = st.normal.textColor;
            float iconSize = Mathf.Min(r.height * 0.42f, 46f);
            bool hasLabel = !string.IsNullOrEmpty(label);
            float top = r.y + (hasLabel ? r.height * 0.14f : (r.height - BtnShadow - iconSize) / 2f);
            DrawIcon(new Rect(r.center.x - iconSize / 2f, top, iconSize, iconSize), icon, tc);
            if (hasLabel)
                GUI.Label(new Rect(r.x + 4f, top + iconSize - 2f, r.width - 8f, r.height - iconSize - BtnShadow - r.height * 0.1f), label,
                          Label(fontSize, tc, TextAnchor.UpperCenter, true));
            if (!string.IsNullOrEmpty(badge)) Badge(r, badge, badgeColor ?? Red);
            return hit;
        }

        /// <summary>Round button with just an icon (pause, settings, close).</summary>
        public static bool RoundButton(Rect r, Color fill, string icon)
        {
            var st = Cached("round" + ColorUtility.ToHtmlStringRGB(fill), () =>
            {
                var s = new GUIStyle(GUI.skin.button) { border = new RectOffset(0, 0, 0, 0), padding = new RectOffset(0, 0, 0, 0) };
                s.normal.background = RoundTex(fill, White, 63f, 6f, 6f, ShadowCol);
                s.hover.background = RoundTex(Lighter(fill, 0.08f), White, 63f, 6f, 6f, ShadowCol);
                s.active.background = RoundTex(fill, White, 63f, 6f, 6f, ShadowCol, true);
                return s;
            });
            bool hit = GUI.Button(r, GUIContent.none, st);
            float s2 = r.width * 0.44f;
            DrawIcon(new Rect(r.center.x - s2 / 2f, r.center.y - s2 / 2f - 3f, s2, s2), icon, Luma(fill) > 0.72f ? Brown : White);
            return hit;
        }

        /// <summary>Small round counter badge on the top-right corner of a button.</summary>
        public static void Badge(Rect btn, string text, Color c)
        {
            var st = Cached("badge" + ColorUtility.ToHtmlStringRGB(c), () =>
            {
                var s = Box(c, White, 20f, 4f, 0f, new RectOffset(20, 20, 20, 20), 19, TextAnchor.MiddleCenter, Luma(c) > 0.72f ? YellowText : White, new RectOffset(6, 6, 0, 2));
                s.font = Bold;
                return s;
            });
            float w = Mathf.Max(40f, st.CalcSize(new GUIContent(text)).x + 4f);
            GUI.Box(new Rect(btn.xMax - w + 12f, btn.y - 14f, w, 40f), text, st);
        }

        /// <summary>
        /// Small status chip for the zoomed-out stall view: an icon and/or a short number in a coloured pill,
        /// sitting with its bottom centre on <paramref name="anchor"/>. Replaces the big text bubbles there.
        /// </summary>
        // ---- Finger drag scrolling for GUI scroll views (IMGUI only scrolls with the bar or a mouse wheel) ----
        static string dragKey;
        static Vector2 dragStart;
        static float dragStartScroll;
        static bool dragging;

        /// <summary>Call right before GUI.BeginScrollView. Dragging a finger anywhere inside the list scrolls it;
        /// a short tap still presses the buttons in the list (a real drag cancels the press).</summary>
        public static void DragScroll(Rect view, ref Vector2 scroll, float contentHeight, string key)
        {
            var e = Event.current;
            float max = Mathf.Max(0f, contentHeight - view.height);
            switch (e.type)
            {
                case EventType.MouseDown:
                    if (view.Contains(e.mousePosition))
                    {
                        dragKey = key; dragStart = e.mousePosition; dragStartScroll = scroll.y; dragging = false;
                    }
                    break;
                case EventType.MouseDrag:
                    if (dragKey != key) break;
                    float dy = e.mousePosition.y - dragStart.y;
                    if (!dragging && Mathf.Abs(dy) > 12f) { dragging = true; GUIUtility.hotControl = 0; }
                    if (dragging) { scroll.y = Mathf.Clamp(dragStartScroll - dy, 0f, max); e.Use(); }
                    break;
                case EventType.MouseUp:
                    if (dragKey != key) break;
                    if (dragging) e.Use();
                    dragKey = null; dragging = false;
                    break;
                case EventType.ScrollWheel:
                    if (view.Contains(e.mousePosition)) { scroll.y = Mathf.Clamp(scroll.y + e.delta.y * 24f, 0f, max); e.Use(); }
                    break;
            }
            scroll.y = Mathf.Clamp(scroll.y, 0f, max);
        }

        public static void Chip(Vector2 anchor, string icon, string text, Color fill, bool pulse = false)
        {
            Color fg = Luma(fill) > 0.72f ? YellowText : White;
            var st = Cached("chip" + ColorUtility.ToHtmlStringRGB(fill), () =>
                Box(fill, White, 19f, 3f, 0f, new RectOffset(19, 19, 19, 19), 18, TextAnchor.MiddleCenter, fg, new RectOffset(0, 0, 0, 0)));
            var lab = Label(19, fg, TextAnchor.MiddleLeft, true);
            const float h = 38f, iconS = 22f;
            bool hasIcon = !string.IsNullOrEmpty(icon) && Icon(icon) != null;
            bool hasText = !string.IsNullOrEmpty(text);
            float tw = hasText ? lab.CalcSize(new GUIContent(text)).x : 0f;
            float w = Mathf.Max(h, 11f + (hasIcon ? iconS : 0f) + (hasIcon && hasText ? 4f : 0f) + tw + 11f);
            var r = new Rect(anchor.x - w / 2f, anchor.y - h, w, h);

            var old = GUI.color;
            if (pulse) GUI.color = new Color(old.r, old.g, old.b, old.a * (0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 8f)));
            GUI.Box(r, GUIContent.none, st);
            float x = r.x + (w - ((hasIcon ? iconS : 0f) + (hasIcon && hasText ? 4f : 0f) + tw)) / 2f;
            if (hasIcon) { DrawIcon(new Rect(x, r.y + (h - iconS) / 2f - 1f, iconS, iconS), icon, fg); x += iconS + 4f; }
            if (hasText) GUI.Label(new Rect(x, r.y, tw + 2f, h - 3f), text, lab);
            GUI.color = old;
        }

        /// <summary>Cream pill with an optional icon on the left and one or two lines of text.</summary>
        public static void PillBox(Rect r, string icon, string text, string small = null, Color? textColor = null)
        {
            GUI.Box(r, GUIContent.none, Pill);
            float x = r.x + 12f;
            if (!string.IsNullOrEmpty(icon))
            {
                float s = r.height - 18f;
                DrawIcon(new Rect(r.x + 8f, r.y + 4f, s, s), icon);
                x = r.x + 14f + s;
            }
            Color tc = textColor ?? Brown;
            if (string.IsNullOrEmpty(small))
                GUI.Label(new Rect(x, r.y, r.xMax - x - 12f, r.height - 5f), text, Label(25, tc, TextAnchor.MiddleLeft));
            else
            {
                // Two lines (small caption + value), padded away from the rounded corners and centred vertically.
                float px = string.IsNullOrEmpty(icon) ? r.x + 24f : x + 4f;
                float block = 22f + 32f, y0 = r.y + Mathf.Max(8f, (r.height - block) / 2f - 2f);
                GUI.Label(new Rect(px, y0, r.xMax - px - 20f, 22f), small, Label(16, Muted, TextAnchor.MiddleLeft));
                GUI.Label(new Rect(px, y0 + 22f, r.xMax - px - 20f, 32f), text, Label(25, tc, TextAnchor.MiddleLeft));
            }
        }

        public static float PillWidth(string text, bool hasIcon, int size = 25)
        {
            float w = Label(size, Brown).CalcSize(new GUIContent(text)).x + 34f;
            return hasIcon ? w + 50f : w;
        }

        /// <summary>Panel with a coloured header strip (title, subtitle, icon) and a close button. Returns true if closed.</summary>
        public static bool PanelWithHeader(Rect r, string title, string subtitle, Color headerColor, string icon, bool closeButton = true)
        {
            GUI.Box(r, GUIContent.none, Panel);
            var hr = new Rect(r.x + 7f, r.y + 7f, r.width - 14f, 92f);
            GUI.Box(hr, GUIContent.none, Slice(headerColor, 34f, 36));
            var old = GUI.color;                                            // square off the bottom corners
            GUI.color = headerColor;
            GUI.DrawTexture(new Rect(hr.x, hr.y + 50f, hr.width, hr.height - 50f), Texture2D.whiteTexture);
            GUI.color = old;
            float x = hr.x + 22f;
            if (!string.IsNullOrEmpty(icon)) { DrawIcon(new Rect(x, hr.y + 18f, 56f, 56f), icon, Color.white); x += 70f; }
            if (string.IsNullOrEmpty(subtitle))
                GUI.Label(new Rect(x, hr.y, hr.width - (x - hr.x) - 100f, hr.height), title, Label(36, Color.white, TextAnchor.MiddleLeft, true));
            else
            {
                GUI.Label(new Rect(x, hr.y + 10f, hr.width - (x - hr.x) - 100f, 44f), title, Label(34, Color.white, TextAnchor.MiddleLeft, true));
                GUI.Label(new Rect(x, hr.y + 52f, hr.width - (x - hr.x) - 100f, 30f), subtitle, Label(20, Lighter(headerColor, 0.75f), TextAnchor.MiddleLeft));
            }
            return closeButton && RoundButton(new Rect(hr.xMax - 90f, hr.y + 10f, 74f, 74f), Red, "close");
        }

        /// <summary>A list row card (returns the inner rect).</summary>
        public static Rect RowCard(Rect r)
        {
            GUI.Box(r, GUIContent.none, CardBox);
            return new Rect(r.x + 12f, r.y + 4f, r.width - 24f, r.height - 10f);
        }
    }
}
