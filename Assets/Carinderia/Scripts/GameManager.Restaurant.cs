using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Step 3, restaurant: table service. About half of the dine-in customers skip the counter and walk straight to
    /// a free table. There they wait for someone to take their order, then for the food, and they pay at the table
    /// when they finish (with a service tip that's bigger when they were served quickly). The player does it from
    /// the dining close-up (Take order -> Serve, straight from the trays, rice pot and drinks); a hired waiter does
    /// it on their own. Tablecloths go on every table. Needs the renovation, the dining extension and 4.5 stars.
    /// </summary>
    public partial class GameManager
    {
        public const int RestaurantCost = 15000;
        public const float RestaurantRepNeeded = 4.5f;
        /// <summary>Share of dine-in customers who go straight to a table once you're a restaurant.</summary>
        public const float TableServiceShare = 0.5f;

        public bool CanBecomeRestaurant => !Data.restaurant && Data.renovated && Data.diningExt && Data.reputation >= RestaurantRepNeeded
                                           && ProgressBlocker("restaurant") == null;

        string RestaurantLockText => ProgressBlocker("restaurant") ?? (!Data.renovated ? Lang.T("Renobasyon muna", "Renovate first")
                                   : !Data.diningExt ? Lang.T("Dagdag na kainan muna", "Dining extension first")
                                   : Lang.T("Kailangan ng 4.5 na bituin", "Needs 4.5 stars"));

        void BuyRestaurant()
        {
            if (!CanBecomeRestaurant) return;
            if (RealisticProgress) StartConstruction("restaurant");
            else BuyRestaurantNow();
        }

        void BuyRestaurantNow()
        {
            if (Data.restaurant) return;
            Data.restaurant = true;
            Toast(Lang.T("Restaurant na tayo! May uupo na diretso sa mesa: kunin ang order, tapos ihain.",
                         "We're a restaurant! Some diners now sit right down: take their order, then serve them."));
        }

        public bool Test_BuyRestaurant() => CanBecomeRestaurant && TryBuyUpgrade(RestaurantCost, BuyRestaurant);

        /// <summary>Should this new dine-in customer go straight to a table?</summary>
        public bool WantsTableService(bool dineIn, bool regular) =>
            Data.restaurant && dineIn && !regular && Random.value < TableServiceShare;

        // ---- serving a table ----------------------------------------------------------------------
        /// <summary>Tap on a seated restaurant diner (or their button): take the order, or bring the food.</summary>
        public void TapTableDiner(Customer c)
        {
            if (c == null || c.State != CustomerState.AtTable || CurrentPhase != Phase.Service) return;
            if (!c.OrderTaken)
            {
                c.TakeOrder();
                Toast(Lang.T("Order: ", "Order: ") + OrderText(c));
                return;
            }
            TryServeTable(c, false);
        }

        static string OrderText(Customer c) =>
            string.Join(", ", c.NeededItems.Select(id => GameDatabase.DisplayName(id) + " x" + c.NeededOf(id)));

        /// <summary>Is everything they ordered ready right now (on the trays, in the rice pot, in the cooler)?</summary>
        public bool CanServeTable(Customer c) => c != null && c.OrderTaken && MissingForTable(c).Count == 0;

        List<string> MissingForTable(Customer c)
        {
            var missing = new List<string>();
            foreach (string id in c.NeededItems)
            {
                int n = c.NeededOf(id), have;
                if (id == GameDatabase.RiceId) have = RicePot != null ? RicePot.TotalCups : 0;
                else if (GameDatabase.IsDrink(id)) have = GetPantry(id);
                else have = Trays.TryGetValue(id, out var t) && t != null ? t.Servings : 0;
                if (have < n) missing.Add(id);
            }
            return missing;
        }

        /// <summary>Bring the whole order to the table. False (with a toast for the player) if something isn't ready.</summary>
        public bool TryServeTable(Customer c, bool byWaiter)
        {
            if (c == null || c.State != CustomerState.AtTable || !c.OrderTaken) return false;
            var missing = MissingForTable(c);
            if (missing.Count > 0)
            {
                if (!byWaiter)
                {
                    Sfx.Play("wrong");
                    Toast(Lang.T("Kulang pa: ", "Not ready yet: ") + string.Join(", ", missing.Select(GameDatabase.DisplayName)));
                }
                return false;
            }
            foreach (string id in c.NeededItems.ToList())
            {
                int n = c.NeededOf(id);
                for (int i = 0; i < n; i++)
                {
                    float stars = 2f;
                    if (id == GameDatabase.RiceId) RicePot.TakeCup();
                    else if (GameDatabase.IsDrink(id)) TakeDrink(id);
                    else { Trays[id].Take(out stars); stars = ServeStarsFor(Trays[id], stars); }
                    c.Deliver(id, stars);
                    CountGoalServe(id);
                }
            }
            c.ServeAtTable();
            Sfx.Play("serve");
            if (!byWaiter) Toast(Lang.T("Inihain! \"Salamat po!\"", "Served! \"Thank you!\""), c);
            else c.Say(Lang.T("Salamat po!", "Thank you!"));
            return true;
        }

        /// <summary>Restaurant diners seated at a table and waiting (to order, or for food).</summary>
        List<Customer> WaitingAt(DiningTable t) =>
            Spawner == null ? new List<Customer>()
            : Spawner.Active.Where(c => c != null && c.State == CustomerState.AtTable && c.TableSeat != null && c.TableSeat.table == t).ToList();

        /// <summary>One button per table: "Take order" (purple), "Serve N" (green) or "Need: ..." (gray).
        /// Drawn above the plate / wipe buttons so they never overlap.</summary>
        void DrawTableServiceLabels()
        {
            if (!Data.restaurant || CurrentPhase != Phase.Service || Builder == null) return;
            bool compact = CompactLabels;
            foreach (var t in Builder.Tables)
            {
                var diners = WaitingAt(t);
                if (diners.Count == 0) continue;
                Vector3 at = t.center + Vector3.up * (compact ? 1.55f : 1.95f);
                int toOrder = diners.Count(c => !c.OrderTaken);
                int ready = diners.Count(CanServeTable);
                if (toOrder > 0)
                {
                    if (WorldButton(at, "staff", compact ? toOrder.ToString() : Lang.T("Kunin ang order", "Take order") + (toOrder > 1 ? " x" + toOrder : ""), UiKit.Purple))
                        TapTable(t);
                }
                else if (ready > 0)
                {
                    if (WorldButton(at, "pot", compact ? ready.ToString() : Lang.T("Ihain ", "Serve ") + ready, UiKit.Green)) TapTable(t);
                }
                else
                {
                    var need = diners.SelectMany(MissingForTable).Distinct().Select(GameDatabase.DisplayName).ToList();
                    string text = compact ? null : Lang.T("Kulang: ", "Need: ") + string.Join(", ", need.Take(2)) + (need.Count > 2 ? "..." : "");
                    if (WorldButton(at, "pot", text, UiKit.Gray)) TapTable(t);
                }
            }
        }

        /// <summary>Tap a table's button: take every order not taken yet; otherwise serve everyone whose food is ready.</summary>
        public void TapTable(DiningTable t)
        {
            if (CurrentPhase != Phase.Service) return;
            var diners = WaitingAt(t);
            if (diners.Count == 0) return;
            var untaken = diners.Where(c => !c.OrderTaken).ToList();
            if (untaken.Count > 0)
            {
                foreach (var c in untaken) c.TakeOrder();
                Toast(Lang.T("Order: ", "Order: ") + string.Join("  ·  ", untaken.Select(OrderText)));
                return;
            }
            int servedNow = 0;
            foreach (var c in diners) if (CanServeTable(c) && TryServeTable(c, true)) servedNow++;
            if (servedNow > 0) { Toast(Lang.T("Inihain!", "Served!")); return; }   // each diner says thanks in a bubble
            var need = diners.SelectMany(MissingForTable).Distinct().Select(GameDatabase.DisplayName);
            Sfx.Play("wrong");
            Toast(Lang.T("Kulang pa: ", "Not ready yet: ") + string.Join(", ", need));
        }

        public void OnTableDinerLost(Customer c)
        {
            lost++;
            ReviewLost();
            ReservationLost(c);
            ChangeReputation(-0.15f);
            Sfx.Play("leave");
            c.LeaveTable(false);
            Toast(Lang.T("Umalis ang nasa mesa - walang umasikaso", "A diner left their table - nobody looked after them"));
        }

        /// <summary>A table diner finished: they pay the bill at the table plus a service tip.</summary>
        void PayTableBill(Customer c)
        {
            int bill = c.Total + ServiceChargeOnBill(c);   // + 10% service charge (GameManager.Restaurant2.cs)
            ReservationPaid(c);
            MaybeCritic(c);
            int tip = Mathf.RoundToInt(bill * (0.05f + 0.1f * c.Happiness) * EventTipBonus);
            Data.money += bill + tip;
            dayEarnings += bill;
            dayTips += tip;
            served++;
            Data.totalServed++;
            ChangeReputation(c.Happiness > 0.6f ? 0.05f : -0.05f);
            Vector3 head = c.transform.position + Vector3.up * 1.75f;
            FloatText(head, "+" + GameDatabase.Peso(bill), UiKit.DarkGreen, "coin");
            if (tip > 0) FloatText(head + Vector3.up * 0.35f, "+" + GameDatabase.Peso(tip) + Lang.T(" tip sa serbisyo", " service tip"), UiKit.Gold, "star");
            Sfx.Play("register");
        }
    }
}
