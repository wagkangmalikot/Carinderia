using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Carinderia
{
    public enum CustomerState { Walking, Waiting, Paying, GoingToSeat, Eating, Leaving, Queued }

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
        public CharacterAnimator Anim => anim;
        float feetOffset;     // distance from pivot down to the feet
        readonly Queue<Vector3> path = new Queue<Vector3>();
        Seat seat;
        float eatTime, eatTotal;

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
            gameObject.AddComponent<Tappable>().onTap = () => GameManager.Instance.ServeSelectedTo(this);
        }

        public int Total => ordered.Sum(kv => GameDatabase.ItemPrice(kv.Key) * kv.Value);
        public bool Needs(string id) => needed.TryGetValue(id, out int n) && n > 0;
        public bool OrderComplete => needed.Values.All(v => v <= 0);
        public float AvgStars => starCount > 0 ? starSum / starCount : 2f;

        public void Deliver(string id, float stars)
        {
            needed[id] = needed[id] - 1;
            if (id != GameDatabase.RiceId) { starSum += stars; starCount++; }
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
            mats = GetComponentsInChildren<Renderer>(true).Select(r => r.material).ToArray();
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
            if (happy) cheerUntil = Time.time + 0.9f;   // a little cheer before walking off
            SetTint(happy ? Color.Lerp(baseColor, Color.green, isModel ? 0.25f : 0.4f) : Color.Lerp(baseColor, Color.red, isModel ? 0.3f : 0.5f));
        }

        /// <summary>Walk into the stall to a reserved seat and eat.</summary>
        public void GoSit(Seat s, List<Vector3> route)
        {
            seat = s;
            State = CustomerState.GoingToSeat;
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
            gm.Builder.ServePlate(seat);
            eatTotal = eatTime = Random.Range(9f, 14f);
            State = CustomerState.Eating;
        }

        void StandUpAndLeave()
        {
            var gm = GameManager.Instance;
            if (seatedVisual != null) seatedVisual.SetActive(false);
            if (visual != null) visual.gameObject.SetActive(true);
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
                    if (toQueue) Patience -= Time.deltaTime * QueuePatienceRate;
                    if (MoveToTarget()) State = toQueue ? CustomerState.Queued : CustomerState.Waiting;
                    break;

                case CustomerState.Queued:
                    FaceTowards(Vector3.forward);
                    Patience -= Time.deltaTime * QueuePatienceRate;
                    if (Patience <= 0f) GameManager.Instance.OnCustomerLost(this);
                    break;

                case CustomerState.Waiting:
                    FaceTowards(Vector3.forward); // look at the ulam
                    Patience -= Time.deltaTime;
                    if (Patience <= 0f) GameManager.Instance.OnCustomerLost(this);
                    break;

                case CustomerState.Paying:
                    break; // patience frozen while you count the sukli

                case CustomerState.GoingToSeat:
                    if (MoveToTarget() && !NextWaypoint()) SitDown();
                    break;

                case CustomerState.Eating:
                    eatTime -= Time.deltaTime;
                    if (eatTime <= 0f) StandUpAndLeave();
                    break;

                case CustomerState.Leaving:
                    if (anim != null && Time.time < cheerUntil) break;     // cheering in place first
                    if (MoveToTarget() && !NextWaypoint()) Destroy(gameObject);
                    break;
            }

            if (InLine || State == CustomerState.Queued)
                SetTint(Time.time < frownUntil ? Color.Lerp(baseColor, Color.red, 0.6f) : baseColor);

            bool walking = State == CustomerState.Walking || State == CustomerState.Leaving || State == CustomerState.GoingToSeat;
            if (anim != null)
                anim.Play(AnimFor(walking));
            else if (visual != null)
            {
                float bob = walking ? Mathf.Abs(Mathf.Sin(Time.time * 12f)) * 0.06f : 0f;
                visual.localPosition = new Vector3(0f, bob, 0f);
            }
        }

        string AnimFor(bool walking)
        {
            if (State == CustomerState.Eating) return eatTime > eatTotal - 1.2f ? "Sit" : "Eat";
            if (State == CustomerState.Leaving && Time.time < cheerUntil) return "Cheer";
            if (walking && (transform.position - target).sqrMagnitude > 0.0004f) return "Walk";
            return "Idle";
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

        public void DrawLabel()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            if (State == CustomerState.Eating)
            {
                if (!gm.WorldToGui(transform.position + Vector3.up * 1.55f, out Vector2 e)) return;
                GUI.Box(new Rect(e.x - 62f, e.y - 50f, 124f, 50f), GUIContent.none, gm.StyleBubble);
                GUI.Label(new Rect(e.x - 58f, e.y - 49f, 116f, 26f), Lang.T("Kumakain...", "Eating..."), UiKit.Label(17, UiKit.Brown, TextAnchor.MiddleCenter));
                gm.Bar(new Rect(e.x - 50f, e.y - 21f, 100f, 9f), 1f - eatTime / eatTotal, UiKit.Yellow);
                return;
            }
            // Orders are only readable up close: zoomed into the counter, and only once the
            // customer has reached the counter (not while still walking in).
            if (!OrderVisible) return;

            var sb = new StringBuilder();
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
            p.y = Mathf.Clamp(p.y, 66f, GameManager.VirtualHeight - GameManager.BottomBarHeight - 6f - h);
            GUI.Box(new Rect(p.x - w / 2f, p.y, w, h), GUIContent.none, gm.StyleBubble);
            GUI.Label(new Rect(p.x - w / 2f + 8f, p.y + 4f, w - 16f, h - 24f), text, txt);

            float fill = MaxPatience > 0f ? Patience / MaxPatience : 0f;
            Color c = fill > 0.5f ? UiKit.Green : fill > 0.25f ? UiKit.Yellow : UiKit.Red;
            gm.Bar(new Rect(p.x - w / 2f + 10f, p.y + h - 20f, w - 20f, 9f), fill, c);
        }
    }
}
