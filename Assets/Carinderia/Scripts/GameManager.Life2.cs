using System.Linq;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// The screens and overlays of GameManager.Life.cs:
    ///  - Takeout: a phone call (accept or decline), then packing each order by hand (drag ulam and rice into the
    ///    box), and the pick-up at the agreed time.
    ///  - Kuwaderno: the money notebook (last 7 days, profit chart), upcoming bills, and the ipon jar.
    ///  - Rain on the screen, the brownout banner, the inspector countdown, sniff / throw-out buttons on old trays.
    /// </summary>
    public partial class GameManager
    {
        // ================================================================== takeout
        public class TakeoutOrder
        {
            public string caller, recipeId;
            public int packs, packed, price;
            public float dueElapsed;       // service time when they pick it up
            public bool accepted, pickedUp;
        }

        static readonly string[] Callers = { "Engr. Santos (construction site)", "Ma'am Lyn (opisina sa tapat)", "Kap. Dado (barangay hall)",
                                             "Sir Ben (talyer)", "Ate Rose (school canteen)" };

        TakeoutOrder takeout;
        float takeoutCallAt;
        bool takeoutRinging, takeoutPacking;
        int packStep;                  // 0 = empty box, 1 = has ulam, 2 = has rice -> closes
        string packDrag;               // "ulam" / "rice" while dragging
        Vector2 packDragPos;

        public TakeoutOrder CurrentTakeout => takeout;

        void UpdateTakeout()
        {
            if (takeoutCallAt >= 0f && takeout == null && !takeoutRinging && ActiveModal == Modal.None && !TutorialActive)
            {
                bool now = takeoutCallAt == 0f ? CurrentPhase == Phase.Prep
                                               : CurrentPhase == Phase.Service && ServiceElapsed >= takeoutCallAt * ServiceLength;
                if (now) RingTakeout();
            }
            if (takeout != null && takeout.accepted && !takeout.pickedUp && CurrentPhase == Phase.Service && ServiceElapsed >= takeout.dueElapsed)
                TakeoutPickup();
        }

        /// <summary>The phone rings with a big order.</summary>
        public void RingTakeout()
        {
            var dishes = UnlockedRecipes.Where(r => !r.merienda).ToList();
            if (dishes.Count == 0) { takeoutCallAt = -1f; return; }
            var rec = dishes.FirstOrDefault(r => Trays.TryGetValue(r.id, out var t) && t.Servings > 0) ?? dishes[Random.Range(0, dishes.Count)];
            int packs = Mathf.Clamp(6 + Data.day / 4 + Random.Range(0, 5), 6, 15);
            takeout = new TakeoutOrder
            {
                caller = Callers[Random.Range(0, Callers.Length)], recipeId = rec.id, packs = packs,
                price = packs * (GameDatabase.ItemPrice(rec.id) + GameDatabase.ItemPrice(GameDatabase.RiceId)),
                dueElapsed = CurrentPhase == Phase.Prep ? ServiceSeconds * 0.45f : Mathf.Min(ServiceSeconds * 0.95f, ServiceElapsed + ServiceSeconds * 0.4f)
            };
            takeoutCallAt = -1f;
            takeoutRinging = true;
            ActiveModal = Modal.Takeout;
            Sfx.Play("phone_ring");
        }

        public void AnswerTakeout(bool yes)
        {
            takeoutRinging = false;
            ActiveModal = Modal.None;
            if (takeout == null) return;
            if (!yes) { takeout = null; Toast(Lang.T("Tinanggihan mo ang takeout order.", "You turned down the takeout order.")); return; }
            takeout.accepted = true;
            Sfx.Play("coin");
            Toast(Lang.T("Tinanggap! " + takeout.packs + " na " + RecipeName(takeout.recipeId) + " + kanin, kukunin ng " + ClockAt(takeout.dueElapsed) + ". Tap ang \"I-pack\".",
                         "Accepted! " + takeout.packs + " " + RecipeName(takeout.recipeId) + " + rice, pick-up at " + ClockAt(takeout.dueElapsed) + ". Tap \"Pack\"."));
        }

        static string RecipeName(string id) { var r = GameDatabase.GetRecipe(id); return r != null ? r.name : id; }

        string ClockAt(float elapsed)
        {
            int minutes = elapsed <= ServiceSeconds
                ? OpenMinute + Mathf.RoundToInt(elapsed / ServiceSeconds * ServiceGameMinutes)
                : OpenMinute + ServiceGameMinutes + Mathf.RoundToInt((elapsed - ServiceSeconds) / MeriendaSeconds * MeriendaGameMinutes);
            int h = minutes / 60, m = minutes % 60;
            return (h > 12 ? h - 12 : h) + ":" + m.ToString("00") + (h >= 12 ? " PM" : " AM");
        }

        public void OpenPacking()
        {
            if (takeout == null || !takeout.accepted || takeout.pickedUp) return;
            takeoutPacking = true;
            packStep = 0; packDrag = null;
            ActiveModal = Modal.Takeout;
            Sfx.Play("tap");
        }

        /// <summary>Put one thing in the box: "ulam" takes a serving from the tray, "rice" a cup from the pot.
        /// The third step (both in) closes the box with a take-out pack.</summary>
        public bool PackAdd(string what)
        {
            if (takeout == null || takeout.packed >= takeout.packs) return false;
            if (!HasTakeoutPack)   // no box to put it in: don't take any food yet
            {
                if (takeoutPacking && ActiveModal == Modal.Takeout) { takeoutPacking = false; packDrag = null; ActiveModal = Modal.None; }
                ShowNoPacks();
                return false;
            }
            if (what == "ulam" && packStep == 0)
            {
                if (!Trays.TryGetValue(takeout.recipeId, out var t) || !t.Take(out _))
                { Sfx.Play("wrong"); Toast(Lang.T("Ubos na ang " + RecipeName(takeout.recipeId) + " sa tray - magluto pa!", "No " + RecipeName(takeout.recipeId) + " left on the tray - cook more!")); return false; }
                packStep = 1; Sfx.Play("serve", 0.6f); return true;
            }
            if (what == "rice" && packStep == 1)
            {
                if (RicePot == null || !RicePot.TakeCup()) { Sfx.Play("wrong"); Toast(Lang.T("Ubos ang kanin - magsaing pa!", "Out of rice - cook more!")); return false; }
                packStep = 0;
                UsePack();
                takeout.packed++;
                Sfx.Play("buy", 0.6f);
                if (takeout.packed >= takeout.packs)
                {
                    // only close the packing screen: the stocker can finish the order while you're cooking
                    if (takeoutPacking && ActiveModal == Modal.Takeout) ActiveModal = Modal.None;
                    takeoutPacking = false;
                    Toast(Lang.T("Naka-pack na lahat! Hintayin ang pick-up.", "All packed! Wait for the pick-up."));
                }
                return true;
            }
            return false;
        }

        /// <summary>Is there a takeout box the stocker can fill now (and you aren't packing it yourself)?</summary>
        public bool StaffCanPack =>
            takeout != null && takeout.accepted && !takeout.pickedUp && takeout.packed < takeout.packs
            && HasTakeoutPack
            && !(takeoutPacking && ActiveModal == Modal.Takeout)
            && RicePot != null && RicePot.TotalCups > 0
            && (packStep == 1 || (Trays.TryGetValue(takeout.recipeId, out var t) && t.Servings > 0));

        /// <summary>The stocker fills one box: the ulam (unless you left it in already), then the rice.</summary>
        public void StaffPackOne()
        {
            if (!StaffCanPack) return;
            if (packStep == 0 && !PackAdd("ulam")) return;
            PackAdd("rice");
        }

        void TakeoutPickup()
        {
            if (takeout == null || takeout.pickedUp) return;
            takeout.pickedUp = true;
            if (takeoutPacking) { takeoutPacking = false; if (ActiveModal == Modal.Takeout) ActiveModal = Modal.None; }
            int each = takeout.price / Mathf.Max(1, takeout.packs);
            int pay = each * takeout.packed;
            if (takeout.packed >= takeout.packs)
            {
                int tip = Mathf.RoundToInt(takeout.price * 0.1f);
                Data.money += takeout.price + tip;
                dayEarnings += takeout.price; dayTips += tip;
                ChangeReputation(0.1f);
                Sfx.Play("register");
                Toast(Lang.T("Nakuha na ang takeout! +" + GameDatabase.Peso(takeout.price) + " at tip " + GameDatabase.Peso(tip) + ". \"Sa uulitin!\"",
                             "Takeout picked up! +" + GameDatabase.Peso(takeout.price) + " and a " + GameDatabase.Peso(tip) + " tip. \"See you again!\""));
            }
            else
            {
                Data.money += pay;
                dayEarnings += pay;
                ChangeReputation(-0.1f);
                Sfx.Play("wrong");
                Toast(Lang.T("Kulang ang takeout (" + takeout.packed + "/" + takeout.packs + ")! Binayaran lang ang nai-pack: " + GameDatabase.Peso(pay),
                             "The takeout was short (" + takeout.packed + "/" + takeout.packs + ")! They only paid for what was packed: " + GameDatabase.Peso(pay)));
            }
        }

        void DrawTakeoutModal(float w)
        {
            if (takeout == null) { ActiveModal = Modal.None; return; }
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.55f), 2f, 2));
            if (takeoutRinging) { DrawTakeoutCall(w); return; }
            DrawPacking(w);
        }

        void DrawTakeoutCall(float w)
        {
            float pw = Mathf.Min(760f, w - 40f), ph = 470f;
            Rect r = new Rect(w / 2f - pw / 2f, VirtualHeight / 2f - ph / 2f, pw, ph);
            UiKit.PanelWithHeader(r, Lang.T("Kring kring!", "Ring ring!"), takeout.caller, UiKit.Blue, "truck", false);
            float x = r.x + 30f, lw = pw - 60f, y = r.y + 100f;
            var pic = UiKit.DishPic(takeout.recipeId);
            if (pic != null) GUI.DrawTexture(new Rect(x, y, 110f, 110f), pic, ScaleMode.ScaleToFit);
            GUI.Label(new Rect(x + 124f, y, lw - 124f, 110f),
                      Lang.T("\"Pa-order po ng " + takeout.packs + " na " + RecipeName(takeout.recipeId) + " na may kanin, naka-pack. Kukunin ko ng " + ClockAt(takeout.dueElapsed) + ".\"",
                             "\"Can I order " + takeout.packs + " " + RecipeName(takeout.recipeId) + " with rice, packed? I'll pick them up at " + ClockAt(takeout.dueElapsed) + ".\""),
                      UiKit.Label(23, UiKit.Brown, TextAnchor.MiddleLeft, true));
            y += 124f;
            int have = Trays.TryGetValue(takeout.recipeId, out var t) ? t.Servings : 0;
            GUI.Label(new Rect(x, y, lw, 34f), Lang.T("Bayad: ", "Pays: ") + GameDatabase.Peso(takeout.price) + Lang.T(" + tip kapag kumpleto", " + a tip if complete"),
                      UiKit.Label(22, UiKit.DarkGreen, TextAnchor.MiddleLeft, true));
            GUI.Label(new Rect(x, y + 36f, lw, 60f), Lang.T("Nasa tray ngayon: " + have + ".  Kulang = bawas sa bayad at reputasyon.", "On the tray now: " + have + ".  Short = less pay and reputation."),
                      UiKit.Label(18, UiKit.Muted, TextAnchor.MiddleLeft));
            float bw = (lw - 20f) / 2f, by = r.yMax - 92f;
            if (GUI.Button(new Rect(x, by, bw, 72f), Lang.T("Pasensya na po", "Sorry, can't"), UiKit.Button(UiKit.Gray, 24))) AnswerTakeout(false);
            if (GUI.Button(new Rect(x + bw + 20f, by, bw, 72f), Lang.T("Sige po!", "Sure!"), UiKit.Button(UiKit.Green, 26))) AnswerTakeout(true);
        }

        void DrawPacking(float w)
        {
            float pw = Mathf.Min(960f, w - 40f), ph = Mathf.Min(640f, VirtualHeight - 40f);
            Rect r = new Rect(w / 2f - pw / 2f, VirtualHeight / 2f - ph / 2f, pw, ph);
            string sub = takeout.packed + " / " + takeout.packs + "  ·  " + Lang.T("kukunin ng ", "pick-up at ") + ClockAt(takeout.dueElapsed);
            if (UiKit.PanelWithHeader(r, Lang.T("I-pack ang takeout", "Pack the takeout"), sub, UiKit.Blue, "box")) { takeoutPacking = false; ActiveModal = Modal.None; return; }
            var e = Event.current;
            float x = r.x + 30f, y = r.y + 110f, lw = pw - 60f;
            GUI.Label(new Rect(x, y, lw, 30f), packStep == 0 ? Lang.T("1. I-drag ang ulam sa lalagyan", "1. Drag the ulam into the box")
                                                             : Lang.T("2. I-drag ang kanin sa lalagyan", "2. Drag the rice into the box"),
                      UiKit.Label(22, UiKit.Brown, TextAnchor.MiddleCenter, true));
            y += 44f;
            float s = 150f;
            var ulamR = new Rect(x + 10f, y, s, s);
            var riceR = new Rect(x + 10f, y + s + 30f, s, s);
            var box = new Rect(x + lw - 330f, y + 40f, 300f, 240f);
            int have = Trays.TryGetValue(takeout.recipeId, out var tray) ? tray.Servings : 0;
            int cups = RicePot != null ? RicePot.Cups : 0;
            GUI.Box(ulamR, GUIContent.none, UiKit.Slice(packStep == 0 ? new Color(1f, 0.93f, 0.6f) : UiKit.Card, 16f, 16, UiKit.CardEdge, 2f));
            var dish = UiKit.DishPic(takeout.recipeId);
            if (dish != null) GUI.DrawTexture(new Rect(ulamR.x + 12f, ulamR.y + 8f, s - 24f, s - 40f), dish, ScaleMode.ScaleToFit);
            GUI.Label(new Rect(ulamR.x, ulamR.yMax - 32f, s, 30f), Lang.T("Tray: ", "Tray: ") + have, UiKit.Label(18, UiKit.Brown, TextAnchor.MiddleCenter, true));
            GUI.Box(riceR, GUIContent.none, UiKit.Slice(packStep == 1 ? new Color(1f, 0.93f, 0.6f) : UiKit.Card, 16f, 16, UiKit.CardEdge, 2f));
            GUI.Box(new Rect(riceR.x + 30f, riceR.y + 26f, s - 60f, s - 70f), GUIContent.none, UiKit.Slice(Color.white, 40f, 30));
            GUI.Label(new Rect(riceR.x, riceR.yMax - 32f, s, 30f), Lang.T("Kanin: ", "Rice: ") + cups, UiKit.Label(18, UiKit.Brown, TextAnchor.MiddleCenter, true));
            // the box: styrofoam / baunan, showing what's in
            GUI.Box(box, GUIContent.none, UiKit.Slice(new Color(0.97f, 0.97f, 0.94f), 20f, 20, new Color(0.8f, 0.8f, 0.76f), 4f));
            if (packStep >= 1 && dish != null) GUI.DrawTexture(new Rect(box.x + 20f, box.y + 30f, 130f, 130f), dish, ScaleMode.ScaleToFit);
            GUI.Label(new Rect(box.x, box.yMax + 6f, box.width, 30f), Lang.T("Lalagyan", "The box"), UiKit.Label(18, UiKit.Muted, TextAnchor.MiddleCenter));
            // finished packs stacking up
            for (int i = 0; i < takeout.packed; i++)
                GUI.Box(new Rect(box.x + (i % 8) * 36f, box.yMax + 44f + (i / 8) * 26f, 32f, 22f), GUIContent.none, UiKit.Slice(new Color(0.95f, 0.95f, 0.9f), 6f, 6, new Color(0.7f, 0.7f, 0.65f), 2f));

            if (e.type == EventType.MouseDown)
            {
                if (ulamR.Contains(e.mousePosition) && packStep == 0) { packDrag = "ulam"; packDragPos = e.mousePosition; e.Use(); }
                else if (riceR.Contains(e.mousePosition) && packStep == 1) { packDrag = "rice"; packDragPos = e.mousePosition; e.Use(); }
            }
            if (packDrag != null)
            {
                if (e.type == EventType.MouseDrag) { packDragPos = e.mousePosition; e.Use(); }
                var dr = new Rect(packDragPos.x - 50f, packDragPos.y - 50f, 100f, 100f);
                if (packDrag == "ulam" && dish != null) GUI.DrawTexture(dr, dish, ScaleMode.ScaleToFit);
                else GUI.Box(dr, GUIContent.none, UiKit.Slice(Color.white, 50f, 40));
                if (e.type == EventType.MouseUp)
                {
                    if (box.Contains(e.mousePosition)) PackAdd(packDrag);
                    packDrag = null;
                    e.Use();
                }
            }
        }

        /// <summary>HUD chip while a takeout is waiting: progress and a Pack button.</summary>
        void DrawTakeoutChip(float w)
        {
            if (takeout == null || !takeout.accepted || takeout.pickedUp || ActiveModal != Modal.None) return;
            var r = TakeoutChipRect(w);
            string t = Lang.T("Takeout ", "Takeout ") + takeout.packed + "/" + takeout.packs + "  ·  " + ClockAt(takeout.dueElapsed);
            GUI.Box(new Rect(r.x, r.y, r.width - 150f, r.height), t, UiKit.ButtonSmall(UiKit.Blue, 19));
            if (takeout.packed < takeout.packs && GUI.Button(new Rect(r.xMax - 140f, r.y, 140f, r.height), Lang.T("I-pack", "Pack"), UiKit.ButtonSmall(UiKit.Green, 22)))
                OpenPacking();
        }

        /// <summary>Under the goal and jobs pills (they sit in the row just below the top bar).</summary>
        Rect TakeoutChipRect(float w) => takeout != null && takeout.accepted && !takeout.pickedUp ? new Rect(w / 2f - 230f, M + TopH + 50f, 460f, 58f) : Rect.zero;
        float BelowTakeoutChip => TakeoutChipRect(0f) == Rect.zero ? 0f : 36f;   // the warnings move down to clear it

        // ================================================================== kuwaderno + ipon
        public static readonly (string fil, string en, int cost)[] IponGoals =
        {
            ("Pang-tuition ng anak", "School fees for the kids", 3000),
            ("Balikbayan box para kay Nanay", "A balikbayan box for Mom", 2500),
            ("Pang-Noche Buena", "Christmas Eve feast", 2000),
            ("Bagong ref sa bahay", "A new fridge at home", 6000),
            ("Emergency fund", "Emergency fund", 10000),
        };

        public (string fil, string en, int cost) CurrentIponGoal => IponGoals[Data.iponGoal % IponGoals.Length];

        public void OpenKuwaderno()
        {
            if (ActiveModal != Modal.None) return;
            ActiveModal = Modal.Kuwaderno;
            Sfx.Play("tap");
        }

        public bool PutInIpon(int amount)
        {
            if (amount <= 0 || Data.money < amount) { Sfx.Play("wrong"); return false; }
            Data.money -= amount;
            Data.ipon += amount;
            Sfx.Play("coin");
            var g = CurrentIponGoal;
            if (Data.ipon >= g.cost)
            {
                Data.ipon -= g.cost;
                Data.iponGoal++;
                Data.iponDone++;
                ChangeReputation(0.1f);
                Sfx.Play("unlock");
                Toast(Lang.T("Naabot ang ipon: " + g.fil + "! Proud na proud ang pamilya mo.", "Savings goal reached: " + g.en + "! Your family is so proud."));
            }
            SaveGame();
            return true;
        }

        public bool TakeFromIpon(int amount)
        {
            amount = Mathf.Min(amount, Data.ipon);
            if (amount <= 0) return false;
            Data.ipon -= amount;
            Data.money += amount;
            Sfx.Play("tap");
            SaveGame();
            return true;
        }

        void DrawKuwaderno(float w)
        {
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.55f), 2f, 2));
            float pw = Mathf.Min(980f, w - 40f), ph = Mathf.Min(900f, VirtualHeight - 30f);
            Rect r = new Rect(w / 2f - pw / 2f, VirtualHeight / 2f - ph / 2f, pw, ph);
            if (UiKit.PanelWithHeader(r, "Kuwaderno", Lang.T("Pera: ", "Money: ") + GameDatabase.Peso(Data.money), UiKit.Teal, "coin")) { ActiveModal = Modal.None; return; }
            float x = r.x + 28f, lw = pw - 56f, y = r.y + 104f;
            var head = UiKit.Label(17, UiKit.Muted, TextAnchor.MiddleRight, true);
            var cell = UiKit.Label(18, UiKit.Brown, TextAnchor.MiddleRight);
            string[] cols = { Lang.T("Araw", "Day"), Lang.T("Benta", "Sales"), "Tip", Lang.T("Gastos", "Spent"), Lang.T("Sahod", "Wages"), Lang.T("Bayarin", "Bills"), Lang.T("Kita", "Profit") };
            float cw = lw / cols.Length;
            for (int i = 0; i < cols.Length; i++) GUI.Label(new Rect(x + i * cw, y, cw - 8f, 28f), cols[i], head);
            y += 30f;
            var days = Data.ledger.Skip(Mathf.Max(0, Data.ledger.Count - 7)).ToList();
            if (days.Count == 0)
            {
                GUI.Label(new Rect(x, y, lw, 40f), Lang.T("Wala pang naitala. Isusulat dito ang bawat araw pagsara.", "Nothing yet. Each day is written here at closing."),
                          UiKit.Label(18, UiKit.Muted, TextAnchor.MiddleCenter));
                y += 44f;
            }
            foreach (var d in days)
            {
                UiKit.RowCard(new Rect(x, y, lw, 34f));
                string[] v = { d.day.ToString(), GameDatabase.Peso(d.sales), GameDatabase.Peso(d.tips), GameDatabase.Peso(d.spent), GameDatabase.Peso(d.wages),
                               GameDatabase.Peso(d.bills), (d.profit >= 0 ? "+" : "-") + GameDatabase.Peso(Mathf.Abs(d.profit)) };
                for (int i = 0; i < v.Length; i++)
                    GUI.Label(new Rect(x + i * cw, y, cw - 8f, 34f), v[i], i == v.Length - 1 ? UiKit.Label(18, d.profit >= 0 ? UiKit.DarkGreen : UiKit.Red, TextAnchor.MiddleRight, true) : cell);
                y += 38f;
            }
            // profit bars
            y += 6f;
            float chartH = 110f, mid = y + chartH / 2f;
            GUI.DrawTexture(new Rect(x, mid, lw, 2f), Solid(UiKit.CardEdge));
            int maxAbs = Mathf.Max(100, days.Count == 0 ? 0 : days.Max(d => Mathf.Abs(d.profit)));
            float bw = days.Count == 0 ? 0f : Mathf.Min(90f, lw / days.Count - 12f);
            for (int i = 0; i < days.Count; i++)
            {
                float hgt = Mathf.Abs(days[i].profit) / (float)maxAbs * (chartH / 2f - 6f);
                float bx = x + i * (lw / days.Count) + 6f;
                var br = days[i].profit >= 0 ? new Rect(bx, mid - hgt, bw, hgt) : new Rect(bx, mid + 2f, bw, hgt);
                GUI.DrawTexture(br, Solid(days[i].profit >= 0 ? UiKit.Green : UiKit.Red));
            }
            y += chartH + 10f;

            // bills
            int nextDay = NextBillDay;
            string bills = Lang.T("Susunod na bayarin: Araw " + nextDay + "  ·  " + GameDatabase.Peso(BillsDueAt(nextDay)) + "  (upa " + GameDatabase.Peso(RentBill) + ", kuryente " + GameDatabase.Peso(PowerBill) + ", tubig " + GameDatabase.Peso(WaterBill) + ")",
                                  "Next bills: Day " + nextDay + "  ·  " + GameDatabase.Peso(BillsDueAt(nextDay)) + "  (rent " + GameDatabase.Peso(RentBill) + ", power " + GameDatabase.Peso(PowerBill) + ", water " + GameDatabase.Peso(WaterBill) + ")");
            GUI.Label(new Rect(x, y, lw, 30f), bills, FitLabelPublic(UiKit.Label(18, UiKit.Brown, TextAnchor.MiddleLeft), bills, lw, 13));
            y += 30f;
            if (Data.billsOwed > 0)
            {
                GUI.Label(new Rect(x, y, lw, 30f), Lang.T("Hindi pa bayad: ", "Unpaid: ") + GameDatabase.Peso(Data.billsOwed) + (Data.powerCut ? Lang.T("  (putol ang kuryente!)", "  (power cut!)") : ""),
                          UiKit.Label(18, UiKit.Red, TextAnchor.MiddleLeft, true));
                y += 30f;
            }
            y += 10f;

            // ipon jar
            var g = CurrentIponGoal;
            UiKit.RowCard(new Rect(x, y, lw, 150f));
            GUI.Label(new Rect(x + 16f, y + 8f, lw - 32f, 30f), Lang.T("Ipon para sa: ", "Saving for: ") + Lang.T(g.fil, g.en) + (Data.iponDone > 0 ? Lang.T("  (" + Data.iponDone + " naabot na)", "  (" + Data.iponDone + " reached)") : ""),
                      UiKit.Label(21, UiKit.Brown, TextAnchor.MiddleLeft, true));
            var bar = new Rect(x + 16f, y + 44f, lw - 32f, 26f);
            GUI.Box(bar, GUIContent.none, UiKit.Slice(UiKit.CardEdge, 13f, 13));
            GUI.Box(new Rect(bar.x, bar.y, Mathf.Max(26f, bar.width * Mathf.Clamp01(Data.ipon / (float)g.cost)), bar.height), GUIContent.none, UiKit.Slice(UiKit.Gold, 13f, 13));
            GUI.Label(bar, GameDatabase.Peso(Data.ipon) + " / " + GameDatabase.Peso(g.cost), UiKit.Label(17, UiKit.Brown, TextAnchor.MiddleCenter, true));
            float b3 = (lw - 32f - 20f) / 3f, by = y + 84f;
            if (GUI.Button(new Rect(x + 16f, by, b3, 54f), "+" + GameDatabase.Peso(100), UiKit.ButtonH(54f, UiKit.Green, 20))) PutInIpon(100);
            if (GUI.Button(new Rect(x + 26f + b3, by, b3, 54f), "+" + GameDatabase.Peso(500), UiKit.ButtonH(54f, UiKit.Green, 20))) PutInIpon(500);
            GUI.enabled = Data.ipon > 0;
            if (GUI.Button(new Rect(x + 36f + 2f * b3, by, b3, 54f), Lang.T("Kumuha ", "Take ") + GameDatabase.Peso(100), UiKit.ButtonH(54f, UiKit.Gray, 20))) TakeFromIpon(100);
            GUI.enabled = true;
        }

        // ================================================================== overlays in the stall
        static readonly Vector3[] rainDrops = new Vector3[140];
        static bool rainInit;

        /// <summary>World-space buttons (old trays, birthdays) - drawn with the other world labels.</summary>
        void DrawLifeWorld()
        {
            if (!RealisticProgress) return;
            foreach (var t in Trays.Values)
            {
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                if (!CompactLabels && CanReheat(t)
                    && WorldButton(t.transform.position + Vector3.up * (t.labelHeight + 0.45f), "pot", Lang.T("Initin", "Reheat"), UiKit.Green, SmellsIffy(t) ? -62f : 0f))
                    ReheatTray(t);
                if (!SmellsIffy(t)) continue;
                string id = t.Recipe.id;
                Vector3 at = t.transform.position + Vector3.up * (t.labelHeight + 0.45f);
                if (trayKnownPanis.Contains(id))
                {
                    if (WorldButton(at, "close", CompactLabels ? Lang.T("Itapon", "Toss") : Lang.T("Panis! Itapon", "Sour! Throw out"), UiKit.Red)) ThrowOutTray(t);
                }
                else if (!traySniffedAt.TryGetValue(id, out float when) || Time.time - when > 25f)
                {
                    if (WorldButton(at, "point", CompactLabels ? "?" : Lang.T("Amuyin?", "Sniff it?"), UiKit.Orange)) SniffTray(t);
                }
            }
            DrawStaffLifeButtons();
            DrawBillButtons();
        }

        /// <summary>Screen overlays: rain, the brownout banner, the inspector countdown, the takeout chip.</summary>
        void DrawLifeOverlay(float w)
        {
            if (RainToday && (CurrentPhase == Phase.Prep || CurrentPhase == Phase.Service))
            {
                if (!rainInit)
                {
                    rainInit = true;
                    for (int i = 0; i < rainDrops.Length; i++) rainDrops[i] = new Vector3(Random.value, Random.value, Random.Range(0.6f, 1.4f));
                }
                var tex = Solid(new Color(0.85f, 0.9f, 1f, 0.35f));
                float t = Time.unscaledTime;
                var m = GUI.matrix;
                Vector3 rp = new Vector3(w / 2f, VirtualHeight / 2f, 0f);   // slanted rain, rotated in GUI space
                GUI.matrix = m * Matrix4x4.Translate(rp) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, 12f)) * Matrix4x4.Translate(-rp);
                foreach (var d in rainDrops)
                {
                    float yy = Mathf.Repeat(d.y + t * 0.9f * d.z, 1.1f) - 0.1f;
                    GUI.DrawTexture(new Rect(d.x * (w + 200f) - 100f, yy * VirtualHeight, 2f, 26f * d.z), tex);
                }
                GUI.matrix = m;
            }
            if (BrownoutNow && ActiveModal == Modal.None)
            {
                GUI.DrawTexture(new Rect(0f, 0f, w, VirtualHeight), Solid(new Color(0.05f, 0.04f, 0.08f, 0.22f)));
                string b = Data.powerCut ? Lang.T("PUTOL ANG KURYENTE - bayaran ang bill", "POWER CUT - pay the bill")
                                         : Lang.T("BROWNOUT! Walang electric fan - mainit, mainipin ang customer", "BROWNOUT! No fans - customers get impatient");
                GUI.Box(new Rect(w / 2f - 330f, M + TopH + 80f + BelowTakeoutChip, 660f, 44f), b, UiKit.ButtonSmall(new Color(0.25f, 0.22f, 0.3f), 18));
            }
            if (InspectionComing && ActiveModal == Modal.None)
            {
                int s = Mathf.CeilToInt(Mathf.Max(0f, inspectionDue - Time.time));
                GUI.Box(new Rect(w / 2f - 330f, M + TopH + 130f + BelowTakeoutChip, 660f, 50f),
                        Lang.T("Inspektor ng barangay sa " + s + "s - linisin ang mesa, sahig at lababo!", "Barangay inspector in " + s + "s - clean tables, floor and sink!"),
                        UiKit.ButtonSmall(UiKit.Red, 20));
            }
            DrawTakeoutChip(w);
            DrawTickets(w);
        }
    }
}
