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
            switch (role)
            {
                case StaffRole.Server:
                    if (!Data.permits.Contains("barangay")) return Lang.T("Barangay permit", "Barangay permit");
                    if (Data.totalServed < 80) return Lang.T("80 na customer", "Serve 80 first");
                    return null;
                case StaffRole.Cashier:
                    if (!Data.permits.Contains("business")) return Lang.T("Business permit", "Business permit");
                    if (Data.totalServed < 150) return Lang.T("150 na customer", "Serve 150 first");
                    return null;
                case StaffRole.HeadCook:
                    if (!Data.renovated) return Lang.T("Renobasyon muna", "Renovate first");
                    if (!Data.permits.Contains("sanitary")) return Lang.T("Sanitary permit", "Sanitary permit");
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
            if (c == null || CurrentPhase != Phase.Service || c.State != CustomerState.Waiting || !c.Needs(id) || !StaffItemReady(id)) return false;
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
            c.Deliver(id, stars);
            CountGoalServe(id);
            Sfx.Play("serve", 0.6f);
            if (c.OrderComplete)
            {
                if (PayImmediately && !Data.staffCashier) Payment.Open(c);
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
            int owed = RealisticProgress ? UtangOf(c.RegularId) : 0;
            if (owed > 0) { total += owed; ClearUtang(c.RegularId); extra = Lang.T(" (kasama ang utang)", " (with the old utang)"); }
            int tip = Mathf.RoundToInt(c.Happiness * Mathf.Max(0f, c.AvgStars - 1f) * 5f * (1f + 0.1f * Data.Cozy) * EventTipBonus);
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
            bool merienda = CurrentPhase == Phase.Service && IsMerienda;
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
            b.StartCooking(r, GetMastery(r.id) >= 10 ? 3 : 2);   // steady 2 stars; 3 once the dish is well practised
            Sfx.Play(r.merienda ? "fry" : "sizzle", 0.6f);
            Toast(Lang.T("Nagluto ang kusinero ng " + r.name + ".", "Your head cook is cooking " + r.name + "."));
            return true;
        }

        /// <summary>A finished pot goes to the tray (a burnt one is thrown out).</summary>
        public void StaffCollect(Burner b) { if (b != null) b.CollectToTray(); }

        // ------------------------------------------------------------------ opening checklist
        static readonly string[] OpenTasks = { "sweep", "wipe", "trays", "gas", "float", "sign" };
        readonly HashSet<string> openTasksDone = new HashSet<string>();
        string openTaskDoing;
        float openTaskEnds;
        const float OpenTaskSeconds = 1.2f;

        /// <summary>Realistic days after the first: the checklist comes before "Open the stall!".</summary>
        public bool NeedsOpeningChecklist => RealisticProgress && !TutorialActive && Data.day >= 2;
        public bool ChecklistComplete => OpenTasks.All(OpenTaskDone);
        bool OpenTaskDone(string id) => openTasksDone.Contains(id) || OpenTaskStaff(id) != null;

        /// <summary>Who on the staff does this every morning (null: it's yours).</summary>
        string OpenTaskStaff(string id)
        {
            switch (id)
            {
                case "sweep": case "wipe": return Data.staffCleaner ? RoleName(StaffRole.Cleaner) : null;
                case "trays": return Data.staffServer ? RoleName(StaffRole.Server) : null;
                case "gas": return Data.staffHeadCook ? RoleName(StaffRole.HeadCook) : Data.staffCook ? RoleName(StaffRole.Cook) : null;
                case "float": return Data.staffCashier ? RoleName(StaffRole.Cashier) : null;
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
                case "gas": return Lang.T("Buksan ang gas, tingnan ang tangke", "Open the gas, check the tank");
                case "float": return Lang.T("Maglagay ng barya sa kaha", "Put change in the cash drawer");
                default: return Lang.T("Isabit ang karatulang \"BUKAS\"", "Hang the \"OPEN\" sign");
            }
        }

        static string OpenTaskIcon(string id) => id == "sweep" || id == "wipe" ? "broom" : id == "trays" ? "basket" : id == "gas" ? "pot"
                                                : id == "float" ? "coin" : "store";

        /// <summary>The "Open the stall!" button: the checklist first if anything's left, else open.</summary>
        void TryOpenStall()
        {
            if (NeedsOpeningChecklist && !ChecklistComplete) { openTaskDoing = null; ActiveModal = Modal.OpenChecklist; Sfx.Play("tap"); return; }
            OpenStall();
        }

        public void DoOpenTask(string id)
        {
            if (OpenTaskDone(id) || openTaskDoing != null) return;
            openTaskDoing = id;
            openTaskEnds = Time.unscaledTime + OpenTaskSeconds;
            Sfx.Play(id == "sweep" || id == "wipe" ? "clean" : id == "float" ? "coin" : id == "gas" ? "tap" : "tap", 0.7f);
        }

        void UpdateOpenTask()
        {
            if (openTaskDoing == null || Time.unscaledTime < openTaskEnds) return;
            openTasksDone.Add(openTaskDoing);
            openTaskDoing = null;
            Sfx.Play(ChecklistComplete ? "unlock" : "serve", 0.6f);
        }

        /// <summary>For tests: tick every task off at once.</summary>
        public void Test_FinishChecklist() { foreach (var t in OpenTasks) openTasksDone.Add(t); openTaskDoing = null; }

        void ResetOpeningChecklist() { openTasksDone.Clear(); openTaskDoing = null; }

        void DrawOpenChecklist(float w)
        {
            UpdateOpenTask();
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.55f), 2f, 2));
            float pw = Mathf.Min(860f, w - 40f), ph = 112f + OpenTasks.Length * 76f + 110f;
            Rect r = new Rect(w / 2f - pw / 2f, VirtualHeight / 2f - ph / 2f, pw, ph);
            int done = OpenTasks.Count(OpenTaskDone);
            if (UiKit.PanelWithHeader(r, Lang.T("Bago magbukas", "Before opening"), done + " / " + OpenTasks.Length + Lang.T(" tapos", " done"), UiKit.Red, "store"))
            { ActiveModal = Modal.None; openTaskDoing = null; return; }
            float x = r.x + 28f, lw = pw - 56f, y = r.y + 108f;
            foreach (var id in OpenTasks)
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
                    GUI.Label(br, staff != null ? Lang.T("Ginawa ng ", "Done by ") + staff : Lang.T("Tapos!", "Done!"),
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
            bool ready = ChecklistComplete;
            bool was = GUI.enabled;
            GUI.enabled = was && ready;
            if (GUI.Button(open, ready ? Lang.T("Buksan na!", "Open the stall!") : Lang.T("Tapusin muna ang listahan", "Finish the list first"),
                           UiKit.Button(ready ? UiKit.Red : UiKit.Gray, 30)))
            {
                ActiveModal = Modal.None;
                OpenStall();
            }
            GUI.enabled = was;
        }
    }
}
