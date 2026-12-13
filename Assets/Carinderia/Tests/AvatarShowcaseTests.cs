using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Carinderia.Tests
{
    /// <summary>
    /// A slow, watchable run-through of the avatar, the new cooking screen, the cash drawer and the clean-up rule.
    /// Uses its own save file (your real save is never touched). It pauses between parts so you can look.
    /// Run: Window > General > Test Runner > PlayMode > AvatarShowcaseTests.
    /// </summary>
    public class AvatarShowcaseTests
    {
        Scene scene;
        GameManager gm;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            GameManager.PayImmediately = true;
            GameManager.ShowMainMenuOnStart = false;
            GameManager.SoldOutSwaps = false;
            GameManager.FreezePatienceInGuide = false;
            GameManager.LoanScenes = false;
            GameManager.ForceRush = 0f;
            GameManager.StoryVisitsOn = false;
            PaymentController.ForceUtangAsk = 0f;
            PaymentController.ForceUtangPayBack = null;
            PaymentController.ForceGcash = false; PaymentController.ForceGcashFake = false;
            PaymentController.ForceTawad = false; PaymentController.ForceSenior = false;
            GameManager.RealisticProgress = true;
            GameManager.GuideBlocksInput = false;
            GameManager.SaveFileName = "carinderia_showcase_save.json";
            DeleteSave();
            GameManager.PendingPlayerName = "ALFIE";   // as if typed on the new-game name step
            scene = SceneManager.CreateScene("Showcase_" + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(scene);
            gm = new GameObject("GameManager").AddComponent<GameManager>();
            yield return null;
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
            DeleteSave();
            GameManager.SaveFileName = "carinderia_save.json";
            GameManager.RealisticProgress = true;
            PaymentController.ForceUtangAsk = null;
            PaymentController.ForceGcash = PaymentController.ForceGcashFake = PaymentController.ForceTawad = PaymentController.ForceSenior = null;
        }

        static void DeleteSave()
        {
            string p = Path.Combine(Application.persistentDataPath, "carinderia_showcase_save.json");
            foreach (var f in new[] { p, p + ".bak", p + ".tmp" }) if (File.Exists(f)) File.Delete(f);
        }

        static IEnumerator Look(float s) { yield return new WaitForSecondsRealtime(s); }

        [UnityTest]
        public IEnumerator S01_Avatar_Cooking_Drawer_Cleanup()
        {
            gm.EndTutorial();
            gm.Test_GoToStall();
            gm.Data.money = 5000;
            Assert.AreEqual("KAINAN NI ALFIE", gm.Data.StoreName, "your name is on the sign");
            gm.Rig.SetView(CameraView.Overview);
            yield return Look(5f);
            gm.Data.hasSignage = true;              // buy the tarp: the name moves onto it
            gm.Builder.ApplyUpgrades(gm.Data);
            yield return Look(4f);

            // 3. payment: their bill goes into the drawer right away ("+1"), and the customer answers big on screen
            gm.Trays["adobo"].Add(6, 3);
            gm.Test_OpenStall();
            gm.Spawner.Spawning = false;
            var c = gm.Spawner.Test_Spawn(new Dictionary<string, int> { { "adobo", 1 } });
            Assert.IsNotNull(c);
            c.Test_SetDineIn(false);
            Time.timeScale = 5f;
            float t = 0f;
            while (c.State != CustomerState.Waiting && t < 10f) { t += Time.unscaledDeltaTime; yield return null; }
            Time.timeScale = 1f;
            int fiftiesBefore = gm.CashCount(50) + gm.CashCount(100);
            gm.Select("adobo");
            gm.ServeSelectedTo(c);
            Assert.AreEqual(Modal.Payment, gm.ActiveModal);
            gm.Payment.Test_SetPaid(96);
            yield return Look(3f);
            Assert.Greater(gm.CashCount(50) + gm.CashCount(20) + gm.CashCount(1), 0);
            gm.Payment.AskForBarya(true);
            yield return Look(8f);
            int due = gm.Payment.Test_Due;
            Assert.AreEqual(50, due);
            gm.Payment.TakeFromDrawer(50);
            gm.Payment.Test_GiveCurrent();
            yield return Look(2f);

            // 1. the avatar walks to each area you pick
            foreach (var v in new[] { CameraView.Kitchen, CameraView.Counter, CameraView.Dining, CameraView.Storage, CameraView.Kitchen })
            {
                gm.Rig.SetView(v);
                yield return Look(2f);
                var o = gm.Builder.Owner;
                Assert.IsNotNull(o, "your avatar is in the stall");
                Assert.IsTrue(o.Showing, "and visible in " + v);
            }

            // 2. cooking: the avatar at the kalan, instructions on top, bowls at the bottom (watch for ~25 s; drag to play)
            gm.Test_BuyFor("adobo");
            gm.Test_PickRecipe("adobo", 0);
            Assert.AreEqual(Modal.MiniGame, gm.ActiveModal);
            yield return Look(8f);
            for (int i = 0; i < 30 && gm.ActiveModal == Modal.MiniGame; i++)
            {
                gm.MiniGame.Tap();
                yield return Look(1.2f);
            }

            // 4. closing waits for the clean-up: a spill and a dirty table must be done first
            var spill = gm.Builder.SpawnLitter(gm.Builder.OwnerSpot(CameraView.Dining, out _) + Vector3.right * 0.6f);
            gm.Rig.SetView(CameraView.Dining);
            gm.Spawner.ClearAll();
            gm.Test_EndLunch();
            yield return Look(6f);
            Assert.AreEqual(Phase.Service, gm.CurrentPhase, "the day summary waits for the clean-up");
            Assert.Greater(gm.CleanupLeft, 0);
            gm.Builder.SweepLitter(spill);
            gm.WashPlates(true);
            foreach (var tb in gm.Builder.Tables) { foreach (var s in gm.Builder.Seats) if (s.dirty) gm.Builder.CleanSeat(s); gm.Builder.WipeTable(tb); }
            t = 0f;
            while (gm.CurrentPhase != Phase.Closing && t < 10f) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(Phase.Closing, gm.CurrentPhase, "all clean: the day summary opens");
            yield return Look(3f);
        }
    
        [UnityTest]
        public IEnumerator S02_Doors_KitchenAndBodega()
        {
            gm.EndTutorial();
            gm.Test_GoToStall();
            gm.Rig.SetView(CameraView.Kitchen);
            yield return Look(5f);        // the door in the kitchen's left wall
            var cam = Camera.main;
            var sb = new System.Text.StringBuilder("[DOORPROBE] kitchen view, left wall x=-3.84: ");
            for (float z = -1.0f; z <= 3.8f; z += 0.4f)
                foreach (float y in new[] { 0.2f, 1.0f, 1.9f })
                {
                    var v = cam.WorldToViewportPoint(new Vector3(-3.84f, y, z));
                    sb.Append($"(z{z:0.0},y{y:0.0})->({v.x:0.00},{v.y:0.00}) ");
                }
            Debug.Log(sb.ToString());
            gm.Rig.SetView(CameraView.Storage);
            yield return Look(7f);        // your avatar walks through it into the bodega
            gm.Rig.SetView(CameraView.Kitchen);
            yield return Look(7f);        // and back
            gm.Rig.SetView(CameraView.Overview);
            yield return Look(4f);        // the bodega's big front door
        }
}
}
