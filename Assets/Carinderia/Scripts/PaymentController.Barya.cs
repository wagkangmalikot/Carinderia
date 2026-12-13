using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// A real cash drawer: it holds only what you put in that morning (GameManager.Cash, per bill and coin), plus what
    /// customers pay with. Every bill and coin can run out - each money button shows how many are left.
    ///   · Awkward change (sukli P46)? "May P4 po ba kayo?" - if they have it, give back a round P50.
    ///   · Can't make the change (they paid P500, you're out of big bills)? "Wala po bang mas maliit?" - maybe they
    ///     have a smaller bill. Still stuck? "Magpapalit sa tindahan" - break a big bill at the sari-sari store next
    ///     door (the customer waits and frowns a little).
    ///   · Out of coins and a few pesos short? "Kendi na lang" - the customer won't love it.
    /// Only when RealisticProgress; tests and easy mode have an endless drawer.
    /// </summary>
    public partial class PaymentController
    {
        bool askedBarya, askedSmaller, brokeBill;
        int askedAmount;

        // ---- the customer's money goes INTO the drawer as soon as they hand it over, so it can be used for change
        //      (their P100 bill can go back out as change for the next customer). received = what's in there from them.
        readonly List<int> received = new List<int>();
        int receivedFor = -1;          // the 'paid' amount the received money stands for (-1 = nothing yet)
        float receivedAt = -10f;

        /// <summary>The bills/coins a payment arrives as: one bill if it's a bill, else largest-first, plus asked coins.</summary>
        List<int> PaymentPieces()
        {
            var list = new List<int>();
            int theirs = paid - askedAmount;
            if (System.Array.IndexOf(PayBills, theirs) >= 0) list.Add(theirs);
            else foreach (int v in AllMoney) { while (theirs >= v) { list.Add(v); theirs -= v; } }
            int a = askedAmount;
            foreach (int v in new[] { 5, 1 }) while (a >= v) { list.Add(v); a -= v; }
            return list;
        }

        /// <summary>Keeps the drawer in step with what the customer has handed over (called while the drawer is open).</summary>
        void SyncReceived()
        {
            if (!LimitedCash || customer == null || payingGcash || askingTawad || askingUtang) return;
            if (receivedFor == paid) return;
            var gm = GameManager.Instance;
            foreach (int v in received) gm.AddCash(v, -1);        // a smaller bill / coins replace what they gave before
            received.Clear();
            received.AddRange(PaymentPieces());
            foreach (int v in received) gm.AddCash(v);
            receivedFor = paid;
            receivedAt = Time.unscaledTime;
            string what = string.Join(" + ", received.ConvertAll(GameDatabase.Peso));
            if (string.IsNullOrEmpty(feedback))
                feedback = Lang.T("Pumasok sa kaha ang bayad: ", "Their payment went into the drawer: ") + what;
        }

        /// <summary>Takes the customer's money back out (they left without paying cash).</summary>
        void ReturnReceived()
        {
            var gm = GameManager.Instance;
            foreach (int v in received) gm.AddCash(v, -1);
            received.Clear();
            receivedFor = -1;
        }

        int ReceivedCount(int v) { int n = 0; foreach (int r in received) if (r == v) n++; return n; }

        // ---- what the customer says, shown big on the drawer screen (the 3D speech bubble is hidden by the close-up)
        string saidText = "";
        float saidAt = -10f;
        void Speak(string say)
        {
            if (customer != null) customer.Say(say);
            saidText = say;
            saidAt = Time.unscaledTime;
        }

        void DrawSpeech(Rect under)
        {
            float age = Time.unscaledTime - saidAt;
            if (string.IsNullOrEmpty(saidText) || age > 5f) return;
            float a = Mathf.Clamp01(age * 6f) * Mathf.Clamp01((5f - age) * 2f);
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            var st = UiKit.Label(28, UiKit.Brown, TextAnchor.MiddleCenter, true);
            float w = Mathf.Min(under.width - 80f, st.CalcSize(new GUIContent(saidText)).x + 160f);
            var r = new Rect(under.center.x - w / 2f, under.yMax + 18f, w, 76f);
            GUI.Box(r, GUIContent.none, UiKit.Slice(Color.white, 26f, 26, UiKit.Orange, 3f));
            // little tail pointing up toward the customer
            GUI.Box(new Rect(r.x + 40f, r.y - 12f, 26f, 18f), GUIContent.none, UiKit.Slice(Color.white, 6f, 6, UiKit.Orange, 3f));
            var face = new Rect(r.x + 14f, r.y + 10f, 56f, 56f);
            GUI.Box(face, GUIContent.none, UiKit.Slice(UiKit.Orange, 28f, 28));
            GUI.Label(face, Lang.T("Sabi", "Says"), UiKit.Label(14, Color.white, TextAnchor.MiddleCenter, true));
            GUI.Label(new Rect(face.xMax + 8f, r.y, r.width - 100f, r.height), "\"" + saidText + "\"",
                      GameManager.FitLabelPublic(st, "\"" + saidText + "\"", r.width - 100f, 16));
            GUI.color = old;
        }

        static bool LimitedCash => GameManager.RealisticProgress;
        static readonly int[] AllMoney = { 1000, 500, 200, 100, 50, 20, 10, 5, 1 };

        int GivenCount(int v) { int n = 0; foreach (int g in given) if (g == v) n++; return n; }

        /// <summary>How many of this bill/coin are still in the drawer (minus what's already on the change tray).</summary>
        int Left(int v) => GameManager.Instance.CashCount(v) - GivenCount(v);

        bool CanGive(int v) => !LimitedCash || Left(v) > 0;

        /// <summary>Can the rest of the change still be made from what's in the drawer? (largest-first, which works for peso money)</summary>
        bool CanMake(int amount)
        {
            if (!LimitedCash) return true;
            foreach (int v in AllMoney)
            {
                int use = Mathf.Min(amount / v, Mathf.Max(0, Left(v)));
                amount -= use * v;
            }
            return amount == 0;
        }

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

        void ResetBarya() { askedBarya = askedSmaller = brokeBill = false; askedAmount = 0; received.Clear(); receivedFor = -1; saidText = ""; }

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
                Speak(say);
                feedback = "\"" + say + "\" " + Lang.T("Sukli na: ", "Change is now: ") + GameDatabase.Peso(paid - total);
            }
            else
            {
                string say = Lang.T("Ay, wala po akong barya eh.", "Sorry, I don't have coins.");
                Speak(say);
                feedback = "\"" + say + "\"";
                Sfx.Play("tap");
            }
            return has;
        }

        /// <summary>The smallest bill that still covers the order, if smaller than what they gave.</summary>
        int SmallerBill
        {
            get
            {
                int bill = paid - askedAmount;
                foreach (int b in new[] { 20, 50, 100, 200, 500 }) if (b >= total && b < bill) return b;
                return 0;
            }
        }

        /// <summary>"Wala po bang mas maliit?" About half the time they have a smaller bill (or the exact amount).</summary>
        public bool AskSmallerBill() => AskSmallerBill(Random.value < 0.5f);

        public bool AskSmallerBill(bool has)
        {
            if (customer == null || askedSmaller || SmallerBill == 0) return false;
            askedSmaller = true;
            if (has)
            {
                bool exact = Random.value < 0.3f;
                paid = exact ? total : SmallerBill;
                askedAmount = 0;
                askedBarya = false;
                given.Clear();
                ChangeEdited();
                Sfx.Play("coin", 0.6f);
                string say = exact ? Lang.T("Eto po, sakto na lang.", "Here, exact amount.") : Lang.T("Meron po, eto " + GameDatabase.Peso(paid) + ".", "Yes, here's " + GameDatabase.Peso(paid) + ".");
                Speak(say);
                feedback = "\"" + say + "\"";
            }
            else
            {
                string say = Lang.T("Wala po eh, yan lang po pera ko.", "Sorry, that's all I have.");
                Speak(say);
                feedback = "\"" + say + "\"";
                Sfx.Play("tap");
            }
            return has;
        }

        /// <summary>What a bill breaks into at the store next door (always with some coins).</summary>
        static int[] Breakdown(int bill)
        {
            switch (bill)
            {
                case 1000: return new[] { 500, 200, 100, 100, 50, 20, 20, 10 };
                case 500: return new[] { 200, 100, 100, 50, 20, 10, 10, 5, 5 };
                case 200: return new[] { 100, 50, 20, 10, 10, 5, 1, 1, 1, 1, 1 };
                default: return new[] { 50, 20, 10, 10, 5, 1, 1, 1, 1, 1 };
            }
        }

        /// <summary>Run to the sari-sari store and break the biggest bill (the customer's, if the drawer has none).</summary>
        public void BreakBill()
        {
            var gm = GameManager.Instance;
            if (customer == null || brokeBill) return;
            int bill = 0;
            SyncReceived();
            foreach (int v in AllMoney) if (v >= 100 && Left(v) > 0) { bill = v; break; }   // their own bill counts: it's in the drawer
            if (bill == 0) return;
            brokeBill = true;
            gm.AddCash(bill, -1);
            foreach (int v in Breakdown(bill)) gm.AddCash(v);
            customer.Frown();   // they had to wait
            Speak(Lang.T("Sige po, hihintayin ko...", "Okay, I'll wait..."));
            Sfx.Play("coin");
            feedback = Lang.T("Pinabarya mo ang " + GameDatabase.Peso(bill) + " sa katabing tindahan.", "You broke a " + GameDatabase.Peso(bill) + " at the store next door.");
        }

        /// <summary>After the change is handed over: what went out, and what came in (their payment).</summary>
        void SettleBarya()
        {
            if (!LimitedCash) return;
            var gm = GameManager.Instance;
            SyncReceived();                               // (already in, unless the drawer was never shown)
            foreach (int g in given) gm.AddCash(g, -1);   // the change goes out
            received.Clear();
            receivedFor = -1;
        }

        /// <summary>No coins left for the last few pesos: candy instead (the customer frowns, you keep the pesos).</summary>
        bool CanOfferCandy(int left) => LimitedCash && left > 0 && left <= 4 && !CanMake(left);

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
            c.Say(Lang.T("Kendi na naman? Sige na nga...", "Candy again? Fine..."));   // (drawer closes, so the 3D bubble shows it)
            gm.OnPaymentDone(c, total + left, 0, false,
                             Lang.T("Kulang ang barya - kendi ang pinalit sa " + GameDatabase.Peso(left) + ".", "Out of coins - candy instead of " + GameDatabase.Peso(left) + "."));
        }

        /// <summary>The helper buttons: ask for coins / a smaller bill, break a bill, candy. Drawn in a row above the money.</summary>
        void DrawBaryaControls(Rect row)
        {
            int left = paid - total - GivenSum;
            bool stuck = LimitedCash && left > 0 && !CanMake(left);
            var buttons = new List<(string, Color, System.Action)>();
            if (GameManager.Instance.EasyMode && left > 0 && CanMake(left))
                buttons.Add((Lang.T("Sakto na sukli", "Exact change"), UiKit.Green, FillExactChange));   // easy mode helper
            if (isSenior && !seniorApplied) buttons.Add((Lang.T("Senior/PWD: -20%", "Senior/PWD: -20%"), UiKit.Teal, ApplySenior));
            if (CanOfferCandy(left)) buttons.Add((Lang.T("Kendi na lang", "Give candy"), UiKit.Pink, GiveCandy));
            int ask = BaryaToAsk;
            if (ask > 0) buttons.Add((Lang.T("May " + GameDatabase.Peso(ask) + " po ba kayo?", "Got " + GameDatabase.Peso(ask) + "?"), UiKit.Purple, () => AskForBarya()));
            if (stuck && !askedSmaller && SmallerBill > 0) buttons.Add((Lang.T("Wala po bang mas maliit?", "Anything smaller?"), UiKit.Blue, () => AskSmallerBill()));
            if (stuck && !brokeBill && left > 4) buttons.Add((Lang.T("Magpabarya sa tindahan", "Break a bill next door"), UiKit.Orange, BreakBill));
            if (LimitedCash)
            {
                var chip = new Rect(row.xMax - 250f, row.y, 250f, row.height);
                GUI.Box(chip, GUIContent.none, UiKit.Slice(UiKit.Teal, Mathf.Min(18f, chip.height / 2f), 18));
                GUI.Label(chip, Lang.T("Laman ng kaha: ", "In the drawer: ") + GameDatabase.Peso(GameManager.Instance.CashTotal), UiKit.Label(17, Color.white, TextAnchor.MiddleCenter, true));
            }
            float bx = row.x, bw = Mathf.Min(300f, (row.width - 260f - 10f * Mathf.Max(0, buttons.Count - 1)) / Mathf.Max(1, buttons.Count));
            foreach (var (label, color, act) in buttons)
            {
                // drawn as a simple rounded pill + a plain tap area (the big button style tore at this 44px height)
                var br = new Rect(bx, row.y, bw, row.height);
                GUI.Box(br, GUIContent.none, UiKit.Slice(color, row.height / 2f, 22, Color.white, 2f));
                GUI.Label(br, label, GameManager.FitLabelPublic(UiKit.Label(18, Color.white, TextAnchor.MiddleCenter, true), label, br.width - 16f, 12));
                if (GUI.Button(br, GUIContent.none, GUIStyle.none)) act();
                bx += bw + 10f;
                if (customer == null) return;
            }
            if (stuck && buttons.Count == 0 && string.IsNullOrEmpty(feedback))
                feedback = Lang.T("Kulang ang pera sa kaha para sa sukli!", "Not enough in the drawer for this change!");
        }

        /// <summary>Easy mode: put the right change in the tray (biggest money first). The player still taps GIVE.</summary>
        void FillExactChange()
        {
            int left = paid - total - GivenSum;
            for (int i = SukliMoney.Length - 1; i >= 0 && left > 0; i--)
            {
                int v = SukliMoney[i];
                while (v <= left && CanGive(v)) { given.Add(v); left -= v; }
            }
            Sfx.Play("coin", 0.6f);
            ChangeEdited();
        }

        /// <summary>The "x3" on each money button (how many are left).</summary>
        void DrawCountBadge(Rect b, int v)
        {
            if (!LimitedCash) return;
            int n = Mathf.Max(0, Left(v));
            int got = ReceivedCount(v);
            if (got > 0 && Time.unscaledTime - receivedAt < 4f)
            {   // "+1" over the button: the customer's bill/coin just went in here
                var plus = new Rect(b.x + 6f, b.y + 5f, 54f, 26f);
                GUI.Box(plus, GUIContent.none, UiKit.Slice(UiKit.Green, 12f, 12, Color.white, 2f));
                GUI.Label(plus, "+" + got, UiKit.Label(15, Color.white, TextAnchor.MiddleCenter, true));
            }
            // a small rounded tag (the big-button style broke at this size and drew a torn-looking shape)
            var tag = new Rect(b.xMax - 50f, b.y + 5f, 44f, 26f);   // top-right, above the peso label
            GUI.Box(tag, GUIContent.none, UiKit.Slice(n == 0 ? UiKit.Red : n <= 2 ? UiKit.Orange : new Color(0.45f, 0.4f, 0.36f), 12f, 12, Color.white, 2f));
            GUI.Label(tag, "x" + n, UiKit.Label(15, Color.white, TextAnchor.MiddleCenter, true));
        }

        // ---- tests
        public int Test_BaryaToAsk => BaryaToAsk;
        public int Test_Due => paid - total;
        public bool Test_CanGive(int v) => CanGive(v);
        public bool Test_CanMake(int amount) => CanMake(amount);
    }
}
