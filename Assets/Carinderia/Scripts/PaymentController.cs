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
            given.Clear();
            if (utangNote != "") c.Say(utangNote.Trim('"'));
            feedback = utangNote != "" ? utangNote : paid == total ? Lang.T("Sakto ang bayad - walang sukli.", "Exact payment - no change needed.") : "";
            gm.ActiveModal = Modal.Payment;
            Drawer?.ShowChange(given);
            if (Drawer != null && gm.Rig != null && gm.Rig.HasCashierShot) gm.Rig.SetView(CameraView.Cashier);
        }

        CashDrawer Drawer => GameManager.Instance != null && GameManager.Instance.Builder != null ? GameManager.Instance.Builder.Drawer : null;
        Rect topPanel, bottomPanel, moneyRow;
        static readonly System.Collections.Generic.Dictionary<int, Texture2D> moneyPics = new System.Collections.Generic.Dictionary<int, Texture2D>();
        static Texture2D MoneyPic(int v)
        {
            if (!moneyPics.TryGetValue(v, out var t)) { t = Resources.Load<Texture2D>("CarinderiaUI/money_" + v); moneyPics[v] = t; }
            return t;
        }
        /// <summary>Real coins differ in size (P1 23 mm, P5 25, P10 27, P20 30): the pictures keep that.</summary>
        static float CoinSize(int v) => v == 1 ? 0.8f : v == 5 ? 0.87f : v == 10 ? 0.93f : 1f;

        /// <summary>True if a screen point (GUI units) is on the payment panels, so drawer taps under them are ignored.</summary>
        public bool IsOnPanel(Vector2 gui) => topPanel.Contains(gui) || bottomPanel.Contains(gui) || moneyRow.Contains(gui);

        /// <summary>Tapped a coin/bill in the 3D cash drawer.</summary>
        public void TakeFromDrawer(int value)
        {
            if (customer == null) return;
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

        string UtangAtPayment(GameManager gm, Customer c)
        {
            if (!GameManager.RealisticProgress || string.IsNullOrEmpty(c.RegularId)) return "";
            int owed = gm.UtangOf(c.RegularId);
            if (owed > 0)
            {
                if (Random.value < (ForceUtangPayBack ?? GameManager.UtangPayBackChance))
                {
                    total += owed;
                    gm.ClearUtang(c.RegularId);
                    return Lang.T("\"Kasama na po ang utang ko na " + GameDatabase.Peso(owed) + ". Salamat!\"",
                                  "\"This includes my " + GameDatabase.Peso(owed) + " from last time. Thanks!\"");
                }
                return Lang.T("\"Sa susunod na po ang utang ko, ha?\"", "\"I'll pay what I owe next time, okay?\"");
            }
            if (Random.value < (ForceUtangAsk ?? GameManager.UtangAskChance)) askingUtang = true;
            return "";
        }

        public void AnswerUtang(bool yes)
        {
            if (!askingUtang || customer == null) return;
            askingUtang = false;
            if (yes)
            {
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
            float pw = Mathf.Min(820f, w - 40f), ph = 330f;
            Rect r = new Rect(w / 2f - pw / 2f, GameManager.VirtualHeight / 2f - ph / 2f, pw, ph);
            topPanel = r; bottomPanel = r; moneyRow = r;
            UiKit.PanelWithHeader(r, Lang.T("Pa-lista?", "Pay later?"), customer.RegularName, UiKit.Orange, "coin", false);
            float x = r.x + 30f, lw = pw - 60f, y = r.y + 92f;
            GUI.Label(new Rect(x, y, lw, 80f), Lang.T("\"Pa-lista muna po ng " + GameDatabase.Peso(total) + ", babayaran ko sa susunod.\"",
                                                     "\"Can you put " + GameDatabase.Peso(total) + " on my tab? I'll pay next time.\""),
                      UiKit.Label(26, UiKit.Brown, TextAnchor.MiddleCenter, true));
            y += 84f;
            GUI.Label(new Rect(x, y, lw, 40f), Lang.T("Suki siya. Kadalasan nagbabayad, minsan hindi.", "A regular. Most pay it back, a few forget."),
                      UiKit.Label(19, UiKit.Muted, TextAnchor.MiddleCenter));
            float bw = (lw - 20f) / 2f, by = r.yMax - 88f;
            if (GUI.Button(new Rect(x, by, bw, 70f), Lang.T("Cash po muna", "Cash only"), UiKit.Button(UiKit.Gray, 26))) AnswerUtang(false);
            if (GUI.Button(new Rect(x + bw + 20f, by, bw, 70f), Lang.T("Ilista", "Put on tab"), UiKit.Button(UiKit.Green, 26))) AnswerUtang(true);
        }

        public void DrawModal(float w)
        {
            var gm = GameManager.Instance;
            if (customer == null) { gm.ActiveModal = Modal.None; return; }
            if (askingUtang) { DrawUtangAsk(w); return; }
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
            if (!gm.Data.hideChange)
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

        /// <summary>Cash-drawer layout: a slim info strip at the top and the buttons at the bottom; the middle of the
        /// screen is the 3D drawer, where you tap coins and bills.</summary>
        void DrawDrawerModal(float w)
        {
            var gm = GameManager.Instance;
            int due = paid - total, left = due - GivenSum;
            float pw = Mathf.Min(1000f, w - 40f);
            topPanel = new Rect(w / 2f - pw / 2f, 74f, pw, 104f);
            GUI.Box(topPanel, GUIContent.none, UiKit.Panel);
            float cw = (pw - 40f) / 4f;
            void Cell(int i, string label, string value, Color c)
            {
                var r = new Rect(topPanel.x + 20f + i * cw, topPanel.y + 12f, cw - 10f, 80f);
                GUI.Label(new Rect(r.x, r.y, r.width, 26f), label, UiKit.Label(18, UiKit.Muted, TextAnchor.MiddleCenter));
                GUI.Label(new Rect(r.x, r.y + 26f, r.width, 48f), value, UiKit.Label(32, c, TextAnchor.MiddleCenter, true));
            }
            Cell(0, "Total", GameDatabase.Peso(total), UiKit.Brown);
            Cell(1, Lang.T("Bayad", "Paid"), GameDatabase.Peso(paid), UiKit.Brown);
            if (!gm.Data.hideChange)
                Cell(2, Lang.T("Sukli", "Change due"), GameDatabase.Peso(due), UiKit.Orange);
            else
                Cell(2, Lang.T("Sukli", "Change due"), "?", UiKit.Muted);
            Color gc = gm.Data.hideChange ? UiKit.Brown : left == 0 ? UiKit.DarkGreen : left < 0 ? UiKit.Red : UiKit.Brown;
            Cell(3, Lang.T("Ibinibigay", "Giving"), GameDatabase.Peso(GivenSum), gc);

            // (No value chips on the drawer compartments: the big money buttons below already show each value.)

            bottomPanel = new Rect(w / 2f - pw / 2f, GameManager.VirtualHeight - 100f, pw, 88f);
            string hint = !string.IsNullOrEmpty(feedback) ? feedback
                        : due == 0 ? Lang.T("Sakto ang bayad. I-tap ang Ibigay.", "Exact payment. Tap Give.")
                        : Lang.T("I-tap ang barya at pera para sa sukli.", "Tap the coins and bills to make the change.");
            GUI.Box(new Rect(bottomPanel.x + 80f, bottomPanel.y - 48f, pw - 160f, 40f), hint, UiKit.Message);

            // Big, finger-sized money buttons in two rows: coins on top, bills below (the 3D drawer still works too).
            // Pictures look like real Philippine money (New Generation colours and coin shapes), simplified.
            const float mh = 78f, mg = 10f, rowGap = 8f;
            int coins = 0; foreach (int v in SukliMoney) if (v < 50) coins++;
            int perRow = Mathf.Max(coins, SukliMoney.Length - coins);
            float mw = (pw - mg * (perRow - 1)) / perRow;
            moneyRow = new Rect(bottomPanel.x, bottomPanel.y - 56f - 2f * mh - rowGap, pw, 2f * mh + rowGap);
            int ci = 0, bi = 0;
            for (int i = 0; i < SukliMoney.Length; i++)
            {
                int v = SukliMoney[i];
                bool coin = v < 50;
                int col = coin ? ci++ : bi++;
                var b = new Rect(moneyRow.x + col * (mw + mg), moneyRow.y + (coin ? 0f : mh + rowGap), mw, mh);
                if (GUI.Button(b, GUIContent.none, UiKit.Button(UiKit.Card, 20))) TakeFromDrawer(v);
                var tex = MoneyPic(v);
                const float labelW = 92f;
                Rect pic = new Rect(b.x + 10f, b.y + 6f, b.width - labelW - 16f, b.height - 12f);
                if (tex != null)
                {
                    float aspect = (float)tex.width / tex.height;
                    float ph = pic.height, pwid = ph * aspect;
                    if (coin) { float size = ph * CoinSize(v); pwid = size; ph = size; }
                    if (pwid > pic.width) { pwid = pic.width; ph = pwid / aspect; }
                    GUI.DrawTexture(new Rect(pic.center.x - pwid / 2f, pic.center.y - ph / 2f, pwid, ph), tex, ScaleMode.ScaleToFit);
                }
                GUI.Label(new Rect(b.xMax - labelW - 6f, b.y, labelW, b.height), GameDatabase.Peso(v), UiKit.Label(24, UiKit.Brown, TextAnchor.MiddleCenter, true));
            }
            GUI.enabled = given.Count > 0;
            if (GUI.Button(new Rect(bottomPanel.x, bottomPanel.y + 8f, 200f, 72f), Lang.T("Bawas", "Undo"), UiKit.Button(UiKit.Gray, 26)))
            { given.RemoveAt(given.Count - 1); ChangeEdited(); }
            if (GUI.Button(new Rect(bottomPanel.x + 214f, bottomPanel.y + 8f, 200f, 72f), Lang.T("Ulitin", "Clear"), UiKit.Button(UiKit.Gray, 26)))
            { given.Clear(); ChangeEdited(); }
            GUI.enabled = true;
            if (GUI.Button(new Rect(bottomPanel.xMax - 320f, bottomPanel.y + 8f, 320f, 72f), Lang.T("Ibigay", "Give change"), gm.StyleBigButton)) Give();
        }

        void Give()
        {
            var gm = GameManager.Instance;
            int correct = paid - total;
            int g = GivenSum;
            attempts++;

            if (g < correct)
            {
                feedback = Lang.T("\"Kulang po ang sukli ko!\"", "\"My change is short!\"");
                customer.Say(Lang.T("Kulang po ang sukli ko!", "My change is short!"));
                customer.Frown();
                Sfx.Play("wrong");
                return; // fix it and try again
            }

            Customer c = customer;
            customer = null;
            given.Clear();
            Drawer?.ShowChange(given);
            if (gm.Rig != null && gm.Rig.View == CameraView.Cashier) gm.Rig.SetView(CameraView.Counter);

            if (g == correct)
            {
                int tip = Mathf.RoundToInt(c.Happiness * Mathf.Max(0f, c.AvgStars - 1f) * 5f * (1f + 0.1f * GameManager.Instance.Data.Cozy) * GameManager.Instance.EventTipBonus);
                bool firstTry = attempts == 1;
                string msg = (firstTry ? Lang.T("Tamang sukli! ", "Correct change! ") : Lang.T("Ayos na ang sukli. ", "Change fixed. ")) + Lang.T("\"Salamat po!\"", "\"Thank you!\"") + (tip > 0 ? " Tip +" + GameDatabase.Peso(tip) : "");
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
