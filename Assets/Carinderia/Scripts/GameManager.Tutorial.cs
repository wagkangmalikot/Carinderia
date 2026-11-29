using System;
using System.Linq;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// First-day guide: a coach card under the top bar with one step at a time, and a bouncing "Tap here" chip on
    /// the thing to tap. Action steps move on by themselves when the player does them; info steps have a Next
    /// button. Can be skipped, and replayed from Settings.
    /// </summary>
    public partial class GameManager
    {
        class TutorialStep
        {
            public string fil, en;
            public Func<bool> done;          // null = info step with a Next button
            public Func<bool> skip;          // already true? skip this step
            public Func<Vector2?> target;    // GUI point for the "Tap here" chip
        }

        TutorialStep[] tutorial;
        public int TutorialIndex { get; private set; } = -1;
        public bool TutorialActive => TutorialIndex >= 0 && tutorial != null && TutorialIndex < tutorial.Length;
        public int TutorialLength => tutorial?.Length ?? 0;
        Rect tutorialCardRect;
        bool miniGameSeen;

        public void StartTutorial()
        {
            BuildTutorial();
            TutorialIndex = 0;
            miniGameSeen = false;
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

        Vector2? WorldPoint(Vector3 world)
        {
            if (!WorldToGui(world, out Vector2 p)) return null;
            return p;
        }

        Vector2? ViewButtonPoint(int i)
        {
            Rect col = RightColumn;
            float bh = 56f * K, gap = 8f * K;
            return new Vector2(col.x - 4f, col.y + i * (bh + gap) + bh / 2f);
        }

        void BuildTutorial()
        {
            Func<bool> inPrep = () => CurrentPhase == Phase.Prep;
            tutorial = new[]
            {
                new TutorialStep { fil = "Maligayang pagdating sa Kain Na! Patakbuhin natin ang una mong tanghalian. Sundan lang ang mga hakbang.",
                                   en = "Welcome to Kain Na! Let's run your first lunch together. Just follow the steps." },
                new TutorialStep { fil = "Walang sangkap! Tap ang \"Umorder\" sa ibaba. Bigas muna (nasa itaas), tapos ang sangkap ng ulam (gamitin ang \"Mabilis na dagdag\"), tapos tap ang order.",
                                   en = "No ingredients yet! Tap \"Order\" at the bottom. Rice first (it's at the top), then the dish ingredients (\"Quick add\" helps), then place the order.",
                                   skip = () => CanCookSomething || CurrentPhase != Phase.Prep,
                                   done = () => InTransitCount > 0 || Builder.DeliveryBoxes.Count > 0 || CanCookSomething,
                                   target = () => new Vector2(M + 2f * (84f + 10f) * K + 42f * K, VirtualHeight - M - 62f * K) },
                new TutorialStep { fil = "Teka, walang bigas! Halos lahat ng customer ay may kanin. Tap ulit ang \"Umorder\" at magdagdag ng bigas (nasa itaas ng listahan).",
                                   en = "Wait, no rice! Almost every customer wants rice. Tap \"Order\" again and add rice (top of the list).",
                                   skip = () => !inPrep() || HasRiceComing,
                                   done = () => HasRiceComing,
                                   target = () => ActiveModal == Modal.None ? new Vector2(M + 2f * (84f + 10f) * K + 42f * K, VirtualHeight - M - 62f * K) : (Vector2?)null },
                new TutorialStep { fil = "Tap ang \"Kusina\" sa kanan para lumapit sa kalan.",
                                   en = "Tap \"Kitchen\" on the right to zoom in on the stoves.",
                                   skip = () => !inPrep(),
                                   done = () => Rig.View == CameraView.Kitchen,
                                   target = () => ViewButtonPoint(0) },
                new TutorialStep { fil = "Papunta na ang order mo! Ihahatid ng rider ang kahon sa kusina. Hintayin lang siya. Ang pulang numero sa \"Umorder\" ay mga parating na delivery.",
                                   en = "Your order is on its way! A rider will drop the box at the kitchen. Just wait. The red number on \"Order\" counts deliveries on the way.",
                                   skip = () => !inPrep() || Builder.DeliveryBoxes.Count > 0 || InTransitCount == 0,
                                   done = () => Builder.DeliveryBoxes.Count > 0 || InTransitCount == 0 },
                new TutorialStep { fil = "Dumating na ang delivery! Tap ang kahon para itabi ang mga sangkap.",
                                   en = "Your delivery is here! Tap the box to put the ingredients away.",
                                   skip = () => Builder.DeliveryBoxes.Count == 0 || !inPrep(),
                                   done = () => Builder.DeliveryBoxes.Count == 0,
                                   target = () => Builder.DeliveryBoxes.Count > 0 ? WorldPoint(Builder.DeliveryBoxes[0].transform.position + Vector3.up * 0.5f) : null },
                new TutorialStep { fil = "Tap ang isang kalan at pumili ng ulam na lulutuin.",
                                   en = "Tap a stove and pick a dish to cook.",
                                   skip = () => AnyBurnerBusy || AnyTrayFood || !inPrep(),
                                   done = () => miniGameSeen || AnyBurnerBusy,
                                   target = () => { var b = Burners.FirstOrDefault(x => x.gameObject.activeInHierarchy && x.State == BurnerState.Empty);
                                                    return b != null ? WorldPoint(b.transform.position + Vector3.up * 0.4f) : null; } },
                new TutorialStep { fil = "Pindutin ang TAP! kapag nasa berde ang karayom. Mas maraming tama, mas maraming star at tip!",
                                   en = "Press TAP! when the needle is in the green. More hits = more stars and bigger tips!",
                                   skip = () => AnyTrayFood || !inPrep(),
                                   done = () => ActiveModal != Modal.MiniGame && AnyBurnerBusy },
                new TutorialStep { fil = "Niluluto na. Kapag luto na (may check), tap ang kaldero para ilipat sa display.",
                                   en = "It's cooking. When it's done (check mark), tap the pot to move it to the display tray.",
                                   skip = () => AnyTrayFood || !inPrep(),
                                   done = () => AnyTrayFood,
                                   target = () => { var b = Burners.FirstOrDefault(x => x.State == BurnerState.Done || x.State == BurnerState.Burnt);
                                                    return b != null ? WorldPoint(b.transform.position + Vector3.up * 0.4f) : null; } },
                new TutorialStep { fil = "Huwag kalimutan ang kanin! Tap ang rice pot para magsaing.",
                                   en = "Don't forget the rice! Tap the rice pot to cook rice.",
                                   skip = () => RicePot == null || RicePot.TotalCups > 0 || RicePot.IsCooking || !inPrep(),
                                   done = () => RicePot.TotalCups > 0 || RicePot.IsCooking,
                                   target = () => RicePot != null ? WorldPoint(RicePot.transform.position + Vector3.up * 0.5f) : null },
                new TutorialStep { fil = "Handa na! Tap ang \"Buksan na!\" sa kanang ibaba para dumating ang customers.",
                                   en = "All set! Tap \"Open the stall!\" at the bottom right so customers start coming.",
                                   skip = () => CurrentPhase != Phase.Prep,
                                   done = () => CurrentPhase == Phase.Service,
                                   target = () => new Vector2(VWNow - M - 170f, VirtualHeight - M - 66f * K) },
                new TutorialStep { fil = "Pumipila ang customers sa kahera. Tap ang \"Kahera\" para makita sila.",
                                   en = "Customers line up at the cashier. Tap \"Counter\" to see them.",
                                   skip = () => CurrentPhase != Phase.Service,
                                   done = () => Rig.View == CameraView.Counter || Rig.View == CameraView.Cashier,
                                   target = () => ViewButtonPoint(2) },
                new TutorialStep { fil = "May customer na! Ang order niya ay nasa bubble sa itaas niya: ang ulam at ilang kanin. Hintaying lumapit siya sa harap ng display.",
                                   en = "A customer! Their order is in the bubble above them: the dish and how much rice. Wait for them to step up to the food display.",
                                   skip = () => CurrentPhase != Phase.Service || served > 0 || Spawner.PayLineCount > 0,
                                   done = () => ActiveModal == Modal.Payment || served > 0 || Spawner.PayLineCount > 0 || Spawner.WaitingCount > 0,
                },
                new TutorialStep { fil = "Nasa bubble ang order nila. Tap ang tray ng ulam (o ang kanin) para hawakan, tapos tap ang customer.",
                                   en = "Their order is in the bubble. Tap a food tray (or the rice) to pick it up, then tap the customer.",
                                   skip = () => CurrentPhase != Phase.Service,
                                   done = () => ActiveModal == Modal.Payment || served > 0 || Spawner.PayLineCount > 0,
                                   target = () => { var t = Trays.Values.FirstOrDefault(x => x.Servings > 0);
                                                    return string.IsNullOrEmpty(SelectedItem) && t != null ? WorldPoint(t.transform.position + Vector3.up * 0.3f) : null; } },
                new TutorialStep { fil = "Kumpleto ang order! Pumila sila sa kahera. Tap ang customer na may \"Bayad\" para magbayad.",
                                   en = "Order complete! They line up at the cashier. Tap the customer showing \"Pay\" to take payment.",
                                   skip = () => CurrentPhase != Phase.Service || served > 0,
                                   done = () => ActiveModal == Modal.Payment || served > 0,
                                   target = () => { var f = Spawner.PayFront; return f != null && f.AtCashier ? WorldPoint(f.transform.position + Vector3.up * 1.2f) : null; } },
                new TutorialStep { fil = "Magbayad! Tap ang mga barya at papel sa kaha para sa tamang sukli, tapos \"Ibigay\".",
                                   en = "Payment! Tap coins and bills in the drawer to make the right change, then \"Give\".",
                                   skip = () => CurrentPhase != Phase.Service,
                                   done = () => served > 0 },
                new TutorialStep { fil = "Ang kakain dito ay mag-iiwan ng pinggan. Tap ang \"Kainan\", tapos ang mga button na \"Ligpitin\", \"Punasan\" at \"Walisin\" sa ibabaw ng kalat. Malinis = may tip!",
                                   en = "Dine-in customers leave dirty plates. Tap \"Dining\", then the \"Clear plates\", \"Wipe table\" and \"Sweep\" buttons over the mess. Clean tables earn tips!" },
                new TutorialStep { fil = "Tapos na ang tutorial! Tingnan ang goal sa itaas para sa bonus. Kung kapos sa pera, may \"Utang\" sa prep. Kaya mo 'yan!",
                                   en = "That's it! Check the goal at the top for a bonus. Short on cash? \"Loan\" is in prep. You've got this!" },
            };
        }

        void DrawTutorial(float w)
        {
            if (!TutorialActive || quitPrompt) return;
            if (ActiveModal != Modal.None && ActiveModal != Modal.MiniGame && ActiveModal != Modal.Payment) return;
            var s = tutorial[TutorialIndex];
            bool inModal = ActiveModal != Modal.None;

            // Bouncing "Tap here" chip on the target (not over modals: those have their own instructions)
            if (!inModal && s.target != null)
            {
                var p = s.target();
                if (p.HasValue)
                {
                    float bounce = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f)) * 14f;
                    UiKit.Chip(new Vector2(p.Value.x, p.Value.y - bounce), "check", Lang.T("Tap dito", "Tap here"), UiKit.Yellow, true);
                }
            }

            // Coach card: under the goal pill normally; a slim strip at the very top over modals.
            // Zoomed in on the counter/cashier the customers and their order bubbles fill the top half, so the card
            // docks at the bottom over the counter front instead (between the bottom-left and "Earned today" pills).
            bool dockBottom = !inModal && CurrentPhase == Phase.Service && Rig != null
                              && (Rig.View == CameraView.Counter || Rig.View == CameraView.Cashier);
            float cw = Mathf.Min(820f, w - 2f * (74f * K + 3f * M));
            float dockL = M + 130f * K, dockR = w - M - 290f * K;
            if (dockBottom) cw = Mathf.Min(820f, dockR - dockL);
            var body = UiKit.Label(inModal ? 19 : 21, UiKit.Brown, TextAnchor.MiddleLeft);
            body.wordWrap = true;
            string text = Lang.T(s.fil, s.en);
            float btnW = 150f;
            float textW = cw - 92f - btnW - 20f;
            // Right side: a full-height Next button (the button art needs >= 67 px, or its rounded ends and shadow
            // overlap and look broken) with a plain "Skip guide" text link under it.
            const float nextH = 68f, skipH = 34f;
            float ch = Mathf.Max(s.done == null ? 12f + nextH + 4f + skipH + 10f : inModal ? 70f : 104f,
                                 body.CalcHeight(new GUIContent(text), textW) + 40f);
            float y = inModal ? 4f : dockBottom ? VirtualHeight - M - ch : M + TopH + 48f;
            float x = dockBottom ? dockL + (dockR - dockL - cw) / 2f : w / 2f - cw / 2f;
            tutorialCardRect = new Rect(x, y, cw, ch);
            GUI.Box(tutorialCardRect, GUIContent.none, UiKit.Slice(UiKit.Card, 22f, 24));
            var bubble = new Rect(tutorialCardRect.x + 14f, tutorialCardRect.y + (ch - 56f) / 2f, 56f, 56f);
            GUI.Box(bubble, GUIContent.none, UiKit.Slice(UiKit.Orange, 28f, 28));
            UiKit.DrawIcon(new Rect(bubble.x + 12f, bubble.y + 11f, 32f, 32f), "store", Color.white);
            GUI.Label(new Rect(bubble.xMax + 14f, tutorialCardRect.y + 6f, textW, 22f),
                      Lang.T("Gabay ", "Guide ") + (TutorialIndex + 1) + "/" + tutorial.Length, UiKit.Label(16, UiKit.Muted, TextAnchor.MiddleLeft, true));
            GUI.Label(new Rect(bubble.xMax + 14f, tutorialCardRect.y + 26f, textW, ch - 32f), text, body);

            float bx = tutorialCardRect.xMax - btnW - 14f;
            bool prev = GUI.enabled;
            GUI.enabled = true;
            if (s.done == null)
            {
                bool last = TutorialIndex == tutorial.Length - 1;
                if (GUI.Button(new Rect(bx, tutorialCardRect.y + 12f, btnW, nextH),
                               last ? Lang.T("Simulan!", "Let's go!") : Lang.T("Sige >", "Next >"), UiKit.Button(UiKit.Green, 22)))
                    NextTutorialStep();
            }
            float skipY = s.done == null ? tutorialCardRect.y + 12f + nextH + 4f : tutorialCardRect.y + (ch - skipH) / 2f;
            var skipRect = new Rect(bx, skipY, btnW, skipH);
            var skipStyle = UiKit.Label(18, UiKit.Muted, TextAnchor.MiddleCenter, true);
            if (GUI.Button(skipRect, Lang.T("Laktawan ›", "Skip guide ›"), skipStyle)) EndTutorial();
            float uw = skipStyle.CalcSize(new GUIContent(Lang.T("Laktawan ›", "Skip guide ›"))).x;
            var oc = GUI.color; GUI.color = UiKit.Muted;
            GUI.DrawTexture(new Rect(skipRect.center.x - uw / 2f, skipRect.center.y + 11f, uw, 2f), Texture2D.whiteTexture);
            GUI.color = oc;
            GUI.enabled = prev;
        }

        bool TapOnTutorialCard(Vector2 gui) => TutorialActive && tutorialCardRect.Contains(gui);
    }
}
