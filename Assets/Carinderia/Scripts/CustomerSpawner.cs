using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Spawns customers into free counter slots during the lunch rush. When every slot is taken they
    /// line up single file behind the middle of the counter (up to MaxQueue); the front of the line
    /// steps up as soon as a slot frees.
    /// </summary>
    public partial class CustomerSpawner : MonoBehaviour
    {
        public const float BasePatience = 50f;
        public const int MaxQueue = 6;
        public int SlotCount => slots.Length;
        const float QueueGap = 0.75f;
        static readonly string[] CustomerModels = CustomerLook.AllTypes;

        public bool Spawning;
        public IReadOnlyList<Customer> Active { get { Cleanup(); return active; } }
        public int ActiveCount { get { Cleanup(); return active.Count; } }
        /// <summary>Customers at the counter waiting for food or change.</summary>
        public int WaitingCount
        {
            get
            {
                Cleanup();
                int n = 0;
                foreach (var c in active) if (c.State == CustomerState.Waiting || c.State == CustomerState.Paying) n++;
                return n;
            }
        }

        readonly List<Customer> active = new List<Customer>();
        readonly List<Customer> queue = new List<Customer>();
        bool queueDirty;
        public int QueueCount { get { Cleanup(); return queue.Count; } }
        public IReadOnlyList<Customer> Queue { get { Cleanup(); return queue; } }
        Customer[] slots = new Customer[0];
        float nextSpawn;

        public void Begin(int slotCount)
        {
            ClearAll();
            slots = new Customer[slotCount];
            Spawning = true;
            nextSpawn = Time.time + 2f;
        }

        // ---- Guests that come on purpose: a suki's companions, a jeepney full of workers (GameManager.Visits.cs)
        public class GuestSpec
        {
            public string model;                        // e.g. "Customer_Worker"; null = random
            public string fil, en;                      // what they say on arrival
            public bool takeout;                        // eat-and-run (jeepney passengers mostly)
            public System.Action<Customer> onSpawn;     // told who they are once they walk in
            public System.Action onGiveUp;              // never got in (line full / nothing left to sell)
            public int tries;
        }
        readonly List<GuestSpec> guests = new List<GuestSpec>();
        float nextGuest;
        public int GuestsWaiting => guests.Count;

        /// <summary>Send these people in one after another (about a second apart), ahead of the usual crowd.</summary>
        public void QueueGuests(IEnumerable<GuestSpec> list)
        {
            guests.AddRange(list);
            if (nextGuest < Time.time + 0.8f) nextGuest = Time.time + 0.8f;
        }

        void SpawnGuests()
        {
            if (guests.Count == 0 || !Spawning || Time.time < nextGuest) return;
            var g = guests[0];
            var c = TrySpawn(null, false, g.model, g.takeout, true);
            if (c == null && ++g.tries < 6) { nextGuest = Time.time + 1.5f; return; }   // line full: wait a bit
            guests.RemoveAt(0);
            nextGuest = Time.time + 0.9f;
            if (c == null) { g.onGiveUp?.Invoke(); return; }   // couldn't fit them in: they went elsewhere
            if (!string.IsNullOrEmpty(g.fil)) c.Say(Lang.T(g.fil, g.en), 4f);
            g.onSpawn?.Invoke(c);
        }

        void Update()
        {
            Cleanup();
            AdvanceQueue();
            SpawnGuests();
            if (!Spawning || Time.time < nextSpawn) return;
            TrySpawn();

            var gm = GameManager.Instance;
            var data = gm.Data;
            float interval = Mathf.Lerp(11f, 5f, data.reputation / 5f);
            if (data.hasSignage) interval *= 0.85f;
            if (data.diningExt) interval *= 0.9f;   // bigger store: a few more people come in
            if (data.restaurant) interval *= 0.9f;  // a restaurant draws a bigger crowd
            interval *= gm.RatingGap;                           // star level: quiet stalls wait longer
            interval /= gm.EventCrowd * gm.LifeCrowd;          // payday / fiesta: more people
            if (gm.IsMerienda) interval *= 1.25f;   // merienda is a smaller rush
            nextSpawn = Time.time + interval * Random.Range(0.8f, 1.2f);
        }

        void Cleanup()
        {
            active.RemoveAll(c => c == null);
            CleanPayLine();
            if (queue.RemoveAll(c => c == null || !c.InQueue) > 0) queueDirty = true;   // someone gave up
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] == null || !slots[i].InLine) slots[i] = null;
        }

        // ---- Payment line: after the food stand, customers line up at the cashier -------------------
        readonly List<Customer> payLine = new List<Customer>();
        public int PayLineCount { get { CleanPayLine(); return payLine.Count; } }
        public Customer PayFront { get { CleanPayLine(); return payLine.Count > 0 ? payLine[0] : null; } }

        /// <summary>Order complete: leave the food spot (the next in line steps up) and join the cashier line.</summary>
        public void SendToPay(Customer c)
        {
            if (c.Slot >= 0 && c.Slot < slots.Length && slots[c.Slot] == c) slots[c.Slot] = null;
            CleanPayLine();
            payLine.Add(c);
            c.GoToPayLine(PayPosition(payLine.Count - 1, GameManager.Instance.Builder), payLine.Count == 1);
            AdvanceQueue();
        }

        void CleanPayLine()
        {
            if (payLine.RemoveAll(c => c == null || c.State != CustomerState.ToPay && c.State != CustomerState.Paying) == 0) return;
            for (int i = 0; i < payLine.Count; i++)
                if (payLine[i].State == CustomerState.ToPay) payLine[i].MoveInPayLine(PayPosition(i, GameManager.Instance.Builder), i == 0);
        }

        /// <summary>Front of the payment line stands at the cashier; the rest wait beside it, away from the food.</summary>
        static Vector3 PayPosition(int i, StallBuilder layout)
        {
            if (layout.CustomerSlotX == 0f)   // grey-box layout: a short line off to the right
                return new Vector3(2.6f + i * 0.9f, layout.CustomerY, layout.CustomerSlotZ - 0.4f);
            if (i == 0) return new Vector3(layout.CustomerSlotX, layout.CustomerY, layout.CustomerSlotZ);
            return new Vector3(layout.CustomerSlotX + 0.85f * i, layout.CustomerY, layout.CustomerSlotZ - 0.4f);
        }

        Customer TrySpawn(Dictionary<string, int> forcedOrder = null, bool forceTable = false,
                          string modelOverride = null, bool forceTakeout = false, bool isGuest = false)
        {
            var gm = GameManager.Instance;
            int free = FreeSlot();
            bool queued = free < 0;
            // Restaurant: some dine-in customers go straight to a free table (decided below), so a full line
            // only turns away the ones who'd queue at the counter.
            if (queued && queue.Count >= MaxQueue && !gm.Data.restaurant) return null; // line is too long; they walk by

            var layout = gm.Builder;
            bool fromLeft = Random.value < 0.5f;
            Vector3 spawn = new Vector3(fromLeft ? -11f : 11f, layout.CustomerY, layout.StreetZ);
            Vector3 exit = new Vector3(fromLeft ? 11f : -11f, layout.CustomerY, layout.StreetZ);

            GameObject go;
            bool isModel = false;
            string pick = modelOverride ?? CustomerModels[Random.Range(0, CustomerModels.Length)];
            var regular = forcedOrder == null && !isGuest && !gm.IsMerienda ? gm.PickRegular() : null;
            if (regular != null && gm.FreeServings(regular.favorite) <= 0) regular = null;   // their usual is sold out today
            float dineChance = gm.IsMerienda ? 0.3f : gm.TodayEvent == DayEvent.Fiesta ? 0.75f : 0.6f;
            if (gm.RainToday) dineChance *= 0.55f;   // rainy day: most people take it home (GameManager.Visits.cs)
            bool dineIn = !forceTakeout && (forceTable || Random.value < dineChance);   // decided first: dine-in customers order bigger
            Seat table = null;
            // Sitting down needs a clean plate. No plate = no table: they queue at the counter, and if they still
            // wanted to eat here they take it to go when they pay (GameManager: "No clean plates!").
            bool plateFree = gm.PlateFreeForDineIn || (forceTable && forcedOrder != null);   // tests force a table with a set order
            if (plateFree && !forceTakeout && (forceTable || gm.WantsTableService(dineIn, regular != null))) table = layout.FreeSeatNear(spawn);
            if (table == null && queued && queue.Count >= MaxQueue) return null;   // no table, and the line is too long
            var order = forcedOrder ?? (regular == null ? GenerateOrder(gm, dineIn) : null);
            if (forcedOrder == null && regular == null && order == null) return null;      // nothing left to sell: they walk by
            if (regular != null)
            {
                pick = regular.model;
                order = new Dictionary<string, int> { { regular.favorite, 1 } };
                if (gm.FreeServings(GameDatabase.RiceId) > 0) order[GameDatabase.RiceId] = 1;
            }
            if (layout.UsingModels && ModelLibrary.Has(pick))
            {
                go = new GameObject("Customer (" + pick + ")");
                var look = ModelLibrary.Spawn(pick, go.transform, Vector3.zero, 0f, Vector3.one);
                // Regulars keep their designed look (so you know them); everyone else gets their own face and colours.
                CustomerLook.Apply(look, pick, Random.Range(int.MinValue, int.MaxValue), regular != null);
                var cap = go.AddComponent<CapsuleCollider>();
                cap.center = new Vector3(0f, 0.72f, 0f);   // chibi: ~1.45 m tall
                cap.height = 1.45f;
                cap.radius = 0.32f;
                isModel = true;
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.name = "Customer";
                go.transform.localScale = new Vector3(0.8f, 0.9f, 0.8f);
            }
            go.transform.position = spawn;

            float patience = BasePatience * (gm.Data.hasFan ? 1.3f : 1f);
            var c = go.AddComponent<Customer>();
            Sfx.Play("bell", 0.8f);
            if (table != null)   // restaurant: straight to the table
            {
                c.Init(order, spawn, exit, patience * 1.2f, -1, isModel, isModel ? pick : null);
                table.occupant = c;
                c.GoToTable(table, layout.PathToSeat(spawn, table));
                active.Add(c);
                return c;
            }
            if (queued)
            {
                c.Init(order, QueuePosition(queue.Count, layout), exit, patience, -1, isModel, isModel ? pick : null, true);
                queue.Add(c);
            }
            else
            {
                c.Init(order, SlotPosition(free, slots.Length, layout), exit, patience, free, isModel, isModel ? pick : null);
                slots[free] = c;
            }
            if (forcedOrder == null) c.SetDineIn(dineIn);
            if (regular != null) c.MakeRegular(regular.id, regular.name, gm.RegularVisits(regular.id) > 0);
            if (forcedOrder == null && !isGuest) { string line = gm.ArrivalLine(c) ?? gm.RatingLine(); if (line != null) c.Say(line, 5f); }   // suki stories, small talk
            active.Add(c);
            return c;
        }

        /// <summary>A diner who goes straight to a table (restaurant reservations).</summary>
        public Customer SpawnTableGuest() => TrySpawn(null, true);

        int FreeSlot()
        {
            for (int i = 0; i < slots.Length; i++) if (slots[i] == null) return i;
            return -1;
        }

        /// <summary>Front of the line takes any free counter slot; everyone behind moves up.</summary>
        void AdvanceQueue()
        {
            bool moved = false;
            int free;
            while (queue.Count > 0 && (free = FreeSlot()) >= 0)
            {
                var c = queue[0];
                queue.RemoveAt(0);
                c.PromoteToSlot(SlotPosition(free, slots.Length, GameManager.Instance.Builder), free);
                slots[free] = c;
                moved = true;
            }
            if (!moved && !queueDirty) return;
            queueDirty = false;
            for (int i = 0; i < queue.Count; i++)
                queue[i].MoveInQueue(QueuePosition(i, GameManager.Instance.Builder));
        }

        /// <summary>
        /// With the side cashier, the line runs sideways along the front of the display case: everyone faces the
        /// food (and the vendor), and in the counter view no head hides another. It sits 0.4 m further back than
        /// the cashier spot so their faces clear the display case's roof. Centred layout: single file to the street.
        /// </summary>
        /// <summary>The food stand spot: in front of the display trays, left of the cashier.</summary>
        static float FoodStandX(StallBuilder layout) => layout.CustomerSlotX - 1.6f;

        static Vector3 QueuePosition(int i, StallBuilder layout)
        {
            if (layout.CustomerSlotX == 0f)
                return new Vector3(0f, layout.CustomerY, layout.CustomerSlotZ - 1.1f - i * QueueGap);
            const float step = 0.85f;
            float leftmost = FoodStandX(layout) - (Mathf.Max(1, GameManager.Instance.Spawner.SlotCount) - 1) * layout.SlotSpacing;
            return new Vector3(leftmost - step * (i + 1), layout.CustomerY, layout.CustomerSlotZ - 0.4f);
        }

        static Vector3 SlotPosition(int i, int count, StallBuilder layout)
        {
            // Cashier layout: spots side by side going outward from the cashier. Centred layout: spread on the counter.
            float x = layout.CustomerSlotX != 0f ? FoodStandX(layout) - i * layout.SlotSpacing
                                                 : (i - (count - 1) / 2f) * layout.SlotSpacing;
            return new Vector3(x, layout.CustomerY, layout.CustomerSlotZ);
        }

        const float LateLunchChance = 0.4f;

        /// <summary>Customers only order what you can still serve: food on the trays or cooking right now, minus what
        /// people already in line have asked for. Null when nothing is left.</summary>
        static Dictionary<string, int> GenerateOrder(GameManager gm, bool dineIn = false)
        {
            bool merienda = gm.IsMerienda;
            var free = new Dictionary<string, int>();
            foreach (var rec in gm.UnlockedRecipes)
            {
                if (rec.merienda != merienda) continue;   // lunch = ulam, 3-5 PM = merienda snacks
                int n = gm.FreeServings(rec.id);
                if (n > 0) free[rec.id] = n;
            }
            var drinksLeft = GameDatabase.DrinkIds.Where(d => gm.FreeServings(d) > 0).ToList();
            if (merienda)
            {
                // some still want a late lunch: an order from the ulam left over from tanghalian
                var ulamLeft = new Dictionary<string, int>();
                foreach (var rec in gm.UnlockedRecipes)
                    if (!rec.merienda && gm.FreeServings(rec.id) > 0) ulamLeft[rec.id] = gm.FreeServings(rec.id);
                if (ulamLeft.Count > 0 && (free.Count == 0 || Random.value < LateLunchChance)) { free = ulamLeft; merienda = false; }
            }
            if (merienda)
            {
                if (free.Count == 0 && drinksLeft.Count == 0) return null;
                var snack = new Dictionary<string, int>();
                int pieces = free.Count == 0 ? 0 : Random.value < 0.35f ? 1 : Random.value < 0.7f ? 2 : 3;
                for (int i = 0; i < pieces; i++)
                {
                    var menu = free.Where(kv => kv.Value > 0).Select(kv => kv.Key).ToList();
                    if (menu.Count == 0) break;
                    string id = menu[Random.Range(0, menu.Count)];
                    snack[id] = (snack.TryGetValue(id, out int k) ? k : 0) + 1;
                    free[id]--;
                }
                if (drinksLeft.Count > 0 && (snack.Count == 0 || Random.value < 0.6f))   // palamig with your turon
                    snack[drinksLeft[Random.Range(0, drinksLeft.Count)]] = 1;
                return snack.Count > 0 ? snack : null;
            }
            if (free.Count == 0) return null;
            var order = new Dictionary<string, int>();

            float extra = gm.TodayEvent == DayEvent.Payday ? 0.2f : gm.TodayEvent == DayEvent.Fiesta ? 0.15f : 0f;   // payday: treat yourself
            int ulam = Random.value < (dineIn ? 0.5f : 0.3f) + extra ? 2 : 1;   // sitting down = hungrier
            for (int i = 0; i < ulam; i++)
            {
                var menu = free.Where(kv => kv.Value > 0).Select(kv => kv.Key).ToList();
                if (menu.Count == 0) break;
                string id = menu[Random.Range(0, menu.Count)];
                order[id] = (order.TryGetValue(id, out int n) ? n : 0) + 1;
                free[id]--;
            }

            float r = Random.value;
            int rice = dineIn ? (r < 0.55f ? 1 : 2) : r < 0.15f ? 0 : r < 0.75f ? 1 : 2; // diners always take rice
            rice = Mathf.Min(rice, gm.FreeServings(GameDatabase.RiceId));
            if (rice > 0) order[GameDatabase.RiceId] = rice;

            // A drink on the side: most diners, some take-outs (only what's in the cooler)
            if (drinksLeft.Count > 0 && Random.value < (dineIn ? 0.55f : 0.25f) + extra)
                order[drinksLeft[Random.Range(0, drinksLeft.Count)]] = 1;
            return order;
        }

        public void ClearAll()
        {
            payLine.Clear();
            foreach (var c in active) if (c != null) Destroy(c.gameObject);
            active.Clear();
            queue.Clear();
            for (int i = 0; i < slots.Length; i++) slots[i] = null;
        }

        public void DrawLabels()
        {
            foreach (var c in active) if (c != null) c.DrawLabel();
        }
    }
}
