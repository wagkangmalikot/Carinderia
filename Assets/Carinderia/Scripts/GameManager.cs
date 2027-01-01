using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Carinderia
{
    public enum Phase { Palengke, Prep, Service, Closing, Upgrades }
    public enum Modal { None, RecipePicker, MiniGame, Payment, Order, Upgrades, Lender, StaffLook, StoreName, Story, Staff, Decor, Prep, Wash, OpenChecklist, Handbook, Listahan, Interview, Takeout, Kuwaderno, News, Phone, Bill, Share, NoRice, NoPacks }

    /// <summary>
    /// Runs one in-game day: Prep -> Service (lunch rush) -> Closing -> Upgrades -> next day.
    /// Ingredients are ordered for delivery at any time (see GameManager.Delivery.cs).
    /// Also owns money, pantry, saving and all on-screen UI (IMGUI, good enough for a gray box).
    /// </summary>
    public partial class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        /// <summary>Height of the virtual UI canvas. Smaller = everything on screen is bigger (see GameManager.UiSize.cs).</summary>
        public static float VirtualHeight { get; private set; } = 720f;
        public const float BottomBarHeight = 84f;
        public const float ServiceSeconds = 240f; // lunch: 10:30 AM -> 3:00 PM (4 real minutes)
        public const float MeriendaSeconds = 100f; // merienda rush: 3:00 PM -> 5:00 PM (when unlocked)
        const int OpenMinute = 630, ServiceGameMinutes = 270, MeriendaGameMinutes = 120;
        /// <summary>Does today's service include the 3-5 PM merienda rush? (any merienda snack unlocked)</summary>
        public bool MeriendaToday { get; private set; }
        public float ServiceLength => ServiceSeconds + (MeriendaToday ? MeriendaSeconds : 0f) + (NightToday ? NightSeconds : 0f);   // + dinner (GameManager.Life3.cs)
        float ServiceElapsed => ServiceLength - Mathf.Max(0f, ServiceTimeLeft);
        /// <summary>Lunch is over and it's merienda time (customers want snacks, not ulam).</summary>
        public bool IsMerienda => MeriendaToday && CurrentPhase == Phase.Service && ServiceTimeLeft > 0f && ServiceElapsed >= ServiceSeconds
                                  && (!NightToday || ServiceElapsed < ServiceSeconds + MeriendaSeconds);
        /// <summary>The afternoon part of the day has started (and stays so through the last customers after 5:00):
        /// what the counter shows. IsMerienda alone turns off when the clock runs out, which put the lunch trays back.</summary>
        public bool MeriendaPeriod => MeriendaToday && CurrentPhase == Phase.Service && ServiceElapsed >= ServiceSeconds
                                      && (!NightToday || ServiceElapsed < ServiceSeconds + MeriendaSeconds);
        /// <summary>Real seconds of lunch left (0 during merienda).</summary>
        public float LunchSecondsLeft => Mathf.Max(0f, ServiceSeconds - ServiceElapsed);
        /// <summary>Game minutes left in the current period (lunch, or merienda once lunch is over).</summary>
        public int LunchMinutesLeft => NightNow ? Mathf.CeilToInt(Mathf.Max(0f, ServiceTimeLeft) / NightSeconds * NightGameMinutes)
            : IsMerienda
            ? Mathf.CeilToInt(Mathf.Max(0f, ServiceSeconds + MeriendaSeconds - ServiceElapsed) / MeriendaSeconds * MeriendaGameMinutes)
            : Mathf.CeilToInt(LunchSecondsLeft / ServiceSeconds * ServiceGameMinutes);
        bool announcedMerienda;
        /// <summary>Real seconds a pot needs to be worth it: cooking + the mini-game + time to actually serve it.</summary>
        public static float SecondsToSell(RecipeDef r) => r.cookSeconds + 25f;
        bool warnedHourLeft, warnedLastCall;

        // ---------- state ----------
        public SaveData Data { get; private set; }
        public Phase CurrentPhase { get; private set; }
        public Modal ActiveModal
        {
            get => activeModal;
            set { if (activeModal != Modal.None && value == Modal.None) modalClosedAt = Time.unscaledTime; activeModal = value; }
        }
        Modal activeModal;
        /// <summary>When the last panel closed. A press that lands right after (the cooking result closes by itself
        /// after 1.8 s, right over the Loan button) is the player tapping the panel, not what was under it.</summary>
        float modalClosedAt = -10f;
        bool JustClosedModal => Time.unscaledTime - modalClosedAt < 0.35f;
        public string SelectedItem { get; private set; } // recipe id or GameDatabase.RiceId

        // ---------- world refs (filled by StallBuilder) ----------
        [HideInInspector] public Camera Cam;
        [HideInInspector] public List<Burner> Burners = new List<Burner>();
        [HideInInspector] public RicePot RicePot;
        public readonly Dictionary<string, DishTray> Trays = new Dictionary<string, DishTray>();

        // ---------- helpers ----------
        public CustomerSpawner Spawner { get; private set; }
        public PaymentController Payment { get; private set; }
        public CookingMiniGame MiniGame { get; private set; }
        public StallBuilder Builder { get; private set; }
        public CameraRig Rig { get; private set; }
        public AmbientLife Ambient { get; private set; }
        public DayLight Daylight { get; private set; }

        // ---------- day stats ----------
        public float ServiceTimeLeft { get; private set; }
        public readonly HashSet<string> MenuToday = new HashSet<string>();
        int dayEarnings, dayTips, served, lost, paymentsTotal, paymentsCorrect;
        int messLeftToday;   // spills not swept by closing time
        int wagesPaidToday;
        Vector2 upgradeScroll;
        bool leftoversHandled;
        string leftoverMessage = "";
        int loanPaidToday;

        readonly Dictionary<string, int> pantry = new Dictionary<string, int>();
        readonly Dictionary<string, int> mastery = new Dictionary<string, int>();
        readonly Dictionary<string, int> cart = new Dictionary<string, int>(); // bought this palengke visit (refundable)

        Burner pickerBurner;
        string toast;
        float toastUntil;

        GUIStyle sBox, sLabel, sLabelSmall, sButton, sLabelSmallButton, sBigButton, sTitle, sWorldLabel;

        public static string SaveFileName = "carinderia_save.json"; // tests use a different file
        string SavePath => Path.Combine(Application.persistentDataPath, SaveFileName);
        // UI lives inside the phone's safe area (no notch / rounded corners / home bar).
        static Rect SafeRect
        {
            get
            {
                Rect sa = Screen.safeArea;
                return (sa.width < 1f || sa.height < 1f) ? new Rect(0, 0, Screen.width, Screen.height) : sa;
            }
        }
        float S => SafeRect.height / VirtualHeight;
        float VW => SafeRect.width / S;
        bool quitPrompt;

        // Auto-start in any scene of this project when you press Play (nothing to set up).
        // To stop a scene from starting the game, add a GameObject named "NoCarinderia" to it.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStart()
        {
            if (Instance != null) return;
            if (GameObject.Find("NoCarinderia") != null) return;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.StartsWith("InitTestScene")) return; // Test Runner
            if (FindFirstObjectByType<GameManager>() != null) return;
            new GameObject("GameManager").AddComponent<GameManager>();
        }

        // =====================================================================
        // Lifecycle
        // =====================================================================
        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Lang.Fill = FillNames;   // {ka} -> "Kuya Alfie" / "Ate Alfie" in dialogue (GameManager.Looks.cs)
#if UNITY_WEBGL && !UNITY_EDITOR
            // Browsers: -1 lets the page's own animation frame drive the game. Any fixed number makes Unity fall back
            // to a timer, which stutters badly on iPhone / iPad Safari.
            Application.targetFrameRate = -1;
            Performance.ApplyWebQuality();
#else
            Application.targetFrameRate = 60;
#endif
            // Landscape either way up; screen stays on while playing.
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.orientation = ScreenOrientation.AutoRotation;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            Spawner = gameObject.AddComponent<CustomerSpawner>();
            Payment = gameObject.AddComponent<PaymentController>();
            MiniGame = gameObject.AddComponent<CookingMiniGame>();
            Builder = gameObject.AddComponent<StallBuilder>();
            Rig = gameObject.AddComponent<CameraRig>();
        }

        void Start()
        {
            LoadGame();
            CheckOfflineCoins();   // earned while the game was closed (GameManager.Offline.cs)
            Builder.Build(this);
            Builder.ApplyUpgrades(Data);
            ApplyPlating();   // trays exist now: dress them for each dish's mastery level
            RebuildDecor();
            InitCameraViews();
            if (Builder.Drawer != null) Rig.SetCashierShot(Builder.Drawer.Focus, 0.95f);
            Rig.KitchenEdgeZ = Builder.KitchenEdgeZ;
            Rig.CounterEdgeZ = Builder.CounterEdgeZ;
            Rig.StorageMinX = Builder.StorageMinX; Rig.StorageMaxX = Builder.StorageMaxX;
            Rig.StorageMinZ = Builder.StorageMinZ; Rig.StorageMaxZ = Builder.StorageMaxZ;
            Sfx.Init(gameObject);
            Music.Init(gameObject);
            Ambience.Init(gameObject);
            Ambient = gameObject.AddComponent<AmbientLife>();
            gameObject.AddComponent<FoodFx>();   // steam over hot food, oil sparks from the frying pan
            Daylight = gameObject.AddComponent<DayLight>();
            Daylight.Setup(Cam, new[] { new Vector3(-1.6f, 2.45f, -0.3f), new Vector3(1.6f, 2.45f, -0.3f), new Vector3(2.6f, 2.35f, -3.0f) });
            if (ShowMainMenuOnStart) EnterMainMenu();
            else StartDay();
        }

        void Update()
        {
            if (Time.unscaledTime >= offlineNextCheck) CheckOfflineCoins();
            UpdatePower();   // frame rate and screen-awake by what's on screen (GameManager.Battery.cs)
            UpdateMemories();   // scrapbook milestones (GameManager.Scrapbook.cs)
            if (Builder != null && Rig != null) Builder.UpdateForView(Rig.View);   // signboard / sign lettering per view
#if UNITY_EDITOR
            // Store screenshots: F9 in Play mode saves the Game view to "Claude outputs/store" (editor only).
            if (Input.GetKeyDown(KeyCode.F9))
            {
                System.IO.Directory.CreateDirectory("Claude outputs/store");
                string shot = "Claude outputs/store/shot_" + System.DateTime.Now.ToString("HHmmss") + ".png";
                ScreenCapture.CaptureScreenshot(shot);
                Debug.Log("[Kain Na] Screenshot: " + shot);
            }
#endif
            if (InMainMenu) { UpdateMainMenu(); return; }
            if (TapInput.BackPressed())
            {
                if (photoMode) ClosePhotoMode();   // back leaves photo mode first
                else SetQuitPrompt(!quitPrompt);
            }
            if (quitPrompt) return;

            UpdateTutorial();
            UpdateLoanScene();
            UpdateAutoWash();
            UpdateOpenTask();   // opening checklist: a task being acted out
            UpdateGate();       // rolling door + SARADO/BUKAS sign (GameManager.Gate.cs)
            UpdateOwner();      // your avatar walks to the area you're looking at (GameManager.Gate.cs)
            UpdateOwnerSweat(); // ...and wipes its sweat in the rush (GameManager.Looks.cs)
            UpdateLife();       // weather, spoilage, inspection, takeout, street sounds (GameManager.Life.cs)
            CheckSoldOutOrders();
            SpinPreview();
            if (CurrentPhase == Phase.Prep || CurrentPhase == Phase.Service)
            {
                if (DecorMode) UpdateDecor();
                else
                {
                    // free look in the close-ups: a drag that starts over the 3D world moves the camera
                    bool overWorld = ActiveModal == Modal.None && !openTaskManual && !TutorialBlocking && !feedbackOpen && !closeEarlyPrompt
                                     && TapInput.Pointer(out Vector2 pp, out _, out _, out _) && !TapIsOnHud(ScreenToGui(pp));
                    if (photoMode) UpdatePhotoMode();   // GameManager.Photo.cs: look around, no taps on the stall
                    else
                    {
                        Rig.UpdateFreeLook(overWorld);
                        HandleWorldTap();
                    }
                }
                UpdateDeliveries();
            }

            // Crowd murmur grows with the number of customers; music speeds up a touch for the busy bits
            Ambience.Tick(CurrentPhase == Phase.Service && Time.timeScale > 0f ? Spawner.ActiveCount : 0);
            Music.SetRush(CurrentPhase == Phase.Service && (TodayEvent != DayEvent.None || (ServiceTimeLeft > 0f && ServiceTimeLeft < 30f)));

            if (CurrentPhase == Phase.Service)
            {
                ServiceTimeLeft -= Time.deltaTime;
                if (!warnedHourLeft && LunchSecondsLeft > 0f && LunchSecondsLeft < ServiceSeconds * 60f / ServiceGameMinutes)
                {
                    warnedHourLeft = true;
                    Toast(MeriendaToday
                        ? Lang.T("1 oras na lang ang tanghalian! Merienda sa 3:00 - maghanda ng turon at banana cue.", "1 hour of lunch left! Merienda starts at 3:00 - get turon and banana cue ready.")
                        : Lang.T("1 oras na lang ang tanghalian! Lutuin lang ang kaya pang ibenta.", "1 hour of lunch left! Only cook what you can still sell."));
                }
                if (MeriendaToday && !announcedMerienda && IsMerienda)
                {
                    announcedMerienda = true;
                    Sfx.Play("bell", 0.7f);
                    Toast(Lang.T("Merienda na! Turon, banana cue at inumin - may bumibili pa rin ng tirang ulam.", "Merienda time! Snacks and drinks sell now - and some still buy the lunch ulam."));
                }
                if (!warnedLastCall && ServiceTimeLeft > 0f && ServiceTimeLeft < 20f)
                {
                    warnedLastCall = true;
                    Sfx.Play("bell", 0.6f);
                    Toast(Lang.T("Huling tawag! Wala nang oras magluto - ibenta na lang ang nasa display.", "Last call! No time left to cook - just sell what's on display."));
                }
                if (ServiceTimeLeft <= 0f)
                {
                    ServiceTimeLeft = 0f;
                    Spawner.Spawning = false;
                    if (Spawner.ActiveCount == 0 && ActiveModal == Modal.None)
                    {
                        // The 5-6 collector rides in for the day's hulog before the stall closes.
                        if (CollectorVisiting || (LenderDueToday && !lenderCollectedToday)) WaitForCollector();
                        else EnterClosing();
                    }
                }
            }
        }

        /// <summary>
        /// Pop up the pause box when the player switches apps mid-day, so they come back to a paused game
        /// instead of angry customers. The pause button and the phone's back button also pause.
        /// </summary>
        public static bool AutoPauseOnAppSwitch = true;

        void OnApplicationQuit() => CheckOfflineCoins();

        void OnApplicationPause(bool paused)
        {
            if (Data != null) CheckOfflineCoins();   // leaving: note the time. Coming back: count the time away.
            // Only save between days. Quitting mid-day restarts that day from the last save.
            if (paused && (CurrentPhase == Phase.Palengke || CurrentPhase == Phase.Upgrades))
                SaveGame();
            // Switching apps mid-day: come back to a paused game instead of angry customers.
            if (AutoPauseOnAppSwitch && paused && (CurrentPhase == Phase.Prep || CurrentPhase == Phase.Service))
                SetQuitPrompt(true);
        }

        // =====================================================================
        // Phases
        // =====================================================================
        void StartDay()
        {
            CurrentPhase = Phase.Prep;
            ActiveModal = Modal.None;
            ResetOpeningChecklist();
            Rig.SetView(CameraView.Overview, true);
            cart.Clear();
            MenuToday.Clear();
            SelectedItem = null;
            dayEarnings = dayTips = served = lost = paymentsTotal = paymentsCorrect = 0;
            messLeftToday = 0;
            wagesPaidToday = 0;
            leftoversHandled = false;
            leftoverMessage = "";
            loanPaidToday = 0;
            lenderCollectedToday = false;
            lenderPaidToday = 0;
            lenderShortToday = false;
            PickDailyGoal();
            SetupDayEvent();
            StartLifeDay();           // weather, holidays, staff life, takeout calls (GameManager.Life.cs)
            MarketNewsToast();
            ApplyMorningProgress();   // finished construction opens today; approved permits announced
            TakeLeftoversFromFridge();
            AgeFridgeLeftovers();     // day-old: closer to spoiling
            coldToastShown = false;
            loanSceneOn = false; rajArrived = false; sukiCheckAfterLender = false; storyLines = null;
            // Not enough money to cook the first time? Mang Kanor (5-6) rides in, introduces himself and offers a loan
            // (the suki vendor still steps in if the player says no). Once only: afterwards the player taps Loan.
            // The guide day and an unpaid 5-6 loan skip the scene.
            bool brokeScene = LoanScenes && !Data.lenderIntroSeen && Data.money < CheapestBatchCost() && Data.lenderOwed == 0 && Data.day > 1 && !TutorialActive;
            if (!brokeScene) CheckSukiLoan();
            if (!Data.tutorialDone && !TutorialActive && Data.day == 1) StartTutorial();   // new players only (Settings > Replay guide for others)
            else if (!Data.tutorialDone && !TutorialActive && Data.day == 2) StartTutorialAtLoan();   // came back after day 1: finish the guide
            DeliverMorningOrder();
            bool canCook = UnlockedRecipes.Any(r => BatchesPossible(r) > 0);
            if (Builder.DeliveryBoxes.Count > 0)
                Toast(Lang.T("Dumating na ang order mo kagabi! Tap ang Bodega at tap ang kahon.", "Last night's order is here! Tap Storage, then tap the box."));
            else if (!canCook)
                Toast(Lang.T("Walang sangkap. Tap ang \"Umorder\" para magpa-deliver.", "No ingredients. Tap \"Order\" to get a delivery."));
            else
                Toast(Lang.T("Tap ang kusina para lumapit, tapos tap ang kalan para magluto.", "Tap the kitchen to zoom in, then tap a stove to cook."));
            AnnounceDayEvent();
            if (!TutorialActive) AnnounceLookUnlocks();   // new outfits / hats (GameManager.Looks.cs)
            if (!brokeScene) ShowMorningNews(); else collectingNews = false;   // one morning report (GameManager.Life3.cs)
            if (brokeScene) StartLoanScene(true);
        }

        // =====================================================================
        // Suki loan: stops the player getting stuck with no money and nothing to cook
        // =====================================================================
        /// <summary>Cheapest cost to make one more batch of any unlocked recipe, using what's already in the pantry.</summary>
        public int CheapestBatchCost()
        {
            int best = int.MaxValue;
            foreach (var r in UnlockedRecipes)
            {
                int cost = 0;
                foreach (var kv in r.ingredients)
                {
                    int missing = Mathf.Max(0, kv.Value - GetPantry(kv.Key));
                    cost += missing * PriceOf(GameDatabase.GetIngredient(kv.Key));
                }
                best = Mathf.Min(best, cost);
            }
            return best == int.MaxValue ? 0 : best;
        }

        void CheckSukiLoan()
        {
            // Safety net: whenever the player can't afford a single batch, the suki vendor tops them up, even if
            // they already owe her, so the game can never get stuck with no money and no food.
            if (Data.money >= CheapestBatchCost()) return;
            Data.loan += GameDatabase.SukiLoanAmount;
            Data.money += GameDatabase.SukiLoanAmount;
            Toast(Lang.T("Pinautang ka ng suki mong tindera: +" + GameDatabase.Peso(GameDatabase.SukiLoanAmount) + ". Babayaran mula sa benta.",
                         "Your suki vendor lent you " + GameDatabase.Peso(GameDatabase.SukiLoanAmount) + ". You'll pay it back from your sales."));
        }

        /// <summary>At closing, half of today's sales go to the loan.</summary>
        void RepaySukiLoan()
        {
            loanPaidToday = 0;
            if (Data.loan <= 0) return;
            int pay = Mathf.Min(Data.loan, Mathf.Max(0, (dayEarnings + dayTips) / 2));
            pay = Mathf.Min(pay, Data.money);
            Data.loan -= pay;
            Data.money -= pay;
            loanPaidToday = pay;
        }

        void GoToStall()
        {
            cart.Clear();
            CurrentPhase = Phase.Prep;
            Toast(Lang.T("Tap ang kusina para lumapit, tapos tap ang kalan para magluto at ang kaldero para magsaing.", "Tap the kitchen to zoom in, then tap a stove to cook and the rice pot to cook rice."));
        }

        void OpenStall()
        {
            CurrentPhase = Phase.Service;
            if (!floatSetToday) SetDefaultFloat();   // the cashier (or day 1) set out the usual change
            MeriendaToday = GameDatabase.Recipes.Any(r => r.merienda && IsUnlocked(r.id));
            ServiceTimeLeft = ServiceLength;
            warnedHourLeft = warnedLastCall = announcedMerienda = false;
            Spawner.Begin(Data.ServingSpots);
            visitGroups.Clear(); visitGuestOf.Clear();
            SetupRush();   // maybe a jeepney full of hungry passengers today (GameManager.Visits.cs)
            Toast(Lang.T("Bukas na! Lumapit sa kahera, tap ang ulam o kanin, tapos tap ang customer.", "We're open! Zoom to the counter, tap a dish or the rice, then tap a customer."));
        }

        // ---- clean up before the day summary: plates cleared, tables wiped, spills swept, dishes washed
        bool closingWaitClean;
        float cleanToastAt = -100f;
        /// <summary>What's still dirty after the last customer (0 = all clean).</summary>
        public int CleanupLeft => Builder == null ? 0 : Builder.DiningTasks + (RealisticProgress ? sinkPlates : 0);
        bool CleanupPending => RealisticProgress && !TutorialActive && CleanupLeft > 0;   // (tests run without realism)

        /// <summary>Lunch is over and everyone has left: close, but only once the stall is clean.</summary>
        void EnterClosing()
        {
            if (CurrentPhase != Phase.Service) return;
            if (CleanupPending)
            {
                if (!closingWaitClean || Time.unscaledTime - cleanToastAt > 25f)
                {
                    cleanToastAt = Time.unscaledTime;
                    Sfx.Play("bell", 0.5f);
                    Toast(Lang.T("Tapos na ang tanghalian! Linisin muna ang mesa, sahig at pinggan bago magsara.",
                                 "Lunch is over! Clean the tables, floor and dishes before closing."));
                }
                closingWaitClean = true;
                return;
            }
            closingWaitClean = false;
            ForceEnterClosing();
        }

        /// <summary>The banner while closing waits for the cleanup: what's left, and where.</summary>
        bool CleanupBannerUp => closingWaitClean && CurrentPhase == Phase.Service && ActiveModal == Modal.None;

        void DrawCleanupBanner(float w)
        {
            if (!CleanupBannerUp) return;
            int plates = 0, tables = 0;
            foreach (var t in Builder.Tables) { plates += t.DirtyPlates; if (t.stained) tables++; }
            int spills = Builder.LitterCount, sink = RealisticProgress ? sinkPlates : 0;
            var parts = new System.Collections.Generic.List<string>();
            if (plates > 0) parts.Add(Lang.T("ligpitin " + plates + " pinggan", "clear " + plates + (plates == 1 ? " plate" : " plates")));
            if (tables > 0) parts.Add(Lang.T("punasan " + tables + " mesa", "wipe " + tables + (tables == 1 ? " table" : " tables")));
            if (spills > 0) parts.Add(Lang.T("walisin " + spills + " kalat", "sweep " + spills + (spills == 1 ? " spill" : " spills")));
            if (sink > 0) parts.Add(Lang.T("hugasan " + sink + " pinggan", "wash " + sink + (sink == 1 ? " dish" : " dishes")));
            string msg = Lang.T("Bago magsara: ", "Before closing: ") + string.Join(", ", parts);
            float bw = Mathf.Min(900f, w - 40f);
            // Up in the goal pill's row (the goal is hidden meanwhile): lower down it covered the dining tables'
            // "Wipe table" buttons.
            var r = new Rect(w / 2f - bw / 2f, M + TopH + 4f, bw, 46f);
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 4f);
            GUI.Box(r, GUIContent.none, UiKit.Slice(new Color(1f, 0.93f, 0.6f, pulse), 22f, 22, UiKit.Orange, 3f));
            GUI.Label(new Rect(r.x + 16f, r.y, r.width - 32f, r.height), msg, FitLabelPublic(UiKit.Label(22, UiKit.Brown, TextAnchor.MiddleCenter, true), msg, r.width - 32f, 14));
        }

        void ForceEnterClosing()
        {
            closingWaitClean = false;
            ReceiveAllDeliveries();
            foreach (var b in Burners)
                if (b.gameObject.activeInHierarchy) b.ForceFinishToTray();
            Spawner.ClearAll();
            Sfx.Play("day_end");
            Rig.SetView(CameraView.Overview);
            // Spills left on the floor at closing hurt the stall's reputation.
            messLeftToday = Builder.LitterCount;
            if (messLeftToday > 0) ChangeReputation(-0.05f * messLeftToday);
            Data.cleanDays = messLeftToday > 0 ? 0 : Data.cleanDays + 1;   // for the sanitary permit
            PayWages();
            Builder.ResetSeats();
            ActiveModal = Modal.None;
            SelectedItem = null;
            SettleGoalAndCozy();
            RepaySukiLoan();
            CollectLenderHulog();
            EndLifeDay();             // takeout pick-up, bills, the day in the kuwaderno
            CurrentPhase = Phase.Closing;
        }

        void FinishClosing()
        {
            // Leftover ulam not sold or given away is thrown out (with a fridge it keeps for tomorrow).
            StoreLeftoversInFridge();
            foreach (var t in Trays.Values) t.Clear();
            sinkPlates = 0;   // the dishes get done at closing
            RicePot.ResetPot();

            // Perishables spoil overnight, unless there's a fridge.
            if (!Data.HasFridge)
                foreach (var ing in GameDatabase.Ingredients)
                    if (ing.perishable) pantry[ing.id] = 0;

            AdvancePermitsAndBuilding();   // permits approved overnight, builders keep working
            Data.day++;
            CurrentPhase = Phase.Upgrades;
            SaveGame();
        }

        // =====================================================================
        // World input
        // =====================================================================
        /// <summary>While paying, taps on the 3D cash drawer add that coin/bill to the change.</summary>
        void HandleDrawerTap()
        {
            if (!TapInput.GetTapDown(out Vector2 pos)) return;
            if (Payment.IsOnPanel(ScreenToGui(pos))) return;
            if (!Physics.Raycast(Cam.ScreenPointToRay(pos), out RaycastHit hit, 200f)) return;
            var item = hit.collider.GetComponent<CashItem>();
            if (item != null) Payment.TakeFromDrawer(item.value);
        }

        Vector2 worldPressAt;
        float worldPressTime;
        bool worldPressValid;

        void HandleWorldTap()
        {
            if (ActiveModal == Modal.Payment) { HandleDrawerTap(); return; }
            if (openTaskManual && (openTaskDoing == null || !openTaskActing)) openTaskManual = false;   // a stuck job: let taps through
            if (ActiveModal != Modal.None || openTaskManual) return;   // a hands-on morning job is up
            // A world tap happens when the finger lifts without having dragged (drags move the camera instead).
            if (!TapInput.Pointer(out Vector2 pos, out bool pDown, out _, out bool pUp)) return;
            // A press that starts on a button or bubble is never a world tap: a "Zzz" bubble is gone as soon as it's
            // pressed, and checking only on release then saw empty floor there and zoomed in.
            if (pDown) { worldPressAt = pos; worldPressTime = Time.unscaledTime; worldPressValid = !JustClosedModal && !TapIsOnHud(ScreenToGui(pos)); }
            if (!pUp || !worldPressValid) return;
            worldPressValid = false;
            if (Rig.WasDrag || (pos - worldPressAt).magnitude > 20f * Mathf.Max(1f, Screen.height / 720f)) return;
            pos = worldPressAt;
            if (Time.unscaledTime - menuLeftAt < 0.5f) return;   // the tap that pressed Continue isn't a world tap

            Vector2 gui = ScreenToGui(pos);
            if (TapIsOnHud(gui)) return;
            var tagHit = Rig.FacingCustomers ? TagTapAt(gui) : null;
            if (tagHit != null)   // tapped a food's name tag on the counter: same as tapping that food
            {
                var at = WorldPoint(tagHit.transform.position);
                if (!TutorialAllows(gui) && !(at.HasValue && TutorialAllows(at.Value))) { TutorialBlockedTap(); return; }
                tagHit.Tap();
                return;
            }
            if (!TutorialAllows(gui)) { TutorialBlockedTap(); return; }

            Ray ray = Cam.ScreenPointToRay(pos);
            Vector3 point;
            if (Physics.Raycast(ray, out RaycastHit hit, 200f))
            {
                // The tap boxes are padded (easier to hit), so side-by-side things overlap: a tap on one pot could land
                // in the next pot's box first (you got "what will you cook?" for a pot already cooking, and the rice
                // pot couldn't be tapped at all). Of everything under the finger, take the one nearest the finger.
                var t = NearestTappable(ray, pos) ?? hit.collider.GetComponentInParent<Tappable>();
                if (t != null)
                {
                    // Zoom in first: from the whole-stall view (or another area) a tap only moves the camera.
                    Vector3 at = t.transform.position;
                    if (Rig.CanInteract(at)) t.Tap();
                    else Rig.SetView(Rig.AreaOf(at));   // zoom to that area first
                    return;
                }
                point = hit.point;
            }
            else if (new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float dist)) point = ray.GetPoint(dist);
            else return;

            // Tapped an empty spot: from the whole-stall view, zoom into that area. Zoomed in: nothing
            // happens (use the Zoom out button).
            Rig.ZoomToward(point);
        }

        readonly RaycastHit[] tapHits = new RaycastHit[24];

        /// <summary>Of all the tappable things the ray passes through, the one whose middle is closest to the finger
        /// on screen (ties: the nearer one).</summary>
        Tappable NearestTappable(Ray ray, Vector2 screenPos)
        {
            int n = Physics.RaycastNonAlloc(ray, tapHits, 200f);
            Tappable best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var t = tapHits[i].collider.GetComponentInParent<Tappable>();
                if (t == null || !t.isActiveAndEnabled) continue;
                Bounds b = tapHits[i].collider.bounds;   // the padded box: its middle is the middle of the thing
                Vector3 sp = Cam.WorldToScreenPoint(b.center);
                if (sp.z <= 0f) continue;
                float score = ((Vector2)sp - screenPos).sqrMagnitude + tapHits[i].distance * 0.01f;
                if (score < bestScore) { bestScore = score; best = t; }
            }
            return best;
        }

        // ---- HUD layout ------------------------------------------------------------------------
        // Laid out from the "Kain Na! - Final game UI" mockups (390 px tall phone) scaled by K.
        static float K => VirtualHeight / 390f;
        static float M => 10f * K;                         // screen margin
        static float TopH => 44f * K;                      // round top-bar buttons
        float VWNow => VW;
        Rect PauseRect => new Rect(M, M, TopH, TopH);
        Rect SettingsRect => new Rect(VWNow - M - TopH, M, TopH, TopH);
        Rect RightColumn => new Rect(VWNow - M - 74f * K, 66f * K, 74f * K, 4 * 56f * K + 3 * 8f * K);
        Rect LeftSlot(int i) => new Rect(M, 66f * K + i * 74f * K, 74f * K, 64f * K);
        Rect SettingsPanelRect => new Rect(VWNow - M - 330f, M + TopH + 12f, 330f, OnlineFeatures ? 610f : 528f);
        float BottomReserved => CurrentPhase == Phase.Prep ? (62f + 10f) * K + 10f : (44f + 10f) * K + 10f;
        bool settingsOpen;

        bool TapIsOnHud(Vector2 gui)
        {
            if (feedbackOpen) return true;
            if (gui.y < M + TopH + 8f || gui.y > VirtualHeight - BottomReserved) return true;
            if (closeEarlyPrompt) return true;
            if (ActiveModal == Modal.None && TakeoutChipRect(VWNow).Contains(gui)) return true;
            if (RightColumn.Contains(gui) || LeftSlot(0).Contains(gui) || LeftSlot(1).Contains(gui) || ((CanCloseEarly || CanForceEndDay) && LeftSlot(2).Contains(gui)) || (ShowWashButton && LeftSlot(3).Contains(gui))) return true;
            if (TapOnTutorialCard(gui) || TapOnWorldButton(gui) || TapOnJobs(gui) || TapOnSukiPanel(gui)) return true;
            return settingsOpen && SettingsPanelRect.Contains(gui);
        }

        /// <summary>Right column: Kitchen / Dining / Counter / Storage, with a badge when something needs you.</summary>
        void DrawViewButtons(float w)
        {
            Rect col = RightColumn;
            float bh = 56f * K, gap = 8f * K;
            int waiting = Spawner.WaitingCount + Spawner.QueueCount;   // at the counter + lined up
            bool foodReady = Burners.Exists(b => b.gameObject.activeInHierarchy &&
                                                 (b.State == BurnerState.Done || b.State == BurnerState.Burnt));
            int mess = Builder.DiningTasks;
            int boxes = Builder.DeliveryBoxes.Count;
            ViewButton(new Rect(col.x, col.y, col.width, bh), Lang.T("Kusina", "Kitchen"), UiKit.Red, "pot", CameraView.Kitchen,
                       foodReady ? "!" : null, UiKit.Yellow);
            {   // Dining: tapped again while in a dining room, it moves on to the next one (Dining -> Hall -> 2F)
                bool inDining = IsDiningView(Rig.View);
                bool more = Rig.HasHall || Rig.HasUpstairs;
                string dLabel = Rig.View == CameraView.Hall ? Lang.T("Hall", "Hall") : Rig.View == CameraView.Upstairs ? "2F"
                              : Lang.T("Kainan", "Dining");
                if (inDining && more) dLabel += " >";
                if (UiKit.IconButton(new Rect(col.x, col.y + (bh + gap), col.width, bh), dLabel, UiKit.Teal, "table",
                                     inDining ? null : (mess > 0 ? mess.ToString() : null), UiKit.Red, inDining, 19))
                    Rig.SetView(inDining ? NextDiningView(Rig.View) : CameraView.Dining);
            }
            ViewButton(new Rect(col.x, col.y + 2 * (bh + gap), col.width, bh), Lang.T("Kahera", "Counter"), UiKit.Yellow, "basket", CameraView.Counter,
                       waiting > 0 ? waiting.ToString() : null, UiKit.Red);
            ViewButton(new Rect(col.x, col.y + 3 * (bh + gap), col.width, bh), Lang.T("Bodega", "Storage"), UiKit.Purple, "box", CameraView.Storage,
                       boxes > 0 ? boxes.ToString() : null, UiKit.Red);

            // Left column: Zoom out (the only way back to the whole stall) and, during lunch, Order.
            if (Rig.View != CameraView.Overview &&
                UiKit.IconButton(LeftSlot(0), Lang.T("Lumayo", "Zoom out"), UiKit.Card, "back", fontSize: 20))
                Rig.SetView(CameraView.Overview);
            if (CurrentPhase == Phase.Service &&
                UiKit.IconButton(LeftSlot(1), Lang.T("Umorder", "Order"), UiKit.Orange, "truck",
                                 InTransitCount > 0 ? InTransitCount.ToString() : null, UiKit.Red, fontSize: 20))
                OpenOrderScreen();
            if ((CanCloseEarly || CanForceEndDay) &&
                UiKit.IconButton(LeftSlot(2), CanForceEndDay ? Lang.T("Tapusin", "End day") : Lang.T("Magsara", "Close"), UiKit.Red, "store", fontSize: 20))
                OpenCloseEarly();
            if (ShowWashButton &&
                UiKit.IconButton(LeftSlot(3), Lang.T("Hugasan", "Wash"), UiKit.Teal, "broom", sinkPlates.ToString(),
                                 CleanPlates == 0 ? UiKit.Red : UiKit.Orange, fontSize: 20))
                WashPlates();
            DrawSukiRequestPanel();   // "What does Aling Nena always ask for?" (GameManager.Suki.cs)
        }

        // ---- Close early: end lunch now (customers already here are still served, then the day summary) ----
        bool closeEarlyPrompt;
        float closeEarlyPrevScale = 1f;
        /// <summary>Only when there's nothing left to do: no customers here or in line, and no food on display or on
        /// the stoves (rice and drinks alone aren't a meal to sell).</summary>
        public bool CanCloseEarly => CurrentPhase == Phase.Service && ServiceTimeLeft > 0f && !TutorialBlocking
                                     && Spawner.ActiveCount == 0 && !AnyTrayFood && !AnyBurnerBusy;
        public bool CloseEarlyPromptOpen => closeEarlyPrompt;

        /// <summary>At dinner the day can always be ended, even with customers, food or mess left over.</summary>
        public bool CanForceEndDay => CurrentPhase == Phase.Service && NightToday && ServiceElapsed >= NightStart && !TutorialBlocking;

        public void OpenCloseEarly()
        {
            if (!(CanCloseEarly || CanForceEndDay) || closeEarlyPrompt) return;
            closeEarlyPrompt = true;
            closeEarlyPrevScale = Time.timeScale;
            Time.timeScale = 0f;
            Sfx.Play("tap");
        }

        public void AnswerCloseEarly(bool close)
        {
            if (!closeEarlyPrompt) return;
            bool force = CanForceEndDay;
            if (close && !force && Spawner.ActiveCount > 0) close = false;   // someone walked up while the box was open
            closeEarlyPrompt = false;
            if (!quitPrompt) Time.timeScale = closeEarlyPrevScale <= 0f ? 1f : closeEarlyPrevScale;
            if (!close) return;
            if (force) { ForceEndDay(); return; }
            ServiceTimeLeft = 0f;            // the normal end of lunch: no new customers, serve who's here, then close
            Spawner.Spawning = false;
            Sfx.Play("bell", 0.6f);
            Toast(Spawner.ActiveCount > 0
                ? Lang.T("Magsasara na! Pagsilbihan muna ang mga nandito.", "Closing up! Serve the customers who are still here.")
                : Lang.T("Sarado na ang tindahan.", "The stall is closed."));
        }

        /// <summary>Send everyone home and go straight to the day summary. Leaving a mess breaks the clean-day streak.</summary>
        public void ForceEndDay()
        {
            if (!CanForceEndDay) return;
            bool messy = CleanupPending;
            ServiceTimeLeft = 0f;
            Spawner.Spawning = false;
            // the 5-6 hulog is still collected in ForceEnterClosing (CollectLenderHulog)
            ForceEnterClosing();
            if (messy) Data.cleanDays = 0;
        }

        void DrawCloseEarlyPrompt(float w)
        {
            GUI.enabled = true;
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.55f), 2f, 2));
            Rect r = new Rect(w / 2f - 330f, VirtualHeight / 2f - 160f, 660f, 320f);
            if (UiKit.PanelWithHeader(r, Lang.T("Magsara na?", "Close early?"), Lang.T("Tapusin ang araw ngayon", "End the day now"), UiKit.Red, "clock"))
            { AnswerCloseEarly(false); return; }
            GUI.Label(new Rect(r.x + 32f, r.y + 104f, r.width - 64f, 90f),
                      CanForceEndDay
                          ? Lang.T("Tapusin na ang araw ngayon? Uuwi ang mga customer na hindi pa napagsilbihan.",
                                   "End the day now? Customers not yet served will go home.")
                          : Lang.T("Ubos na ang pagkain at walang customer. Magsara na at tapusin ang araw?",
                                   "All the food is sold and no one is waiting. Close the stall and end the day?"),
                      UiKit.Label(22, UiKit.Brown, TextAnchor.MiddleCenter, false));
            if (GUI.Button(new Rect(r.x + 28f, r.yMax - 100f, 280f, 72f), Lang.T("Huwag muna", "Keep open"), UiKit.Button(UiKit.Green, 26)))
                AnswerCloseEarly(false);
            if (GUI.Button(new Rect(r.xMax - 308f, r.yMax - 100f, 280f, 72f), Lang.T("Magsara", "Close now"), UiKit.Button(UiKit.Red, 26)))
                AnswerCloseEarly(true);
        }

        void ViewButton(Rect r, string label, Color color, string icon, CameraView v, string badge, Color badgeColor)
        {
            bool here = Rig.View == v;
            if (UiKit.IconButton(r, label, color, icon, here ? null : badge, badgeColor, here, 19)) Rig.SetView(v);
        }

        public void Select(string itemId)
        {
            SelectedItem = itemId;
            Sfx.Play("tap");
            Toast(Lang.T("Napili: ", "Selected: ") + GameDatabase.DisplayName(itemId) + Lang.T(" - tap ang customer", " - tap a customer"));
        }

        public void ServeSelectedTo(Customer c)
        {
            if (CurrentPhase != Phase.Service || c.State != CustomerState.Waiting) return;
            if (string.IsNullOrEmpty(SelectedItem)) { Toast(Lang.T("Pumili muna: tap ang tray o ang kanin", "Pick something first: tap a tray or the rice pot")); return; }

            // Holding the wrong drink (the crate and jug sit close together): hand over the one they ordered instead
            if (!c.Needs(SelectedItem) && GameDatabase.DrinkIds.Contains(SelectedItem))
            {
                string other = SelectedItem == GameDatabase.SoftdrinksId ? GameDatabase.GulamanId : GameDatabase.SoftdrinksId;
                if (c.Needs(other) && GetPantry(other) > 0) SelectedItem = other;
            }
            if (!c.Needs(SelectedItem))
            {
                c.Frown();
                Sfx.Play("wrong");
                string item = GameDatabase.DisplayName(SelectedItem);
                string missing = c.MissingText();
                string say = c.Ordered(SelectedItem)
                    // they did order it, and already have it: say so, and what's still missing
                    ? Lang.T("Meron na po akong " + item + "!" + (missing != "" ? " " + missing + " na lang po." : ""),
                             "I already have my " + item + "!" + (missing != "" ? " Just " + missing + " now." : ""))
                    : Lang.T("Hindi po " + item + " ang order ko!" + (missing != "" ? " " + missing + " po ang kulang." : ""),
                             "I didn't order " + item + "!" + (missing != "" ? " I still need " + missing + "." : ""));
                Toast("\"" + say + "\"", c);
                return;
            }
            if (!HasPackFor(c)) { ShowNoPacks(); return; }

            float stars;
            if (SelectedItem == GameDatabase.RiceId)
            {
                bool coldRice = RicePot.IsCold;
                if (!RicePot.TakeCup()) { Toast(Lang.T("Ubos na ang kanin! Nagsasaing pa...", "Out of rice! More is cooking...")); return; }
                stars = coldRice ? ColdRiceStars() : 2f;
            }
            else if (GameDatabase.IsDrink(SelectedItem))
            {
                if (!TakeDrink(SelectedItem)) return;
                stars = 2f;
            }
            else
            {
                if (!Trays.TryGetValue(SelectedItem, out DishTray tray) || !tray.Take(out stars))
                {
                    Toast(Lang.T("Ubos na ang " + GameDatabase.DisplayName(SelectedItem) + "! Magluto pa.", GameDatabase.DisplayName(SelectedItem) + " is sold out! Cook more."));
                    return;
                }
                stars = ServeStarsFor(tray, stars);   // cold food is a star lower
            }

            PackFor(c);
            c.Deliver(SelectedItem, stars);
            CountGoalServe(SelectedItem);
            Sfx.Play("serve");
            if (!c.OrderComplete) return;
            if (PayImmediately) { Payment.Open(c); return; }
            Spawner.SendToPay(c);     // food done: they line up at the cashier
            Toast(Lang.T("Kumpleto ang order! Pumila na sa kahera para magbayad.", "Order complete! They're lining up at the cashier to pay."));
        }

        /// <summary>Tests and the old flow: open the payment screen as soon as the order is complete.</summary>
        public static bool PayImmediately;

        /// <summary>Tap on a customer: serve them at the food stand, or take their payment at the cashier.</summary>
        public void TapCustomer(Customer c)
        {
            if (c.State == CustomerState.ToPay)
            {
                if (CurrentPhase != Phase.Service || ActiveModal != Modal.None) return;
                if (CashierOnDuty) { Toast(Lang.T("Ang kahera na ang bahala sa bayad.", "Your cashier takes care of payments.")); return; }
                if (Spawner.PayFront == c && c.AtCashier) { Payment.Open(c); return; }
                Toast(Lang.T("Nakapila pa sa kahera. Unahin ang nasa harap.", "Still in line for the cashier. Take the one in front first."));
                return;
            }
            if (c.State == CustomerState.Eating) { ServeExtraTo(c); return; }
            if (c.State == CustomerState.AtTable) { TapTableDiner(c); return; }
            if (c.TableService) return;   // still walking to their table
            ServeSelectedTo(c);
        }

        // =====================================================================
        // Cooking
        // =====================================================================
        /// <summary>Realistic: you cook on one stove; every other stove is the head cook's.</summary>
        public bool IsStaffStove(Burner b) => RealisticProgress && b != null && Burners.IndexOf(b) >= 1;

        public void OpenRecipePicker(Burner b)
        {
            if (IsStaffStove(b))
            {
                Sfx.Play("wrong");
                Toast(Data.staffHeadCook ? Lang.T("Kalan ito ng kusinero - siya ang nagluluto dito.", "This is the head cook's stove - they cook here.")
                                         : Lang.T("Kalan ito ng kusinero. Mag-hire ng kusinero para magamit ito.", "This is the head cook's stove. Hire a head cook to use it."));
                return;
            }
            pickerBurner = b;
            ActiveModal = Modal.RecipePicker;
        }

        public int BatchesPossible(RecipeDef r)
        {
            int best = int.MaxValue;
            foreach (var kv in r.ingredients)
                best = Mathf.Min(best, GetPantry(kv.Key) / kv.Value);
            return best == int.MaxValue ? 0 : best;
        }

        void StartCooking(RecipeDef r)
        {
            bool prep = NeedsPrep(r);   // realistic: washing and chopping is the first step (GameManager.Realism.cs)
            if (!prep && RealisticProgress && Covered(StaffRole.Cook)) PrepRequests++;   // the hired cook chops at the sangkalan
            StartCookingNow(r, prep);
        }

        void StartCookingNow(RecipeDef r, bool prep = false)
        {
            if (!UseGasForBatch()) { ActiveModal = Modal.None; return; }   // no gas: the stove won't light
            foreach (var kv in r.ingredients) AddPantry(kv.Key, -kv.Value);
            MenuToday.Add(r.id);
            MiniGame.Begin(r, pickerBurner, GetMastery(r.id), prep);
            ApplyCookShot(pickerBurner);   // zoom in on the stove, you at it (GameManager.Gate.cs)
        }

        public void OnMiniGameFinished(RecipeDef r, Burner b, int stars)
        {
            int levelBefore = MasteryLevel(r.id);
            mastery[r.id] = GetMastery(r.id) + 1;
            OnMasteryCooked(r, levelBefore);   // GameManager.Mastery.cs
            b.StartCooking(r, stars);
            if (stars >= 3) { OwnerEmote(OwnerActor.EmoteKind.Cheer); JobProgress(JobKind.ThreeStar); }
            ActiveModal = Modal.None;
            EndCookShot();
            Sfx.Play(r.merienda ? "fry" : "sizzle");
            Toast(r.name + Lang.T(" niluluto... ", " cooking... ") + new string('*', stars));
        }

        public int GetMastery(string recipeId) => mastery.TryGetValue(recipeId, out int v) ? v : 0;

        // =====================================================================
        // Recipe unlocks
        // =====================================================================
        public bool IsUnlocked(string recipeId)
        {
            var r = GameDatabase.GetRecipe(recipeId);
            return r != null && (r.unlockCost <= 0 || Data.unlockedRecipes.Contains(recipeId));
        }

        public List<RecipeDef> UnlockedRecipes => GameDatabase.Recipes.Where(r => IsUnlocked(r.id)).ToList();

        /// <summary>Is this tray out on the counter? Every tray with food on it (tanghalian ulam still sells at
        /// merienda), plus the empty ones of what's cooked for this time of day while their pot is on.</summary>
        public bool TrayOnCounter(DishTray t)
        {
            if (t == null || t.Recipe == null || !IsUnlocked(t.Recipe.id)) return false;
            if (t.Servings > 0) return true;
            // an empty tray: during service only this period's (snacks in the afternoon, ulam before that)
            if (CurrentPhase == Phase.Service && MeriendaToday) return t.Recipe.merienda == MeriendaPeriod;
            if (t.Recipe.merienda == IsMerienda) return true;
            foreach (var b in Burners)
                if (b != null && b.Recipe == t.Recipe && (b.State == BurnerState.Cooking || b.State == BurnerState.Done)) return true;
            return false;
        }

        /// <summary>Ingredients worth showing at the market: used by an unlocked recipe, plus rice.</summary>
        List<IngredientDef> MarketIngredients()
        {
            var needed = new HashSet<string> { GameDatabase.RiceIngredientId };
            foreach (var r in UnlockedRecipes) foreach (var id in r.ingredients.Keys) needed.Add(id);
            // Rice (bigas) always first: almost every customer wants kanin, and it's easy to forget.
            // Drinks are always on the list (they don't belong to a recipe).
            foreach (var d in GameDatabase.DrinkIds) needed.Add(d);
            if (RealisticProgress) { needed.Add(LpgId); needed.Add(PackId); }   // spare LPG tank, take-out packs
            return GameDatabase.Ingredients.Where(i => needed.Contains(i.id) || GetPantry(i.id) > 0)
                                           .OrderBy(i => i.id == GameDatabase.RiceIngredientId ? 0 : 1).ToList();
        }

        bool TryUnlockRecipe(RecipeDef r)
        {
            if (IsUnlocked(r.id)) return false;
            if (r.premium && !Data.restaurant) return false;   // premium dishes are for the restaurant
            return TryBuyUpgrade(r.unlockCost, () =>
            {
                Data.unlockedRecipes.Add(r.id);
                Toast(Lang.T("Bagong recipe: " + r.name + "!", "New recipe unlocked: " + r.name + "!"));
            });
        }

        // =====================================================================
        // Customers and payment
        // =====================================================================
        public void OnPaymentDone(Customer c, int moneyIn, int tip, bool correctFirstTry, string message)
        {
            int usual = RewardRegular(c);
            if (usual > 0) { tip += usual; message += Lang.T("  \"Natandaan mo ang dati ko!\"", "  \"You remembered my usual!\""); }
            tip += StoryVisitPaid(c, ref message);   // a suki's group: thank-you tip when the last one pays
            tip += SukiRequestBonus(c, ref message);  // their usual request, done right (GameManager.Suki.cs)
            tip = RatedTip(tip);                      // your star level (GameManager.Rating.cs)
            RushCustomerDone(c, true);
            Data.money += moneyIn + tip;
            MaybeReview(c, moneyIn);   // GameManager.Life3.cs
            dayEarnings += moneyIn;
            dayTips += tip;
            served++;
            Data.totalServed++;
            paymentsTotal++;
            if (correctFirstTry) paymentsCorrect++;
            JobProgress(JobKind.Serve);                                    // daily jobs (GameManager.Jobs.cs)
            if (correctFirstTry && moneyIn > 0) JobProgress(JobKind.RightChange);
            if (c.RegularId != null) JobProgress(JobKind.Suki);
            if (moneyIn + tip > 0) JobProgress(JobKind.Earn, moneyIn + tip);
            Sfx.Play(moneyIn > 0 ? "register" : "coin");
            ChangeReputation(c.Happiness > 0.6f ? 0.05f : -0.05f);
            Vector3 head = c.transform.position + Vector3.up * 1.75f;
            if (moneyIn > 0) FloatText(head, "+" + GameDatabase.Peso(moneyIn), UiKit.DarkGreen, "coin");
            if (tip > 0) FloatText(head + Vector3.up * 0.35f, "+" + GameDatabase.Peso(tip) + " tip", UiKit.Gold, "star");
            // Only close the payment screen: the hired cashier also ends up here while you're cooking or in another screen.
            if (ActiveModal == Modal.Payment) ActiveModal = Modal.None;

            if (c.WantsDineIn && Builder.Seats.Count > 0 && !HasCleanPlateForDiner())
            {
                ChangeReputation(-0.03f);
                c.Leave(true);
                Toast(Lang.T("Walang malinis na pinggan! Take-out na lang. (Hugasan ang mga pinggan)", "No clean plates! They took it to go. (Wash the plates)") + UseTakeoutPack(), c);
                return;
            }
            if (c.WantsDineIn && Builder.Seats.Count > 0)
            {
                var seat = Builder.ReserveSeat(c);
                if (seat != null)
                {
                    c.GoSit(seat, Builder.PathToSeat(c.transform.position, seat));
                    if (Builder.LitterCount >= 2)
                    {
                        ChangeReputation(-0.03f);
                        message += Lang.T("  \"Ang kalat ng sahig!\"", "  \"The floor is so messy!\"");
                    }
                    Toast(message + Lang.T("  (Dito kakain)", "  (Eating here)"), c);
                    return;
                }
                if (Builder.AnySeatOnlyDirty())
                {
                    ChangeReputation(-0.05f);
                    message = Lang.T("\"Ang dumi ng mga mesa!\" Take-out na lang.", "\"The tables are dirty!\" Taking it to go.");
                }
                else message = Lang.T("Walang bakanteng upuan - take-out na lang.", "No free seats - taking it to go.");
            }
            c.Leave(true);
            Toast(message + (c.Packed ? "" : UseTakeoutPack()), c);
        }

        // ---- Dining cleanup: plates -> wipe table -> sweep floor ----------------------------------
        /// <summary>One tap clears every used plate on a table.</summary>
        public void ClearTablePlates(DiningTable t)
        {
            foreach (var s in t.seats.ToList()) if (s.dirty) CleanSeat(s);
        }

        public void CleanSeat(Seat seat)
        {
            if (CurrentPhase != Phase.Service && CurrentPhase != Phase.Prep) return;
            if (!seat.dirty) return;
            Builder.CleanSeat(seat);
            PlateToSink();
            ChangeReputation(0.01f);
            Sfx.Play("serve", 0.7f);
            bool lastPlate = seat.table != null && seat.table.DirtyPlates == 0;
            Toast(lastPlate ? Lang.T("Nailigpit ang pinggan. Punasan na ang mesa!", "Plates cleared. Now wipe the table!")
                            : Lang.T("Nailigpit ang pinggan.", "Plate cleared."));
        }

        public void WipeTable(DiningTable table)
        {
            if (CurrentPhase != Phase.Service && CurrentPhase != Phase.Prep) return;
            if (table.DirtyPlates > 0) { Sfx.Play("wrong"); Toast(Lang.T("Ligpitin muna ang mga pinggan.", "Clear the plates first.")); return; }
            if (!Builder.WipeTable(table)) return;
            ChangeReputation(0.02f);
            Sfx.Play("clean");
            Toast(Lang.T("Malinis na ang mesa!", "Table is clean!"));
            JobProgress(JobKind.WipeTable);
        }

        public void SweepLitter(GameObject item)
        {
            if (CurrentPhase != Phase.Service && CurrentPhase != Phase.Prep) return;
            if (!Builder.SweepLitter(item)) return;
            ChangeReputation(0.02f);
            Sfx.Play("clean");
            Toast(Lang.T("Nawalis ang kalat!", "Swept up the mess!"));
        }

        public void OnCustomerLost(Customer c)
        {
            lost++;
            RushCustomerDone(c, false);
            ReviewLost();
            ChangeReputation(-0.15f);
            Sfx.Play("leave");
            c.Leave(false);
            Toast(Lang.T("Umalis ang customer - naghintay nang matagal", "A customer left - they waited too long"));
        }

        public void ChangeReputation(float delta)
        {
            float before = Data.reputation;
            Data.reputation = Mathf.Clamp(before + delta, 0f, 5f);
            RatingChanged(before);   // GameManager.Rating.cs
        }

        // =====================================================================
        // Pantry
        // =====================================================================
        public int GetPantry(string id) => pantry.TryGetValue(id, out int v) ? v : 0;
        public void AddPantry(string id, int n) => pantry[id] = Mathf.Max(0, GetPantry(id) + n);

        /// <summary>A delivered pack goes into the pantry: a case of drinks becomes its bottles / cups.</summary>
        public void ReceiveIngredient(string id, int packs)
        {
            var ing = GameDatabase.GetIngredient(id);
            AddPantry(id, packs * (ing != null ? Mathf.Max(1, ing.servingsPerPack) : 1));
        }

        /// <summary>Instant purchase straight into the pantry. Only used by tests and debugging;
        /// players order deliveries instead (GameManager.Delivery.cs).</summary>
        bool Buy(IngredientDef ing)
        {
            if (Data.money < ing.price) { Sfx.Play("wrong"); Toast(Lang.T("Kulang ang pera!", "Not enough money!")); return false; }
            Data.money -= ing.price;
            Sfx.Play("buy");
            AddPantry(ing.id, 1);
            cart[ing.id] = (cart.TryGetValue(ing.id, out int c) ? c : 0) + 1;
            return true;
        }

        void BuyMissingFor(RecipeDef r)
        {
            // Buy only what is missing for one more batch.
            int targetBatches = BatchesPossible(r) + 1;
            foreach (var kv in r.ingredients)
            {
                var ing = GameDatabase.GetIngredient(kv.Key);
                while (GetPantry(kv.Key) < kv.Value * targetBatches)
                {
                    if (!Buy(ing)) return;
                }
            }
        }

        // =====================================================================
        // Save / load
        // =====================================================================
        void SaveGame()
        {
            Data.pantry = pantry.Select(kv => new IntEntry { id = kv.Key, value = kv.Value }).ToList();
            Data.mastery = mastery.Select(kv => new IntEntry { id = kv.Key, value = kv.Value }).ToList();
            foreach (var r in absentToday) SetHired(r, true);    // off sick today, still employed
            string json = JsonUtility.ToJson(Data, true);
            foreach (var r in absentToday) SetHired(r, false);
            try
            {
                string tmp = SavePath + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(SavePath)) File.Copy(SavePath, SavePath + ".bak", true);
                if (File.Exists(SavePath)) File.Delete(SavePath);
                File.Move(tmp, SavePath);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Save failed: " + e.Message);
            }
        }

        void LoadGame()
        {
            SaveData loaded;
            if (!TryLoad(SavePath, out loaded) && !TryLoad(SavePath + ".bak", out loaded))
            {
                loaded = new SaveData();
                // Starter pantry so day 1 is not empty.
                loaded.pantry.Add(new IntEntry { id = GameDatabase.RiceIngredientId, value = 1 });
                loaded.pantry.Add(new IntEntry { id = PackId, value = 20 });   // a pack of take-out bags to start with
            }
            Data = loaded;
            if (PendingEasyMode.HasValue)
            {   // a new game: the mode picked after the age question (GameManager.MainMenu.cs)
                Data.easyMode = PendingEasyMode.Value;
                PendingEasyMode = null;
            }
            if (!string.IsNullOrEmpty(PendingPlayerName))
            {   // ...with your name on the sign out front (GameManager.MainMenu.cs)
                Data.playerName = PendingPlayerName;
                Data.storeName = StoreNameFor(PendingPlayerName);
                PendingPlayerName = null;
                if (Builder != null) Builder.SetSignName(Data.StoreName);
            }
            if (PendingOwnerLook != null)
            {   // ...and the avatar dressed for it (GameManager.StaffLook.cs)
                Data.staffLooks.RemoveAll(l => l.role == OwnerActor.LookRole);
                Data.staffLooks.Add(PendingOwnerLook);
                PendingOwnerLook = null;
                if (Builder != null && Builder.Owner != null) Builder.Owner.ApplyLook(OwnerActor.GetLook(Data));
            }
            GameDatabase.PriceMultiplier = Data.renovated ? RenovationPriceMultiplier : 1f;
            // Saves from before permits: credit what the player already earned so nobody is set back.
            if (Data.saveVersion < 2)
            {
                if (Data.totalServed == 0 && Data.day > 1) Data.totalServed = (Data.day - 1) * 15;
                if (Data.AnyExtension && !Data.permits.Contains("barangay")) Data.permits.Add("barangay");
                if (Data.renovated) foreach (var id in new[] { "barangay", "business", "dti" }) if (!Data.permits.Contains(id)) Data.permits.Add(id);
                if (Data.restaurant) foreach (var id in new[] { "sanitary", "fire" }) if (!Data.permits.Contains(id)) Data.permits.Add(id);
                Data.saveVersion = 2;
            }

            pantry.Clear();
            foreach (var e in Data.pantry) pantry[e.id] = e.value;
            mastery.Clear();
            foreach (var e in Data.mastery) mastery[e.id] = e.value;
            ApplyPlating();   // mastered dishes look nicer on the counter
        }

        static bool TryLoad(string path, out SaveData data)
        {
            data = null;
            try
            {
                if (!File.Exists(path)) return false;
                data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                return data != null;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Load failed for " + path + ": " + e.Message);
                return false;
            }
        }

        void ResetSave()
        {
            ClearOfflineCoins();
            try
            {
                if (File.Exists(SavePath)) File.Delete(SavePath);
                if (File.Exists(SavePath + ".bak")) File.Delete(SavePath + ".bak");
            }
            catch (System.Exception e) { Debug.LogWarning(e.Message); }
            LoadGame();
            Builder.ApplyUpgrades(Data);
            InitCameraViews();   // the store may have shrunk back (no extension)
            RebuildDecor();
            StartDay();
        }

        // =====================================================================
        // UI helpers
        // =====================================================================
        /// <summary>Brown message bar that grows upward (bottom edge stays put) so long messages never spill out.</summary>
        void DrawMessage(Rect r, string text)
        {
            var st = UiKit.Message;
            float need = st.CalcHeight(new GUIContent(text), r.width) + 8f;
            if (need > r.height) r = new Rect(r.x, r.yMax - need, r.width, need);
            GUI.Box(r, text, st);
        }

        public void Toast(string msg)
        {
            toast = msg;
            toastUntil = Time.time + 2.5f;
        }

        static readonly System.Text.RegularExpressions.Regex Quoted = new System.Text.RegularExpressions.Regex("\"([^\"]+)\"");

        /// <summary>A message with what a customer says in "quotes": the words go in a speech bubble over that
        /// customer's head; anything else (tips, notes) still shows in the message strip.</summary>
        public void Toast(string msg, Customer speaker)
        {
            if (speaker == null || string.IsNullOrEmpty(msg)) { Toast(msg); return; }
            var said = Quoted.Matches(msg);
            if (said.Count == 0) { Toast(msg); return; }
            var words = new System.Text.StringBuilder();
            foreach (System.Text.RegularExpressions.Match m in said) words.Append(words.Length > 0 ? " " : "").Append(m.Groups[1].Value);
            speaker.Say(words.ToString());
            string rest = Quoted.Replace(msg, " ");
            rest = System.Text.RegularExpressions.Regex.Replace(rest, "\\s+", " ").Trim(' ', '.', ',');
            if (rest.Length > 0) Toast(rest);
        }

        public Vector2 ScreenToGui(Vector2 screen)
        {
            Rect sa = SafeRect;
            return new Vector2((screen.x - sa.x) / S, (sa.yMax - screen.y) / S);
        }

        public bool WorldToGui(Vector3 world, out Vector2 gui)
        {
            Vector3 sp = Cam.WorldToScreenPoint(world);
            gui = ScreenToGui(sp);
            // Behind the near plane = clipped out of the shot (e.g. the kitchen in the counter view): no label.
            return sp.z > Cam.nearClipPlane;
        }

        /// <summary>Slides a world label sideways/down so it never hides under the HUD buttons or top bar.</summary>
        public Rect KeepClearOfHud(Rect r)
        {
            const float pad = 6f;
            float left = LeftSlot(0).xMax + pad, right = RightColumn.x - pad, top = M + TopH + pad;
            if ((CurrentPhase == Phase.Prep || CurrentPhase == Phase.Service) && ActiveModal == Modal.None && !InMainMenu)
                top += 42f;   // the daily-goal pill sits just under the top bar: keep order bubbles below it
            if (r.y < top) r.y = top;
            bool besideLeftColumn = r.yMax > LeftSlot(0).y && r.y < LeftSlot(2).yMax;
            bool besideRightColumn = r.yMax > RightColumn.y && r.y < RightColumn.yMax;
            if (besideLeftColumn && r.x < left) r.x = left;
            if (besideRightColumn && r.xMax > right) r.x = right - r.width;
            return r;
        }

        /// <summary>Zoomed out, world labels become small icon chips so they don't cover the stall.</summary>
        public bool CompactLabels => Rig != null && Rig.View == CameraView.Overview;

        public void WorldChip(Vector3 world, string icon, string text, Color fill, bool pulse = false, bool anyView = false)
        {
            if (!anyView && !LabelInView(world)) return;
            if (!WorldToGui(world, out Vector2 p)) return;
            UiKit.Chip(p, icon, text, fill, pulse);
        }

        /// <summary>What's in a pot: the dish's picture, its name and a progress bar (orange while cooking, green
        /// "Ready!" when done, red when burnt). Shown over every busy stove in every view, so players never forget
        /// what they're cooking. Compact (picture + bar) when zoomed out.</summary>
        public void PotTag(Vector3 world, string recipeId, string name, float progress, int state, int secondsLeft)
        {
            if (!LabelInView(world) || !WorldToGui(world, out Vector2 p)) return;
            bool compact = CompactLabels;
            float w = compact ? 78f : 132f, h = compact ? 78f : 104f;
            float pulse = state >= 2 ? 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 9f) : 1f;
            w *= pulse; h *= pulse;
            var r = KeepClearOfHud(new Rect(p.x - w / 2f, p.y - h, w, h));
            Color fill = state == 3 ? new Color(1f, 0.84f, 0.8f) : state == 2 ? new Color(0.85f, 0.97f, 0.8f) : UiKit.Card;
            Color edge = state == 3 ? UiKit.Red : state == 2 ? UiKit.DarkGreen : UiKit.CardEdge;
            GUI.Box(r, GUIContent.none, UiKit.Slice(fill, 16f, 16, edge, 3f));
            var pic = UiKit.DishPic(recipeId);
            float ps = compact ? 50f : 56f;
            if (pic != null) GUI.DrawTexture(new Rect(r.center.x - ps / 2f, r.y + 2f, ps, ps), pic, ScaleMode.ScaleToFit);
            float y = r.y + ps;
            if (!compact)
            {
                string line = state == 3 ? Lang.T("SUNOG!", "BURNT!") : state == 2 ? Lang.T("Luto na!", "Ready!") : name;
                GUI.Label(new Rect(r.x + 4f, y, r.width - 8f, 22f), line, UiKit.Label(17, state >= 2 ? edge : UiKit.Brown, TextAnchor.MiddleCenter, true));
                y += 22f;
            }
            var bar = new Rect(r.x + 10f, y + 4f, r.width - 20f, 10f);
            var oc = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.15f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = state == 3 ? UiKit.Red : state == 2 ? UiKit.Green : UiKit.Orange;
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(progress), bar.height), Texture2D.whiteTexture);
            GUI.color = oc;
            if (!compact && state < 3)
                GUI.Label(new Rect(r.xMax - 40f, r.y + 2f, 36f, 20f), secondsLeft + "s", UiKit.Label(14, UiKit.Muted, TextAnchor.MiddleRight, true));
        }

        /// <summary>Zoomed into an area, only that area's labels show (no kitchen labels while in the dining view, etc.).</summary>
        bool LabelInView(Vector3 world)
        {
            if (Rig == null || Rig.View == CameraView.Overview) return true;
            var here = Rig.View == CameraView.Cashier ? CameraView.Counter : Rig.View;
            return Rig.AreaOf(world) == here;
        }

        /// <summary>Counter close-up name tag: short name over a big count, sized to the gap to the next item on the
        /// counter (span, in metres) so a full counter shows one tidy row. Red when empty, yellow when selected.</summary>
        // Counter name tags are tappable too (same as tapping the food): the food is small from the counter view.
        readonly List<(Rect r, Tappable t)> tagTaps = new List<(Rect, Tappable)>(), tagTapsLast = new List<(Rect, Tappable)>();
        int tagTapsFrame = -1;

        Tappable TagTapAt(Vector2 gui)
        {
            var list = tagTapsFrame == Time.frameCount ? tagTapsLast : tagTaps;   // the last fully drawn frame
            foreach (var (r, t) in list) if (t != null && r.Contains(gui)) return t;
            return null;
        }

        /// <summary>Counter tags: ulam get an orange strip, rice and drinks a blue one, so the two groups read apart.</summary>
        public static readonly Color UlamTagAccent = new Color(0.96f, 0.55f, 0.2f), SideTagAccent = new Color(0.3f, 0.6f, 0.9f);

        public void CounterTag(Vector3 world, string name, string count, float span, bool selected, bool empty, bool above = false, Tappable tap = null, bool cold = false,
                               Color? accent = null, bool waiting = false)
        {
            if (Event.current.type == EventType.Repaint && Time.frameCount != tagTapsFrame)
            {
                tagTapsLast.Clear(); tagTapsLast.AddRange(tagTaps); tagTaps.Clear();
                tagTapsFrame = Time.frameCount;
            }
            if (!LabelInView(world) || !WorldToGui(world, out Vector2 p)) return;
            float w = 120f;
            if (WorldToGui(world + Vector3.right * span, out Vector2 q)) w = Mathf.Clamp(Mathf.Abs(q.x - p.x) - 6f, 70f, 124f);
            const float h = 54f;
            var o = new Rect(p.x - w / 2f, above ? p.y - h : p.y, w, h);
            var r = KeepClearOfHud(o);
            // pushed left by the side buttons? keep its left edge and get narrower instead, so it doesn't cover its neighbour
            if (r.x < o.x - 0.5f && Mathf.Abs(r.y - o.y) < 0.5f) r = new Rect(o.x, o.y, Mathf.Max(56f, r.xMax - o.x), h);
            Color fill = selected ? UiKit.Yellow : empty ? new Color(1f, 0.86f, 0.82f) : cold ? new Color(0.8f, 0.9f, 1f) : UiKit.Card;
            GUI.Box(r, GUIContent.none, UiKit.Slice(fill, 14f, 14, empty ? UiKit.Red : UiKit.CardEdge, 2f));
            if (accent.HasValue && !empty)
                GUI.Box(new Rect(r.x + 10f, r.y + 2f, r.width - 20f, 5f), GUIContent.none, UiKit.Slice(accent.Value, 3f, 3));
            // one line, shrunk to fit if the name is long (no "Softdrin / ks" wrapping)
            GUI.Label(new Rect(r.x + 4f, r.y + 3f, r.width - 8f, 22f), name, FitLabel(UiKit.Label(17, UiKit.Brown, TextAnchor.MiddleCenter, true), name, r.width - 8f, 12));
            string ctext = cold && !empty ? count + Lang.T(" lamig", " cold") : count;
            GUI.Label(new Rect(r.x + 2f, r.y + 23f, r.width - 4f, 28f), ctext,
                      FitLabel(UiKit.Label(22, empty ? UiKit.Red : waiting ? UiKit.Orange : cold ? UiKit.Blue : UiKit.DarkGreen, TextAnchor.MiddleCenter, true), ctext, r.width - 6f, 14));
            if (tap != null && Event.current.type == EventType.Repaint) tagTaps.Add((r, tap));
        }

        public void WorldLabel(Vector3 world, string text, float width = 150f, bool highlight = false)
        {
            if (!LabelInView(world)) return;
            if (!WorldToGui(world, out Vector2 p)) return;
            var old = GUI.color;
            if (highlight) GUI.color = new Color(1f, 0.93f, 0.55f);
            float h = sWorldLabel.CalcHeight(new GUIContent(text), width) + 4f;
            GUI.Box(KeepClearOfHud(new Rect(p.x - width / 2f, p.y - h, width, h)), text, sWorldLabel);
            GUI.color = old;
        }

        // ---- Tappable world buttons (dining chores): big, bouncing, and the tap doesn't also hit the 3D world ----
        readonly List<Rect> worldButtons = new List<Rect>(), worldButtonsLast = new List<Rect>();
        int worldButtonsFrame = -1;

        /// <summary>A big tappable button floating at a world point (e.g. "Clear plates" over a table). True when tapped.</summary>
        readonly List<Rect> choreButtonsNow = new List<Rect>(), choreButtonsLast = new List<Rect>();

        /// <param name="dropPx">Moves the button down the screen by this much (e.g. to sit under a pot's dish card).</param>
        public bool WorldButton(Vector3 world, string icon, string text, Color fill, float dropPx = 0f)
        {
            if (!LabelInView(world) || !WorldToGui(world, out Vector2 p)) return false;
            p.y += dropPx;
            RollWorldButtons();
            bool small = CompactLabels;
            var lab = UiKit.Label(small ? 17 : 20, Color.white, TextAnchor.MiddleLeft, true);
            float h = small ? 44f : 56f, iconS = small ? 24f : 30f;
            float tw = string.IsNullOrEmpty(text) ? 0f : lab.CalcSize(new GUIContent(text)).x;
            float w = Mathf.Max(h, 16f + iconS + (tw > 0f ? 8f + tw : 0f) + 16f);
            float bounce = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) * 6f;
            var r = KeepClearOfHud(new Rect(p.x - w / 2f, p.y - h - bounce, w, h));
            worldButtons.Add(r);
            if (icon == "broom" || icon == "table") choreButtonsNow.Add(r);   // chores stay tappable during the guide
            // Taken on the press, over a steady (un-bounced, slightly bigger) area. A GUI.Button only fires if the press
            // and release land on the same control: when a customer leaves, their labels vanish, every later control
            // shifts, and the tap on Wipe / Sweep was lost (worst on the last customer of the day).
            var hitArea = new Rect(r.x - 8f, r.y + bounce - 8f, r.width + 16f, r.height + 16f);
            var ev = Event.current;
            bool hit = false;
            if (GUI.enabled && ev.type == EventType.MouseDown && hitArea.Contains(ev.mousePosition)) { hit = true; ev.Use(); }
            GUI.Box(r, GUIContent.none, UiKit.ButtonH(h, fill, 18));
            float x = r.x + (w - (iconS + (tw > 0f ? 8f + tw : 0f))) / 2f;
            UiKit.DrawIcon(new Rect(x, r.y + (h - iconS) / 2f - 3f, iconS, iconS), icon, Color.white);
            if (tw > 0f) GUI.Label(new Rect(x + iconS + 8f, r.y, tw + 4f, h - 6f), text, lab);
            return hit;
        }

        /// <summary>Starts a new frame's list of world buttons (keeping last frame's for taps). Also run at the top of every
        /// OnGUI: a button that stopped being drawn (the pot's "stir!" once done) used to stay in the list forever,
        /// and its empty spot swallowed taps on the pot under it.</summary>
        void RollWorldButtons()
        {
            if (Time.frameCount == worldButtonsFrame) return;
            choreButtonsLast.Clear(); choreButtonsLast.AddRange(choreButtonsNow); choreButtonsNow.Clear();
            worldButtonsLast.Clear(); worldButtonsLast.AddRange(worldButtons); worldButtons.Clear();
            worldButtonsFrame = Time.frameCount;
        }

        static Rect Padded(Rect r) => new Rect(r.x - 8f, r.y - 8f, r.width + 16f, r.height + 22f);

        bool TapOnWorldButton(Vector2 gui)
        {
            // padded like the buttons' own press area (they bounce, and fingers are wide)
            foreach (var r in worldButtons) if (Padded(r).Contains(gui)) return true;
            foreach (var r in worldButtonsLast) if (Padded(r).Contains(gui)) return true;
            return false;
        }

        public void Bar(Rect r, float fill, Color c) => UiKit.Bar(r, fill, c);

        /// <summary>Opaque cream panel so the 3D stall doesn't show through menus.</summary>
        public void Panel(Rect r) => GUI.Box(r, GUIContent.none, UiKit.Panel);

        public GUIStyle StyleBox => sBox;
        public GUIStyle StyleBubble => UiKit.CardBox;
        public GUIStyle StyleLabel => sLabel;
        public GUIStyle StyleLabelSmall => sLabelSmall;
        public GUIStyle StyleButton => sButton;
        public GUIStyle StyleBigButton => sBigButton;
        public GUIStyle StyleTitle => sTitle;

        void EnsureStyles()
        {
            if (sBox != null) return;
            sBox = UiKit.Panel;
            sLabel = UiKit.Label(24, UiKit.Brown);
            sLabelSmall = UiKit.Label(20, UiKit.Brown);
            sTitle = UiKit.Label(34, UiKit.Brown, TextAnchor.UpperLeft, true);
            sButton = UiKit.Button(UiKit.Blue, 22);
            sLabelSmallButton = UiKit.Button(UiKit.Blue, 19);
            sBigButton = UiKit.Button(UiKit.Green, 30);
            sWorldLabel = new GUIStyle(UiKit.CardBox) { fontSize = 18, padding = new RectOffset(10, 10, 6, 10) };
        }

        // =====================================================================
        // OnGUI
        // =====================================================================
        void OnGUI()
        {
            OnGUIMain();
            if (Data != null && Cam != null && DayTransitionActive) DrawDayTransition(VW);   // over everything
        }

        void OnGUIMain()
        {
            if (Data == null || Cam == null) return;
            EnsureStyles();
            ApplyUiSize();    // follows the Text size setting (and the phone turning / the browser resizing)
            Rect sa = SafeRect;
            GUI.matrix = Matrix4x4.TRS(new Vector3(sa.x, Screen.height - sa.yMax, 0f), Quaternion.identity, new Vector3(S, S, 1f));
            guiBaseMatrix = GUI.matrix;
            float w = VW;
            GUI.enabled = true;   // never inherit a disabled state from the last pass (it made world buttons dead)
            // Paused: only the pause box takes clicks. Everything else is still drawn behind it (on Layout/Repaint),
            // but its buttons (world buttons, an open panel, the guide) never see the click.
            RollWorldButtons();
            if (JustClosedModal && Event.current.type == EventType.MouseDown) Event.current.Use();   // see modalClosedAt
            if (quitPrompt && Event.current.type != EventType.Repaint && Event.current.type != EventType.Layout)
            {
                DrawQuitPrompt(w);
                if (Event.current.type != EventType.Used) Event.current.Use();
                return;
            }
            if (feedbackOpen) { DrawFeedback(w); return; }   // on top of everything, nothing else takes taps
            if (photoMode) { DrawPhotoMode(w); return; }      // photo mode: only its own buttons (GameManager.Photo.cs)
            TutorialInputGate();   // during the guide only the highlighted thing can be tapped

            // world labels (not behind the main menu or the look screen: their buttons stole taps meant for the panel)
            if ((CurrentPhase == Phase.Prep || CurrentPhase == Phase.Service) && !DecorMode && !TaskDocked   // a morning job: keep its close-up clear
                && !InMainMenu && ActiveModal != Modal.StaffLook)
            {
                foreach (var b in Burners) if (b.gameObject.activeInHierarchy) b.DrawLabel();
                DrawOwnerEmote();   // your avatar's little reaction bubble (GameManager.Looks.cs)
                RicePot.DrawLabel();
                if (Builder.RiceCounter != null && Builder.RiceCounter.gameObject.activeInHierarchy) Builder.RiceCounter.DrawLabel();
                if (Builder.Drinks != null && Builder.Drinks.gameObject.activeInHierarchy) Builder.Drinks.DrawLabel();
                if (Builder.Gulaman != null && Builder.Gulaman.gameObject.activeInHierarchy) Builder.Gulaman.DrawLabel();
                if (Builder.Packs != null) Builder.Packs.DrawLabel();   // take-out packs left
                DrawGasGauge();
                foreach (var t in Trays.Values) if (t.gameObject.activeInHierarchy) t.DrawLabel(SelectedItem == t.Recipe.id);
                Spawner.DrawLabels();
                Builder.DrawSeatLabels();
                DrawTableServiceLabels();
                Builder.DrawDeliveryLabels();
                Builder.DrawStaffLabels();
                DrawLifeWorld();          // sniff / throw out old trays, birthday pancit
                DrawLifeOverlay(w);       // rain, brownout, inspector, takeout chip
            }

            if (InMainMenu) { DrawMainMenu(w); return; }
            if (DecorMode) { DrawDecorUI(w); return; }
            if (ActiveModal == Modal.StaffLook) { DrawStaffLookModal(w); return; }
            if (ActiveModal == Modal.None || ActiveModal == Modal.Payment) DrawFloaters();
            bool hudOn = ActiveModal == Modal.None && !quitPrompt && !closeEarlyPrompt && !TaskDocked;   // a morning job's panel covers the right side
            GUI.enabled = hudOn;
            if (CurrentPhase != Phase.Closing) DrawTopBar(w);   // the day summary uses the whole screen
            if ((CurrentPhase == Phase.Prep || CurrentPhase == Phase.Service) && ActiveModal == Modal.None && !TaskDocked)
            {
                DrawViewButtons(w);
                if (CleanupBannerUp) DrawCleanupBanner(w);   // lunch is over: clean up before the summary (in the goal's spot)
                else
                {
                    DrawGoalPill(w);
                    DrawJobs();   // "Gawain 1/3" next to the goal (GameManager.Jobs.cs)
                }
            }

            switch (CurrentPhase)
            {
                case Phase.Prep: if (!TaskDocked) DrawPrepBar(w); break;
                case Phase.Service: DrawServiceBar(w); break;
                case Phase.Closing: GUI.enabled = ActiveModal != Modal.StoreName; DrawClosing(w); break;
                case Phase.Upgrades: GUI.enabled = ActiveModal != Modal.StoreName; DrawUpgrades(w); break;
            }
            GUI.enabled = true;

            // Tall fixed-size panels shrink a little to fit on the Big / Bigger text sizes.
            if (ActiveModal == Modal.RecipePicker) { var m = BeginFit(w, 640f); DrawRecipePicker(w); EndFit(m); }
            else if (ActiveModal == Modal.MiniGame) MiniGame.DrawModal(w);   // docked on the right, sized to fit
            else if (ActiveModal == Modal.Wash) { var m = BeginFit(w, TaskDocked ? 0f : 660f); DrawWashScreen(w); EndFit(m); }
            else if (ActiveModal == Modal.Handbook) DrawHandbook(w);
            else if (ActiveModal == Modal.Listahan) { var m = BeginFit(w, 640f); DrawListahan(w); EndFit(m); }
            else if (ActiveModal == Modal.OpenChecklist) { var m = BeginFit(w, 112f + (OpenTasksNow.Length + 1) * 76f + 130f); DrawOpenChecklist(w); EndFit(m); }
            else if (ActiveModal == Modal.Payment) Payment.DrawModal(w);   // not scaled: its panels are hit-tested against raw taps
            else if (ActiveModal == Modal.Order) DrawOrderModal(w);
            else if (ActiveModal == Modal.Upgrades) DrawUpgradesModal(w);
            else if (ActiveModal == Modal.Lender) DrawLenderModal(w);
            else if (ActiveModal == Modal.StoreName) DrawStoreNameModal(w);
            else if (ActiveModal == Modal.Story) DrawStory(w);
            else if (ActiveModal == Modal.Staff) DrawStaffModal(w);
            else if (ActiveModal == Modal.Interview) { var m = BeginFit(w, InterviewHeight); DrawInterviewModal(w); EndFit(m); }
            else if (ActiveModal == Modal.Takeout) DrawTakeoutModal(w);
            else if (ActiveModal == Modal.Kuwaderno) DrawKuwaderno(w);
            else if (ActiveModal == Modal.News) DrawNews(w);
            else if (ActiveModal == Modal.Phone) DrawPhone(w);
            else if (ActiveModal == Modal.Bill) DrawBillModal(w);
            else if (ActiveModal == Modal.Share) DrawShare(w);
            else if (ActiveModal == Modal.Decor) DrawDecorModal(w);
            else if (ActiveModal == Modal.NoRice) DrawNoRiceModal(w);
            else if (ActiveModal == Modal.NoPacks) DrawNoPacksModal(w);

            bool inStall = CurrentPhase == Phase.Prep || CurrentPhase == Phase.Service;
            if (ToastActive && !inStall)
            {
                float tw = Mathf.Min(820f, w - 80f);
                DrawMessage(new Rect(w / 2f - tw / 2f, VirtualHeight - 150f, tw, 58f), toast);
            }

            DrawTutorial(w);
            if (settingsOpen && hudOn) DrawSettings();
            if (closeEarlyPrompt && !quitPrompt) DrawCloseEarlyPrompt(w);
            if (ActiveModal == Modal.None) DrawOpenTaskBanner(w);
            if (quitPrompt) DrawQuitPrompt(w);
        }

        void DrawSettings()
        {
            Rect r = SettingsPanelRect;
            GUI.Box(r, GUIContent.none, UiKit.Panel);
            float x = r.x + 20f, bw = r.width - 40f;
            float hw = (bw - 10f) / 2f;   // sound and music share a row, so battery saver fits
            if (GUI.Button(new Rect(x, r.y + 22f, hw, 70f),
                           Sfx.Muted ? Lang.T("Tunog: OFF", "Sound: OFF") : Lang.T("Tunog: ON", "Sound: ON"),
                           UiKit.Button(Sfx.Muted ? UiKit.Gray : UiKit.Green, 20)))
            {
                Sfx.Muted = !Sfx.Muted;
                Sfx.Play("tap");
            }
            if (GUI.Button(new Rect(x + hw + 10f, r.y + 22f, hw, 70f),
                           Music.Off ? Lang.T("Musika: OFF", "Music: OFF") : Lang.T("Musika: ON", "Music: ON"),
                           UiKit.Button(Music.Off ? UiKit.Gray : UiKit.Purple, 20)))
            {
                Music.Off = !Music.Off;
                Sfx.Play("tap");
            }
            if (GUI.Button(new Rect(x, r.y + 104f, bw, 70f), BatterySaverLabel,
                           UiKit.Button(BatterySaver ? UiKit.DarkGreen : UiKit.Gray, 22)))
            {
                BatterySaver = !BatterySaver;
                Sfx.Play("tap");
            }
            if (GUI.Button(new Rect(x, r.y + 186f, hw, 70f), Lang.English ? "English | fil" : "Filipino | en", UiKit.Button(UiKit.Blue, 18)))
                Lang.English = !Lang.English;
            if (GUI.Button(new Rect(x + hw + 10f, r.y + 186f, hw, 70f), Lang.T("Text: ", "Text: ") + UiSizeLabel(UiSizeSetting), UiKit.Button(UiKit.Teal, 18)))
            {
                CycleUiSize();
                Sfx.Play("tap");
            }
            if (Builder != null && Builder.Owner != null && ActiveModal == Modal.None
                && GUI.Button(new Rect(x + hw + 10f, r.y + 268f, hw, 70f), Lang.T("Itsura mo", "Your look"), UiKit.Button(UiKit.Teal, 20)))
            { OpenOwnerLook(); return; }
            if (GUI.Button(new Rect(x, r.y + 268f, Builder != null && Builder.Owner != null ? hw : bw, 70f), EasyMode ? Lang.T("Madali: ON", "Easy: ON") : Lang.T("Madali: OFF", "Easy: OFF"),
                           UiKit.Button(EasyMode ? UiKit.Pink : UiKit.Gray, 22)))
            {
                Data.easyMode = !Data.easyMode;
                SaveGame();
                Sfx.Play("tap");
                Toast(EasyMode ? Lang.T("Madaling laro: mas mapasensya ang customer, walang pa-lista, may \"Sakto na sukli\".",
                                        "Easy mode: more patient customers, no pay-later, and an \"Exact change\" button.")
                               : Lang.T("Normal na laro.", "Normal mode."));
            }
            if (GUI.Button(new Rect(x, r.y + 350f, bw, 70f), Lang.T("Ulitin ang gabay", "Replay guide"), UiKit.Button(UiKit.Orange, 24)))
            {
                settingsOpen = false;
                StartTutorial();
            }
            if (OnlineFeatures && GUI.Button(new Rect(x, r.y + 432f, bw, 70f), Lang.T("Magpadala ng puna", "Send feedback"), UiKit.Button(UiKit.Teal, 22)))
                OpenFeedback();
            if (GUI.Button(new Rect(x, r.y + (OnlineFeatures ? 514f : 432f), bw, 70f), Lang.T("Gabay (lahat ng detalye)", "Guide (everything)"), UiKit.Button(UiKit.Orange, 22)))
                OpenHandbook();
        }

        /// <summary>You tried to cook rice with no bigas left: say so, and offer to order.</summary>
        public void ShowNoRice()
        {
            Sfx.Play("wrong");
            if (TutorialActive || ActiveModal != Modal.None) { Toast(Lang.T("Walang bigas! Bumili sa \"Umorder\".", "No rice! Buy some with \"Order\".")); return; }
            ActiveModal = Modal.NoRice;
        }

        void DrawNoRiceModal(float w)
        {
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.55f), 2f, 2));
            Rect r = new Rect(w / 2f - 320f, VirtualHeight / 2f - 170f, 640f, 340f);
            UiKit.PanelWithHeader(r, Lang.T("Wala nang bigas!", "No more rice to cook!"), null, UiKit.Orange, "pot", false);
            bool coming = PendingOf(GameDatabase.RiceIngredientId) > 0;
            GUI.Label(new Rect(r.x + 32, r.y + 118, r.width - 64, 90),
                coming ? Lang.T("Ubos na ang bigas, pero may parating na order.", "You're out of rice, but your order is on the way.")
                       : Lang.T("Ubos na ang bigas. Umorder muna bago magsaing.", "You're out of rice. Order some before you can cook."), sLabel);
            if (GUI.Button(new Rect(r.x + 28, r.yMax - 104, 280, 76), Lang.T("Umorder ng bigas", "Order rice"), UiKit.Button(UiKit.Green, 26)))
            {
                ActiveModal = Modal.None;
                OpenOrderScreen();
            }
            if (GUI.Button(new Rect(r.xMax - 308, r.yMax - 104, 280, 76), Lang.T("Sige", "OK"), UiKit.Button(UiKit.Gray, 26)))
                ActiveModal = Modal.None;
        }

        void DrawQuitPrompt(float w)
        {
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.55f), 2f, 2));
            Rect r = new Rect(w / 2f - 320f, VirtualHeight / 2f - 170f, 640f, 340f);
            bool midDay = CurrentPhase == Phase.Prep || CurrentPhase == Phase.Service || CurrentPhase == Phase.Closing;
            UiKit.PanelWithHeader(r, Lang.T("Naka-pause", "Paused"), null, UiKit.Blue, "pause", false);
            GUI.Label(new Rect(r.x + 32, r.y + 118, r.width - 64, 90),
                midDay ? Lang.T("Hihinto muna ang oras. Sa Main menu, pwede kang bumalik sa laro.", "Time is stopped. From the main menu you can go back to the game.")
                       : Lang.T("Naka-save ang laro.", "Your game is saved."), sLabel);
            if (GUI.Button(new Rect(r.x + 28, r.yMax - 104, 280, 76), Lang.T("Ituloy", "Resume"), UiKit.Button(UiKit.Green, 28)))
                SetQuitPrompt(false);
            if (GUI.Button(new Rect(r.xMax - 308, r.yMax - 104, 280, 76), Lang.T("Main menu", "Main menu"), UiKit.Button(UiKit.Red, 28)))
                OpenMainMenuFromGame();   // the title screen; "Back to game" resumes this day
        }

        // Freezes cooking timers, patience and the lunch clock while the pause box is open.
        void SetQuitPrompt(bool open)
        {
            quitPrompt = open;
            Time.timeScale = open ? 0f : 1f;
        }

        /// <summary>Top bar: pause, reputation, day + phase tag, money, settings.</summary>
        void DrawTopBar(float w)
        {
            float ph = 36f * K, py = M + (TopH - ph) / 2f - 2f;
            if (UiKit.RoundButton(PauseRect, UiKit.Blue, "pause")) SetQuitPrompt(true);

            float repW = RatingPillWidth;
            DrawRatingPill(new Rect(M + TopH + 12f, py, repW, ph));
            // "?" = the Gabay (full guide), any time
            var help = new Rect(M + TopH + 12f + repW + 12f, M, TopH, TopH);
            if (GUI.Button(help, "?", UiKit.Button(UiKit.Orange, 30)) && ActiveModal == Modal.None) OpenHandbook();
            // the cellphone: order, kuwaderno, listahan, balita, reviews, prices, recipe lab, catering, backup
            var phone = new Rect(help.xMax + 12f, M, TopH, TopH);
            if (GUI.Button(phone, GUIContent.none, UiKit.Button(new Color(0.2f, 0.2f, 0.26f), 20)) && ActiveModal == Modal.None) OpenPhone();
            GUI.Box(new Rect(phone.x + phone.width * 0.3f, phone.y + phone.height * 0.16f, phone.width * 0.4f, phone.height * 0.68f), GUIContent.none,
                    UiKit.Slice(new Color(0.55f, 0.8f, 1f), 4f, 4, Color.white, 2f));
            if ((PendingCatering != null || TodayCatering != null) && ActiveModal == Modal.None)
                GUI.Box(new Rect(phone.xMax - 16f, phone.y - 4f, 20f, 20f), GUIContent.none, UiKit.Slice(UiKit.Red, 10f, 10));

            string day = Lang.T("Araw ", "Day ") + Data.day + "  ·  " + DateText(Data.day)
                         + (RainToday ? Lang.T("  ·  Maulan", "  ·  Rainy") : "")
                         + (TodayHoliday != Holiday.None ? "  ·  " + HolidayName(TodayHoliday) : "") + (TodayEvent != DayEvent.None ? "  ·  " + EventName(TodayEvent) : "")
                         + (CurrentPhase == Phase.Service ? "  ·  " + ClockText() : "");
            string tag; Color tagColor;
            switch (CurrentPhase)
            {
                case Phase.Service:
                {
                    int left = LunchMinutesLeft;
                    string lt = left >= 60 ? (left / 60) + "h " + (left % 60).ToString("00") + "m" : left + "m";
                    if (ServiceTimeLeft <= 0f) { tag = Lang.T("Huling customer", "Last customers"); tagColor = UiKit.Gray; }
                    else if (ServiceTimeLeft < 20f) { tag = Lang.T("Huling tawag · " + lt, "Last call · " + lt); tagColor = UiKit.Red; }
                    else if (NightNow) { tag = Lang.T("Hapunan · ", "Dinner · ") + lt + Lang.T("", " left"); tagColor = UiKit.Purple; }
                    else if (IsMerienda) { tag = "Merienda · " + lt + Lang.T("", " left"); tagColor = UiKit.Pink; }
                    else if (left <= 60) { tag = Lang.T("Natitira: " + lt, lt + " left"); tagColor = UiKit.Orange; }
                    else { tag = Lang.T("Tanghalian · " + lt, "Lunch · " + lt + " left"); tagColor = UiKit.Green; }
                    break;
                }
                case Phase.Prep: tag = Lang.T("Sarado pa", "Closed"); tagColor = UiKit.Gray; break;
                case Phase.Closing: tag = Lang.T("Sarado na", "Closed"); tagColor = UiKit.Gray; break;
                default: tag = "Upgrades"; tagColor = UiKit.Blue; break;
            }
            var tagStyle = UiKit.Button(tagColor, 22);
            float tw = tagStyle.CalcSize(new GUIContent(tag)).x + 20f;
            // Room between the ? / phone buttons and the money (and the "Owed" button): the day pill drops parts
            // until it fits, so it never covers those buttons (a long day like "School opening" used to).
            float mwPre = UiKit.PillWidth(GameDatabase.Peso(Data.money), true);
            float rightEdge = w - M - TopH - 12f - mwPre - 12f;
            if (RealisticProgress && UtangTotal > 0)
                rightEdge -= UiKit.ButtonSmall(UiKit.Red, 18).CalcSize(new GUIContent(Lang.T("Utang ", "Owed ") + GameDatabase.Peso(UtangTotal))).x + 24f + 12f;
            float leftEdge = phone.xMax + 12f, room = rightEdge - leftEdge - 12f - tw;
            string clock = CurrentPhase == Phase.Service ? "  ·  " + ClockText() : "";
            string extra = (RainToday ? Lang.T("  ·  Maulan", "  ·  Rainy") : "")
                         + (TodayHoliday != Holiday.None ? "  ·  " + HolidayName(TodayHoliday) : "") + (TodayEvent != DayEvent.None ? "  ·  " + EventName(TodayEvent) : "");
            string dayNo = Lang.T("Araw ", "Day ") + Data.day;
            foreach (var option in new[] { day, dayNo + extra + clock, dayNo + "  ·  " + DateText(Data.day) + clock, dayNo + clock })
            {
                day = option;
                if (UiKit.PillWidth(day, true) <= room) break;
            }
            float dw = Mathf.Min(UiKit.PillWidth(day, true), Mathf.Max(160f, room));
            float x0 = Mathf.Clamp(w / 2f - (dw + 12f + tw) / 2f, leftEdge, Mathf.Max(leftEdge, rightEdge - dw - 12f - tw));
            UiKit.PillBox(new Rect(x0, py, dw, ph), "clock", day);
            GUI.Box(new Rect(x0 + dw + 12f, py, tw, ph + 6f), tag, tagStyle);

            string money = GameDatabase.Peso(Data.money);
            float mw = UiKit.PillWidth(money, true);
            UiKit.PillBox(new Rect(w - M - TopH - 12f - mw, py, mw, ph), "coin", money);
            if (RealisticProgress && UtangTotal > 0)
            {   // who owes you: tap for the list
                string ut = Lang.T("Utang ", "Owed ") + GameDatabase.Peso(UtangTotal);
                var us = UiKit.ButtonSmall(UiKit.Red, 18);
                float uw = us.CalcSize(new GUIContent(ut)).x + 24f;
                if (GUI.Button(new Rect(w - M - TopH - 12f - mw - 12f - uw, py + 4f, uw, ph - 8f), ut, us) && ActiveModal == Modal.None)
                { ActiveModal = Modal.Listahan; Sfx.Play("tap"); }
            }
            if (UiKit.RoundButton(SettingsRect, UiKit.Purple, Sfx.Muted ? "mute" : "sound")) settingsOpen = !settingsOpen;
        }

        string ClockText()
        {
            float e = ServiceElapsed;
            int minutes = e <= ServiceSeconds
                ? OpenMinute + Mathf.RoundToInt(e / ServiceSeconds * ServiceGameMinutes)                                 // 10:30 -> 3:00 PM
                : NightNow ? 17 * 60 + Mathf.RoundToInt((e - NightStart) / NightSeconds * NightGameMinutes)             // 5:00 -> 8:00 PM
                : OpenMinute + ServiceGameMinutes + Mathf.RoundToInt((e - ServiceSeconds) / MeriendaSeconds * MeriendaGameMinutes); // -> 5:00 PM
            int h = minutes / 60, m = minutes % 60;
            string ampm = h >= 12 ? "PM" : "AM";
            int h12 = h > 12 ? h - 12 : h;
            return h12 + ":" + m.ToString("00") + " " + ampm;
        }

        bool ToastActive => !string.IsNullOrEmpty(toast) && Time.time < toastUntil;

        /// <summary>Prep: Upgrades / Staff / Order bottom-left, Open the stall! bottom-right, hint above.</summary>
        void DrawPrepBar(float w)
        {
            float bh = 62f * K, by = VirtualHeight - M - bh;
            // Open the stall! (laid out first: the other buttons squeeze to stay clear of it)
            string open = Lang.T("Buksan na!", "Open the stall!");
            var st = UiKit.Button(UiKit.Red, 36);
            float ow = UiKit.Label(36, Color.white, TextAnchor.MiddleLeft, true).CalcSize(new GUIContent(open)).x + 130f;
            Rect orr = new Rect(w - M - ow, by, ow, bh);
            tutOpenRect = orr;

            if (UiKit.IconButton(PrepButtonRect(0), "Upgrades", UiKit.Blue, "upgrade", fontSize: 21)) OpenUpgradesScreen();
            if (UiKit.IconButton(PrepButtonRect(1), "Staff", UiKit.DarkGreen, "staff", fontSize: 21)) OpenStaffScreen();
            if (UiKit.IconButton(PrepButtonRect(2), Lang.T("Umorder", "Order"), UiKit.Orange, "truck",
                                 InTransitCount > 0 ? InTransitCount.ToString() : null, UiKit.Red, fontSize: 21))
                OpenOrderScreen();
            tutLoanRect = PrepButtonRect(3);
            if (UiKit.IconButton(tutLoanRect, Lang.T("Utang", "Loan"), UiKit.Gold, "coin",
                                 Data.lenderOwed > 0 ? "!" : null, UiKit.Red, fontSize: 21))
                OpenLender();
            if (UiKit.IconButton(PrepButtonRect(4), Lang.T("Disenyo", "Decorate"), UiKit.Pink, "star", fontSize: 21)) OpenDecorScreen();

            if (GUI.Button(orr, GUIContent.none, st)) TryOpenStall();   // the opening checklist first (GameManager.Staff2.cs)
            UiKit.DrawIcon(new Rect(orr.x + 30f, orr.y + (bh - 7f - 52f) / 2f, 52f, 52f), "store", Color.white);
            GUI.Label(new Rect(orr.x + 94f, orr.y, orr.width - 100f, bh - 7f), open, UiKit.Label(36, Color.white, TextAnchor.MiddleLeft, true));

            string hint = ToastActive ? toast
                : Lang.T("Paghahanda: magluto bago magbukas.  Kanin: ", "Prep: cook before you open.  Rice: ") + RicePot.Cups + Lang.T(" tasa", " cups") + (RicePot.Reserve > 0 ? Lang.T(" (+" + RicePot.Reserve + " reserba)", " (+" + RicePot.Reserve + " reserve)") : "");
            float hw = Mathf.Min(1000f, w - 2f * (74f * K + 3f * M));
            // The prep hint steps aside when the guide is pointing at something (it covered the delivery box), and
            // in the bodega, where the boxes sit low on the screen. Messages (toasts) still show.
            bool hide = !ToastActive && ((TutorialActive && tutHasTarget) || (Rig != null && Rig.View == CameraView.Storage));
            if (!hide) DrawMessage(new Rect(w / 2f - hw / 2f, by - 76f, hw, 58f), hint);
        }

        /// <summary>Lunch: holding pill, message strip, earnings pill along the bottom.</summary>
        void DrawServiceBar(float w)
        {
            float bh = 44f * K, by = VirtualHeight - M - bh;
            float x0 = 100f * K, x1 = w - 100f * K;
            string held = string.IsNullOrEmpty(SelectedItem) ? Lang.T("Wala", "Nothing") : GameDatabase.DisplayName(SelectedItem);
            float hw = Mathf.Max(220f, UiKit.PillWidth(held, false) + 34f);
            UiKit.PillBox(new Rect(x0, by, hw, bh), null, held, Lang.T("Hawak", "Holding"));

            string earned = GameDatabase.Peso(dayEarnings + dayTips);
            float ew = Mathf.Max(240f, UiKit.PillWidth(earned, false) + 44f);
            UiKit.PillBox(new Rect(x1 - ew, by, ew, bh), null, earned, Lang.T("Kita ngayon", "Earned today"), UiKit.DarkGreen);

            string msg = ToastActive ? toast : ServiceTimeLeft <= 0f ? Lang.T("Huling customers na! Pagsilbihan sila.", "Last customers! Serve them before closing.") : null;
            if (!string.IsNullOrEmpty(msg))
                DrawMessage(new Rect(x0 + hw + 16f, by + 4f, (x1 - ew - 16f) - (x0 + hw + 16f), bh - 8f), msg);
        }

        Vector2 recipeScroll;

        void DrawRecipePicker(float w)
        {
            float pw = Mathf.Min(900f, w - 40f), ph = 600f;
            Rect r = new Rect(w / 2f - pw / 2f, VirtualHeight / 2f - ph / 2f + 20f, pw, ph);
            Panel(r);
            GUI.Box(r, GUIContent.none, sBox);
            GUI.Label(new Rect(r.x + 24, r.y + 16, pw - 48, 44), Lang.T("Ano ang lulutuin?", "What will you cook?"), sTitle);
            bool lunch = CurrentPhase == Phase.Service, over = lunch && ServiceTimeLeft <= 0f;
            if (lunch)   // how much lunch is left, top right
            {
                int left = LunchMinutesLeft;
                string lt = left >= 60 ? (left / 60) + "h " + (left % 60).ToString("00") + "m" : left + "m";
                string txt = over ? Lang.T("Tapos na ang benta", "Selling is over")
                           : NightNow ? Lang.T("Hapunan hanggang 8:00 PM · " + lt + " pa", "Dinner until 8:00 PM · " + lt + " left")
                           : IsMerienda ? Lang.T("Merienda hanggang 5:00 PM · " + lt + " pa", "Merienda until 5:00 PM · " + lt + " left")
                           : Lang.T("Tanghalian hanggang 3:00 PM · " + lt + " pa", "Lunch until 3:00 PM · " + lt + " left");
                var ts = UiKit.Label(18, Color.white, TextAnchor.MiddleCenter, true);
                float tw = ts.CalcSize(new GUIContent(txt)).x + 50f;
                var tr = new Rect(r.xMax - tw - 24f, r.y + 20f, tw, 36f);
                GUI.Box(tr, GUIContent.none, UiKit.Slice(over ? UiKit.Gray : IsMerienda ? UiKit.Pink : left <= 60 ? UiKit.Orange : UiKit.DarkGreen, 18f, 18));
                UiKit.DrawIcon(new Rect(tr.x + 12f, tr.y + 8f, 20f, 20f), "clock", Color.white);
                GUI.Label(new Rect(tr.x + 30f, tr.y, tr.width - 34f, tr.height), txt, ts);
            }

            // One card per dish: what one pot needs (have / need for each ingredient), then Cook, or Order missing.
            var name = UiKit.Label(24, UiKit.Brown, TextAnchor.MiddleLeft, true);
            var info = UiKit.Label(16, UiKit.Muted, TextAnchor.MiddleLeft);
            var chipText = UiKit.Label(15, UiKit.Brown, TextAnchor.MiddleLeft, true);
            const float btnW = 210f, pad = 16f;
            Rect view = new Rect(r.x + 20f, r.y + 70f, pw - 40f, ph - 70f - 84f);
            float cardW = view.width - 18f, chipsW = cardW - btnW - 3f * pad;

            // lay out first (heights depend on how the chips wrap)
            var layout = new List<(RecipeDef rec, float h, List<(string label, bool ok, Rect rc)> chips)>();
            // Dishes you can cook right now (all ingredients in) first, then ones missing something, locked last.
            int PickerRank(RecipeDef rc) => !IsUnlocked(rc.id) ? 3 : BatchesPossible(rc) <= 0 ? 2
                                          : (lunch && (rc.merienda ? MeriendaSellLeft : UlamSellLeft) < SecondsToSell(rc)) ? 1 : 0;
            foreach (var rec in GameDatabase.Recipes.OrderBy(PickerRank))
            {
                if (!IsUnlocked(rec.id)) { layout.Add((rec, 64f, null)); continue; }
                var chips = new List<(string, bool, Rect)>();
                float cx = 0f, cy = 0f;
                foreach (var kv in rec.ingredients)
                {
                    int have = GetPantry(kv.Key);
                    string label = GameDatabase.GetIngredient(kv.Key).Name + "  " + have + "/" + kv.Value;
                    float cw = chipText.CalcSize(new GUIContent(label)).x + 44f;
                    if (cx > 0f && cx + cw > chipsW) { cx = 0f; cy += 36f; }
                    chips.Add((label, have >= kv.Value, new Rect(cx, cy, cw, 30f)));
                    cx += cw + 8f;
                }
                layout.Add((rec, 62f + cy + 30f + 14f, chips));
            }
            float contentH = layout.Sum(l => l.h + 10f);
            UiKit.DragScroll(view, ref recipeScroll, contentH, "recipes");
            recipeScroll = GUI.BeginScrollView(view, recipeScroll, new Rect(0, 0, cardW, contentH));
            float y = 0f;
            foreach (var (rec, h, chips) in layout)
            {
                var card = new Rect(0f, y, cardW, h);
                UiKit.RowCard(card);
                if (chips == null)   // locked
                {
                    GUI.Label(new Rect(pad, y, cardW - btnW - 3f * pad, h - 6f), rec.name + "  ·  " +
                              Lang.T("Naka-lock - bilhin sa Upgrades (", "Locked - unlock it in Upgrades (") + GameDatabase.Peso(rec.unlockCost) + ")", info);
                    y += h + 10f;
                    continue;
                }
                int can = BatchesPossible(rec);
                // Won't be ready in time to sell: ulam only sell at lunch, merienda snacks until 5 PM
                float sellLeft = rec.merienda ? MeriendaSellLeft : UlamSellLeft;
                bool noTime = lunch && sellLeft < SecondsToSell(rec);
                GUI.Label(new Rect(pad, y + 8f, 220f, 32f), rec.name, name);
                string infoText = noTime
                    ? (over ? Lang.T("Wala nang customer - hindi na ito mabebenta", "No more customers - this won't sell")
                            : Lang.T("Kulang na ang oras para maibenta ito", "Not enough lunch left to sell this"))
                    : MasteryText(rec.id) + " · " + rec.servingsPerBatch + Lang.T(" order", " plates") + " · " + GameDatabase.Peso(GameDatabase.ItemPrice(rec.id)) + Lang.T(" bawat isa", " each") +
                      (can > 0 ? Lang.T(" · kaya: " + can + " kaldero", " · can cook " + can) : "");
                GUI.Label(new Rect(pad + 140f, y + 8f, chipsW - 140f, 32f), infoText,
                          noTime ? UiKit.Label(16, UiKit.Red, TextAnchor.MiddleLeft, true) : info);
                foreach (var (label, ok, rc) in chips)
                {
                    var cr = new Rect(pad + rc.x, y + 50f + rc.y, rc.width, rc.height);
                    GUI.Box(cr, GUIContent.none, UiKit.Slice(ok ? new Color(0.86f, 0.95f, 0.82f) : new Color(1f, 0.86f, 0.83f), 15f, 15));
                    UiKit.DrawIcon(new Rect(cr.x + 8f, cr.y + 6f, 18f, 18f), ok ? "check" : "close", ok ? UiKit.DarkGreen : UiKit.Red);
                    GUI.Label(new Rect(cr.x + 32f, cr.y, cr.width - 36f, cr.height), label, chipText);
                }
                var btn = new Rect(cardW - btnW - pad, y + (h - 68f) / 2f, btnW, 68f);
                if (can > 0 && noTime)
                {
                    GUI.enabled = !over;   // after lunch nobody can buy it
                    if (GUI.Button(btn, Lang.T("Lutuin pa rin", "Cook anyway"), UiKit.Button(UiKit.Gray, 20))) StartCooking(rec);
                    GUI.enabled = true;
                }
                else if (can > 0)
                {
                    if (GUI.Button(btn, Lang.T("Lutuin", "Cook"), UiKit.Button(UiKit.Green, 24))) StartCooking(rec);
                }
                else if (noTime) { GUI.enabled = false; GUI.Button(btn, Lang.T("Wala nang oras", "No time left"), UiKit.Button(UiKit.Gray, 19)); GUI.enabled = true; }
                else if (GUI.Button(btn, Lang.T("Umorder ng kulang", "Order missing"), UiKit.Button(UiKit.Orange, 19)))
                {
                    ActiveModal = Modal.None;
                    OpenOrderScreen();
                    if (ActiveModal == Modal.Order) AddMissingToCart(rec);
                }
                y += h + 10f;
            }
            GUI.EndScrollView();

            if (GUI.Button(new Rect(r.x + pw - 220, r.y + ph - 74, 196, 68), Lang.T("Kanselahin", "Cancel"), UiKit.Button(UiKit.Gray, 22)))
                ActiveModal = Modal.None;
        }

        void DrawClosing(float w)
        {
            // Uses (almost) the whole screen: header, a grid of big stat cards, notes, then leftovers + Continue.
            Rect r = new Rect(M, M, w - 2f * M, VirtualHeight - 2f * M);
            UiKit.PanelWithHeader(r, Lang.T("Sarado na! Araw ", "Closed! Day ") + Data.day, null, UiKit.Red, "store", false);
            float pad = 26f, x = r.x + pad, lw = r.width - 2f * pad, y = r.y + 104f;

            // ---- Stat cards (3 x 2)
            var stats = new (string icon, string label, string value, Color tint)[]
            {
                ("coin",  Lang.T("Kita", "Earnings"),        GameDatabase.Peso(dayEarnings), UiKit.DarkGreen),
                ("star",  "Tips",                            GameDatabase.Peso(dayTips),     UiKit.Gold),
                ("check", Lang.T("Napagsilbihan", "Served"), served.ToString(),              UiKit.Blue),
                ("close", Lang.T("Umalis", "Left"),          lost.ToString(),                lost > 0 ? UiKit.Red : UiKit.Muted),
                ("coin",  Lang.T("Tamang sukli", "Correct change"), paymentsCorrect + "/" + paymentsTotal, UiKit.Teal),
                ("star",  "Reputation",                      Data.reputation.ToString("0.0") + " · " + TierName(Rating), TierColor(Rating)),
            };
            const int cols = 3;
            float gap = 14f, cw = (lw - gap * (cols - 1)) / cols, ch = 96f;
            for (int i = 0; i < stats.Length; i++)
            {
                var c = new Rect(x + (i % cols) * (cw + gap), y + (i / cols) * (ch + gap), cw, ch);
                GUI.Box(c, GUIContent.none, UiKit.CardBox);
                float ic = 52f;
                var bubble = new Rect(c.x + 16f, c.y + (ch - ic) / 2f - 2f, ic, ic);
                GUI.Box(bubble, GUIContent.none, UiKit.Slice(stats[i].tint, 26f, 26));
                UiKit.DrawIcon(new Rect(bubble.x + 11f, bubble.y + 10f, ic - 22f, ic - 22f), stats[i].icon, Color.white);
                float tx = bubble.xMax + 14f;
                GUI.Label(new Rect(tx, c.y + 12f, c.xMax - tx - 10f, 28f), stats[i].label, UiKit.Label(19, UiKit.Muted, TextAnchor.MiddleLeft));
                GUI.Label(new Rect(tx, c.y + 38f, c.xMax - tx - 10f, 44f), stats[i].value, UiKit.Label(32, UiKit.Brown, TextAnchor.MiddleLeft, true));
            }
            y += 2f * ch + gap + 16f;

            // ---- Notes (only the ones that apply)
            var notes = new System.Collections.Generic.List<string>();
            if (dayTips == 0 && served > 0) notes.Add(Lang.T("Tip: ang 2-3 star na ulam ay may tip", "Hint: 2-3 star dishes earn tips"));
            if (loanPaidToday > 0 || Data.loan > 0)
                notes.Add(Lang.T("Bayad sa suki: ", "Suki loan paid: ") + GameDatabase.Peso(loanPaidToday) + Lang.T(" (natitira ", " (left ") + GameDatabase.Peso(Data.loan) + ")");
            notes.Add((GoalDone ? Lang.T("Goal natapos! +", "Goal done! +") + GameDatabase.Peso(GoalReward) + " +0.1 rep"
                                : Lang.T("Goal: ", "Goal: ") + GoalText + " (" + GoalProgress + "/" + GoalTarget + ")"));
            if (RegularsServedToday > 0) notes.Add(Lang.T("Suki na napagsilbihan: ", "Regulars served: ") + RegularsServedToday);
            if (lenderPaidToday > 0 || Data.lenderOwed > 0)
                notes.Add(Lang.T("Hulog sa 5-6: ", "5-6 payment: ") + GameDatabase.Peso(lenderPaidToday) + Lang.T(" (utang pa ", " (owed ") + GameDatabase.Peso(Data.lenderOwed) + ")"
                          + (lenderShortToday ? Lang.T(" — kulang! +multa", " — short! +late fee") : ""));
            if (wagesPaidToday > 0) notes.Add(Lang.T("Sahod ng staff: -", "Staff wages: -") + GameDatabase.Peso(wagesPaidToday));
            if (UtangTotal > 0) notes.Add(Lang.T("Listahan: ", "Tab list: ") + ListahanText());
            if (messLeftToday > 0)
                notes.Add(Lang.T("Kalat na hindi nawalis: ", "Spills left: ") + messLeftToday + " (-" + (0.05f * messLeftToday).ToString("0.00") + " rep)");
            string tomorrow = TomorrowEventText();
            if (tomorrow.Length > 0) notes.Insert(0, tomorrow);
            var spoiling = GameDatabase.Ingredients.Where(i => i.perishable && GetPantry(i.id) > 0)
                                                    .Select(i => i.Name + " x" + GetPantry(i.id)).ToList();
            if (spoiling.Count > 0)
                notes.Add(Lang.T("Masisira bukas: ", "Spoils overnight: ") + string.Join(", ", spoiling));
            if (notes.Count > 0)
            {
                GUI.Label(new Rect(x + 4f, y, lw - 8f, 60f), string.Join("   •   ", notes), UiKit.Label(19, UiKit.Brown));
                y += 60f;
            }

            // ---- Bottom row: leftovers on the left, Continue on the right
            float by = r.yMax - 84f;
            float contW = 280f;
            int leftovers = Trays.Values.Sum(t => t.Servings);
            if (leftovers > 0 && !leftoversHandled)
            {
                string list = string.Join(", ", Trays.Values.Where(t => t.Servings > 0).Select(t => t.Recipe.name + " x" + t.Servings));
                GUI.Label(new Rect(x + 4f, by - 40f, lw - contW - 20f, 34f), Lang.T("Tira: ", "Leftovers: ") + list, UiKit.Label(20, UiKit.Brown, TextAnchor.MiddleLeft, true));
                float bw = (lw - contW - 20f - 12f) / 2f;
                if (GUI.Button(new Rect(x, by, bw, 64f), Lang.T("Ibenta (", "Sell cheap (") + GameDatabase.Peso(GameDatabase.LeftoverSalePrice) + Lang.T(" bawat isa)", " each)"), UiKit.ButtonH(64, UiKit.Orange, 22)))
                    SellLeftovers();
                if (GUI.Button(new Rect(x + bw + 12f, by, bw, 64f), Lang.T("Ipamigay (+rep)", "Give away (+rep)"), UiKit.ButtonH(64, UiKit.Teal, 22)))
                {
                    float rep = Mathf.Min(0.5f, leftovers * 0.05f);
                    ChangeReputation(rep);
                    leftoversHandled = true;
                    leftoverMessage = Lang.T("Ipinamigay ang tira: +", "Gave away leftovers: +") + rep.ToString("0.00") + " rep";
                    foreach (var t in Trays.Values) t.Clear();
                }
            }
            else if (!string.IsNullOrEmpty(leftoverMessage))
                GUI.Label(new Rect(x + 4f, by, lw - contW - 20f, 64f), leftoverMessage, UiKit.Label(21, UiKit.DarkGreen, TextAnchor.MiddleLeft, true));

            tutContinueRect = new Rect(r.xMax - pad - contW, by, contW, 64f);
            if (GUI.Button(new Rect(r.xMax - pad - contW, by, contW, 64f), Lang.T("Tuloy >", "Continue >"), UiKit.ButtonH(64, UiKit.Green, 30)))
                FinishClosing();
        }

        void SellLeftovers()
        {
            int leftovers = Trays.Values.Sum(t => t.Servings);
            int earned = leftovers * GameDatabase.LeftoverSalePrice;
            Data.money += earned;
            leftoversHandled = true;
            leftoverMessage = Lang.T("Nabenta ang tira: +", "Sold leftovers: +") + GameDatabase.Peso(earned);
            foreach (var t in Trays.Values) t.Clear();
        }

        /// <summary>Close-up shots for the current stall layout. Runs at start and again when the store grows.</summary>
        void InitCameraViews()
        {
            float aspect = Mathf.Max(1f, Cam.aspect);
            Rig.Init(Cam, Builder.KitchenFocus, Builder.DiningFocus, Builder.CounterFocus,
                     Mathf.Max(Builder.KitchenHalfWidth / aspect, 1.9f),
                     Mathf.Max(Builder.DiningHalfWidth / aspect, 1.8f),
                     Mathf.Max(Builder.CounterHalfWidth / aspect, 2.1f),
                     Builder.StorageFocus,
                     Mathf.Max(Builder.StorageHalfWidth / aspect, 2.4f),
                     Builder.OverviewSize > 0f ? Builder.OverviewPos : (Vector3?)null, Builder.OverviewSize);
            Rig.KitchenEdgeZ = Builder.KitchenEdgeZ;   // the restaurant kitchen reaches further forward (rice table)
            ApplyHallCamera(aspect);                   // dining hall + function room (GameManager.Building.cs)
        }

        bool TryBuyUpgrade(int cost, System.Action apply)
        {
            if (Data.money < cost) { Sfx.Play("wrong"); return false; }
            Data.money -= cost;
            if (TutorialActive) tutBoughtUpgrade = true;
            bool kitchenBefore = Data.kitchenExt, diningBefore = Data.diningExt, renovatedBefore = Data.renovated, restaurantBefore = Data.restaurant, bigBefore = Data.bigBuilding, upBefore = Data.secondFloor;
            apply();
            Sfx.Play("unlock");
            Builder.ApplyUpgrades(Data);
            if (Data.kitchenExt != kitchenBefore || Data.diningExt != diningBefore || Data.renovated != renovatedBefore || Data.restaurant != restaurantBefore || Data.bigBuilding != bigBefore || Data.secondFloor != upBefore)
            {
                var view = Rig.View;
                InitCameraViews();          // the close-ups widen to take in the annex
                if (view != CameraView.Overview) Rig.SetView(view);
            }
            SaveGame();
            return true;
        }

        void DrawUpgrades(float w)
        {
            float pw = Mathf.Min(960f, w - 40f);
            Rect r = new Rect(w / 2f - pw / 2f, M + TopH + 10f, pw, VirtualHeight - (M + TopH + 10f) - 14f);
            GUI.enabled = ActiveModal == Modal.None;   // nothing under the order screen is clickable
            UiKit.PanelWithHeader(r, "Upgrades", Lang.T("Bilhin bago ang susunod na araw", "Buy before the next day"), UiKit.Blue, "upgrade", false);
            // Staff and decorations have their own screens (kept out of this list)
            float hbw = 160f, hbh = 76f, hby = r.y + 7f + 8f;
            if (UiKit.IconButton(new Rect(r.xMax - 22f - hbw, hby, hbw, hbh), Lang.T("Disenyo", "Decorate"), UiKit.Pink, "star", fontSize: 18)) OpenDecorScreen();
            if (UiKit.IconButton(new Rect(r.xMax - 22f - 2f * hbw - 10f, hby, hbw, hbh), "Staff", UiKit.DarkGreen, "staff", fontSize: 18)) OpenStaffScreen();
            float x = r.x + 28, y = r.y + 112, lw = pw - 56;
            if (Event.current.type == EventType.Repaint) tutBuyRect = Rect.zero;
            DrawUpgradeRows(new Rect(x, y, lw, r.yMax - 100f - y));

            float by = r.yMax - 92f;
            if (GUI.Button(new Rect(x, by, 200, 72), Lang.T("I-reset", "Reset save"), UiKit.Button(UiKit.Gray, 20))) { GUI.enabled = true; ResetSave(); return; }
            int tomorrow = Data.morningDelivery.Sum(e => e.value);
            string orderLabel = Lang.T("Umorder para bukas", "Order for tomorrow") + (tomorrow > 0 ? " (" + tomorrow + ")" : "");
            if (GUI.Button(new Rect(x + 214, by, 270, 72), orderLabel, UiKit.Button(UiKit.Orange, 21))) OpenOrderScreen();
            tutNextDayRect = new Rect(r.xMax - 388, by, 360, 72);
            if (GUI.Button(new Rect(r.xMax - 388, by, 360, 72), Lang.T("Susunod na araw (", "Next day (") + Data.day + ") >", UiKit.Button(UiKit.Green, 26)))
                BeginNextDay();   // night, then sunrise (GameManager.Transitions.cs)
            GUI.enabled = true;
        }

        /// <summary>Upgrades while the stall is closed during prep (before opening). Same list, plus a Close button.</summary>
        public void OpenUpgradesScreen()
        {
            if (ActiveModal != Modal.None || CurrentPhase != Phase.Prep) return;
            ActiveModal = Modal.Upgrades;
            Sfx.Play("tap");
        }

        void DrawUpgradesModal(float w)
        {
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.55f), 2f, 2));   // dim + swallow taps behind
            float pw = Mathf.Min(960f, w - 40f);
            Rect r = new Rect(w / 2f - pw / 2f, 24f, pw, VirtualHeight - 48f);
            if (UiKit.PanelWithHeader(r, "Upgrades", Lang.T("Pera: ", "Money: ") + GameDatabase.Peso(Data.money), UiKit.Blue, "upgrade"))
                ActiveModal = Modal.None;
            float x = r.x + 28, y = r.y + 112, lw = pw - 56;
            DrawUpgradeRows(new Rect(x, y, lw, r.yMax - 24f - y));
        }

        /// <summary>The list of things to buy (shared by the end-of-day screen and the prep Upgrades button). Scrolls.</summary>
        public int DailyWages
        {
            get
            {
                int sum = 0;
                foreach (StaffRole r in System.Enum.GetValues(typeof(StaffRole))) sum += WageOf(r);   // each person's agreed pay
                return sum;
            }
        }

        void PayWages()
        {
            wagesPaidToday = Mathf.Min(DailyWages, Data.money);
            Data.money -= wagesPaidToday;
        }

        public bool HireStaff(StaffRole role)
        {
            switch (role)
            {
                case StaffRole.Cleaner: return !Data.staffCleaner && TryBuyUpgrade(GameDatabase.CleanerHire, () => Data.staffCleaner = true);
                case StaffRole.Stocker: return !Data.staffStocker && TryBuyUpgrade(GameDatabase.StockerHire, () => Data.staffStocker = true);
                case StaffRole.Waiter: return Data.restaurant && !Data.staffWaiter && TryBuyUpgrade(GameDatabase.WaiterHire, () => Data.staffWaiter = true);
                case StaffRole.Server: return HireBlocker(role) == null && !Data.staffServer && TryBuyUpgrade(GameDatabase.ServerHire, () => Data.staffServer = true);
                case StaffRole.Cashier: return HireBlocker(role) == null && !Data.staffCashier && TryBuyUpgrade(GameDatabase.CashierHire, () => Data.staffCashier = true);
                case StaffRole.HeadCook: return HireBlocker(role) == null && !Data.staffHeadCook && TryBuyUpgrade(GameDatabase.HeadCookHire, () => Data.staffHeadCook = true);
                case StaffRole.Cleaner2: return HireBlocker(role) == null && !Data.staffCleaner2 && TryBuyUpgrade(GameDatabase.CleanerHire, () => Data.staffCleaner2 = true);
                case StaffRole.Waiter2: return Data.restaurant && HireBlocker(role) == null && !Data.staffWaiter2 && TryBuyUpgrade(GameDatabase.WaiterHire, () => Data.staffWaiter2 = true);
                case StaffRole.HeadCook2: return HireBlocker(role) == null && !Data.staffHeadCook2 && TryBuyUpgrade(GameDatabase.HeadCookHire, () => Data.staffHeadCook2 = true);
                case StaffRole.Manager: return HireBlocker(role) == null && !Data.staffManager && TryBuyUpgrade(GameDatabase.ManagerHire, () => Data.staffManager = true);
                default: return !Data.staffCook && TryBuyUpgrade(GameDatabase.CookHire, () => Data.staffCook = true);
            }
        }

        float UpgradeRow(float x, float y, float lw, string label, int cost, bool owned, System.Action apply, string ownedText = null,
                         bool locked = false, string lockedText = null)
        {
            UiKit.RowCard(new Rect(x, y, lw, 64f));
            GUI.Label(new Rect(x + 16, y + 4, lw - 280, 52), label, UiKit.Label(21, UiKit.Brown, TextAnchor.MiddleLeft));
            if (owned)
            {
                UiKit.DrawIcon(new Rect(x + lw - 236, y + 12, 34, 34), "check", UiKit.DarkGreen);
                GUI.Label(new Rect(x + lw - 196, y + 4, 190, 52), ownedText ?? Lang.T("Meron na", "Owned"), UiKit.Label(22, UiKit.DarkGreen, TextAnchor.MiddleLeft, true));
            }
            else if (locked)   // needs another upgrade first
            {
                UiKit.DrawIcon(new Rect(x + lw - 236, y + 15, 28, 28), "upgrade", UiKit.Muted);
                GUI.Label(new Rect(x + lw - 202, y + 4, 196, 56), lockedText + "\n" + GameDatabase.Peso(cost), UiKit.Label(18, UiKit.Muted, TextAnchor.MiddleLeft, true));
            }
            else
            {
                bool prev = GUI.enabled;   // keep a parent "disabled" (e.g. under the order screen)
                GUI.enabled = prev && Data.money >= cost;
                if (Data.money >= cost && Event.current.type == EventType.Repaint) NoteTutorialBuyButton(new Rect(x + lw - 240, y + 2, 232, 60));
                if (GUI.Button(new Rect(x + lw - 240, y + 2, 232, 60), Lang.T("Bili ", "Buy ") + GameDatabase.Peso(cost), UiKit.ButtonH(60, UiKit.Green, 22)))
                    TryBuyUpgrade(cost, apply);
                GUI.enabled = prev;
            }
            return y + 72f;
        }
    }
}
