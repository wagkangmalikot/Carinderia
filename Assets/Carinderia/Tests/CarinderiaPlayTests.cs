using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Carinderia.Tests
{
    /// <summary>
    /// Play Mode tests for the carinderia game loop.
    /// Run: Window > General > Test Runner > PlayMode > Run All.
    /// Each test builds the stall in its own empty scene and uses a separate save file,
    /// so your real save is never touched.
    /// </summary>
    public class CarinderiaPlayTests
    {
        Scene scene;
        GameManager gm;

        // ---------------------------------------------------------------- setup
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            GameManager.PayImmediately = true;   // most tests pay right at the food stand; T45 checks the cashier line
            GameManager.ShowMainMenuOnStart = false;   // tests start straight in day 1 (T46 checks the title screen)
            GameManager.SoldOutSwaps = false;          // tests give set orders without stocking trays (T47 checks it)
            GameManager.FreezePatienceInGuide = false; // tests play day 1 with the guide on; T63 checks the freeze
            GameManager.LoanScenes = false;
            GameManager.ForceRush = 0f;                // no surprise jeepney rush in other tests (T84 makes one)
            GameManager.StoryVisitsOn = false;         // no suki guests changing customer counts
            PaymentController.ForceUtangAsk = PaymentController.ForceUtangPayBack = null;
            PaymentController.ForceGcash = PaymentController.ForceGcashFake = PaymentController.ForceTawad = PaymentController.ForceSenior = null;
            GameDatabase.PriceAdjust = null;
            GameManager.RealisticProgress = false;            // Mang Kanor's scenes would pause money tests; T64 plays them
            GameManager.GuideBlocksInput = false;      // tests drive the game directly; T66 checks the guided input
            PlayerPrefs.DeleteKey("ui_size");          // Auto text size (Normal in the editor); T65 changes it
            GameManager.SaveFileName = "carinderia_test_save.json";
            DeleteTestSave();
            scene = SceneManager.CreateScene("CarinderiaTest_" + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(scene);
            gm = new GameObject("GameManager").AddComponent<GameManager>();
            yield return null; // Start(): load save, build stall, start day 1
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (scene.IsValid() && scene.isLoaded)
            {
                var op = SceneManager.UnloadSceneAsync(scene);
                while (op != null && !op.isDone) yield return null;
            }
            DeleteTestSave();
            GameManager.SaveFileName = "carinderia_save.json";
        }

        static void DeleteTestSave()
        {
            string p = Path.Combine(Application.persistentDataPath, "carinderia_test_save.json");
            foreach (var f in new[] { p, p + ".bak", p + ".tmp" })
                if (File.Exists(f)) File.Delete(f);
        }

        static IEnumerator WaitFor(Func<bool> condition, float timeoutSeconds, string what)
        {
            float t = 0f;
            while (!condition())
            {
                t += Time.unscaledDeltaTime;
                if (t > timeoutSeconds) Assert.Fail("Timed out waiting for: " + what);
                yield return null;
            }
        }

        // Cooks one batch on burner 0 and moves it to the tray (fast-forwarded).
        IEnumerator CookToTray(string recipeId, int burner = 0, int stars = 3)
        {
            gm.Test_BuyFor(recipeId);
            gm.Test_Cook(recipeId, burner, stars);
            float oldScale = Time.timeScale;
            Time.timeScale = 10f;
            var b = gm.Burners[burner];
            yield return WaitFor(() => b.State == BurnerState.Done, 10f, recipeId + " to finish cooking");
            b.GetComponent<Tappable>().Tap();
            Time.timeScale = oldScale;
        }

        IEnumerator SpawnWaitingCustomer(Dictionary<string, int> order, bool dineIn, Action<Customer> got)
        {
            gm.Spawner.Spawning = false; // only our customer
            var c = gm.Spawner.Test_Spawn(order);
            Assert.IsNotNull(c, "customer should spawn");
            c.Test_SetDineIn(dineIn);
            float oldScale = Time.timeScale;
            Time.timeScale = 5f;
            yield return WaitFor(() => c.State == CustomerState.Waiting, 10f, "customer to reach the counter");
            Time.timeScale = oldScale;
            got(c);
        }

        static Dictionary<string, int> Order(params (string id, int n)[] items) =>
            items.ToDictionary(i => i.id, i => i.n);

        // ---------------------------------------------------------------- 1. Boot
        [UnityTest]
        public IEnumerator T01_Boot_BuildsStallWithModels()
        {
            Assert.AreEqual(Phase.Prep, gm.CurrentPhase, "day starts at the stall (ingredients are delivered)");
            Assert.AreEqual(1, gm.Data.day);
            Assert.AreEqual(1000, gm.Data.money);
            Assert.IsTrue(gm.Builder.UsingModels, "Blender models should load from Resources");
            Assert.AreEqual(8, gm.Trays.Count, "4 ulam + 2 premium + 2 merienda trays built");
            Assert.AreEqual(2, gm.Trays.Values.Count(t => t.gameObject.activeInHierarchy), "2 unlocked at the start");
            Assert.AreEqual(5, gm.Burners.Count, "5 burners (3rd is an upgrade, 4th and 5th come with the kitchen extension)");
            Assert.IsTrue(gm.Burners[0].gameObject.activeInHierarchy);
            Assert.IsFalse(gm.Burners[2].gameObject.activeInHierarchy, "3rd burner hidden until bought");
            Assert.IsFalse(gm.Burners[3].gameObject.activeInHierarchy || gm.Burners[4].gameObject.activeInHierarchy, "extension burners hidden");
            Assert.AreEqual(6, gm.Builder.Seats.Count(st => !st.locked), "annex seats locked");
            Assert.IsNotNull(gm.RicePot);
            Assert.AreEqual(6, gm.Builder.OpenSeatCount, "2 tables x 3 seats (the 3rd table is an upgrade)");
            Assert.AreEqual(1, gm.GetPantry(GameDatabase.RiceIngredientId), "starter rice");
            yield return null;
        }

        // ---------------------------------------------------------------- 2. Market
        [UnityTest]
        public IEnumerator T02_Market_BuyIngredientsAndMoneyLimit()
        {
            gm.Test_BuyFor("adobo");
            Assert.AreEqual(1000 - 175, gm.Data.money, "adobo ingredients cost P175");
            Assert.AreEqual(1, gm.BatchesPossible(GameDatabase.GetRecipe("adobo")));

            gm.Data.money = 10;
            Assert.IsFalse(gm.Test_Buy("baboy"), "can't buy pork with P10");
            Assert.AreEqual(10, gm.Data.money, "money unchanged after a failed buy");
            yield return null;
        }

        // ---------------------------------------------------------------- 3. Cooking
        [UnityTest]
        public IEnumerator T03_Cooking_DoneGoesToTray_LeftTooLongBurns()
        {
            gm.Test_GoToStall();
            yield return CookToTray("adobo", 0, 3);
            Assert.AreEqual(6, gm.Trays["adobo"].Servings, "one kaldero = 6 servings");
            Assert.AreEqual(3f, gm.Trays["adobo"].AvgStars, 0.01f);
            Assert.AreEqual(BurnerState.Empty, gm.Burners[0].State);

            // Second batch: don't collect it
            gm.Test_BuyFor("adobo");
            gm.Test_Cook("adobo", 1, 2);
            Time.timeScale = 10f;
            yield return WaitFor(() => gm.Burners[1].State == BurnerState.Burnt, 10f, "unattended adobo to burn");
            gm.Burners[1].GetComponent<Tappable>().Tap();
            Assert.AreEqual(BurnerState.Empty, gm.Burners[1].State, "tapping burnt pot clears it");
            Assert.AreEqual(6, gm.Trays["adobo"].Servings, "burnt food never reaches the tray");
        }

        [Test]
        public void T04_MiniGame_StarsFromHits()
        {
            Assert.AreEqual(1, CookingMiniGame.StarsFor(0));
            Assert.AreEqual(1, CookingMiniGame.StarsFor(1));
            Assert.AreEqual(2, CookingMiniGame.StarsFor(2));
            Assert.AreEqual(3, CookingMiniGame.StarsFor(3));
        }

        // ---------------------------------------------------------------- 4. Rice
        [UnityTest]
        public IEnumerator T05_RicePot_CooksEightCupsAndSelects()
        {
            gm.Test_GoToStall();
            gm.RicePot.GetComponent<Tappable>().Tap();
            Assert.AreEqual(0, gm.GetPantry(GameDatabase.RiceIngredientId), "1 kilo bigas used");
            Time.timeScale = 10f;
            yield return WaitFor(() => gm.RicePot.Cups == 8, 10f, "rice to cook");
            Assert.AreEqual(0, gm.RicePot.Reserve, "cooked rice goes to the display; the pot is empty again");
            gm.RicePot.GetComponent<Tappable>().Tap();
            Assert.AreEqual(GameDatabase.RiceId, gm.SelectedItem, "no bigas left: tapping the pot picks up rice");
            Assert.IsTrue(gm.RicePot.TakeCup());
            Assert.AreEqual(7, gm.RicePot.Cups);

            // cook a reserve while the display still has rice
            gm.AddPantry(GameDatabase.RiceIngredientId, 1);
            gm.RicePot.GetComponent<Tappable>().Tap();
            Assert.IsTrue(gm.RicePot.IsCooking, "an empty pot can cook a reserve");
            yield return WaitFor(() => gm.RicePot.Reserve == 8, 10f, "reserve rice to cook");
            Assert.AreEqual(7, gm.RicePot.Cups, "reserve waits in the pot");
            for (int i = 0; i < 7; i++) gm.RicePot.TakeCup();
            Assert.AreEqual(8, gm.RicePot.Cups, "display ran out: the reserve refills it");
            Assert.AreEqual(0, gm.RicePot.Reserve);
            Time.timeScale = 1f;
        }

        // ---------------------------------------------------------------- 5. Serving + sukli
        [UnityTest]
        public IEnumerator T06_Serve_ComboOrder_CorrectChange()
        {
            gm.Test_GoToStall();
            yield return CookToTray("adobo");
            gm.RicePot.GetComponent<Tappable>().Tap();
            Time.timeScale = 10f;
            yield return WaitFor(() => gm.RicePot.Cups > 0, 10f, "rice");
            Time.timeScale = 1f;
            gm.Test_OpenStall();

            Customer c = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1), (GameDatabase.RiceId, 1)), false, x => c = x);
            gm.Select("adobo");
            gm.ServeSelectedTo(c);
            Assert.AreEqual(Modal.None, gm.ActiveModal, "order not complete yet");
            gm.Select(GameDatabase.RiceId);
            gm.ServeSelectedTo(c);
            Assert.AreEqual(Modal.Payment, gm.ActiveModal, "complete order opens the sukli screen");
            Assert.AreEqual(62, gm.Payment.Test_Total, "adobo P50 + rice P12");
            Assert.AreEqual(5, gm.Trays["adobo"].Servings);

            int before = gm.Data.money;
            gm.Payment.Test_SetPaid(100);
            gm.Payment.Test_Give(20, 10, 5, 1, 1, 1); // P38
            Assert.AreEqual(Modal.None, gm.ActiveModal);
            int gained = gm.Data.money - before;
            Assert.That(gained, Is.InRange(62, 72), "total + tip (0-10)");
            Assert.AreEqual(1, gm.Test_Served);
            Assert.AreEqual(1, gm.Test_PaymentsCorrect, "correct on first try");
        }

        [UnityTest]
        public IEnumerator T07_WrongItem_Frowns_ShortChange_MustFix()
        {
            gm.Test_GoToStall();
            yield return CookToTray("adobo");
            yield return CookToTray("sinigang", 1);
            gm.Test_OpenStall();

            Customer c = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), false, x => c = x);
            gm.Select("sinigang");
            gm.ServeSelectedTo(c);
            Assert.AreEqual(0.8f, c.Happiness, 0.001f, "wrong item lowers happiness");
            Assert.AreEqual(6, gm.Trays["sinigang"].Servings, "wrong item is not used up");

            gm.Select("adobo");
            gm.ServeSelectedTo(c);
            Assert.AreEqual(Modal.Payment, gm.ActiveModal);
            gm.Payment.Test_SetPaid(100);
            gm.Payment.Test_Give(20); // correct is 50
            Assert.AreEqual(Modal.Payment, gm.ActiveModal, "short change keeps the payment open");
            Assert.IsNotEmpty(gm.Payment.Test_Feedback);
            gm.Payment.Test_Give(50);
            Assert.AreEqual(Modal.None, gm.ActiveModal);
            Assert.AreEqual(0, gm.Test_PaymentsCorrect, "not correct on first try");
            Assert.AreEqual(1, gm.Test_Served);
        }

        [UnityTest]
        public IEnumerator T08_TooMuchChange_LosesMoneyUnlessHonest()
        {
            gm.Test_GoToStall();
            yield return CookToTray("adobo");
            gm.Test_OpenStall();
            Customer c = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), false, x => c = x);
            gm.Select("adobo");
            gm.ServeSelectedTo(c);
            int before = gm.Data.money;
            gm.Payment.Test_SetPaid(100);
            gm.Payment.Test_Give(50, 10); // P60, correct is P50
            int gained = gm.Data.money - before;
            Assert.That(gained == 50 || gained == 40, "honest customer returns it (50) or you lose P10 (40), got " + gained);
        }

        // ---------------------------------------------------------------- 6. Patience
        [UnityTest]
        public IEnumerator T09_Patience_RunsOut_CustomerLeaves()
        {
            gm.Test_GoToStall();
            gm.Test_OpenStall();
            Customer c = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), false, x => c = x);
            float rep = gm.Data.reputation;
            c.Test_SetPatience(0.05f);
            yield return WaitFor(() => gm.Test_Lost == 1, 5f, "impatient customer to leave");
            Assert.AreEqual(rep - 0.15f, gm.Data.reputation, 0.001f);
            Assert.AreEqual(CustomerState.Leaving, c.State);
        }

        // ---------------------------------------------------------------- 7. Dine-in
        [UnityTest]
        public IEnumerator T10_DineIn_SitEatLeaveDirtyPlate_Clean()
        {
            gm.Test_GoToStall();
            yield return CookToTray("adobo");
            gm.Test_OpenStall();
            Customer c = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), true, x => c = x);
            gm.Select("adobo");
            gm.ServeSelectedTo(c);
            gm.Payment.Test_SetPaid(50);
            gm.Payment.Test_Give();
            Assert.AreEqual(CustomerState.GoingToSeat, c.State, "dine-in customer walks to a seat");

            Time.timeScale = 10f;
            yield return WaitFor(() => c.State == CustomerState.Eating, 15f, "customer to sit down");
            var seat = gm.Builder.Seats.First(s => s.occupant == c);
            Assert.IsNotNull(seat.plate, "a plate is served at the seat");

            gm.Builder.LitterChance = 0f;
            yield return WaitFor(() => seat.dirty, 15f, "customer to finish eating");
            Assert.IsFalse(seat.Free, "dirty seat can't be used");
            Assert.IsTrue(seat.table.stained, "eating leaves the table stained");
            float rep = gm.Data.reputation;
            seat.plate.GetComponent<Tappable>().Tap();
            Assert.IsNull(seat.plate, "tapping the plate clears it");
            Assert.IsFalse(seat.Free, "table still needs wiping");
            seat.table.stain.GetComponent<Tappable>().Tap();
            Assert.IsTrue(seat.Free, "wiped table frees the seat");
            Assert.AreEqual(rep + 0.03f, gm.Data.reputation, 0.001f, "+0.01 plate, +0.02 wipe");
        }

        [UnityTest]
        public IEnumerator T11_DineIn_AllSeatsDirty_TakesOutAndComplains()
        {
            gm.Test_GoToStall();
            yield return CookToTray("adobo");
            gm.Test_OpenStall();
            foreach (var s in gm.Builder.Seats) gm.Builder.MarkDirty(s);
            Customer c = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), true, x => c = x);
            gm.Select("adobo");
            gm.ServeSelectedTo(c);
            float rep = gm.Data.reputation;
            gm.Payment.Test_SetPaid(50);
            gm.Payment.Test_Give();
            Assert.AreEqual(CustomerState.Leaving, c.State, "no clean seat -> take-out");
            // +0.05 for a happy customer, -0.05 for the dirty tables
            Assert.AreEqual(rep, gm.Data.reputation, 0.001f, "dirty tables cancel out the happy-customer bonus");
        }

        // ---------------------------------------------------------------- 8. Closing + save
        [UnityTest]
        public IEnumerator T12_Closing_SellLeftovers_SpoilAndSave()
        {
            gm.Test_GoToStall();
            yield return CookToTray("adobo");
            gm.Test_BuyFor("adobo"); // leftover raw ingredients (pork spoils, toyo keeps)
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;

            gm.Test_CloseDay();
            Assert.AreEqual(Phase.Closing, gm.CurrentPhase);
            int before = gm.Data.money;
            gm.Test_SellLeftovers();
            Assert.AreEqual(before + 6 * GameDatabase.LeftoverSalePrice, gm.Data.money, "6 leftover servings x P15");
            Assert.AreEqual(0, gm.Trays["adobo"].Servings);

            gm.Test_FinishClosing();
            Assert.AreEqual(Phase.Upgrades, gm.CurrentPhase);
            Assert.AreEqual(2, gm.Data.day);
            Assert.AreEqual(0, gm.GetPantry("baboy"), "pork spoils overnight");
            Assert.AreEqual(1, gm.GetPantry("toyo"), "soy sauce keeps");

            Assert.IsTrue(File.Exists(gm.Test_SavePath), "end of day autosaves");
            var saved = JsonUtility.FromJson<SaveData>(File.ReadAllText(gm.Test_SavePath));
            Assert.AreEqual(2, saved.day);
            Assert.AreEqual(gm.Data.money, saved.money);
            Assert.IsTrue(saved.pantry.Any(e => e.id == "toyo" && e.value == 1), "pantry saved");
        }

        // ---------------------------------------------------------------- 9. Upgrades
        [UnityTest]
        public IEnumerator T13_Upgrades_FanAndThirdBurner()
        {
            gm.Data.money = 5000;
            Assert.IsTrue(gm.Test_BuyFan());
            Assert.IsTrue(gm.Data.hasFan);
            Assert.AreEqual(4400, gm.Data.money);
            Assert.IsTrue(gm.Test_BuyThirdBurner());
            Assert.IsTrue(gm.Burners[2].gameObject.activeInHierarchy, "3rd burner appears");
            gm.Data.hasFan = false;
            gm.Data.money = 100;
            Assert.IsFalse(gm.Test_BuyFan(), "can't afford the fan with P100");
            Assert.AreEqual(100, gm.Data.money);
            yield return null;
        }

        // ---------------------------------------------------------------- 10. Language
        [Test]
        public void T14_Language_EnglishAndFilipino()
        {
            bool original = Lang.English;
            try
            {
                Lang.English = true;
                Assert.AreEqual("Rice", GameDatabase.DisplayName(GameDatabase.RiceId));
                Assert.AreEqual("Soy sauce", GameDatabase.GetIngredient("toyo").Name);
                Assert.AreEqual("Add the pork", GameDatabase.GetRecipe("adobo").Steps[0]);
                Lang.English = false;
                Assert.AreEqual("Kanin", GameDatabase.DisplayName(GameDatabase.RiceId));
                Assert.AreEqual("Toyo", GameDatabase.GetIngredient("toyo").Name);
                Assert.AreEqual("Ilagay ang baboy", GameDatabase.GetRecipe("adobo").Steps[0]);
                foreach (var r in GameDatabase.Recipes)
                    Assert.AreEqual(r.steps.Length, r.stepsEn.Length, r.name + " has every step in both languages");
            }
            finally { Lang.English = original; }
        }

        // ---------------------------------------------------------------- 11. Recipe unlocks
        [UnityTest]
        public IEnumerator T16_Recipes_StartWithTwo_UnlockMore()
        {
            Assert.IsTrue(gm.IsUnlocked("adobo"));
            Assert.IsTrue(gm.IsUnlocked("sinigang"));
            Assert.IsFalse(gm.IsUnlocked("menudo"), "menudo starts locked");
            Assert.IsFalse(gm.IsUnlocked("pinakbet"), "pinakbet starts locked");
            Assert.AreEqual(2, gm.Trays.Values.Count(t => t.gameObject.activeInHierarchy), "only 2 trays on the counter");
            var market = gm.Test_MarketIngredientIds();
            Assert.IsFalse(market.Contains("tomato_sauce"), "menudo-only ingredients hidden at the market");
            Assert.IsFalse(market.Contains("gulay_pinakbet"), "pinakbet-only ingredients hidden at the market");

            gm.Data.money = 5000;
            Assert.IsTrue(gm.Test_UnlockRecipe("menudo"));
            Assert.IsTrue(gm.IsUnlocked("menudo"));
            Assert.AreEqual(4600, gm.Data.money, "menudo costs P400");
            Assert.AreEqual(3, gm.Trays.Values.Count(t => t.gameObject.activeInHierarchy), "menudo tray appears");
            Assert.IsTrue(gm.Test_MarketIngredientIds().Contains("tomato_sauce"));
            Assert.IsFalse(gm.Test_UnlockRecipe("menudo"), "can't buy the same recipe twice");

            var saved = JsonUtility.FromJson<SaveData>(File.ReadAllText(gm.Test_SavePath));
            Assert.IsTrue(saved.unlockedRecipes.Contains("menudo"), "unlock is saved");

            gm.Data.money = 100;
            Assert.IsFalse(gm.Test_UnlockRecipe("pinakbet"), "can't afford pinakbet with P100");
            yield return null;
        }

        // ---------------------------------------------------------------- 12. Suki loan (no softlock)
        [UnityTest]
        public IEnumerator T17_SukiLoan_WhenBroke_RepaidFromSales()
        {
            gm.Test_ClearPantry();
            gm.Data.money = 50; // can't afford pork (P120)
            gm.Test_StartDay();
            Assert.AreEqual(GameDatabase.SukiLoanAmount, gm.Data.loan, "broke player gets a suki loan");
            Assert.AreEqual(50 + GameDatabase.SukiLoanAmount, gm.Data.money);
            Assert.GreaterOrEqual(gm.Data.money, gm.CheapestBatchCost(), "loan is enough to cook at least one batch");

            gm.Data.money = 0;
            gm.Test_StartDay();
            Assert.AreEqual(GameDatabase.SukiLoanAmount, gm.Data.money, "still broke: the suki tops up again (never stuck)");
            Assert.AreEqual(2 * GameDatabase.SukiLoanAmount, gm.Data.loan);

            gm.Test_GoToStall();
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            gm.Data.money = 300;
            gm.Test_SetDayEarnings(300);
            gm.Test_CloseDay();
            Assert.AreEqual(2 * GameDatabase.SukiLoanAmount - 150, gm.Data.loan, "half of today's sales repay the loan");
            Assert.AreEqual(150, gm.Data.money);
            yield return null;
        }

        [UnityTest]
        public IEnumerator T38_Lender56_BorrowHulogLateFeePayoff()
        {
            gm.Data.loan = 0; gm.Data.lenderOwed = 0;
            gm.Data.money = 100;
            gm.Test_StartDay();
            gm.Test_GoToStall();
            Assert.IsFalse(gm.BorrowFromLender(GameDatabase.LenderLimit(gm.Data.day) + 500), "over the limit is refused");
            Assert.IsTrue(gm.BorrowFromLender(1000));
            Assert.AreEqual(1200, gm.Data.lenderOwed, "5-6: borrow 1000, owe 1200");
            Assert.AreEqual(120, gm.Data.lenderDaily);
            Assert.IsFalse(gm.BorrowFromLender(500), "one 5-6 loan at a time");
            int money = gm.Data.money;

            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            gm.Test_SetDayEarnings(0);
            gm.Test_CloseDay();
            Assert.AreEqual(1200, gm.Data.lenderOwed, "borrowed today: no hulog until tomorrow");
            Assert.AreEqual(money, gm.Data.money);

            gm.Data.day++;   // the next day: the first hulog
            gm.Test_StartDay(); gm.Test_GoToStall(); gm.Test_OpenStall(); gm.Spawner.Spawning = false;
            money = gm.Data.money; gm.Test_SetDayEarnings(0);
            gm.Test_CloseDay();
            Assert.AreEqual(1080, gm.Data.lenderOwed, "closing collects the daily hulog");
            Assert.AreEqual(money - 120, gm.Data.money);

            gm.Data.day++;
            gm.Data.money = 50;   // can't cover the next hulog
            gm.Test_StartDay(); gm.Test_GoToStall(); gm.Test_OpenStall(); gm.Spawner.Spawning = false;
            gm.Data.money = 50; gm.Test_SetDayEarnings(0);
            gm.Test_CloseDay();
            Assert.AreEqual(1080 - 50 + GameDatabase.LenderLateFee, gm.Data.lenderOwed, "short payment: pay what you can + late fee");
            Assert.AreEqual(0, gm.Data.money);

            gm.Data.money = 5000;
            gm.PayLenderNow(gm.Data.lenderOwed);
            Assert.AreEqual(0, gm.Data.lenderOwed);
            Assert.AreEqual(0, gm.Data.lenderDaily);
            yield return null;
        }

        [UnityTest]
        public IEnumerator T18_Cleanup_PlatesThenWipe_FreesWholeTable()
        {
            gm.Test_GoToStall();
            gm.Builder.LitterChance = 0f;
            var table = gm.Builder.Seats[0].table;
            Assert.AreEqual(3, table.seats.Count);
            gm.Builder.MarkDirty(table.seats[0]);
            gm.Builder.MarkDirty(table.seats[1]);
            Assert.AreEqual(3, gm.Builder.DiningTasks, "2 plates + 1 table to wipe");
            float rep = gm.Data.reputation;

            gm.WipeTable(table);
            Assert.IsTrue(table.stained, "can't wipe while plates are on the table");

            gm.CleanSeat(table.seats[0]);
            Assert.IsTrue(table.seats[1].dirty, "plates are cleared one at a time");
            gm.CleanSeat(table.seats[1]);
            Assert.IsFalse(table.seats[2].Free, "untouched seat is blocked until the table is wiped");
            gm.WipeTable(table);
            Assert.IsTrue(table.seats.All(s => s.Free), "all 3 seats free after wiping");
            Assert.AreEqual(0, gm.Builder.DiningTasks);
            Assert.AreEqual(rep + 0.04f, gm.Data.reputation, 0.001f, "+0.01 per plate, +0.02 wipe");
            yield return null;
        }

        [UnityTest]
        public IEnumerator T22_FloorSpills_SweepOrLoseRepAtClosing()
        {
            gm.Test_GoToStall();
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            gm.Builder.LitterChance = 1f;
            var seat = gm.Builder.Seats[0];
            gm.Builder.MarkDirty(seat);
            Assert.AreEqual(1, gm.Builder.LitterCount, "a spill appears on the floor");

            float rep = gm.Data.reputation;
            gm.Builder.LitterItems[0].GetComponent<Tappable>().Tap();
            Assert.AreEqual(0, gm.Builder.LitterCount, "tapping sweeps it");
            Assert.AreEqual(rep + 0.02f, gm.Data.reputation, 0.001f);

            gm.Builder.SpawnLitter(new Vector3(1f, 0.12f, -1f));
            gm.Builder.SpawnLitter(new Vector3(-1f, 0.12f, -1f));
            rep = gm.Data.reputation;
            gm.Test_CloseDay();
            Assert.AreEqual(rep - 0.10f, gm.Data.reputation, 0.001f, "-0.05 rep per spill left at closing");
            Assert.AreEqual(0, gm.Builder.LitterCount, "stall is reset for tomorrow");
            yield return null;
        }

        [UnityTest]
        public IEnumerator T19_BackButton_PausesGame_AndAppSwitchMidDayPauses()
        {
            gm.Test_SetQuitPrompt(true);
            Assert.AreEqual(0f, Time.timeScale, "timers frozen while quit box is open");
            gm.Test_SetQuitPrompt(false);
            Assert.AreEqual(1f, Time.timeScale);

            gm.Test_GoToStall();
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            bool wasOn = GameManager.AutoPauseOnAppSwitch;
            GameManager.AutoPauseOnAppSwitch = false;
            gm.Test_AppPause(true);
            Assert.IsFalse(gm.Test_QuitPromptOpen, "auto-pause off: switching apps keeps playing");
            GameManager.AutoPauseOnAppSwitch = true;
            gm.Test_AppPause(true);
            GameManager.AutoPauseOnAppSwitch = wasOn;
            Assert.IsTrue(gm.Test_QuitPromptOpen, "auto-pause on: switching apps mid-service opens the pause box");
            Assert.AreEqual(0f, Time.timeScale);
            gm.Test_SetQuitPrompt(false);
            yield return null;
        }

        [UnityTest]
        public IEnumerator T20_Sounds_LoadAndPlayOnEvents()
        {
            Assert.GreaterOrEqual(Sfx.ClipCount, 17, "all sound effects found in Resources/CarinderiaAudio");
            bool wasMuted = Sfx.Muted;
            Sfx.Muted = true; // keep the test run quiet; requests are still recorded
            gm.Data.money = 1000;
            Assert.IsTrue(gm.Test_Buy("baboy"));
            Assert.AreEqual("buy", Sfx.LastRequested);
            gm.Data.money = 0;
            Assert.IsFalse(gm.Test_Buy("baboy"));
            Assert.AreEqual("wrong", Sfx.LastRequested, "not enough money plays the wrong sound");
            Sfx.Muted = wasMuted;
            yield return null;
        }

        [UnityTest]
        public IEnumerator T21_Zoom_KitchenAndCounter_ThenBackAtDayEnd()
        {
            gm.Test_GoToStall();
            float overview = gm.Cam.orthographicSize;

            gm.Rig.SetView(CameraView.Kitchen);
            yield return WaitFor(() => gm.Rig.Settled, 5f, "camera to zoom into the kitchen");
            Assert.Less(gm.Cam.orthographicSize, overview * 0.7f, "kitchen close-up is zoomed in");
            // the kitchen focus sits on the camera's line of sight (close-ups are perspective now, any distance back)
            var camRay = new Ray(gm.Cam.transform.position, gm.Cam.transform.forward);
            float off = Vector3.Cross(camRay.direction, gm.Builder.KitchenFocus - camRay.origin).magnitude;
            Assert.Less(off, 0.5f, "camera is aimed at the kitchen");
            Assert.IsFalse(gm.Cam.orthographic, "close-ups use the 3D (perspective) lens");

            gm.Rig.SetView(CameraView.Counter);
            yield return WaitFor(() => gm.Rig.Settled, 5f, "camera to zoom to the counter");
            Assert.Less(gm.Cam.orthographicSize, overview * 0.7f);

            // Middle of the stall (between kitchen and counter) is the dining area.
            gm.Rig.SetView(CameraView.Overview);            // Zoom out button
            gm.Rig.ZoomToward(new Vector3(0f, 0f, -0.3f));   // from the whole-stall view
            Assert.AreEqual(CameraView.Dining, gm.Rig.View);
            yield return WaitFor(() => gm.Rig.Settled, 5f, "camera to zoom to the dining tables");
            Assert.Less(gm.Cam.orthographicSize, overview * 0.7f);

            // From the whole stall, tapping an empty spot on the kitchen side zooms there.
            // Zoomed in, empty taps do nothing; only the Zoom out button goes back.
            gm.Rig.SetView(CameraView.Overview);
            gm.Rig.ZoomToward(new Vector3(0f, 0f, 3f));
            Assert.AreEqual(CameraView.Kitchen, gm.Rig.View);
            gm.Rig.ZoomToward(new Vector3(0f, 0f, -3.5f));
            Assert.AreEqual(CameraView.Kitchen, gm.Rig.View, "empty taps while zoomed in don't move the camera");
            gm.Rig.SetView(CameraView.Overview);   // Zoom out button

            gm.Rig.SetView(CameraView.Counter);
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            gm.Test_CloseDay();
            Assert.AreEqual(CameraView.Overview, gm.Rig.View, "day end returns to the whole-stall view");
        }

        [UnityTest]
        public IEnumerator T23_MustZoomIn_ToInteract()
        {
            gm.Test_GoToStall();
            Vector3 stove = gm.Burners[0].transform.position;
            Vector3 tray = gm.Trays["adobo"].transform.position;
            Vector3 table = gm.Builder.Tables[0].center;

            gm.Rig.SetView(CameraView.Overview, true);
            Assert.IsFalse(gm.Rig.CanInteract(stove), "can't cook from the whole-stall view");
            Assert.AreEqual(CameraView.Kitchen, gm.Rig.AreaOf(stove));
            Assert.AreEqual(CameraView.Counter, gm.Rig.AreaOf(tray));
            Assert.AreEqual(CameraView.Dining, gm.Rig.AreaOf(table));
            var bodega = new Vector3((gm.Builder.StorageMinX + gm.Builder.StorageMaxX) / 2f, 0f, (gm.Builder.StorageMinZ + gm.Builder.StorageMaxZ) / 2f);
            Assert.AreEqual(CameraView.Storage, gm.Rig.AreaOf(bodega));
            Assert.AreEqual(CameraView.Counter, gm.Rig.AreaOf(new Vector3(-2.5f, 0f, -3.9f)), "customers in line are at the counter");

            gm.Rig.SetView(CameraView.Kitchen, true);
            Assert.IsTrue(gm.Rig.CanInteract(stove), "zoomed into the kitchen: can cook");
            Assert.IsFalse(gm.Rig.CanInteract(tray), "but can't serve from the kitchen");
            yield return null;
        }

        [UnityTest]
        public IEnumerator T24_RiceOnCounter_SharesRicePotCups()
        {
            gm.Test_GoToStall();
            var bowl = gm.Builder.RiceCounter;
            Assert.IsNotNull(bowl, "rice bowl on the counter");
            Assert.AreEqual(CameraView.Counter, gm.Rig.AreaOf(bowl.transform.position), "it sits in the counter area");

            gm.AddPantry(GameDatabase.RiceIngredientId, 1);
            gm.RicePot.GetComponent<Tappable>().Tap();          // cook 1 kilo
            Time.timeScale = 10f;
            yield return WaitFor(() => gm.RicePot.Cups > 0, 10f, "rice to cook");
            Time.timeScale = 1f;
            int cups = gm.RicePot.Cups;
            bowl.GetComponent<Tappable>().Tap();
            Assert.AreEqual(GameDatabase.RiceId, gm.SelectedItem, "tapping the counter rice selects rice");
            Assert.AreEqual(cups, gm.RicePot.Cups, "selecting doesn't use a cup; serving does");
        }

        [UnityTest]
        public IEnumerator T25_OrderBubble_OnlyAtCounterView()
        {
            gm.Test_GoToStall();
            gm.Test_OpenStall();
            Customer c = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), false, x => c = x);
            gm.Rig.SetView(CameraView.Overview, true);
            Assert.IsFalse(c.OrderVisible, "order hidden in the whole-stall view");
            gm.Rig.SetView(CameraView.Kitchen, true);
            Assert.IsFalse(c.OrderVisible, "order hidden in the kitchen");
            gm.Rig.SetView(CameraView.Counter, true);
            Assert.IsTrue(c.OrderVisible, "order shown when zoomed into the counter");
        }

        [UnityTest]
        public IEnumerator T26_Delivery_DuringTheDay_BoxArrivesInKitchen()
        {
            Assert.AreEqual(Phase.Prep, gm.CurrentPhase);
            gm.OpenOrderScreen();
            Assert.AreEqual(Modal.Order, gm.ActiveModal);
            gm.AddMissingToCart(GameDatabase.GetRecipe("adobo"));
            Assert.AreEqual(175, gm.CartTotal, "adobo ingredients for 1 batch");
            Assert.AreEqual(1000, gm.Data.money, "nothing paid until the order is placed");

            Assert.IsTrue(gm.PlaceOrder());
            Assert.AreEqual(1000 - 175 - GameManager.DeliveryFee, gm.Data.money, "ingredients + delivery fee");
            Assert.AreEqual(Modal.None, gm.ActiveModal);
            Assert.AreEqual(0, gm.BatchesPossible(GameDatabase.GetRecipe("adobo")), "not in the pantry yet");
            Assert.AreEqual(1, gm.PendingOf("baboy"), "pork is on the way");

            Time.timeScale = 10f;
            yield return WaitFor(() => gm.Builder.DeliveryBoxes.Count == 1, 10f, "delivery box to arrive");
            Time.timeScale = 1f;
            var box = gm.Builder.DeliveryBoxes[0];
            Assert.AreEqual(CameraView.Storage, gm.Rig.AreaOf(box.transform.position), "box is in the bodega");

            box.GetComponent<Tappable>().Tap();
            Assert.AreEqual(1, gm.BatchesPossible(GameDatabase.GetRecipe("adobo")), "unpacked into the pantry");
            Assert.AreEqual(0, gm.Builder.DeliveryBoxes.Count);
            Assert.AreEqual(0, gm.PendingOf("baboy"));

            // Can order in the middle of lunch too; anything not unpacked by closing goes to the pantry.
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            gm.OpenOrderScreen();
            gm.AddToCart(GameDatabase.GetIngredient("toyo"));
            Assert.IsTrue(gm.PlaceOrder());
            int toyo = gm.GetPantry("toyo");
            gm.Test_CloseDay();
            Assert.AreEqual(toyo + 1, gm.GetPantry("toyo"), "undelivered order received at closing");
        }

        [UnityTest]
        public IEnumerator T27_Delivery_OrderAfterClosing_ArrivesFreeNextMorning()
        {
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            gm.Test_CloseDay();
            gm.Test_FinishClosing();
            Assert.AreEqual(Phase.Upgrades, gm.CurrentPhase);

            int money = gm.Data.money;
            gm.OpenOrderScreen();
            gm.AddToCart(GameDatabase.GetIngredient("baboy"));   // perishable: would spoil if it came tonight
            Assert.IsTrue(gm.PlaceOrder());
            Assert.AreEqual(money - GameDatabase.GetIngredient("baboy").price, gm.Data.money, "no delivery fee for morning orders");
            Assert.AreEqual(1, gm.Data.morningDelivery.Count, "saved with the game");

            gm.Test_StartDay();
            Assert.AreEqual(Phase.Prep, gm.CurrentPhase);
            Assert.AreEqual(1, gm.Builder.DeliveryBoxes.Count, "box waiting in the kitchen in the morning");
            Assert.AreEqual(0, gm.Data.morningDelivery.Count);
            int pork = gm.GetPantry("baboy");
            gm.Builder.DeliveryBoxes[0].GetComponent<Tappable>().Tap();
            Assert.AreEqual(pork + 1, gm.GetPantry("baboy"), "fresh pork, not spoiled");
            yield return null;
        }

        [UnityTest]
        public IEnumerator T28_DeliveryRider_RidesIn_DropsBox_RidesAway()
        {
            gm.OpenOrderScreen();
            gm.AddToCart(GameDatabase.GetIngredient("toyo"));
            Assert.IsTrue(gm.PlaceOrder());
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<DeliveryRun>(FindObjectsSortMode.None).Length, "rider not sent yet");

            Time.timeScale = 10f;
            yield return WaitFor(() => UnityEngine.Object.FindObjectsByType<DeliveryRun>(FindObjectsSortMode.None).Length == 1, 10f, "rider to set off");
            var run = UnityEngine.Object.FindObjectsByType<DeliveryRun>(FindObjectsSortMode.None)[0];
            Assert.AreEqual(0, gm.Builder.DeliveryBoxes.Count, "box only appears when the rider puts it down");
            yield return WaitFor(() => run.Dropped, 10f, "rider to carry the box into the bodega");
            Assert.AreEqual(1, gm.Builder.DeliveryBoxes.Count);
            yield return WaitFor(() => run == null, 10f, "rider to ride away");
            Time.timeScale = 1f;

            // A rider still on the way at closing is sent home and the order goes to the pantry.
            gm.OpenOrderScreen();
            gm.AddToCart(GameDatabase.GetIngredient("suka"));
            Assert.IsTrue(gm.PlaceOrder());
            Time.timeScale = 10f;
            yield return WaitFor(() => UnityEngine.Object.FindObjectsByType<DeliveryRun>(FindObjectsSortMode.None).Length == 1, 10f, "second rider to set off");
            Time.timeScale = 1f;
            int suka = gm.GetPantry("suka");
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            gm.Test_CloseDay();
            yield return null;
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<DeliveryRun>(FindObjectsSortMode.None).Length, "rider removed at closing");
            Assert.AreEqual(suka + 1, gm.GetPantry("suka"));
        }

        [UnityTest]
        public IEnumerator T29_Customers_LineUp_WhenCounterIsFull()
        {
            gm.Test_GoToStall();
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            int slots = gm.Spawner.SlotCount;
            Assert.AreEqual(1, slots, "one customer served at a time by default");
            var atCounter = new List<Customer>();
            for (int i = 0; i < slots; i++) atCounter.Add(gm.Spawner.Test_Spawn(Order(("adobo", 1))));
            var first = gm.Spawner.Test_Spawn(Order(("adobo", 1)));
            var second = gm.Spawner.Test_Spawn(Order(("sinigang", 1)));
            Assert.IsTrue(first.InQueue && second.InQueue, "counter full: new customers line up");
            Assert.AreEqual(2, gm.Spawner.QueueCount);

            Time.timeScale = 5f;
            yield return WaitFor(() => first.State == CustomerState.Queued && second.State == CustomerState.Queued, 10f, "customers to reach the line");
            // "Further down the line" = further from the serving spot (works for the sideways cashier line too).
            var spot = new Vector3(gm.Builder.CustomerSlotX, 0f, gm.Builder.CustomerSlotZ);
            float Dist(Customer c) { var p = c.transform.position; p.y = 0f; return Vector3.Distance(p, spot); }
            Assert.Greater(Dist(second), Dist(first), "second is further down the line than the first");
            Assert.Less(first.transform.position.z, gm.Builder.CustomerSlotZ - 0.3f, "line is behind the counter spots");

            // A counter customer leaves: the front of the line steps up, the next moves forward.
            float secondDist = Dist(second);
            atCounter[0].Leave(true);
            yield return WaitFor(() => first.State == CustomerState.Waiting, 10f, "front of the line to reach the counter");
            Assert.IsFalse(first.InQueue);
            Assert.AreEqual(1, gm.Spawner.QueueCount);
            yield return WaitFor(() => second.State == CustomerState.Queued && Dist(second) < secondDist - 0.5f, 10f, "line to move up");
            Time.timeScale = 1f;

            // Line has a limit; past it, people just walk by.
            for (int i = 0; i < CustomerSpawner.MaxQueue + 2; i++) gm.Spawner.Test_Spawn(Order(("adobo", 1)));
            Assert.AreEqual(CustomerSpawner.MaxQueue, gm.Spawner.QueueCount);
        }

        [UnityTest]
        public IEnumerator T30_UpgradesButton_OnlyWhileClosed()
        {
            Assert.AreEqual(Phase.Prep, gm.CurrentPhase);
            gm.OpenUpgradesScreen();
            Assert.AreEqual(Modal.Upgrades, gm.ActiveModal, "upgrades open during prep (stall not open yet)");
            gm.Data.money = 5000;
            Assert.IsTrue(gm.Test_BuyThirdBurner());
            Assert.IsTrue(gm.Burners[2].gameObject.activeInHierarchy, "3rd burner appears right away");
            gm.ActiveModal = Modal.None;

            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            gm.OpenUpgradesScreen();
            Assert.AreEqual(Modal.None, gm.ActiveModal, "no upgrades while the stall is open");
            yield return null;
        }

        [UnityTest]
        public IEnumerator T31_Staff_EachDoesTheirOneJob_AndGetsPaid()
        {
            gm.Data.money = 5000;
            Assert.IsTrue(gm.HireStaff(StaffRole.Cleaner));
            Assert.IsTrue(gm.HireStaff(StaffRole.Stocker));
            Assert.IsTrue(gm.HireStaff(StaffRole.Cook));
            Assert.AreEqual(5000 - GameDatabase.CleanerHire - GameDatabase.StockerHire - GameDatabase.CookHire, gm.Data.money);
            Assert.IsFalse(gm.HireStaff(StaffRole.Cleaner), "can't hire the same job twice");
            Assert.IsNotNull(gm.Builder.GetStaff(StaffRole.Cleaner), "staff appear in the stall");

            // Cleaner: plate -> wipe -> spill, all without the player.
            gm.Builder.LitterChance = 1f;
            var seat = gm.Builder.Seats[0];
            gm.Builder.ServePlate(seat);          // a customer ate here...
            gm.Builder.MarkDirty(seat);           // ...and left: plate + crumbs + spill
            Assert.AreEqual(3, gm.Builder.DiningTasks);
            // Stocker: a box waiting in the bodega.
            int toyo = gm.GetPantry("toyo");
            gm.Builder.SpawnDeliveryBox(new Dictionary<string, int> { { "toyo", 2 } });
            // Rice cook: empty pot + bigas in the pantry.
            gm.AddPantry(GameDatabase.RiceIngredientId, 1);

            Time.timeScale = 10f;
            yield return WaitFor(() => gm.Builder.DiningTasks == 0, 10f, "cleaner to clear the plate, wipe the table and sweep");
            yield return WaitFor(() => gm.Builder.DeliveryBoxes.Count == 0, 10f, "stocker to unpack the box");
            yield return WaitFor(() => gm.RicePot.IsCooking || gm.RicePot.Cups > 0, 10f, "rice cook to start the pot");
            Time.timeScale = 1f;
            Assert.AreEqual(toyo + 2, gm.GetPantry("toyo"));

            int money = gm.Data.money;
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            gm.Test_CloseDay();
            Assert.AreEqual(money - gm.DailyWages, gm.Data.money, "wages paid at closing");
            Assert.AreEqual(GameDatabase.CleanerWage + GameDatabase.StockerWage + GameDatabase.CookWage, gm.DailyWages);
        }

        // ---------------------------------------------------------------- 13. Full day (soak)
        [UnityTest]
        public IEnumerator T34_Cashier_LineFormsBesideTheDisplayCase()
        {
            gm.Test_GoToStall();
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            var first = gm.Spawner.Test_Spawn(Order(("adobo", 1)));
            var second = gm.Spawner.Test_Spawn(Order(("adobo", 1)));
            Time.timeScale = 5f;
            yield return WaitFor(() => first.State == CustomerState.Waiting, 10f, "first customer to reach the cashier");
            yield return new WaitForSeconds(3f);     // second one settles into the line
            Time.timeScale = 1f;
            Assert.Less(first.transform.position.x, gm.Builder.CustomerSlotX - 0.5f, "food stand spot is in front of the trays, left of the cashier");
            Assert.Greater(first.transform.position.x, gm.Builder.CustomerSlotX - 2.5f, "but still at the display case");
            Assert.Less(second.transform.position.x, first.transform.position.x - 0.5f, "the line runs sideways along the display case");
            Assert.Greater(Vector3.Dot(second.transform.forward, Vector3.forward), 0.9f, "people in line face the food");
            Assert.Less(second.transform.position.z, first.transform.position.z, "second customer waits behind the first");
            Assert.AreEqual(CameraView.Counter, gm.Rig.AreaOf(gm.Builder.CashierSpot), "cashier is part of the counter area");
        }

        /// <summary>Not part of the normal run: select it in the Test Runner to look at the day summary
        /// screen for 20 s (uses the test save, so your real game is untouched).</summary>
        [UnityTest, Explicit]
        public IEnumerator Z_Preview_DaySummary()
        {
            gm.Test_GoToStall();
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            gm.Trays["adobo"].Add(3, 2);          // some leftovers so the sell / give away row shows
            gm.Test_CloseDay();
            yield return new WaitForSecondsRealtime(20f);
        }

        /// <summary>Not part of the normal run (menu "Kain Na/Preview Store Extension"): builds both halves of the
        /// store extension on the test save and writes screenshots of the overview, kitchen and dining views to
        /// TestResults/ext_*.png. Your real game is untouched.</summary>
        /// <summary>Not part of the normal run (menu "Kain Na/Preview Renovation"): extension + renovation on the
        /// test save, screenshots to TestResults/reno_*.png.</summary>
        [UnityTest, Explicit]
        public IEnumerator Z_Preview_Renovation()
        {
            gm.Test_GoToStall();
            gm.Data.money = 30000;
            gm.Data.reputation = 4.5f;
            gm.Data.hasSignage = true;
            gm.Test_BuyThirdBurner();
            gm.Test_BuyExtraTable();
            gm.Test_BuyKitchenExt();
            gm.Test_BuyDiningExt();
            gm.Test_BuyRenovation();
            gm.SetStoreName("Kainan ni Aling Nena");
            gm.ActiveModal = Modal.None;
            Directory.CreateDirectory("TestResults");
            foreach (var v in new[] { CameraView.Overview, CameraView.Kitchen, CameraView.Dining })
            {
                gm.Rig.SetView(v, true);
                yield return new WaitForSecondsRealtime(1.5f);
                ScreenCapture.CaptureScreenshot("TestResults/reno_" + v.ToString().ToLower() + ".png");
                yield return new WaitForSecondsRealtime(0.5f);
            }
            gm.Rig.SetView(CameraView.Overview, true);
            gm.Test_OpenStoreName();
            yield return new WaitForSecondsRealtime(1f);
            ScreenCapture.CaptureScreenshot("TestResults/reno_rename.png");
            yield return new WaitForSecondsRealtime(0.5f);
        }

        /// <summary>Not part of the normal run (menu "Kain Na/Preview Restaurant"): the restaurant with a waiter and
        /// diners at their tables, screenshots to TestResults/resto_*.png.</summary>
        [UnityTest, Explicit]
        public IEnumerator Z_Preview_Restaurant()
        {
            gm.Test_GoToStall();
            MakeRestaurant();
            gm.HireStaff(StaffRole.Waiter);
            gm.Data.money = 80000;
            gm.Test_BuyThirdBurner(); gm.Test_BuyKitchenExt(); gm.Test_BuyFan();   // the annex stove moves into the kitchen
            gm.EndTutorial();   // no guide card over the screenshots
            gm.Data.money = 200000;
            Assert.IsTrue(gm.Test_BuyBigBuilding(), "dining hall can be bought");
            Assert.IsTrue(gm.Test_BuySecondFloor(), "2nd floor can be bought");
            foreach (var r in GameDatabase.Recipes) gm.Test_UnlockRecipe(r.id);   // the whole menu, to see the full counter
            gm.ActiveModal = Modal.None;
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            foreach (var t in gm.Trays.Values) t.Clear();
            gm.Trays["sinigang"].Add(1, 3);
            gm.Trays["lechonkawali"].Add(6, 3);
            gm.Trays["karekare"].Add(6, 3);
            gm.Trays["menudo"].Add(6, 3);
            for (int i = 0; i < 4; i++) gm.Spawner.Test_SpawnAtTable(Order(("adobo", 1)));
            gm.Spawner.Test_SpawnAtTable(Order(("sinigang", 1)));
            gm.Builder.PreferUpstairs = true;   // a few in the function room
            for (int i = 0; i < 3; i++) gm.Spawner.Test_SpawnAtTable(Order(("menudo", 1)));
            gm.Builder.PreferUpstairs = false;
            Time.timeScale = 4f;
            yield return new WaitForSecondsRealtime(4f);
            Time.timeScale = 1f;
            Directory.CreateDirectory("TestResults");
            foreach (var v in new[] { CameraView.Overview, CameraView.Dining, CameraView.Counter, CameraView.Kitchen, CameraView.Hall, CameraView.Upstairs })
            {
                gm.Rig.SetView(v, true);
                yield return new WaitForSecondsRealtime(1.2f);
                ScreenCapture.CaptureScreenshot("TestResults/resto_" + v.ToString().ToLower() + ".png");
                yield return new WaitForSecondsRealtime(0.5f);
            }
        }

        /// <summary>Not part of the normal run (menu "Kain Na/Play Test: Full Counter"): a hands-on session on the TEST
        /// save. Every dish unlocked and stocked, rice cooked, drinks in, the guide skipped, starting in the counter
        /// view with customers coming. Play for up to 10 minutes; stop Play mode to end. Your real save is untouched.</summary>
        [UnityTest, Explicit]
        public IEnumerator Z_Play_FullCounter()
        {
            GameManager.PayImmediately = false;   // the real flow: food stand, then the cashier
            GameManager.SoldOutSwaps = true;
            gm.Test_GoToStall();
            MakeRestaurant();                     // premium dishes need the restaurant
            gm.Data.money = 80000;
            foreach (var r in GameDatabase.Recipes) gm.Test_UnlockRecipe(r.id);
            gm.EndTutorial();
            gm.ActiveModal = Modal.None;
            gm.ReceiveIngredient(GameDatabase.SoftdrinksId, 2);
            gm.ReceiveIngredient(GameDatabase.GulamanId, 2);
            gm.AddPantry(GameDatabase.RiceIngredientId, 3);
            gm.RicePot.GetComponent<Tappable>().Tap();   // cook a kilo of rice
            Time.timeScale = 10f;
            yield return WaitFor(() => gm.RicePot.Cups > 0, 20f, "rice to cook");
            Time.timeScale = 1f;
            foreach (var t in gm.Trays.Values) if (!t.Recipe.merienda) t.Add(8, 3);   // lunch dishes (snacks come out at 3 PM)
            gm.Test_OpenStall();
            gm.Rig.SetView(CameraView.Counter, true);
            gm.Toast("TEST SAVE - full counter. Tap a tray, then a customer. Stop Play to end.");
            yield return new WaitForSecondsRealtime(600f);
        }

        /// <summary>Not part of the normal run (menu "Kain Na/Play Test: Full Restaurant"): a hands-on session on the
        /// TEST save with every store upgrade - restaurant, kitchen and dining extensions, the dining hall and the
        /// 2nd-floor function room - the whole staff (waiter, cleaner, cashier, server, head cook), every dish stocked. Starts zoomed out with diners
        /// coming. Play for up to 20 minutes; stop Play mode to end. Your real save is untouched.</summary>
        [UnityTest, Explicit]
        public IEnumerator Z_Play_FullRestaurant()
        {
            GameManager.PayImmediately = false;
            GameManager.SoldOutSwaps = true;
            gm.Test_GoToStall();
            MakeRestaurant();
            gm.Data.money = 300000;
            gm.Test_BuyThirdBurner(); gm.Test_BuyKitchenExt(); gm.Test_BuyFan();
            Assert.IsTrue(gm.Test_BuyBigBuilding(), "dining hall");
            Assert.IsTrue(gm.Test_BuySecondFloor(), "2nd floor");
            foreach (var p in new[] { "barangay", "business", "dti", "sanitary", "fire" })   // what the counter staff need first
                if (!gm.Data.permits.Contains(p)) gm.Data.permits.Add(p);
            gm.Data.totalServed = Mathf.Max(gm.Data.totalServed, 200);
            foreach (var role in new[] { StaffRole.Waiter, StaffRole.Cleaner, StaffRole.Cashier, StaffRole.Server, StaffRole.HeadCook, StaffRole.Cook, StaffRole.Stocker })
                Assert.IsTrue(gm.HireStaff(role), "hire " + role);   // the whole staff: you only manage
            foreach (var r in GameDatabase.Recipes) gm.Test_UnlockRecipe(r.id);
            gm.EndTutorial();
            gm.ActiveModal = Modal.None;
            gm.Data.money = 50000;
            gm.ReceiveIngredient(GameDatabase.SoftdrinksId, 3);
            gm.ReceiveIngredient(GameDatabase.GulamanId, 3);
            gm.AddPantry(GameDatabase.RiceIngredientId, 4);
            gm.RicePot.GetComponent<Tappable>().Tap();
            Time.timeScale = 10f;
            yield return WaitFor(() => gm.RicePot.Cups > 0, 20f, "rice to cook");
            Time.timeScale = 1f;
            foreach (var t in gm.Trays.Values) if (!t.Recipe.merienda) t.Add(12, 3);
            gm.Test_OpenStall();
            gm.Rig.SetView(CameraView.Overview, true);
            gm.Toast("TEST SAVE - full restaurant. Tap Dining again for the Hall, then 2F. Stop Play to end.");
            yield return new WaitForSecondsRealtime(1200f);
        }

        [UnityTest, Explicit]
        public IEnumerator Z_Preview_Extension()
        {
            gm.Test_GoToStall();
            gm.Data.money = 20000;
            gm.Test_BuyThirdBurner();
            gm.Test_BuyExtraTable();
            gm.Test_BuyKitchenExt();
            gm.Test_BuyDiningExt();
            gm.ActiveModal = Modal.None;
            Directory.CreateDirectory("TestResults");
            foreach (var v in new[] { CameraView.Overview, CameraView.Kitchen, CameraView.Dining })
            {
                gm.Rig.SetView(v, true);
                yield return new WaitForSecondsRealtime(1.5f);
                ScreenCapture.CaptureScreenshot("TestResults/ext_" + v.ToString().ToLower() + ".png");
                yield return new WaitForSecondsRealtime(0.5f);
            }
        }

        [UnityTest]
        public IEnumerator T35_Music_LoopsAndCanBeTurnedOff()
        {
            Assert.IsTrue(Music.HasClip, "background music clip loads");
            bool was = Music.Off;
            Music.Off = false;
            yield return null;
            Assert.IsTrue(Music.Playing, "music plays");
            Music.Off = true;
            Assert.IsFalse(Music.Playing, "music stops when turned off");
            Music.Off = was;
        }

        [UnityTest]
        public IEnumerator T36_CashDrawer_TapCoinsAndBillsForChange()
        {
            var drawer = gm.Builder.Drawer;
            Assert.IsNotNull(drawer, "cashier has a cash drawer");
            Assert.AreEqual(8, drawer.Slots.Count, "coins 1/5/10/20 and bills 50/100/200/500");

            gm.Test_GoToStall();
            yield return CookToTray("adobo");
            gm.Test_OpenStall();
            Customer c = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), false, x => c = x);
            gm.Select("adobo");
            gm.ServeSelectedTo(c);
            Assert.AreEqual(Modal.Payment, gm.ActiveModal);
            Assert.AreEqual(CameraView.Cashier, gm.Rig.View, "paying zooms in on the cash drawer");

            gm.Payment.Test_SetPaid(100);                       // P50 adobo -> P50 change
            gm.Payment.TakeFromDrawer(20);
            gm.Payment.TakeFromDrawer(20);
            gm.Payment.TakeFromDrawer(10);
            Assert.AreEqual(3, drawer.ShownCount, "the change shows on the tray in front of the customer");
            gm.Payment.Test_GiveCurrent();
            Assert.AreEqual(Modal.None, gm.ActiveModal, "correct change closes the payment");
            Assert.AreEqual(0, drawer.ShownCount, "tray is cleared");
            Assert.AreEqual(CameraView.Counter, gm.Rig.View, "back to the counter view");
            yield return null;
        }

        [UnityTest]
        public IEnumerator T37_Labels_OnlyForTheAreaYouAreIn()
        {
            gm.Test_GoToStall();
            Vector3 stove = gm.Burners[0].transform.position;
            Vector3 table = gm.Builder.Tables[0].center;
            Vector3 tray = gm.Trays["adobo"].transform.position;

            gm.Rig.SetView(CameraView.Overview, true);
            Assert.IsTrue(gm.Test_LabelInView(stove) && gm.Test_LabelInView(table) && gm.Test_LabelInView(tray), "zoomed out: every chip shows");
            gm.Rig.SetView(CameraView.Dining, true);
            Assert.IsTrue(gm.Test_LabelInView(table));
            Assert.IsFalse(gm.Test_LabelInView(stove), "no stove labels in the dining view");
            Assert.IsFalse(gm.Test_LabelInView(tray), "no tray labels in the dining view");
            gm.Rig.SetView(CameraView.Kitchen, true);
            Assert.IsTrue(gm.Test_LabelInView(stove));
            Assert.IsFalse(gm.Test_LabelInView(table), "no table labels in the kitchen view");
            gm.Rig.SetView(CameraView.Counter, true);
            Assert.IsTrue(gm.Test_LabelInView(tray));
            Assert.IsFalse(gm.Test_LabelInView(stove), "no stove labels in the counter view");
            yield return null;
        }

        [UnityTest]
        public IEnumerator T39_Customers_NewClips_IdleVariety_FloatingPay()
        {
            foreach (var n in new[] { "Hop", "Sad", "IdleLook", "IdlePhone", "IdleTap", "Impatient", "IdleStretch", "Place", "Wipe", "Full", "Eat", "Carry" })
                Assert.IsTrue(CharacterAnimator.ClipsFor("Customer_Tita").ContainsKey(n), "clip " + n);

            gm.Test_GoToStall();
            yield return CookToTray("adobo");
            gm.Test_OpenStall();
            Customer c = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), true, x => c = x);
            yield return null;
            Assert.IsTrue(c.CurrentClip.StartsWith("Idle"), "waiting customers play an idle: " + c.CurrentClip);
            c.Test_SetPatience(0.1f * c.MaxPatience);
            yield return null;
            Assert.AreEqual("Impatient", c.CurrentClip, "low patience: foot tapping");
            c.Test_SetPatience(c.MaxPatience);

            gm.Select("adobo");
            gm.ServeSelectedTo(c);
            yield return null;
            Assert.AreEqual("Place", c.CurrentClip, "paying: reaches over the counter");
            int floaters = gm.FloaterCount;
            gm.Payment.Test_SetPaid(50);
            gm.Payment.Test_GiveCurrent();
            Assert.Greater(gm.FloaterCount, floaters, "+P pops up over the customer");
            yield return null;
            if (c != null && c.State == CustomerState.GoingToSeat)
                Assert.IsTrue(c.IsCarrying, "dine-in customers carry their tray to the table");
        }

        [UnityTest]
        public IEnumerator T40_Lender_Decor_Ambient_Daylight()
        {
            // decorations show when bought and add Cozy
            gm.Data.decorPlants = gm.Data.decorTv = gm.Data.decorLights = false;
            gm.Builder.ApplyUpgrades(gm.Data);
            Assert.IsFalse(gm.Builder.DecorShown("plants"));
            gm.Data.decorPlants = true; gm.Data.decorLights = true;
            gm.Builder.ApplyUpgrades(gm.Data);
            Assert.IsTrue(gm.Builder.DecorShown("plants") && gm.Builder.DecorShown("lights"));
            Assert.AreEqual(2, gm.Data.Cozy);

            // street life spawns in prep and clears at closing
            gm.Test_GoToStall();
            gm.Ambient.SpawnWalker();
            gm.Ambient.SpawnVehicle();
            yield return null;
            Assert.GreaterOrEqual(gm.Ambient.Count, 2);
            gm.Test_OpenStall(); gm.Spawner.Spawning = false;
            gm.Test_CloseDay();
            yield return null;
            Assert.AreEqual(0, gm.Ambient.Count, "no street life behind the day summary");

            // closing = dusk with the lamps on
            for (int i = 0; i < 60 && !gm.Daylight.LampsOn; i++) yield return new WaitForSeconds(0.1f);
            Assert.IsTrue(gm.Daylight.LampsOn, "lamps switch on at closing");
        }

        [UnityTest]
        public IEnumerator T41_DailyGoal_And_Regulars()
        {
            gm.Data.day = 5;
            gm.Test_StartDay();
            Assert.Greater(gm.GoalTarget, 0);
            Assert.IsFalse(string.IsNullOrEmpty(gm.GoalText));
            gm.Test_GoToStall(); gm.Test_OpenStall(); gm.Spawner.Spawning = false;
            gm.Test_ForceGoalDone();
            int before = gm.Data.money;
            gm.Test_SetDayEarnings(0);
            gm.Test_CloseDay();
            Assert.IsTrue(gm.GoalRewarded);
            Assert.GreaterOrEqual(gm.Data.money, before + gm.GoalReward - gm.Data.lenderDaily - 1, "goal reward paid at closing");

            // a returning regular says "the usual" and pays a bonus when you remember it
            gm.Test_FinishClosing();
            gm.Test_StartDay(); gm.Test_GoToStall();
            yield return CookToTray("adobo");
            gm.Test_OpenStall();
            Customer c = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), false, x => c = x);
            c.MakeRegular("nena", "Aling Nena", true);
            Assert.IsTrue(c.HidesOrder);
            int visits = gm.RegularVisits("nena");
            gm.Select("adobo"); gm.ServeSelectedTo(c);
            int m = gm.Data.money;
            gm.Payment.Test_SetPaid(50);
            gm.Payment.Test_GiveCurrent();
            Assert.AreEqual(visits + 1, gm.RegularVisits("nena"));
            Assert.GreaterOrEqual(gm.Data.money - m, 50 + GameManager.RegularBonus, "regular bonus tip");
            yield return null;
        }

        [UnityTest]
        public IEnumerator T42_Lender_KuyaRajRidesInToCollect()
        {
            gm.Data.lenderOwed = 0;
            gm.Data.money = 2000;
            gm.Test_StartDay();
            gm.Test_GoToStall();
            Assert.IsTrue(gm.BorrowFromLender(500));
            gm.Data.lenderSinceDay = gm.Data.day - 1;   // as if borrowed yesterday: today's closing has a hulog
            int owed = gm.Data.lenderOwed;
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            gm.Spawner.ClearAll();
            gm.Test_EndLunch();
            float t = 0f;
            while (!gm.CollectorVisiting && t < 3f) { t += Time.deltaTime; yield return null; }
            Assert.IsTrue(gm.CollectorVisiting, "the 5-6 collector rides in at the end of lunch");
            Assert.AreEqual(Phase.Service, gm.CurrentPhase, "the stall waits for him before closing");
            Time.timeScale = 4f;
            t = 0f;
            while (gm.CurrentPhase != Phase.Closing && t < 30f) { t += Time.unscaledDeltaTime; yield return null; }
            Time.timeScale = 1f;
            Assert.AreEqual(Phase.Closing, gm.CurrentPhase, "day summary opens after he leaves");
            Assert.AreEqual(owed - gm.Data.lenderDaily, gm.Data.lenderOwed, "he collected exactly one hulog");
            Assert.IsFalse(gm.CollectorVisiting);
        }

        [UnityTest]
        public IEnumerator T43_Tutorial_GuidesFirstDay_SkipAndReplay()
        {
            Assert.IsTrue(gm.TutorialActive, "a fresh game starts the guide");
            Assert.AreEqual(0, gm.TutorialIndex, "welcome card first");
            gm.NextTutorialStep();
            while (gm.TutorialIndex < 2 || gm.Test_TutorialOnRiceReminder) gm.NextTutorialStep();   // past the "order ingredients" step (shown on a new game)
            int before = gm.TutorialIndex;
            Assert.GreaterOrEqual(before, 2, "next: zoom into the kitchen");
            gm.Test_GoToStall();
            gm.Rig.SetView(CameraView.Kitchen, true);
            yield return null;
            yield return null;
            Assert.Greater(gm.TutorialIndex, before, "zooming into the kitchen completes that step");
            gm.EndTutorial();
            Assert.IsFalse(gm.TutorialActive);
            Assert.IsTrue(gm.Data.tutorialDone);
            gm.Test_StartDay();
            Assert.IsFalse(gm.TutorialActive, "does not come back once done");
            gm.StartTutorial();
            Assert.IsTrue(gm.TutorialActive, "replay from Settings");
            gm.EndTutorial();
        }

        [UnityTest]
        public IEnumerator T44_QuickAdd_SharedIngredients_EachDishGetsItsOwn()
        {
            gm.Test_GoToStall();
            gm.Data.money = 5000;
            gm.Test_ClearPantry();
            gm.OpenOrderScreen();
            gm.AddMissingToCart(GameDatabase.GetRecipe("adobo"));
            gm.AddMissingToCart(GameDatabase.GetRecipe("sinigang"));
            Assert.AreEqual(2, gm.CartOf("baboy"), "adobo and sinigang both need a pot of pork");
            gm.AddMissingToCart(GameDatabase.GetRecipe("adobo"));
            Assert.AreEqual(3, gm.CartOf("baboy"), "a second adobo batch adds another");
            Assert.AreEqual(2, gm.CartOf("toyo"));
            Assert.AreEqual(1, gm.CartOf("sampalok"));
            gm.ActiveModal = Modal.None;
            yield return null;
        }

        [UnityTest]
        public IEnumerator T45_FoodStandThenCashierLine()
        {
            GameManager.PayImmediately = false;
            gm.Test_GoToStall();
            yield return CookToTray("adobo");
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            Customer a = null, b = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), false, x => a = x);
            Assert.Less(a.transform.position.x, gm.Builder.CustomerSlotX - 0.5f, "orders at the food stand, not at the cashier");

            gm.Select("adobo"); gm.ServeSelectedTo(a);
            Assert.AreEqual(Modal.None, gm.ActiveModal, "no payment at the food stand");
            Assert.AreEqual(CustomerState.ToPay, a.State, "walks to the cashier line");
            gm.TapCustomer(a);
            Assert.AreEqual(Modal.None, gm.ActiveModal, "can't pay before reaching the cashier");
            yield return WaitFor(() => a.AtCashier, 8f, "customer to reach the cashier");
            Assert.AreEqual(gm.Builder.CustomerSlotX, a.transform.position.x, 0.05f, "pays at the cashier");

            // a second customer: food stand is free again; after their food they wait behind the first payer
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), false, x => b = x);
            gm.Select("adobo"); gm.ServeSelectedTo(b);
            Assert.AreEqual(2, gm.Spawner.PayLineCount);
            Assert.AreEqual(a, gm.Spawner.PayFront);

            gm.TapCustomer(a);
            Assert.AreEqual(Modal.Payment, gm.ActiveModal, "tap the customer at the cashier to pay");
            gm.Payment.Test_SetPaid(50);
            gm.Payment.Test_GiveCurrent();
            yield return null;
            Assert.AreEqual(b, gm.Spawner.PayFront, "next payer moves up");
            yield return WaitFor(() => b.AtCashier, 8f, "second customer to step up to the cashier");
            GameManager.PayImmediately = true;
        }

        [UnityTest]
        public IEnumerator T46_MainMenu_ShowsFirst_ContinueStartsTheDay()
        {
            // a fresh GameManager with the title screen on
            UnityEngine.Object.Destroy(gm.gameObject);
            yield return null;
            GameManager.ShowMainMenuOnStart = true;
            gm = new GameObject("GameManager").AddComponent<GameManager>();
            yield return null;
            yield return null;
            Assert.IsTrue(gm.InMainMenu, "title screen first");
            Assert.AreEqual(Phase.Palengke, gm.CurrentPhase, "nothing running behind the menu");
            Assert.AreEqual(0, gm.Spawner.ActiveCount);
            gm.Test_ContinueFromMenu();
            Assert.IsFalse(gm.InMainMenu);
            Assert.AreEqual(Phase.Prep, gm.CurrentPhase, "Continue starts the day");
            GameManager.ShowMainMenuOnStart = false;
            Assert.IsNotNull(Resources.Load<Texture2D>("CarinderiaUI/menu_logo"), "menu logo loads");
        }

        [UnityTest]
        public IEnumerator T47_SoldOut_OrdersOnlyWhatsLeft_AndSwapsWhenItRunsOut()
        {
            gm.Test_GoToStall();
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            foreach (var t in gm.Trays.Values) t.Clear();
            Assert.IsNull(gm.Spawner.Test_GenerateOrder(), "nothing cooked: nobody orders");

            gm.Trays["adobo"].Add(2, 3);
            for (int i = 0; i < 20; i++)
            {
                var o = gm.Spawner.Test_GenerateOrder();
                Assert.IsNotNull(o);
                foreach (var kv in o)
                    if (kv.Key != GameDatabase.RiceId) Assert.AreEqual("adobo", kv.Key, "only orders what's on the trays");
                if (gm.StockOf(GameDatabase.RiceId) <= 0) Assert.IsFalse(o.ContainsKey(GameDatabase.RiceId), "no rice cooked: no rice ordered");
            }

            // a waiting customer whose dish runs out switches to what's left
            gm.Trays["sinigang"].Add(3, 3);
            Customer c = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), false, x => c = x);
            GameManager.SoldOutSwaps = true;
            gm.Trays["adobo"].Clear();
            yield return new WaitForSeconds(0.7f);
            Assert.IsFalse(c.Needs("adobo"), "drops the sold-out dish");
            Assert.IsTrue(c.Needs("sinigang"), "switches to a dish that's left");

            // nothing left at all: they leave without costing reputation
            float rep = gm.Data.reputation;
            gm.Trays["sinigang"].Clear();
            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(CustomerState.Leaving, c.State, "nothing to sell: they leave");
            Assert.AreEqual(rep, gm.Data.reputation, 0.001f, "no reputation loss for a sold-out leave");
            GameManager.SoldOutSwaps = false;
        }

        [UnityTest]
        public IEnumerator T48_Order_RiceIsFirstInTheList()
        {
            Assert.AreEqual(GameDatabase.RiceIngredientId, gm.Test_MarketIngredientIds()[0], "rice (bigas) heads the order list");
            // ingredients card: what one pot still needs
            gm.Test_ClearPantry();
            var adobo = GameDatabase.GetRecipe("adobo");
            var miss = gm.MissingForOnePot(adobo);
            Assert.AreEqual(adobo.ingredients.Count, miss.Count, "empty pantry: everything is missing");
            foreach (var kv in adobo.ingredients) gm.AddPantry(kv.Key, kv.Value);
            Assert.AreEqual(0, gm.MissingForOnePot(adobo).Count, "one pot's worth: nothing missing");
            yield return null;
        }

        [UnityTest]
        public IEnumerator T49_DineIn_ExtraTableAndExtras()
        {
            gm.Test_GoToStall();
            int open = gm.Builder.OpenSeatCount;
            gm.Data.money += 900;
            Assert.IsTrue(gm.Test_BuyExtraTable(), "extra table can be bought");
            Assert.AreEqual(open + 3, gm.Builder.OpenSeatCount, "3 more seats");

            gm.Test_OpenStall();
            foreach (var t in gm.Trays.Values) t.Clear();
            Assert.IsNull(gm.PickDinerExtra(), "nothing to offer: no extra request");
            gm.Trays["adobo"].Add(2, 3);
            Assert.AreEqual("adobo", gm.PickDinerExtra(), "offers what's on the trays");
            yield return null;
        }

        [UnityTest]
        public IEnumerator T50_Drinks_CaseBecomesBottles_AndServes()
        {
            gm.Test_GoToStall();
            Assert.IsNotNull(gm.Builder.Drinks, "drinks station on the counter");
            int before = gm.GetPantry(GameDatabase.SoftdrinksId);
            gm.ReceiveIngredient(GameDatabase.SoftdrinksId, 1);
            Assert.AreEqual(before + 12, gm.GetPantry(GameDatabase.SoftdrinksId), "one case = 12 bottles");
            Assert.IsTrue(gm.Test_MarketIngredientIds().Contains(GameDatabase.GulamanId), "drinks are always in the Order list");

            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            Customer c = null;
            yield return SpawnWaitingCustomer(Order((GameDatabase.SoftdrinksId, 1)), false, x => c = x);
            gm.Select(GameDatabase.SoftdrinksId);
            gm.ServeSelectedTo(c);
            Assert.IsTrue(c.OrderComplete, "drink served");
            Assert.AreEqual(before + 11, gm.GetPantry(GameDatabase.SoftdrinksId), "one bottle used");
            Assert.AreEqual(GameDatabase.SoftdrinksPrice, c.Total);
        }

        [UnityTest]
        public IEnumerator T51_Merienda_OpensAfterLunch_AndOrdersSnacks()
        {
            gm.Test_GoToStall();
            gm.Data.money += 1000;
            Assert.IsTrue(gm.Test_UnlockRecipe("bananacue"));
            gm.Test_OpenStall();
            Assert.IsTrue(gm.MeriendaToday, "a merienda snack unlocked: 3-5 PM rush today");
            Assert.AreEqual(GameManager.ServiceSeconds + GameManager.MeriendaSeconds, gm.ServiceTimeLeft, 0.5f);
            Assert.IsFalse(gm.IsMerienda, "starts with lunch");
            gm.Spawner.Spawning = false;
            foreach (var t in gm.Trays.Values) t.Clear();
            gm.Trays["adobo"].Add(3, 3);
            gm.Trays["bananacue"].Add(4, 3);
            for (int i = 0; i < 10; i++)
            {
                var o = gm.Spawner.Test_GenerateOrder();
                Assert.IsFalse(o.ContainsKey("bananacue"), "no snacks at lunch");
            }
            gm.Test_SkipToMerienda();
            Assert.IsTrue(gm.IsMerienda, "after 3 PM it's merienda");
            for (int i = 0; i < 10; i++)
            {
                var o = gm.Spawner.Test_GenerateOrder();
                if (o == null) continue;
                Assert.IsFalse(o.ContainsKey("adobo") || o.ContainsKey(GameDatabase.RiceId), "merienda: snacks and drinks only");
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator T52_Events_PaydayAndFiesta()
        {
            Assert.AreEqual(DayEvent.Fiesta, GameManager.EventFor(7));
            Assert.AreEqual(DayEvent.Payday, GameManager.EventFor(15));
            Assert.AreEqual(DayEvent.None, GameManager.EventFor(3));
            gm.Data.day = 6;
            StringAssert.Contains(Lang.English ? "Fiesta" : "Pista", gm.TomorrowEventText(), "closing screen warns about tomorrow");
            gm.Test_StartDayAt(7);
            Assert.AreEqual(DayEvent.Fiesta, gm.TodayEvent);
            Assert.IsTrue(gm.Builder.FiestaShown, "banderitas up on fiesta day");
            Assert.Greater(gm.EventCrowd, 1f);
            gm.Test_StartDayAt(8);
            Assert.IsFalse(gm.Builder.FiestaShown, "and down again the next day");
            yield return null;
        }

        [UnityTest]
        public IEnumerator T53_Decorate_BuyPlaceMoveSell()
        {
            gm.Test_GoToStall();
            gm.EnterDecorMode();
            Assert.IsTrue(gm.DecorMode, "decorate mode opens in prep");
            int money = gm.Data.money, cozy = gm.Data.Cozy;
            Assert.IsTrue(gm.Test_BuyDecor("plant"));
            Assert.IsTrue(gm.Test_BuyDecor("parol"));
            Assert.AreEqual(2, gm.Data.decor.Count);
            Assert.AreEqual(money - 80 - 220, gm.Data.money, "paid for both");
            Assert.AreEqual(cozy + 1, gm.Data.Cozy, "2 pieces = Cozy +1");
            var a = gm.Data.decor[0]; var b = gm.Data.decor[1];
            Assert.IsFalse(a.zone == b.zone && a.ix == b.ix && a.iz == b.iz, "they don't share a spot");
            Assert.IsNotNull(gm.Test_DecorObject(1), "parol built in the world");
            gm.ExitDecorMode();
            Assert.IsFalse(gm.DecorMode);
            gm.RebuildDecor();
            Assert.AreEqual(2, gm.Data.decor.Count, "kept after rebuilding (save/load)");
            yield return null;
        }

        [UnityTest]
        public IEnumerator T55_Extension_KitchenAddsBurners4And5()
        {
            gm.Test_GoToStall();
            if (!gm.Builder.HasAnnexSite) Assert.Ignore("store extension needs the Blender-model layout");
            gm.Data.money = 20000;
            Assert.IsFalse(gm.Test_BuyKitchenExt(), "locked until the 3rd burner is bought");
            Assert.AreEqual(20000, gm.Data.money, "nothing charged while locked");
            Assert.IsTrue(gm.Test_BuyThirdBurner());
            Assert.AreEqual(5, gm.Burners.Count, "burners 4 and 5 are built (hidden)");
            Assert.IsFalse(gm.Burners[3].gameObject.activeInHierarchy, "4th burner hidden until the extension is bought");
            float halfBefore = gm.Builder.KitchenHalfWidth;
            Assert.IsTrue(gm.Test_BuyKitchenExt(), "kitchen extension can be bought");
            Assert.AreEqual(20000 - 1500 - GameManager.KitchenExtCost, gm.Data.money);
            Assert.IsTrue(gm.Burners[3].gameObject.activeInHierarchy && gm.Burners[4].gameObject.activeInHierarchy, "burners 4 and 5 appear");
            Assert.Greater(gm.Builder.KitchenHalfWidth, halfBefore, "kitchen close-up widens to show the annex");
            Assert.AreEqual(CameraView.Kitchen, gm.Rig.AreaOf(gm.Burners[4].transform.position), "annex stove counts as kitchen");
            Assert.IsTrue(gm.Builder.Seats.Where(s => s.annex).All(s => s.locked), "dining annex still closed");

            // cook in the annex
            var b = gm.Burners[4];
            b.StartCooking(GameDatabase.GetRecipe("adobo"), 3);
            Assert.AreNotEqual(BurnerState.Empty, b.State, "the 5th burner cooks");
            yield return null;
        }

        [UnityTest]
        public IEnumerator T56_Extension_DiningAddsSeatsAndDinersWalkIn()
        {
            gm.Test_GoToStall();
            if (!gm.Builder.HasAnnexSite) Assert.Ignore("store extension needs the Blender-model layout");
            gm.Data.money = 20000;
            Assert.IsFalse(gm.Test_BuyDiningExt(), "locked until the extra table is bought");
            Assert.IsTrue(gm.Test_BuyExtraTable());
            int open = gm.Builder.OpenSeatCount;
            Assert.IsTrue(gm.Test_BuyDiningExt(), "dining extension can be bought");
            Assert.AreEqual(open + 6, gm.Builder.OpenSeatCount, "6 more seats");
            Assert.Greater(gm.Builder.DiningHalfWidth, 3.2f, "dining close-up widens");

            // a diner headed for an annex seat walks in through the annex front, not the main dining door
            var seat = gm.Builder.Seats.First(s => s.annex);
            Assert.AreEqual(CameraView.Dining, gm.Rig.AreaOf(seat.position), "annex tables are part of the dining area");
            var path = gm.Builder.PathToSeat(new Vector3(3.3f, 0f, -4.4f), seat);
            Assert.IsTrue(path.All(p => p.x > -0.5f), "never walks over to the left-side dining door");
            Assert.AreEqual(seat.position, path[path.Count - 1]);

            // staff detour around the stall's right wall to reach it
            var legs = gm.Builder.StaffRoute(new Vector3(0f, 0.12f, -1f), seat.position);
            Assert.AreEqual(4, legs.Count, "through the doorway");
            Assert.IsTrue(legs.All(p => p.z > -2f), "no longer walks round the front of the wall");
            Assert.AreEqual(0, gm.Builder.StaffRoute(new Vector3(0f, 0.12f, -1f), new Vector3(1f, 0.12f, 0f)).Count, "no detour inside the stall");
            yield return null;
        }

        [UnityTest]
        public IEnumerator T57_Renovation_NeedsStarsAndExtension_RaisesPrices()
        {
            gm.Test_GoToStall();
            if (!gm.Builder.HasAnnexSite) Assert.Ignore("renovation needs the Blender-model layout");
            gm.Data.money = 30000;
            int adobo = GameDatabase.ItemPrice("adobo");
            int cozy = gm.Data.Cozy;
            gm.Data.reputation = 4.5f;
            Assert.IsFalse(gm.Test_BuyRenovation(), "locked without an extension");
            gm.Test_BuyThirdBurner();
            gm.Test_BuyKitchenExt();
            gm.Data.reputation = 3.5f;
            Assert.IsFalse(gm.Test_BuyRenovation(), "locked below 4 stars");
            gm.Data.reputation = 4.5f;
            int before = gm.Data.money;
            Assert.IsTrue(gm.Test_BuyRenovation(), "renovation can be bought");
            Assert.AreEqual(before - GameManager.RenovationCost, gm.Data.money);
            Assert.IsTrue(gm.Data.renovated);
            Assert.IsTrue(gm.Builder.RenovationShown, "new floor, panels and signboard shown");
            Assert.AreEqual(60, GameDatabase.ItemPrice("adobo"), "adobo P50 -> P60");
            Assert.Greater(GameDatabase.ItemPrice("adobo"), adobo);
            Assert.AreEqual(0, GameDatabase.ItemPrice("sinigang") % 5, "dish prices stay on round 5s");
            Assert.AreEqual(cozy + 2, gm.Data.Cozy, "Cozy +2");
            Assert.IsFalse(gm.Test_BuyRenovation(), "only once");

            // a customer's bill uses the new prices
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            var c = gm.Spawner.Test_Spawn(Order(("adobo", 2), (GameDatabase.RiceId, 2)));
            Assert.AreEqual(2 * 60 + 2 * GameDatabase.ItemPrice(GameDatabase.RiceId), c.Total);
            Assert.AreEqual(14, GameDatabase.ItemPrice(GameDatabase.RiceId), "rice P12 -> P14");
            yield return null;
        }

        [UnityTest]
        public IEnumerator T58_Signboard_PlayerNamesTheStore()
        {
            gm.Test_GoToStall();
            if (!gm.Builder.HasAnnexSite) Assert.Ignore("signboard needs the Blender-model layout");
            Assert.AreEqual(SaveData.DefaultStoreName, gm.Data.StoreName, "default name");
            gm.Data.money = 30000;
            gm.Data.reputation = 4.5f;
            gm.Test_BuyThirdBurner();
            gm.Test_BuyKitchenExt();
            Assert.IsTrue(gm.Test_BuyRenovation());
            Assert.AreEqual(SaveData.DefaultStoreName, gm.Builder.SignName, "board shows the default name");

            gm.SetStoreName("  kainan   ni aling  nena! ");
            Assert.AreEqual("KAINAN NI ALING NENA", gm.Data.storeName, "upper case, single spaces, 20 letters max");
            Assert.AreEqual("KAINAN NI ALING NENA", gm.Builder.SignName, "board repainted");
            gm.SetStoreName("Lutong <Bahay> #1");
            Assert.AreEqual("LUTONG BAHAY 1", gm.Data.StoreName, "odd symbols dropped");
            gm.SetStoreName("Niño's");
            Assert.AreEqual("NIÑO'S", gm.Data.StoreName, "Filipino letters and apostrophes kept");

            gm.Builder.SetSignName("SOMETHING ELSE");
            gm.Builder.ApplyUpgrades(gm.Data);     // what loading the game does
            Assert.AreEqual("NIÑO'S", gm.Builder.SignName, "the saved name is painted back on");

            gm.SetStoreName("   ");
            Assert.AreEqual("", gm.Data.storeName, "blank goes back to the default");
            Assert.AreEqual(SaveData.DefaultStoreName, gm.Builder.SignName);
            yield return null;
        }

        /// <summary>Buys everything the restaurant needs on the test save, then the restaurant itself.</summary>
        void MakeRestaurant()
        {
            gm.Data.money = 60000;
            gm.Data.reputation = 4.8f;
            Assert.IsFalse(gm.Test_BuyRestaurant(), "locked until renovated with the dining extension");
            gm.Test_BuyExtraTable();
            gm.Test_BuyDiningExt();
            gm.Test_BuyRenovation();
            gm.Data.reputation = 4.2f;
            Assert.IsFalse(gm.Test_BuyRestaurant(), "locked below 4.5 stars");
            gm.Data.reputation = 4.8f;
            Assert.IsTrue(gm.Test_BuyRestaurant(), "restaurant can be bought");
        }

        [UnityTest]
        public IEnumerator T59_Restaurant_TakeOrderServePayAtTable()
        {
            gm.Test_GoToStall();
            if (!gm.Builder.HasAnnexSite) Assert.Ignore("restaurant needs the Blender-model layout");
            MakeRestaurant();
            Assert.IsTrue(gm.Builder.RestaurantShown);
            Assert.AreEqual(5, gm.Builder.TableclothCount, "tablecloths on all 5 tables in use");
            Assert.IsTrue(gm.Builder.RestaurantLookShown, "the restaurant makeover: wood floor, awning, lit sign, lamps");

            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            foreach (var t in gm.Trays.Values) t.Clear();
            gm.Trays["adobo"].Add(3, 3);
            var c = gm.Spawner.Test_SpawnAtTable(Order(("adobo", 1)));
            Assert.IsNotNull(c, "a free table");
            Assert.IsTrue(c.TableService);
            Assert.AreEqual(2, gm.FreeServings("adobo"), "their adobo is set aside while they wait");
            Time.timeScale = 5f;
            yield return WaitFor(() => c.State == CustomerState.AtTable, 20f, "diner to sit at the table");
            Time.timeScale = 1f;
            Assert.IsFalse(c.OrderTaken);
            gm.TapTableDiner(c);
            Assert.IsTrue(c.OrderTaken, "first tap takes the order");

            gm.Trays["adobo"].Clear();
            Assert.IsFalse(gm.CanServeTable(c));
            gm.TapTableDiner(c);
            Assert.AreEqual(CustomerState.AtTable, c.State, "can't serve what isn't on the tray");

            gm.Trays["adobo"].Add(3, 3);
            int money = gm.Data.money;
            gm.TapTable(c.TableSeat.table);
            Assert.AreEqual(CustomerState.Eating, c.State, "the table's Serve button brings the food");
            Assert.AreEqual(2, gm.Trays["adobo"].Servings, "taken from the tray");
            var seat = c.TableSeat;

            Time.timeScale = 5f;
            yield return WaitFor(() => c == null || c.State == CustomerState.Leaving, 30f, "diner to finish eating");
            Time.timeScale = 1f;
            Assert.GreaterOrEqual(gm.Data.money, money + 60, "paid the P60 adobo at the table (plus tip)");
            Assert.IsTrue(seat.dirty, "leaves a plate to clear");
        }

        [UnityTest]
        public IEnumerator T60_Restaurant_WaiterServesTables()
        {
            gm.Test_GoToStall();
            if (!gm.Builder.HasAnnexSite) Assert.Ignore("restaurant needs the Blender-model layout");
            gm.Data.money = 60000;
            Assert.IsFalse(gm.HireStaff(StaffRole.Waiter), "waiter only once you're a restaurant");
            MakeRestaurant();
            Assert.IsTrue(gm.HireStaff(StaffRole.Waiter));
            var waiter = gm.Builder.GetStaff(StaffRole.Waiter);
            Assert.IsNotNull(waiter, "waiter appears");
            if (gm.Builder.UsingModels)
            {
                Assert.IsTrue(ModelLibrary.Has("Staff_Waiter"), "the waiter has a model of their own");
                Assert.IsTrue(waiter.GetComponentsInChildren<Transform>(true).Any(t => t.name.StartsWith("Eyes_")), "with swappable eyes");
            }
            Assert.Greater(gm.DailyWages, 0);

            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            foreach (var t in gm.Trays.Values) t.Clear();
            gm.Trays["adobo"].Add(3, 3);
            var c = gm.Spawner.Test_SpawnAtTable(Order(("adobo", 1)));
            Assert.IsNotNull(c);
            Time.timeScale = 5f;
            yield return WaitFor(() => c.State == CustomerState.Eating, 40f, "waiter to take the order and bring the food");
            Time.timeScale = 1f;
            Assert.IsTrue(c.OrderTaken);
            Assert.AreEqual(2, gm.Trays["adobo"].Servings);
        }

        [UnityTest]
        public IEnumerator T61_PremiumDishes_RestaurantOnly()
        {
            gm.Test_GoToStall();
            if (!gm.Builder.HasAnnexSite) Assert.Ignore("restaurant needs the Blender-model layout");
            gm.Data.money = 80000;
            Assert.IsFalse(gm.Test_UnlockRecipe("lechonkawali"), "premium dishes need the restaurant");
            Assert.IsFalse(gm.IsUnlocked("karekare"));
            MakeRestaurant();
            gm.Data.money = 80000;
            Assert.IsTrue(gm.Test_UnlockRecipe("lechonkawali"));
            Assert.IsTrue(gm.Test_UnlockRecipe("karekare"));
            Assert.IsTrue(gm.Trays["lechonkawali"].gameObject.activeInHierarchy, "lechon kawali tray on the counter");
            Assert.IsTrue(gm.Trays["karekare"].gameObject.activeInHierarchy, "kare-kare tray on the counter");
            Assert.AreEqual(100, GameDatabase.ItemPrice("lechonkawali"), "P85 -> P100 with the renovation");
            Assert.AreEqual(115, GameDatabase.ItemPrice("karekare"), "P95 -> P115 with the renovation");
            foreach (var id in new[] { "liempo", "lechon_sauce", "buntot", "mani", "gulay_karekare" })
            {
                Assert.IsTrue(gm.Test_MarketIngredientIds().Contains(id), id + " can be ordered");
                Assert.IsNotNull(UiKit.IngredientPic(id), "picture for " + id);
            }

            // cook a pot and sell it
            foreach (var kv in GameDatabase.GetRecipe("karekare").ingredients) gm.AddPantry(kv.Key, kv.Value);
            Assert.AreEqual(1, gm.BatchesPossible(GameDatabase.GetRecipe("karekare")));
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            gm.Trays["karekare"].Add(6, 3);
            var c = gm.Spawner.Test_Spawn(Order(("karekare", 1)));
            Assert.AreEqual(115, c.Total);
            yield return null;
        }

        [UnityTest]
        public IEnumerator T62_Counter_OnlyWhatsForSaleNow()
        {
            gm.Test_GoToStall();
            gm.Data.money = 5000;
            Assert.IsTrue(gm.Test_UnlockRecipe("bananacue"));
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsFalse(gm.Trays["bananacue"].gameObject.activeInHierarchy, "empty merienda tray stays off the counter at lunch");
            gm.Trays["bananacue"].Add(4, 3);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsTrue(gm.Trays["bananacue"].gameObject.activeInHierarchy, "comes out once there's food on it");

            // a full counter: trays never overlap
            gm.Data.money = 20000;
            foreach (var r in GameDatabase.Recipes) if (!r.premium) gm.Test_UnlockRecipe(r.id);
            foreach (var t in gm.Trays.Values) t.Add(4, 3);
            yield return new WaitForSecondsRealtime(0.8f);   // re-lay + the food-landing pop
            var shown = gm.Trays.Values.Where(t => t.gameObject.activeInHierarchy).OrderBy(t => t.transform.position.x).ToList();
            Assert.AreEqual(6, shown.Count, "4 ulam + 2 snacks with food");
            var all = shown.Select(t => t.transform).ToList();
            all.Add(gm.Builder.RiceCounter.transform);
            if (gm.Builder.Drinks != null) all.Add(gm.Builder.Drinks.transform);
            if (gm.Builder.Gulaman != null) all.Add(gm.Builder.Gulaman.transform);
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                {
                    float dx = Mathf.Abs(all[i].position.x - all[j].position.x), dz = Mathf.Abs(all[i].position.z - all[j].position.z);
                    Assert.IsTrue(dx >= 0.95f * all[i].localScale.x || dz >= 0.5f, all[i].name + " and " + all[j].name + " don't overlap (two tiers)");
                }
            // Nothing on the counter between the vendor and the customer ordering
            float orderX = gm.Builder.CustomerSlotX - 1.6f;
            foreach (var t in all) Assert.Less(t.position.x, orderX - 0.5f, t.name + " leaves the ordering spot clear");
            Assert.IsTrue(all.Any(t => t.position.z < gm.Builder.RiceCounter.transform.position.z - 0.3f || t.position.z > gm.Builder.RiceCounter.transform.position.z + 0.3f), "two rows");
        }

        [UnityTest]
        public IEnumerator T54_StaffLook_ColoursAndEyes()
        {
            gm.Data.money += 1000;
            gm.Test_GoToStall();
            Assert.IsTrue(gm.HireStaff(StaffRole.Cook));
            yield return null;
            var look = StaffLook.Get(gm.Data, StaffRole.Cook);
            look.eyes = "dot";
            look.shirt = 5;
            gm.Builder.ApplyStaffLook(StaffRole.Cook, look);
            var w = gm.Builder.GetStaff(StaffRole.Cook);
            var eyes = w.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Eyes_")).ToList();
            if (eyes.Count == 0) Assert.Ignore("staff models without swappable eyes");
            var dot = eyes.FirstOrDefault(t => StaffLook.BaseName(t.name) == "Eyes_dot");
            Assert.IsNotNull(dot, "eye meshes: " + string.Join(", ", eyes.Select(t => t.name)));
            Assert.IsTrue(dot.gameObject.activeSelf, "chosen eyes shown");
            Assert.AreEqual(1, eyes.Count(t => t.gameObject.activeSelf), "only one pair of eyes");
        }

        [UnityTest]
        public IEnumerator T33_UI_IconsAndFontsLoad()
        {
            foreach (var n in new[] { "back", "basket", "box", "broom", "check", "clock", "close", "coin", "minus", "mute",
                                      "pause", "plus", "pot", "sound", "staff", "star", "store", "table", "truck", "upgrade" })
                Assert.IsNotNull(UiKit.Icon(n), "icon " + n + " loads as a 2D texture");
            Assert.IsNotNull(UiKit.Bold, "Fredoka Bold font loads");
            foreach (var ing in GameDatabase.Ingredients)
                Assert.IsNotNull(UiKit.IngredientPic(ing.id), "picture for ingredient " + ing.id);
            yield return null;
        }

        [UnityTest]
        public IEnumerator T32_Characters_PlayRealAnimations()
        {
            if (CharacterAnimator.ClipsFor("Customer_Worker") == null || CharacterAnimator.ClipsFor("Customer_Worker").Count == 0)
                Assert.Ignore("rigged models not imported");
            var clips = CharacterAnimator.ClipsFor("Customer_Worker");
            foreach (var n in new[] { "Idle", "Walk", "Carry", "Sit", "Eat", "Cheer", "Work" })
                Assert.IsTrue(clips.ContainsKey(n), "clip " + n);

            gm.Test_GoToStall();
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            var c = gm.Spawner.Test_Spawn(Order(("adobo", 1)));
            Assert.IsNotNull(c.Anim, "customer model gets an animator");
            Assert.AreEqual("Walk", c.Anim.Current, "walks in");
            Time.timeScale = 5f;
            yield return WaitFor(() => c.State == CustomerState.Waiting, 10f, "customer to reach the counter");
            yield return null;
            Time.timeScale = 1f;
            StringAssert.StartsWith("Idle", c.Anim.Current, "stands idle at the counter (any idle variant)");
            c.Leave(true);
            yield return null;
            Assert.IsTrue(c.Anim.Current == "Cheer" || c.Anim.Current == "Hop", "happy customers cheer or hop: " + c.Anim.Current);
        }

        // ---------------------------------------------------------------- kids' guide, loan scene, text size
        [UnityTest]
        public IEnumerator T63_Guide_PicturesFirst_FrozenPatience_OrderPointers()
        {
            Assert.IsTrue(gm.TutorialActive);
            Assert.AreEqual(0, gm.TutorialIndex, "the picture card (Order, Cook, Serve, Get paid) comes first");
            GameManager.FreezePatienceInGuide = true;
            Assert.AreEqual(0f, GameManager.PatienceRate, "customers wait forever while the day-1 guide teaches");
            gm.Test_GoToStall();
            gm.Test_ClearPantry();
            gm.Data.money = 5000;
            gm.OpenOrderScreen();
            yield return null;
            Assert.AreEqual(0, gm.OrderGuideStage, "order screen: rice first");
            gm.AddToCart(GameDatabase.GetIngredient(GameDatabase.RiceIngredientId));
            Assert.AreEqual(1, gm.OrderGuideStage, "then a quick add");
            gm.AddMissingToCart(GameDatabase.GetRecipe("adobo"));
            Assert.AreEqual(2, gm.OrderGuideStage, "then place the order");
            gm.ActiveModal = Modal.None;
            gm.EndTutorial();
            Assert.AreEqual(1f, GameManager.PatienceRate, "normal patience once the guide is over");
            GameManager.FreezePatienceInGuide = false;
        }

        IEnumerator AdvanceStoryToChoices()
        {
            float t = 0f;
            Time.timeScale = 4f;
            while (!gm.StoryShowingChoices && t < 25f)
            {
                gm.StoryNext();
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.IsTrue(gm.StoryShowingChoices, "the scene reaches Mang Kanor's question");
        }

        [UnityTest]
        public IEnumerator T64_LoanScene_RajExplains_BorrowOrDecline()
        {
            GameManager.LoanScenes = true;
            gm.EndTutorial();
            // Broke morning: Mang Kanor rides in
            gm.Data.lenderOwed = 0;
            gm.Data.money = 0;
            gm.Test_ClearPantry();
            gm.Test_StartDayAt(4);
            Assert.IsTrue(gm.LoanSceneActive, "a broke morning starts the loan scene");
            Assert.AreEqual(Modal.Story, gm.ActiveModal);
            yield return AdvanceStoryToChoices();
            Assert.IsTrue(gm.RajAtCounter, "he walked up to the counter before talking");
            gm.StoryChoose(0);   // borrow the suggested amount
            Assert.Greater(gm.Data.lenderOwed, 0, "borrowed");
            Assert.Greater(gm.Data.money, 0, "money to buy ingredients");
            Assert.IsTrue(gm.StoryActive, "he says goodbye and reminds you about the hulog");
            gm.StoryNext(); gm.StoryNext();
            Assert.IsFalse(gm.StoryActive);
            Assert.IsFalse(gm.LoanSceneActive, "scene over: he rides off");

            // Broke again with no 5-6 loan, and saying no: the suki vendor still makes sure you can cook
            gm.Data.lenderOwed = 0; gm.Data.lenderDaily = 0;
            gm.Data.money = 0;
            gm.Test_ClearPantry();
            gm.Test_StartDayAt(5);
            Assert.IsFalse(gm.LoanSceneActive, "he introduces himself only once");

            gm.Data.lenderIntroSeen = false;   // as a player who hasn't met him yet
            gm.Data.money = 0;
            gm.Test_ClearPantry();
            int sukiBefore = gm.Data.loan;
            gm.Test_StartDayAt(5);
            Assert.IsTrue(gm.LoanSceneActive);
            yield return AdvanceStoryToChoices();
            gm.StoryChoose(2);   // no thanks
            gm.StoryNext();
            Assert.IsFalse(gm.StoryActive);
            Assert.Greater(gm.Data.loan, sukiBefore, "the suki vendor lends a little instead");

            // First tap on Loan with money: he explains first, then "Other amounts" opens the loan screen
            gm.Data.lenderIntroSeen = false;
            gm.Data.money = 3000;
            gm.Test_StartDayAt(6);
            Assert.IsFalse(gm.LoanSceneActive, "not broke: no scene on its own");
            gm.OpenLender();
            Assert.IsTrue(gm.LoanSceneActive, "first Loan tap: Mang Kanor explains 5-6");
            yield return AdvanceStoryToChoices();
            gm.StoryChoose(1);
            Assert.AreEqual(Modal.Lender, gm.ActiveModal, "other amounts: the loan screen");
            gm.ActiveModal = Modal.None;
            gm.OpenLender();
            Assert.AreEqual(Modal.Lender, gm.ActiveModal, "after that, Loan opens the screen straight away");
            gm.ActiveModal = Modal.None;
        }

        [UnityTest]
        public IEnumerator T65_TextSize_Setting_MakesUiBigger()
        {
            GameManager.UiSizeSetting = GameManager.UiSize.Auto;
            Assert.AreEqual(720f, GameManager.VirtualHeight, "Auto in the editor: Normal");
            GameManager.UiSizeSetting = GameManager.UiSize.Big;
            Assert.AreEqual(630f, GameManager.VirtualHeight);
            GameManager.UiSizeSetting = GameManager.UiSize.Bigger;
            Assert.AreEqual(560f, GameManager.VirtualHeight);
            yield return null;   // draws a frame at the biggest size without errors
            yield return null;
            GameManager.CycleUiSize();
            Assert.AreEqual(GameManager.UiSize.Auto, GameManager.UiSizeSetting, "the Settings button cycles back to Auto");
            PlayerPrefs.DeleteKey("ui_size");
            GameManager.ApplyUiSize();
            Assert.AreEqual(720f, GameManager.VirtualHeight);
        }

        /// <summary>Not part of the normal run (menu "Kain Na/Preview Kids Guide + Loan"): screenshots of the guide's
        /// picture card, the order-screen pointer, the stove spotlight and Mang Kanor's loan scene, at the Big text
        /// size phones use. TestResults/kids_*.png.</summary>
        [UnityTest, Explicit]
        public IEnumerator Z_Preview_KidsGuide_Loan()
        {
            GameManager.UiSizeSetting = GameManager.UiSize.Big;
            Directory.CreateDirectory("TestResults");

            // Full two-tier counter with a customer ordering
            gm.EndTutorial();
            gm.Test_GoToStall();
            gm.Data.money = 20000;
            foreach (var rec in GameDatabase.Recipes) if (!rec.premium) gm.Test_UnlockRecipe(rec.id);
            foreach (var tray in gm.Trays.Values) tray.Add(4, 3);

            // Every decoration, placed in the dining area (Blender models, tinted)
            gm.EnterDecorMode();
            foreach (var def in DecorLibrary.Catalog) gm.Test_BuyDecor(def.id);
            for (int i = 0; i < gm.Data.decor.Count; i++) gm.Data.decor[i].color = i % 3;
            gm.ExitDecorMode();
            gm.RebuildDecor();
            gm.Rig.SetView(CameraView.Dining, true);
            yield return new WaitForSecondsRealtime(2f);
            ScreenCapture.CaptureScreenshot("TestResults/kids_0_decor.png");
            yield return new WaitForSecondsRealtime(0.5f);
            gm.Rig.SetView(CameraView.Overview, true);
            yield return new WaitForSecondsRealtime(2f);
            ScreenCapture.CaptureScreenshot("TestResults/kids_0_overview.png");
            yield return new WaitForSecondsRealtime(0.5f);

            // Feedback screen
            gm.OpenFeedback();
            gm.Test_FillFeedback(4, "Ang sarap ng adobo! Sana may halo-halo rin sa susunod.");
            yield return new WaitForSecondsRealtime(0.6f);
            ScreenCapture.CaptureScreenshot("TestResults/kids_0_feedback.png");
            yield return new WaitForSecondsRealtime(0.5f);
            gm.Test_CloseFeedback();

            // Pot tags: what's cooking, ready, burnt
            gm.Burners[0].StartCooking(GameDatabase.GetRecipe("adobo"), 3);
            gm.Burners[1].StartCooking(GameDatabase.GetRecipe("sinigang"), 2);
            gm.Rig.SetView(CameraView.Kitchen, true);
            yield return new WaitForSecondsRealtime(2.5f);
            ScreenCapture.CaptureScreenshot("TestResults/kids_0_pottags.png");
            yield return new WaitForSecondsRealtime(0.5f);

            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            var shopper = gm.Spawner.Test_Spawn(new System.Collections.Generic.Dictionary<string, int> { { "adobo", 1 } });
            gm.Rig.SetView(CameraView.Counter, true);
            yield return new WaitForSecondsRealtime(4f);
            ScreenCapture.CaptureScreenshot("TestResults/kids_0_counter.png");
            yield return new WaitForSecondsRealtime(0.5f);
            if (shopper != null)
            {
                gm.Payment.Open(shopper);
                yield return new WaitForSecondsRealtime(1.5f);
                ScreenCapture.CaptureScreenshot("TestResults/kids_0_payment.png");
                yield return new WaitForSecondsRealtime(0.5f);
                gm.ActiveModal = Modal.None;
            }
            foreach (var cust in gm.Spawner.Active.ToList()) if (cust != null) UnityEngine.Object.Destroy(cust.gameObject);
            gm.StartTutorial();
            gm.Test_StartDay();
            yield return new WaitForSecondsRealtime(1f);
            ScreenCapture.CaptureScreenshot("TestResults/kids_1_intro.png");
            yield return new WaitForSecondsRealtime(0.5f);
            gm.NextTutorialStep();
            gm.Test_ClearPantry();
            gm.OpenOrderScreen();
            yield return new WaitForSecondsRealtime(0.8f);
            ScreenCapture.CaptureScreenshot("TestResults/kids_2_order_rice.png");
            yield return new WaitForSecondsRealtime(0.5f);
            gm.AddToCart(GameDatabase.GetIngredient(GameDatabase.RiceIngredientId));
            yield return new WaitForSecondsRealtime(0.5f);
            ScreenCapture.CaptureScreenshot("TestResults/kids_3_order_quick.png");
            yield return new WaitForSecondsRealtime(0.5f);
            gm.ActiveModal = Modal.None;
            gm.ReceiveIngredient("baboy", 2); gm.ReceiveIngredient("toyo", 2); gm.ReceiveIngredient("suka", 2);
            gm.ReceiveIngredient("bawang", 2); gm.ReceiveIngredient("mantika", 2); gm.ReceiveIngredient(GameDatabase.RiceIngredientId, 2);
            gm.Rig.SetView(CameraView.Overview, true);
            yield return new WaitForSecondsRealtime(1f);
            ScreenCapture.CaptureScreenshot("TestResults/kids_4_go_kitchen.png");
            yield return new WaitForSecondsRealtime(0.5f);
            gm.Rig.SetView(CameraView.Kitchen, true);
            yield return new WaitForSecondsRealtime(1.2f);
            ScreenCapture.CaptureScreenshot("TestResults/kids_5_stove.png");
            yield return new WaitForSecondsRealtime(0.5f);

            GameManager.LoanScenes = true;
            gm.EndTutorial();
            gm.Data.lenderOwed = 0;
            gm.Data.money = 0;
            gm.Test_ClearPantry();
            gm.Test_StartDayAt(4);
            yield return new WaitForSecondsRealtime(0.8f);
            ScreenCapture.CaptureScreenshot("TestResults/kids_6_loan_broke.png");
            yield return new WaitForSecondsRealtime(0.5f);
            float t = 0f;
            while (!gm.RajAtCounter && t < 15f) { t += Time.unscaledDeltaTime; if (gm.StoryLineIndex == 0) gm.StoryNext(); yield return null; }
            while (gm.StoryLineIndex < 2) { gm.StoryNext(); yield return null; }
            yield return new WaitForSecondsRealtime(2.5f);
            ScreenCapture.CaptureScreenshot("TestResults/kids_7_loan_raj.png");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return AdvanceStoryToChoices();
            yield return new WaitForSecondsRealtime(2.5f);
            ScreenCapture.CaptureScreenshot("TestResults/kids_8_loan_choices.png");
            yield return new WaitForSecondsRealtime(0.5f);
            GameManager.UiSizeSetting = GameManager.UiSize.Bigger;
            yield return new WaitForSecondsRealtime(0.5f);
            ScreenCapture.CaptureScreenshot("TestResults/kids_9_bigger.png");
            yield return new WaitForSecondsRealtime(0.5f);
            GameManager.UiSizeSetting = GameManager.UiSize.Big;
            gm.StoryChoose(2); gm.StoryNext();
            yield return null;

            // End of the guided day: summary, then an upgrade to buy
            gm.StartTutorial();
            gm.Test_GoToStall();
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            gm.Test_CloseDay();
            gm.Test_JumpTutorial("The day is over");
            yield return new WaitForSecondsRealtime(1f);
            ScreenCapture.CaptureScreenshot("TestResults/kids_10_closing.png");
            yield return new WaitForSecondsRealtime(0.5f);
            gm.Test_FinishClosing();
            gm.Data.money = 3000;
            gm.Test_JumpTutorial("Grow your stall");
            yield return new WaitForSecondsRealtime(1f);
            ScreenCapture.CaptureScreenshot("TestResults/kids_11_upgrade.png");
            yield return new WaitForSecondsRealtime(0.5f);
            gm.EndTutorial();
            PlayerPrefs.DeleteKey("ui_size");
        }

        [UnityTest]
        public IEnumerator T66_Guide_OnlyTheTargetTaps_ThroughUpgradeAndLoan()
        {
            GameManager.GuideBlocksInput = true;
            GameManager.LoanScenes = true;
            yield return null; yield return null;          // one drawn frame records the card and targets
            Assert.AreEqual(0, gm.TutorialIndex);
            Assert.IsTrue(gm.TutorialAllows(gm.Test_TutorialCardCenter), "the guide card works");
            Assert.IsFalse(gm.TutorialAllows(gm.Test_OrderButtonCenter), "picture card: nothing else can be tapped");

            gm.Test_GoToStall();
            gm.Test_JumpTutorial("Tap KITCHEN");
            yield return null; yield return null;
            Assert.IsTrue(gm.TutorialAllows(gm.Test_ViewButtonCenter(0)), "the Kitchen button can be tapped");
            Assert.IsFalse(gm.TutorialAllows(gm.Test_ViewButtonCenter(1)), "Dining can't");
            Assert.IsFalse(gm.TutorialAllows(gm.Test_OrderButtonCenter), "Order can't");

            // End of the day: summary -> buy an upgrade -> next day -> loan
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            gm.Test_JumpTutorial("Your turn!");
            Assert.IsTrue(gm.TutorialStepFree, "free play while lunch runs");
            Assert.IsTrue(gm.TutorialAllows(gm.Test_OrderButtonCenter), "free play: everything works");
            gm.Test_CloseDay();
            yield return null; yield return null;
            Assert.IsTrue(gm.TutorialStepIs("The day is over"), "day summary step");
            gm.Test_FinishClosing();
            yield return null; yield return null;
            Assert.IsTrue(gm.TutorialStepIs("Grow your stall"), "upgrade step");
            gm.Data.money = 5000;
            yield return null; yield return null;
            Assert.IsTrue(gm.HireStaff(StaffRole.Cleaner), "buy something");
            yield return null;
            Assert.IsTrue(gm.TutorialStepIs("Nice! Now tap NEXT DAY"), "next day step");
            gm.Test_StartDay();
            yield return null;
            Assert.IsTrue(gm.TutorialStepIs("Sometimes you run"), "day 2: the loan chapter");
            Assert.IsFalse(gm.LoanSceneActive, "the guide shows Loan; no broke scene on top");
            gm.OpenLender();
            yield return null;
            Assert.IsTrue(gm.LoanSceneActive);
            Assert.IsTrue(gm.TutorialStepIs("Listen to Mang Kanor"));
            yield return AdvanceStoryToChoices();
            gm.StoryChoose(2);
            gm.StoryNext();
            yield return null;
            Assert.IsTrue(gm.TutorialStepIs("You know the whole game"), "last card");
            gm.NextTutorialStep();
            Assert.IsFalse(gm.TutorialActive);
            Assert.IsTrue(gm.Data.tutorialDone);
        }

        [UnityTest]
        public IEnumerator T67_MiniGame_ShowsResultAfterLastTap()
        {
            gm.Test_GoToStall();
            var r = GameDatabase.GetRecipe("adobo");
            var b = gm.Burners[0];
            gm.MiniGame.Begin(r, b, 0);
            for (int i = 0; i < gm.MiniGame.StepCount; i++) gm.MiniGame.Tap();
            yield return null;
            Assert.AreEqual(Modal.MiniGame, gm.ActiveModal, "the last tap doesn't close it straight away");
            Assert.IsTrue(gm.MiniGame.ShowingResult, "the result (stars) is shown");
            Assert.AreEqual(BurnerState.Empty, b.State, "not cooking yet while the result shows");
            gm.MiniGame.Tap();   // too soon: ignored so a fast double tap doesn't skip it
            Assert.IsTrue(gm.MiniGame.ShowingResult);
            yield return new WaitForSecondsRealtime(2.1f);
            Assert.AreEqual(Modal.None, gm.ActiveModal, "closes by itself");
            Assert.AreNotEqual(BurnerState.Empty, b.State, "and the pot starts cooking");

            // Tap to continue after the short minimum
            var b2 = gm.Burners[1];
            gm.MiniGame.Begin(r, b2, 0);
            for (int i = 0; i < gm.MiniGame.StepCount; i++) gm.MiniGame.Tap();
            yield return new WaitForSecondsRealtime(0.6f);
            gm.MiniGame.Tap();
            Assert.AreEqual(Modal.None, gm.ActiveModal, "a tap continues");
            Assert.AreNotEqual(BurnerState.Empty, b2.State);
        }

        [UnityTest]
        public IEnumerator T69_Guide_TwoItemOrder_RiceTappable_AndFeedbackScreen()
        {
            GameManager.GuideBlocksInput = true;
            yield return null;
            gm.Test_GoToStall();
            foreach (var tray in gm.Trays.Values) tray.Add(4, 3);
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            Customer c = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1), (GameDatabase.RiceId, 1)), false, x => c = x);
            gm.Test_JumpTutorial("Tap the FOOD");
            gm.Rig.SetView(CameraView.Counter, true);
            gm.Select("adobo");
            yield return null; yield return null;
            var rice = gm.Test_GuiPoint(gm.Builder.RiceCounter.transform.position + Vector3.up * 0.3f);
            Assert.IsTrue(gm.TutorialAllows(rice), "holding adobo, the rice the customer also wants can still be tapped");
            Assert.IsTrue(gm.TutorialAllows(gm.Test_GuiPoint(c.transform.position + Vector3.up * 1.3f)), "and the customer");

            // Feedback screen: pauses the game, takes every tap, closes cleanly
            gm.OpenFeedback();
            Assert.IsTrue(gm.FeedbackOpen);
            Assert.AreEqual(0f, Time.timeScale, "customers wait while typing");
            Assert.IsTrue(gm.TutorialAllows(gm.Test_OrderButtonCenter), "the guide doesn't block the feedback screen");
            yield return null;
            gm.Test_CloseFeedback();
            Assert.IsFalse(gm.FeedbackOpen);
            Assert.Greater(Time.timeScale, 0f, "game runs again");
        }

        [UnityTest]
        public IEnumerator T70_CloseEarly_AndWarmDining()
        {
            gm.Test_GoToStall();
            // warm dining: every table has a checked tablecloth
            int tables = 0, cloths = 0;
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name.StartsWith("MonoblocTable")) tables++;
                if (t.name == "Tablecloth") cloths++;
            }
            Assert.Greater(tables, 0);
            Assert.AreEqual(tables, cloths, "a tablecloth on every table");

            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            yield return null;
            foreach (var tray in gm.Trays.Values) tray.Clear();
            gm.Trays["adobo"].Add(2, 3);
            Assert.IsFalse(gm.CanCloseEarly, "food still on display: no Close button");
            gm.Trays["adobo"].Clear();
            Assert.IsTrue(gm.CanCloseEarly, "sold out and nobody here: Close button");
            gm.OpenCloseEarly();
            Assert.IsTrue(gm.CloseEarlyPromptOpen);
            Assert.AreEqual(0f, Time.timeScale, "paused while asking");
            gm.AnswerCloseEarly(false);
            Assert.Greater(gm.ServiceTimeLeft, 0f, "Keep open: lunch goes on");
            gm.OpenCloseEarly();
            gm.AnswerCloseEarly(true);
            Assert.AreEqual(0f, gm.ServiceTimeLeft, "lunch ends now");
            Assert.IsFalse(gm.Spawner.Spawning, "no new customers");
            yield return WaitFor(() => gm.CurrentPhase != Phase.Service, 15f, "day to close once the stall is empty");
        }

        [UnityTest]
        public IEnumerator T71_Permits_TakeDays_AndGateUpgrades()
        {
            GameManager.RealisticProgress = true;
            gm.Test_GoToStall();
            gm.Data.money = 50000;
            yield return null;
            Assert.IsNotNull(gm.Test_ProgressBlocker("kitchenExt"), "no barangay clearance yet: extension locked");
            Assert.IsFalse(gm.ApplyForPermit("business"), "Mayor's permit needs the barangay clearance first");
            Assert.IsTrue(gm.ApplyForPermit("barangay"));
            Assert.IsFalse(gm.HasPermit("barangay"), "still processing");
            gm.Test_Overnight();
            Assert.IsTrue(gm.HasPermit("barangay"), "approved after a day");
            Assert.IsFalse(gm.ApplyForPermit("fire"), "fire safety needs the business permit (and an extinguisher)");
            Assert.IsTrue(gm.ApplyForPermit("business"));
            gm.Test_Overnight();
            Assert.IsFalse(gm.HasPermit("business"), "the Mayor's permit takes 2 days");
            gm.Test_Overnight();
            Assert.IsTrue(gm.HasPermit("business"));
            Assert.IsFalse(gm.ApplyForPermit("fire"), "no extinguisher yet");
            Assert.IsTrue(gm.BuyExtinguisher());
            Assert.IsTrue(gm.ApplyForPermit("fire"));
            gm.Data.day = 10;
            gm.Data.totalServed = 0;
            Assert.IsNotNull(gm.Test_ProgressBlocker("diningExt"), "needs 60 customers served");
            gm.Data.totalServed = 60;
            Assert.IsNull(gm.Test_ProgressBlocker("diningExt"));
            GameManager.RealisticProgress = false;
        }

        [UnityTest]
        public IEnumerator T72_Kitchen_GasHeatFridge()
        {
            GameManager.RealisticProgress = true;
            gm.Test_GoToStall();
            yield return null;
            // gas: 10 batches per tank, then the spare tank, then out
            gm.Data.gas = 15f;
            gm.AddPantry(GameManager.LpgId, 1 - gm.GetPantry(GameManager.LpgId));
            Assert.IsTrue(gm.Test_UseGas(), "enough gas for a batch");
            Assert.IsTrue(gm.Test_UseGas(), "the spare tank is swapped in");
            Assert.AreEqual(0, gm.GetPantry(GameManager.LpgId));
            gm.Data.gas = 0f;
            Assert.IsFalse(gm.Test_UseGas(), "no gas, no spare: the stove won't light");

            // heat: a fresh batch is hot, cold food serves a star lower
            var tray = gm.Trays["adobo"];
            tray.Clear();
            tray.Add(3, 3);
            Assert.AreEqual(1f, tray.Heat, 0.01f);
            Assert.AreEqual(3f, gm.ServeStarsFor(tray, 3f), "hot food keeps its stars");
            tray.Heat = 0f;
            Assert.AreEqual(2f, gm.ServeStarsFor(tray, 3f), "cold food is a star lower");

            // fridge: leftovers keep overnight
            gm.Data.hasFridge = true;
            gm.Test_StoreFridge();
            tray.Clear();
            gm.Test_TakeFridge();
            Assert.AreEqual(3, tray.Servings, "leftovers came back from the fridge");
            Assert.IsTrue(tray.IsCold, "they come back cold");
            GameManager.RealisticProgress = false;
        }

        [UnityTest]
        public IEnumerator T73_Plates_TakeoutPacks_Utang()
        {
            GameManager.RealisticProgress = true;
            gm.Test_GoToStall();
            gm.Test_OpenStall();
            // plates: no clean plate = the dine-in customer takes it to go (and uses a take-out pack)
            int owned = gm.PlatesOwned;
            Assert.AreEqual(owned, gm.CleanPlates);
            gm.Test_FillSink(owned);
            Assert.AreEqual(0, gm.CleanPlates);
            gm.AddPantry(GameManager.PackId, 2 - gm.GetPantry(GameManager.PackId));
            Customer c = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), true, x => c = x);
            gm.OnPaymentDone(c, 50, 0, true, "ok");
            Assert.AreEqual(CustomerState.Leaving, c.State, "no plate: take-out instead of sitting");
            Assert.AreEqual(1, gm.GetPantry(GameManager.PackId), "a take-out pack was used");
            gm.WashPlates(true);
            Assert.AreEqual(0, gm.SinkPlates);
            Assert.AreEqual(owned, gm.CleanPlates);
            // by hand: the washing screen, 3 scrubs a plate
            gm.Test_FillSink(2);
            gm.WashPlates();
            Assert.AreEqual(Modal.Wash, gm.ActiveModal);
            for (int i = 0; i < GameManager.ScrubsPerPlate; i++) gm.Scrub();
            Assert.AreEqual(1, gm.SinkPlates, "one plate clean");
            yield return null;   // draws the sink once
            for (int i = 0; i < GameManager.ScrubsPerPlate; i++) gm.Scrub();
            Assert.AreEqual(0, gm.SinkPlates);
            gm.ActiveModal = Modal.None;

            // no packs: a take-out customer can't be served until there's one, and it's used once
            gm.Trays["adobo"].Add(2, 3);
            gm.AddPantry(GameManager.PackId, -gm.GetPantry(GameManager.PackId));
            Customer t = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), false, x => t = x);
            gm.Select("adobo");
            gm.ServeSelectedTo(t);
            Assert.AreEqual(Modal.NoPacks, gm.ActiveModal, "told to order packs");
            Assert.IsTrue(t.Needs("adobo"), "nothing handed over");
            gm.ActiveModal = Modal.None;
            gm.AddPantry(GameManager.PackId, 1);
            gm.Select("adobo");
            gm.ServeSelectedTo(t);
            Assert.IsTrue(t.Packed);
            Assert.AreEqual(0, gm.GetPantry(GameManager.PackId), "one pack for this customer");
            gm.ActiveModal = Modal.None;

            // utang: a suki asks "pa-lista", says yes; next visit they pay it back with the new order
            PaymentController.ForceUtangAsk = 1f;
            PaymentController.ForceUtangPayBack = 1f;
            gm.Data.utang.Clear();
            Customer s = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), false, x => s = x);
            s.MakeRegular("test_suki", "Aling Test", true);
            gm.Payment.Open(s);
            Assert.IsTrue(gm.Payment.AskingUtang, "suki asks to pay later");
            int owed = gm.Payment.Test_Total;
            int money = gm.Data.money;
            gm.Payment.AnswerUtang(true);
            Assert.AreEqual(Modal.None, gm.ActiveModal);
            Assert.AreEqual(owed, gm.UtangOf("test_suki"), "on the list");
            Assert.Less(gm.Data.money, money + owed, "the food isn't paid yet (only the suki's usual tip)");
            yield return new WaitForSeconds(0.2f);

            PaymentController.ForceUtangAsk = 0f;
            Customer s2 = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), false, x => s2 = x);
            s2.MakeRegular("test_suki", "Aling Test", true);
            int orderTotal = s2.Total;
            gm.Payment.Open(s2);
            Assert.IsFalse(gm.Payment.AskingUtang);
            Assert.AreEqual(orderTotal + owed, gm.Payment.Test_Total, "pays the old utang too");
            Assert.AreEqual(0, gm.UtangOf("test_suki"));
            gm.ActiveModal = Modal.None;

            // listahan: who owes, since when; putting it off twice at most, the third visit pays it all
            gm.Data.utang.Clear();
            gm.AddUtang("nena", 40);
            StringAssert.Contains("Aling Nena", gm.ListahanText());
            Assert.AreEqual(gm.Data.day, gm.UtangSinceDay("nena"));
            Assert.AreEqual(0, gm.UtangOnVisit("nena", 1f, out _), "first visit: sa susunod");
            Assert.AreEqual(0, gm.UtangOnVisit("nena", 1f, out _), "second visit: sa susunod ulit");
            Assert.AreEqual(40, gm.UtangOnVisit("nena", 1f, out string sorry), "third visit: pays in full");
            StringAssert.Contains(Lang.English ? "Sorry" : "Pasensya", sorry);
            Assert.AreEqual(0, gm.UtangTotal);
            Assert.AreEqual(0, gm.UtangSkips("nena"), "the slate is clean");
            PaymentController.ForceUtangAsk = null;
            PaymentController.ForceUtangPayBack = null;
            GameManager.RealisticProgress = false;
        }

        [UnityTest]
        public IEnumerator T74_MarketPrices_Portions_Prep_ColdRice()
        {
            GameManager.RealisticProgress = true;
            gm.Test_GoToStall();
            if (gm.TutorialActive) gm.EndTutorial();
            yield return null;
            // palengke: prices move between -20% and +25%, and not the same every day
            var pork = GameDatabase.GetIngredient("baboy");
            bool changed = false;
            for (int d = 1; d <= 10; d++)
            {
                float f = GameManager.Test_PriceFactor("baboy", d);
                Assert.That(f, Is.InRange(0.8f, 1.25f));
                if (Mathf.Abs(f - GameManager.Test_PriceFactor("baboy", d + 1)) > 0.01f) changed = true;
            }
            Assert.IsTrue(changed, "prices change from day to day");
            Assert.That(gm.PriceOf(pork), Is.InRange(Mathf.FloorToInt(pork.price * 0.8f), Mathf.CeilToInt(pork.price * 1.25f)));
            Assert.AreEqual(GameDatabase.GetIngredient(GameManager.LpgId).price, gm.PriceOf(GameDatabase.GetIngredient(GameManager.LpgId)), "LPG has a fixed price");

            // portions: tipid gives more servings, busog fewer but better stars
            var adobo = GameDatabase.GetRecipe("adobo");
            gm.Data.portion = 0;
            Assert.AreEqual(adobo.servingsPerBatch + 2, gm.ServingsPerBatch(adobo));
            gm.Data.portion = 2;
            Assert.AreEqual(adobo.servingsPerBatch - 1, gm.ServingsPerBatch(adobo));
            var tray = gm.Trays["adobo"];
            tray.Clear(); tray.Add(3, 2);
            Assert.AreEqual(2.5f, gm.ServeStarsFor(tray, 2f), 0.01f, "big portions please");
            gm.Data.portion = 1;
            Assert.AreEqual(adobo.servingsPerBatch, gm.ServingsPerBatch(adobo));

            // prep: washing and chopping is the first cooking step (4 steps: no misses = 3 stars, one miss = 2)
            gm.Data.staffCook = false;
            gm.Data.gas = 100f;
            gm.Test_BuyFor("adobo");
            gm.Test_PickRecipe("adobo", 0);
            Assert.AreEqual(Modal.MiniGame, gm.ActiveModal);
            Assert.AreEqual(CookingMiniGame.FlowLength(adobo) + 1, gm.MiniGame.StepCount, "chopping comes first");
            StringAssert.Contains(Lang.English ? "chop" : "hiwain", gm.MiniGame.CurrentStep);
            Assert.AreEqual(3, CookingMiniGame.StarsFor(4, 4));
            Assert.AreEqual(2, CookingMiniGame.StarsFor(3, 4));
            Assert.AreEqual(1, CookingMiniGame.StarsFor(2, 4));
            yield return null;   // draws the animated stage once
            gm.ActiveModal = Modal.None;

            // rice timing: cooked rice is hot, and served a star lower once cold
            Assert.AreEqual(RicePot.CookTimeRealistic, RicePot.CookSeconds);
            gm.RicePot.Heat = 0f;
            GameManager.RealisticProgress = false;
        }

        [UnityTest]
        public IEnumerator T75_Server_Cashier_HeadCook_OpeningChecklist()
        {
            gm.Test_GoToStall();
            yield return CookToTray("adobo");
            gm.Test_OpenStall();
            gm.Data.staffCashier = true;   // payments go to the cashier line, not the sukli screen
            Customer c = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), false, x => c = x);
            int before = gm.Trays["adobo"].Servings;
            Assert.IsTrue(gm.StaffServe(c, "adobo"), "the server hands over the adobo");
            Assert.AreEqual(before - 1, gm.Trays["adobo"].Servings);
            Assert.AreEqual(CustomerState.ToPay, c.State, "order complete: off to the cashier");
            Time.timeScale = 5f;
            yield return WaitFor(() => c.AtCashier, 10f, "customer to reach the cashier");
            Time.timeScale = 1f;
            int money = gm.Data.money;
            Assert.IsTrue(gm.StaffTakePayment(c), "the cashier takes the payment");
            Assert.GreaterOrEqual(gm.Data.money, money + 50, "paid in full");

            // head cook: picks a dish that's running low, and cooks it on an empty stove
            gm.Test_BuyFor("sinigang");
            var pick = gm.HeadCookPick();
            Assert.IsNotNull(pick, "something to cook");
            var b = gm.Burners.First(x => x.gameObject.activeInHierarchy && x.State == BurnerState.Empty);
            Assert.IsTrue(gm.StaffCook(b, pick));
            Assert.AreEqual(BurnerState.Cooking, b.State);

            // opening checklist (realistic, day 2+): staff do their part, you do the rest
            GameManager.RealisticProgress = true;
            gm.Data.day = 2;
            gm.Data.staffCleaner = true;
            Assert.IsTrue(gm.NeedsOpeningChecklist || gm.TutorialActive);
            Assert.IsFalse(gm.ChecklistComplete, "the sign and the rest are still yours");
            gm.Test_FinishChecklist();
            Assert.IsTrue(gm.ChecklistComplete);
            GameManager.RealisticProgress = false;
        }

        [UnityTest]
        public IEnumerator T76_Gabay_EveryChapterDraws()
        {
            gm.Test_GoToStall();
            for (int i = 0; i < gm.HandbookChapterCount; i++)
            {
                gm.OpenHandbook(i);
                Assert.AreEqual(Modal.Handbook, gm.ActiveModal);
                Assert.AreEqual(0f, Time.timeScale, "the game waits while you read");
                yield return null;   // draws the chapter
            }
            gm.Test_CloseHandbook();
            Assert.AreEqual(Modal.None, gm.ActiveModal);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator T77_StaffStoves_Tending_Chores()
        {
            GameManager.RealisticProgress = true;
            gm.Test_GoToStall();
            if (gm.TutorialActive) gm.EndTutorial();
            gm.Data.burners = 3;
            gm.Builder.ApplyUpgrades(gm.Data);
            yield return null;
            // one stove is yours; the rest are the head cook's, who can be hired from the start
            Assert.IsNull(gm.HireBlocker(StaffRole.HeadCook));
            Assert.IsFalse(gm.IsStaffStove(gm.Burners[0]));
            Assert.IsTrue(gm.IsStaffStove(gm.Burners[1]));
            Assert.IsTrue(gm.IsStaffStove(gm.Burners[2]));
            Assert.IsFalse(gm.Burners[1].gameObject.activeSelf || gm.Burners[2].gameObject.activeSelf, "no cook hired: only your pot is out");
            Assert.IsTrue(gm.Burners[0].gameObject.activeSelf);
            gm.OpenRecipePicker(gm.Burners[2]);
            Assert.AreEqual(Modal.None, gm.ActiveModal, "you can't cook on the cook's stove");
            gm.OpenRecipePicker(gm.Burners[0]);
            Assert.AreEqual(Modal.RecipePicker, gm.ActiveModal);
            gm.ActiveModal = Modal.None;

            // rice: wash the bigas and pour the water first, then it cooks
            gm.AddPantry(GameDatabase.RiceIngredientId, 1);
            bool cooked = false;
            Assert.IsTrue(gm.PlayerWashRice(() => cooked = true));
            Assert.AreEqual(GameManager.ChoreKind.Rice, gm.CurrentChore);
            yield return null;   // draws the rice screen
            gm.Test_FinishChore();
            Assert.IsTrue(cooked);
            Assert.AreEqual(Modal.None, gm.ActiveModal);
            GameManager.RealisticProgress = false;
        }

        [UnityTest]
        public IEnumerator T78_Interview_Fire_ManualOpening_Barya()
        {
            // Interview: 3 applicants, questions reveal them, haggling only once, hire one
            gm.Data.money = 5000;
            var apps = gm.ApplicantsFor(StaffRole.Cleaner);
            Assert.AreEqual(3, apps.Count);
            Assert.AreSame(apps, gm.ApplicantsFor(StaffRole.Cleaner), "same applicants all day");
            var a = apps[0];
            gm.AskWhy(a);
            Assert.IsTrue(a.askedWhy);
            Assert.IsNotEmpty(a.answer);
            gm.Haggle(a);
            Assert.IsFalse(gm.Haggle(a), "you can only haggle once");
            Assert.IsTrue(gm.HireApplicant(StaffRole.Cleaner, a));
            Assert.IsTrue(gm.Data.staffCleaner);
            var p = gm.ProfileOf(StaffRole.Cleaner);
            Assert.AreEqual(a.name, p.name);
            Assert.AreEqual(a.wage, gm.DailyWages, "the agreed pay is the wage");
            Assert.IsFalse(gm.HireApplicant(StaffRole.Cleaner, apps[1]), "the job is taken");
            gm.OpenInterview(StaffRole.Stocker);
            Assert.AreEqual(Modal.Interview, gm.ActiveModal);
            yield return null;   // draws the interview
            gm.ActiveModal = Modal.None;

            // Caught slacking, then fired (last pay)
            gm.NoteStaffLazy(StaffRole.Cleaner);
            Assert.AreEqual(1, gm.ProfileOf(StaffRole.Cleaner).lazyCount);
            int money = gm.Data.money;
            Assert.IsTrue(gm.FireStaff(StaffRole.Cleaner));
            Assert.IsFalse(gm.Data.staffCleaner);
            Assert.AreEqual(money - a.wage, gm.Data.money, "last day's pay");
            Assert.IsNull(gm.Builder.GetStaff(StaffRole.Cleaner), "they leave");
            Assert.AreEqual(0, gm.DailyWages);

            // Barya: sukli 46 -> ask for 4 -> give back a round 50
            gm.Test_GoToStall();
            yield return CookToTray("adobo");
            gm.Test_OpenStall();
            Customer c = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), false, x => c = x);
            gm.Select("adobo");
            gm.ServeSelectedTo(c);
            Assert.AreEqual(Modal.Payment, gm.ActiveModal);
            gm.Payment.Test_SetPaid(96);   // P50 adobo, paid 96 -> change 46
            Assert.AreEqual(4, gm.Payment.Test_BaryaToAsk);
            Assert.IsTrue(gm.Payment.AskForBarya(true));
            Assert.AreEqual(50, gm.Payment.Test_Due);
            Assert.AreEqual(0, gm.Payment.Test_BaryaToAsk, "asked already");
            GameManager.RealisticProgress = true;
            gm.Cash.Clear();
            gm.AddCash(1, 3);
            gm.AddCash(50, 1);
            Assert.IsFalse(gm.Payment.Test_CanGive(5), "no P5 coins in the drawer");
            Assert.IsFalse(gm.Payment.Test_CanGive(20), "bills run out too");
            Assert.IsTrue(gm.Payment.Test_CanMake(50));
            Assert.IsFalse(gm.Payment.Test_CanMake(70));
            gm.Payment.TakeFromDrawer(50);
            Assert.IsFalse(gm.Payment.Test_CanGive(50), "the only P50 is on the change tray");
            gm.Payment.Test_GiveCurrent();
            Assert.AreEqual(Modal.None, gm.ActiveModal);
            Assert.AreEqual(1, gm.CashCount(50), "one P50 out as change, one in with their payment");
            Assert.AreEqual(3 + 6 + 4, gm.CashCount(1) + 5 * gm.CashCount(5), "their P6 and the P4 came in");
            Assert.AreEqual(2, gm.CashCount(20), "their P96 came in as P50 + 2x P20 + coins");
            GameManager.RealisticProgress = false;
            yield return null;
        }

        [UnityTest]
        public IEnumerator T79_CarinderiaLife()
        {
            // calendar: day 1 = June 1 (school opening), Christmas lands on Dec 25
            Assert.AreEqual(Holiday.SchoolOpening, GameManager.HolidayFor(1));
            int xmas = (new System.DateTime(2026, 12, 25) - GameManager.StartDate).Days + 1;
            Assert.AreEqual(Holiday.Christmas, GameManager.HolidayFor(xmas));
            Assert.AreEqual(Holiday.None, GameManager.HolidayFor(20));
            // bills every 7th day
            Assert.Greater(gm.BillsDueAt(7), 0);
            Assert.AreEqual(0, gm.BillsDueAt(8));

            // ipon jar: reaching the goal
            gm.Data.money = 10000;
            int goal = gm.CurrentIponGoal.cost;
            Assert.IsTrue(gm.PutInIpon(500));
            Assert.AreEqual(500, gm.Data.ipon);
            Assert.IsTrue(gm.TakeFromIpon(100));
            Assert.AreEqual(400, gm.Data.ipon);
            gm.PutInIpon(goal - 400);
            Assert.AreEqual(1, gm.Data.iponDone, "goal reached");
            Assert.AreEqual(0, gm.Data.ipon);

            // tumawad once a day
            Assert.IsTrue(gm.TryTawad(true));
            Assert.AreEqual(0.1f, gm.CartDiscount, 0.001f);
            Assert.IsFalse(gm.TryTawad(true), "once a day");

            // staff: raise refused twice -> quits; sick day -> no wage
            Assert.IsTrue(gm.HireStaff(StaffRole.Stocker));
            var p = gm.ProfileOf(StaffRole.Stocker);
            p.raiseAsk = 10;
            gm.AnswerRaise(StaffRole.Stocker, false);
            Assert.IsTrue(gm.Data.staffStocker);
            p.raiseAsk = 10;
            gm.AnswerRaise(StaffRole.Stocker, false);
            Assert.IsFalse(gm.Data.staffStocker, "quit after two no's");
            Assert.IsTrue(gm.HireStaff(StaffRole.Cleaner));
            int wage = gm.WageOf(StaffRole.Cleaner);
            p = gm.ProfileOf(StaffRole.Cleaner);
            p.raiseAsk = 15;
            gm.AnswerRaise(StaffRole.Cleaner, true);
            Assert.AreEqual(wage + 15, gm.WageOf(StaffRole.Cleaner), "raise");
            gm.Test_MakeAbsent(StaffRole.Cleaner);
            Assert.IsTrue(gm.IsAbsent(StaffRole.Cleaner));
            Assert.IsNotNull(gm.ProfileOf(StaffRole.Cleaner), "still employed");
            Assert.AreEqual(0, gm.DailyWages, "no work, no pay");

            // spoilage + takeout
            gm.Test_GoToStall();
            yield return CookToTray("adobo");
            var tray = gm.Trays["adobo"];
            GameManager.RealisticProgress = true;
            gm.Test_AgeTray("adobo", GameManager.Test_SpoilSeconds("adobo") + 1f);
            Assert.IsTrue(gm.IsSpoiled(tray));
            gm.SniffTray(tray);
            gm.ThrowOutTray(tray);
            Assert.AreEqual(0, tray.Servings, "thrown out");
            GameManager.RealisticProgress = false;
            yield return CookToTray("adobo");
            gm.RingTakeout();
            Assert.AreEqual(Modal.Takeout, gm.ActiveModal);
            yield return null;   // draws the call
            gm.AnswerTakeout(true);
            Assert.IsTrue(gm.CurrentTakeout.accepted);
            int before = tray.Servings;
            Assert.IsTrue(gm.PackAdd("ulam"));
            Assert.AreEqual(before - 1, tray.Servings);
            Assert.IsFalse(gm.PackAdd("ulam"), "rice next");
            gm.OpenPacking();
            yield return null;   // draws the packing screen
            gm.ActiveModal = Modal.None;

            // GCash: a fake caught by checking the app, then they pay cash
            gm.Test_OpenStall();
            Customer c = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), false, x => c = x);
            gm.Select("adobo");
            gm.ServeSelectedTo(c);
            Assert.AreEqual(Modal.Payment, gm.ActiveModal);
            GameManager.RealisticProgress = true;
            PaymentController.ForceGcash = true; PaymentController.ForceGcashFake = true; PaymentController.ForceTawad = false;
            gm.Payment.Open(c);
            Assert.IsTrue(gm.Payment.PayingGcash);
            yield return null;   // draws the phone
            gm.Payment.CheckGcash();
            gm.Payment.RefuseGcash();
            Assert.IsFalse(gm.Payment.PayingGcash, "pays cash instead");
            GameManager.RealisticProgress = false;
            gm.Payment.Test_SetPaid(50);
            gm.Payment.Test_GiveCurrent();
            Assert.AreEqual(Modal.None, gm.ActiveModal);
        }

        [UnityTest]
        public IEnumerator T80_Phone_Reviews_Prices_Lab_Catering_Senior_Night()
        {
            gm.Data.money = 10000;
            GameDatabase.PriceAdjust = gm.PriceAdjOf;
            int basePrice = GameDatabase.ItemPrice("adobo");

            // every phone app and the morning news draw
            gm.Test_News("Umuulan ngayon.", "Birthday ni Jun!");
            Assert.AreEqual(Modal.News, gm.ActiveModal);
            yield return null;
            for (int app = 0; app < 6; app++) { gm.Test_PhoneApp(app); yield return null; }
            gm.ActiveModal = Modal.None;
            gm.OpenPhone();
            Assert.AreEqual(Modal.Phone, gm.ActiveModal);
            gm.ActiveModal = Modal.None;
            gm.OpenShare();   // the QR code screen
            Assert.AreEqual(Modal.Share, gm.ActiveModal);
            yield return null;
            gm.CopyShareLink();
            Assert.AreEqual(GameManager.ShareUrl, GUIUtility.systemCopyBuffer);
            gm.ActiveModal = Modal.None;

            // menu prices
            gm.ChangePrice("adobo", 5);
            Assert.AreEqual(basePrice + 5, GameDatabase.ItemPrice("adobo"));
            GameManager.RealisticProgress = true;
            Assert.Less(gm.PriceCrowd, 1f, "pricier = fewer customers");
            gm.ChangePrice("adobo", -10);
            Assert.Greater(gm.PriceCrowd, 1f, "cheaper = more customers");
            gm.ChangePrice("adobo", 5);

            // reviews
            gm.Test_AddReviews(5, 5);
            Assert.AreEqual(5f, gm.ReviewAverage, 0.01f);
            Assert.Greater(gm.ReviewCrowd, 1f);

            // night shift adds dinner to the day
            gm.Data.nightShift = true;
            Assert.IsTrue(gm.NightToday);
            Assert.AreEqual(GameManager.ServiceSeconds + (gm.MeriendaToday ? GameManager.MeriendaSeconds : 0f) + GameManager.NightSeconds, gm.ServiceLength, 0.01f);
            gm.Data.nightShift = false;
            GameManager.RealisticProgress = false;

            // recipe lab: a wrong twist costs money, the right one makes a specialty (+P10)
            int right = GameManager.Test_RightTwist("adobo"), wrong = (right + 1) % GameManager.Twists.Length;
            int m = gm.Data.money;
            Assert.IsFalse(gm.TryTwist("adobo", wrong));
            Assert.AreEqual(m - GameManager.LabCost, gm.Data.money);
            Assert.IsFalse(gm.TryTwist("adobo", wrong), "can't retry the same twist");
            Assert.IsTrue(gm.TryTwist("adobo", right));
            Assert.AreEqual(basePrice + GameManager.SpecialtyMarkup, GameDatabase.ItemPrice("adobo"));
            gm.Data.specialties.Clear();

            // backup code
            string code = gm.ExportSaveCode();
            StringAssert.StartsWith("KAINNA1:", code);
            Assert.IsFalse(gm.ImportSaveCode("hello"), "garbage is rejected");

            // catering: send from the tray, paid at closing
            gm.Test_GoToStall();
            yield return CookToTray("adobo");
            var job = new CateringJob { day = gm.Data.day, servings = 2, price = 100, deposit = 20, recipeId = "adobo", client = "pamilya Test", kind = "Kasal", accepted = true };
            gm.Data.catering.Add(job);
            Assert.AreSame(job, gm.TodayCatering);
            Assert.AreEqual(2, gm.SendCatering());
            m = gm.Data.money;
            gm.Test_SettleCatering();
            Assert.AreEqual(m + 80, gm.Data.money, "the balance after the deposit");
            Assert.IsTrue(job.settled);

            // senior citizen: 20% off when you apply it
            gm.Test_OpenStall();
            Customer c = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), false, x => c = x);
            gm.Select("adobo");
            gm.ServeSelectedTo(c);
            Assert.AreEqual(Modal.Payment, gm.ActiveModal);
            GameManager.RealisticProgress = true;
            PaymentController.ForceGcash = false; PaymentController.ForceTawad = false; PaymentController.ForceSenior = true;
            gm.Payment.Open(c);
            Assert.IsTrue(gm.Payment.IsSenior);
            yield return null;
            gm.Payment.ApplySenior();
            Assert.AreEqual(Mathf.RoundToInt(basePrice * 0.8f), gm.Payment.Test_TotalNow);
            GameManager.RealisticProgress = false;
            gm.Payment.Test_SetPaid(gm.Payment.Test_TotalNow);
            gm.Payment.Test_GiveCurrent();
            Assert.AreEqual(Modal.None, gm.ActiveModal);
        }

        [UnityTest]
        public IEnumerator T85_Checklist_HalfDoneJobNeverBlocks()
        {
            GameManager.RealisticProgress = true;
            gm.Test_GoToStall();
            if (gm.TutorialActive) gm.EndTutorial();
            gm.Data.day = 3;
            gm.ActiveModal = Modal.None;
            gm.Test_Cook("adobo", 0, 3);               // something to sell (you can't open with nothing cooked)
            gm.DoOpenTask("trays");                    // start a hands-on job...
            yield return null;
            Assert.AreEqual("trays", gm.Test_OpenTaskDoing);
            Assert.IsTrue(gm.Test_OpenTaskManual);
            gm.Test_TryOpenStall();                    // ...then tap "Buksan na!" half-way
            yield return null;                         // the list draws
            Assert.AreEqual(Modal.OpenChecklist, gm.ActiveModal);
            Assert.IsNull(gm.Test_OpenTaskDoing, "the half-done job is dropped");
            Assert.IsFalse(gm.Test_OpenTaskManual, "nothing left blocking taps on the stall");
            gm.DoOpenTask("sweep");                    // the Gawin buttons work again
            yield return null;
            Assert.AreEqual("sweep", gm.Test_OpenTaskDoing);
            gm.ActiveModal = Modal.None;
            GameManager.RealisticProgress = false;
        }

        [UnityTest]
        public IEnumerator T82_Mastery_LevelsRaisePriceAndPlating()
        {
            gm.Test_GoToStall();
            int basePrice = GameDatabase.ItemPrice("adobo");
            GameDatabase.PriceAdjust = gm.PriceAdjOf;
            Assert.AreEqual(1, gm.MasteryLevel("adobo"));
            Assert.AreEqual(basePrice, GameDatabase.ItemPrice("adobo"), "a beginner dish keeps its price");
            gm.Test_SetMastery("adobo", 5);
            Assert.AreEqual(2, gm.MasteryLevel("adobo"));
            Assert.AreEqual(basePrice + 5, GameDatabase.ItemPrice("adobo"), "Lv 2: +P5");
            Assert.AreEqual(2, gm.Trays["adobo"].PlatingLevel, "the tray is dressed up");
            gm.Test_SetMastery("adobo", 30);
            Assert.AreEqual(4, gm.MasteryLevel("adobo"));
            Assert.AreEqual(0, gm.PotsToNextLevel("adobo"));
            Assert.AreEqual(basePrice + 15, GameDatabase.ItemPrice("adobo"), "Master: +P15");
            Assert.AreEqual(0, GameDatabase.ItemPrice("adobo") % 5, "prices stay on 5s");
            yield return null;
            GameDatabase.PriceAdjust = null;
        }

        [UnityTest]
        public IEnumerator T83_EasyMode_PatienceUtangChange()
        {
            gm.Test_GoToStall();
            float normal = GameManager.PatienceRate;
            gm.Data.hideChange = true;
            Assert.IsTrue(gm.HideChange);
            gm.Data.easyMode = true;
            Assert.Less(GameManager.PatienceRate, normal, "customers wait longer in easy mode");
            Assert.IsFalse(gm.HideChange, "easy mode always shows the change");
            gm.Data.easyMode = false; gm.Data.hideChange = false;
            yield return null;
        }

        [UnityTest]
        public IEnumerator T84_JeepneyRush_AndScrapbook()
        {
            GameManager.RealisticProgress = true;
            gm.Test_GoToStall();
            if (gm.TutorialActive) gm.EndTutorial();
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            yield return null;
            gm.Spawner.Spawning = true;
            foreach (var t in gm.Trays.Values) if (gm.IsUnlocked(t.Recipe.id)) t.Add(10, 3);
            gm.Test_TriggerRushNow();
            Time.timeScale = 4f;
            yield return WaitFor(() => gm.RushCrowdCount >= 3, 15f, "jeepney passengers to line up");
            Time.timeScale = 1f;
            Assert.IsTrue(gm.RushActive);

            Assert.IsFalse(gm.HasMemory("rush"));
            gm.AddMemory("rush");
            gm.AddMemory("rush");
            Assert.IsTrue(gm.HasMemory("rush"));
            Assert.AreEqual(1, gm.Data.memories.FindAll(m => m.id == "rush").Count, "a page is added once");
            gm.Test_OpenScrapbook();
            yield return null;   // the scrapbook draws
            Assert.AreEqual(Modal.Phone, gm.ActiveModal);
            gm.ActiveModal = Modal.None;
            GameManager.RealisticProgress = false;
        }

        [UnityTest]
        public IEnumerator T81_RunningARestaurant()
        {
            gm.Test_GoToStall();
            if (!gm.Builder.HasAnnexSite) Assert.Ignore("restaurant needs the Blender-model layout");
            MakeRestaurant();
            Assert.IsFalse(gm.BillOutOn, "only with realistic progress");
            GameManager.RealisticProgress = true;
            Assert.IsTrue(gm.BillOutOn);
            Assert.IsFalse(gm.ChecklistComplete, "a restaurant sets its tables too");
            gm.Test_FinishChecklist();
            Assert.IsTrue(gm.ChecklistComplete);

            // aircon: diners wait longer
            Assert.AreEqual(1f, gm.AirconPatience, 0.001f);
            gm.Data.aircon = true;
            Assert.Less(gm.AirconPatience, 1f);

            // the phone's Restaurant app draws
            gm.Test_PhoneApp(6);
            yield return null;
            gm.ActiveModal = Modal.None;

            // a table diner who isn't asking for the bill has nothing to bring
            GameManager.RealisticProgress = false;
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            var c = gm.Spawner.Test_Spawn(Order(("adobo", 1)));   // (in a restaurant they may head to a table: no need to wait)
            Assert.IsNotNull(c);
            yield return null;
            gm.BringBill(c, false);
            Assert.AreEqual(Modal.None, gm.ActiveModal);
            Assert.AreEqual(Mathf.RoundToInt(c.Total * GameManager.ServiceChargeRate), gm.ServiceChargeFor(c));
            GameManager.RealisticProgress = false;
        }

        [UnityTest]
        public IEnumerator T68_WrongDrink_SwapsToTheOneOrdered_AndStaffDecorScreens()
        {
            gm.Test_GoToStall();
            gm.ReceiveIngredient(GameDatabase.SoftdrinksId, 6);
            gm.ReceiveIngredient(GameDatabase.GulamanId, 6);
            gm.Test_OpenStall();
            Customer c = null;
            yield return SpawnWaitingCustomer(Order((GameDatabase.GulamanId, 1), ("adobo", 1)), false, x => c = x);
            int gul = gm.GetPantry(GameDatabase.GulamanId), soda = gm.GetPantry(GameDatabase.SoftdrinksId);
            gm.Select(GameDatabase.SoftdrinksId);
            gm.ServeSelectedTo(c);
            Assert.AreEqual(gul - 1, gm.GetPantry(GameDatabase.GulamanId), "gulaman handed over instead");
            Assert.AreEqual(soda, gm.GetPantry(GameDatabase.SoftdrinksId), "softdrinks not used");
            Assert.AreEqual(1f, c.Happiness, 0.001f, "no frown");

            // Staff and decorations open as their own screens (out of the Upgrades list)
            gm.Test_CloseDay();
            gm.Test_FinishClosing();
            gm.OpenStaffScreen();
            Assert.AreEqual(Modal.Staff, gm.ActiveModal);
            yield return null;
            gm.ActiveModal = Modal.None;
            gm.OpenDecorScreen();
            Assert.AreEqual(Modal.Decor, gm.ActiveModal);
            yield return null;
            gm.ActiveModal = Modal.None;
        }

        [UnityTest]
        public IEnumerator T86_CashierPayment_DoesNotCancelCooking()
        {
            gm.Test_GoToStall();
            yield return CookToTray("adobo");
            gm.Test_OpenStall();
            gm.Data.staffCashier = true;
            Customer c = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), false, x => c = x);
            Assert.IsTrue(gm.StaffServe(c, "adobo"));
            Time.timeScale = 5f;
            yield return WaitFor(() => c.AtCashier, 10f, "customer to reach the cashier");
            Time.timeScale = 1f;

            var burner = gm.Burners.First(x => x.gameObject.activeInHierarchy && x.State == BurnerState.Empty);
            gm.MiniGame.Begin(GameDatabase.GetRecipe("adobo"), burner, 0);
            Assert.IsTrue(gm.StaffTakePayment(c), "the cashier takes the payment while you cook");
            Assert.AreEqual(Modal.MiniGame, gm.ActiveModal, "cooking carries on");
        }

        [UnityTest]
        public IEnumerator T88_OfflineCoins_ClaimedOnce_Capped()
        {
            gm.Test_ClearOfflineCoins();   // PlayerPrefs outlive a test run
            gm.Test_AwayFor(0.2);
            Assert.AreEqual(0, gm.OfflineCoins, "a short break earns nothing");
            gm.Test_ClearOfflineCoins();
            gm.Test_AwayFor(3);
            Assert.AreEqual(3 * GameManager.OfflinePesosPerHour, gm.OfflineCoins);
            gm.Test_ClearOfflineCoins();
            gm.Test_AwayFor(100);
            Assert.AreEqual(GameManager.OfflineMaxCoins, gm.OfflineCoins, "the pile has a limit");
            int money = gm.Data.money;
            Assert.AreEqual(GameManager.OfflineMaxCoins, gm.ClaimOfflineCoins());
            Assert.AreEqual(money + GameManager.OfflineMaxCoins, gm.Data.money);
            Assert.AreEqual(0, gm.ClaimOfflineCoins(), "claimed once");
            gm.Test_AwayFor(-5);   // the phone's clock was set back
            Assert.AreEqual(0, gm.OfflineCoins);
            gm.Test_ClearOfflineCoins();
            yield return null;
        }

        [UnityTest]
        public IEnumerator T87_Stocker_PacksTakeout()
        {
            gm.Data.money = 5000;
            Assert.IsTrue(gm.HireStaff(StaffRole.Stocker));
            gm.Test_GoToStall();
            gm.RicePot.GetComponent<Tappable>().Tap();
            Time.timeScale = 10f;
            yield return WaitFor(() => gm.RicePot.Cups > 0, 10f, "rice to cook");
            Time.timeScale = 1f;
            yield return CookToTray("adobo");
            gm.RingTakeout();
            gm.AnswerTakeout(true);
            Time.timeScale = 5f;
            yield return WaitFor(() => gm.CurrentTakeout.packed >= 2, 20f, "the stocker to pack boxes");
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator T15_FullDay_RandomCustomers_AutoCloses()
        {
            gm.Test_GoToStall();
            gm.Trays["adobo"].Add(6, 3);   // food on display, so customers come (they only order what's there)
            gm.Test_OpenStall();
            Time.timeScale = 20f; // 4 min lunch rush in ~12 s
            yield return WaitFor(() => gm.CurrentPhase == Phase.Closing, 60f, "lunch rush to end and the stall to close");
            Assert.Greater(gm.Test_Lost, 0, "unserved customers came and left");
        }
    }
}
