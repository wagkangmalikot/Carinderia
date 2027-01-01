using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// From doing everything yourself to running the business:
    ///  - Opening checklist (realistic): before you open, sweep the front, wipe the counter and tables, set out the
    ///    trays and sandok, open the gas and check the tank, put change in the drawer, hang the "BUKAS" sign.
    ///    Hired staff do their part every morning; you do the rest.
    ///  - Three more staff for the counter and kitchen, so in the end you only manage:
    ///      Taga-hain (server)  serves customers at the counter from the trays, rice pot and drinks
    ///      Kahera (cashier)     takes the payment and gives the right change (and collects utang)
    ///      Kusinero (head cook) cooks the ulam that's running low, and moves finished pots to the trays
    ///    They need the store to grow first (permits, customers served, the renovation) when realistic.
    /// </summary>
    public partial class GameManager
    {
        // ------------------------------------------------------------------ hiring requirements
        /// <summary>What's still needed before this staff member can be hired (short text), or null.</summary>
        public string HireBlocker(StaffRole role)
        {
            if (!RealisticProgress) return null;
            var first = StaffRoles.Base(role);
            if (first != role)   // the second one comes after the first
                return Hired(first) || IsAbsent(first) ? null : Lang.T(RoleName(first) + " muna", RoleName(first) + " first");
            switch (role)
            {
                case StaffRole.Manager:
                    return StaffCount < 2 ? Lang.T("2 staff muna", "Hire 2 staff first") : null;
                case StaffRole.Server:
                    if (!Data.permits.Contains("barangay")) return Lang.T("Barangay permit", "Barangay permit");
                    if (Data.totalServed < 80) return Lang.T("80 na customer", "Serve 80 first");
                    return null;
                case StaffRole.Cashier:
                    if (!Data.permits.Contains("business")) return Lang.T("Business permit", "Business permit");
                    if (Data.totalServed < 150) return Lang.T("150 na customer", "Serve 150 first");
                    return null;
                default: return null;
            }
        }

        // ------------------------------------------------------------------ server (taga-hain)
        /// <summary>Is there one of these to hand over right now?</summary>
        public bool StaffItemReady(string id)
        {
            if (id == GameDatabase.RiceId) return RicePot != null && RicePot.TotalCups > 0;
            if (GameDatabase.IsDrink(id)) return GetPantry(id) > 0;
            return Trays.TryGetValue(id, out var t) && t.Servings > 0;
        }

        /// <summary>The server hands one item to a customer at the counter. Returns true if it was served.</summary>
        public bool StaffServe(Customer c, string id)
        {
            if (c == null || CurrentPhase != Phase.Service || c.State != CustomerState.Waiting || !c.Needs(id) || !StaffItemReady(id) || !HasPackFor(c)) return false;
            float stars;
            if (id == GameDatabase.RiceId)
            {
                bool cold = RicePot.IsCold;
                if (!RicePot.TakeCup()) return false;
                stars = cold ? ColdRiceStars() : 2f;
            }
            else if (GameDatabase.IsDrink(id))
            {
                if (!TakeDrink(id)) return false;
                stars = 2f;
            }
            else
            {
                var tray = Trays[id];
                if (!tray.Take(out stars)) return false;
                stars = ServeStarsFor(tray, stars);
            }
            PackFor(c);
            c.Deliver(id, stars);
            CountGoalServe(id);
            Sfx.Play("serve", 0.6f);
            if (c.OrderComplete)
            {
                if (PayImmediately && !Covered(StaffRole.Cashier)) Payment.Open(c);
                else Spawner.SendToPay(c);
            }
            return true;
        }

        // ------------------------------------------------------------------ cashier (kahera)
        /// <summary>The cashier takes the payment of the customer at the front of the line: right change every time.</summary>
        public bool StaffTakePayment(Customer c)
        {
            if (c == null || CurrentPhase != Phase.Service || c.State != CustomerState.ToPay || Spawner.PayFront != c || !c.AtCashier
                || ActiveModal == Modal.Payment) return false;
            int total = c.Total;
            string extra = "";
            int owed = RealisticProgress ? UtangOnVisit(c.RegularId, 0f, out _) : 0;   // the cashier collects it in full
            if (owed > 0) { total += owed; extra = Lang.T(" (kasama ang utang)", " (with the old utang)"); }
            int tip = Mathf.RoundToInt(c.Happiness * Mathf.Max(0f, c.AvgStars - 1f) * 5f * (1f + 0.1f * Data.Cozy) * EventTipBonus);
            if (RealisticProgress)
            {   // what the cashier took in lands in the drawer too (largest bills first)
                int rest = total;
                foreach (int v in new[] { 1000, 500, 200, 100, 50, 20, 10, 5, 1 }) { int n = rest / v; if (n > 0) AddCash(v, n); rest -= n * v; }
            }
            OnPaymentDone(c, total, tip, true, Lang.T("Kahera: tamang sukli" + extra + ". \"Salamat po!\"", "Cashier: right change" + extra + ". \"Thank you!\"")
                                               + (tip > 0 ? " Tip +" + GameDatabase.Peso(tip) : ""));
            return true;
        }

        // ------------------------------------------------------------------ head cook (kusinero)
        bool GasReady => !RealisticProgress || Data.gas >= GasPerBatch || GetPantry(LpgId) > 0;

        /// <summary>The dish the head cook should cook next: one for now (lunch / merienda) that's running low
        /// (under 4 servings, counting pots already on the stove) and that there are ingredients and gas for.</summary>
        public RecipeDef HeadCookPick()
        {
            if ((CurrentPhase != Phase.Prep && CurrentPhase != Phase.Service) || !GasReady) return null;
            bool merienda = MeriendaPeriod;
            RecipeDef best = null;
            int bestStock = int.MaxValue;
            foreach (var r in UnlockedRecipes)
            {
                if (r.merienda != merienda || !Trays.TryGetValue(r.id, out var t) || BatchesPossible(r) <= 0) continue;
                int stock = t.Servings + Burners.Count(b => b.Recipe == r && (b.State == BurnerState.Cooking || b.State == BurnerState.Done)) * ServingsPerBatch(r);
                if (stock >= 4 || stock >= bestStock) continue;
                best = r; bestStock = stock;
            }
            return best;
        }

        public bool StaffCook(Burner b, RecipeDef r)
        {
            if (b == null || r == null || b.State != BurnerState.Empty || BatchesPossible(r) <= 0 || !GasReady) return false;
            if (ActiveModal != Modal.None && pickerBurner == b) return false;   // you're cooking on this one
            if (!UseGasForBatch()) return false;
            foreach (var kv in r.ingredients) AddPantry(kv.Key, -kv.Value);
            MenuToday.Add(r.id);
            b.StartCooking(r, GetMastery(r.id) >= 10 ? 3 : 2, true);   // steady 2 stars; 3 once the dish is well practised
            Sfx.Play(r.merienda ? "fry" : "sizzle", 0.6f);
            Toast(Lang.T("Nagluto ang kusinero ng " + r.name + ".", "Your head cook is cooking " + r.name + "."));
            return true;
        }

        /// <summary>A finished pot goes to the tray (a burnt one is thrown out).</summary>
        public void StaffCollect(Burner b) { if (b != null) b.CollectToTray(); }

        // ------------------------------------------------------------------ opening checklist
        static readonly string[] OpenTasks = { "sweep", "wipe", "trays", "gas", "float", "sign" };
        readonly HashSet<string> openTasksDone = new HashSet<string>();
        bool gasOpenedByCooking;   // cooked in the morning: the gas is already open
        string openTaskDoing;
        float openTaskEnds;
        const float OpenTaskSeconds = 1.2f;

        /// <summary>Realistic days after the first: the checklist comes before "Open the stall!".</summary>
        public bool NeedsOpeningChecklist => RealisticProgress && !TutorialActive && Data.day >= 2;
        public bool ChecklistComplete => OpenTasksNow.All(OpenTaskDone);
        /// <summary>A restaurant also sets the tables (GameManager.Restaurant2.cs).</summary>
        string[] OpenTasksNow => Data != null && Data.restaurant ? RestoOpenTasks : OpenTasks;
        static readonly string[] RestoOpenTasks = { "sweep", "wipe", "tables", "trays", "gas", "float", "sign" };
        bool OpenTaskDone(string id) => openTasksDone.Contains(id) || OpenTaskStaff(id) != null;

        /// <summary>A hired cashier who is here and awake takes the money. Asleep or absent: you can.</summary>
        public bool CashierOnDuty
        {
            get
            {
                if (!Data.staffCashier) return false;
                var w = Builder.GetStaff(StaffRole.Cashier);
                return w == null || !w.Lazy;
            }
        }

        /// <summary>Who does this job today: either hire, or the manager for an absent one (null: nobody).</summary>
        StaffRole? CoveredBy(StaffRole r)
        {
            var two = StaffRoles.Second(r);
            if (Hired(r)) return r;
            if (two != null && Hired(two.Value)) return two.Value;
            if (Data.staffManager && (IsAbsent(r) || (two != null && IsAbsent(two.Value)))) return StaffRole.Manager;
            return null;
        }
        bool Covered(StaffRole r) => CoveredBy(r) != null;

        string CoveredName(StaffRole r) { var who = CoveredBy(r); return who == null ? null : RoleName(who.Value); }

        /// <summary>Who on the staff does this every morning (null: it's yours).</summary>
        string OpenTaskStaff(string id)
        {
            switch (id)
            {
                case "sweep": case "wipe": return CoveredName(StaffRole.Cleaner);
                case "trays": return CoveredName(StaffRole.Server);
                case "tables": return CoveredName(StaffRole.Waiter);
                case "gas": return CoveredName(StaffRole.HeadCook) ?? CoveredName(StaffRole.Cook);
                case "float": return CoveredName(StaffRole.Cashier);
                default: return null;
            }
        }

        static string OpenTaskName(string id)
        {
            switch (id)
            {
                case "sweep": return Lang.T("Walisin ang harap ng tindahan", "Sweep the front of the stall");
                case "wipe": return Lang.T("Punasan ang counter at mga mesa", "Wipe the counter and tables");
                case "trays": return Lang.T("Ilabas ang mga tray at sandok", "Set out the trays and ladles");
                case "tables": return Lang.T("Ayusin ang mga mesa (plato at kubyertos)", "Set the tables (plates and cutlery)");
                case "gas": return Lang.T("Buksan ang gas, tingnan ang tangke", "Open the gas, check the tank");
                case "float": return Lang.T("Maglagay ng barya sa kaha", "Put change in the cash drawer");
                default: return Lang.T("Itaas ang pinto, isabit ang \"BUKAS\"", "Roll up the door, hang the \"OPEN\" sign");
            }
        }

        static string OpenTaskIcon(string id) => id == "sweep" || id == "wipe" ? "broom" : id == "trays" ? "basket" : id == "tables" ? "table" : id == "gas" ? "pot"
                                                : id == "float" ? "coin" : "store";

        /// <summary>The "Open the stall!" button: the checklist first if anything's left, else open.</summary>
        void TryOpenStall()
        {
            if (!HasFoodToSell && !TutorialActive) { NeedFoodFirst(); return; }   // nothing cooked yet: no opening
            if (NeedsOpeningChecklist && !ChecklistComplete) { ClearStuckOpenTask(); ActiveModal = Modal.OpenChecklist; Sfx.Play("tap"); return; }
            OpenStall();
        }

        /// <summary>Food ready to sell: an ulam tray with servings, or a dish on the stove that will land in a tray.</summary>
        bool HasFoodToSell =>
            Trays.Values.Any(t => t != null && t.gameObject.activeInHierarchy && t.Servings > 0)
            || Burners.Any(b => b != null && b.gameObject.activeInHierarchy && (b.State == BurnerState.Cooking || b.State == BurnerState.Done));

        /// <summary>Tried to open with nothing to sell: say so and take you to the kitchen.</summary>
        void NeedFoodFirst()
        {
            ClearStuckOpenTask();
            ActiveModal = Modal.None;
            if (Rig != null) Rig.SetView(CameraView.Kitchen);
            Sfx.Play("wrong");
            Toast(Lang.T("Wala ka pang ulam na maititinda! Magluto muna kahit isang ulam bago magbukas.",
                         "You have nothing to sell yet! Cook at least one dish before you open."));
        }

        /// <summary>Drops a half-done morning job completely (the job, its hands-on panel and the owner acting it out).
        /// A job left half-way used to keep blocking taps on the stall (rice pot, stoves) and the list's buttons.</summary>
        void ClearStuckOpenTask()
        {
            if (openTaskDoing == null && !openTaskManual && !openTaskActing) return;
            openTaskDoing = null;
            openTaskManual = false;
            openTaskActing = false;
            if (Builder != null && Builder.Owner != null) Builder.Owner.Hide();
        }

        // Acting a task out: the checklist steps aside, the camera goes to the spot, and you (the owner) do the job there.
        const float OpenTaskActSeconds = 2.4f;
        bool openTaskActing;          // shown in the stall (not just a bar in the list)
        float openTaskSfxAt;

        /// <summary>Where each task happens: the camera view, where you stand, what you face, and how you move.</summary>
        bool OpenTaskStage(string id, out CameraView view, out Vector3 stand, out Vector3 face, out string clip)
        {
            view = CameraView.Overview; stand = face = Vector3.zero; clip = "Work";
            if (Builder == null || Builder.Owner == null || !Builder.HasPrepStations) return false;
            float fy = Builder.SinkSpot.y;   // floor height
            switch (id)
            {
                case "sweep":   // out front, where the customers stand
                    view = CameraView.Counter; stand = new Vector3(-0.8f, fy, -4.3f); face = stand + new Vector3(1f, 0f, -0.4f); clip = "Work"; break;
                case "wipe":    // the display counter, from behind
                    view = CameraView.Counter; stand = new Vector3(-0.4f, fy, -1.85f); face = new Vector3(-0.4f, fy, -2.6f); clip = "Wash"; break;
                case "tables":  // place settings on the dining tables
                    view = CameraView.Dining;
                    {
                        var tb = Builder.Tables.Count > 0 ? Builder.Tables[0].center : new Vector3(0f, fy, 0f);
                        stand = new Vector3(tb.x, fy, tb.z - 0.7f); face = new Vector3(tb.x, fy, tb.z);
                    }
                    clip = "Place"; break;
                case "trays":   // trays and sandok onto the display
                    view = CameraView.Counter; stand = new Vector3(1.0f, fy, -1.85f); face = new Vector3(1.0f, fy, -2.6f); clip = "Place"; break;
                case "gas":     // the LPG tank in the kitchen
                    view = CameraView.Kitchen; face = Builder.LpgTankPos; stand = new Vector3(face.x - 0.65f, fy, face.z - 0.15f); clip = "Work"; break;   // beside the tank, so the camera sees both
                case "float":   // coins into the cash drawer
                    view = CameraView.Cashier; face = Builder.CashierSpot; stand = new Vector3(face.x, fy, face.z + 0.65f); face.y = fy; clip = "Place"; break;
                default:        // the "BUKAS" sign at the front
                    // out on the sidewalk at the rolling door (Dining view: keeps the awning out of the shot)
                    view = CameraView.Dining;
                    stand = Builder.HasGate ? Builder.GateStand : new Vector3(2.0f, fy, -3.95f);
                    face = stand + Vector3.forward; clip = "Work"; break;
            }
            return true;
        }

        public void DoOpenTask(string id)
        {
            if (OpenTaskDone(id) || openTaskDoing != null) return;
            openTaskDoing = id;
            openTaskActing = OpenTaskStage(id, out var view, out var stand, out var face, out var clip);
            if (openTaskActing)
            {
                ActiveModal = Modal.None;   // the list steps aside so you can watch
                if (Rig != null) { Rig.SetView(view); ApplyOpenTaskShot(id, view, stand, face); }   // zoom in on the real spot
                Builder.Owner.Show(stand, face, clip, 0f);   // stays there until you finish the job by hand
                openTaskEnds = float.MaxValue;
                openTaskSfxAt = float.MaxValue;
                BeginManualTask(id);                         // GameManager.OpenTasks.cs
            }
            else openTaskEnds = Time.unscaledTime + OpenTaskSeconds;
            Sfx.Play(id == "sweep" || id == "wipe" ? "clean" : id == "float" ? "coin" : "tap", 0.7f);
        }

        void UpdateOpenTask()
        {
            if (openTaskDoing == null) return;
            // Closed the sweep/wipe screen without finishing: back to the list.
            if (openTaskManual && IsChoreTask(openTaskDoing) && ActiveModal != Modal.Wash) { CancelOpenTask(); return; }
            if (openTaskActing && Time.unscaledTime >= openTaskSfxAt)   // little sounds while working
            {
                openTaskSfxAt = Time.unscaledTime + 0.6f;
                string id = openTaskDoing;
                Sfx.Play(id == "sweep" || id == "wipe" ? "clean" : id == "float" ? "coin" : id == "gas" ? "pour" : "tap", 0.45f);
            }
            if (Time.unscaledTime < openTaskEnds) return;
            string done = openTaskDoing;
            openTasksDone.Add(done);
            openTaskDoing = null;
            Sfx.Play(ChecklistComplete ? "unlock" : "serve", 0.6f);
            if (openTaskActing)
            {
                openTaskActing = false;
                if (OpenTaskStage(done, out _, out var stand, out _, out _))
                    FloatText(stand + Vector3.up * 2f, Lang.T("Tapos!", "Done!"), UiKit.DarkGreen, "check");
                if (Builder.Owner != null) Builder.Owner.Hide();
                if (Rig != null) Rig.SetView(CameraView.Overview);
                if (CurrentPhase == Phase.Prep && ActiveModal == Modal.None) ActiveModal = Modal.OpenChecklist;   // back to the list
            }
        }

        /// <summary>While you act a task out: what you're doing, and how far along.</summary>
        void DrawOpenTaskBanner(float w)
        {
            if (openTaskDoing == null || !openTaskActing) return;
            if (openTaskManual) { if (!IsChoreTask(openTaskDoing)) DrawManualOpenTask(w); return; }
            float bw = Mathf.Min(720f, w - 40f);
            var r = new Rect(w / 2f - bw / 2f, 96f, bw, 100f);   // a panel needs ~98 for its corners
            GUI.Box(r, GUIContent.none, UiKit.Panel);
            UiKit.DrawIcon(new Rect(r.x + 18f, r.y + 18f, 50f, 50f), OpenTaskIcon(openTaskDoing), UiKit.Orange);
            GUI.Label(new Rect(r.x + 84f, r.y + 6f, r.width - 100f, 40f), OpenTaskName(openTaskDoing) + "...",
                      UiKit.Label(24, UiKit.Brown, TextAnchor.MiddleLeft, true));
            float k = 1f - Mathf.Clamp01((openTaskEnds - Time.unscaledTime) / OpenTaskActSeconds);
            var bar = new Rect(r.x + 84f, r.y + 52f, r.width - 110f, 20f);
            GUI.Box(bar, GUIContent.none, UiKit.Slice(UiKit.CardEdge, 10f, 10));
            GUI.Box(new Rect(bar.x, bar.y, Mathf.Max(20f, bar.width * k), bar.height), GUIContent.none, UiKit.Slice(UiKit.Orange, 10f, 10));
        }

        /// <summary>For tests: tick every task off at once.</summary>
        public void Test_FinishChecklist() { foreach (var t in OpenTasksNow) openTasksDone.Add(t); openTaskDoing = null; openTaskActing = false; openTaskManual = false; }

        void ResetOpeningChecklist() { floatSetToday = false; gasOpenedByCooking = false; openTasksDone.Clear(); openTaskDoing = null; openTaskActing = false; openTaskManual = false; }

        void DrawOpenChecklist(float w)
        {
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.55f), 2f, 2));
            // While the list is up no hands-on job can be running (its panel only shows with the list closed): anything
            // left over is stuck - clear it so the Gawin buttons work again.
            if (openTaskManual || openTaskActing || (openTaskDoing != null && System.Array.IndexOf(OpenTasksNow, openTaskDoing) < 0))
                ClearStuckOpenTask();
            float pw = Mathf.Min(860f, w - 40f), ph = 112f + (OpenTasksNow.Length + 1) * 76f + 110f;   // +1: the "cook first" row
            Rect r = new Rect(w / 2f - pw / 2f, VirtualHeight / 2f - ph / 2f, pw, ph);
            int done = OpenTasksNow.Count(OpenTaskDone);
            if (UiKit.PanelWithHeader(r, Lang.T("Bago magbukas", "Before opening"), done + " / " + OpenTasksNow.Length + Lang.T(" tapos", " done"), UiKit.Red, "store"))
            { ActiveModal = Modal.None; if (!openTaskActing) openTaskDoing = null; return; }
            float x = r.x + 28f, lw = pw - 56f, y = r.y + 108f;
            {   // first row: there must be food to sell (done by cooking in the kitchen, not here)
                var row = new Rect(x, y, lw, 66f);
                UiKit.RowCard(row);
                bool cooked = HasFoodToSell;
                UiKit.DrawIcon(new Rect(row.x + 14f, row.y + 14f, 38f, 38f), cooked ? "check" : "pot", cooked ? UiKit.DarkGreen : UiKit.Brown);
                GUI.Label(new Rect(row.x + 64f, row.y, lw - 64f - 230f, 66f), Lang.T("Magluto ng kahit isang ulam", "Cook at least one dish"),
                          UiKit.Label(21, cooked ? UiKit.Muted : UiKit.Brown, TextAnchor.MiddleLeft, !cooked));
                var br = new Rect(row.xMax - 220f, row.y + 8f, 210f, 50f);
                if (cooked) GUI.Label(br, Lang.T("May ulam na!", "Food's ready!"), UiKit.Label(18, UiKit.DarkGreen, TextAnchor.MiddleCenter, true));
                else
                {
                    bool prev = GUI.enabled;
                    GUI.enabled = prev && openTaskDoing == null;
                    if (GUI.Button(br, Lang.T("Sa kusina", "To the kitchen"), UiKit.ButtonH(50, UiKit.Orange, 20)))
                    {
                        ActiveModal = Modal.None;
                        if (Rig != null) Rig.SetView(CameraView.Kitchen);
                        Toast(Lang.T("Pumili ng ulam at lutuin sa kalan.", "Pick a dish and cook it on the stove."));
                        Sfx.Play("tap");
                    }
                    GUI.enabled = prev;
                }
                y += 76f;
            }
            foreach (var id in OpenTasksNow)
            {
                var row = new Rect(x, y, lw, 66f);
                UiKit.RowCard(row);
                bool isDone = OpenTaskDone(id);
                string staff = OpenTaskStaff(id);
                UiKit.DrawIcon(new Rect(row.x + 14f, row.y + 14f, 38f, 38f), isDone ? "check" : OpenTaskIcon(id), isDone ? UiKit.DarkGreen : UiKit.Brown);
                GUI.Label(new Rect(row.x + 64f, row.y, lw - 64f - 230f, 66f), OpenTaskName(id),
                          UiKit.Label(21, isDone ? UiKit.Muted : UiKit.Brown, TextAnchor.MiddleLeft, !isDone));
                var br = new Rect(row.xMax - 220f, row.y + 8f, 210f, 50f);
                if (openTaskDoing == id)
                {
                    float k = 1f - Mathf.Clamp01((openTaskEnds - Time.unscaledTime) / OpenTaskSeconds);
                    GUI.Box(br, GUIContent.none, UiKit.Slice(UiKit.CardEdge, 14f, 14));
                    GUI.Box(new Rect(br.x, br.y, br.width * k, br.height), GUIContent.none, UiKit.Slice(UiKit.Orange, 14f, 14));
                    GUI.Label(br, Lang.T("Ginagawa...", "Doing it..."), UiKit.Label(19, Color.white, TextAnchor.MiddleCenter, true));
                }
                else if (isDone)
                    GUI.Label(br, staff != null ? Lang.T("Ginawa ng ", "Done by ") + staff
                                  : id == "gas" && gasOpenedByCooking ? Lang.T("Bukas na (nagluto ka)", "Already on (you cooked)") : Lang.T("Tapos!", "Done!"),
                              UiKit.Label(18, UiKit.DarkGreen, TextAnchor.MiddleCenter, true));
                else
                {
                    bool prev = GUI.enabled;
                    GUI.enabled = prev && openTaskDoing == null;
                    if (GUI.Button(br, Lang.T("Gawin", "Do it"), UiKit.ButtonH(50, UiKit.Green, 20))) DoOpenTask(id);
                    GUI.enabled = prev;
                }
                y += 76f;
            }
            var open = new Rect(x, r.yMax - 92f, lw, 72f);
            bool food = HasFoodToSell || TutorialActive;
            bool ready = ChecklistComplete && food;
            bool was = GUI.enabled;
            GUI.enabled = was && ready;
            string openLabel = ready ? Lang.T("Buksan na!", "Open the stall!")
                             : !ChecklistComplete ? Lang.T("Tapusin muna ang listahan", "Finish the list first")
                             : Lang.T("Magluto muna", "Cook something first");
            if (GUI.Button(open, openLabel,
                           UiKit.Button(ready ? UiKit.Red : UiKit.Gray, 30)))
            {
                ActiveModal = Modal.None;
                OpenStall();
            }
            GUI.enabled = was;
        }
    }
}
