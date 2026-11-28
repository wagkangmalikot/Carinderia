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
        static readonly string[] CustomerModels =
            { "Customer_Worker", "Customer_Student", "Customer_Tita", "Customer_Office", "Customer_Vlogger" };

        public bool Spawning;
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

        void Update()
        {
            Cleanup();
            AdvanceQueue();
            if (!Spawning || Time.time < nextSpawn) return;
            TrySpawn();

            var data = GameManager.Instance.Data;
            float interval = Mathf.Lerp(11f, 5f, data.reputation / 5f);
            if (data.hasSignage) interval *= 0.85f;
            nextSpawn = Time.time + interval * Random.Range(0.8f, 1.2f);
        }

        void Cleanup()
        {
            active.RemoveAll(c => c == null);
            if (queue.RemoveAll(c => c == null || !c.InQueue) > 0) queueDirty = true;   // someone gave up
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] == null || !slots[i].InLine) slots[i] = null;
        }

        Customer TrySpawn(Dictionary<string, int> forcedOrder = null)
        {
            int free = FreeSlot();
            bool queued = free < 0;
            if (queued && queue.Count >= MaxQueue) return null; // line is too long; they walk by

            var gm = GameManager.Instance;
            var layout = gm.Builder;
            bool fromLeft = Random.value < 0.5f;
            Vector3 spawn = new Vector3(fromLeft ? -11f : 11f, layout.CustomerY, layout.StreetZ);
            Vector3 exit = new Vector3(fromLeft ? 11f : -11f, layout.CustomerY, layout.StreetZ);

            GameObject go;
            bool isModel = false;
            string pick = CustomerModels[Random.Range(0, CustomerModels.Length)];
            if (layout.UsingModels && ModelLibrary.Has(pick))
            {
                go = new GameObject("Customer (" + pick + ")");
                ModelLibrary.Spawn(pick, go.transform, Vector3.zero, 0f, Vector3.one);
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
            if (queued)
            {
                c.Init(forcedOrder ?? GenerateOrder(gm), QueuePosition(queue.Count, layout), exit, patience, -1, isModel, isModel ? pick : null, true);
                queue.Add(c);
            }
            else
            {
                c.Init(forcedOrder ?? GenerateOrder(gm), SlotPosition(free, slots.Length, layout), exit, patience, free, isModel, isModel ? pick : null);
                slots[free] = c;
            }
            active.Add(c);
            return c;
        }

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
        static Vector3 QueuePosition(int i, StallBuilder layout)
        {
            if (layout.CustomerSlotX == 0f)
                return new Vector3(0f, layout.CustomerY, layout.CustomerSlotZ - 1.1f - i * QueueGap);
            const float step = 0.85f;
            return new Vector3(layout.CustomerSlotX - step * (i + 1), layout.CustomerY, layout.CustomerSlotZ - 0.4f);
        }

        static Vector3 SlotPosition(int i, int count, StallBuilder layout)
        {
            // Cashier layout: spots side by side going outward from the cashier. Centred layout: spread on the counter.
            float x = layout.CustomerSlotX != 0f ? layout.CustomerSlotX + i * layout.SlotSpacing
                                                 : (i - (count - 1) / 2f) * layout.SlotSpacing;
            return new Vector3(x, layout.CustomerY, layout.CustomerSlotZ);
        }

        static Dictionary<string, int> GenerateOrder(GameManager gm)
        {
            // Customers order from what you cooked today (the menu board).
            var menu = gm.MenuToday.Count > 0 ? gm.MenuToday.ToList() : gm.UnlockedRecipes.Select(r => r.id).ToList();
            var order = new Dictionary<string, int>();

            int ulam = Random.value < 0.3f ? 2 : 1;
            for (int i = 0; i < ulam; i++)
            {
                string id = menu[Random.Range(0, menu.Count)];
                order[id] = (order.TryGetValue(id, out int n) ? n : 0) + 1;
            }

            float r = Random.value;
            int rice = r < 0.15f ? 0 : r < 0.75f ? 1 : 2; // construction workers want extra rice!
            if (rice > 0) order[GameDatabase.RiceId] = rice;
            return order;
        }

        public void ClearAll()
        {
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
