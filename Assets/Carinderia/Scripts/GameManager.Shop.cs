using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Upgrades, tidied up. The list has two tabs: "Stall" and "Recipes". Upgrades that build on each other are
    /// combined into one row each (Kitchen: 3rd burner → kitchen extension; Dining: extra table → dining extension;
    /// Store: renovation → restaurant; Customers: fan → tarp sign), showing the level and only the next step.
    /// Staff and decorations have their own screens, opened from the prep bar (Staff / Decorate) or from the
    /// buttons on the end-of-day Upgrades header, so the Upgrades list stays short.
    /// </summary>
    public partial class GameManager
    {
        int upgradeTab;   // 0 = Stall, 1 = Recipes, 2 = Permits

        // ------------------------------------------------------------------ prep bar layout (shared with the guide)
        const int PrepButtons = 5;   // Upgrades, Staff, Order, Loan, Decorate

        /// <summary>Prep bar button i. Squeezes the buttons if the screen is narrow, so they never run into
        /// the "Open the stall!" button.</summary>
        Rect PrepButtonRect(int i)
        {
            float bw = 84f * K, bh = 62f * K, gap = 10f * K;
            float room = tutOpenRect.width > 0f ? tutOpenRect.x - gap - M : VWNow - M - 400f;
            bw = Mathf.Min(bw, (room - (PrepButtons - 1) * gap) / PrepButtons);
            return new Rect(M + i * (bw + gap), VirtualHeight - M - bh, bw, bh);
        }

        // ------------------------------------------------------------------ the Upgrades list
        void DrawUpgradeRows(Rect area)
        {
            // Tabs
            string[] tabs = RealisticProgress ? new[] { Lang.T("Tindahan", "Stall"), Lang.T("Mga Recipe", "Recipes"), Lang.T("Permit", "Permits") }
                                              : new[] { Lang.T("Tindahan", "Stall"), Lang.T("Mga Recipe", "Recipes") };
            if (upgradeTab >= tabs.Length) upgradeTab = 0;
            float tw = (area.width - 12f * (tabs.Length - 1)) / tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
            {
                bool on = upgradeTab == i;
                if (GUI.Button(new Rect(area.x + i * (tw + 12f), area.y, tw, 52f), tabs[i],
                               UiKit.ButtonH(52, on ? UiKit.Blue : UiKit.Gray, on ? 24 : 22)) && !on)
                {
                    upgradeTab = i;
                    upgradeScroll = Vector2.zero;
                    Sfx.Play("tap");
                }
            }
            area = new Rect(area.x, area.y + 64f, area.width, area.height - 64f);

            float lw = area.width - 24f;
            float contentH = upgradeTab == 0 ? StallTabHeight : upgradeTab == 1 ? RecipesTabHeight : PermitsTabHeight;
            upgradeArea = area;
            UiKit.DragScroll(area, ref upgradeScroll, contentH, "upgrades");
            upgradeScroll = GUI.BeginScrollView(area, upgradeScroll, new Rect(0, 0, lw, contentH));
            if (upgradeTab == 0) DrawStallTab(lw); else if (upgradeTab == 1) DrawRecipesTab(lw); else DrawPermitsTab(lw);
            GUI.EndScrollView();
        }

        float StallTabHeight => ((RealisticProgress ? 7 : 5) + (RealisticProgress && UtangTotal > 0 ? 1 : 0)) * 80f + (Data.renovated ? 72f : 0f) + 76f + (Building ? ChecklistHeight(0) : NextBigUpgradeReqs() is List<Req> r ? ChecklistHeight(r.Count) : 0f);

        /// <summary>Checklist shown under the Store row for the next big step (realistic progress only).</summary>
        List<Req> NextBigUpgradeReqs()
        {
            if (!RealisticProgress || Data.restaurant || Building) return null;
            return Data.renovated ? RestaurantReqs() : RenovationReqs();
        }
        float RecipesTabHeight => GameDatabase.Recipes.Count(rc => rc.unlockCost > 0) * 72f + 3 * 40f;

        void DrawStallTab(float lw)
        {
            float x = 0f, y = 0f;

            // Kitchen: 2 burners → 3rd burner → kitchen extension (4th and 5th)
            int kLv = Data.kitchenExt ? 2 : Data.burners >= 3 ? 1 : 0;
            if (kLv == 0) y = TrackRow(x, y, lw, Lang.T("Kusina", "Kitchen"), kLv, 2, RealisticProgress ? Lang.T("Kalan ng kusinero (ika-3)", "Head cook's stove (3rd)") : Lang.T("Ikatlong kalan", "3rd stove burner"), 1500, () => Data.burners = 3);
            else if (kLv == 1) y = TrackRow(x, y, lw, Lang.T("Kusina", "Kitchen"), kLv, 2, (RealisticProgress ? Lang.T("Dagdag na kusina: 2 pang kalan ng kusinero", "Kitchen extension: 2 more head cook stoves") : Lang.T("Dagdag na kusina: ika-4 at ika-5 na kalan", "Kitchen extension: 4th and 5th burners")), KitchenExtCost, BuyKitchenExt,
                                         null, ProgressBlocker("kitchenExt") != null, ProgressBlocker("kitchenExt"));
            else y = TrackRow(x, y, lw, Lang.T("Kusina", "Kitchen"), kLv, 2, Lang.T("5 kalan", "5 burners"), 0, null);

            // Dining: extra table → dining extension
            int dLv = Data.diningExt ? 2 : Data.extraTable ? 1 : 0;
            if (dLv == 0) y = TrackRow(x, y, lw, Lang.T("Kainan", "Dining"), dLv, 2, Lang.T("Dagdag na mesa (+3 upuan)", "Extra table (+3 seats)"), 900, () => Data.extraTable = true);
            else if (dLv == 1) y = TrackRow(x, y, lw, Lang.T("Kainan", "Dining"), dLv, 2, Lang.T("Dagdag na kainan: 2 mesa (+6 upuan)", "Dining extension: 2 tables (+6 seats)"), DiningExtCost, BuyDiningExt,
                                         null, ProgressBlocker("diningExt") != null, ProgressBlocker("diningExt"));
            else y = TrackRow(x, y, lw, Lang.T("Kainan", "Dining"), dLv, 2, Lang.T("Malaking kainan", "Big dining area"), 0, null);

            // Counter: a 2nd serving spot
            int cLv = Data.counterSlots >= 4 ? 1 : 0;
            y = TrackRow(x, y, lw, Lang.T("Counter", "Counter"), cLv, 1,
                         cLv == 0 ? Lang.T("Ikalawang pwesto (2 customer sabay)", "2nd serving spot (serve 2 at once)") : Lang.T("2 pwesto", "2 serving spots"),
                         cLv == 0 ? 800 : 0, () => Data.counterSlots = 4);

            // Store: renovation → restaurant
            int sLv = Data.restaurant ? 2 : Data.renovated ? 1 : 0;
            if (sLv == 0)
                y = TrackRow(x, y, lw, Lang.T("Tindahan", "Store"), sLv, 2, Lang.T("Renobasyon (+20% presyo, Cozy +2)", "Renovation (+20% prices, Cozy +2)"),
                             RenovationCost, BuyRenovation, null, !CanRenovate, RenovationLockText);
            else if (sLv == 1)
                y = TrackRow(x, y, lw, Lang.T("Tindahan", "Store"), sLv, 2, Lang.T("Restaurant: order sa mesa, may tip, weyter", "Restaurant: table service, tips, a waiter"),
                             RestaurantCost, BuyRestaurant, null, !CanBecomeRestaurant, RestaurantLockText);
            else y = TrackRow(x, y, lw, Lang.T("Tindahan", "Store"), sLv, 2, Lang.T("Restaurant na!", "A restaurant!"), 0, null);
            if (Building)
                y = DrawChecklist(x, y - 4f, lw, Lang.T("Ginagawa: " + (Data.building == "restaurant" ? "restaurant" : "renobasyon") + " — " + Data.buildDaysLeft + " araw pa",
                                                       "Under construction: " + Data.building + " — " + Data.buildDaysLeft + (Data.buildDaysLeft == 1 ? " day left" : " days left")),
                                  new List<Req>());
            else if (NextBigUpgradeReqs() is List<Req> reqs)
                y = DrawChecklist(x, y - 4f, lw, Data.renovated ? Lang.T("Para maging restaurant:", "To become a restaurant:") : Lang.T("Para sa renobasyon:", "For the renovation:"), reqs);
            if (Data.renovated) y = StoreNameRow(x, y - 8f, lw);

            if (RealisticProgress) y = ToolsRow(x, y, lw);   // steamer → fridge → big LPG tank
            if (RealisticProgress) y = PortionRow(x, y, lw);   // serving size: tipid / tama / busog
            if (RealisticProgress) y = ListahanRow(x, y, lw);   // who still owes you (pa-lista)

            // Customers: fan (they wait longer) → tarp sign (more of them)
            int aLv = (Data.hasFan ? 1 : 0) + (Data.hasSignage ? 1 : 0);
            if (!Data.hasFan) y = TrackRow(x, y, lw, Lang.T("Customers", "Customers"), aLv, 2, Lang.T("Electric fan (30% mas matagal maghintay)", "Electric fan (they wait 30% longer)"), 600, () => Data.hasFan = true);
            else if (!Data.hasSignage) y = TrackRow(x, y, lw, Lang.T("Customers", "Customers"), aLv, 2, Lang.T("Tarpaulin na karatula (mas maraming customer)", "Tarp sign (more customers)"), 1000, () => Data.hasSignage = true);
            else y = TrackRow(x, y, lw, Lang.T("Customers", "Customers"), aLv, 2, Lang.T("Fan at karatula", "Fan and sign"), 0, null);

            bool hard = GUI.Toggle(new Rect(x, y + 6, lw, 60), Data.hideChange,
                (Data.hideChange ? "ON  -  " : "OFF  -  ") + Lang.T("Hard mode: itago ang halaga ng sukli", "Hard mode: hide the change amount"),
                UiKit.ButtonH(60, Data.hideChange ? UiKit.Purple : UiKit.Gray, 20));
            if (hard != Data.hideChange) { Data.hideChange = hard; SaveGame(); }
        }

        void DrawRecipesTab(float lw)
        {
            float x = 0f, y = 0f;
            void Header(string fil, string en)
            {
                GUI.Label(new Rect(x + 4f, y + 4f, lw, 30f), Lang.T(fil, en), UiKit.Label(20, UiKit.Muted, TextAnchor.MiddleLeft, true));
                y += 40f;
            }
            System.Action<RecipeDef> row = rec =>
            {
                var captured = rec;
                string label = rec.premium
                    ? rec.name + "  (" + GameDatabase.Peso(GameDatabase.ItemPrice(rec.id)) + Lang.T(" bawat plato)", " a plate)")
                    : rec.merienda ? rec.name + Lang.T("  (benta 3-5 PM)", "  (sells 3-5 PM)") : rec.name;
                y = UpgradeRow(x, y, lw, label, rec.unlockCost, IsUnlocked(rec.id), () =>
                {
                    Data.unlockedRecipes.Add(captured.id);
                    Toast(captured.merienda
                        ? Lang.T("Bagong merienda: " + captured.name + "! May benta na rin mula 3 hanggang 5 PM.", "New merienda: " + captured.name + "! You'll also sell from 3 to 5 PM now.")
                        : Lang.T("Bagong recipe: " + captured.name + "!", "New recipe unlocked: " + captured.name + "!"));
                }, locked: rec.premium && !Data.restaurant, lockedText: Lang.T("Restaurant muna", "Restaurant first"));
            };
            var buyable = GameDatabase.Recipes.Where(r => r.unlockCost > 0).ToList();
            if (buyable.Any(r => !r.merienda && !r.premium)) { Header("Ulam", "Ulam (lunch)"); foreach (var r in buyable.Where(r => !r.merienda && !r.premium)) row(r); }
            if (buyable.Any(r => r.merienda)) { Header("Merienda", "Merienda (3-5 PM)"); foreach (var r in buyable.Where(r => r.merienda)) row(r); }
            if (buyable.Any(r => r.premium)) { Header("Premium", "Premium (restaurant)"); foreach (var r in buyable.Where(r => r.premium)) row(r); }
        }

        /// <summary>One row for a chain of upgrades: name, level pips, and the next step with its Buy button.</summary>
        float TrackRow(float x, float y, float lw, string name, int level, int max, string next, int cost,
                       System.Action apply, System.Action buy = null, bool locked = false, string lockedText = null)
        {
            const float h = 72f;
            UiKit.RowCard(new Rect(x, y, lw, h));
            GUI.Label(new Rect(x + 16f, y + 6f, 220f, 30f), name, UiKit.Label(22, UiKit.Brown, TextAnchor.MiddleLeft, true));
            for (int i = 0; i < max; i++)
                GUI.Box(new Rect(x + 18f + i * 26f, y + 42f, 18f, 18f), GUIContent.none,
                        UiKit.Slice(i < level ? UiKit.Gold : UiKit.CardEdge, 9f, 9));
            bool done = level >= max;
            GUI.Label(new Rect(x + 190f, y + 4f, lw - 190f - 250f, h - 10f), (done ? "" : Lang.T("Susunod: ", "Next: ")) + next,
                      UiKit.Label(19, done ? UiKit.DarkGreen : UiKit.Brown, TextAnchor.MiddleLeft));
            var br = new Rect(x + lw - 240f, y + 6f, 232f, 60f);
            if (done)
            {
                UiKit.DrawIcon(new Rect(br.x + 4f, br.y + 13f, 34f, 34f), "check", UiKit.DarkGreen);
                GUI.Label(new Rect(br.x + 44f, br.y, 190f, 60f), Lang.T("Kumpleto", "Maxed out"), UiKit.Label(22, UiKit.DarkGreen, TextAnchor.MiddleLeft, true));
            }
            else if (locked)
            {
                UiKit.DrawIcon(new Rect(br.x + 4f, br.y + 16f, 28f, 28f), "upgrade", UiKit.Muted);
                GUI.Label(new Rect(br.x + 38f, br.y, 196f, 60f), lockedText + "\n" + GameDatabase.Peso(cost), UiKit.Label(17, UiKit.Muted, TextAnchor.MiddleLeft, true));
            }
            else
            {
                bool prev = GUI.enabled;
                GUI.enabled = prev && Data.money >= cost;
                if (Data.money >= cost && Event.current.type == EventType.Repaint) NoteTutorialBuyButton(br);
                if (GUI.Button(br, Lang.T("Bili ", "Buy ") + GameDatabase.Peso(cost), UiKit.ButtonH(60, UiKit.Green, 22)))
                {
                    if (buy != null) buy();
                    else TryBuyUpgrade(cost, apply);
                }
                GUI.enabled = prev;
            }
            return y + h + 8f;
        }

        // ------------------------------------------------------------------ Staff screen
        Vector2 staffScroll;

        public void OpenStaffScreen()
        {
            if (ActiveModal != Modal.None || (CurrentPhase != Phase.Prep && CurrentPhase != Phase.Upgrades)) return;
            ActiveModal = Modal.Staff;
            Sfx.Play("tap");
        }

        void DrawStaffModal(float w)
        {
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.55f), 2f, 2));
            float pw = Mathf.Min(900f, w - 40f), ph = Mathf.Min(760f, VirtualHeight - 40f);
            Rect r = new Rect(w / 2f - pw / 2f, VirtualHeight / 2f - ph / 2f, pw, ph);
            string sub = Lang.T("Sahod araw-araw: ", "Daily wages: ") + GameDatabase.Peso(DailyWages) + "   ·   " + Lang.T("Pera: ", "Money: ") + GameDatabase.Peso(Data.money);
            if (UiKit.PanelWithHeader(r, "Staff", sub, UiKit.DarkGreen, "staff")) { ActiveModal = Modal.None; return; }
            float x = 0f, lw = pw - 56f, y = 0f;
            string day = Lang.T("/araw", "/day");
            // The list scrolls (7 staff + the looks button); the newer ones need the store to grow first.
            var area = new Rect(r.x + 28f, r.y + 112f, lw, r.yMax - 20f - (r.y + 112f));
            float contentH = 8 * 72f + 80f;
            UiKit.DragScroll(area, ref staffScroll, contentH, "staff");
            staffScroll = GUI.BeginScrollView(area, staffScroll, new Rect(0, 0, lw, contentH));
            y = UpgradeRow(x, y, lw, Lang.T("Tagalinis: pinggan, mesa, kalat  (", "Cleaner: plates, tables, spills  (") + GameDatabase.Peso(GameDatabase.CleanerWage) + day + ")",
                           GameDatabase.CleanerHire, Data.staffCleaner, () => Data.staffCleaner = true, Lang.T("Naka-hire", "Hired"));
            y = UpgradeRow(x, y, lw, Lang.T("Taga-bodega: nagtatabi ng delivery  (", "Stocker: unpacks deliveries  (") + GameDatabase.Peso(GameDatabase.StockerWage) + day + ")",
                           GameDatabase.StockerHire, Data.staffStocker, () => Data.staffStocker = true, Lang.T("Naka-hire", "Hired"));
            y = UpgradeRow(x, y, lw, Lang.T("Tagasaing: laging may kanin  (", "Rice cook: keeps rice going  (") + GameDatabase.Peso(GameDatabase.CookWage) + day + ")",
                           GameDatabase.CookHire, Data.staffCook, () => Data.staffCook = true, Lang.T("Naka-hire", "Hired"));
            y = UpgradeRow(x, y, lw, Lang.T("Weyter: order at hain sa mesa  (", "Waiter: takes orders, serves tables  (") + GameDatabase.Peso(GameDatabase.WaiterWage) + day + ")",
                           GameDatabase.WaiterHire, Data.staffWaiter, () => Data.staffWaiter = true, Lang.T("Naka-hire", "Hired"),
                           locked: !Data.restaurant, lockedText: Lang.T("Restaurant muna", "Restaurant first"));
            y = UpgradeRow(x, y, lw, Lang.T("Taga-hain: naghahain sa counter  (", "Server: serves at the counter  (") + GameDatabase.Peso(GameDatabase.ServerWage) + day + ")",
                           GameDatabase.ServerHire, Data.staffServer, () => Data.staffServer = true, Lang.T("Naka-hire", "Hired"),
                           locked: HireBlocker(StaffRole.Server) != null, lockedText: HireBlocker(StaffRole.Server));
            y = UpgradeRow(x, y, lw, Lang.T("Kahera: bayad at sukli  (", "Cashier: payment and change  (") + GameDatabase.Peso(GameDatabase.CashierWage) + day + ")",
                           GameDatabase.CashierHire, Data.staffCashier, () => Data.staffCashier = true, Lang.T("Naka-hire", "Hired"),
                           locked: HireBlocker(StaffRole.Cashier) != null, lockedText: HireBlocker(StaffRole.Cashier));
            y = UpgradeRow(x, y, lw, Lang.T("Kusinero: nagluluto ng ulam  (", "Head cook: cooks the ulam  (") + GameDatabase.Peso(GameDatabase.HeadCookWage) + day + ")",
                           GameDatabase.HeadCookHire, Data.staffHeadCook, () => Data.staffHeadCook = true, Lang.T("Naka-hire", "Hired"),
                           locked: HireBlocker(StaffRole.HeadCook) != null, lockedText: HireBlocker(StaffRole.HeadCook));

            bool anyStaff = StaffCount > 0;
            bool canDress = anyStaff && CurrentPhase == Phase.Prep && CanDecorate;
            string dress = !anyStaff ? Lang.T("Itsura ng staff (mag-hire muna)", "Edit staff looks (hire first)")
                         : CurrentPhase != Phase.Prep ? Lang.T("Itsura ng staff (sa umaga)", "Edit staff looks (in the morning)")
                         : Lang.T("Ayusin ang itsura ng staff", "Edit staff looks");
            bool prev = GUI.enabled;
            GUI.enabled = prev && canDress;
            bool look = GUI.Button(new Rect(x, y + 4f, lw, 64f), dress, UiKit.ButtonH(64, UiKit.Teal, 22));
            GUI.enabled = prev;
            GUI.EndScrollView();
            if (look)
            {
                ActiveModal = Modal.None;
                OpenStaffLook();
            }
        }

        // ------------------------------------------------------------------ Decorate screen
        public void OpenDecorScreen()
        {
            if (ActiveModal != Modal.None || (CurrentPhase != Phase.Prep && CurrentPhase != Phase.Upgrades)) return;
            ActiveModal = Modal.Decor;
            Sfx.Play("tap");
        }

        void DrawDecorModal(float w)
        {
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.55f), 2f, 2));
            float pw = Mathf.Min(900f, w - 40f), ph = Mathf.Min(500f, VirtualHeight - 40f);
            Rect r = new Rect(w / 2f - pw / 2f, VirtualHeight / 2f - ph / 2f, pw, ph);
            string sub = Lang.T("Cozy = mas malaking tip   ·   Pera: ", "Cozy = bigger tips   ·   Money: ") + GameDatabase.Peso(Data.money);
            if (UiKit.PanelWithHeader(r, Lang.T("Dekorasyon", "Decorate the store"), sub, UiKit.Pink, "star")) { ActiveModal = Modal.None; return; }
            float x = r.x + 28f, lw = pw - 56f, y = r.y + 112f;

            bool canArrange = CurrentPhase == Phase.Prep && CanDecorate;
            bool prev = GUI.enabled;
            GUI.enabled = prev && canArrange;
            string arrange = canArrange ? Lang.T("Ayusin at dekorasyunan ang tindahan", "Arrange and decorate the store")
                                        : Lang.T("Ayusin ang tindahan (sa umaga)", "Arrange the store (in the morning)");
            if (GUI.Button(new Rect(x, y, lw, 64f), arrange, UiKit.ButtonH(64, UiKit.Pink, 22))) EnterDecorMode();
            GUI.enabled = prev;
            y += 80f;

            y = UpgradeRow(x, y, lw, Lang.T("Halaman sa paso (Cozy +1: +10% tip)", "Potted plants (Cozy +1: +10% tips)"), 300, Data.decorPlants, () => Data.decorPlants = true);
            y = UpgradeRow(x, y, lw, Lang.T("Lumang TV para sa kumakain (Cozy +1)", "Old TV for diners (Cozy +1)"), 900, Data.decorTv, () => Data.decorTv = true);
            y = UpgradeRow(x, y, lw, Lang.T("Christmas lights sa harap (Cozy +1)", "String lights out front (Cozy +1)"), 400, Data.decorLights, () => Data.decorLights = true);
        }
    }
}
