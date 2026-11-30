using System;
using UnityEngine;

namespace Carinderia
{
    public enum StaffRole { Cleaner, Stocker, Cook, Waiter }

    /// <summary>
    /// A hired helper who does exactly one kind of job, during prep and the lunch rush:
    /// - Cleaner: clears used plates, wipes tables (after the plates are gone), sweeps spills.
    /// - Stocker: unpacks delivery boxes in the bodega into the pantry.
    /// - Cook (tagasaing): keeps the rice pot going when it runs low and there is bigas.
    /// Walks to the job, works for a moment, then goes back to their spot.
    /// </summary>
    public class StaffWorker : MonoBehaviour
    {
        public StaffRole Role { get; private set; }
        public bool Busy => state == State.Walking || state == State.Working;

        enum State { Idle, Walking, Working, Returning }

        const float Speed = 2.4f;
        const float WorkTime = 1.2f;

        State state;
        Vector3 home;
        Transform visual;
        Vector3 target;
        Action job;
        Func<bool> stillNeeded;
        float workLeft;
        CharacterAnimator anim;

        public void Init(StaffRole role, Vector3 homePos, Transform visualRoot)
        {
            Role = role;
            home = homePos;
            visual = visualRoot;
            if (visual != null && visual.childCount > 0)
                anim = CharacterAnimator.Attach(visual.GetChild(0).gameObject, StaffLook.ModelFor(role));
            transform.position = home;
            state = State.Idle;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            bool working = gm.CurrentPhase == Phase.Prep || gm.CurrentPhase == Phase.Service;
            float dt = Time.deltaTime;

            switch (state)
            {
                case State.Idle:
                case State.Returning:
                    if (working && FindJob(gm)) { state = State.Walking; break; }
                    if (state == State.Returning && Go(home, dt)) state = State.Idle;
                    if (state == State.Idle) Face(IdleFacing());
                    break;

                case State.Walking:
                    if (!stillNeeded()) { state = State.Returning; break; }
                    if (Go(target, dt)) { state = State.Working; workLeft = WorkTime; }
                    break;

                case State.Working:
                    if (!stillNeeded()) { state = State.Returning; break; }
                    if ((workLeft -= dt) > 0f) break;
                    job();
                    state = State.Returning;   // picks up the next job right away if there is one
                    break;
            }

            bool walking = (state == State.Walking || state == State.Returning) && (transform.position - (state == State.Walking ? target : home)).sqrMagnitude > 0.001f;
            if (anim != null)
                anim.Play(state == State.Working ? "Work" : walking ? "Walk" : "Idle");
            else if (visual != null)
            {
                visual.localPosition = new Vector3(0f, walking ? Mathf.Abs(Mathf.Sin(Time.time * 12f)) * 0.06f : 0f, 0f);
            }
        }

        // ---- Jobs -------------------------------------------------------------------------------
        bool FindJob(GameManager gm)
        {
            switch (Role)
            {
                case StaffRole.Cleaner: return FindCleaningJob(gm);
                case StaffRole.Stocker: return FindBox(gm);
                case StaffRole.Waiter: return FindTableJob(gm);
                default: return FindRiceJob(gm);
            }
        }

        bool FindCleaningJob(GameManager gm)
        {
            float best = float.MaxValue;
            bool found = false;
            Vector3 here = transform.position;

            foreach (var seat in gm.Builder.Seats)
            {
                if (!seat.dirty) continue;
                Vector3 spot = seat.plate != null ? seat.plate.transform.position : Vector3.Lerp(seat.position, seat.tableCenter, 0.5f);
                float d = (spot - here).sqrMagnitude;
                if (d >= best) continue;
                best = d; found = true;
                var s = seat;
                Set(StandNear(spot, 0.6f), () => gm.CleanSeat(s), () => s.dirty);
            }
            foreach (var table in gm.Builder.Tables)
            {
                if (!table.stained || table.DirtyPlates > 0) continue;
                float d = (table.center - here).sqrMagnitude;
                if (d >= best) continue;
                best = d; found = true;
                var t = table;
                Set(StandNear(t.center, 0.75f), () => gm.WipeTable(t), () => t.stained && t.DirtyPlates == 0);
            }
            foreach (var item in gm.Builder.LitterItems)
            {
                float d = (item.transform.position - here).sqrMagnitude;
                if (d >= best) continue;
                best = d; found = true;
                var it = item;
                Set(StandNear(it.transform.position, 0.45f), () => gm.SweepLitter(it), () => it != null);
            }
            return found;
        }

        /// <summary>Restaurant: take orders at tables, then bring the food once everything is on the trays.</summary>
        bool FindTableJob(GameManager gm)
        {
            if (gm.Spawner == null || gm.CurrentPhase != Phase.Service) return false;
            float best = float.MaxValue;
            bool found = false;
            foreach (var c in gm.Spawner.Active)
            {
                if (c == null || c.State != CustomerState.AtTable || c.TableSeat == null) continue;
                bool take = !c.OrderTaken;
                if (!take && !gm.CanServeTable(c)) continue;
                Vector3 spot = Vector3.Lerp(c.TableSeat.position, c.TableSeat.tableCenter, 0.5f);
                float d = (spot - transform.position).sqrMagnitude;
                if (d >= best) continue;
                best = d; found = true;
                var cust = c;
                if (take) Set(StandNear(c.TableSeat.position, 0.6f), () => cust.TakeOrder(),
                              () => cust != null && cust.State == CustomerState.AtTable && !cust.OrderTaken);
                else Set(StandNear(c.TableSeat.position, 0.6f), () => gm.TryServeTable(cust, true),
                         () => cust != null && cust.State == CustomerState.AtTable && gm.CanServeTable(cust));
            }
            return found;
        }

        bool FindBox(GameManager gm)
        {
            float best = float.MaxValue;
            bool found = false;
            foreach (var box in gm.Builder.DeliveryBoxes)
            {
                float d = (box.transform.position - transform.position).sqrMagnitude;
                if (d >= best) continue;
                best = d; found = true;
                var b = box;
                Set(StandNear(b.transform.position, 0.55f), () => gm.ReceiveBox(b), () => b != null);
            }
            return found;
        }

        bool FindRiceJob(GameManager gm)
        {
            var pot = gm.RicePot;
            if (pot == null || !pot.StaffShouldCook) return false;
            Set(home, () => pot.TryStartCooking(), () => pot.StaffShouldCook);
            return true;
        }

        void Set(Vector3 standAt, Action doIt, Func<bool> needed)
        {
            target = standAt;
            job = doIt;
            stillNeeded = needed;
        }

        /// <summary>A spot on the floor a little way from the job, on the side the worker is coming from.</summary>
        Vector3 StandNear(Vector3 jobPos, float distance)
        {
            Vector3 from = transform.position - jobPos;
            from.y = 0f;
            if (from.sqrMagnitude < 0.0001f) from = Vector3.back;
            Vector3 p = jobPos + from.normalized * distance;
            p.y = home.y;
            return p;
        }

        Vector3 IdleFacing() => Role == StaffRole.Cook ? Vector3.forward : Vector3.back;

        // Corners to walk through first (around the stall wall to the dining extension), for routeTo.
        readonly System.Collections.Generic.List<Vector3> route = new System.Collections.Generic.List<Vector3>();
        Vector3 routeTo = new Vector3(float.NaN, 0f, 0f);

        /// <summary>Walk to a spot, taking a detour if a wall is in the way. True on arrival.</summary>
        bool Go(Vector3 to, float dt)
        {
            if ((to - routeTo).sqrMagnitude > 0.0001f || float.IsNaN(routeTo.x))
            {
                routeTo = to;
                route.Clear();
                var b = GameManager.Instance != null ? GameManager.Instance.Builder : null;
                if (b != null) route.AddRange(b.StaffRoute(transform.position, to));
            }
            if (route.Count > 0)
            {
                Vector3 leg = route[0];
                leg.y = transform.position.y;
                if (Move(leg, dt)) route.RemoveAt(0);
                return false;
            }
            return Move(to, dt);
        }

        bool Move(Vector3 to, float dt)
        {
            Vector3 d = to - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0004f) Face(d);
            transform.position = Vector3.MoveTowards(transform.position, to, Speed * dt);
            return (transform.position - to).sqrMagnitude < 0.0004f;
        }

        void Face(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), 0.25f);
        }

        public void DrawLabel()
        {
            if (state != State.Working) return;
            var gm = GameManager.Instance;
            if (gm.CompactLabels) return;   // zoomed out: you can see them working
            string text = Role == StaffRole.Cleaner ? Lang.T("Naglilinis...", "Cleaning...")
                        : Role == StaffRole.Stocker ? Lang.T("Nagtatabi...", "Unpacking...")
                        : Role == StaffRole.Waiter ? Lang.T("Nagsisilbi...", "Serving...")
                        : Lang.T("Nagsasaing...", "Cooking rice...");
            gm.WorldLabel(transform.position + Vector3.up * 1.75f, text, 130f);
        }
    }
}
