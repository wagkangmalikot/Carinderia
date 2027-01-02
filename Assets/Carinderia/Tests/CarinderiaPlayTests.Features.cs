using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Carinderia.Tests
{
    /// <summary>Tests for the newer features. Same setup and separate save file as CarinderiaPlayTests.cs.</summary>
    public partial class CarinderiaPlayTests
    {
        [UnityTest]
        public IEnumerator F01_EveryDish_HasTrayPriceAndIngredientPictures()
        {
            foreach (var r in GameDatabase.Recipes)
            {
                Assert.IsTrue(gm.Trays.ContainsKey(r.id), "tray for " + r.id);
                Assert.Greater(GameDatabase.ItemPrice(r.id), 0, "price of " + r.id);
                foreach (var kv in r.ingredients)
                {
                    Assert.IsNotNull(GameDatabase.GetIngredient(kv.Key), r.id + " uses unknown ingredient " + kv.Key);
                    Assert.IsNotNull(UiKit.IngredientPic(kv.Key), "picture for " + kv.Key);
                }
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator F02_NewDishes_UnlockCookToTray()
        {
            gm.Test_GoToStall();
            foreach (var id in new[] { "tinola", "bicolexpress", "tortangtalong", "caldereta", "pancit" })
            {
                gm.Data.money = 50000;
                Assert.IsTrue(gm.Test_UnlockRecipe(id), "unlock " + id);
                yield return CookToTray(id);
                Assert.Greater(gm.Trays[id].Servings, 0, id + " reached the tray");
                yield return null;
                Assert.IsTrue(gm.TrayOnCounter(gm.Trays[id]) && gm.Trays[id].gameObject.activeInHierarchy, id + " shows on the counter");
            }
        }

        [UnityTest]
        public IEnumerator F03_OrderScreen_BothTabs_AndFullMenuScreens_Draw()
        {
            gm.EndTutorial();
            gm.Data.money = 100000;
            foreach (var r in GameDatabase.Recipes) gm.Test_UnlockRecipe(r.id);
            gm.OpenOrderScreen();
            Assert.AreEqual(Modal.Order, gm.ActiveModal);
            for (int tab = 0; tab < 2; tab++)
            {
                gm.Test_OrderTab(tab);
                yield return null;
                yield return null;   // an error while drawing fails the test
            }
            gm.ActiveModal = Modal.None;
            gm.OpenUpgradesScreen();
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator F04_ForceEndDay_OnlyAtDinner()
        {
            gm.Test_GoToStall();
            gm.EndTutorial();
            GameManager.RealisticProgress = true;
            gm.Data.nightShift = true;
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            yield return null;
            Assert.IsFalse(gm.CanForceEndDay, "not during lunch");
            gm.Test_SkipToDinner();
            yield return null;
            Assert.IsTrue(gm.CanForceEndDay, "End day shows at dinner");
            gm.OpenCloseEarly();
            Assert.IsTrue(gm.CloseEarlyPromptOpen, "asks first");
            gm.AnswerCloseEarly(false);
            Assert.AreEqual(Phase.Service, gm.CurrentPhase, "keep open");
            gm.ForceEndDay();
            yield return null;
            Assert.AreNotEqual(Phase.Service, gm.CurrentPhase, "day ended");
            GameManager.RealisticProgress = false;
        }

        [UnityTest]
        public IEnumerator F05_Manager_WakesSleepingStaff()
        {
            gm.Data.money = 20000;
            Assert.IsTrue(gm.HireStaff(StaffRole.Cleaner));
            Assert.IsTrue(gm.HireStaff(StaffRole.Stocker));
            Assert.IsTrue(gm.HireStaff(StaffRole.Manager));
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            var cleaner = gm.Builder.GetStaff(StaffRole.Cleaner);
            cleaner.Test_SetLazy();
            Time.timeScale = 5f;
            yield return WaitFor(() => !cleaner.Lazy, 20f, "manager to wake the cleaner");
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator F06_Manager_DoesAnAbsentStaffsJob()
        {
            gm.Data.money = 20000;
            Assert.IsTrue(gm.HireStaff(StaffRole.Cleaner));
            Assert.IsTrue(gm.HireStaff(StaffRole.Stocker));
            Assert.IsTrue(gm.HireStaff(StaffRole.Manager));
            gm.Test_MakeAbsent(StaffRole.Cleaner);
            gm.Builder.ApplyUpgrades(gm.Data);
            var seat = gm.Builder.Seats[0];
            gm.Builder.ServePlate(seat);
            gm.Builder.MarkDirty(seat);
            Time.timeScale = 10f;
            yield return WaitFor(() => gm.Builder.DiningTasks == 0, 20f, "manager to clean up");
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator F07_SecondCleanerWaiterHeadCook_HireAndPay()
        {
            gm.Data.money = 50000;
            Assert.IsTrue(gm.HireStaff(StaffRole.Cleaner));
            Assert.IsTrue(gm.HireStaff(StaffRole.Cleaner2));
            Assert.IsFalse(gm.HireStaff(StaffRole.Cleaner2), "only two");
            Assert.IsTrue(gm.HireStaff(StaffRole.HeadCook));
            Assert.IsTrue(gm.HireStaff(StaffRole.HeadCook2));
            Assert.IsFalse(gm.HireStaff(StaffRole.Waiter2), "waiters need the restaurant");
            yield return null;
            Assert.IsNotNull(gm.Builder.GetStaff(StaffRole.Cleaner2), "second cleaner appears");
            Assert.IsNotNull(gm.Builder.GetStaff(StaffRole.HeadCook2), "second head cook appears");
            Assert.AreEqual(2 * (GameDatabase.CleanerWage + GameDatabase.HeadCookWage), gm.DailyWages);
            foreach (var seat in gm.Builder.Seats.Where(s => !s.locked).Take(4))
            {
                gm.Builder.ServePlate(seat);
                gm.Builder.MarkDirty(seat);
            }
            gm.OpenStaffScreen();
            yield return null;
            gm.ActiveModal = Modal.None;
            Time.timeScale = 10f;
            yield return WaitFor(() => gm.Builder.DiningTasks == 0, 20f, "two cleaners to clean up");
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator F08_Payment_YouCanTakeItWhenCashierSleeps()
        {
            GameManager.PayImmediately = false;
            gm.Test_GoToStall();
            yield return CookToTray("adobo");
            gm.Data.money = 20000;
            Assert.IsTrue(gm.HireStaff(StaffRole.Cashier));
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            var cashier = gm.Builder.GetStaff(StaffRole.Cashier);
            cashier.Test_SetLazy();   // asleep, so nobody takes the money before we do
            Customer c = null;
            yield return SpawnWaitingCustomer(Order(("adobo", 1)), false, x => c = x);
            gm.Select("adobo"); gm.ServeSelectedTo(c);
            Time.timeScale = 5f;
            yield return WaitFor(() => c.AtCashier, 10f, "customer to reach the cashier");
            Time.timeScale = 1f;
            Assert.IsFalse(gm.CashierOnDuty);
            gm.TapCustomer(c);
            Assert.AreEqual(Modal.Payment, gm.ActiveModal, "you take the payment");
            gm.ActiveModal = Modal.None;
            cashier.Wake();
            Assert.IsTrue(gm.CashierOnDuty, "awake again: it's the cashier's job");
            GameManager.PayImmediately = true;
        }

        [UnityTest]
        public IEnumerator F09_Rating_LevelsChangeTheCrowd()
        {
            gm.EndTutorial();
            Assert.AreEqual(GameManager.RatingTier.Quiet, GameManager.TierOf(1.5f));
            Assert.AreEqual(GameManager.RatingTier.Okay, GameManager.TierOf(3.0f));
            Assert.AreEqual(GameManager.RatingTier.Popular, GameManager.TierOf(4.0f));
            Assert.AreEqual(GameManager.RatingTier.Famous, GameManager.TierOf(4.8f));
            gm.Data.reputation = 1.5f;
            float quiet = gm.RatingGap;
            gm.Data.reputation = 4.8f;
            Assert.Less(gm.RatingGap, quiet, "a famous stall gets customers sooner");
            yield return null;   // the top bar draws the new level
        }

        [UnityTest]
        public IEnumerator F10_Layout_BodegaBehindKitchen_ExtensionsMatch()
        {
            var b = gm.Builder;
            Assert.GreaterOrEqual(b.StorageMinZ, 4f, "bodega behind the kitchen");
            Assert.AreEqual(-4f, StallBuilder.WingMaxX, 0.15f, "dining hall against the main store");
            Assert.AreEqual(StallBuilder.WingMaxX - StallBuilder.WingMinX, StallBuilder.AnnexMaxX - StallBuilder.AnnexMinX, 0.01f, "same width");
            Assert.AreEqual(StallBuilder.WingBackZ - StallBuilder.WingFrontZ, StallBuilder.AnnexBackZ - StallBuilder.AnnexFrontZ, 0.01f, "same depth");
            var inBodega = new Vector3(b.StorageFocus.x, b.FloorY, b.StorageFocus.z);
            var legs = b.StaffRoute(new Vector3(0f, b.FloorY, -1.75f), inBodega);
            Assert.IsTrue(legs.Any(p => Mathf.Abs(p.x - StallBuilder.KitchenDoorX) < 0.01f && p.z > 4f), "walks in through the back door");
            yield return null;
        }
    }
}
