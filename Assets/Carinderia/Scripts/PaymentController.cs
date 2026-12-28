using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>The sukli mini-game: customer pays, you build the change from coins and bills.</summary>
    public partial class PaymentController : MonoBehaviour
    {
        static readonly int[] SukliMoney = { 1, 5, 10, 20, 50, 100, 200, 500 };
        static readonly int[] PayBills = { 20, 50, 100, 200, 500, 1000 };

        Customer customer;
        int total, paid, attempts;
        readonly List<int> given = new List<int>();
        string feedback = "";

        int GivenSum { get { int s = 0; foreach (int g in given) s += g; return s; } }

        public void Open(Customer c)
        {
            customer = c;
            c.State = CustomerState.Paying;
            c.StartPaying();
            total = c.Total;
            var gm = GameManager.Instance;
            askingUtang = false;
            string utangNote = UtangAtPayment(gm, c);
            paid = ChoosePayment(total);
            attempts = 0;
            openedAt = Time.unscaledTime;
            given.Clear();
            ResetBarya();
            LifeAtPayment(gm, c, utangNote == "");   // GCash, tawad (PaymentController.Life.cs)
            if (utangNote != "") c.Say(utangNote.Trim('"'));
            feedback = utangNote != "" ? utangNote : paid == total ? Lang.T("Sakto ang bayad - walang sukli.", "Exact payment - no change needed.") : "";
            if (payingGcash || askingTawad) feedback = "";
            gm.ActiveModal = Modal.Payment;
            Drawer?.ShowChange(given);
            if (Drawer != null && gm.Rig != null && gm.Rig.HasCashierShot) gm.ApplyPayShot(customer, MoneyColumnWidth(gm.ScreenWidth));
        }

        CashDrawer Drawer => GameManager.Instance != null && GameManager.Instance.Builder != null ? GameManager.Instance.Builder.Drawer : null;
        Rect topPanel, bottomPanel, moneyRow;
        /// <summary>The cashier screen is split: the customer stands on the left, the money is on the right.</summary>
        static float MoneyColumnWidth(float w) => Mathf.Clamp(w * 0.6f, 560f, 760f);
        static readonly System.Collections.Generic.Dictionary<int, Texture2D> moneyPics = new System.Collections.Generic.Dictionary<int, Texture2D>();
        static Texture2D MoneyPic(int v)
        {
            if (!moneyPics.TryGetValue(v, out var t)) { t = Resources.Load<Texture2D>("CarinderiaUI/money_" + v); moneyPics[v] = t; }
            return t;
        }
        /// <summary>Real coins differ in size (P1 23 mm, P5 25, P10 27, P20 30): the pictures keep that.</summary>
        static float CoinSize(int v) => v == 1 ? 0.8f : v == 5 ? 0.87f : v == 10 ? 0.93f : 1f;

        /// <summary>True if a screen point (GUI units) is on the payment panels, so drawer taps under them are ignored.</summary>
        public bool IsOnPanel(Vector2 gui) => topPanel.Contains(gui) || bottomPanel.Contains(gui) || moneyRow.Contains(gui)
                                              || new Rect(moneyRow.x, moneyRow.y - 52f, moneyRow.width, 52f).Contains(gui);

        /// <summary>Tapped a coin/bill in the 3D cash drawer.</summary>
        public void TakeFromDrawer(int value)
        {
            if (customer == null) return;
            if (!CanGive(value)) { Sfx.Play("wrong"); feedback = Lang.T("Ubos na ang " + GameDatabase.Peso(value) + " sa kaha!", "No more " + GameDatabase.Peso(value) + " in the drawer!"); return; }
            given.Add(value);
            Sfx.Play(value >= 50 ? "tap" : "coin", 0.6f);
            feedback = "";
            Drawer?.ShowChange(given);
        }

        void ChangeEdited() => Drawer?.ShowChange(given);

        static int ChoosePayment(int total)
        {
            float r = Random.value;
            if (r < 0.15f) return total; // exact payment

            int idx = 0;
            while (idx < PayBills.Length - 1 && PayBills[idx] < total) idx++;
            if (PayBills[idx] < total) return Mathf.CeilToInt(total / 1000f) * 1000;
            if (r > 0.65f && idx + 1 < PayBills.Length) idx++; // pays with a bigger bill
            return PayBills[idx];
        }

        // ---- utang (pa-lista): suki may ask to pay next time, and pay old utang back ----
        bool askingUtang;
        public bool AskingUtang => askingUtang;
        /// <summary>For tests: force (or stop) the "pa-lista" question.</summary>
        public static float? ForceUtangAsk, ForceUtangPayBack;
        float openedAt;

        string UtangAtPayment(GameManager gm, Customer c)
        {
            if (!GameManager.RealisticProgress || string.IsNullOrEmpty(c.RegularId)) return "";
            if (gm.UtangOf(c.RegularId) > 0)
            {
                float roll = ForceUtangPayBack.HasValue ? (ForceUtangPayBack.Value >= 1f ? 0f : 1f) : Random.value;
                total += gm.UtangOnVisit(c.RegularId, roll, out string say);
                return "\"" + say + "\"";
            }
            if (!gm.EasyMode && Random.value < (ForceUtangAsk ?? GameManager.UtangAskChance)) askingUtang = true;   // easy mode: no pa-lista
            return "";
        }

        public void AnswerUtang(bool yes)
        {
            if (!askingUtang || customer == null) return;
            askingUtang = false;
            if (yes)
            {
                ReturnReceived();
                Customer c = customer;
                customer = null;
                var gm = GameManager.Instance;
                if (gm.Rig != null && gm.Rig.View == CameraView.Cashier) gm.Rig.SetView(CameraView.Counter);
                gm.AcceptUtang(c, total);
                return;
            }
            customer.Frown();
            feedback = Lang.T("\"Sige po, cash na lang.\"", "\"Okay, I'll pay cash then.\"");
            customer.Say(Lang.T("Sige po, cash na lang.", "Okay, I'll pay cash then."));
        }

        void DrawUtangAsk(float w)
        {
            var gm = GameManager.Instance;
            float pw = MoneyColumnWidth(w), ph = 330f;
            Rect r = new Rect(w - pw - 12f, GameManager.VirtualHeight / 2f - ph / 2f, pw, ph);
            topPanel = r; bottomPanel = r; moneyRow = r;
            UiKit.PanelWithHeader(r, Lang.T("Pa-lista?", "Pay later?"), customer.RegularName, UiKit.Orange, "coin", false);
            float x = r.x + 30f, lw = pw - 60f, y = r.y + 92f;
            GUI.Label(new Rect(x, y, lw, 80f), Lang.T("\"Pa-lista muna po ng " + GameDatabase.Peso(total) + ", babayaran ko sa susunod.\"",
                                                     "\"Can you put " + GameDatabase.Peso(total) + " on my tab? I'll pay next time.\""),
                      UiKit.Label(26, UiKit.Brown, TextAnchor.MiddleCenter, true));
            y += 84f;
            string lent = gm.UtangTotal > 0
                ? Lang.T("  Nakalista na: " + GameDatabase.Peso(gm.UtangTotal) + " (" + gm.Data.utang.Count + " suki)", "  On the tab already: " + GameDatabase.Peso(gm.UtangTotal) + " (" + gm.Data.utang.Count + " suki)")
                : "";
            string info = Lang.T("Suki siya. Babayaran sa susunod na punta.", "A regular. They pay on a later visit.") + lent;
            GUI.Label(new Rect(x, y, lw, 40f), info, GameManager.FitLabelPublic(UiKit.Label(19, UiKit.Muted, TextAnchor.MiddleCenter), info, lw, 13));
            float bw = (lw - 20f) / 2f, by = r.yMax - 88f;
            if (GUI.Button(new Rect(x, by, bw, 70f), Lang.T("Cash po muna", "Cash only"), UiKit.Button(UiKit.Gray, 26))) AnswerUtang(false);
            if (GUI.Button(new Rect(x + bw + 20f, by, bw, 70f), Lang.T("Ilista", "Put on tab"), UiKit.Button(UiKit.Green, 26))) AnswerUtang(true);
        }

        public void DrawModal(float w)
        {
            var gm = GameManager.Instance;
            if (customer == null) { gm.ActiveModal = Modal.None; return; }
            if (askingUtang) { DrawUtangAsk(w); return; }
            if (askingTawad) { DrawTawadAsk(w); return; }
            if (payingGcash) { DrawGcash(w); return; }
            if (Drawer != null) { DrawDrawerModal(w); return; }

            float pw = 880f, ph = 560f;
            Rect r = new Rect(w / 2f - pw / 2f, GameManager.VirtualHeight / 2f - ph / 2f + 20f, pw, ph);
            gm.Panel(r);
            GUI.Box(r, GUIContent.none, gm.StyleBox);
            float x = r.x + 28, y = r.y + 18, lw = pw - 56;

            GUI.Label(new Rect(x, y, lw, 44), Lang.T("Bayad", "Payment"), gm.StyleTitle); y += 52;
            GUI.Label(new Rect(x, y, lw, 36),
                "Total: " + GameDatabase.Peso(total) + Lang.T("      Bayad ng customer: ", "      Customer paid: ") + GameDatabase.Peso(paid), gm.StyleLabel); y += 40;
            int due = paid - total;
            int left = due - GivenSum;
            var oldColor = GUI.color;
            if (!gm.HideChange)
            {
                // Change due, big and highlighted
                GUI.color = new Color(1f, 0.9f, 0.45f);
                GUI.Label(new Rect(x, y, lw, 44), Lang.T("Sukli: ", "Change due: ") + GameDatabase.Peso(due), gm.StyleTitle);
                GUI.color = oldColor;
                y += 46;

                // What you've put in the tray so far, and how much is left
                string status = left > 0 ? Lang.T("   (kulang pa ", "   (") + GameDatabase.Peso(left) + Lang.T(")", " more to go)")
                              : left == 0 ? Lang.T("   (sakto!)", "   (exact!)")
                              : Lang.T("   (sobra ng ", "   (") + GameDatabase.Peso(-left) + Lang.T(")", " too much)");
                GUI.color = left == 0 ? new Color(0.5f, 1f, 0.5f) : left < 0 ? new Color(1f, 0.55f, 0.5f) : oldColor;
                GUI.Label(new Rect(x, y, lw, 36), Lang.T("Ibinibigay mo: ", "You're giving: ") + GameDatabase.Peso(GivenSum) + status, gm.StyleLabel);
                GUI.color = oldColor;
                y += 36;
            }
            else
            {
                GUI.Label(new Rect(x, y, lw, 36), Lang.T("Sukli na ibibigay mo: ", "Change you are giving: ") + GameDatabase.Peso(GivenSum), gm.StyleLabel);
                y += 82;
            }

            // Coins and bills from the cash drawer
            float bw = (lw - 7 * 10f) / 8f;
            for (int i = 0; i < SukliMoney.Length; i++)
            {
                if (GUI.Button(new Rect(x + i * (bw + 10f), y, bw, 80), GameDatabase.Peso(SukliMoney[i]), UiKit.Button(SukliMoney[i] >= 20 ? UiKit.Green : UiKit.Yellow, 24)))
                {
                    given.Add(SukliMoney[i]);
                    Sfx.Play("coin", 0.6f);
                    feedback = "";
                }
            }
            y += 96;

            // Given stack preview
            string stack = given.Count == 0 ? Lang.T("(wala pa)", "(nothing yet)") : string.Join(" + ", given);
            GUI.Label(new Rect(x, y, lw, 60), Lang.T("Sukli tray: ", "Change tray: ") + stack, gm.StyleLabelSmall); y += 52;

            if (!string.IsNullOrEmpty(feedback))
            {
                var old = GUI.color;
                GUI.color = new Color(1f, 0.85f, 0.4f);
                GUI.Label(new Rect(x, y, lw, 36), feedback, gm.StyleLabel);
                GUI.color = old;
            }

            float by = r.yMax - 84;
            GUI.enabled = given.Count > 0;
            if (GUI.Button(new Rect(x, by, 180, 64), Lang.T("Bawas", "Undo"), gm.StyleButton)) given.RemoveAt(given.Count - 1);
            if (GUI.Button(new Rect(x + 196, by, 180, 64), Lang.T("Ulitin", "Clear"), gm.StyleButton)) given.Clear();
            GUI.enabled = true;
            if (GUI.Button(new Rect(r.xMax - 328, by, 300, 64), Lang.T("Ibigay", "Give change"), gm.StyleBigButton)) Give();
        }

        /// <summary>Cash-drawer layout: the customer (and what they say) on the left, in full view; the sum, the money
        /// and the buttons in a column on the right. The 3D drawer still takes taps.</summary>
        void DrawDrawerModal(float w)
        {
            var gm = GameManager.Instance;
            SyncReceived();   // their money is in the drawer now (PaymentController.Barya.cs)
            int due = paid - total, left = due - GivenSum;
            bool hide = gm.HideChange;
            float pw = MoneyColumnWidth(w), px = w - pw - 12f;
            float t = Time.unscaledTime;

            // ---- Top: the sum, spelled out.  BAYAD (what they gave)  -  TOTAL (their order)  =  SUKLI (what you give back)
            topPanel = new Rect(px, 70f, pw, 160f);
            GUI.Box(topPanel, GUIContent.none, UiKit.Panel);
            const float opW = 30f;
            float cw = (pw - 40f - 2f * opW) / 3f, cy = topPanel.y + 8f;
            void Cell(float cx, string label, string sub, string value, Color c, bool highlight)
            {
                var r = new Rect(cx, cy, cw, 92f);
                if (highlight)
                {
                    float glow = 0.75f + 0.25f * Mathf.Sin(t * 4f);
                    GUI.Box(r, GUIContent.none, UiKit.Slice(new Color(1f, 0.93f, 0.6f, glow), 16f, 16, UiKit.Orange, 3f));
                }
                GUI.Label(new Rect(r.x, r.y + 2f, r.width, 24f), label, UiKit.Label(19, highlight ? UiKit.Orange : UiKit.Brown, TextAnchor.MiddleCenter, true));
                GUI.Label(new Rect(r.x, r.y + 24f, r.width, 44f), value, UiKit.Label(36, c, TextAnchor.MiddleCenter, true));
                GUI.Label(new Rect(r.x, r.y + 66f, r.width, 22f), sub, UiKit.Label(15, UiKit.Muted, TextAnchor.MiddleCenter));
            }
            void Op(float ox, string sym) =>
                GUI.Label(new Rect(ox, cy + 18f, opW, 56f), sym, UiKit.Label(40, UiKit.Muted, TextAnchor.MiddleCenter, true));
            float x0 = topPanel.x + 20f;
            Cell(x0, Lang.T("BAYAD", "PAID"), Lang.T("ibinigay ng customer", "the customer gave you"), GameDatabase.Peso(paid), UiKit.Brown, false);
            Op(x0 + cw, "-");
            Cell(x0 + cw + opW, "TOTAL", Lang.T("halaga ng order", "the order costs"), GameDatabase.Peso(total), UiKit.Brown, false);
            Op(x0 + 2f * cw + opW, "=");
            Cell(x0 + 2f * (cw + opW), Lang.T("SUKLI", "CHANGE"), Lang.T("ibabalik mo sa kanya", "you give back"),
                 hide ? "?" : GameDatabase.Peso(due), hide ? UiKit.Muted : UiKit.Orange, !hide && due > 0);

            // ---- Status: how far along the change is (bar), and exactly what to do next
            var bar = new Rect(topPanel.x + 20f, topPanel.y + 106f, pw - 40f, 44f);
            string status; Color sc; float fill;
            if (hide)
            {
                status = Lang.T("Kwentahin: Bayad - Total = Sukli.  Ibinibigay mo: ", "Work it out: Paid - Total = Change.  You're giving: ") + GameDatabase.Peso(GivenSum);
                sc = UiKit.Brown; fill = 0f;
            }
            else if (due == 0)
            {
                status = Lang.T("Sakto ang bayad - walang sukli! Tap ang IBIGAY.", "Exact payment - no change! Tap GIVE.");
                sc = UiKit.DarkGreen; fill = 1f;
            }
            else if (left > 0)
            {
                status = Lang.T("Naibigay: " + GameDatabase.Peso(GivenSum) + "   ·   Kulang pa: " + GameDatabase.Peso(left) + "  -> tap pa ng pera",
                                "Given: " + GameDatabase.Peso(GivenSum) + "   ·   Still need: " + GameDatabase.Peso(left) + "  -> tap more money");
                sc = UiKit.Brown; fill = Mathf.Clamp01((float)GivenSum / due);
            }
            else if (left == 0)
            {
                status = Lang.T("Sakto na ang sukli! Tap ang IBIGAY.", "The change is right! Tap GIVE.");
                sc = UiKit.DarkGreen; fill = 1f;
            }
            else
            {
                status = Lang.T("Sobra ng " + GameDatabase.Peso(-left) + "! Tap ang BAWAS para alisin ang huli.", "Too much by " + GameDatabase.Peso(-left) + "! Tap UNDO to take the last one back.");
                sc = UiKit.Red; fill = 1f;
            }
            GUI.Box(bar, GUIContent.none, UiKit.Slice(UiKit.Paper, 16f, 16, UiKit.CardEdge, 2f));
            if (fill > 0f)
            {
                Color fc = left == 0 || due == 0 ? new Color(0.6f, 0.88f, 0.55f) : left < 0 ? new Color(1f, 0.6f, 0.55f) : new Color(1f, 0.85f, 0.45f);
                GUI.Box(new Rect(bar.x, bar.y, Mathf.Max(32f, bar.width * fill), bar.height), GUIContent.none, UiKit.Slice(fc, 16f, 16));
            }
            GUI.Label(new Rect(bar.x + 14f, bar.y, bar.width - 28f, bar.height), status,
                      GameManager.FitLabelPublic(UiKit.Label(22, sc, TextAnchor.MiddleCenter, true), status, bar.width - 28f, 15));
            DrawSpeech(new Rect(12f, 74f, px - 24f, 130f));   // what the customer says, above them on the left (Barya.cs)

            bottomPanel = new Rect(px, GameManager.VirtualHeight - 120f, pw, 120f);
            // Steps (or what the customer said) just above the money
            string hint = !string.IsNullOrEmpty(feedback) ? feedback
                        : hide ? Lang.T("1. Kwentahin ang sukli   2. Tap ang pera   3. IBIGAY", "1. Work out the change   2. Tap the money   3. GIVE")
                        : Lang.T("1. Tingnan ang SUKLI   2. Tap ang pera hanggang \"Sakto na!\"   3. Tap IBIGAY",
                                 "1. Look at the CHANGE   2. Tap money until \"The change is right!\"   3. Tap GIVE");
            var hintR = new Rect(px, GameManager.VirtualHeight - 116f, pw, 36f);
            GUI.Box(hintR, GUIContent.none, UiKit.Slice(UiKit.Paper, 16f, 16, UiKit.CardEdge, 2f));
            GUI.Label(new Rect(hintR.x + 10f, hintR.y, hintR.width - 20f, hintR.height), hint,
                      GameManager.FitLabelPublic(UiKit.Label(18, UiKit.Brown, TextAnchor.MiddleCenter, true), hint, hintR.width - 20f, 11));

            // Which coin or bill to tap next (shown while learning, after a mistake, or when stuck for a bit)
            int suggest = 0;
            bool helping = !hide && left > 0 && (gm.Data.day <= 7 || attempts > 0 || t - openedAt > 8f);
            if (helping) foreach (int v in SukliMoney) if (v <= left && CanGive(v)) suggest = v;

            // Big, finger-sized money buttons in two rows: coins on top, bills below (the 3D drawer still works too).
            // Pictures look like real Philippine money (New Generation colours and coin shapes), simplified.
            const float mh = 70f, mg = 10f, rowGap = 8f;
            int coins = 0; foreach (int v in SukliMoney) if (v < 50) coins++;
            int perRow = Mathf.Max(coins, SukliMoney.Length - coins);
            float mw = (pw - mg * (perRow - 1)) / perRow;
            moneyRow = new Rect(px, hintR.y - 6f - 2f * mh - rowGap, pw, 2f * mh + rowGap);
            int ci = 0, bi = 0;
            for (int i = 0; i < SukliMoney.Length; i++)
            {
                int v = SukliMoney[i];
                bool coin = v < 50;
                int col = coin ? ci++ : bi++;
                var b = new Rect(moneyRow.x + col * (mw + mg), moneyRow.y + (coin ? 0f : mh + rowGap), mw, mh);
                if (v == suggest)
                {   // "tap this one next": a pulsing yellow frame and a little label
                    float pulse = 4f + 3f * Mathf.Abs(Mathf.Sin(t * 5f));
                    GUI.Box(new Rect(b.x - pulse, b.y - pulse, b.width + 2f * pulse, b.height + 2f * pulse), GUIContent.none,
                            UiKit.Slice(new Color(1f, 0.85f, 0.25f), 18f, 18));
                }
                bool can = CanGive(v);
                GUI.enabled = can;
                if (GUI.Button(b, GUIContent.none, UiKit.Button(UiKit.Card, 20))) TakeFromDrawer(v);
                GUI.enabled = true;
                var tex = MoneyPic(v);
                const float labelW = 72f;
                Rect pic = new Rect(b.x + 8f, b.y + 8f, b.width - labelW - 12f, b.height - 16f);
                if (tex != null)
                {
                    float aspect = (float)tex.width / tex.height;
                    float ph = pic.height, pwid = ph * aspect;
                    if (coin) { float size = ph * CoinSize(v); pwid = size; ph = size; }
                    if (pwid > pic.width) { pwid = pic.width; ph = pwid / aspect; }
                    GUI.DrawTexture(new Rect(pic.center.x - pwid / 2f, pic.center.y - ph / 2f, pwid, ph), tex, ScaleMode.ScaleToFit);
                }
                GUI.Label(new Rect(b.xMax - labelW - 4f, b.y + 12f, labelW, b.height - 14f), GameDatabase.Peso(v), UiKit.Label(22, UiKit.Brown, TextAnchor.MiddleCenter, true));
                DrawCountBadge(b, v);   // drawn last so the bill picture never covers it
                if (v == suggest)
                {
                    var ito = new Rect(b.center.x - 34f, b.y - 10f, 68f, 22f);
                    GUI.Box(ito, GUIContent.none, UiKit.Slice(UiKit.Orange, 14f, 14, Color.white, 2f));
                    GUI.Label(ito, Lang.T("ITO", "THIS"), UiKit.Label(16, Color.white, TextAnchor.MiddleCenter, true));
                }
            }
            float ay = GameManager.VirtualHeight - 74f;
            GUI.enabled = given.Count > 0;
            if (GUI.Button(new Rect(px, ay, 140f, 68f), Lang.T("Bawas", "Undo"), UiKit.Button(UiKit.Gray, 24)))
            { given.RemoveAt(given.Count - 1); ChangeEdited(); }
            if (GUI.Button(new Rect(px + 150f, ay, 140f, 68f), Lang.T("Ulitin", "Clear"), UiKit.Button(UiKit.Gray, 24)))
            { given.Clear(); ChangeEdited(); }
            GUI.enabled = true;
            DrawBaryaControls(new Rect(moneyRow.x, moneyRow.y - 52f, pw, 44f));
            if (customer == null) return;   // handed over candy
            bool ready = hide || left == 0 || due == 0;
            var giveR = new Rect(px + 304f, ay, pw - 304f, 68f);
            if (ready && !hide)
            {
                float pulse = 3f + 3f * Mathf.Abs(Mathf.Sin(t * 5f));
                GUI.Box(new Rect(giveR.x - pulse, giveR.y - pulse, giveR.width + 2f * pulse, giveR.height + 2f * pulse), GUIContent.none,
                        UiKit.Slice(new Color(0.6f, 0.9f, 0.5f), 20f, 20));
            }
            if (GUI.Button(giveR, Lang.T("Ibigay", "Give change"), ready ? UiKit.Button(UiKit.Green, 30) : UiKit.Button(UiKit.Gray, 28))) Give();
        }

        void Give()
        {
            var gm = GameManager.Instance;
            SeniorCheckOnGive();   // PaymentController.Life.cs
            int correct = paid - total;
            int g = GivenSum;
            attempts++;

            if (g < correct)
            {
                feedback = Lang.T("\"Kulang po ang sukli ko!\"", "\"My change is short!\"");
                Speak(Lang.T("Kulang po ang sukli ko!", "My change is short!"));
                customer.Frown();
                Sfx.Play("wrong");
                return; // fix it and try again
            }

            Customer c = customer;
            SettleBarya();
            customer = null;
            given.Clear();
            Drawer?.ShowChange(given);
            if (gm.Rig != null && gm.Rig.View == CameraView.Cashier) gm.Rig.SetView(CameraView.Counter);

            if (g == correct)
            {
                int tip = Mathf.RoundToInt(c.Happiness * Mathf.Max(0f, c.AvgStars - 1f) * 5f * (1f + 0.1f * GameManager.Instance.Data.Cozy) * GameManager.Instance.EventTipBonus);
                bool firstTry = attempts == 1;
                string msg = (firstTry ? Lang.T("Tamang sukli! ", "Correct change! ") : Lang.T("Ayos na ang sukli. ", "Change fixed. ")) + Lang.T("\"Salamat po, {ka}!\"", "\"Thank you, {ka}!\"") + (tip > 0 ? " Tip +" + GameDatabase.Peso(tip) : "");
                gm.OnPaymentDone(c, total, tip, firstTry, msg);
            }
            else
            {
                // Sobra: an honest customer returns the extra, others keep it.
                bool honest = Random.value < 0.3f;
                int moneyIn = honest ? total : paid - g;
                string msg = honest ? Lang.T("\"Sobra po ang sukli, eto po.\" (Honest customer!)", "\"You gave too much, here you go.\" (Honest customer!)")
                                    : Lang.T("Sobra ang sukli! Nawala ang ", "Too much change! You lost ") + GameDatabase.Peso(g - correct);
                gm.OnPaymentDone(c, moneyIn, 0, false, msg);
            }
        }
    }
}
