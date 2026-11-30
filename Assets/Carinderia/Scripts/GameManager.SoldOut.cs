using System.Linq;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Sold-out handling: new customers only order what's left (see CustomerSpawner.GenerateOrder), and a customer
    /// already waiting for a dish that ran out switches to another dish, or drops it. If they end up with nothing,
    /// they leave without hurting your reputation; if they got part of their order, they go pay for that.
    /// </summary>
    public partial class GameManager
    {
        float nextSoldOutCheck;
        /// <summary>Tests turn this off: they hand customers set orders without stocking the trays first.</summary>
        public static bool SoldOutSwaps = true;

        /// <summary>Servings you can still hand out: on the tray, plus a pot cooking or done on a burner.</summary>
        public int StockOf(string id)
        {
            if (id == GameDatabase.RiceId)
            {
                if (RicePot == null) return 0;
                return RicePot.TotalCups + (RicePot.IsCooking ? GameDatabase.RiceCupsPerKilo : 0);
            }
            if (GameDatabase.IsDrink(id)) return GetPantry(id);
            int n = Trays.TryGetValue(id, out var t) && t != null ? t.Servings : 0;
            foreach (var b in Burners)
                if (b != null && b.Recipe != null && b.Recipe.id == id && (b.State == BurnerState.Cooking || b.State == BurnerState.Done))
                    n += b.Recipe.servingsPerBatch;
            return n;
        }

        /// <summary>Stock minus what customers already in line are still waiting for.</summary>
        public int FreeServings(string id, Customer except = null)
        {
            int n = StockOf(id);
            if (Spawner != null)
                foreach (var c in Spawner.Active)
                    if (c != null && c != except && (c.State == CustomerState.Walking || c.State == CustomerState.Queued || c.State == CustomerState.Waiting || c.WaitingAtTable))
                        n -= c.NeededOf(id);
            return n;
        }

        /// <summary>From Update during service: fix up orders that can no longer be served.</summary>
        void CheckSoldOutOrders()
        {
            if (!SoldOutSwaps || CurrentPhase != Phase.Service || Spawner == null || Time.time < nextSoldOutCheck) return;
            nextSoldOutCheck = Time.time + 0.5f;

            foreach (var c in Spawner.Active.ToList())
            {
                if (c == null || (c.State != CustomerState.Waiting && c.State != CustomerState.Queued && c.State != CustomerState.AtTable)) continue;
                bool changed = false;
                foreach (string id in c.NeededItems.ToList())
                {
                    if (StockOf(id) > 0) continue;              // still on the tray or cooking
                    string swap = null;
                    if (GameDatabase.IsDrink(id))   // the other drink, if there's enough
                    {
                        string other = id == GameDatabase.SoftdrinksId ? GameDatabase.GulamanId : GameDatabase.SoftdrinksId;
                        if (FreeServings(other, c) >= c.NeededOf(id)) swap = other;
                    }
                    else if (id != GameDatabase.RiceId)
                    {
                        bool snack = GameDatabase.GetRecipe(id)?.merienda ?? false;   // swap ulam for ulam, snack for snack
                        var options = UnlockedRecipes.Where(r => r.merienda == snack).Select(r => r.id)
                                                     .Where(r => r != id && FreeServings(r, c) >= c.NeededOf(id)).ToList();
                        if (options.Count > 0) swap = options[Random.Range(0, options.Count)];
                    }
                    c.ChangeOrder(id, swap);
                    changed = true;
                    if (c.State == CustomerState.Waiting)
                    {
                        string from = GameDatabase.DisplayName(id);
                        Toast(swap != null
                            ? Lang.T("Ubos na ang " + from + "? Sige, " + GameDatabase.DisplayName(swap) + " na lang.", "Out of " + from + "? Okay, " + GameDatabase.DisplayName(swap) + " instead.")
                            : Lang.T("Ubos na ang " + from + "? Sige, wag na lang.", "Out of " + from + "? Never mind, skip it."));
                    }
                }
                if (!changed) continue;

                if (c.NeededItems.Any()) continue;          // still waiting for something we have
                if (c.State == CustomerState.AtTable)       // restaurant diner: nothing left they want
                {
                    Sfx.Play("leave");
                    c.LeaveTable(false);   // no reputation loss: nothing to sell them
                    Toast(Lang.T("Umalis ang nasa mesa - ubos na ang gusto niya", "A diner left - what they wanted is sold out"));
                    continue;
                }
                if (c.State == CustomerState.Queued)        // still in line, and nothing left they want
                {
                    c.Leave(false);
                    continue;
                }
                // Nothing left to wait for at the food stand.
                if (c.GotAnything)
                {
                    if (PayImmediately) Payment.Open(c); else Spawner.SendToPay(c);
                }
                else
                {
                    Sfx.Play("leave");
                    c.Leave(false);   // no reputation loss: nothing to sell them
                    Toast(Lang.T("Umalis ang customer - ubos na ang gusto niya", "A customer left - what they wanted is sold out"));
                }
            }
        }
    }
}
