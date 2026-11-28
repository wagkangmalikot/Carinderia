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
            total = c.Total;
            paid = ChoosePayment(total);
            attempts = 0;
            given.Clear();
            feedback = paid == total ? Lang.T("Sakto ang bayad - walang sukli.", "Exact payment - no change needed.") : "";
            GameManager.Instance.ActiveModal = Modal.Payment;
        }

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

        public void DrawModal(float w)
        {
            var gm = GameManager.Instance;
            if (customer == null) { gm.ActiveModal = Modal.None; return; }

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

        void Give()
        {
            var gm = GameManager.Instance;
            int correct = paid - total;
            int g = GivenSum;
            attempts++;

            if (g < correct)
            {
                feedback = Lang.T("\"Kulang po ang sukli ko!\"", "\"My change is short!\"");
                customer.Frown();
                Sfx.Play("wrong");
                return; // fix it and try again
            }

            Customer c = customer;
            customer = null;

            if (g == correct)
            {
                int tip = Mathf.RoundToInt(c.Happiness * Mathf.Max(0f, c.AvgStars - 1f) * 5f);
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
