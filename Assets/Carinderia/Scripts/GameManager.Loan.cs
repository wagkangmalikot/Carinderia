using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// The "5-6" lender: borrow cash any morning, pay back 20% more in daily hulog collected at closing.
    /// A missed (short) hulog adds a late fee. Together with the suki vendor's safety net, a broke player can always
    /// keep playing.
    /// </summary>
    public partial class GameManager
    {
        int lenderPaidToday;
        bool lenderShortToday;
        bool lenderCollectedToday;
        DeliveryRun collectorRun;
        float collectorGiveUpAt;
        public bool CollectorVisiting => collectorRun != null;
        public const string CollectorName = "Mang Kanor";

        /// <summary>End of lunch with a 5-6 loan: Mang Kanor rides up on his motorbike, collects at the cashier, waves,
        /// and leaves. The day summary opens when he is gone.</summary>
        void WaitForCollector()
        {
            if (collectorRun == null)
            {
                Rig.SetView(CameraView.Overview);
                Toast(Lang.T(CollectorName + " (5-6) ay paparating para sa hulog...", CollectorName + " (5-6) is coming for today's payment..."));
                collectorGiveUpAt = Time.time + 30f;
                collectorRun = Builder.StartCollectorRun(CollectAtCounter, () => { collectorRun = null; if (CurrentPhase == Phase.Service) EnterClosing(); });
                if (LoanScenes) ExplainFirstCollection(collectorRun);
            }
            else if (Time.time > collectorGiveUpAt)     // safety: never get stuck waiting
            {
                Destroy(collectorRun.gameObject);
                collectorRun = null;
                if (!lenderCollectedToday) CollectAtCounter();
                EnterClosing();
            }
        }

        void CollectAtCounter()
        {
            CollectLenderHulog();
            lenderCollectedToday = true;
            Vector3 at = new Vector3(Builder.CustomerSlotX, 1.9f, Builder.CustomerSlotZ);
            Sfx.Play("coin");
            FloatText(at, "-" + GameDatabase.Peso(lenderPaidToday) + " hulog", lenderShortToday ? UiKit.Red : UiKit.Gold, "coin");
            Toast(lenderShortToday
                ? Lang.T(CollectorName + ": \"Kulang ka ngayon, boss! May multa ha.\"", CollectorName + ": \"You're short today, boss! Late fee, ha.\"")
                : Lang.T(CollectorName + ": \"Salamat, boss! Bukas ulit.\"", CollectorName + ": \"Thank you, boss! See you tomorrow.\""));
        }

        public static readonly int[] LenderOptions = { 500, 1000, 2000, 3000 };

        /// <summary>Is a hulog due at today's closing? Not on the day the loan was taken: the first one is tomorrow.</summary>
        public bool LenderDueToday => Data.lenderOwed > 0 && Data.day > Data.lenderSinceDay;

        public void OpenLender()
        {
            if (ActiveModal != Modal.None || CurrentPhase != Phase.Prep) return;
            if (LoanScenes && !Data.lenderIntroSeen && Data.lenderOwed == 0) { StartLoanScene(false); return; }   // first time: Mang Kanor explains
            ActiveModal = Modal.Lender;
            Sfx.Play("tap");
        }

        /// <summary>Takes a 5-6 loan. Only one at a time; amount must be within today's limit.</summary>
        public bool BorrowFromLender(int amount)
        {
            if (Data.lenderOwed > 0 || amount <= 0 || amount > GameDatabase.LenderLimit(Data.day)) { Sfx.Play("wrong"); return false; }
            int owed = Mathf.RoundToInt(amount * (1f + GameDatabase.LenderInterest));
            Data.money += amount;
            Data.lenderOwed = owed;
            Data.lenderDaily = Mathf.CeilToInt(owed / (float)GameDatabase.LenderDays);
            Data.lenderMissed = 0;
            Data.lenderSinceDay = Data.day;
            Sfx.Play("coin");
            Toast(Lang.T("Nakautang ka ng ", "You borrowed ") + GameDatabase.Peso(amount) + Lang.T(". Hulog: ", ". Daily payment: ")
                  + GameDatabase.Peso(Data.lenderDaily) + Lang.T(" tuwing sarado, simula BUKAS.", " at each closing, starting TOMORROW."));
            SaveGame();
            return true;
        }

        /// <summary>Pays off as much of the 5-6 loan as the player can right now.</summary>
        public void PayLenderNow(int amount)
        {
            int pay = Mathf.Min(amount, Mathf.Min(Data.lenderOwed, Data.money));
            if (pay <= 0) { Sfx.Play("wrong"); return; }
            Data.money -= pay;
            Data.lenderOwed -= pay;
            if (Data.lenderOwed <= 0) { Data.lenderOwed = 0; Data.lenderDaily = 0; Data.lenderMissed = 0; }
            Sfx.Play("coin");
            SaveGame();
        }

        /// <summary>At closing the collector takes the day's hulog. Short? Pay what you can, plus a late fee.</summary>
        void CollectLenderHulog()
        {
            if (lenderCollectedToday) return;     // already collected by Mang Kanor at the counter
            lenderPaidToday = 0;
            lenderShortToday = false;
            if (Data.lenderOwed <= 0 || !LenderDueToday) return;   // borrowed today: the first hulog is tomorrow
            int due = Mathf.Min(Data.lenderDaily, Data.lenderOwed);
            int pay = Mathf.Min(due, Mathf.Max(0, Data.money));
            Data.money -= pay;
            Data.lenderOwed -= pay;
            lenderPaidToday = pay;
            if (pay < due)
            {
                lenderShortToday = true;
                Data.lenderMissed++;
                Data.lenderOwed += GameDatabase.LenderLateFee;
            }
            if (Data.lenderOwed <= 0) { Data.lenderOwed = 0; Data.lenderDaily = 0; Data.lenderMissed = 0; }
        }

        void DrawLenderModal(float w)
        {
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.55f), 2f, 2));
            float pw = Mathf.Min(900f, w - 40f);
            Rect r = new Rect(w / 2f - pw / 2f, 24f, pw, VirtualHeight - 48f);
            if (UiKit.PanelWithHeader(r, Lang.T("Utang (5-6)", "Loan (5-6)"), Lang.T("Pera: ", "Money: ") + GameDatabase.Peso(Data.money), UiKit.Gold, "coin"))
            { ActiveModal = Modal.None; return; }

            float pad = 30f, x = r.x + pad, lw = r.width - 2f * pad, y = r.y + 120f;
            var body = UiKit.Label(22, UiKit.Brown, TextAnchor.UpperLeft);
            body.wordWrap = true;

            if (Data.lenderOwed > 0)
            {
                GUI.Box(new Rect(x, y, lw, 150f), GUIContent.none, UiKit.CardBox);
                GUI.Label(new Rect(x + 24f, y + 16f, lw - 48f, 40f), Lang.T("Utang pa: ", "Still owed: ") + GameDatabase.Peso(Data.lenderOwed),
                          UiKit.Label(32, UiKit.Brown, TextAnchor.MiddleLeft, true));
                int daysLeft = Data.lenderDaily > 0 ? Mathf.CeilToInt(Data.lenderOwed / (float)Data.lenderDaily) : 0;
                GUI.Label(new Rect(x + 24f, y + 62f, lw - 48f, 76f),
                          (LenderDueToday ? Lang.T("Hulog tuwing sarado: ", "Paid at each closing: ") : Lang.T("Unang hulog BUKAS: ", "First payment TOMORROW: ")) + GameDatabase.Peso(Data.lenderDaily)
                          + Lang.T("  ·  mga ", "  ·  about ") + daysLeft + Lang.T(" araw pa", " days left")
                          + (Data.lenderMissed > 0 ? Lang.T("\nMay multa kapag kulang: ", "\nShort payments add a late fee: ") + GameDatabase.Peso(GameDatabase.LenderLateFee) : ""),
                          body);
                y += 170f;
                float bw = (lw - 12f) / 2f;
                // Borrowed today: no paying back yet - the first hulog is tomorrow (both buttons stay off)
                bool canPayToday = LenderDueToday;
                GUI.enabled = canPayToday && Data.money > 0;
                string payText = canPayToday ? Lang.T("Maghulog ", "Pay ") + GameDatabase.Peso(Mathf.Min(Data.lenderDaily, Data.lenderOwed))
                                             : Lang.T("Hulog simula bukas", "Payments start tomorrow");
                if (GUI.Button(new Rect(x, y, bw, 76f), payText, UiKit.Button(canPayToday ? UiKit.Teal : UiKit.Gray, canPayToday ? 26 : 22)))
                    PayLenderNow(Data.lenderDaily);
                GUI.enabled = canPayToday && Data.money >= Data.lenderOwed;
                if (GUI.Button(new Rect(x + bw + 12f, y, bw, 76f), Lang.T("Bayaran lahat", "Pay it all off"), UiKit.Button(UiKit.DarkGreen, 26)))
                    PayLenderNow(Data.lenderOwed);
                GUI.enabled = true;
                y += 96f;
                GUI.Label(new Rect(x, y, lw, 80f), Lang.T("Isang utang lang sa 5-6 kada beses. Bayaran muna bago umutang ulit.",
                                                          "One 5-6 loan at a time. Pay it off to borrow again."), body);
                return;
            }

            GUI.Label(new Rect(x, y, lw, 84f), Lang.T("Mangutang para may pambili ng sangkap. \"5-6\": sa bawat ₱5, ₱6 ang babayaran — hinuhulugan tuwing sarado simula kinabukasan, sa loob ng ",
                                                      "Borrow cash for ingredients. \"5-6\": for every ₱5 you borrow you pay back ₱6, in small payments at each closing from the next day, over ")
                                                + GameDatabase.LenderDays + Lang.T(" araw.", " days."), body);
            y += 100f;
            int limit = GameDatabase.LenderLimit(Data.day);
            float cw = (lw - 3 * 12f) / 4f;
            for (int i = 0; i < LenderOptions.Length; i++)
            {
                int amt = LenderOptions[i];
                int owed = Mathf.RoundToInt(amt * (1f + GameDatabase.LenderInterest));
                var c = new Rect(x + i * (cw + 12f), y, cw, 210f);
                bool ok = amt <= limit;
                GUI.Box(c, GUIContent.none, UiKit.CardBox);
                GUI.Label(new Rect(c.x, c.y + 18f, c.width, 44f), GameDatabase.Peso(amt), UiKit.Label(34, ok ? UiKit.Brown : UiKit.Gray, TextAnchor.MiddleCenter, true));
                GUI.Label(new Rect(c.x, c.y + 66f, c.width, 30f), Lang.T("Babayaran ", "Pay back ") + GameDatabase.Peso(owed), UiKit.Label(19, UiKit.Muted, TextAnchor.MiddleCenter));
                GUI.Label(new Rect(c.x, c.y + 94f, c.width, 30f), GameDatabase.Peso(Mathf.CeilToInt(owed / (float)GameDatabase.LenderDays)) + Lang.T(" / araw", " / day"),
                          UiKit.Label(19, UiKit.Muted, TextAnchor.MiddleCenter));
                GUI.enabled = ok;
                if (GUI.Button(new Rect(c.x + 14f, c.yMax - 78f, c.width - 28f, 64f), ok ? Lang.T("Umutang", "Borrow") : Lang.T("Sarado", "Locked"),
                               UiKit.ButtonH(64, ok ? UiKit.Orange : UiKit.Gray, 24)))
                    BorrowFromLender(amt);
                GUI.enabled = true;
            }
            y += 226f;
            GUI.Label(new Rect(x, y, lw, 60f), Lang.T("Tumataas ang pwedeng utangin habang tumatagal ka. Ngayon: hanggang ", "Your limit grows as the days go by. Today: up to ")
                                               + GameDatabase.Peso(limit), body);
        }
    }
}
