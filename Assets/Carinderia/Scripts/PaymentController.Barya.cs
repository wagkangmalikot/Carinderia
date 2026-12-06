using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Tipid sa barya: the drawer has only the coins (P1, P5, P10) you put in it in the morning ("Barya sa kaha").
    /// Giving them as change uses them up; customers paying with coins add some back. When the change is an awkward
    /// amount (sukli P46), ask the customer for a few pesos ("May P4 po ba kayo?") so you can hand back a round P50.
    /// Out of coins and short by a few pesos? Offer candy instead - the customer won't love it.
    /// (Bills and P20 are always there. Only when RealisticProgress; tests and easy mode have endless coins.)
    /// </summary>
    public partial class PaymentController
    {
        bool askedBarya;
        int askedAmount;

        static bool LimitedBarya => GameManager.RealisticProgress;
        static bool IsBarya(int v) => v < 20;

        int CoinsGiven { get { int s = 0; foreach (int g in given) if (IsBarya(g)) s += g; return s; } }

        /// <summary>Can this coin go into the change (enough barya left in the drawer)?</summary>
        bool CanGive(int v) => !LimitedBarya || !IsBarya(v) || CoinsGiven + v <= GameManager.Instance.BaryaLeft;

        /// <summary>The few pesos to ask for so the change comes out round (sukli 46: ask 4, give back 50). 0 = none.</summary>
        public int BaryaToAsk
        {
            get
            {
                int due = paid - total;
                if (due <= 0 || askedBarya) return 0;
                for (int a = 1; a <= 9; a++) if ((due + a) % 50 == 0) return a;   // a whole P50 or P100 back is best
                int r = due % 10;
                return r >= 5 ? 10 - r : 0;                                       // else a round P10
            }
        }

        void ResetBarya() { askedBarya = false; askedAmount = 0; }

        /// <summary>"May P4 po ba kayo?" Most people dig some coins out.</summary>
        public bool AskForBarya() => AskForBarya(Random.value < 0.65f);

        public bool AskForBarya(bool has)
        {
            int a = BaryaToAsk;
            if (a <= 0 || customer == null) return false;
            askedBarya = true;
            if (has)
            {
                askedAmount = a;
                paid += a;
                given.Clear();
                ChangeEdited();
                Sfx.Play("coin", 0.7f);
                string say = Lang.T("Meron po! Eto po " + GameDatabase.Peso(a) + ".", "Yes! Here's " + GameDatabase.Peso(a) + ".");
                customer.Say(say);
                feedback = "\"" + say + "\" " + Lang.T("Sukli na: ", "Change is now: ") + GameDatabase.Peso(paid - total);
            }
            else
            {
                string say = Lang.T("Ay, wala po akong barya eh.", "Sorry, I don't have coins.");
                customer.Say(say);
                feedback = "\"" + say + "\"";
                Sfx.Play("tap");
            }
            return has;
        }

        /// <summary>The coins that came in with the payment (the loose pesos of what they paid, plus what you asked for).</summary>
        int CoinsReceived => (paid - askedAmount) % 10 + askedAmount;

        /// <summary>After the change is handed over: coins out, coins in.</summary>
        void SettleBarya()
        {
            if (!LimitedBarya) return;
            var gm = GameManager.Instance;
            gm.BaryaLeft = Mathf.Max(0, gm.BaryaLeft - CoinsGiven + CoinsReceived);
        }

        /// <summary>No coins left for the last few pesos: candy instead (the customer frowns, you keep the pesos).</summary>
        bool CanOfferCandy(int left) => LimitedBarya && left > 0 && left <= 4 && !CanGive(1);

        void GiveCandy()
        {
            var gm = GameManager.Instance;
            int left = paid - total - GivenSum;
            Customer c = customer;
            SettleBarya();
            customer = null;
            given.Clear();
            Drawer?.ShowChange(given);
            if (gm.Rig != null && gm.Rig.View == CameraView.Cashier) gm.Rig.SetView(CameraView.Counter);
            c.Frown();
            c.Say(Lang.T("Kendi na naman? Sige na nga...", "Candy again? Fine..."));
            gm.OnPaymentDone(c, total + left, 0, false,
                             Lang.T("Kulang ang barya - kendi ang pinalit sa " + GameDatabase.Peso(left) + ".", "Out of coins - candy instead of " + GameDatabase.Peso(left) + "."));
        }

        /// <summary>The ask / candy button and the barya count (drawn in the cash-drawer screen).</summary>
        void DrawBaryaControls(Rect slot, Rect info)
        {
            var gm = GameManager.Instance;
            if (LimitedBarya)
            {
                bool low = gm.BaryaLeft < 20;
                GUI.Box(info, Lang.T("Barya sa kaha: ", "Coins in drawer: ") + GameDatabase.Peso(Mathf.Max(0, gm.BaryaLeft - CoinsGiven)),
                        UiKit.Button(low ? UiKit.Red : UiKit.Teal, 18));
            }
            int left = paid - total - GivenSum;
            int ask = BaryaToAsk;
            if (slot.width < 120f) return;
            if (CanOfferCandy(left))
            {
                if (GUI.Button(slot, Lang.T("Kendi na lang", "Give candy"), UiKit.Button(UiKit.Pink, 22))) GiveCandy();
            }
            else if (ask > 0)
            {
                if (GUI.Button(slot, Lang.T("May " + GameDatabase.Peso(ask) + " po ba kayo?", "Got " + GameDatabase.Peso(ask) + "?"), UiKit.Button(UiKit.Purple, 20)))
                    AskForBarya();
            }
        }

        // ---- tests
        public int Test_BaryaToAsk => BaryaToAsk;
        public int Test_Due => paid - total;
        public bool Test_CanGive(int v) => CanGive(v);
    }
}
