using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Ingredient delivery: order from your phone at any time.
    /// - During the day (prep or lunch): a rider on a scooter brings it to the bodega (storage room)
    ///   after about DeliverySeconds, fee DeliveryFee.
    /// - After closing (closing / upgrades screen): free morning delivery, waiting in the bodega next day.
    /// Tap the box (zoomed into the bodega) to unpack it into the pantry.
    /// </summary>
    public partial class GameManager
    {
        public const int DeliveryFee = 20;
        public const float DeliverySeconds = 15f;
        const float RiderLead = 5f;   // the scooter sets off this long before the box is due

        class Delivery
        {
            public Dictionary<string, int> items;
            public float timeLeft;
            public DeliveryRun run;
        }

        readonly Dictionary<string, int> orderCart = new Dictionary<string, int>();
        readonly List<Delivery> inTransit = new List<Delivery>();
        Vector2 orderScroll;

        bool DayDelivery => CurrentPhase == Phase.Prep || CurrentPhase == Phase.Service;
        public int OrderFeeNow => DayDelivery ? DeliveryFee : 0;
        public int CartTotal => orderCart.Sum(kv => GameDatabase.GetIngredient(kv.Key).price * kv.Value);
        public int CartCount => orderCart.Values.Sum();
        public int InTransitCount => inTransit.Count;
        public int CartOf(string id) => orderCart.TryGetValue(id, out int n) ? n : 0;

        /// <summary>Ingredients already paid for but not in the pantry yet (on the way, boxes waiting, tomorrow morning).</summary>
        public int PendingOf(string id)
        {
            int n = 0;
            foreach (var d in inTransit) if (d.items.TryGetValue(id, out int k)) n += k;
            foreach (var box in Builder.DeliveryBoxes) if (box.items.TryGetValue(id, out int k)) n += k;
            foreach (var e in Data.morningDelivery) if (e.id == id) n += e.value;
            return n;
        }

        // ---- Cart ------------------------------------------------------------------------------
        public bool AddToCart(IngredientDef ing)
        {
            if (Data.money < CartTotal + ing.price + OrderFeeNow)
            {
                Sfx.Play("wrong");
                Toast(Lang.T("Kulang ang pera!", "Not enough money!"));
                return false;
            }
            orderCart[ing.id] = CartOf(ing.id) + 1;
            Sfx.Play("tap");
            return true;
        }

        public void RemoveFromCart(IngredientDef ing)
        {
            int n = CartOf(ing.id);
            if (n <= 1) orderCart.Remove(ing.id); else orderCart[ing.id] = n - 1;
        }

        /// <summary>Adds what is missing for one more batch, counting the pantry, deliveries on the way and the cart.</summary>
        public void AddMissingToCart(RecipeDef r)
        {
            int Have(string id) => GetPantry(id) + PendingOf(id) + CartOf(id);
            int batches = r.ingredients.Min(kv => Have(kv.Key) / kv.Value);
            foreach (var kv in r.ingredients)
            {
                var ing = GameDatabase.GetIngredient(kv.Key);
                while (Have(kv.Key) < kv.Value * (batches + 1))
                    if (!AddToCart(ing)) return;
            }
        }

        public bool PlaceOrder()
        {
            if (orderCart.Count == 0) return false;
            int cost = CartTotal + OrderFeeNow;
            if (Data.money < cost) { Sfx.Play("wrong"); Toast(Lang.T("Kulang ang pera!", "Not enough money!")); return false; }
            Data.money -= cost;
            var items = new Dictionary<string, int>(orderCart);
            orderCart.Clear();
            Sfx.Play("buy");

            if (DayDelivery)
            {
                inTransit.Add(new Delivery { items = items, timeLeft = DeliverySeconds });
                Toast(Lang.T("Naka-order na! Darating sa loob ng " + (int)DeliverySeconds + "s.", "Order placed! Arriving in " + (int)DeliverySeconds + "s."));
            }
            else
            {
                foreach (var kv in items)
                {
                    var e = Data.morningDelivery.Find(x => x.id == kv.Key);
                    if (e != null) e.value += kv.Value;
                    else Data.morningDelivery.Add(new IntEntry { id = kv.Key, value = kv.Value });
                }
                SaveGame(); // paid for, so keep it even if the app closes
                Toast(Lang.T("Naka-order na! Darating bukas ng umaga (libreng delivery).", "Order placed! Arrives tomorrow morning (free delivery)."));
            }
            ActiveModal = Modal.None;
            return true;
        }

        // ---- Arrival ---------------------------------------------------------------------------
        void UpdateDeliveries()
        {
            for (int i = inTransit.Count - 1; i >= 0; i--)
            {
                var d = inTransit[i];
                d.timeLeft -= Time.deltaTime;
                if (d.run == null && d.timeLeft <= RiderLead)
                {
                    d.run = Builder.StartDeliveryRun(slot => BoxDropped(d, slot));
                    Toast(Lang.T("Parating na ang rider!", "The delivery rider is on the way!"));
                }
                // Safety net: if the rider never made it (e.g. destroyed), drop the box anyway.
                else if (d.run == null && d.timeLeft < -20f) BoxDropped(d, -1);
            }
        }

        void BoxDropped(Delivery d, int slot)
        {
            if (!inTransit.Remove(d)) return;
            Builder.SpawnDeliveryBox(d.items, slot);
            Sfx.Play("bell");
            Toast(Lang.T("Dumating ang delivery! Nasa bodega - lumapit at tap ang kahon.", "Delivery is here! It's in the bodega - zoom in and tap the box."));
        }

        /// <summary>Morning: yesterday evening's order is waiting in the bodega.</summary>
        void DeliverMorningOrder()
        {
            if (Data.morningDelivery.Count == 0) return;
            var items = Data.morningDelivery.ToDictionary(e => e.id, e => e.value);
            Data.morningDelivery.Clear();
            Builder.SpawnDeliveryBox(items);
        }

        public void ReceiveBox(DeliveryBox box)
        {
            if (box == null) return;
            foreach (var kv in box.items) AddPantry(kv.Key, kv.Value);
            string list = string.Join(", ", box.items.Select(kv => GameDatabase.GetIngredient(kv.Key).Name + " x" + kv.Value));
            Builder.RemoveDeliveryBox(box);
            Sfx.Play("buy");
            Toast(Lang.T("Naitabi: ", "Put away: ") + list);
        }

        /// <summary>Closing time: anything on the way or still boxed goes straight to the pantry.</summary>
        void ReceiveAllDeliveries()
        {
            foreach (var d in inTransit)
            {
                foreach (var kv in d.items) AddPantry(kv.Key, kv.Value);
                if (d.run != null) Destroy(d.run.gameObject);
            }
            inTransit.Clear();
            Builder.ReleaseAllSlots();
            foreach (var box in Builder.DeliveryBoxes.ToList())
            {
                foreach (var kv in box.items) AddPantry(kv.Key, kv.Value);
                Builder.RemoveDeliveryBox(box);
            }
        }

        // ---- UI --------------------------------------------------------------------------------
        public void OpenOrderScreen()
        {
            if (ActiveModal != Modal.None) return;
            orderCart.Clear();
            ActiveModal = Modal.Order;
            Sfx.Play("tap");
        }

        string OrderButtonLabel()
        {
            string label = Lang.T("Umorder", "Order");
            if (inTransit.Count > 0) label += Lang.T(" (" + inTransit.Count + " parating)", " (" + inTransit.Count + " coming)");
            return label;
        }

        void DrawOrderModal(float w)
        {
            // Swallow taps behind the panel.
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none);
            Rect r = new Rect(12f, 66f, w - 24f, VirtualHeight - 78f);
            Panel(r);
            GUI.Box(r, GUIContent.none, sBox);
            float top = r.y + 10f;
            string when = DayDelivery
                ? Lang.T("Delivery: darating sa " + (int)DeliverySeconds + "s, bayad " + GameDatabase.Peso(DeliveryFee),
                         "Delivery: arrives in " + (int)DeliverySeconds + "s, fee " + GameDatabase.Peso(DeliveryFee))
                : Lang.T("Delivery: bukas ng umaga, libre", "Delivery: tomorrow morning, free");
            GUI.Label(new Rect(r.x + 16, top, r.width - 32, 44), Lang.T("Umorder ng sangkap", "Order ingredients"), sTitle);
            GUI.Label(new Rect(r.x + 16, top + 40, r.width - 32, 30), when, sLabelSmall);

            // Left: ingredient list
            float listW = Mathf.Min(780f, r.width * 0.62f);
            Rect view = new Rect(r.x + 16, top + 76, listW, r.height - 176);
            float rowH = 46f;
            var items = MarketIngredients();
            Rect content = new Rect(0, 0, listW - 30, rowH * items.Count);
            orderScroll = GUI.BeginScrollView(view, orderScroll, content);
            for (int i = 0; i < items.Count; i++)
            {
                var ing = items[i];
                float y = i * rowH;
                string tag = ing.perishable ? Lang.T(" (nasisira)", " (spoils)") : "";
                int pending = PendingOf(ing.id);
                string have = Lang.T("Meron: ", "Have: ") + GetPantry(ing.id) + (pending > 0 ? " (+" + pending + ")" : "");
                GUI.Label(new Rect(0, y + 8, 310, rowH), ing.Name + tag, sLabelSmall);
                GUI.Label(new Rect(310, y + 8, 80, rowH), GameDatabase.Peso(ing.price), sLabelSmall);
                GUI.Label(new Rect(390, y + 8, 150, rowH), have, sLabelSmall);
                int inCart = CartOf(ing.id);
                GUI.enabled = inCart > 0;
                if (GUI.Button(new Rect(540, y + 4, 54, rowH - 8), "-", sButton)) RemoveFromCart(ing);
                GUI.enabled = true;
                GUI.Label(new Rect(600, y + 8, 40, rowH), inCart.ToString(), sLabel);
                if (GUI.Button(new Rect(640, y + 4, 90, rowH - 8), "+", sButton)) AddToCart(ing);
            }
            GUI.EndScrollView();

            // Right: quick add per recipe, cart total, place order
            float rx = r.x + 16 + listW + 20;
            float rw = r.xMax - rx - 16;
            float ry = top + 76;
            GUI.Label(new Rect(rx, ry, rw, 30), Lang.T("Mabilis na dagdag", "Quick add"), sLabel); ry += 34;
            foreach (var rec in UnlockedRecipes)
            {
                if (GUI.Button(new Rect(rx, ry, rw, 46), Lang.T("+ Para sa 1 ", "+ For 1 ") + rec.name, sButton)) AddMissingToCart(rec);
                ry += 54;
            }
            if (Data.loan > 0)
                GUI.Label(new Rect(rx, ry + 4, rw, 30), Lang.T("Utang sa suki: ", "Suki loan: ") + GameDatabase.Peso(Data.loan), sLabelSmall);

            float by = r.yMax - 84f;
            string total = Lang.T("Kabuuan: ", "Total: ") + GameDatabase.Peso(CartTotal) +
                           (OrderFeeNow > 0 ? " + " + GameDatabase.Peso(OrderFeeNow) + Lang.T(" delivery", " delivery") : "") +
                           Lang.T("    Pera: ", "    Money: ") + GameDatabase.Peso(Data.money);
            GUI.Label(new Rect(r.x + 16, by + 14, r.width - 620, 40), total, sLabel);
            if (GUI.Button(new Rect(r.xMax - 580, by, 220, 64), Lang.T("Isara", "Close"), sButton))
            {
                orderCart.Clear();
                ActiveModal = Modal.None;
            }
            GUI.enabled = CartCount > 0;
            if (GUI.Button(new Rect(r.xMax - 344, by, 328, 64), Lang.T("I-order (", "Place order (") + CartCount + ")", sBigButton))
                PlaceOrder();
            GUI.enabled = true;
        }
    }

    /// <summary>A cardboard delivery box waiting in the kitchen.</summary>
    public class DeliveryBox : MonoBehaviour
    {
        public Dictionary<string, int> items = new Dictionary<string, int>();
    }
}
