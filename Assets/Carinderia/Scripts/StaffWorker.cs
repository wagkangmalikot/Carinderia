using System;
using UnityEngine;

namespace Carinderia
{
    public enum StaffRole { Cleaner, Stocker, Cook, Waiter, Server, Cashier, HeadCook, Manager, Cleaner2, Waiter2, HeadCook2 }

    public static class StaffRoles
    {
        /// <summary>The job a role does (the second cleaner does the cleaner's job).</summary>
        public static StaffRole Base(StaffRole r) => r == StaffRole.Cleaner2 ? StaffRole.Cleaner : r == StaffRole.Waiter2 ? StaffRole.Waiter
                                                   : r == StaffRole.HeadCook2 ? StaffRole.HeadCook : r;
        public static StaffRole? Second(StaffRole r) => r == StaffRole.Cleaner ? StaffRole.Cleaner2 : r == StaffRole.Waiter ? StaffRole.Waiter2
                                                      : r == StaffRole.HeadCook ? StaffRole.HeadCook2 : (StaffRole?)null;
    }

    /// <summary>
    /// A hired helper who does exactly one kind of job, during prep and the lunch rush:
    /// - Cleaner: clears used plates, wipes tables (after the plates are gone), sweeps spills.
    /// - Stocker: unpacks delivery boxes in the bodega into the pantry, and packs takeout orders at the counter.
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
        string workClip = "Work";
        float workTime = WorkTime;
        Vector3 faceAt = new Vector3(float.NaN, 0f, 0f);

        // ---- Tamad: now and then (realistic, while open) a staff member slacks off — sits, plays on their phone —
        //      and does nothing until you tap them ("Gisingin!"). Then they get back to work: "Opo, boss!"
        public bool Lazy { get; private set; }
        float SpeedMul => GameManager.Instance != null ? GameManager.Instance.StaffSpeed(Role) : 1f;   // experience (interview)
        float nextLazyAt = -1f;
        string lazyLine;
        static readonly string[] LazyFil = { "Nagse-cellphone...", "Zzz... natutulog", "Nakikipagkwentuhan...", "Nagmemeryenda..." };
        static readonly string[] LazyEn = { "On their phone...", "Zzz... dozing off", "Chatting...", "Having a snack..." };

        public void Test_SetLazy() => Lazy = true;

        public void Wake()
        {
            if (!Lazy) return;
            Lazy = false;
            nextLazyAt = Time.time + UnityEngine.Random.Range(60f, 130f) * GameManager.Instance.StaffLazyGap(Role);
            Sfx.Play("tap");
            GameManager.Instance.FloatText(transform.position + Vector3.up * 2.1f, Lang.T("Opo, boss!", "Yes, boss!"), UiKit.DarkGreen, "staff");
        }

        void UpdateLazy(GameManager gm)
        {
            if (!GameManager.RealisticProgress || gm.CurrentPhase != Phase.Service || gm.TutorialActive) { if (gm.CurrentPhase != Phase.Service) Lazy = false; return; }
            if (nextLazyAt < 0f) nextLazyAt = Time.time + UnityEngine.Random.Range(40f, 100f) * gm.StaffLazyGap(Role);
            if (Role != StaffRole.Manager && !Lazy && (state == State.Idle || state == State.Returning) && Time.time >= nextLazyAt)
            {
                Lazy = true;
                gm.NoteStaffLazy(Role);   // counted on the Staff screen (fire them if it keeps happening)
                int i = UnityEngine.Random.Range(0, LazyFil.Length);
                lazyLine = Lang.T(LazyFil[i], LazyEn[i]);
                state = State.Returning;   // drifts home and slacks there
            }
        }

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
            UpdateLazy(gm);
            if (Lazy) working = false;   // tamad: ignores the work until you tap them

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
                    if (Go(target, dt)) { state = State.Working; workLeft = workTime; }
                    break;

                case State.Working:
                    if (!stillNeeded()) { state = State.Returning; break; }
                    if (!float.IsNaN(faceAt.x)) Face(faceAt - transform.position);
                    if ((workLeft -= dt) > 0f) break;
                    job();
                    state = State.Returning;   // picks up the next job right away if there is one
                    break;
            }

            bool walking = (state == State.Walking || state == State.Returning) && (transform.position - (state == State.Walking ? target : home)).sqrMagnitude > 0.001f;
            if (anim != null)
            {
                if (Lazy && !walking) anim.Play("Idle");
                else if (state != State.Working || !anim.Play(workClip)) anim.Play(state == State.Working ? "Work" : walking ? "Walk" : "Idle");
            }
            else if (visual != null)
            {
                visual.localPosition = new Vector3(0f, walking ? Mathf.Abs(Mathf.Sin(Time.time * 12f)) * 0.06f : 0f, 0f);
            }
        }

        // ---- Jobs -------------------------------------------------------------------------------
        bool FindJob(GameManager gm) => Role == StaffRole.Manager ? FindManagerJob(gm) : FindJobAs(Role, gm);
        StaffRole Job => StaffRoles.Base(Role);

        /// <summary>Manager: wake anyone slacking first, then do the work of whoever is absent today.</summary>
        bool FindManagerJob(GameManager gm)
        {
            StaffWorker sleeper = null;
            float best = float.MaxValue;
            foreach (StaffRole r in Enum.GetValues(typeof(StaffRole)))
            {
                var w = r == Role ? null : gm.Builder.GetStaff(r);
                if (w == null || !w.Lazy) continue;
                float d = (w.transform.position - transform.position).sqrMagnitude;
                if (d < best) { best = d; sleeper = w; }
            }
            if (sleeper != null)
            {
                var s = sleeper;
                Set(StandNear(s.transform.position, 0.6f), () => s.Wake(), () => s != null && s.Lazy, "Work", 0.6f, s.transform.position);
                return true;
            }
            foreach (StaffRole r in Enum.GetValues(typeof(StaffRole)))
                if (r != Role && gm.IsAbsent(r) && FindJobAs(r, gm)) return true;
            return false;
        }

        bool FindJobAs(StaffRole role, GameManager gm)
        {
            switch (StaffRoles.Base(role))
            {
                case StaffRole.Cleaner: return FindCleaningJob(gm);
                case StaffRole.Stocker: return FindBox(gm) || FindPackingJob(gm);
                case StaffRole.Waiter: return FindTableJob(gm);
                case StaffRole.Server: return FindCounterJob(gm);
                case StaffRole.Cashier: return FindPaymentJob(gm);
                case StaffRole.HeadCook: return FindCookingJob(gm);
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
                if (!seat.dirty || Taken(seat)) continue;
                Vector3 spot = seat.plate != null ? seat.plate.transform.position : Vector3.Lerp(seat.position, seat.tableCenter, 0.5f);
                float d = (spot - here).sqrMagnitude;
                if (d >= best) continue;
                best = d; found = true;
                var s = seat;
                Set(StandNear(spot, 0.6f), () => gm.CleanSeat(s), () => s.dirty, on: s);
            }
            foreach (var table in gm.Builder.Tables)
            {
                if (!table.stained || table.DirtyPlates > 0 || Taken(table)) continue;
                float d = (table.center - here).sqrMagnitude;
                if (d >= best) continue;
                best = d; found = true;
                var t = table;
                Set(StandNear(t.center, 0.75f), () => gm.WipeTable(t), () => t.stained && t.DirtyPlates == 0, on: t);
            }
            // Dishes in the lababo: wash them (after the tables, since a table nearby usually wins on distance)
            if (gm.SinkPlates > 0 && gm.Builder.HasPrepStations && !Taken("sink"))
            {
                float d = (gm.Builder.SinkSpot - here).sqrMagnitude + 4f;
                if (d < best)
                {
                    best = d; found = true;
                    Set(gm.Builder.SinkSpot, () => gm.WashPlates(true), () => gm.SinkPlates > 0, "Wash", 2.5f, gm.Builder.SinkPos, on: "sink");
                }
            }
            foreach (var item in gm.Builder.LitterItems)
            {
                if (Taken(item)) continue;
                float d = (item.transform.position - here).sqrMagnitude;
                if (d >= best) continue;
                best = d; found = true;
                var it = item;
                Set(StandNear(it.transform.position, 0.45f), () => gm.SweepLitter(it), () => it != null, on: item);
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
                if (c == null || Taken(c)) continue;
                if (c != null && c.WaitingBill && c.TableSeat != null)
                {   // bring the bill
                    float db = (c.TableSeat.position - transform.position).sqrMagnitude;
                    if (db < best)
                    {
                        best = db; found = true;
                        var bc = c;
                        Set(StandNear(c.TableSeat.position, 0.6f), () => gm.BringBill(bc, true), () => bc != null && bc.WaitingBill, on: bc);
                    }
                    continue;
                }
                if (c == null || c.State != CustomerState.AtTable || c.TableSeat == null) continue;
                bool take = !c.OrderTaken;
                if (!take && !gm.CanServeTable(c)) continue;
                Vector3 spot = Vector3.Lerp(c.TableSeat.position, c.TableSeat.tableCenter, 0.5f);
                float d = (spot - transform.position).sqrMagnitude;
                if (d >= best) continue;
                best = d; found = true;
                var cust = c;
                if (take) Set(StandNear(c.TableSeat.position, 0.6f), () => cust.TakeOrder(),
                              () => cust != null && cust.State == CustomerState.AtTable && !cust.OrderTaken, on: cust);
                else Set(StandNear(c.TableSeat.position, 0.6f), () => gm.TryServeTable(cust, true),
                         () => cust != null && cust.State == CustomerState.AtTable && gm.CanServeTable(cust), on: cust);
            }
            return found;
        }

        /// <summary>Server: hand the next ready item to a customer waiting at the counter.</summary>
        bool FindCounterJob(GameManager gm)
        {
            if (gm.Spawner == null || gm.CurrentPhase != Phase.Service) return false;
            foreach (var c in gm.Spawner.Active)
            {
                if (c == null || c.State != CustomerState.Waiting || c.TableService) continue;
                foreach (var id in c.NeededItems)
                {
                    if (!gm.StaffItemReady(id)) continue;
                    if (!gm.HasPackFor(c)) { gm.WarnNoPacks(); continue; }
                    var cust = c; var item = id;
                    Set(home, () => gm.StaffServe(cust, item), () => cust != null && cust.State == CustomerState.Waiting && cust.Needs(item) && gm.StaffItemReady(item) && gm.HasPackFor(cust),
                        "Place", 0.9f, cust.transform.position);
                    return true;
                }
            }
            return false;
        }

        /// <summary>Cashier: take the payment of whoever is at the front of the cashier line.</summary>
        bool FindPaymentJob(GameManager gm)
        {
            if (gm.Spawner == null || gm.CurrentPhase != Phase.Service) return false;
            var c = gm.Spawner.PayFront;
            if (c == null || !c.AtCashier || c.State != CustomerState.ToPay || gm.ActiveModal == Modal.Payment) return false;
            Set(home, () => gm.StaffTakePayment(c), () => c != null && gm.Spawner.PayFront == c && c.AtCashier && c.State == CustomerState.ToPay,
                "Place", 2.2f, c.transform.position);
            return true;
        }

        /// <summary>Head cook: finished pots to the trays first, then start a dish that's running low on an empty stove.</summary>
        bool FindCookingJob(GameManager gm)
        {
            foreach (var b in gm.Burners)
            {
                if (b == null || !b.gameObject.activeInHierarchy) continue;
                if (b.State != BurnerState.Done && b.State != BurnerState.Burnt || Taken(b)) continue;
                var bb = b;
                Set(StandNear(b.transform.position, 0.75f), () => gm.StaffCollect(bb), () => bb.State == BurnerState.Done || bb.State == BurnerState.Burnt,
                    "Work", 0.8f, b.transform.position, on: bb);
                return true;
            }
            var r = gm.HeadCookPick();
            if (r == null || Taken(r)) return false;
            // the cook's own stoves first (realistic: burners 3+); your two only if the cook has none
            bool hasOwn = false;
            foreach (var b in gm.Burners) if (b != null && b.gameObject.activeInHierarchy && gm.IsStaffStove(b)) hasOwn = true;
            foreach (var b in gm.Burners)
            {
                if (b == null || !b.gameObject.activeInHierarchy || b.State != BurnerState.Empty || Taken(b)) continue;
                if (hasOwn && !gm.IsStaffStove(b)) continue;
                var bb = b;
                Set(StandNear(b.transform.position, 0.75f), () => gm.StaffCook(bb, r), () => bb.State == BurnerState.Empty && gm.HeadCookPick() == r,
                    "Chop", 2f, b.transform.position, on: bb, on2: r);
                return true;
            }
            return false;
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
                // behind the box (not in front): near the front wall the storage camera would cut him in half
                Vector3 spot = StandNear(b.transform.position, 0.55f);
                spot.x = b.transform.position.x;
                spot.z = Mathf.Clamp(b.transform.position.z + 0.45f, gm.Builder.StorageMinZ + StallBuilder.StockerDepth,
                                     gm.Builder.StorageMaxZ - 0.7f);
                Set(spot, () => gm.ReceiveBox(b), () => b != null, face: b.transform.position);
            }
            return found;
        }

        bool FindPackingJob(GameManager gm)
        {
            if (!gm.StaffCanPack) return false;
            Vector3 spot = gm.Builder.PackingSpot;
            Set(spot, () => gm.StaffPackOne(), () => gm.StaffCanPack, "Place", 2f, spot + Vector3.back);
            return true;
        }

        bool FindRiceJob(GameManager gm)
        {
            var pot = gm.RicePot;
            if ((pot == null || !pot.StaffShouldCook) && gm.PrepRequests > 0 && gm.Builder.HasPrepStations)
            {   // the cook washes and chops for each pot you start
                Set(gm.Builder.BoardSpot, () => gm.PrepRequests--, () => gm.PrepRequests > 0, "Chop", 2f, gm.Builder.BoardPos);
                return true;
            }
            if (pot == null || !pot.StaffShouldCook) return false;
            Set(home, () => pot.TryStartCooking(), () => pot.StaffShouldCook);
            return true;
        }

        object claim, claim2;   // what this job is on, so a second worker picks something else

        bool Taken(object o)
        {
            var gm = GameManager.Instance;
            foreach (StaffRole r in Enum.GetValues(typeof(StaffRole)))
            {
                var w = gm.Builder.GetStaff(r);
                if (w != null && w != this && w.Busy && !w.Lazy && (Equals(w.claim, o) || Equals(w.claim2, o))) return true;
            }
            return false;
        }

        void Set(Vector3 standAt, Action doIt, Func<bool> needed, string clip = "Work", float seconds = WorkTime, Vector3? face = null,
                 object on = null, object on2 = null)
        {
            claim = on; claim2 = on2;
            target = standAt;
            job = doIt;
            stillNeeded = needed;
            workClip = clip;
            workTime = seconds / SpeedMul;
            faceAt = face ?? new Vector3(float.NaN, 0f, 0f);
        }

        /// <summary>A spot on the floor a little way from the job, on the side the worker is coming from.</summary>
        Vector3 StandNear(Vector3 jobPos, float distance)
        {
            Vector3 from = transform.position - jobPos;
            from.y = 0f;
            if (from.sqrMagnitude < 0.0001f) from = Vector3.back;
            Vector3 p = jobPos + from.normalized * distance;
            var b = GameManager.Instance != null ? GameManager.Instance.Builder : null;
            p.y = b != null && b.IsUpstairs(jobPos) ? b.UpFloorY : home.y;   // a job in the function room is up there
            return p;
        }

        Vector3 IdleFacing() => Job == StaffRole.Cook || Job == StaffRole.HeadCook ? Vector3.forward : Vector3.back;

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
            transform.position = Vector3.MoveTowards(transform.position, to, Speed * SpeedMul * dt);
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
            var gm = GameManager.Instance;
            if (Lazy)
            {   // the slacker: what they're doing instead, and a button to get them moving
                if (gm.WorldButton(transform.position + Vector3.up * 2.0f, "staff", gm.CompactLabels ? "Zzz" : lazyLine + Lang.T("  Gisingin!", "  Wake up!"), UiKit.Orange))
                    Wake();
                return;
            }
            if (state != State.Working) return;
            if (gm.CompactLabels) return;   // zoomed out: you can see them working
            string text = workClip == "Wash" ? Lang.T("Naghuhugas...", "Washing...")
                        : workClip == "Chop" ? Lang.T("Naghihiwa...", "Chopping...")
                        : Job == StaffRole.Manager ? Lang.T("Nagma-manage...", "Managing...")
                        : Job == StaffRole.Cleaner ? Lang.T("Naglilinis...", "Cleaning...")
                        : Job == StaffRole.Stocker ? (workClip == "Place" ? Lang.T("Nagpa-pack...", "Packing...") : Lang.T("Nagtatabi...", "Unpacking..."))
                        : Job == StaffRole.Waiter || Job == StaffRole.Server ? Lang.T("Nagsisilbi...", "Serving...")
                        : Job == StaffRole.Cashier ? Lang.T("Nagsusukli...", "Giving change...")
                        : Job == StaffRole.HeadCook ? Lang.T("Nagluluto...", "Cooking...")
                        : Lang.T("Nagsasaing...", "Cooking rice...");
            gm.WorldLabel(transform.position + Vector3.up * 1.75f, text, 130f);
        }
    }
}
