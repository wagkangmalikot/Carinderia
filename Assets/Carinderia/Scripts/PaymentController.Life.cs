using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// More of the real counter (only with RealisticProgress):
    ///  - GCash / Maya: some customers pay by QR and show "Sent" on their phone. Check your own app before you let them
    ///    go - now and then it's a fake screenshot. Accept a fake without checking and you lose the sale.
    ///  - Tawad: a customer asks for a little off ("Libre na lang po ang kanin?" / "P5 na lang po kulang ko").
    ///    Yes = a happier customer (suki remember it); no = a small frown.
    /// </summary>
    public partial class PaymentController
    {
        bool payingGcash, gcashFake, gcashChecked;
        int gcashRef;
        bool askingTawad;
        bool isSenior, seniorApplied, seniorComplained;
        int tawadAmount;
        string tawadLine;

        /// <summary>For tests: force (or stop) a GCash payment / a tawad request (null = random).</summary>
        public static bool? ForceGcash, ForceGcashFake, ForceTawad, ForceSenior;
        public bool IsSenior => isSenior;
        public int Test_TotalNow => total;
        public bool PayingGcash => payingGcash;
        public bool AskingTawad => askingTawad;

        /// <summary>Called from Open() after the utang check.</summary>
        void LifeAtPayment(GameManager gm, Customer c, bool allowed)
        {
            payingGcash = gcashFake = gcashChecked = false;
            askingTawad = false;
            isSenior = seniorApplied = seniorComplained = false;
            if (!allowed || !GameManager.RealisticProgress || askingUtang || (gm.Data.day < 3 && ForceGcash == null && ForceTawad == null)) return;
            if (ForceTawad ?? Random.value < 0.1f)
            {
                askingTawad = true;
                int rice = GameDatabase.ItemPrice(GameDatabase.RiceId);
                if (c.Ordered(GameDatabase.RiceId) && rice > 0 && total > rice)
                {
                    tawadAmount = rice;
                    tawadLine = Lang.T("Libre na lang po ang kanin? Suki naman ako.", "Can the rice be free? I'm a regular.");
                }
                else
                {
                    tawadAmount = total > 40 ? 10 : 5;
                    tawadLine = Lang.T(GameDatabase.Peso(tawadAmount) + " na lang po kulang ko, pwede na?", "I'm " + GameDatabase.Peso(tawadAmount) + " short, is that okay?");
                }
                c.Say(tawadLine);
                return;
            }
            if (ForceGcash ?? Random.value < 0.15f)
            {
                payingGcash = true;
                gcashFake = ForceGcashFake ?? Random.value < 0.12f;
                paid = total;
                gcashRef = Random.Range(100000, 999999);
                c.Say(Lang.T("GCash na lang po. Na-send ko na!", "I'll pay by GCash. Sent it!"));
                return;
            }
            if (ForceSenior ?? Random.value < 0.1f)
            {   // senior citizen / PWD: 20% off by law - show the ID, expect the discount
                isSenior = true;
                c.Say(Lang.T("Senior citizen po ako, eto ang ID ko.", "I'm a senior citizen, here's my ID."));
            }
        }

        /// <summary>Take the 20% senior / PWD discount off (the change gets bigger).</summary>
        public void ApplySenior()
        {
            if (!isSenior || seniorApplied || customer == null) return;
            seniorApplied = true;
            total = Mathf.RoundToInt(total * 0.8f);
            given.Clear();
            ChangeEdited();
            Sfx.Play("tap");
            customer.Say(Lang.T("Salamat, {iho}.", "Thank you, dear."));
            feedback = Lang.T("Senior discount: bagong total ", "Senior discount: new total ") + GameDatabase.Peso(total);
        }

        /// <summary>Handing over change without the senior discount: they notice.</summary>
        void SeniorCheckOnGive()
        {
            if (!isSenior || seniorApplied || seniorComplained || customer == null) return;
            seniorComplained = true;
            customer.Frown();
            customer.Say(Lang.T("Hindi niyo po binawas ang senior discount ko...", "You didn't take off my senior discount..."));
            GameManager.Instance.ChangeReputation(-0.05f);
        }

        public void AnswerTawad(bool yes)
        {
            if (!askingTawad || customer == null) return;
            askingTawad = false;
            if (yes)
            {
                total = Mathf.Max(0, total - tawadAmount);
                paid = ChoosePayment(total);
                customer.GiveExtra();   // happier
                customer.Say(Lang.T("Salamat po! Babalik-balikan ko kayo.", "Thank you! I'll keep coming back."));
                feedback = Lang.T("Binawasan ng " + GameDatabase.Peso(tawadAmount) + ".", "Took " + GameDatabase.Peso(tawadAmount) + " off.");
                if (paid == total) feedback += " " + Lang.T("Sakto ang bayad.", "Exact payment.");
                Sfx.Play("coin", 0.5f);
            }
            else
            {
                customer.Frown();
                customer.Say(Lang.T("Sige po, okay lang...", "Okay, that's fine..."));
                feedback = "";
            }
            Drawer?.ShowChange(given);
        }

        void DrawTawadAsk(float w)
        {
            float pw = MoneyColumnWidth(w), ph = 300f;
            Rect r = new Rect(w - pw - 12f, GameManager.VirtualHeight / 2f - ph / 2f, pw, ph);
            topPanel = r; bottomPanel = r; moneyRow = r;
            UiKit.PanelWithHeader(r, Lang.T("Tawad?", "A discount?"), "Total " + GameDatabase.Peso(total), UiKit.Purple, "coin", false);
            float x = r.x + 30f, lw = pw - 60f;
            GUI.Label(new Rect(x, r.y + 92f, lw, 90f), "\"" + tawadLine + "\"", UiKit.Label(26, UiKit.Brown, TextAnchor.MiddleCenter, true));
            float bw = (lw - 20f) / 2f, by = r.yMax - 88f;
            if (GUI.Button(new Rect(x, by, bw, 70f), Lang.T("Hindi po pwede", "Sorry, no"), UiKit.Button(UiKit.Gray, 24))) AnswerTawad(false);
            if (GUI.Button(new Rect(x + bw + 20f, by, bw, 70f), Lang.T("Sige na, -", "Okay, -") + GameDatabase.Peso(tawadAmount), UiKit.Button(UiKit.Green, 24))) AnswerTawad(true);
        }

        /// <summary>Open your own e-wallet: did the money really come in?</summary>
        public void CheckGcash()
        {
            if (!payingGcash) return;
            gcashChecked = true;
            Sfx.Play(gcashFake ? "wrong" : "gcash");
            feedback = gcashFake ? Lang.T("Walang pumasok na bayad sa app mo!", "No payment came into your app!")
                                 : Lang.T("Natanggap: ", "Received: ") + GameDatabase.Peso(total);
        }

        /// <summary>Let them go: the money is yours if it was real.</summary>
        public void AcceptGcash()
        {
            if (!payingGcash || customer == null) return;
            var gm = GameManager.Instance;
            Customer c = customer;
            customer = null;
            payingGcash = false;
            if (gm.Rig != null && gm.Rig.View == CameraView.Cashier) gm.Rig.SetView(CameraView.Counter);
            if (gcashFake)
            {
                gm.OnPaymentDone(c, 0, 0, false, Lang.T("Peke pala ang screenshot! Hindi ka nabayaran. (Laging tingnan muna ang app)",
                                                       "It was a fake screenshot! You didn't get paid. (Always check your app first)"));
                return;
            }
            int tip = Mathf.RoundToInt(c.Happiness * Mathf.Max(0f, c.AvgStars - 1f) * 5f * (1f + 0.1f * gm.Data.Cozy) * gm.EventTipBonus);
            gm.OnPaymentDone(c, total, tip, true, Lang.T("Bayad sa GCash. \"Salamat po!\"", "Paid by GCash. \"Thank you!\"") + (tip > 0 ? " Tip +" + GameDatabase.Peso(tip) : ""));
        }

        /// <summary>Caught a fake: they pay cash instead (grumbling).</summary>
        public void RefuseGcash()
        {
            if (!payingGcash || customer == null) return;
            payingGcash = false;
            paid = ChoosePayment(total);
            customer.Frown();
            customer.Say(Lang.T("Ay, baka nag-error lang... cash na lang po.", "Oh, maybe it glitched... I'll pay cash."));
            feedback = Lang.T("Cash na lang ang bayad.", "They're paying cash instead.");
            Drawer?.ShowChange(given);
        }

        void DrawGcash(float w)
        {
            float pw = MoneyColumnWidth(w), ph = Mathf.Min(560f, GameManager.VirtualHeight - 16f);
            Rect r = new Rect(w - pw - 12f, GameManager.VirtualHeight / 2f - ph / 2f, pw, ph);
            topPanel = r; bottomPanel = r; moneyRow = r;
            UiKit.PanelWithHeader(r, "GCash", "Total " + GameDatabase.Peso(total), UiKit.Blue, "coin", false);
            // the customer's phone
            var phone = new Rect(r.x + 30f, r.y + 96f, 250f, 330f);
            GUI.Box(phone, GUIContent.none, UiKit.Slice(new Color(0.12f, 0.12f, 0.15f), 26f, 26));
            var scr = new Rect(phone.x + 12f, phone.y + 26f, phone.width - 24f, phone.height - 52f);
            GUI.Box(scr, GUIContent.none, UiKit.Slice(new Color(0.1f, 0.42f, 0.9f), 12f, 12));
            GUI.Label(new Rect(scr.x, scr.y + 20f, scr.width, 40f), Lang.T("Naipadala!", "Sent!"), UiKit.Label(28, Color.white, TextAnchor.MiddleCenter, true));
            GUI.Label(new Rect(scr.x, scr.y + 70f, scr.width, 50f), GameDatabase.Peso(total), UiKit.Label(40, Color.white, TextAnchor.MiddleCenter, true));
            GUI.Label(new Rect(scr.x, scr.y + 130f, scr.width, 60f), Lang.T("sa ", "to ") + GameManager.Instance.Data.StoreName, UiKit.Label(17, Color.white, TextAnchor.MiddleCenter));
            GUI.Label(new Rect(scr.x, scr.yMax - 50f, scr.width, 40f), "Ref " + gcashRef + "  ·  " + Lang.T("ngayon lang", "just now"),
                      UiKit.Label(14, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter));
            // your side
            float x = phone.xMax + 30f, lw = r.xMax - 30f - x, y = r.y + 100f;
            GUI.Label(new Rect(x, y, lw, 90f), Lang.T("\"Na-send ko na po, eto oh.\"", "\"I sent it, see?\""), UiKit.Label(24, UiKit.Brown, TextAnchor.MiddleLeft, true));
            y += 96f;
            if (!string.IsNullOrEmpty(feedback))
                GUI.Label(new Rect(x, y, lw, 80f), feedback, UiKit.Label(22, gcashChecked && gcashFake ? UiKit.Red : UiKit.DarkGreen, TextAnchor.MiddleLeft, true));
            y += 90f;
            if (!gcashChecked)
            {
                if (GUI.Button(new Rect(x, y, lw, 70f), Lang.T("Tingnan muna sa app", "Check my app first"), UiKit.Button(UiKit.Teal, 22))) CheckGcash();
                if (GUI.Button(new Rect(x, y + 82f, lw, 70f), Lang.T("Sige, salamat po", "Okay, thanks"), UiKit.Button(UiKit.Gray, 22))) AcceptGcash();
            }
            else if (gcashFake)
            {
                if (GUI.Button(new Rect(x, y, lw, 70f), Lang.T("Wala pong pumasok - cash na lang", "Nothing came in - cash please"), UiKit.Button(UiKit.Red, 20))) RefuseGcash();
            }
            else if (GUI.Button(new Rect(x, y, lw, 70f), Lang.T("Natanggap! Salamat po", "Received! Thank you"), UiKit.Button(UiKit.Green, 24))) AcceptGcash();
        }
    }
}
