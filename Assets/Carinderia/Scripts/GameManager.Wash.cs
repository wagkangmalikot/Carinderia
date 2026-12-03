using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Washing the dishes by hand (until you hire a cleaner, who does it for you at the lababo):
    /// a dirty plate sits in the soapy basin; tap "Kuskusin!" to scrub — the sponge goes round, bubbles rise,
    /// the dirt fades — and after 3 scrubs the clean plate flies to the rack. Close any time: the rest stay dirty.
    /// </summary>
    public partial class GameManager
    {
        public const int ScrubsPerPlate = 3;
        int washTotal, washDone, scrubs;
        float lastScrubAt = -10f, plateDoneAt = -10f, washFinishedAt = -1f;

        static readonly Dictionary<string, Texture2D> washPics = new Dictionary<string, Texture2D>();
        static Texture2D WashPic(string n)
        {
            if (!washPics.TryGetValue(n, out var t)) { t = Resources.Load<Texture2D>("CarinderiaUI/cook_" + n); washPics[n] = t; }
            return t;
        }

        void OpenWashScreen()
        {
            washTotal = sinkPlates;
            washDone = 0;
            scrubs = 0;
            washFinishedAt = -1f;
            lastScrubAt = plateDoneAt = -10f;
            ActiveModal = Modal.Wash;
            Sfx.Play("pour");
            if (Builder != null && Builder.Owner != null && Builder.HasPrepStations)
                Builder.Owner.Show(Builder.SinkSpot, Builder.SinkPos, "Wash");   // you, at the lababo
        }

        void CloseWashScreen()
        {
            ActiveModal = Modal.None;
            if (Builder != null && Builder.Owner != null) Builder.Owner.Hide();
            if (washDone > 0)
                Toast(Lang.T("Nahugasan ang " + washDone + " pinggan.", "Washed " + washDone + (washDone == 1 ? " plate." : " plates.")));
        }

        /// <summary>One scrub (the big button; also used by tests).</summary>
        public void Scrub()
        {
            if (!Washing || sinkPlates <= 0 || washFinishedAt > 0f) return;
            scrubs++;
            lastScrubAt = Time.unscaledTime;
            Sfx.Play("tap", 0.7f);
            if (scrubs < ScrubsPerPlate) return;
            scrubs = 0;
            sinkPlates--;
            washDone++;
            plateDoneAt = Time.unscaledTime;
            Sfx.Play("clean");
            if (sinkPlates <= 0) washFinishedAt = Time.unscaledTime;   // closes by itself in a moment
        }

        void DrawWashScreen(float w)
        {
            if (washFinishedAt > 0f && Time.unscaledTime - washFinishedAt > 1.1f) { CloseWashScreen(); return; }
            float pw = Mathf.Min(900f, w - 60f), ph = 600f;
            Rect r = new Rect(w / 2f - pw / 2f, VirtualHeight / 2f - ph / 2f + 20f, pw, ph);
            if (UiKit.PanelWithHeader(r, Lang.T("Hugasan", "Wash the dishes"),
                                      Lang.T("Pinggan ", "Plate ") + Mathf.Min(washDone + 1, washTotal) + Lang.T(" ng ", " of ") + washTotal,
                                      UiKit.Teal, "broom"))
            { CloseWashScreen(); return; }
            float pad = 30f, x = r.x + pad, lw = pw - 2f * pad, y = r.y + 100f;
            float t = Time.unscaledTime;

            // ---- the sink: basin, plate, dirt, sponge, bubbles; the rack of clean plates on the right
            var stage = new Rect(x, y, lw, 300f);
            GUI.Box(stage, GUIContent.none, UiKit.Slice(UiKit.Paper, 22f, 22, UiKit.CardEdge, 3f));
            var basinR = new Rect(stage.x + 20f, stage.y - 10f, 420f, 320f);
            Tex(basinR, WashPic("basin"));
            Vector2 pc = new Vector2(basinR.center.x, basinR.center.y + 8f);
            float since = t - lastScrubAt;
            bool scrubbing = since < 0.45f;
            bool haveDirty = sinkPlates > 0 && washFinishedAt < 0f;

            if (haveDirty)
            {
                float jiggle = scrubbing ? Mathf.Sin(t * 50f) * 2f : 0f;
                Tex(new Rect(pc.x - 95f + jiggle, pc.y - 95f, 190f, 190f), WashPic("plate"));
                float dirt = 1f - (float)scrubs / ScrubsPerPlate;   // dirt fades with each scrub
                for (int i = 0; i < 7; i++)
                {
                    float a = i * 0.9f + washDone * 1.3f, d = 22f + (i % 3) * 18f;
                    var c = new Vector2(pc.x + Mathf.Cos(a) * d, pc.y + Mathf.Sin(a) * d * 0.8f);
                    Blob(c, 14f + (i % 2) * 8f, new Color(0.55f, 0.36f, 0.2f, 0.85f * dirt));
                }
                // sponge: circles over the plate, faster right after a scrub
                float spin = t * (scrubbing ? 14f : 2.2f);
                var sp = new Vector2(pc.x + Mathf.Cos(spin) * 42f, pc.y + Mathf.Sin(spin) * 30f - (scrubbing ? 0f : 4f));
                Tex(new Rect(sp.x - 50f, sp.y - 50f, 100f, 100f), WashPic("sponge"));
            }
            // bubbles: a few always, lots while scrubbing
            int nb = scrubbing ? 14 : 4;
            for (int i = 0; i < nb; i++)
            {
                float life = Mathf.Repeat(t * (scrubbing ? 1.6f : 0.6f) + i / (float)nb, 1f);
                float bx = pc.x - 120f + Mathf.Repeat(i * 37.7f, 240f) + Mathf.Sin(t * 3f + i) * 6f;
                float by = pc.y + 60f - life * 150f;
                Blob(new Vector2(bx, by), 8f + life * 14f, new Color(1f, 1f, 1f, 0.75f * (1f - life)));
            }

            // the rack: clean plates standing in a row
            var rack = new Rect(stage.xMax - 360f, stage.y + 40f, 330f, 220f);
            GUI.Box(new Rect(rack.x, rack.yMax - 26f, rack.width, 18f), GUIContent.none, UiKit.Slice(UiKit.CardEdge, 9f, 9));
            int shown = Mathf.Min(washDone, 10);
            float flyK = Mathf.Clamp01((t - plateDoneAt) / 0.45f);
            for (int i = 0; i < shown; i++)
            {
                bool flying = i == shown - 1 && flyK < 1f;
                Vector2 target = new Vector2(rack.x + 30f + i * 29f, rack.yMax - 110f);
                Vector2 pos = flying ? Vector2.Lerp(pc, target, flyK) - new Vector2(0f, Mathf.Sin(flyK * Mathf.PI) * 80f) : target;
                // a plate standing on its edge: the round picture squeezed thin
                var pr = new Rect(pos.x - 14f, pos.y - 60f, 28f, 120f);
                if (flying) pr = new Rect(pos.x - Mathf.Lerp(95f, 14f, flyK), pos.y - Mathf.Lerp(95f, 60f, flyK),
                                          Mathf.Lerp(190f, 28f, flyK), Mathf.Lerp(190f, 120f, flyK));
                GUI.DrawTexture(pr, WashPic("plate") ?? Texture2D.whiteTexture, ScaleMode.StretchToFill);
            }
            if (washDone > 10) GUI.Label(new Rect(rack.x, rack.y - 30f, rack.width, 28f), "+" + (washDone - 10),
                                         UiKit.Label(20, UiKit.Muted, TextAnchor.MiddleRight, true));
            y += 316f;

            // ---- progress: scrubs on this plate, plates done
            float dotS = 28f, dotsW = ScrubsPerPlate * dotS + (ScrubsPerPlate - 1) * 10f, dx = r.center.x - dotsW / 2f;
            for (int i = 0; i < ScrubsPerPlate; i++)
                GUI.Box(new Rect(dx + i * (dotS + 10f), y, dotS, dotS), GUIContent.none, UiKit.Slice(i < scrubs ? UiKit.Teal : UiKit.CardEdge, 14f, 14));
            GUI.Label(new Rect(x, y - 2f, 300f, 32f), Lang.T("Malinis: ", "Clean: ") + washDone + " / " + washTotal,
                      UiKit.Label(22, UiKit.Brown, TextAnchor.MiddleLeft, true));
            GUI.Label(new Rect(r.xMax - pad - 330f, y - 2f, 330f, 32f), Lang.T("Tip: ang tagalinis ang maghuhugas", "Tip: a cleaner washes for you"),
                      UiKit.Label(16, UiKit.Muted, TextAnchor.MiddleRight));

            // ---- the big scrub button
            var btn = new Rect(x, r.yMax - 120f, lw, 96f);
            if (washFinishedAt > 0f)
            {
                GUI.Box(btn, GUIContent.none, UiKit.Button(UiKit.Green, 30));
                GUI.Label(btn, Lang.T("Malinis lahat!", "All clean!"), UiKit.Label(34, Color.white, TextAnchor.MiddleCenter, true));
                return;
            }
            if (GUI.Button(btn, GUIContent.none, UiKit.Button(UiKit.Teal, 34))) Scrub();
            UiKit.DrawIcon(new Rect(btn.center.x - 130f, btn.y + 24f, 48f, 48f), "broom", Color.white);
            GUI.Label(new Rect(btn.center.x - 70f, btn.y, 260f, btn.height - 6f), Lang.T("Kuskusin!", "Scrub!"),
                      UiKit.Label(36, Color.white, TextAnchor.MiddleLeft, true));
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
