using UnityEngine;
using UnityEngine.SceneManagement;

namespace Carinderia
{
    /// <summary>
    /// Title screen shown before the game (and after "Quit" in the pause box): the stall and its street in the
    /// background, the Kain Na! logo, and Continue / New game / Settings / Exit.
    /// </summary>
    public partial class GameManager
    {
        /// <summary>Show the title screen when the scene starts. Tests turn this off and drive days directly.</summary>
        public static bool ShowMainMenuOnStart = true;
        public bool InMainMenu { get; private set; }
        bool menuSettings, menuConfirmNew;
        Texture2D menuLogo;
        float menuLeftAt = -10f;

        void EnterMainMenu()
        {
            InMainMenu = true;
            CurrentPhase = Phase.Palengke;   // nothing ticks: no customers, no cooking, no clock
            ActiveModal = Modal.None;
            Spawner.Spawning = false;
            Rig.SetView(CameraView.Overview, true);
            Time.timeScale = 1f;
            menuSettings = menuConfirmNew = false;
            menuShownAt = Time.unscaledTime;   // the title comes in (GameManager.Transitions.cs)
        }

        bool HasProgress => Data != null && (Data.day > 1 || System.IO.File.Exists(SavePath));

        /// <summary>Opened from the pause box during a day: the title screen over the frozen game.
        /// "Continue" picks the day up exactly where it was (nothing is lost).</summary>
        bool menuMidGame;

        public void OpenMainMenuFromGame()
        {
            quitPrompt = false;
            settingsOpen = false;
            menuMidGame = true;
            InMainMenu = true;
            menuSettings = menuConfirmNew = menuHandbook = false;
            Time.timeScale = 0f;   // the day waits
            menuShownAt = Time.unscaledTime;
            Sfx.Play("tap");
        }

        void ContinueFromMenu()
        {
            if (menuMidGame)
            {
                menuMidGame = false;
                InMainMenu = false;
                menuLeftAt = Time.unscaledTime;
                Time.timeScale = 1f;
                Sfx.Play("tap");
                return;
            }
            InMainMenu = false;
            menuLeftAt = Time.unscaledTime;
            Sfx.Play("tap");
            StartDay();
        }

        void NewGameFromMenu()
        {
            if (menuMidGame)
            {   // a day is in progress: start clean from a fresh scene
                menuMidGame = false;
                Time.timeScale = 1f;
                ResetSave();
                ShowMainMenuOnStart = false;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                return;
            }
            InMainMenu = false;
            menuLeftAt = Time.unscaledTime;
            Sfx.Play("tap");
            ResetSave();          // wipes the save and starts day 1 (with the guide)
        }

        /// <summary>Pause box "Quit": back to the title screen. Mid-day, the day is thrown away (as before),
        /// so the scene reloads from the last save.</summary>
        public void QuitToMainMenu()
        {
            bool midDay = CurrentPhase == Phase.Prep || CurrentPhase == Phase.Service || CurrentPhase == Phase.Closing;
            if (!midDay) SaveGame();
            Time.timeScale = 1f;
            ShowMainMenuOnStart = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void UpdateMainMenu()
        {
            if (TapInput.BackPressed())
            {
                if (menuHandbook) { menuHandbook = false; return; }
                if (menuSettings || menuConfirmNew) { menuSettings = menuConfirmNew = false; return; }
                if (menuMidGame) { ContinueFromMenu(); return; }   // back = back to the game
                Application.Quit();
            }
        }

        void DrawMainMenu(float w)
        {
            // soft dark band behind the menu so it reads over the busy street
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.18f, 0.12f, 0.08f, 0.35f), 2f, 2));
            if (menuHandbook) { DrawHandbook(w); return; }
            DrawMenuFloaters(w);
            if (menuLogo == null) menuLogo = Resources.Load<Texture2D>("CarinderiaUI/menu_logo");
            // The logo gives way so the buttons always fit above the version line (Big text makes the screen shorter).
            float buttonsH = menuSettings ? 3f * 78f : 86f + 16f + 78f + 16f + 68f;
            float lh = Mathf.Min(Mathf.Min(760f, w * 0.6f) * 0.5f, VirtualHeight - 44f - 28f - buttonsH);
            lh = Mathf.Max(lh, 90f);
            float lw = lh * 2f;
            if (menuLogo != null)
                GUI.DrawTexture(MenuLogoRect(new Rect(w / 2f - lw / 2f, 20f, lw, lh)), menuLogo, ScaleMode.ScaleToFit, true);
            else
                GUI.Label(MenuLogoRect(new Rect(0, 60f, w, 120f)), "Kain Na!", UiKit.Label(96, UiKit.Orange, TextAnchor.MiddleCenter, true));

            float bw = 420f, bh = 78f, gap = 16f, x = w / 2f - bw / 2f, y = 20f + lh + 8f;
            if (menuConfirmNew) { DrawNewGameConfirm(w); return; }
            if (menuShare) { DrawShare(w); return; }
            if (menuSettings) { DrawMenuSettings(w, x, y, bw); return; }

            if (HasProgress)
            {
                if (GUI.Button(MenuRow(new Rect(x, y, bw, bh + 8f), 0), (menuMidGame ? Lang.T("Bumalik sa laro  ·  Araw ", "Back to game  ·  Day ") : Lang.T("Ituloy  ·  Araw ", "Continue  ·  Day ")) + Data.day,
                               UiKit.Button(UiKit.Green, menuMidGame ? 28 : 32)))
                    ContinueFromMenu();
                y += bh + 8f + gap;
                if (GUI.Button(MenuRow(new Rect(x, y, bw, bh), 1), Lang.T("Bagong laro", "New game"), UiKit.Button(UiKit.Orange, 28)))
                { menuConfirmNew = true; Sfx.Play("tap"); }
            }
            else if (GUI.Button(MenuRow(new Rect(x, y, bw, bh + 8f), 0), Lang.T("Maglaro!", "Play!"), UiKit.Button(UiKit.Green, 34)))
                NewGameFromMenu();
            MenuInEnd();
            y += bh + gap;
            // Small menu buttons: the word shrinks to fit on one line ("Settings" used to wrap to "Setting / s").
            bool SmallButton(Rect r, string text, Color c, int size)
            {
                var st = new GUIStyle(UiKit.Button(c, size)) { wordWrap = false };
                return GUI.Button(r, text, FitLabelPublic(st, text, r.width - 10f, 13));
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            // In a browser there is nothing to quit to (closing the tab does that): Gabay, Settings and Share share the row.
            float third = (bw - 2f * gap) / 3f;
            if (SmallButton(MenuRow(new Rect(x, y, third, bh - 10f), 2), Lang.T("Gabay", "Guide"), UiKit.Orange, 22)) OpenHandbook();
            if (SmallButton(MenuRow(new Rect(x + third + gap, y, third, bh - 10f), 3), "Settings", UiKit.Blue, 22))
            { menuSettings = true; Sfx.Play("tap"); }
            if (SmallButton(MenuRow(new Rect(x + 2f * (third + gap), y, third, bh - 10f), 4), Lang.T("I-share", "Share"), UiKit.Green, 22)) OpenShare();
#else
            float q4 = (bw - 3f * gap) / 4f;
            if (SmallButton(MenuRow(new Rect(x, y, q4, bh - 10f), 2), Lang.T("Gabay", "Guide"), UiKit.Orange, 20)) OpenHandbook();
            if (SmallButton(MenuRow(new Rect(x + q4 + gap, y, q4, bh - 10f), 3), "Settings", UiKit.Blue, 20))
            { menuSettings = true; Sfx.Play("tap"); }
            if (SmallButton(MenuRow(new Rect(x + 2f * (q4 + gap), y, q4, bh - 10f), 4), Lang.T("I-share", "Share"), UiKit.Green, 20)) OpenShare();
            if (SmallButton(MenuRow(new Rect(x + 3f * (q4 + gap), y, q4, bh - 10f), 4), Lang.T("Lumabas", "Exit"), UiKit.Gray, 20))
                Application.Quit();
#endif
            MenuInEnd();

            // Hidden tester tool: tap the version number 7 times -> max out the store (for trying the restaurant).
            var vr = new Rect(w / 2f - 80f, VirtualHeight - 44f, 160f, 38f);
            if (GUI.Button(vr, "v" + Application.version, UiKit.Label(16, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter)))
            {
                versionTaps = Time.unscaledTime - versionTapAt > 2f ? 1 : versionTaps + 1;
                versionTapAt = Time.unscaledTime;
                if (versionTaps >= 7) { versionTaps = 0; MaxOutStoreForTesting(); }
            }
        }

        void DrawMenuSettings(float w, float x, float y, float bw)
        {
            // two columns so all of it fits on a short (Big text) screen
            float bh = 66f, gap = 12f, cw = bw, left = w / 2f - cw - gap / 2f, right = w / 2f + gap / 2f;
            if (GUI.Button(new Rect(left, y, cw, bh), Sfx.Muted ? Lang.T("Tunog: OFF", "Sound: OFF") : Lang.T("Tunog: ON", "Sound: ON"),
                           UiKit.Button(Sfx.Muted ? UiKit.Gray : UiKit.Green, 24))) { Sfx.Muted = !Sfx.Muted; Sfx.Play("tap"); }
            if (GUI.Button(new Rect(right, y, cw, bh), Music.Off ? Lang.T("Musika: OFF", "Music: OFF") : Lang.T("Musika: ON", "Music: ON"),
                           UiKit.Button(Music.Off ? UiKit.Gray : UiKit.Purple, 24))) { Music.Off = !Music.Off; Sfx.Play("tap"); }
            y += bh + gap;
            if (GUI.Button(new Rect(left, y, cw, bh), Lang.English ? "English  |  fil" : "Filipino  |  en", UiKit.Button(UiKit.Blue, 24)))
                Lang.English = !Lang.English;
            if (GUI.Button(new Rect(right, y, cw, bh), Lang.T("Magpadala ng puna", "Send feedback"), UiKit.Button(UiKit.Teal, 24)))
                OpenFeedback();
            y += bh + gap;
            if (GUI.Button(new Rect(left, y, cw, bh), BatterySaverLabel, UiKit.Button(BatterySaver ? UiKit.DarkGreen : UiKit.Gray, 24)))
            { BatterySaver = !BatterySaver; Sfx.Play("tap"); }
            if (GUI.Button(new Rect(right, y, cw, bh), Lang.T("Bumalik", "Back"), UiKit.Button(UiKit.Orange, 24)))
                menuSettings = false;
        }

        int versionTaps;
        float versionTapAt;

        /// <summary>Tester shortcut (version number x7 on the title screen): every upgrade, permit, staff and recipe.</summary>
        public void MaxOutStoreForTesting()
        {
            var d = Data;
            d.burners = 3; d.kitchenExt = true;
            d.extraTable = true; d.diningExt = true;
            d.counterSlots = 4; d.hasFan = true; d.hasSignage = true;
            d.renovated = true; d.restaurant = true; d.building = ""; d.buildDaysLeft = 0;
            d.staffCleaner = d.staffStocker = d.staffCook = d.staffWaiter = true;
            d.staffServer = d.staffCashier = d.staffHeadCook = true;
            d.decorPlants = d.decorTv = d.decorLights = true;
            d.hasExtinguisher = true;
            d.dishRack = true; d.hasSteamer = d.hasFridge = d.bigTank = true;
            d.gas = 200f;
            foreach (var id in new[] { "barangay", "business", "dti", "sanitary", "fire" }) if (!d.permits.Contains(id)) d.permits.Add(id);
            d.permitApps.Clear();
            foreach (var r in GameDatabase.Recipes) if (!d.unlockedRecipes.Contains(r.id)) d.unlockedRecipes.Add(r.id);
            d.money = Mathf.Max(d.money, 0) + 50000;
            d.reputation = Mathf.Max(d.reputation, 4.8f);
            d.totalServed = Mathf.Max(d.totalServed, 500);
            d.tutorialDone = true;
            if (d.day < 2) d.day = 2;
            GameDatabase.PriceMultiplier = RenovationPriceMultiplier;
            SaveGame();
            Sfx.Play("unlock");
            Toast(Lang.T("Test mode: kumpleto na ang lahat ng upgrade!", "Test mode: everything is upgraded! Tap Continue."));
            // rebuild the stall with everything on
            Builder.ApplyUpgrades(Data);
            InitCameraViews();
        }

        void DrawNewGameConfirm(float w)
        {
            Rect r = new Rect(w / 2f - 330f, VirtualHeight / 2f - 120f, 660f, 300f);
            UiKit.PanelWithHeader(r, Lang.T("Bagong laro?", "Start a new game?"), null, UiKit.Orange, "store", false);
            GUI.Label(new Rect(r.x + 32f, r.y + 112f, r.width - 64f, 80f),
                      Lang.T("Mabubura ang progreso mo (Araw " + Data.day + ", pera, upgrades).", "This erases your progress (Day " + Data.day + ", money, upgrades)."),
                      sLabel);
            if (GUI.Button(new Rect(r.x + 28f, r.yMax - 100f, 280f, 72f), Lang.T("Huwag", "Cancel"), UiKit.Button(UiKit.Gray, 26)))
                menuConfirmNew = false;
            if (GUI.Button(new Rect(r.xMax - 308f, r.yMax - 100f, 280f, 72f), Lang.T("Burahin at simulan", "Erase & start"), UiKit.Button(UiKit.Red, 26)))
                NewGameFromMenu();
        }
    }
}
