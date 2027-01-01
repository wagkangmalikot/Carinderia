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
            menuSettings = menuConfirmNew = false; menuNewStep = 0;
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
            menuSettings = menuConfirmNew = menuHandbook = false; menuNewStep = 0;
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

        // ---- a fresh start asks the player's age, suggests a mode, and lets them pick either one
        int menuNewStep;            // 0 = not choosing, 1 = age, 2 = mode
        int menuAgeBand = -1;       // 0 = 4-8, 1 = 9-12, 2 = 13-17, 3 = 18+
        /// <summary>The mode picked for a new game, applied when the fresh save is made (survives a scene reload).</summary>
        public static bool? PendingEasyMode;
        public static string PendingPlayerName;
        string nameDraft = "";
        TouchScreenKeyboard nameKeyboard;
        bool newGameEasy;

        void NewGameFromMenu()
        {
            menuConfirmNew = false;
            menuNewStep = 1;
            menuAgeBand = -1;
            Sfx.Play("tap");
        }

        void StartFreshGame(bool easy)
        {
            menuNewStep = 0;
            PendingEasyMode = easy;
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

        /// <summary>New game, last step: your name. It goes on the sign out front ("KAINAN NI ALFIE"); "Start!" begins.</summary>
        void DrawNameStep(float w)
        {
            nameDraft = PollKeyboard(ref nameKeyboard, nameDraft);
            const int MaxName = 12;
            if (nameDraft.Length > MaxName) nameDraft = nameDraft.Substring(0, MaxName);
            float pw = Mathf.Min(860f, w - 40f), ph = 600f;
            var fit = BeginFit(w, ph);   // shrinks to fit with the bigger text sizes
            Rect r = new Rect(w / 2f - pw / 2f, Mathf.Max(8f, VirtualHeight / 2f - ph / 2f), pw, ph);
            UiKit.PanelWithHeader(r, Lang.T("Ano ang pangalan mo?", "What's your name?"), Lang.T("Ilalagay sa karatula ng tindahan mo", "It goes on your store's sign"), UiKit.Orange, "store", false);
            float x = r.x + 32f, cw = pw - 64f, y = r.y + 96f;

            // the name: tap the box for the phone keyboard, or use the letters below
            var field = new Rect(x, y, cw * 0.5f - 6f, 60f);
            if (UseSystemKeyboard)
            {
                if (GUI.Button(field, nameDraft.Length > 0 ? nameDraft : Lang.T("Pangalan mo", "Your name"), FieldStyle()))
                {
                    CloseKeyboard(ref nameKeyboard);
                    nameKeyboard = TouchScreenKeyboard.Open(nameDraft, TouchScreenKeyboardType.Default, false, false, false, false, Lang.T("Pangalan mo", "Your name"), MaxName);
                }
            }
            else
            {
                GUI.SetNextControlName("playerName");
                nameDraft = GUI.TextField(field, nameDraft, MaxName, FieldStyle());
            }
            // the sign out front, as it will look
            string sign = StoreNameFor(nameDraft);
            if (sign.Length == 0) sign = SaveData.DefaultStoreName;
            var board = new Rect(field.xMax + 12f, y, cw - field.width - 12f, 60f);
            GUI.Box(board, GUIContent.none, UiKit.Slice(new Color(0.93f, 0.86f, 0.7f), 12f, 12, new Color(0.6f, 0.42f, 0.26f), 5f));
            GUI.Label(board, sign, UiKit.Label(sign.Length > 15 ? 20 : 24, new Color(0.7f, 0.12f, 0.1f), TextAnchor.MiddleCenter, true));
            y += 70f;

            string typed = Keypad(new Rect(x, y, cw, r.yMax - 96f - y), nameDraft, MaxName);
            if (typed != nameDraft) { CloseKeyboard(ref nameKeyboard); nameDraft = typed; }   // the letters win over a half-open phone keyboard

            bool ok = SanitizeStoreName(nameDraft).Length > 0;
            if (GUI.Button(new Rect(x, r.yMax - 84f, 200f, 64f), Lang.T("Bumalik", "Back"), UiKit.ButtonSmall(UiKit.Gray, 22)))
            { CloseKeyboard(ref nameKeyboard); menuNewStep = 0; OpenOwnerLook(true); EndFit(fit); return; }
            GUI.enabled = ok;
            if (GUI.Button(new Rect(r.xMax - 32f - 260f, r.yMax - 84f, 260f, 64f), Lang.T("Simulan!", "Start!"), UiKit.ButtonSmall(ok ? UiKit.Green : UiKit.Gray, 26)))
            {
                GUI.enabled = true;
                CloseKeyboard(ref nameKeyboard);
                PendingPlayerName = SanitizeStoreName(nameDraft);
                EndFit(fit);
                StartFreshGame(newGameEasy);
                return;
            }
            GUI.enabled = true;
            EndFit(fit);
        }

        static readonly string[] AgeFil = { "4 - 8 taon", "9 - 12 taon", "13 - 17 taon", "18 pataas" };
        static readonly string[] AgeEn = { "4 - 8 years", "9 - 12 years", "13 - 17 years", "18 and up" };

        void DrawNewGameSteps(float w)
        {
            if (menuNewStep == 3) { DrawNameStep(w); return; }
            float pw = Mathf.Min(760f, w - 40f), ph = menuNewStep == 1 ? 470f : 500f;
            Rect r = new Rect(w / 2f - pw / 2f, Mathf.Max(20f, VirtualHeight / 2f - ph / 2f), pw, ph);
            float x = r.x + 32f, lw = pw - 64f;
            if (menuNewStep == 1)
            {
                UiKit.PanelWithHeader(r, Lang.T("Ilang taon ka na?", "How old are you?"), Lang.T("Para mapili ang tamang laro", "So we can pick the right mode"), UiKit.Orange, "store", false);
                float bh = 66f, y = r.y + 104f;
                for (int i = 0; i < 4; i++)
                {
                    if (GUI.Button(new Rect(x, y, lw, bh), Lang.T(AgeFil[i], AgeEn[i]), UiKit.Button(i < 2 ? UiKit.Pink : i == 2 ? UiKit.Teal : UiKit.Blue, 28)))
                    { menuAgeBand = i; menuNewStep = 2; Sfx.Play("tap"); }
                    y += bh + 12f;
                }
                if (GUI.Button(new Rect(x, r.yMax - 72f, 200f, 56f), Lang.T("Bumalik", "Back"), UiKit.ButtonSmall(UiKit.Gray, 22)))
                { menuNewStep = 0; Sfx.Play("tap"); }
                return;
            }
            bool suggestEasy = menuAgeBand <= 1;   // kids up to 12 start on easy
            UiKit.PanelWithHeader(r, Lang.T("Pumili ng laro", "Pick a mode"), Lang.T("Mababago mo ito anumang oras sa Settings", "You can change this any time in Settings"), UiKit.Orange, "store", false);
            float cw = (lw - 20f) / 2f, cy = r.y + 104f, chh = 270f;
            void Card(float cx, bool easy)
            {
                var c = new Rect(cx, cy, cw, chh);
                bool rec = easy == suggestEasy;
                if (rec)
                {
                    float pulse = 4f + 3f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f));
                    GUI.Box(new Rect(c.x - pulse, c.y - pulse, c.width + 2f * pulse, c.height + 2f * pulse), GUIContent.none, UiKit.Slice(new Color(1f, 0.85f, 0.3f), 22f, 22));
                }
                GUI.Box(c, GUIContent.none, UiKit.Slice(UiKit.Paper, 20f, 20, easy ? UiKit.Pink : UiKit.Blue, 3f));
                GUI.Label(new Rect(c.x, c.y + 12f, c.width, 40f), easy ? Lang.T("Madali", "Easy") : Lang.T("Normal", "Normal"),
                          UiKit.Label(32, easy ? UiKit.Pink : UiKit.Blue, TextAnchor.MiddleCenter, true));
                if (rec) GUI.Label(new Rect(c.x, c.y + 52f, c.width, 26f), Lang.T("Para sa iyo", "Suggested for you"), UiKit.Label(18, UiKit.Orange, TextAnchor.MiddleCenter, true));
                string info = easy
                    ? Lang.T("· Mas mapasensya ang customer\n· May \"Sakto na sukli\" na button\n· Walang pa-lista\n· Mas mabagal masunog ang luto",
                             "· More patient customers\n· An \"Exact change\" button\n· No pay-later\n· Food burns more slowly")
                    : Lang.T("· Totoong carinderia\n· Ikaw ang magkwenta ng sukli\n· May pa-lista at tawad\n· Mas mahirap, mas masaya!",
                             "· The real carinderia\n· You work out the change\n· Pay-later and haggling\n· Harder, more fun!");
                GUI.Label(new Rect(c.x + 18f, c.y + 84f, c.width - 36f, 120f), info, UiKit.Label(19, UiKit.Brown, TextAnchor.UpperLeft));
                if (GUI.Button(new Rect(c.x + 16f, c.yMax - 72f, c.width - 32f, 58f), Lang.T("Ito na!", "Pick this!"), UiKit.ButtonSmall(easy ? UiKit.Pink : UiKit.Blue, 24)))
                {   // last step: dress your avatar, then the game starts (GameManager.StaffLook.cs)
                    newGameEasy = easy;
                    menuNewStep = 0;
                    OpenOwnerLook(true);
                }
            }
            Card(x, true);
            Card(x + cw + 20f, false);
            if (GUI.Button(new Rect(x, r.yMax - 72f, 200f, 56f), Lang.T("Bumalik", "Back"), UiKit.ButtonSmall(UiKit.Gray, 22)))
            { menuNewStep = 1; Sfx.Play("tap"); }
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
            SpinPreview();
            if (TapInput.BackPressed())
            {
                if (TouchScreenKeyboard.visible) return;   // Android: back just closes the phone keyboard
                if (menuHandbook) { menuHandbook = false; return; }
                if (ActiveModal == Modal.StaffLook && lookForNewGame)
                {   // new game, "Itsura mo": back to picking the mode (back used to quit the game here)
                    ShowPreview(false);
                    ActiveModal = Modal.None;
                    lookForNewGame = lookOwner = false;
                    menuNewStep = 2;
                    return;
                }
                if (menuNewStep == 3) { CloseKeyboard(ref nameKeyboard); menuNewStep = 0; OpenOwnerLook(true); return; }   // name -> back to your look
                if (menuNewStep > 0) { menuNewStep--; return; }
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
            if (ActiveModal == Modal.StaffLook) { DrawStaffLookModal(w); return; }   // "Itsura mo" for a new game
            DrawMenuFloaters(w);
            if (DrawOfflineClaim(w)) return;   // offline coins waiting (GameManager.Offline.cs)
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
            if (menuNewStep > 0) { DrawNewGameSteps(w); return; }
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
            // Phones: Guide, Settings, Exit (no Share - see OnlineFeatures). Elsewhere Share sits before Exit.
            int nb = OnlineFeatures ? 4 : 3;
            float q4 = (bw - (nb - 1) * gap) / nb;
            if (SmallButton(MenuRow(new Rect(x, y, q4, bh - 10f), 2), Lang.T("Gabay", "Guide"), UiKit.Orange, 20)) OpenHandbook();
            if (SmallButton(MenuRow(new Rect(x + q4 + gap, y, q4, bh - 10f), 3), "Settings", UiKit.Blue, 20))
            { menuSettings = true; Sfx.Play("tap"); }
            if (OnlineFeatures && SmallButton(MenuRow(new Rect(x + 2f * (q4 + gap), y, q4, bh - 10f), 4), Lang.T("I-share", "Share"), UiKit.Green, 20)) OpenShare();
            if (SmallButton(MenuRow(new Rect(x + (nb - 1) * (q4 + gap), y, q4, bh - 10f), 4), Lang.T("Lumabas", "Exit"), UiKit.Gray, 20))
                Application.Quit();
#endif
            MenuInEnd();

            // Hidden tester tool: tap the version number 7 times -> max out the store (for trying the restaurant).
            // Only in the editor, test builds and the browser test version - never in the store apps.
            var vr = new Rect(w / 2f - 80f, VirtualHeight - 44f, 160f, 38f);
            if (GUI.Button(vr, "v" + Application.version, UiKit.Label(16, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter))
                && (Application.isEditor || Debug.isDebugBuild || OnlineFeatures))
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
            if (OnlineFeatures)
            {
                if (GUI.Button(new Rect(right, y, cw, bh), Lang.T("Magpadala ng puna", "Send feedback"), UiKit.Button(UiKit.Teal, 24)))
                    OpenFeedback();
                y += bh + gap;
            }
            // phones (no feedback): battery saver moves up beside the language
            float bx = OnlineFeatures ? left : right;
            if (GUI.Button(new Rect(bx, y, cw, bh), BatterySaverLabel, UiKit.Button(BatterySaver ? UiKit.DarkGreen : UiKit.Gray, 24)))
            { BatterySaver = !BatterySaver; Sfx.Play("tap"); }
            if (!OnlineFeatures) y += bh + gap;
            if (GUI.Button(new Rect(OnlineFeatures ? right : left, y, cw, bh), Lang.T("Bumalik", "Back"), UiKit.Button(UiKit.Orange, 24)))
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
            d.staffServer = d.staffCashier = d.staffHeadCook = d.staffManager = true;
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
