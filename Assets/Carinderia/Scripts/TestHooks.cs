using System.Collections.Generic;

namespace Carinderia
{
    // Small entry points used only by the automated tests (Assets/Carinderia/Tests).
    // They call the same code the buttons call, without needing clicks.

    public partial class GameManager
    {
        public bool Test_Buy(string ingredientId) => Buy(GameDatabase.GetIngredient(ingredientId));
        public void Test_BuyFor(string recipeId) => BuyMissingFor(GameDatabase.GetRecipe(recipeId));
        public void Test_GoToStall() => GoToStall();
        public bool Test_LabelInView(UnityEngine.Vector3 world) => LabelInView(world);
        public void Test_SetQuitPrompt(bool open) => SetQuitPrompt(open);
        public bool Test_QuitPromptOpen => quitPrompt;
        public void Test_AppPause(bool paused) => OnApplicationPause(paused);
        public void Test_OpenStall() => OpenStall();
        public void Test_CloseDay() => ForceEnterClosing();
        public void Test_SellLeftovers() => SellLeftovers();
        public void Test_FinishClosing() => FinishClosing();
        public void Test_StartDay() => StartDay();
        public void Test_ContinueFromMenu() => ContinueFromMenu();
        public UnityEngine.Vector2 Test_ViewButtonCenter(int i) => ViewButtonRect(i).center;
        public UnityEngine.Vector2 Test_OrderButtonCenter => OrderButtonRect.center;
        public UnityEngine.Vector2 Test_TutorialCardCenter => tutorialCardRect.center;
        public void Test_JumpTutorial(string englishStart)
        {
            int i = System.Array.FindIndex(tutorial, t => t.en.StartsWith(englishStart));
            if (i >= 0) TutorialIndex = i;
        }
        public UnityEngine.Vector2 Test_GuiPoint(UnityEngine.Vector3 world) => WorldPoint(world) ?? new UnityEngine.Vector2(-999f, -999f);
        public void Test_CloseFeedback() => CloseFeedback();
        public bool Test_UseGas() => UseGasForBatch();
        public void Test_FillSink(int n) => sinkPlates = n;
        public void Test_PickRecipe(string recipeId, int burnerIndex) { pickerBurner = Burners[burnerIndex]; StartCooking(GameDatabase.GetRecipe(recipeId)); }
        public static float Test_PriceFactor(string id, int day) => PriceFactor(id, day);
        public void Test_StoreFridge() => StoreLeftoversInFridge();
        public void Test_TakeFridge() => TakeLeftoversFromFridge();
        public void Test_Overnight() { AdvancePermitsAndBuilding(); Data.day++; }
        public string Test_ProgressBlocker(string upgrade) => ProgressBlocker(upgrade);
        public void Test_FillFeedback(int stars, string text) { feedbackStars = stars; feedbackText = text; }
        public bool Test_TutorialOnRiceReminder => TutorialActive && tutorial[TutorialIndex].en.StartsWith("No rice");
        public void Test_EndLunch() => ServiceTimeLeft = 0.01f;
        public void Test_SkipToDinner() => ServiceTimeLeft = NightSeconds - 1f;
        public void Test_OrderTab(int tab) => orderTab = tab;
        public bool Test_BuyDecor(string id) { StartNewDecor(DecorLibrary.Get(id)); return BuySelectedNew(); }
        public UnityEngine.GameObject Test_DecorObject(int i) => decorObjects[i];
        public void Test_SkipToMerienda() => ServiceTimeLeft = MeriendaToday ? MeriendaSeconds - 1f : 0.01f;
        public void Test_StartDayAt(int day) { Data.day = day; StartDay(); }
        public void Test_ForceGoalDone() { GoalKindToday = GoalKind.Customers; GoalTarget = 0; }
        public bool Test_BuyExtraTable() => TryBuyUpgrade(900, () => Data.extraTable = true);
        public bool Test_BuyFan() => TryBuyUpgrade(600, () => Data.hasFan = true);
        public bool Test_BuyThirdBurner() => TryBuyUpgrade(1500, () => Data.burners = 3);
        public bool Test_UnlockRecipe(string recipeId) => TryUnlockRecipe(GameDatabase.GetRecipe(recipeId));
        public List<string> Test_MarketIngredientIds() => MarketIngredients().ConvertAll(i => i.id);
        public string Test_SavePath => SavePath;
        public int Test_Served => served;
        public int Test_Lost => lost;
        public int Test_PaymentsCorrect => paymentsCorrect;
        public int Test_DayEarnings => dayEarnings;
        public void Test_SetDayEarnings(int v) => dayEarnings = v;
        public void Test_ClearPantry() => pantry.Clear();

        public void Test_TryOpenStall() => TryOpenStall();
        public string Test_OpenTaskDoing => openTaskDoing;
        public bool Test_OpenTaskManual => openTaskManual;
        public void Test_SetMastery(string recipeId, int pots) { mastery[recipeId] = pots; ApplyPlating(); }
        public void Test_OpenScrapbook() { ActiveModal = Modal.None; OpenPhone(); phoneApp = PhoneApp.Scrapbook; }

        /// <summary>Cook without the mini-game: uses the ingredients and puts the dish on a burner.</summary>
        public void Test_Cook(string recipeId, int burnerIndex, int stars)
        {
            var r = GameDatabase.GetRecipe(recipeId);
            foreach (var kv in r.ingredients) AddPantry(kv.Key, -kv.Value);
            MenuToday.Add(r.id);
            Burners[burnerIndex].StartCooking(r, stars);
        }
    }

    public partial class Customer
    {
        public void Test_SetPatience(float p) { Patience = p; if (MaxPatience < p) MaxPatience = p; }
        public void Test_SetDineIn(bool v) => WantsDineIn = v;
    }

    public partial class PaymentController
    {
        public int Test_Total => total;
        public int Test_Paid => paid;
        public string Test_Feedback => feedback;
        public void Test_SetPaid(int amount) => paid = amount;
        public void Test_Give(params int[] coins) { given.Clear(); given.AddRange(coins); Give(); }
        public void Test_GiveCurrent() => Give();
    }

    public partial class CustomerSpawner
    {
        public Customer Test_Spawn(Dictionary<string, int> order) => TrySpawn(order);
        /// <summary>A restaurant diner who walks straight to a free table (null if every seat is taken).</summary>
        public Customer Test_SpawnAtTable(Dictionary<string, int> order) => TrySpawn(order, true);
        public Dictionary<string, int> Test_GenerateOrder() => GenerateOrder(GameManager.Instance);
    }
}
