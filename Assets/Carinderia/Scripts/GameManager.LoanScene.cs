using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Mang Kanor's loan scene. It plays once: the first morning that starts with not enough money for ingredients,
    /// or the first time the player taps Loan, whichever comes first, the 5-6 lender rides up on his motorbike, walks to the counter and explains how his loan
    /// works in plain words: borrow ₱1,000, pay back ₱1,200, a little at every closing, late fee if short. Then the
    /// player chooses: borrow, see other amounts, or say no (the suki vendor still makes sure they can cook).
    /// His first collection at closing gets a short explanation too.
    /// </summary>
    public partial class GameManager
    {
        /// <summary>Tests turn the scenes off (they borrow and go broke on purpose); T64 turns them on.</summary>
        public static bool LoanScenes = true;
        bool loanSceneOn;
        bool rajArrived;
        bool sukiCheckAfterLender;
        DeliveryRun loanRun;
        public bool LoanSceneActive => loanSceneOn;
        public bool RajAtCounter => rajArrived;

        static readonly Color RajColor = new Color(0.24f, 0.55f, 0.85f);

        StoryLine Raj(string fil, string en, System.Func<bool> waitFor = null) =>
            new StoryLine { speaker = CollectorName, fil = fil, en = en, icon = "coin", color = RajColor, waitFor = waitFor };

        static StoryLine Narrator(string fil, string en, string icon = "store") =>
            new StoryLine { fil = fil, en = en, icon = icon, color = UiKit.Orange };

        /// <summary>Smallest loan option that covers what's missing for one pot (within today's limit).</summary>
        int SuggestedLoan()
        {
            int need = Mathf.Max(0, CheapestBatchCost() + 120 - Data.money);   // a pot plus a little rice
            int limit = GameDatabase.LenderLimit(Data.day);
            int pick = LenderOptions[0];
            foreach (int a in LenderOptions)
            {
                if (a > limit) break;
                pick = a;
                if (a >= need) break;
            }
            return pick;
        }

        static int OwedFor(int amount) => Mathf.RoundToInt(amount * (1f + GameDatabase.LenderInterest));
        static int DailyFor(int amount) => Mathf.CeilToInt(OwedFor(amount) / (float)GameDatabase.LenderDays);

        /// <summary>Starts the scene. broke = the morning began without enough money to cook anything.</summary>
        public void StartLoanScene(bool broke)
        {
            if (loanSceneOn || CurrentPhase != Phase.Prep || Data.lenderOwed > 0) { if (broke) CheckSukiLoan(); return; }
            loanSceneOn = true;
            rajArrived = false;
            Data.lenderIntroSeen = true;
            SaveGame();   // once only, even if the game is closed in the middle of the scene
            if (ActiveModal != Modal.None) ActiveModal = Modal.None;
            Rig.SetView(CameraView.Counter);   // he walks up to the cashier, above the talk box

            loanRun = Builder.StartCollectorRun(null, () => loanRun = null);
            loanRun.onArrive = () => rajArrived = true;
            loanRun.hold = () => loanSceneOn;

            int amt = SuggestedLoan();
            string a = GameDatabase.Peso(amt), back = GameDatabase.Peso(OwedFor(amt)), daily = GameDatabase.Peso(DailyFor(amt));
            string fee = GameDatabase.Peso(GameDatabase.LenderLateFee);
            int days = GameDatabase.LenderDays;
            System.Func<bool> here = () => rajArrived;

            var lines = new System.Collections.Generic.List<StoryLine>();
            if (broke)
            {
                lines.Add(Narrator("Naku! " + GameDatabase.Peso(Data.money) + " na lang ang pera mo. Kulang pambili ng sangkap...",
                                   "Oh no! You only have " + GameDatabase.Peso(Data.money) + " left. That's not enough to buy ingredients...", "coin"));
                lines.Add(Narrator("Teka, may motor na paparating!", "Wait, someone's coming on a motorbike!", "truck"));
            }
            else lines.Add(Narrator("May bisita ka! Paparating sa kahera...", "You have a visitor! They're coming to the counter...", "truck"));
            lines.Add(Raj("Magandang umaga, {ka}! Ako si Mang Kanor. Nagpapautang ako, 5-6.",
                          "Good morning, {ka}! I'm Mang Kanor. I lend money, 5-6 style.", here));
            lines.Add(Raj("Pautangin kita ng " + a + ". Pero ang babayaran mo sa akin: " + back + ".",
                          "I can lend you " + a + ". But you pay me back " + back + "."));
            lines.Add(Raj("Hulugan lang: " + daily + " tuwing sarado ang tindahan, sa loob ng " + days + " araw. Pupunta ako sa kahera para kunin.",
                          "Bit by bit: " + daily + " every time you close the stall, for " + days + " days. I'll come to your counter to collect."));
            lines.Add(Raj("Pero kapag kulang ang pera mo pag-sarado, may multang " + fee + " ha!",
                          "But if you don't have enough at closing, that's a " + fee + " late fee, ha!"));
            lines.Add(Raj(broke ? "Ano, {ka}? Uutang ka ba para makapagluto?" : "Ano, {ka}? Uutang ka ba?",
                          broke ? "So, {ka}? Want to borrow so you can cook?" : "So, {ka}? Want to borrow?"));

            var choices = new[]
            {
                new StoryChoice { fil = "Umutang ng " + a, en = "Borrow " + a, color = UiKit.Orange, act = () =>
                {
                    BorrowFromLender(amt);
                    StartStory(new[]
                    {
                        Raj("Ayan, {ka}! " + a + ". Bili ka na ng sangkap. Kita tayo pag-sarado!",
                            "There you go, {ka}! " + a + ". Go buy your ingredients. See you at closing!"),
                        Narrator("Tandaan: " + daily + " ang kukunin ni Mang Kanor tuwing sarado. Magtabi ng pera!",
                                 "Remember: Mang Kanor takes " + daily + " every closing. Keep some money for him!", "coin"),
                    }, null, FinishLoanScene);
                } },
                new StoryChoice { fil = "Ibang halaga", en = "Other amounts", color = UiKit.Blue, act = () =>
                {
                    FinishLoanScene();
                    sukiCheckAfterLender = broke;
                    ActiveModal = Modal.None;   // leave the story so the loan screen can open
                    OpenLender();
                } },
                new StoryChoice { fil = "Huwag na, salamat", en = "No thanks", color = UiKit.Gray, act = () =>
                {
                    StartStory(new[]
                    {
                        Raj("Sige, {ka}! Nandito lang ako kapag kailangan mo. Tap lang ang UTANG.",
                            "Okay, {ka}! I'm here if you need me. Just tap LOAN."),
                    }, null, () => { FinishLoanScene(); if (broke) CheckSukiLoan(); });
                } },
            };
            StartStory(lines.ToArray(), choices, FinishLoanScene);
        }

        void FinishLoanScene()
        {
            loanSceneOn = false;     // releases Mang Kanor: he waves and rides off
        }

        /// <summary>From Update: the suki safety net still applies if "Other amounts" was closed without borrowing.</summary>
        void UpdateLoanScene()
        {
            if (sukiCheckAfterLender && ActiveModal == Modal.None)
            {
                sukiCheckAfterLender = false;
                CheckSukiLoan();
            }
        }

        /// <summary>The first time Mang Kanor collects at closing, he says what's happening.</summary>
        void ExplainFirstCollection(DeliveryRun run)
        {
            if (Data.lenderCollectSeen || run == null) return;
            Data.lenderCollectSeen = true;
            int due = Mathf.Min(Data.lenderDaily, Data.lenderOwed);
            run.onArrive = () => { Rig.SetView(CameraView.Counter); StartStory(new[]
            {
                Raj("{ka}! Sarado na kayo, kaya oras na ng hulog: " + GameDatabase.Peso(due) + ".",
                    "{ka}! You're closing, so it's time for today's payment: " + GameDatabase.Peso(due) + "."),
                Raj(Data.money >= due ? "Kukunin ko ito tuwing sarado hanggang bayad na lahat. Utang pa: " + GameDatabase.Peso(Data.lenderOwed) + "."
                                      : "Kulang ang pera mo... may multa ha. Magtabi ka next time!",
                    Data.money >= due ? "I'll take this every closing until it's all paid. Still owed: " + GameDatabase.Peso(Data.lenderOwed) + "."
                                      : "You don't have enough... that's a late fee. Save some money next time!"),
            }, null, () => collectorGiveUpAt = Time.time + 20f); };
            run.hold = () => ActiveModal == Modal.Story;
        }
    }
}
