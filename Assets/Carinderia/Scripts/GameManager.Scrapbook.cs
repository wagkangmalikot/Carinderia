using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Scrapbook ("Alaala"): a photo album on the phone that fills up as the stall grows - the first customer, the
    /// first staff member, the renovation, becoming a restaurant, a suki's big day, a mastered dish. Each page is a
    /// polaroid with the day it happened; pages not reached yet show a "?" and a hint.
    /// </summary>
    public partial class GameManager
    {
        class MemoryDef
        {
            public string id, fil, en, hintFil, hintEn, pic;   // pic: icon name, or "dish:adobo"
            public Func<GameManager, bool> reached;           // checked now and then; null = added by an event
        }

        static readonly MemoryDef[] Memories =
        {
            new MemoryDef { id = "first_customer", pic = "dish:adobo", fil = "Unang customer!", en = "First customer!", hintFil = "Mag-serve ng customer", hintEn = "Serve a customer", reached = g => g.Data.totalServed >= 1 },
            new MemoryDef { id = "served_50", pic = "basket", fil = "50 na napakain", en = "50 people fed", hintFil = "Mag-serve ng 50", hintEn = "Serve 50", reached = g => g.Data.totalServed >= 50 },
            new MemoryDef { id = "first_staff", pic = "staff", fil = "Unang tauhan", en = "First staff member", hintFil = "Kumuha ng staff", hintEn = "Hire staff", reached = g => g.StaffCount > 0 },
            new MemoryDef { id = "first_permit", pic = "check", fil = "Unang permit", en = "First permit", hintFil = "Kumuha ng permit", hintEn = "Get a permit", reached = g => g.Data.permits.Count > 0 },
            new MemoryDef { id = "stars_4", pic = "star", fil = "4 na bituin!", en = "4 stars!", hintFil = "Umabot sa 4 na bituin", hintEn = "Reach 4 stars", reached = g => g.Data.reputation >= 4f },
            new MemoryDef { id = "fiesta", pic = "store", fil = "Unang pista", en = "First fiesta", hintFil = "Magbukas sa araw ng pista", hintEn = "Open on a fiesta day", reached = g => g.TodayEvent == DayEvent.Fiesta && g.CurrentPhase == Phase.Service },
            new MemoryDef { id = "rush", pic = "truck", fil = "Nakaraos sa jeep rush", en = "Survived a jeepney rush", hintFil = "Pakainin ang buong jeep", hintEn = "Feed a whole jeepney" },
            new MemoryDef { id = "story_visit", pic = "table", fil = "Espesyal na bisita ng suki", en = "A suki's special guest", hintFil = "Kilalanin ang mga suki", hintEn = "Get to know your suki" },
            new MemoryDef { id = "master", pic = "pot", fil = "Unang Maestro na ulam", en = "First mastered dish", hintFil = "Magluto ng isang ulam nang 30 beses", hintEn = "Cook one dish 30 times" },
            new MemoryDef { id = "served_200", pic = "coin", fil = "200 na napakain", en = "200 people fed", hintFil = "Mag-serve ng 200", hintEn = "Serve 200", reached = g => g.Data.totalServed >= 200 },
            new MemoryDef { id = "extension", pic = "upgrade", fil = "Lumaki ang tindahan", en = "The store got bigger", hintFil = "Magpagawa ng extension", hintEn = "Build an extension", reached = g => g.Data.AnyExtension },
            new MemoryDef { id = "ipon", pic = "coin", fil = "Natupad ang ipon", en = "Savings goal reached", hintFil = "Punuin ang alkansya", hintEn = "Fill the ipon jar", reached = g => g.Data.iponDone > 0 },
            new MemoryDef { id = "day_30", pic = "clock", fil = "Isang buwan na!", en = "One month open!", hintFil = "Umabot sa ika-30 araw", hintEn = "Reach day 30", reached = g => g.Data.day >= 30 },
            new MemoryDef { id = "renovated", pic = "store", fil = "Bagong-bago: renobasyon", en = "All new: the renovation", hintFil = "Ipa-renovate ang karinderya", hintEn = "Renovate the stall", reached = g => g.Data.renovated },
            new MemoryDef { id = "served_1000", pic = "star", fil = "1,000 na napakain!", en = "1,000 people fed!", hintFil = "Mag-serve ng 1,000", hintEn = "Serve 1,000", reached = g => g.Data.totalServed >= 1000 },
            new MemoryDef { id = "restaurant", pic = "table", fil = "Restaurant na tayo!", en = "We're a restaurant!", hintFil = "Maging restaurant", hintEn = "Become a restaurant", reached = g => g.Data.restaurant },
        };

        public int MemoryCount => Data.memories.Count(m => Memories.Any(d => d.id == m.id));
        public static int MemoryTotal => Memories.Length;
        public bool HasMemory(string id) => Data.memories.Any(m => m.id == id);

        /// <summary>Add a page to the scrapbook (once). Shows a toast the first time.</summary>
        public void AddMemory(string id)
        {
            if (Data == null || HasMemory(id)) return;
            var def = Memories.FirstOrDefault(d => d.id == id);
            if (def == null) return;
            Data.memories.Add(new IntEntry { id = id, value = Data.day });
            Sfx.Play("unlock", 0.7f);
            Toast(Lang.T("Bagong litrato sa Scrapbook: " + def.fil + "  (Cellphone > Scrapbook)",
                         "New scrapbook photo: " + def.en + "  (Phone > Scrapbook)"));
        }

        float nextMemoryCheck;
        bool memoriesBackfilled;

        /// <summary>Checks the milestones now and then (called every frame from Update).</summary>
        void UpdateMemories()
        {
            if (Data == null || InMainMenu || Time.unscaledTime < nextMemoryCheck) return;
            nextMemoryCheck = Time.unscaledTime + 1.5f;
            if (TutorialActive) return;   // no toasts over the first-day guide
            if (!memoriesBackfilled)
            {   // a save from before the scrapbook: fill in what already happened quietly, instead of a pile of toasts
                memoriesBackfilled = true;
                if (Data.memories.Count == 0 && Data.day > 1)
                {
                    foreach (var d in Memories)
                        if (d.reached != null && d.id != "fiesta" && d.reached(this)) Data.memories.Add(new IntEntry { id = d.id, value = Data.day });
                    return;
                }
            }
            foreach (var d in Memories)
                if (d.reached != null && !HasMemory(d.id) && d.reached(this)) { AddMemory(d.id); return; }   // one at a time
        }

        Vector2 scrapScroll;
        static readonly Dictionary<string, Texture2D> scrapPics = new Dictionary<string, Texture2D>();

        void DrawScrapbookApp(Rect a)
        {
            GUI.Label(new Rect(a.x, a.y, a.width, 36f), Lang.T("Mga alaala: ", "Memories: ") + MemoryCount + " / " + MemoryTotal,
                      UiKit.Label(22, UiKit.Brown, TextAnchor.MiddleLeft, true));
            var view = new Rect(a.x, a.y + 44f, a.width, a.height - 44f);
            const int cols = 3;
            float gap = 16f, cw = (view.width - 20f - gap * (cols - 1)) / cols, ch = cw * 1.12f;
            int rows = (Memories.Length + cols - 1) / cols;
            float contentH = rows * (ch + gap);
            UiKit.DragScroll(view, ref scrapScroll, contentH, "scrapbook");
            scrapScroll = GUI.BeginScrollView(view, scrapScroll, new Rect(0, 0, view.width - 20f, contentH));
            for (int i = 0; i < Memories.Length; i++)
            {
                var d = Memories[i];
                var got = Data.memories.FirstOrDefault(m => m.id == d.id);
                float tilt = ((i * 37) % 7 - 3) * 0.8f;   // polaroids pinned a little crooked
                var card = new Rect((i % cols) * (cw + gap), (i / cols) * (ch + gap), cw, ch);
                var oldMatrix = GUI.matrix;
                Vector3 pc = card.center;   // tilt in GUI space (RotateAroundPivot is off when the GUI is scaled)
                GUI.matrix = oldMatrix * Matrix4x4.Translate(pc) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, got != null ? tilt : 0f)) * Matrix4x4.Translate(-pc);
                GUI.Box(card, GUIContent.none, UiKit.Slice(got != null ? Color.white : new Color(0.9f, 0.86f, 0.8f), 8f, 8, UiKit.CardEdge, 2f));
                var photo = new Rect(card.x + 10f, card.y + 10f, card.width - 20f, card.width - 30f);
                GUI.Box(photo, GUIContent.none, UiKit.Slice(got != null ? new Color(1f, 0.93f, 0.78f) : new Color(0.78f, 0.74f, 0.68f), 4f, 4));
                if (got != null)
                {
                    var inner = new Rect(photo.center.x - photo.height * 0.38f, photo.center.y - photo.height * 0.38f, photo.height * 0.76f, photo.height * 0.76f);
                    if (d.pic.StartsWith("dish:"))
                    {
                        string key = d.pic.Substring(5);
                        if (!scrapPics.TryGetValue(key, out var tex)) { tex = Resources.Load<Texture2D>("CarinderiaUI/dish_" + key); scrapPics[key] = tex; }
                        if (tex != null) GUI.DrawTexture(inner, tex, ScaleMode.ScaleToFit);
                    }
                    else UiKit.DrawIcon(inner, d.pic);
                    GUI.Label(new Rect(card.x + 6f, photo.yMax + 2f, card.width - 12f, 30f), Lang.T(d.fil, d.en),
                              GameManager.FitLabelPublic(UiKit.Label(17, UiKit.Brown, TextAnchor.MiddleCenter, true), Lang.T(d.fil, d.en), card.width - 12f, 12));
                    GUI.Label(new Rect(card.x + 6f, photo.yMax + 28f, card.width - 12f, 22f), Lang.T("Araw ", "Day ") + got.value + " · " + DateText(got.value),
                              UiKit.Label(14, UiKit.Muted, TextAnchor.MiddleCenter));
                }
                else
                {
                    GUI.Label(photo, "?", UiKit.Label(56, new Color(0.95f, 0.92f, 0.86f), TextAnchor.MiddleCenter, true));
                    GUI.Label(new Rect(card.x + 6f, photo.yMax + 6f, card.width - 12f, 40f), Lang.T(d.hintFil, d.hintEn),
                              GameManager.FitLabelPublic(UiKit.Label(15, UiKit.Muted, TextAnchor.MiddleCenter), Lang.T(d.hintFil, d.hintEn), card.width - 12f, 11));
                }
                GUI.matrix = oldMatrix;
            }
            GUI.EndScrollView();
        }
    }
}
