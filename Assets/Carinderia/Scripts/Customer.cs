using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Carinderia
{
    public enum CustomerState { Walking, Waiting, Paying, GoingToSeat, Eating, Leaving, Queued, ToPay, AtTable }

    public partial class Customer : MonoBehaviour
    {
        public CustomerState State;
        public float Happiness { get; private set; } = 1f;
        public float Patience { get; private set; }
        public float MaxPatience { get; private set; }
        public int Slot { get; private set; }
        public bool WantsDineIn { get; private set; }
        public bool InLine => State == CustomerState.Walking || State == CustomerState.Waiting || State == CustomerState.Paying;

        /// <summary>Standing in (or walking to a place in) the line behind the counter, not at a counter spot yet.</summary>
        public bool InQueue => toQueue && (State == CustomerState.Walking || State == CustomerState.Queued);
        bool toQueue;
        public const float QueuePatienceRate = 0.5f;   // patience drains at half speed while lining up
        /// <summary>Got their food; standing (or walking to a place) in the line at the cashier.</summary>
        public bool AtCashier { get; private set; }

        /// <summary>Order complete at the food stand: walk over to the payment line.</summary>
        public void GoToPayLine(Vector3 pos, bool front)
        {
            toQueue = false;
            Slot = -1;
            target = pos;
            AtCashier = false;
            payFront = front;
            State = CustomerState.ToPay;
        }
        bool payFront;
        public bool PayFront => payFront;
        public void MoveInPayLine(Vector3 pos, bool front) { target = pos; payFront = front; AtCashier = false; }

        /// <summary>The order bubble shows only when zoomed into the counter and the customer has arrived there.</summary>
        public bool OrderVisible
        {
            get
            {
                var gm = GameManager.Instance;
                return (State == CustomerState.Waiting || State == CustomerState.Paying)
                       && gm != null && gm.Rig != null && gm.Rig.View == CameraView.Counter;
            }
        }

        readonly Dictionary<string, int> ordered = new Dictionary<string, int>();
        public IReadOnlyDictionary<string, int> OrderedItems => ordered;   // the resibo
        readonly Dictionary<string, int> needed = new Dictionary<string, int>();
        float starSum;
        int starCount;

        Vector3 target, exitPoint;
        const float Speed = 4f;
        Material[] mats;
        Color baseColor, currentTint;
        float frownUntil;
        bool isModel;
        string modelName;
        Transform visual;     // standing model child (bobs while walking)
        GameObject seatedVisual;
        CharacterAnimator anim;   // rigged model: real walk/sit/eat clips instead of the bob + seated-model swap
        float cheerUntil;
        string cheerClip = "Cheer";
        float sadUntil, placeUntil, wipeAt, wipeUntil;
        float idleSwapAt;
        string idleClip = "Idle";
        GameObject carried;     // tray of food (dine-in) or plastic bag (take-out) held while walking
        static readonly string[] IdleClips = { "Idle", "IdleLook", "IdlePhone", "IdleTap", "IdleStretch", "Idle" };
        public string CurrentClip { get; private set; } = "";
        public string RegularId { get; private set; }
        public string RegularName { get; private set; }
        /// <summary>A returning regular just says "the usual" — you have to remember what that is.</summary>
        public bool HidesOrder { get; private set; }
        /// <summary>Suki request (GameManager.Suki.cs): said out loud this visit / answered / answered right.</summary>
        public bool RequestTold, RequestAnswered, RequestRight;

        public void MakeRegular(string id, string displayName, bool knownBefore)
        {
            RegularId = id;
            RegularName = displayName;
            HidesOrder = knownBefore;
            MaxPatience *= 1.2f; Patience = MaxPatience;      // regulars are a bit more patient
        }
        public bool IsCarrying => carried != null && carried.activeSelf;
        public CharacterAnimator Anim => anim;
        float feetOffset;     // distance from pivot down to the feet
        readonly Queue<Vector3> path = new Queue<Vector3>();
        Seat seat;
        float eatTime, eatTotal;
        // Dine-in extras: halfway through the meal some diners wave for one more (rice or ulam).
        public string ExtraWant { get; private set; }
        float extraAskAt = -1f, extraWaitLeft;
        bool extraAsked;
        /// <summary>Was the dining area clean when they sat down? (bigger dine-in tip)</summary>
        public bool SatAtCleanPlace { get; private set; }
        public void SetDineIn(bool v) => WantsDineIn = v;
        /// <summary>Their take-out pack is already used (one per customer).</summary>
        public bool Packed { get; set; }

        // ---- Restaurant table service: sit first, order at the table, food is brought, pay at the table ----
        /// <summary>Walked straight to a table (restaurant) instead of lining up at the counter.</summary>
        public bool TableService { get; private set; }
        /// <summary>At the table: someone took their order (it shows in the bubble).</summary>
        public bool OrderTaken { get; private set; }
        /// <summary>Still waiting for their food at a table (or walking to it): counts against the trays like a line.</summary>
        public bool WaitingAtTable => TableService && (State == CustomerState.GoingToSeat || State == CustomerState.AtTable);
        public Seat TableSeat => seat;
        public const float TablePatienceAfterOrder = 0.7f;   // patience drains slower once the order is taken

        public void GoToTable(Seat s, List<Vector3> route)
        {
            TableService = true;
            WantsDineIn = true;
            seat = s;
            State = CustomerState.GoingToSeat;
            path.Clear();
            foreach (var p in route) path.Enqueue(p);
            target = path.Dequeue();
        }

        /// <summary>When the order was taken (the kitchen ticket's timer, GameManager.Restaurant2.cs).</summary>
        public float OrderTakenAt { get; private set; }
        /// <summary>Restaurant: finished eating and asked for the bill ("Bill out po!"); stays seated until it comes.</summary>
        public bool WaitingBill { get; private set; }
        bool billDone;
        float billWait;
        public void BillPaid() { billDone = true; WaitingBill = false; }

        public void TakeOrder()
        {
            if (State != CustomerState.AtTable || OrderTaken) return;
            OrderTaken = true;
            OrderTakenAt = Time.time;
            Patience = Mathf.Max(Patience, MaxPatience * 0.8f);
            Sfx.Play("tap");
        }

        /// <summary>The food arrived: plate on the table, start eating.</summary>
        public void ServeAtTable()
        {
            if (State != CustomerState.AtTable) return;
            if (MaxPatience > 0f && Patience / MaxPatience < 0.3f) Happiness = Mathf.Max(0f, Happiness - 0.3f);   // "finally!"
            BeginMeal();
        }

        /// <summary>Waited too long at the table (or everything they wanted ran out): get up and go.</summary>
        public void LeaveTable(bool happy)
        {
            var gm = GameManager.Instance;
            if (seatedVisual != null) seatedVisual.SetActive(false);
            if (visual != null) visual.gameObject.SetActive(true);
            var route = gm.Builder.PathFromSeat(seat, exitPoint);
            seat.occupant = null;
            seat = null;
            State = CustomerState.Leaving;
            path.Clear();
            foreach (var p in route) path.Enqueue(p);
            target = path.Dequeue();
            if (!happy) sadUntil = Time.time + 1.3f;
            SetTint(happy ? baseColor : Color.Lerp(baseColor, Color.red, isModel ? 0.3f : 0.5f));
        }

        public void Init(Dictionary<string, int> order, Vector3 slotPos, Vector3 exit, float patience, int slot,
                         bool model = false, string modelId = null, bool queued = false)
        {
            toQueue = queued;
            modelName = modelId;
            WantsDineIn = Random.value < 0.6f;
            foreach (var kv in order) { ordered[kv.Key] = kv.Value; needed[kv.Key] = kv.Value; }
            target = slotPos;
            exitPoint = exit;
            MaxPatience = Patience = patience;
            Slot = slot;
            State = CustomerState.Walking;
            isModel = model;
            visual = model && transform.childCount > 0 ? transform.GetChild(0) : null;
            if (visual != null) anim = CharacterAnimator.Attach(visual.gameObject, modelName, "Walk");
            feetOffset = model ? 0f : 0.9f;
            CollectMaterials();
            baseColor = model ? Color.white : Random.ColorHSV(0f, 1f, 0.35f, 0.6f, 0.6f, 0.9f);
            SetTint(baseColor);
            gameObject.AddComponent<Tappable>().onTap = () => GameManager.Instance.TapCustomer(this);
        }

        public int Total => ordered.Sum(kv => GameDatabase.ItemPrice(kv.Key) * kv.Value);
        public bool Needs(string id) => needed.TryGetValue(id, out int n) && n > 0;
        public bool OrderComplete => needed.Values.All(v => v <= 0);
        public float AvgStars => starCount > 0 ? starSum / starCount : 2f;

        public int NeededOf(string id) => needed.TryGetValue(id, out int n) ? Mathf.Max(0, n) : 0;
        /// <summary>Was this on the order at all (even if already handed over)?</summary>
        public bool Ordered(string id) => ordered.ContainsKey(id);
        /// <summary>What's still missing, in words: "1 kanin" / "Sinigang at 1 kanin".</summary>
        public string MissingText()
        {
            var parts = needed.Where(kv => kv.Value > 0)
                              .Select(kv => (kv.Value > 1 ? kv.Value + " " : "") + GameDatabase.DisplayName(kv.Key)).ToList();
            if (parts.Count == 0) return "";
            if (parts.Count == 1) return parts[0];
            return string.Join(", ", parts.Take(parts.Count - 1)) + Lang.T(" at ", " and ") + parts[parts.Count - 1];
        }
        public IEnumerable<string> NeededItems => needed.Where(kv => kv.Value > 0).Select(kv => kv.Key).ToList();
        public bool GotAnything => ordered.Any(kv => kv.Value - NeededOf(kv.Key) > 0);

        /// <summary>The dish ran out: swap the remaining servings of it for another dish (to = null: just drop them).</summary>
        public void ChangeOrder(string from, string to)
        {
            int n = NeededOf(from);
            if (n <= 0) return;
            needed[from] = 0;
            ordered[from] -= n;
            if (ordered[from] <= 0) { ordered.Remove(from); needed.Remove(from); }
            if (to != null)
            {
                ordered[to] = (ordered.TryGetValue(to, out int o) ? o : 0) + n;
                needed[to] = NeededOf(to) + n;
            }
            frownUntil = Time.time + 0.8f;
        }

        /// <summary>The diner got their extra.</summary>
        public void GiveExtra() { ExtraWant = null; Happiness = Mathf.Min(1f, Happiness + 0.1f); cheerUntil = 0f; }

        public void Deliver(string id, float stars)
        {
            needed[id] = needed[id] - 1;
            if (id != GameDatabase.RiceId) { starSum += stars; starCount++; }
            // Very good food: hearts or a "yum" face and a little hop. Bad (burnt / cold) food: a sad face.
            if (id != GameDatabase.RiceId && !GameDatabase.IsDrink(id))
            {
                if (stars >= 2.8f) Emote(Random.value < 0.5f ? "heart" : "yum");
                else if (stars <= 1.3f) Emote("sad");
            }
        }

        // ---- Emotes: a round bubble with a face or a heart over the head for a moment
        string emote;
        float emoteAt = -10f;
        public string CurrentEmote => Time.time - emoteAt < EmoteSeconds ? emote : null;
        const float EmoteSeconds = 1.8f;

        public void Emote(string icon)
        {
            emote = icon;
            emoteAt = Time.time;
            if (icon != "sad") Juice.Pop(this, 0.12f, 0.3f);
        }

        void DrawEmote(GameManager gm)
        {
            float age = Time.time - emoteAt;
            if (emote == null || age >= EmoteSeconds) return;
            Vector3 head = new Vector3(transform.position.x, HeadTopY() + 0.35f + age * 0.12f, transform.position.z);
            if (!gm.WorldToGui(head, out Vector2 p)) return;
            float grow = Mathf.Min(1f, age / 0.15f), fade = Mathf.Clamp01((EmoteSeconds - age) / 0.4f);
            float s = 58f * (0.6f + 0.4f * grow) * (1f + 0.06f * Mathf.Sin(age * 12f));
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade);
            var r = new Rect(p.x - s / 2f, p.y - s, s, s);
            GUI.Box(r, GUIContent.none, UiKit.Slice(Color.white, s / 2f, 24, UiKit.CardEdge, 2f));
            UiKit.DrawIcon(new Rect(r.x + s * 0.14f, r.y + s * 0.14f, s * 0.72f, s * 0.72f), emote);
            GUI.color = old;
        }

        public void Frown()
        {
            Happiness = Mathf.Max(0f, Happiness - 0.2f);
            frownUntil = Time.time + 1.2f;
        }

        Renderer[] rends;

        /// <summary>World-space top of the customer's head (from the model's bounds).</summary>
        float HeadTopY()
        {
            if (rends == null || rends.Length == 0) rends = GetComponentsInChildren<Renderer>();
            float top = transform.position.y + 1.7f;
            bool any = false;
            foreach (var r in rends)
            {
                if (r == null || !r.enabled) continue;
                top = any ? Mathf.Max(top, r.bounds.max.y) : r.bounds.max.y;
                any = true;
            }
            return top;
        }

        void CollectMaterials()
        {
            mats = GetComponentsInChildren<Renderer>().Select(r => r.material).ToArray();   // shown parts only (hidden looks skipped)
            currentTint = new Color(-1f, -1f, -1f, -1f); // force re-tint
        }

        /// <summary>Move up to a new place in the line.</summary>
        public void MoveInQueue(Vector3 pos)
        {
            toQueue = true;
            target = pos;
            State = CustomerState.Walking;
        }

        /// <summary>Front of the line: step up to a free counter spot.</summary>
        public void PromoteToSlot(Vector3 slotPos, int slot)
        {
            toQueue = false;
            Slot = slot;
            target = slotPos;
            State = CustomerState.Walking;
            Patience = Mathf.Max(Patience, MaxPatience * 0.7f);   // fresh start at the counter
        }

        public void Leave(bool happy)
        {
            toQueue = false;
            State = CustomerState.Leaving;
            path.Clear();
            target = exitPoint;
            if (happy)
            {
                cheerUntil = Time.time + 0.9f;   // a little cheer (or hop) before walking off
                cheerClip = Random.value < 0.5f ? "Cheer" : "Hop";
                if (anim != null && seat == null && !WantsDineIn) Carry(bag: true);   // take-out: walks off with the bag
            }
            else sadUntil = Time.time + 1.3f;            // slumped shoulders, then walk off
            SetTint(happy ? Color.Lerp(baseColor, Color.green, isModel ? 0.25f : 0.4f) : Color.Lerp(baseColor, Color.red, isModel ? 0.3f : 0.5f));
        }

        /// <summary>Walk into the stall to a reserved seat and eat.</summary>
        public void GoSit(Seat s, List<Vector3> route)
        {
            seat = s;
            State = CustomerState.GoingToSeat;
            if (anim != null) Carry(bag: false);      // carries the plate on a tray to the table
            path.Clear();
            foreach (var p in route) path.Enqueue(p);
            target = path.Dequeue();
        }

        void SitDown()
        {
            var gm = GameManager.Instance;
            transform.position = seat.position;
            transform.rotation = Quaternion.Euler(0f, seat.yaw, 0f);
            if (anim == null && seatedVisual == null && !string.IsNullOrEmpty(modelName))
            {
                seatedVisual = ModelLibrary.Spawn(modelName + "_Seated", transform, Vector3.zero, 0f, Vector3.one);
                CollectMaterials();
            }
            if (seatedVisual != null)
            {
                seatedVisual.SetActive(true);
                if (visual != null) visual.gameObject.SetActive(false);
            }
            SatAtCleanPlace = gm.Builder.LitterCount == 0 && (seat.table == null || (seat.table.DirtyPlates == 0 && !seat.table.stained));
            if (TableService)   // restaurant: wait for someone to take the order
            {
                Patience = MaxPatience;
                State = CustomerState.AtTable;
                return;
            }
            BeginMeal();
        }

        void BeginMeal()
        {
            var gm = GameManager.Instance;
            gm.Builder.ServePlate(seat);
            if (carried != null) carried.SetActive(false);   // the tray's plate is now on the table
            eatTotal = eatTime = Random.Range(9f, 14f);
            wipeAt = eatTotal - Random.Range(3f, 5f);
            extraAsked = false; ExtraWant = null;
            extraAskAt = Random.value < 0.35f ? eatTotal * Random.Range(0.4f, 0.6f) : -1f;   // eatTime value when they ask
            State = CustomerState.Eating;
        }

        void StandUpAndLeave()
        {
            var gm = GameManager.Instance;
            if (seatedVisual != null) seatedVisual.SetActive(false);
            if (visual != null) visual.gameObject.SetActive(true);
            gm.OnDinerFinished(this, seat);
            gm.Builder.MarkDirty(seat);
            var route = gm.Builder.PathFromSeat(seat, exitPoint);
            seat = null;
            State = CustomerState.Leaving;
            path.Clear();
            foreach (var p in route) path.Enqueue(p);
            target = path.Dequeue();
            SetTint(Color.Lerp(baseColor, Color.green, isModel ? 0.25f : 0.4f));
        }

        void SetTint(Color c)
        {
            if (c == currentTint) return;
            currentTint = c;
            foreach (var m in mats) m.color = c;
        }

        void Update()
        {
            switch (State)
            {
                case CustomerState.Walking:
                    if (toQueue) Patience -= Time.deltaTime * QueuePatienceRate * GameManager.PatienceRate;
                    if (MoveToTarget()) State = toQueue ? CustomerState.Queued : CustomerState.Waiting;
                    break;

                case CustomerState.Queued:
                    FaceTowards(Vector3.forward);
                    Patience -= Time.deltaTime * QueuePatienceRate * GameManager.PatienceRate;
                    if (Patience <= 0f) GameManager.Instance.OnCustomerLost(this);
                    break;

                case CustomerState.Waiting:
                    FaceTowards(Vector3.forward); // look at the ulam
                    Patience -= Time.deltaTime * GameManager.PatienceRate;   // frozen while the first-day guide teaches
                    if (Patience <= 0f) GameManager.Instance.OnCustomerLost(this);
                    break;

                case CustomerState.Paying:
                    break; // patience frozen while you count the sukli

                case CustomerState.ToPay:      // has the food; no rush, patience frozen
                    if (MoveToTarget()) { AtCashier = true; FaceTowards(Vector3.forward); }
                    break;

                case CustomerState.GoingToSeat:
                    if (MoveToTarget() && !NextWaypoint()) SitDown();
                    break;

                case CustomerState.AtTable:
                    Patience -= Time.deltaTime * (OrderTaken ? TablePatienceAfterOrder : 1f) * GameManager.PatienceRate;
                    if (Patience <= 0f) GameManager.Instance.OnTableDinerLost(this);
                    break;

                case CustomerState.Eating:
                    if (ExtraWant != null)          // waiting for their extra: the meal pauses
                    {
                        extraWaitLeft -= Time.deltaTime;
                        if (extraWaitLeft <= 0f) { ExtraWant = null; frownUntil = Time.time + 1f; Happiness = Mathf.Max(0f, Happiness - 0.1f); }
                        break;
                    }
                    eatTime -= Time.deltaTime;
                    if (!extraAsked && extraAskAt > 0f && eatTime <= extraAskAt)
                    {
                        extraAsked = true;
                        ExtraWant = GameManager.Instance.PickDinerExtra();
                        extraWaitLeft = 14f;
                        if (ExtraWant != null) Sfx.Play("bell", 0.5f);
                    }
                    if (eatTime <= 0f)
                    {
                        if (TableService && GameManager.Instance.BillOutOn && !billDone)
                        {   // restaurant: they wait for the bill (the resibo), then pay and go
                            if (!WaitingBill)
                            {
                                WaitingBill = true;
                                billWait = 25f;
                                Say(Lang.T("Bill out po!", "Bill, please!"));
                                Sfx.Play("bell", 0.4f);
                            }
                            billWait -= Time.deltaTime * GameManager.PatienceRate;
                            if (billWait <= 0f) { Happiness = Mathf.Max(0f, Happiness - 0.3f); frownUntil = Time.time + 1f; BillPaid(); }
                            break;
                        }
                        StandUpAndLeave();
                    }
                    break;

                case CustomerState.Leaving:
                    if (anim != null && (Time.time < cheerUntil || Time.time < sadUntil)) break;   // react in place first
                    if (MoveToTarget() && !NextWaypoint()) Destroy(gameObject);
                    break;
            }

            if (InLine || State == CustomerState.Queued || State == CustomerState.ToPay)
                SetTint(Time.time < frownUntil ? Color.Lerp(baseColor, Color.red, 0.6f) : baseColor);

            bool walking = State == CustomerState.Walking || State == CustomerState.Leaving || State == CustomerState.GoingToSeat ||
                           (State == CustomerState.ToPay && !AtCashier);
            if (anim != null)
            {
                CurrentClip = AnimFor(walking);
                anim.Play(CurrentClip);
            }
            else if (visual != null)
            {
                float bob = walking ? Mathf.Abs(Mathf.Sin(Time.time * 12f)) * 0.06f : 0f;
                visual.localPosition = new Vector3(0f, bob, 0f);
            }
        }

        string AnimFor(bool walking)
        {
            if (State == CustomerState.AtTable) return "Sit";
            if (State == CustomerState.Eating)
            {
                if (eatTime > eatTotal - 1.2f) return "Sit";
                if (eatTime < 1.8f) return "Full";                                  // leaning back, busog
                if (eatTime < wipeAt && eatTime > wipeAt - 1.1f) return "Wipe";
                return "Eat";
            }
            if (State == CustomerState.Leaving && Time.time < cheerUntil) return cheerClip;
            if (State == CustomerState.Leaving && Time.time < sadUntil) return "Sad";
            if (walking && (transform.position - target).sqrMagnitude > 0.0004f)
                return IsCarrying ? "Carry" : "Walk";
            if (State == CustomerState.Paying) return Time.time < placeUntil ? "Place" : "Idle";
            if (State == CustomerState.Waiting || State == CustomerState.Queued)
            {
                if (MaxPatience > 0f && Patience / MaxPatience < 0.3f) return "Impatient";
                if (Time.time >= idleSwapAt)
                {
                    idleClip = IdleClips[Random.Range(0, IdleClips.Length)];
                    idleSwapAt = Time.time + Random.Range(4f, 8f);
                }
                return idleClip;
            }
            return "Idle";
        }

        /// <summary>Seated restaurant diner: just a patience bar over the head. The Take order / Serve button is one per
        /// table (GameManager.DrawTableServiceLabels), so a full table doesn't pile up buttons.</summary>
        void DrawTableLabel(GameManager gm)
        {
            if (gm.Rig != null && gm.Rig.View != CameraView.Dining && gm.Rig.View != CameraView.Overview) return;
            if (!gm.WorldToGui(transform.position + Vector3.up * 1.3f, out Vector2 p)) return;
            float fill = MaxPatience > 0f ? Patience / MaxPatience : 0f;
            Color bar = fill > 0.5f ? UiKit.Green : fill > 0.25f ? UiKit.Yellow : UiKit.Red;
            float w = gm.CompactLabels ? 44f : 64f;
            gm.Bar(new Rect(p.x - w / 2f, p.y, w, gm.CompactLabels ? 6f : 8f), fill, bar);
        }

        /// <summary>Paying: reach over the counter to hand over the money.</summary>
        public void StartPaying()
        {
            placeUntil = Time.time + 1.3f;
        }

        /// <summary>Shows a tray with a plate (dine-in) or a plastic bag (take-out) in front of the chest.</summary>
        void Carry(bool bag)
        {
            if (carried != null) Destroy(carried);
            carried = new GameObject(bag ? "Take-out bag" : "Food tray");
            carried.transform.SetParent(transform, false);
            if (bag)
            {
                carried.transform.localPosition = new Vector3(0f, 0.66f, 0.3f);
                if (ModelLibrary.Spawn("Prop_TakeoutBag", carried.transform, Vector3.zero, 0f, Vector3.one) != null) return;
                Prop(PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(0.2f, 0.2f, 0.1f), new Color(0.97f, 0.97f, 0.95f));
                Prop(PrimitiveType.Cube, new Vector3(0f, 0.13f, 0f), new Vector3(0.12f, 0.03f, 0.02f), new Color(0.97f, 0.97f, 0.95f));
                Prop(PrimitiveType.Cylinder, new Vector3(0f, 0.11f, 0f), new Vector3(0.16f, 0.005f, 0.08f), new Color(0.85f, 0.3f, 0.25f)); // tied top
            }
            else
            {
                carried.transform.localPosition = new Vector3(0f, 0.7f, 0.3f);
                if (ModelLibrary.Spawn("Prop_MealTray", carried.transform, Vector3.zero, 180f, Vector3.one) != null) return;
                Prop(PrimitiveType.Cube, Vector3.zero, new Vector3(0.36f, 0.02f, 0.26f), new Color(0.55f, 0.36f, 0.22f));          // tray
                Prop(PrimitiveType.Cylinder, new Vector3(-0.06f, 0.02f, 0f), new Vector3(0.18f, 0.01f, 0.18f), Color.white);        // plate
                Prop(PrimitiveType.Sphere, new Vector3(-0.09f, 0.045f, 0f), new Vector3(0.08f, 0.05f, 0.08f), new Color(0.98f, 0.97f, 0.92f)); // rice
                Prop(PrimitiveType.Sphere, new Vector3(-0.02f, 0.04f, 0.02f), new Vector3(0.08f, 0.035f, 0.07f), new Color(0.45f, 0.25f, 0.12f)); // ulam
                Prop(PrimitiveType.Cylinder, new Vector3(0.11f, 0.045f, 0.04f), new Vector3(0.06f, 0.045f, 0.06f), new Color(0.7f, 0.88f, 0.95f)); // glass of water
            }
        }

        void Prop(PrimitiveType type, Vector3 pos, Vector3 size, Color c)
        {
            var g = GameObject.CreatePrimitive(type);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(carried.transform, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            g.GetComponent<Renderer>().material.color = c;
        }

        bool MoveToTarget()
        {
            Vector3 dir = target - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f) FaceTowards(dir);
            transform.position = Vector3.MoveTowards(transform.position, target, Speed * Time.deltaTime);
            return (transform.position - target).sqrMagnitude < 0.001f;
        }

        bool NextWaypoint()
        {
            if (path.Count == 0) return false;
            target = path.Dequeue();
            return true;
        }

        void FaceTowards(Vector3 dir)
        {
            if (!isModel) return;
            var want = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, want, Time.deltaTime * 10f);
        }

        // ---- Speech bubble: what this customer says ("Salamat po!", "Kulang po ang sukli ko!") floats over their head
        string sayText;
        float sayAt, sayUntil;
        public string Saying => !string.IsNullOrEmpty(sayText) && Time.time < sayUntil ? sayText : null;

        /// <summary>Say something: a speech bubble over the head for a few seconds (longer for longer lines).</summary>
        public void Say(string text, float seconds = 0f)
        {
            if (string.IsNullOrEmpty(text)) return;
            sayText = text;
            sayAt = Time.time;
            sayUntil = Time.time + (seconds > 0f ? seconds : Mathf.Clamp(1.6f + text.Length * 0.06f, 2.2f, 5f));
        }

        /// <summary>A suki who still owes you: a small red "May utang ₱65" tag over their head on the way in.</summary>
        void DrawUtangTag(GameManager gm)
        {
            if (string.IsNullOrEmpty(RegularId) || !GameManager.RealisticProgress) return;
            if (State != CustomerState.Walking && State != CustomerState.Waiting && State != CustomerState.Queued && State != CustomerState.ToPay) return;
            int owed = gm.UtangOf(RegularId);
            if (owed <= 0) return;
            Vector3 head = new Vector3(transform.position.x, HeadTopY() + 0.95f, transform.position.z);
            if (!gm.WorldToGui(head, out Vector2 p)) return;
            string text = Lang.T("May utang ", "Owes ") + GameDatabase.Peso(owed);
            var style = UiKit.Label(16, Color.white, TextAnchor.MiddleCenter, true);
            float w = style.CalcSize(new GUIContent(text)).x + 22f;
            var r = gm.KeepClearOfHud(new Rect(p.x - w / 2f, Mathf.Max(80f, p.y - 30f), w, 28f));
            GUI.Box(r, GUIContent.none, UiKit.Slice(UiKit.Red, 12f, 12));
            GUI.Label(r, text, style);
        }

        void DrawSpeech(GameManager gm)
        {
            Vector3 head = new Vector3(transform.position.x, HeadTopY() + 0.15f, transform.position.z);
            if (!gm.WorldToGui(head, out Vector2 p)) return;
            var style = UiKit.Label(19, UiKit.Brown, TextAnchor.MiddleCenter, true);
            style.wordWrap = true;
            float w = Mathf.Clamp(style.CalcSize(new GUIContent(sayText)).x + 28f, 90f, 280f);
            float h = style.CalcHeight(new GUIContent(sayText), w - 24f) + 20f;
            float pop = Mathf.Clamp01((Time.time - sayAt) / 0.15f);   // pops in
            float k = 0.6f + 0.4f * pop;
            var box = new Rect(p.x - w * k / 2f, p.y - (h + 14f) * k, w * k, h * k);
            box.y = Mathf.Max(box.y, 80f);   // below the top bar
            box = gm.KeepClearOfHud(box);
            var oldColor = GUI.color;
            float fade = Mathf.Clamp01((sayUntil - Time.time) / 0.3f);
            GUI.color = new Color(1f, 1f, 1f, fade);
            // the tail: a small turned square under the bubble, pointing at the speaker
            var tail = new Rect(box.center.x - 8f, box.yMax - 10f, 16f, 16f);
            var m = GUI.matrix;
            var pc = new Vector3(tail.center.x, tail.center.y, 0f);
            GUI.matrix = m * Matrix4x4.Translate(pc) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, 45f)) * Matrix4x4.Translate(-pc);
            GUI.Box(tail, GUIContent.none, UiKit.Slice(Color.white, 3f, 3, UiKit.CardEdge, 2f));
            GUI.matrix = m;
            GUI.Box(box, GUIContent.none, UiKit.Slice(Color.white, 16f, 18, UiKit.CardEdge, 2f));
            if (pop > 0.7f) GUI.Label(new Rect(box.x + 12f, box.y + 6f, box.width - 24f, box.height - 12f), sayText, style);
            GUI.color = oldColor;
        }

        public void DrawLabel()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            if (State == CustomerState.Paying && gm.ActiveModal == Modal.Payment) return;   // the cashier screen shows their words itself
            if (Saying != null) { DrawSpeech(gm); return; }   // talking: the bubble shows what they say
            if (CurrentEmote != null) { DrawEmote(gm); return; }   // a heart / face over the head for a moment
            DrawUtangTag(gm);
            if (State == CustomerState.AtTable) { DrawTableLabel(gm); return; }
            if (State == CustomerState.Eating)
            {
                if (!gm.WorldToGui(transform.position + Vector3.up * 1.55f, out Vector2 e)) return;
                if (ExtraWant != null)   // "One more rice!" - tap them with it selected
                {
                    var br = new Rect(e.x - 84f, e.y - 62f, 168f, 62f);
                    float pulse = 1f + Mathf.Sin(Time.time * 6f) * 0.04f;
                    br = new Rect(e.x - br.width * pulse / 2f, br.y, br.width * pulse, br.height);
                    GUI.Box(br, GUIContent.none, UiKit.Slice(UiKit.Yellow, 18f, 20));
                    GUI.Label(new Rect(br.x, br.y + 2f, br.width, 30f), Lang.T("Isa pa! ", "One more! ") + GameDatabase.DisplayName(ExtraWant),
                              UiKit.Label(18, UiKit.YellowText, TextAnchor.MiddleCenter, true));
                    gm.Bar(new Rect(e.x - 60f, br.y + 38f, 120f, 9f), extraWaitLeft / 14f, UiKit.Orange);
                    return;
                }
                GUI.Box(new Rect(e.x - 62f, e.y - 50f, 124f, 50f), GUIContent.none, gm.StyleBubble);
                GUI.Label(new Rect(e.x - 58f, e.y - 49f, 116f, 26f), Lang.T("Kumakain...", "Eating..."), UiKit.Label(17, UiKit.Brown, TextAnchor.MiddleCenter));
                gm.Bar(new Rect(e.x - 50f, e.y - 21f, 100f, 9f), 1f - eatTime / eatTotal, UiKit.Yellow);
                return;
            }
            // In the cashier line: the one at the front shows "Tap to pay"; the rest just wait.
            if (State == CustomerState.ToPay)
            {
                if (!payFront || !AtCashier || gm.Rig == null || (gm.Rig.View != CameraView.Counter && gm.Rig.View != CameraView.Overview)) return;
                Vector3 over = new Vector3(transform.position.x, HeadTopY() + 0.25f, transform.position.z);
                string pay = Lang.T("Bayad ", "Pay ") + GameDatabase.Peso(Total);
                // The bubble is the button: it floats above the head, so a plain label there missed the customer's tap box.
                if (gm.CashierOnDuty) gm.WorldChip(over, "coin", pay, UiKit.Yellow, true);
                else if (gm.WorldButton(over, "coin", pay + " - tap", UiKit.Orange)) gm.TapCustomer(this);
                return;
            }
            // Orders are only readable up close: zoomed into the counter, and only once the
            // customer has reached the counter (not while still walking in).
            if (!OrderVisible) return;
            if (RegularId != null)   // "Hiling?" - their usual request (GameManager.Suki.cs)
                gm.DrawSukiRequest(this, new Vector3(transform.position.x, HeadTopY() + 0.12f, transform.position.z));
            if (Saying != null) return;

            var sb = new StringBuilder();
            if (RegularName != null) sb.Append(RegularName).Append('\n');
            if (HidesOrder && !OrderComplete)
            {
                int total = ordered.Values.Sum(), got = total - needed.Values.Sum();
                sb.Append(Lang.T("\"Yung dati!\"  ", "\"The usual!\"  ")).Append(got).Append('/').Append(total).Append('\n');
            }
            else
            foreach (var kv in ordered)
            {
                int done = kv.Value - needed[kv.Key];
                sb.Append(GameDatabase.DisplayName(kv.Key)).Append("  ").Append(done).Append('/').Append(kv.Value);
                if (done >= kv.Value) sb.Append(" ok");
                sb.Append('\n');
            }
            if (State == CustomerState.Paying) sb.Append(Lang.T("Nagbabayad...", "Paying..."));
            string text = sb.ToString().TrimEnd('\n');

            // Counter close-up looks at the customers' faces, so the bubble floats above the head
            // (like a speech bubble) and stays between the top and bottom bars.
            Vector3 head = new Vector3(transform.position.x, HeadTopY() + 0.12f, transform.position.z);
            if (!gm.WorldToGui(head, out Vector2 p)) return;
            const float w = 150f;
            var txt = UiKit.Label(18, UiKit.Brown);
            float h = txt.CalcHeight(new GUIContent(text), w - 16f) + 30f;
            p.y -= h;
            p.y = Mathf.Min(p.y, GameManager.VirtualHeight - GameManager.BottomBarHeight - 6f - h);
            // stay clear of the top bar, the goal pill and the side buttons
            var box = gm.KeepClearOfHud(new Rect(p.x - w / 2f, p.y, w, h));
            p = new Vector2(box.center.x, box.y);
            GUI.Box(new Rect(p.x - w / 2f, p.y, w, h), GUIContent.none, gm.StyleBubble);
            GUI.Label(new Rect(p.x - w / 2f + 8f, p.y + 4f, w - 16f, h - 24f), text, txt);

            float fill = MaxPatience > 0f ? Patience / MaxPatience : 0f;
            Color c = fill > 0.5f ? UiKit.Green : fill > 0.25f ? UiKit.Yellow : UiKit.Red;
            gm.Bar(new Rect(p.x - w / 2f + 10f, p.y + h - 20f, w - 20f, 9f), fill, c);
        }
    }
}
