using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// The kitchen, more like a real carinderia:
    ///  - Hot food: ulam cools down on the counter. Cold food is served one star lower (smaller tips, less
    ///    reputation). A fresh batch warms the tray up again. The steamer upgrade keeps food hot much longer.
    ///  - LPG gas: every batch uses gas. When the tank runs out the spare tank is swapped in; with no spare the
    ///    stoves can't be lit, so buy "LPG tank" in Order. The big 50 kg tank upgrade lasts twice as long.
    ///  - Fridge (also comes with the kitchen extension): ulam spoils half as fast, and leftover ulam and fresh ingredients keep overnight instead of being thrown out (leftovers come
    ///    back cold the next day, so warm them with a new batch or sell them a little cheaper in stars).
    /// </summary>
    public partial class GameManager
    {
        public const string LpgId = "lpg";
        public const float GasPerBatch = 10f;            // a full tank = 10 batches (20 with the big tank)
        public const int SteamerCost = 1200, FridgeCost = 2500, BigTankCost = 1800;
        public const float HotSecondsPlain = 75f, HotSecondsSteamer = 200f;

        public float HotSeconds => Data.hasSteamer ? HotSecondsSteamer : HotSecondsPlain;
        float GasCapacity => Data.bigTank ? 200f : 100f;
        public float GasPercent => Mathf.Clamp01(Data.gas / GasCapacity);
        bool coldToastShown;

        /// <summary>Gas for one batch: true if the stove can be lit (swaps in the spare tank when needed).</summary>
        bool UseGasForBatch(float amount = GasPerBatch)
        {
            if (!RealisticProgress) return true;
            if (Data.gas < amount && GetPantry(LpgId) > 0)
            {
                AddPantry(LpgId, -1);
                Data.gas = GasCapacity;
                Toast(Lang.T("Naubos ang gas, kinabit ang bagong tangke ng LPG.", "The gas ran out, so you hooked up the spare LPG tank."));
            }
            if (Data.gas < amount)
            {
                Sfx.Play("wrong");
                Toast(Lang.T("Ubos na ang gas! Bumili ng \"LPG tank\" sa Order.", "Out of gas! Buy an \"LPG tank\" in Order."));
                return false;
            }
            Data.gas -= amount;
            if (CurrentPhase == Phase.Prep && openTasksDone.Add("gas")) gasOpenedByCooking = true;   // you opened the gas to cook
            if (Data.gas < GasPerBatch && GetPantry(LpgId) == 0)
                Toast(Lang.T("Paubos na ang gas! Bumili ng LPG tank sa Order.", "Gas is almost out! Buy an LPG tank in Order."));
            return true;
        }

        /// <summary>A tray served cold: one star less, and a one-time tip about the steamer.</summary>
        public float ServeStarsFor(DishTray tray, float stars)
        {
            if (!RealisticProgress || tray == null) return stars;
            if (IsSpoiled(tray)) return SpoiledServe(tray, stars);   // panis (GameManager.Life.cs)
            stars = SpecialtyStars(tray, PortionStars(stars));        // your own twist tastes better (Recipe Lab)
            if (tray.Heat > 0f) return stars;
            if (!coldToastShown)
            {
                coldToastShown = true;
                Toast(Data.hasSteamer ? Lang.T("Malamig na ang ulam! Magluto ng bago para uminit.", "That food was cold! Cook a fresh batch to warm it up.")
                                      : Lang.T("Malamig na ang ulam - mas kaunti ang tip. Bumili ng steamer sa Upgrades.", "That food was cold - smaller tips. Get a steamer in Upgrades."));
            }
            return Mathf.Max(1f, stars - 1f);
        }

        /// <summary>Closing: with a fridge, leftover ulam (up to a tray each) and fresh ingredients keep overnight.</summary>
        void StoreLeftoversInFridge()
        {
            Data.fridge.Clear();
            if (!Data.HasFridge) return;
            foreach (var t in Trays.Values)
                if (t.Recipe != null && t.Servings > 0)
                    Data.fridge.Add(new IntEntry { id = t.Recipe.id, value = Mathf.Min(t.Servings, 12) });
        }

        /// <summary>Morning: yesterday's leftovers come out of the fridge, cold.</summary>
        void TakeLeftoversFromFridge()
        {
            if (Data.fridge.Count == 0) return;
            int n = 0;
            foreach (var e in Data.fridge)
                if (Trays.TryGetValue(e.id, out var t)) { t.Add(e.value, 2); t.Heat = 0f; n += e.value; }
            Data.fridge.Clear();
            if (n > 0) Toast(Lang.T("Inilabas sa ref ang " + n + " na tirang ulam (malamig pa).", n + " leftover servings came out of the fridge (still cold)."));
        }

        /// <summary>Kitchen close-up: the gas gauge over the LPG tank.</summary>
        void DrawGasGauge()
        {
            if (!RealisticProgress || Builder == null || Rig == null || Rig.View != CameraView.Kitchen) return;
            float pct = GasPercent;
            int spare = GetPantry(LpgId);
            Color c = pct > 0.3f ? UiKit.Card : pct > 0.1f ? UiKit.Yellow : UiKit.Red;
            WorldChip(Builder.LpgTankPos + Vector3.up * 1.2f, null, Lang.T("Gas ", "Gas ") + Mathf.RoundToInt(pct * 100f) + "%" + (spare > 0 ? "  +" + spare : ""), c, pct <= 0.1f);
        }

        // ------------------------------------------------------------------ the Kitchen tools row (Upgrades > Stall)
        float ToolsRow(float x, float y, float lw)
        {
            int lv = (Data.dishRack ? 1 : 0) + (Data.hasSteamer ? 1 : 0) + (Data.HasFridge ? 1 : 0) + (Data.bigTank ? 1 : 0);
            string tools = Lang.T("Gamit sa kusina", "Kitchen tools");
            if (!Data.dishRack)
                return TrackRow(x, y, lw, tools, lv, 4, Lang.T("Dagdag na pinggan (+8) at patuyuan", "Dish rack and 8 more plates"), DishRackCost, () => Data.dishRack = true);
            if (!Data.hasSteamer)
                return TrackRow(x, y, lw, tools, lv, 4, Lang.T("Steamer: mainit ang ulam nang mas matagal", "Steamer: keeps food hot much longer"), SteamerCost, () => Data.hasSteamer = true);
            if (!Data.HasFridge)
                return TrackRow(x, y, lw, tools, lv, 4, Lang.T("Ref: hindi agad napapanis, tira buo kinabukasan", "Fridge: food spoils slower and keeps overnight"), FridgeCost, () => Data.hasFridge = true);
            if (!Data.bigTank)
                return TrackRow(x, y, lw, tools, lv, 4, Lang.T("Malaking LPG (50 kg): doble ang tagal", "Big LPG tank (50 kg): lasts twice as long"), BigTankCost,
                                () => { Data.bigTank = true; Data.gas = Mathf.Min(Data.gas * 2f, 200f); });
            return TrackRow(x, y, lw, tools, lv, 4, Lang.T("Pinggan, steamer, ref at malaking LPG", "Plates, steamer, fridge and big LPG tank"), 0, null);
        }
    }
}
