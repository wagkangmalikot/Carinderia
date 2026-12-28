using System;
using System.Collections.Generic;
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
            public Func<Rect> rect;          // exact screen rect to tap (buttons); Rect.zero = not on screen
            public bool free;                // free play: nothing blocked, customers lose patience as normal
            public bool autoSkip;            // target can't be found for a while (e.g. nothing affordable): move on
            public Func<IEnumerable<Vector2>> alsoAllow;   // other GUI points that may be tapped too (no arrow)
            public Func<string> note;        // extra live line under the text (e.g. "rice still cooking 12s"); null/empty = none
            public Action onEnter;           // run once when the step comes up (e.g. zoom out to watch the rider)
        }

        TutorialStep[] tutorial;
        public int TutorialIndex { get; private set; } = -1;
        public bool TutorialActive => TutorialIndex >= 0 && tutorial != null && TutorialIndex < tutorial.Length;
        public int TutorialLength => tutorial?.Length ?? 0;
        Rect tutorialCardRect;
        bool miniGameSeen;
        float skipArmedUntil = -1f;

        // ---- Guided input: during a step only the highlighted thing (and the guide card) takes taps.
        /// <summary>Tests turn this off (they drive the game directly on day 1 with the guide on).</summary>
        public static bool GuideBlocksInput = true;
        readonly System.Collections.Generic.List<Rect> tutAllow = new System.Collections.Generic.List<Rect>();
        bool tutHasTarget;
        float tutMissingSince = -1f, tutNudgeAt = -10f;
        Matrix4x4 guiBaseMatrix = Matrix4x4.identity;
        // Buttons the guide points at, noted where they're drawn (virtual GUI coords)
        Rect tutOpenRect, tutLoanRect, tutContinueRect, tutNextDayRect, tutBuyRect, upgradeArea;
        bool tutBoughtUpgrade;

        /// <summary>How fast customers lose patience. Frozen while the first-day guide is teaching.</summary>
        public static float PatienceRate => FreezePatienceInGuide && Instance != null && Instance.TutorialActive
                                            && !Instance.tutorial[Instance.TutorialIndex].free
                                            && Instance.Data != null && Instance.Data.day == 1 ? 0f
                                            : (Instance != null ? Instance.LifePatienceMul * Instance.EasyPatienceMul : 1f);
        public static bool FreezePatienceInGuide = true;   // tests turn it off (they play day 1 with the guide on)

        public void StartTutorial()
        {
            BuildTutorial();
            TutorialIndex = 0;
            miniGameSeen = false;
            skipArmedUntil = -1f;
            tutBoughtUpgrade = false;
            tutMissingSince = -1f;
            SkipFinishedTutorialSteps();
        }

        /// <summary>Came back on day 2 without finishing: pick the guide up at the loan chapter.</summary>
        public void StartTutorialAtLoan()
        {
            StartTutorial();
            int i = Array.FindIndex(tutorial, t => t.en.StartsWith("Sometimes you run"));
            if (i >= 0) { TutorialIndex = i; SkipFinishedTutorialSteps(); }
            if (TutorialIndex >= tutorial.Length) EndTutorial();
        }

        public bool TutorialStepIs(string englishStart) => TutorialActive && tutorial[TutorialIndex].en.StartsWith(englishStart);
        public bool TutorialStepFree => TutorialActive && tutorial[TutorialIndex].free;

        bool TutorialBlocking
        {
            get
            {
                if (!GuideBlocksInput || !TutorialActive || quitPrompt) return false;
                var s = tutorial[TutorialIndex];
                if (s.free) return false;
                if (ActiveModal == Modal.Order) return tutHasTarget;
                if (ActiveModal != Modal.None) return false;      // mini-game, payment, picker, story, loan screen: their own buttons
                bool needsTarget = s.target != null || s.rect != null;
                if (needsTarget && !tutHasTarget) return false;   // can't find the target: never lock the player out
                return true;                                      // info / waiting steps: only the guide card
            }
        }

        /// <summary>May this GUI point be tapped right now?</summary>
        public bool TutorialAllows(Vector2 gui)
        {
            if (!TutorialBlocking || feedbackOpen || closeEarlyPrompt) return true;
            if (tutorialCardRect.Contains(gui) || PauseRect.Contains(gui)) return true;
            foreach (var r in tutAllow) if (r.Contains(gui)) return true;
            // Clearing plates, wiping tables and sweeping always work: customers need clean tables even mid-guide.
            foreach (var r in choreButtonsLast) { var big = r; big.yMin -= 10f; big.yMax += 10f; if (big.Contains(gui)) return true; }
            return false;
        }

        /// <summary>Start of OnGUI: swallow presses outside the highlighted target before any button sees them.</summary>
        void TutorialInputGate()
        {
            var e = Event.current;
            if (e.type != EventType.MouseDown && e.type != EventType.MouseUp && e.type != EventType.MouseDrag && e.type != EventType.ScrollWheel) return;
            if (TutorialAllows(e.mousePosition)) return;
            if (e.type == EventType.MouseDown) TutorialBlockedTap();
            e.Use();
        }

        /// <summary>A tap somewhere else: the arrow jumps to say "over here!".</summary>
        void TutorialBlockedTap()
        {
            if (Time.unscaledTime - tutNudgeAt > 0.4f) Sfx.Play("wrong", 0.5f);
            tutNudgeAt = Time.unscaledTime;
        }

        /// <summary>Upgrade list: remember the first Buy button the player can afford (rows are in a scroll view).</summary>
        void NoteTutorialBuyButton(Rect local)
        {
            if (tutBuyRect.width > 0f) return;
            var r = new Rect(upgradeArea.x + local.x, upgradeArea.y + local.y - upgradeScroll.y, local.width, local.height);
            if (r.yMin >= upgradeArea.yMin - 2f && r.yMax <= upgradeArea.yMax + 2f) tutBuyRect = r;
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

        int tutEnteredIndex = -1;

        void SkipFinishedTutorialSteps()
        {
            while (TutorialIndex < tutorial.Length && tutorial[TutorialIndex].skip != null && tutorial[TutorialIndex].skip()) TutorialIndex++;
            if (TutorialIndex >= 0 && TutorialIndex < tutorial.Length && TutorialIndex != tutEnteredIndex)
            {
                tutEnteredIndex = TutorialIndex;
                tutorial[TutorialIndex].onEnter?.Invoke();
            }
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
                case CameraView.Dining: case CameraView.Hall: case CameraView.Upstairs: return 1;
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
                case CameraView.Hall: return Lang.T("DINING HALL", "DINING HALL");
                case CameraView.Upstairs: return Lang.T("FUNCTION ROOM (2F)", "FUNCTION ROOM (2F)");
                case CameraView.Counter: case CameraView.Cashier: return Lang.T("KAHERA", "COUNTER");
                case CameraView.Storage: return Lang.T("BODEGA", "STORAGE");
                default: return "";
            }
        }

        Rect OrderButtonRect => PrepButtonRect(2);

        Customer ServeCustomer => Spawner.Active.FirstOrDefault(x => x != null && x.State == CustomerState.Waiting);

        /// <summary>Where the food for an order sits: rice counter, drinks or the dish's tray.</summary>
        Vector3? StationOf(string id)
        {
            if (id == GameDatabase.RiceId)   // no rice on the counter yet (still cooking): don't point at an empty bowl
                return Builder.RiceCounter != null && RicePot != null && RicePot.Cups > 0 ? Builder.RiceCounter.transform.position : (Vector3?)null;
            if (GameDatabase.IsDrink(id)) { var ds = Builder.DrinkFor(id); return ds != null ? ds.transform.position : (Vector3?)null; }
            return Trays.TryGetValue(id, out var t) && t.gameObject.activeInHierarchy ? t.transform.position : (Vector3?)null;
        }

        /// <summary>Serving step: holding something the customer wants? Point at them. Otherwise point at the next
        /// thing on their order (rice, drink or a dish), so a two-item order is easy to follow.</summary>
        Vector2? ServeTarget()
        {
            var c = ServeCustomer;
            if (!string.IsNullOrEmpty(SelectedItem) && (c == null || c.Needs(SelectedItem)))
                return c != null ? WorldPoint(c.transform.position + Vector3.up * 1.3f) : null;
            if (c != null)
                foreach (var id in c.NeededItems)
                {
                    var st = StationOf(id);
                    if (st.HasValue) return WorldPoint(st.Value + Vector3.up * 0.3f);
                }
            if (c != null && RiceWaitNote() != null) return null;   // only rice left and it's still cooking: no arrow, the note explains
            var tray = Trays.Values.FirstOrDefault(x => x.Servings > 0 && x.gameObject.activeInHierarchy);
            return tray != null ? WorldPoint(tray.transform.position + Vector3.up * 0.3f) : null;
        }

        /// <summary>Everything the customer still wants can be tapped (any order), and the customer too.</summary>
        IEnumerable<Vector2> ServeStations()
        {
            var c = ServeCustomer;
            if (c == null) yield break;
            var cp = WorldPoint(c.transform.position + Vector3.up * 1.3f);
            if (cp.HasValue) yield return cp.Value;
            foreach (var id in c.NeededItems)
            {
                var st = StationOf(id);
                if (!st.HasValue) continue;
                var p = WorldPoint(st.Value + Vector3.up * 0.3f);
                if (p.HasValue) yield return p.Value;
            }
        }

        /// <summary>Serving step: the customer wants rice but the counter has none yet. Tell the player why.</summary>
        string RiceWaitNote()
        {
            var c = ServeCustomer;
            if (c == null || RicePot == null || RicePot.Cups > 0 || !c.Needs(GameDatabase.RiceId)) return null;
            if (RicePot.IsCooking)
                return Lang.T("Nagsasaing pa ang KANIN (" + RicePot.SecondsLeft + "s). Ibigay muna ang ulam, tapos ang kanin pagkaluto.",
                              "The RICE is still cooking (" + RicePot.SecondsLeft + "s). Serve the ulam first, then the rice when it's done.");
            return Lang.T("Walang kanin! Pumunta sa KUSINA at tap ang RICE POT.", "No rice! Go to the KITCHEN and tap the RICE POT.");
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
                                   rect = () => ActiveModal == Modal.None ? OrderButtonRect : Rect.zero },
                new TutorialStep { icon = "truck",
                                   fil = "Walang bigas! Tap ulit ang UMORDER at magdagdag ng bigas.",
                                   en = "No rice! Tap ORDER again and add rice.",
                                   skip = () => !inPrep() || HasRiceComing,
                                   done = () => HasRiceComing,
                                   rect = () => ActiveModal == Modal.None ? OrderButtonRect : Rect.zero },
                new TutorialStep { icon = "pot",
                                   fil = "Tap ang KUSINA para makita ang mga kalan.",
                                   en = "Tap KITCHEN to see your stoves.",
                                   skip = () => !inPrep(),
                                   done = () => Rig.View == CameraView.Kitchen,
                                   rect = () => ViewButtonRect(0) },
                new TutorialStep { icon = "truck",
                                   fil = "Dadalhin ng rider ang pagkain. Hintay lang sandali!",
                                   en = "A rider is bringing your food. Wait a moment!",
                                   skip = () => !inPrep() || Builder.DeliveryBoxes.Count > 0 || InTransitCount == 0,
                                   done = () => Builder.DeliveryBoxes.Count > 0 || InTransitCount == 0,
                                   onEnter = () => { if (Rig != null) Rig.SetView(CameraView.Overview); } },   // zoom out: watch the rider come
                new TutorialStep { icon = "box",
                                   fil = "Nandito na sa BODEGA! Tap ang KAHON.",
                                   en = "It's here in STORAGE! Tap the BOX.",
                                   skip = () => Builder.DeliveryBoxes.Count == 0 || !inPrep(),
                                   done = () => Builder.DeliveryBoxes.Count == 0, views = new[] { CameraView.Storage },
                                   target = () => Builder.DeliveryBoxes.Count > 0 ? WorldPoint(Builder.DeliveryBoxes[0].transform.position + Vector3.up * 0.5f) : null },
                new TutorialStep { icon = "pot",
                                   fil = "Tap ang isang KALAN at pumili ng ulam.",
                                   en = "Tap a STOVE and pick a dish.",
                                   skip = () => AnyBurnerBusy || AnyTrayFood || !inPrep(),
                                   done = () => miniGameSeen || AnyBurnerBusy, views = kitchen,
                                   target = () => { var b = Burners.FirstOrDefault(x => x.gameObject.activeInHierarchy && x.State == BurnerState.Empty && !IsStaffStove(x));
                                                    return b != null ? WorldPoint(b.transform.position + Vector3.up * 0.4f) : null; } },
                new TutorialStep { icon = "star",
                                   fil = "Tap ang TAP! kapag nasa BERDE ang karayom.",
                                   en = "Tap TAP! when the needle is on GREEN.",
                                   skip = () => AnyTrayFood || !inPrep(),
                                   done = () => ActiveModal != Modal.MiniGame && AnyBurnerBusy },
                new TutorialStep { icon = "pot",
                                   fil = "Niluluto na! Kapag \"Luto na!\", tap ang KALDERO.",
                                   en = "It's cooking! When it says Ready!, tap the POT.",
                                   skip = () => AnyTrayFood || !inPrep(), views = kitchen,
                                   done = () => AnyTrayFood,
                                   target = () => { var b = Burners.FirstOrDefault(x => x.State == BurnerState.Done || x.State == BurnerState.Burnt);
                                                    return b != null ? WorldPoint(b.transform.position + Vector3.up * 0.4f) : null; } },
                new TutorialStep { icon = "pot",
                                   fil = "Mainit ang bagong luto! Lumalamig ito sa counter - mas mababa ang bituin kapag malamig. Magluto ulit ng parehong ulam para uminit ang tray.",
                                   en = "Fresh food is hot! It cools on the counter - cold food gets fewer stars. Cook the same dish again to warm the tray.",
                                   skip = () => !RealisticProgress || !inPrep() || !AnyTrayFood },
                new TutorialStep { icon = "pot",
                                   fil = "Bawat luto ay gumagamit ng GAS. Tingnan ang % sa tangke ng LPG sa kusina, at bumili ng ekstrang LPG sa UMORDER bago maubos.",
                                   en = "Every pot uses GAS. Watch the % on the LPG tank in the kitchen, and buy a spare LPG tank in ORDER before it runs out.",
                                   skip = () => !RealisticProgress || !inPrep() },
                new TutorialStep { icon = "pot",
                                   fil = "Magsaing tayo! Tap ang RICE POT.",
                                   en = "Let's cook rice! Tap the RICE POT.",
                                   skip = () => RicePot == null || RicePot.TotalCups > 0 || RicePot.IsCooking || !inPrep(), views = kitchen,
                                   done = () => RicePot.TotalCups > 0 || RicePot.IsCooking,
                                   target = () => RicePot != null ? WorldPoint(RicePot.transform.position + Vector3.up * 0.5f) : null },
                new TutorialStep { icon = "pot",
                                   fil = "Matagal magsaing, kaya magsaing ulit BAGO maubos ang kanin. Lumalamig din ang kanin sa display.",
                                   en = "Rice takes a while, so cook more BEFORE it runs out. Rice on the display cools down too.",
                                   skip = () => !RealisticProgress || !inPrep() },
                new TutorialStep { icon = "store",
                                   fil = "Handa na! Tap ang BUKSAN NA!",
                                   en = "All ready! Tap OPEN THE STALL!",
                                   skip = () => CurrentPhase != Phase.Prep,
                                   done = () => CurrentPhase == Phase.Service,
                                   rect = () => tutOpenRect },
                new TutorialStep { icon = "basket",
                                   fil = "May customers na! Tap ang KAHERA.",
                                   en = "Customers are coming! Tap COUNTER.",
                                   skip = () => CurrentPhase != Phase.Service,
                                   done = () => Rig.View == CameraView.Counter || Rig.View == CameraView.Cashier,
                                   rect = () => ViewButtonRect(2) },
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
                                   target = ServeTarget, alsoAllow = ServeStations, note = RiceWaitNote },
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
                new TutorialStep { icon = "basket",
                                   fil = "Ang TAKE-OUT ay gumagamit ng SUPOT. Ang kakain DITO ay gumagamit ng malinis na PINGGAN. Bantayan pareho!",
                                   en = "TAKE-OUT uses a PACK. Eating HERE uses a clean PLATE. Keep an eye on both!",
                                   skip = () => !RealisticProgress || CurrentPhase != Phase.Service },
                new TutorialStep { icon = "star", free = true,
                                   fil = "Galing! Ituloy ang pag-serve. Kapag may kalat sa kainan, ituturo ko.",
                                   en = "Great! Keep serving customers. When there's a mess in the dining area, I'll show you.",
                                   done = () => Builder.DiningTasks > 0 || CurrentPhase != Phase.Service },
                new TutorialStep { icon = "table",
                                   fil = "May kalat! Tap ang button sa ibabaw ng mesa para maglinis. Malinis = may tip!",
                                   en = "A mess! Tap the button over the table to clean it. Clean tables = tips!",
                                   skip = () => Builder.DiningTasks == 0 || CurrentPhase != Phase.Service,
                                   done = () => Builder.DiningTasks == 0 || CurrentPhase != Phase.Service,
                                   views = new[] { CameraView.Dining },
                                   rect = () => Rig.View != CameraView.Dining ? Rect.zero
                                              : worldButtons.Count > 0 ? worldButtons[0] : worldButtonsLast.Count > 0 ? worldButtonsLast[0] : Rect.zero },
                new TutorialStep { icon = "table",
                                   fil = "Nasa lababo ang mga pinggan. Tap ang HUGASAN, tapos KUSKUSIN ang bawat pinggan.",
                                   en = "The plates are in the sink. Tap WASH, then SCRUB each plate.",
                                   skip = () => !RealisticProgress || CurrentPhase != Phase.Service || (SinkPlates == 0 && !Washing) || Data.staffCleaner,
                                   done = () => SinkPlates == 0 && !Washing,
                                   rect = () => ShowWashButton && ActiveModal == Modal.None ? LeftSlot(3) : Rect.zero },
                new TutorialStep { icon = "clock", free = true,
                                   fil = "Ikaw na! Magluto at mag-serve hanggang magsara ng 3:00.",
                                   en = "Your turn! Cook and serve until the stall closes at 3:00.",
                                   skip = () => CurrentPhase != Phase.Service,
                                   done = () => CurrentPhase == Phase.Closing || CurrentPhase == Phase.Upgrades },
                new TutorialStep { icon = "coin",
                                   fil = "Tapos ang araw! Ito ang kinita mo. Tap ang TULOY.",
                                   en = "The day is over! This is what you earned. Tap CONTINUE.",
                                   skip = () => CurrentPhase != Phase.Closing,
                                   done = () => CurrentPhase != Phase.Closing,
                                   rect = () => CurrentPhase == Phase.Closing ? tutContinueRect : Rect.zero },
                new TutorialStep { icon = "upgrade", autoSkip = true,
                                   fil = "Palakihin ang tindahan! Tap ang BILI sa isang upgrade.",
                                   en = "Grow your stall! Tap BUY on an upgrade.",
                                   skip = () => CurrentPhase != Phase.Upgrades,
                                   done = () => tutBoughtUpgrade || CurrentPhase != Phase.Upgrades,
                                   rect = () => CurrentPhase == Phase.Upgrades && ActiveModal == Modal.None ? tutBuyRect : Rect.zero },
                new TutorialStep { icon = "upgrade",
                                   fil = "Para sa malalaking upgrade (dagdag na kainan, renobasyon, restaurant), kailangan ng PERMIT, bituin at bilang ng customer. Tingnan ang tab na PERMITS.",
                                   en = "Big upgrades (extensions, renovation, restaurant) need PERMITS, stars and customers served. Check the PERMITS tab.",
                                   skip = () => !RealisticProgress || CurrentPhase != Phase.Upgrades },
                new TutorialStep { icon = "store",
                                   fil = "Ayos! Tap ang SUSUNOD NA ARAW.",
                                   en = "Nice! Now tap NEXT DAY.",
                                   skip = () => CurrentPhase != Phase.Upgrades,
                                   done = () => CurrentPhase == Phase.Prep,
                                   rect = () => CurrentPhase == Phase.Upgrades ? tutNextDayRect : Rect.zero },
                new TutorialStep { icon = "coin",
                                   fil = "Minsan mauubusan ka ng pera. Si Mang Kanor ay nagpapautang. Tap ang UTANG para makilala siya.",
                                   en = "Sometimes you run out of money. Mang Kanor can lend you some. Tap LOAN to meet him.",
                                   skip = () => CurrentPhase != Phase.Prep,
                                   done = () => LoanSceneActive || ActiveModal == Modal.Story || ActiveModal == Modal.Lender,
                                   rect = () => CurrentPhase == Phase.Prep && ActiveModal == Modal.None ? tutLoanRect : Rect.zero },
                new TutorialStep { icon = "coin",
                                   fil = "Pakinggan si Mang Kanor, tapos pumili.",
                                   en = "Listen to Mang Kanor, then choose.",
                                   done = () => !LoanSceneActive && ActiveModal == Modal.None },
                new TutorialStep { icon = "store",
                                   fil = "Tuwing umaga, may CHECKLIST bago magbukas: walisin, punasan, ilabas ang tray, buksan ang gas, barya sa kaha, at isabit ang BUKAS.",
                                   en = "Every morning there's a CHECKLIST before opening: sweep, wipe, set out the trays, open the gas, change in the drawer, and hang the OPEN sign.",
                                   skip = () => !RealisticProgress || CurrentPhase != Phase.Prep },
                new TutorialStep { icon = "staff",
                                   fil = "Sa simula, ikaw ang gagawa ng lahat. Habang lumalaki ang tindahan, mag-hire ng STAFF para ikaw ay mag-manage na lang.",
                                   en = "At first you do everything yourself. As the stall grows, hire STAFF so you only have to manage.",
                                   skip = () => !RealisticProgress },
                new TutorialStep { icon = "star",
                                   fil = "Kaya mo na! Order, luto, serve, bayad, linis, upgrade at utang. Tap ang ? sa itaas para sa GABAY - nandoon ang lahat ng detalye. Enjoy!",
                                   en = "You know the whole game now: order, cook, serve, get paid, clean, upgrade and loans. Tap ? at the top for the GUIDE - every detail is there. Have fun!" },
            };
        }

        // ------------------------------------------------------------------ drawing

        void DrawTutorial(float w)
        {
            bool repaint = Event.current.type == EventType.Repaint;
            if (repaint) { tutAllow.Clear(); tutHasTarget = false; }
            if (!TutorialActive || quitPrompt) return;
            if (ActiveModal == Modal.Order) { DrawOrderGuide(w, repaint); return; }
            if (ActiveModal != Modal.None && ActiveModal != Modal.MiniGame && ActiveModal != Modal.Payment) return;
            var s = tutorial[TutorialIndex];
            // "Keep serving" free-play steps have nothing to do with giving change: don't cover the change screen
            // with them (they used to pop up there and nowhere else). They show as the strip on the stall instead.
            if (s.free && ActiveModal != Modal.None) return;
            bool inModal = ActiveModal != Modal.None || CurrentPhase == Phase.Closing || CurrentPhase == Phase.Upgrades;
            string text = Lang.T(s.fil, s.en);
            string note = s.note?.Invoke();
            if (!string.IsNullOrEmpty(note)) text += "\n" + note;
            bool targetHigh = false;   // a world target up where the card sits: move the card to the bottom
            bool wantsTarget = s.target != null || s.rect != null;
            bool found = false;
            Rect tgt = Rect.zero;      // what the arrow points at: the guide strip must not cover it

            // Pointer: spotlight + arrow on the thing to tap. Wrong part of the stall? Point at its view button.
            if (ActiveModal == Modal.None && wantsTarget)
            {
                bool wrongView = s.views != null && Rig != null && Array.IndexOf(s.views, Rig.View) < 0
                                 && (CurrentPhase == Phase.Prep || CurrentPhase == Phase.Service);
                if (wrongView)
                {
                    int vi = ViewButtonIndex(s.views[0]);
                    if (vi >= 0)
                    {
                        Rect vb = ViewButtonRect(vi);
                        Spotlight(w, vb.center, vb.width + 18f, vb.height + 18f);
                        Pointer(new Vector2(vb.x - 6f, vb.center.y), true);
                        tgt = vb;
                        text = Lang.T("Tap muna ang ", "First tap ") + ViewName(s.views[0]) + ".";
                        if (repaint) tutAllow.Add(vb);
                        found = true;
                    }
                }
                else if (s.rect != null)
                {
                    Rect r = s.rect();
                    if (r.width > 0f)
                    {
                        Spotlight(w, r.center, r.width + 16f, r.height + 16f);
                        tgt = r;
                        // a button up where the card sits (e.g. clean-table buttons in the dining view): card goes to the bottom
                        targetHigh = r.yMin < M + TopH + 48f + 200f && r.center.x < w * 0.85f && r.center.x > w * 0.12f;
                        bool side = r.center.x > w * 0.78f && r.yMin < 190f;
                        Pointer(side ? new Vector2(r.xMin - 6f, r.center.y) : new Vector2(r.center.x, r.yMin - 6f), side);
                        if (repaint) tutAllow.Add(r);
                        found = true;
                    }
                }
                else
                {
                    var p = s.target();
                    if (p.HasValue)
                    {
                        float hs = Mathf.Max(120f, s.holeSize);
                        Spotlight(w, p.Value, hs, hs);
                        tgt = new Rect(p.Value.x - hs / 2f - 40f, p.Value.y - hs / 2f - 60f, hs + 80f, hs + 140f);   // + its label and bubble
                        targetHigh = p.Value.y < M + TopH + 48f + 200f;
                        // From the left wherever there's room: from above, the arrow sat right on the pot's own tag
                        // ("Ready!" / "Burnt!"), so you couldn't see when to tap it.
                        bool side = p.Value.x > w * 0.78f || p.Value.y < 190f || p.Value.x - hs / 2f > 130f;
                        Pointer(side ? new Vector2(p.Value.x - hs / 2f, p.Value.y) : new Vector2(p.Value.x, p.Value.y - hs / 2f + 20f), side);
                        // The thing to tap sits under the point (labels and bubbles float above it): allow a tall area
                        if (repaint) tutAllow.Add(new Rect(p.Value.x - 90f, p.Value.y - 90f, 180f, 270f));
                        if (repaint && s.alsoAllow != null)
                            foreach (var q in s.alsoAllow()) tutAllow.Add(new Rect(q.x - 80f, q.y - 80f, 160f, 220f));
                        found = true;
                    }
                }
            }
            if (repaint)
            {
                tutHasTarget = found;
                if (wantsTarget && !found && ActiveModal == Modal.None)
                {
                    if (tutMissingSince < 0f) tutMissingSince = Time.unscaledTime;
                    else if (s.autoSkip && Time.unscaledTime - tutMissingSince > 2.5f) { tutMissingSince = -1f; NextTutorialStep(); return; }
                }
                else tutMissingSince = -1f;
            }

            if (!inModal && !s.intro && s.done != null) { DrawGuideStrip(w, s, text, tgt); return; }
            DrawCoachCard(w, s, text, inModal, dockLow: targetHigh);
        }

        /// <summary>Steps where you DO something (tap a stove, a customer, a table...) and free play: a slim strip,
        /// never over the thing to tap. Top by default (under the goal pill); at the bottom when the target is up
        /// there. Only its Skip link catches taps - the rest of the strip lets them through to the stall.</summary>
        void DrawGuideStrip(float w, TutorialStep s, string text, Rect target)
        {
            var body = UiKit.Label(19, UiKit.Brown, TextAnchor.MiddleLeft, true);
            body.wordWrap = true;
            const float skipW = 120f;
            bool service = CurrentPhase == Phase.Service;
            // top slot: under the goal pill, between the left buttons and the right column
            float tl = M + 150f * K, tr = w - M - 160f * K;
            float tw = Mathf.Min(860f, tr - tl);
            // bottom slot: between Hawak and Kita (service), or above the prep bar (prep)
            float bl = M + 270f * K, br = w - M - 300f * K;
            float bw = Mathf.Min(860f, br - bl);
            float textWTop = tw - 60f - skipW - 10f;
            float ch = Mathf.Clamp(body.CalcHeight(new GUIContent(text), textWTop) + 18f, 58f, 96f);
            var top = new Rect(tl + (tr - tl - tw) / 2f, M + TopH + 48f, tw, ch);
            // Service: between the Holding and Earned pills - unless that gap is too narrow for the text (phones,
            // big text), then a full-width strip just above the pills instead of a squashed card.
            var bottom = service && bw >= 520f ? new Rect(bl + (br - bl - bw) / 2f, VirtualHeight - M - ch, bw, ch)
                       : service ? new Rect(top.x, VirtualHeight - M - 44f * K - 12f - ch, tw, ch)
                                 : new Rect(top.x, VirtualHeight - M - 62f * K - 16f - ch, tw, ch);
            Rect card = top;
            if (target.width > 0f)
            {
                var t = new Rect(target.x - 16f, target.y - 16f, target.width + 32f, target.height + 32f);
                if (t.Overlaps(top)) card = bottom;
                if (card == bottom && t.Overlaps(bottom)) card = Mathf.Abs(t.center.y - top.center.y) > Mathf.Abs(t.center.y - bottom.center.y) ? top : bottom;
            }
            else if (s.free) card = bottom;   // free play: at the bottom, clear of the customers' order bubbles
            GUI.Box(card, GUIContent.none, UiKit.Slice(UiKit.Card, 20f, 20, UiKit.Orange, 3f));
            UiKit.DrawIcon(new Rect(card.x + 12f, card.center.y - 18f, 36f, 36f), s.icon ?? "store", UiKit.Orange);
            float textW = card.width - 60f - skipW - 10f;
            string line = Lang.T("Gabay ", "Guide ") + (TutorialIndex + 1) + "/" + tutorial.Length + ":  " + text;
            float need = body.CalcHeight(new GUIContent(line), textW);
            if (need > card.height - 6f) body = FitLabelPublic(body, line, textW * 2f, 13);
            GUI.Label(new Rect(card.x + 56f, card.y + 3f, textW, card.height - 6f), line, body);
            bool prev = GUI.enabled;
            GUI.enabled = true;
            bool armed = Time.unscaledTime < skipArmedUntil;
            var sr = new Rect(card.xMax - skipW - 8f, card.center.y - 22f, skipW, 44f);
            tutorialCardRect = sr;   // only the Skip link blocks taps
            if (GUI.Button(sr, armed ? Lang.T("Tap ulit", "Tap again") : Lang.T("Laktawan ›", "Skip ›"),
                           UiKit.Label(armed ? 16 : 17, armed ? UiKit.Red : UiKit.Muted, TextAnchor.MiddleCenter, true)))
            {
                if (armed) { skipArmedUntil = -1f; EndTutorial(); }
                else skipArmedUntil = Time.unscaledTime + 3f;
            }
            GUI.enabled = prev;
        }

        /// <summary>Order screen helper: rice first, then a quick-add, then place the order.</summary>
        void DrawOrderGuide(float w, bool repaint)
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
                if (repaint) { tutAllow.Add(target); tutHasTarget = true; }
            }
            DrawCoachCard(w, s, text, true, orderScreen: true);
        }

        /// <summary>Dims everything except a hole around the target, with a pulsing yellow frame.</summary>
        static void Spotlight(float w, Vector2 c, float hw, float hh)
        {
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.05f;
            hw *= pulse; hh *= pulse;
            // Edges snapped to whole screen pixels: the four dim pieces then meet exactly, with no bright or dark
            // seam line where they join (the UI is scaled, so virtual units fall between pixels).
            var hole = Rect.MinMaxRect(SnapX(c.x - hw / 2f), SnapY(c.y - hh / 2f), SnapX(c.x + hw / 2f), SnapY(c.y + hh / 2f));
            float L = -50f, T = -50f, R = w + 50f, B = VirtualHeight + 50f;
            var tex = Texture2D.whiteTexture;
            var old = GUI.color;
            GUI.color = new Color(0.12f, 0.07f, 0.03f, 0.45f);
            GUI.DrawTexture(Rect.MinMaxRect(L, T, R, Mathf.Max(T, hole.yMin)), tex);                          // above
            GUI.DrawTexture(Rect.MinMaxRect(L, Mathf.Min(B, hole.yMax), R, B), tex);                          // below
            GUI.DrawTexture(Rect.MinMaxRect(L, hole.yMin, Mathf.Max(L, hole.xMin), hole.yMax), tex);          // left
            GUI.DrawTexture(Rect.MinMaxRect(Mathf.Min(R, hole.xMax), hole.yMin, R, hole.yMax), tex);          // right
            GUI.color = UiKit.Yellow;
            const float t = 6f;
            GUI.DrawTexture(new Rect(hole.xMin - t, hole.yMin - t, hole.width + 2f * t, t), tex);
            GUI.DrawTexture(new Rect(hole.xMin - t, hole.yMax, hole.width + 2f * t, t), tex);
            GUI.DrawTexture(new Rect(hole.xMin - t, hole.yMin, t, hole.height), tex);
            GUI.DrawTexture(new Rect(hole.xMax, hole.yMin, t, hole.height), tex);
            GUI.color = old;
        }

        static float SnapX(float x)
        {
            float sx = GUI.matrix.m00, ox = GUI.matrix.m03;
            return sx > 0f ? (Mathf.Round(x * sx + ox) - ox) / sx : x;
        }

        static float SnapY(float y)
        {
            float sy = GUI.matrix.m11, oy = GUI.matrix.m13;
            return sy > 0f ? (Mathf.Round(y * sy + oy) - oy) / sy : y;
        }

        /// <summary>A big bouncing arrow pointing at p (down from above, or right from the left side).</summary>
        static void Pointer(Vector2 p, bool fromLeft)
        {
            float nudge = Mathf.Clamp01(1f - (Time.unscaledTime - Instance.tutNudgeAt) / 0.8f);
            float bounce = Mathf.Abs(Mathf.Sin(Time.unscaledTime * (5f + nudge * 10f))) * (16f + nudge * 22f);
            float size = 76f * (1f + nudge * 0.35f);
            var old = GUI.matrix;
            Rect r;
            if (fromLeft)
            {
                // Arrow art points down; turn it to point right, sitting left of p
                Vector2 c = new Vector2(p.x - size / 2f - bounce, p.y);
                // rotate in GUI space (RotateAroundPivot misplaces the arrow when the GUI is scaled for the screen)
                GUI.matrix = old * Matrix4x4.Translate(c) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, -90f)) * Matrix4x4.Translate(-c);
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

        void DrawCoachCard(float w, TutorialStep s, string text, bool inModal, bool orderScreen = false, bool dockLow = false)
        {
            // Under the goal pill normally; a slim strip at the very top over modals. Zoomed in on the counter the
            // customers and their bubbles fill the top half, so the card docks at the bottom over the counter front.
            bool dockBottom = !inModal && (dockLow || (CurrentPhase == Phase.Service && Rig != null
                              && (Rig.View == CameraView.Counter || Rig.View == CameraView.Cashier)));
            float cw = Mathf.Min(s.intro ? 900f : 840f, w - 2f * (74f * K + 3f * M));
            if (inModal) cw = orderScreen ? Mathf.Min(720f, w - 300f) : Mathf.Min(840f, w - 40f);
            float dockL = M + 130f * K, dockR = w - M - 290f * K;
            if (dockLow && CurrentPhase == Phase.Prep) { dockL = M; dockR = w - M - 74f * K - M; }   // the bottom bar is dimmed anyway
            bool abovePills = false;
            if (dockBottom)
            {
                cw = Mathf.Min(840f, dockR - dockL);
                // Tablets (squarer screens) and big text: the gap between the Holding and Earned pills is too narrow,
                // and the card became a tall thin column with one word per line. Use the normal width instead,
                // sitting just above the pills.
                if (cw < 620f)
                {
                    cw = Mathf.Min(840f, w - 2f * (74f * K + 3f * M));
                    dockL = w / 2f - cw / 2f; dockR = dockL + cw;
                    abovePills = true;
                }
            }
            var body = UiKit.Label(inModal ? 22 : 25, UiKit.Brown, TextAnchor.MiddleLeft, true);
            body.wordWrap = true;
            float btnW = 160f;
            if (cw < 640f) btnW = 130f;   // narrow screens: a little more room for the words
            float textW = cw - 92f - btnW - 20f;
            const float nextH = 68f, skipH = 34f;
            float introH = s.intro ? 150f : 0f;
            float textH = body.CalcHeight(new GUIContent(text), textW);
            float ch = Mathf.Max(s.done == null || s.intro ? 12f + nextH + 4f + skipH + 10f : inModal ? 76f : 104f, textH + 44f) + introH;
            float y = inModal ? 4f : dockBottom ? VirtualHeight - M - ch - (abovePills ? 62f * K + 16f : 0f) : M + TopH + 48f;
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
