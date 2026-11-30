using System;
using System.Linq;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// First-day guide, made for kids too: a picture card that shows the whole job (Order → Cook → Serve → Get paid),
    /// then one short step at a time. The thing to tap gets a spotlight (the rest of the screen dims) and a big
    /// bouncing arrow. If it's in another part of the stall, the arrow points at that view button first. The Order
    /// screen gets its own pointers (rice, quick add, place order). Customers don't lose patience while the guide is
    /// on during day 1. Skipping needs two taps so a stray tap can't end it. Replay from Settings.
    /// </summary>
    public partial class GameManager
    {
        class TutorialStep
        {
            public string fil, en;
            public string icon = "store";    // picture in the card's round bubble
            public bool intro;               // the picture card with the four steps of the job
            public Func<bool> done;          // null = info step with a Next button
            public Func<bool> skip;          // already true? skip this step
            public Func<Vector2?> target;    // GUI point to tap (arrow + spotlight)
            public float holeSize = 120f;    // spotlight size around a world target
            public CameraView[] views;       // the target is only on screen in these views (null = any)
        }

        TutorialStep[] tutorial;
        public int TutorialIndex { get; private set; } = -1;
        public bool TutorialActive => TutorialIndex >= 0 && tutorial != null && TutorialIndex < tutorial.Length;
        public int TutorialLength => tutorial?.Length ?? 0;
        Rect tutorialCardRect;
        bool miniGameSeen;
        float skipArmedUntil = -1f;

        /// <summary>How fast customers lose patience. Frozen while the first-day guide is teaching.</summary>
        public static float PatienceRate => FreezePatienceInGuide && Instance != null && Instance.TutorialActive
                                            && Instance.Data != null && Instance.Data.day == 1 ? 0f : 1f;
        public static bool FreezePatienceInGuide = true;   // tests turn it off (they play day 1 with the guide on)

        public void StartTutorial()
        {
            BuildTutorial();
            TutorialIndex = 0;
            miniGameSeen = false;
            skipArmedUntil = -1f;
            SkipFinishedTutorialSteps();
        }

        public void EndTutorial()
        {
            TutorialIndex = -1;
            Data.tutorialDone = true;   // saved with the next normal (between-days) save
        }

        /// <summary>Advance the guide (from Update): action steps finish when their condition becomes true.</summary>
        void UpdateTutorial()
        {
            if (!TutorialActive) return;
            if (ActiveModal == Modal.MiniGame) miniGameSeen = true;
            var s = tutorial[TutorialIndex];
            if (s.done != null && s.done()) NextTutorialStep();
        }

        public void NextTutorialStep()
        {
            TutorialIndex++;
            Sfx.Play("tap");
            SkipFinishedTutorialSteps();
            if (TutorialIndex >= tutorial.Length) EndTutorial();
        }

        void SkipFinishedTutorialSteps()
        {
            while (TutorialIndex < tutorial.Length && tutorial[TutorialIndex].skip != null && tutorial[TutorialIndex].skip()) TutorialIndex++;
        }

        bool HasRiceComing => GetPantry(GameDatabase.RiceIngredientId) + PendingOf(GameDatabase.RiceIngredientId) > 0
                              || (RicePot != null && (RicePot.TotalCups > 0 || RicePot.IsCooking));
        bool AnyTrayFood => Trays.Values.Any(t => t.Servings > 0);
        bool AnyBurnerBusy => Burners.Any(b => b.gameObject.activeInHierarchy && b.State != BurnerState.Empty);
        bool CanCookSomething => UnlockedRecipes.Any(r => BatchesPossible(r) > 0);

        /// <summary>Would the stock on hand + on the way + in the order cart make at least one pot of something?</summary>
        bool OrderCoversADish => UnlockedRecipes.Any(r => r.ingredients.All(kv =>
            GetPantry(kv.Key) + PendingOf(kv.Key) + CartOf(kv.Key) >= kv.Value));
        bool RiceInOrderOrStock => GetPantry(GameDatabase.RiceIngredientId) + PendingOf(GameDatabase.RiceIngredientId)
                                   + CartOf(GameDatabase.RiceIngredientId) > 0 || (RicePot != null && (RicePot.TotalCups > 0 || RicePot.IsCooking));

        /// <summary>Order screen guide: 0 = add rice, 1 = quick-add a dish, 2 = place the order.</summary>
        public int OrderGuideStage => !RiceInOrderOrStock ? 0 : !OrderCoversADish ? 1 : 2;

        Vector2? WorldPoint(Vector3 world)
        {
            if (!WorldToGui(world, out Vector2 p)) return null;
            return p;
        }

        Rect ViewButtonRect(int i)
        {
            Rect col = RightColumn;
            float bh = 56f * K, gap = 8f * K;
            return new Rect(col.x, col.y + i * (bh + gap), col.width, bh);
        }

        Vector2? ViewButtonPoint(int i) => ViewButtonRect(i).center;

        static int ViewButtonIndex(CameraView v)
        {
            switch (v)
            {
                case CameraView.Kitchen: return 0;
                case CameraView.Dining: return 1;
                case CameraView.Counter: case CameraView.Cashier: return 2;
                case CameraView.Storage: return 3;
                default: return -1;
            }
        }

        static string ViewName(CameraView v)
        {
            switch (v)
            {
                case CameraView.Kitchen: return Lang.T("KUSINA", "KITCHEN");
                case CameraView.Dining: return Lang.T("KAINAN", "DINING");
                case CameraView.Counter: case CameraView.Cashier: return Lang.T("KAHERA", "COUNTER");
                case CameraView.Storage: return Lang.T("BODEGA", "STORAGE");
                default: return "";
            }
        }

        Rect OrderButtonRect
        {
            get
            {
                float bw = 84f * K, bh = 62f * K, gap = 10f * K;
                return new Rect(M + 2f * (bw + gap), VirtualHeight - M - bh, bw, bh);
            }
        }

        void BuildTutorial()
        {
            Func<bool> inPrep = () => CurrentPhase == Phase.Prep;
            var kitchen = new[] { CameraView.Kitchen };
            var counter = new[] { CameraView.Counter, CameraView.Cashier };
            tutorial = new[]
            {
                new TutorialStep { intro = true,
                                   fil = "Ikaw na ang may-ari ng carinderia! Ganito ang trabaho mo:",
                                   en = "You run the carinderia now! This is your job:" },
                new TutorialStep { icon = "truck",
                                   fil = "Bumili muna ng pagkain. Tap ang UMORDER.",
                                   en = "First, buy some food. Tap ORDER.",
                                   skip = () => CanCookSomething || CurrentPhase != Phase.Prep,
                                   done = () => InTransitCount > 0 || Builder.DeliveryBoxes.Count > 0 || CanCookSomething,
                                   target = () => OrderButtonRect.center, holeSize = 0f },
                new TutorialStep { icon = "truck",
                                   fil = "Walang bigas! Tap ulit ang UMORDER at magdagdag ng bigas.",
                                   en = "No rice! Tap ORDER again and add rice.",
                                   skip = () => !inPrep() || HasRiceComing,
                                   done = () => HasRiceComing,
                                   target = () => ActiveModal == Modal.None ? OrderButtonRect.center : (Vector2?)null, holeSize = 0f },
                new TutorialStep { icon = "pot",
                                   fil = "Tap ang KUSINA para makita ang mga kalan.",
                                   en = "Tap KITCHEN to see your stoves.",
                                   skip = () => !inPrep(),
                                   done = () => Rig.View == CameraView.Kitchen,
                                   target = () => ViewButtonPoint(0), holeSize = 0f },
                new TutorialStep { icon = "truck",
                                   fil = "Dadalhin ng rider ang pagkain. Hintay lang sandali!",
                                   en = "A rider is bringing your food. Wait a moment!",
                                   skip = () => !inPrep() || Builder.DeliveryBoxes.Count > 0 || InTransitCount == 0,
                                   done = () => Builder.DeliveryBoxes.Count > 0 || InTransitCount == 0 },
                new TutorialStep { icon = "box",
                                   fil = "Nandito na! Tap ang KAHON.",
                                   en = "It's here! Tap the BOX.",
                                   skip = () => Builder.DeliveryBoxes.Count == 0 || !inPrep(),
                                   done = () => Builder.DeliveryBoxes.Count == 0, views = kitchen,
                                   target = () => Builder.DeliveryBoxes.Count > 0 ? WorldPoint(Builder.DeliveryBoxes[0].transform.position + Vector3.up * 0.5f) : null },
                new TutorialStep { icon = "pot",
                                   fil = "Tap ang isang KALAN at pumili ng ulam.",
                                   en = "Tap a STOVE and pick a dish.",
                                   skip = () => AnyBurnerBusy || AnyTrayFood || !inPrep(),
                                   done = () => miniGameSeen || AnyBurnerBusy, views = kitchen,
                                   target = () => { var b = Burners.FirstOrDefault(x => x.gameObject.activeInHierarchy && x.State == BurnerState.Empty);
                                                    return b != null ? WorldPoint(b.transform.position + Vector3.up * 0.4f) : null; } },
                new TutorialStep { icon = "star",
                                   fil = "Tap ang TAP! kapag nasa BERDE ang karayom.",
                                   en = "Tap TAP! when the needle is on GREEN.",
                                   skip = () => AnyTrayFood || !inPrep(),
                                   done = () => ActiveModal != Modal.MiniGame && AnyBurnerBusy },
                new TutorialStep { icon = "pot",
                                   fil = "Niluluto na! Kapag may check na, tap ang KALDERO.",
                                   en = "It's cooking! When it shows a check mark, tap the POT.",
                                   skip = () => AnyTrayFood || !inPrep(), views = kitchen,
                                   done = () => AnyTrayFood,
                                   target = () => { var b = Burners.FirstOrDefault(x => x.State == BurnerState.Done || x.State == BurnerState.Burnt);
                                                    return b != null ? WorldPoint(b.transform.position + Vector3.up * 0.4f) : null; } },
                new TutorialStep { icon = "pot",
                                   fil = "Magsaing tayo! Tap ang RICE POT.",
                                   en = "Let's cook rice! Tap the RICE POT.",
                                   skip = () => RicePot == null || RicePot.TotalCups > 0 || RicePot.IsCooking || !inPrep(), views = kitchen,
                                   done = () => RicePot.TotalCups > 0 || RicePot.IsCooking,
                                   target = () => RicePot != null ? WorldPoint(RicePot.transform.position + Vector3.up * 0.5f) : null },
                new TutorialStep { icon = "store",
                                   fil = "Handa na! Tap ang BUKSAN NA!",
                                   en = "All ready! Tap OPEN THE STALL!",
                                   skip = () => CurrentPhase != Phase.Prep,
                                   done = () => CurrentPhase == Phase.Service,
                                   target = () => new Vector2(VWNow - M - 170f, VirtualHeight - M - 66f * K), holeSize = 0f },
                new TutorialStep { icon = "basket",
                                   fil = "May customers na! Tap ang KAHERA.",
                                   en = "Customers are coming! Tap COUNTER.",
                                   skip = () => CurrentPhase != Phase.Service,
                                   done = () => Rig.View == CameraView.Counter || Rig.View == CameraView.Cashier,
                                   target = () => ViewButtonPoint(2), holeSize = 0f },
                new TutorialStep { icon = "basket",
                                   fil = "Ang bilog sa itaas niya ang gusto niya. Hintayin siyang lumapit.",
                                   en = "The bubble above them shows what they want. Wait for them to come close.",
                                   skip = () => CurrentPhase != Phase.Service || served > 0 || Spawner.PayLineCount > 0,
                                   done = () => ActiveModal == Modal.Payment || served > 0 || Spawner.PayLineCount > 0 || Spawner.WaitingCount > 0 },
                new TutorialStep { icon = "basket",
                                   fil = "Tap ang ULAM, tapos tap ang CUSTOMER.",
                                   en = "Tap the FOOD, then tap the CUSTOMER.",
                                   skip = () => CurrentPhase != Phase.Service, views = counter,
                                   done = () => ActiveModal == Modal.Payment || served > 0 || Spawner.PayLineCount > 0,
                                   target = () => { var t = Trays.Values.FirstOrDefault(x => x.Servings > 0 && x.gameObject.activeInHierarchy);
                                                    if (!string.IsNullOrEmpty(SelectedItem))
                                                    {   // holding food: point at the customer instead
                                                        var c = Spawner.Active.FirstOrDefault(x => x != null && x.State == CustomerState.Waiting);
                                                        return c != null ? WorldPoint(c.transform.position + Vector3.up * 1.3f) : null;
                                                    }
                                                    return t != null ? WorldPoint(t.transform.position + Vector3.up * 0.3f) : null; } },
                new TutorialStep { icon = "coin",
                                   fil = "Tapos na siya! Tap ang customer na may BAYAD.",
                                   en = "All done! Tap the customer showing PAY.",
                                   skip = () => CurrentPhase != Phase.Service || served > 0, views = counter,
                                   done = () => ActiveModal == Modal.Payment || served > 0,
                                   target = () => { var f = Spawner.PayFront; return f != null && f.AtCashier ? WorldPoint(f.transform.position + Vector3.up * 1.2f) : null; } },
                new TutorialStep { icon = "coin",
                                   fil = "Ibigay ang sukli: tap ang mga barya, tapos IBIGAY.",
                                   en = "Give the change: tap the coins, then GIVE.",
                                   skip = () => CurrentPhase != Phase.Service,
                                   done = () => served > 0 },
                new TutorialStep { icon = "table",
                                   fil = "Mag-iiwan ng kalat ang kumain dito. Tap ang KAINAN at linisin. Malinis = may tip!",
                                   en = "Diners leave a mess. Tap DINING and clean it up. Clean tables = tips!" },
                new TutorialStep { icon = "star",
                                   fil = "Galing mo! Ulit-ulitin lang: order, luto, serve, bayad. Kapag naubusan ng pera, may UTANG.",
                                   en = "Great job! Just repeat: order, cook, serve, get paid. If you run out of money, there's LOAN." },
            };
        }

        // ------------------------------------------------------------------ drawing

        void DrawTutorial(float w)
        {
            if (!TutorialActive || quitPrompt) return;
            if (ActiveModal == Modal.Order) { DrawOrderGuide(w); return; }
            if (ActiveModal != Modal.None && ActiveModal != Modal.MiniGame && ActiveModal != Modal.Payment) return;
            var s = tutorial[TutorialIndex];
            bool inModal = ActiveModal != Modal.None;
            string text = Lang.T(s.fil, s.en);

            // Pointer: spotlight + arrow on the thing to tap. Wrong part of the stall? Point at its view button.
            if (!inModal && s.target != null)
            {
                bool wrongView = s.views != null && Rig != null && Array.IndexOf(s.views, Rig.View) < 0;
                if (wrongView)
                {
                    int vi = ViewButtonIndex(s.views[0]);
                    if (vi >= 0)
                    {
                        Rect vb = ViewButtonRect(vi);
                        Spotlight(w, vb.center, vb.width + 18f, vb.height + 18f);
                        Pointer(new Vector2(vb.x - 40f, vb.center.y), true);
                        text = Lang.T("Tap muna ang ", "First tap ") + ViewName(s.views[0]) + ".";
                    }
                }
                else
                {
                    var p = s.target();
                    if (p.HasValue)
                    {
                        if (s.holeSize > 0f) Spotlight(w, p.Value, s.holeSize, s.holeSize);
                        Pointer(p.Value, false);
                    }
                }
            }

            DrawCoachCard(w, s, text, inModal);
        }

        /// <summary>Order screen helper: rice first, then a quick-add, then place the order.</summary>
        void DrawOrderGuide(float w)
        {
            var s = tutorial[TutorialIndex];
            bool orderStep = s.en.StartsWith("First, buy") || s.en.StartsWith("No rice");
            if (!orderStep) return;
            string text; Rect target;
            int stage = OrderGuideStage;
            if (stage == 0 && tutOrderRice.width > 0f)
            {
                text = Lang.T("Tap ang + sa BIGAS. Halos lahat ay kumakain ng kanin!", "Tap + on RICE. Almost everyone eats rice!");
                target = tutOrderRice;
            }
            else if (stage <= 1 && tutOrderQuick.width > 0f)
            {
                text = Lang.T("Tap ang isang \"+\" na ulam sa kanan. Kukunin nito lahat ng sangkap.", "Tap a \"+\" dish on the right. It adds everything that dish needs.");
                target = tutOrderQuick;
            }
            else
            {
                text = Lang.T("Ayos! Tap ang I-ORDER.", "Nice! Now tap PLACE ORDER.");
                target = tutOrderPlace;
            }
            if (target.width > 0f)
            {
                Spotlight(w, target.center, target.width + 16f, target.height + 16f);
                Pointer(new Vector2(target.center.x, target.y), false);
            }
            DrawCoachCard(w, s, text, true, orderScreen: true);
        }

        /// <summary>Dims everything except a rounded hole around the target, with a pulsing yellow ring.</summary>
        static void Spotlight(float w, Vector2 c, float hw, float hh)
        {
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.05f;
            hw *= pulse; hh *= pulse;
            var hole = new Rect(c.x - hw / 2f, c.y - hh / 2f, hw, hh);
            var dim = UiKit.Slice(new Color(0.12f, 0.07f, 0.03f, 0.45f), 2f, 2);
            float big = 4000f;
            GUI.Box(new Rect(-big, -big, 2f * big, hole.y + big), GUIContent.none, dim);                     // above
            GUI.Box(new Rect(-big, hole.yMax, 2f * big, big), GUIContent.none, dim);                         // below
            GUI.Box(new Rect(-big, hole.y, hole.x + big, hole.height), GUIContent.none, dim);                 // left
            GUI.Box(new Rect(hole.xMax, hole.y, big, hole.height), GUIContent.none, dim);                     // right
            GUI.Box(new Rect(hole.x - 4f, hole.y - 4f, hole.width + 8f, hole.height + 8f), GUIContent.none,
                    UiKit.Slice(new Color(1f, 1f, 1f, 0f), 22f, 24, UiKit.Yellow, 6f));
        }

        /// <summary>A big bouncing arrow pointing at p (down from above, or right from the left side).</summary>
        static void Pointer(Vector2 p, bool fromLeft)
        {
            float bounce = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f)) * 16f;
            const float size = 76f;
            var old = GUI.matrix;
            Rect r;
            if (fromLeft)
            {
                // Arrow art points down; turn it to point right, sitting left of p
                Vector2 c = new Vector2(p.x - size / 2f - bounce, p.y);
                GUIUtility.RotateAroundPivot(-90f, c);
                r = new Rect(c.x - size / 2f, c.y - size / 2f, size, size);
            }
            else r = new Rect(p.x - size / 2f, p.y - size - 6f - bounce, size, size);
            UiKit.DrawIcon(new Rect(r.x - 5f, r.y - 3f, r.width + 10f, r.height + 10f), "point", UiKit.Brown);
            UiKit.DrawIcon(r, "point", UiKit.Yellow);
            GUI.matrix = old;
            if (!fromLeft)
            {
                var lab = UiKit.Label(22, UiKit.Brown, TextAnchor.MiddleCenter, true);
                GUI.Label(new Rect(r.center.x - 90f, r.y - 34f, 180f, 30f), Lang.T("TAP DITO", "TAP HERE"), lab);
            }
        }

        void DrawCoachCard(float w, TutorialStep s, string text, bool inModal, bool orderScreen = false)
        {
            // Under the goal pill normally; a slim strip at the very top over modals. Zoomed in on the counter the
            // customers and their bubbles fill the top half, so the card docks at the bottom over the counter front.
            bool dockBottom = !inModal && CurrentPhase == Phase.Service && Rig != null
                              && (Rig.View == CameraView.Counter || Rig.View == CameraView.Cashier);
            float cw = Mathf.Min(s.intro ? 900f : 840f, w - 2f * (74f * K + 3f * M));
            if (inModal) cw = orderScreen ? Mathf.Min(720f, w - 300f) : Mathf.Min(840f, w - 40f);
            float dockL = M + 130f * K, dockR = w - M - 290f * K;
            if (dockBottom) cw = Mathf.Min(840f, dockR - dockL);
            var body = UiKit.Label(inModal ? 22 : 25, UiKit.Brown, TextAnchor.MiddleLeft, true);
            body.wordWrap = true;
            float btnW = 160f;
            float textW = cw - 92f - btnW - 20f;
            const float nextH = 68f, skipH = 34f;
            float introH = s.intro ? 150f : 0f;
            float textH = body.CalcHeight(new GUIContent(text), textW);
            float ch = Mathf.Max(s.done == null || s.intro ? 12f + nextH + 4f + skipH + 10f : inModal ? 76f : 104f, textH + 44f) + introH;
            float y = inModal ? 4f : dockBottom ? VirtualHeight - M - ch : M + TopH + 48f;
            if (s.intro) y = Mathf.Max(M + TopH + 12f, VirtualHeight / 2f - ch / 2f - 20f);
            float x = dockBottom ? dockL + (dockR - dockL - cw) / 2f : w / 2f - cw / 2f;
            tutorialCardRect = new Rect(x, y, cw, ch);
            GUI.Box(tutorialCardRect, GUIContent.none, UiKit.Slice(UiKit.Card, 22f, 24));
            float rowH = ch - introH;
            var bubble = new Rect(tutorialCardRect.x + 14f, tutorialCardRect.y + (rowH - 60f) / 2f, 60f, 60f);
            GUI.Box(bubble, GUIContent.none, UiKit.Slice(UiKit.Orange, 30f, 30));
            UiKit.DrawIcon(new Rect(bubble.x + 12f, bubble.y + 12f, 36f, 36f), s.icon ?? "store", Color.white);
            GUI.Label(new Rect(bubble.xMax + 14f, tutorialCardRect.y + 4f, textW, 22f),
                      Lang.T("Gabay ", "Guide ") + (TutorialIndex + 1) + "/" + tutorial.Length, UiKit.Label(16, UiKit.Muted, TextAnchor.MiddleLeft, true));
            GUI.Label(new Rect(bubble.xMax + 14f, tutorialCardRect.y + 24f, textW, rowH - 28f), text, body);

            if (s.intro) DrawJobStrip(new Rect(tutorialCardRect.x + 20f, tutorialCardRect.y + rowH, cw - 40f, introH - 16f));

            float bx = tutorialCardRect.xMax - btnW - 14f;
            bool prev = GUI.enabled;
            GUI.enabled = true;
            if (s.done == null && !orderScreen)
            {
                bool last = TutorialIndex == tutorial.Length - 1;
                if (GUI.Button(new Rect(bx, tutorialCardRect.y + 12f, btnW, nextH),
                               last ? Lang.T("Simulan!", "Let's go!") : Lang.T("Sige >", "Next >"), UiKit.Button(UiKit.Green, 24)))
                    NextTutorialStep();
            }
            if (orderScreen) { GUI.enabled = prev; return; }   // no skip link on the busy order screen

            // Skip needs a second tap within 3 s (little fingers tap everything)
            bool armed = Time.unscaledTime < skipArmedUntil;
            string skipText = armed ? Lang.T("Tap ulit para laktawan", "Tap again to skip") : Lang.T("Laktawan ›", "Skip guide ›");
            float skipY = s.done == null ? tutorialCardRect.y + 12f + nextH + 4f : tutorialCardRect.y + (rowH - skipH) / 2f;
            var skipRect = new Rect(bx - (armed ? 40f : 0f), skipY, btnW + (armed ? 40f : 0f), skipH);
            var skipStyle = UiKit.Label(armed ? 16 : 18, armed ? UiKit.Red : UiKit.Muted, TextAnchor.MiddleCenter, true);
            if (GUI.Button(skipRect, skipText, skipStyle))
            {
                if (armed) { skipArmedUntil = -1f; EndTutorial(); }
                else skipArmedUntil = Time.unscaledTime + 3f;
            }
            float uw = skipStyle.CalcSize(new GUIContent(skipText)).x;
            var oc = GUI.color; GUI.color = armed ? UiKit.Red : UiKit.Muted;
            GUI.DrawTexture(new Rect(skipRect.center.x - uw / 2f, skipRect.center.y + 11f, uw, 2f), Texture2D.whiteTexture);
            GUI.color = oc;
            GUI.enabled = prev;
        }

        /// <summary>The intro's picture strip: Order → Cook → Serve → Get paid.</summary>
        static void DrawJobStrip(Rect r)
        {
            string[] icons = { "truck", "pot", "basket", "coin" };
            Color[] fills = { UiKit.Orange, UiKit.Red, UiKit.Yellow, UiKit.DarkGreen };
            string[] fil = { "1. Umorder", "2. Magluto", "3. Mag-serve", "4. Magpabayad" };
            string[] en = { "1. Order", "2. Cook", "3. Serve", "4. Get paid" };
            float gap = 34f, tw = (r.width - 3f * gap) / 4f;
            var lab = UiKit.Label(21, UiKit.Brown, TextAnchor.MiddleCenter, true);
            for (int i = 0; i < 4; i++)
            {
                var t = new Rect(r.x + i * (tw + gap), r.y, tw, r.height);
                float d = Mathf.Min(78f, t.height - 36f);
                var circle = new Rect(t.center.x - d / 2f, t.y + 2f, d, d);
                GUI.Box(circle, GUIContent.none, UiKit.Slice(fills[i], d / 2f, Mathf.RoundToInt(d / 2f)));
                UiKit.DrawIcon(new Rect(circle.x + d * 0.2f, circle.y + d * 0.2f, d * 0.6f, d * 0.6f), icons[i], Color.white);
                GUI.Label(new Rect(t.x - 10f, circle.yMax + 2f, t.width + 20f, 30f), Lang.T(fil[i], en[i]), lab);
                if (i < 3)
                    GUI.Label(new Rect(t.xMax, circle.y, gap, d), "›", UiKit.Label(40, UiKit.Muted, TextAnchor.MiddleCenter, true));
            }
        }

        bool TapOnTutorialCard(Vector2 gui) => TutorialActive && tutorialCardRect.Contains(gui);
    }
}
