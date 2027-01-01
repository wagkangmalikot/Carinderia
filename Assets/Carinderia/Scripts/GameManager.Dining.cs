using System.Linq;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Why dine-in is worth it:
    ///  - dine-in customers order bigger (more often two ulam and extra rice; see CustomerSpawner.GenerateOrder)
    ///  - halfway through some wave for "one more" rice or ulam: tap them with it selected, paid on the spot
    ///  - a clean dining area earns a dine-in tip when they leave, bigger with Cozy decorations and the fan
    ///  - a happy meal at a clean table adds more reputation than take-out
    ///  - the extra table (Upgrades) seats 3 more
    /// </summary>
    public partial class GameManager
    {
        public const int DinerTipBase = 8, DinerTipPerCozy = 4, DinerTipFan = 3;

        /// <summary>What a diner asks for as "one more": rice if there's any, else an ulam that's on a tray. Null = nothing to offer.</summary>
        public string PickDinerExtra()
        {
            if (CurrentPhase != Phase.Service) return null;
            // a cold drink sometimes
            var drinks = GameDatabase.DrinkIds.Where(d => GetPantry(d) > 0).ToList();
            if (drinks.Count > 0 && Random.value < 0.3f) return drinks[Random.Range(0, drinks.Count)];
            bool rice = RicePot != null && RicePot.TotalCups > 0;
            var dishes = Trays.Where(kv => kv.Value != null && kv.Value.Servings > 0 && kv.Value.gameObject.activeInHierarchy).Select(kv => kv.Key).ToList();
            if (rice && (dishes.Count == 0 || Random.value < 0.65f)) return GameDatabase.RiceId;
            return dishes.Count > 0 ? dishes[Random.Range(0, dishes.Count)] : null;
        }

        /// <summary>Tap on an eating customer: hand them the extra they asked for. Paid right away (no change needed).</summary>
        void ServeExtraTo(Customer c)
        {
            if (CurrentPhase != Phase.Service || c.ExtraWant == null) return;
            if (string.IsNullOrEmpty(SelectedItem))
            {
                Toast(Lang.T("Pumili muna ng " + GameDatabase.DisplayName(c.ExtraWant) + ", tapos tap ang customer.", "Pick up " + GameDatabase.DisplayName(c.ExtraWant) + " first, then tap the customer."));
                return;
            }
            if (SelectedItem != c.ExtraWant)
            {
                c.Frown();
                Sfx.Play("wrong");
                Toast(Lang.T("\"" + GameDatabase.DisplayName(c.ExtraWant) + " po ang hiningi ko!\"", "\"I asked for " + GameDatabase.DisplayName(c.ExtraWant) + "!\""), c);
                return;
            }
            if (SelectedItem == GameDatabase.RiceId)
            {
                if (!RicePot.TakeCup()) { Toast(Lang.T("Ubos na ang kanin!", "Out of rice!")); return; }
            }
            else if (GameDatabase.IsDrink(SelectedItem))
            {
                if (!TakeDrink(SelectedItem)) return;
            }
            else if (!Trays.TryGetValue(SelectedItem, out DishTray tray) || !tray.Take(out _))
            {
                Toast(Lang.T("Ubos na!", "Sold out!")); return;
            }
            int price = GameDatabase.ItemPrice(SelectedItem);
            Data.money += price;
            dayEarnings += price;
            CountGoalServe(SelectedItem);
            c.GiveExtra();
            Sfx.Play("register");
            FloatText(c.transform.position + Vector3.up * 1.6f, "+" + GameDatabase.Peso(price), UiKit.DarkGreen, "coin");
            Toast(Lang.T("\"Salamat!\" Dagdag na benta: ", "\"Thanks!\" Extra sale: ") + GameDatabase.Peso(price), c);
        }

        /// <summary>Hand out one drink from the pantry (cooler / jug). False (with a toast) when out.</summary>
        public bool TakeDrink(string id)
        {
            if (GetPantry(id) <= 0)
            {
                Toast(Lang.T("Ubos na ang " + GameDatabase.DisplayName(id) + "! Umorder sa \"Umorder\".", "Out of " + GameDatabase.DisplayName(id) + "! Order more."));
                return false;
            }
            AddPantry(id, -1);
            Sfx.Play(id == GameDatabase.SoftdrinksId ? "bottle_open" : "pour");
            return true;
        }

        /// <summary>A diner stands up: dine-in tip if the place was clean, and extra reputation for a happy meal.</summary>
        public void OnDinerFinished(Customer c, Seat seat)
        {
            if (c.TableService) PayTableBill(c);   // restaurant: they pay at the table
            if (c.SatAtCleanPlace)
            {
                int tip = RatedTip(DinerTipBase + DinerTipPerCozy * Data.Cozy + (Data.hasFan ? DinerTipFan : 0));
                Data.money += tip;
                dayTips += tip;
                FloatText(c.transform.position + Vector3.up * 1.6f, "+" + GameDatabase.Peso(tip) + Lang.T(" tip sa linis", " clean-table tip"), UiKit.Gold, "star");
                if (c.Happiness > 0.6f) ChangeReputation(0.04f);   // a nice sit-down meal gets talked about
                Sfx.Play("coin", 0.7f);
            }
        }
    }
}
