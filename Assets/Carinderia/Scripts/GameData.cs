using System;
using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>One thing you can buy at the palengke. One "pack" is enough for one kaldero (batch).</summary>
    public class IngredientDef
    {
        public string id;
        public string name;     // Filipino
        public string nameEn;   // English
        public int price;
        public bool perishable; // spoils overnight (no fridge yet)
        public int servingsPerPack = 1;   // drinks come by the case: one pack = this many servings in the pantry

        public string Name => Lang.T(name, nameEn);

        public IngredientDef(string id, string name, string nameEn, int price, bool perishable)
        {
            this.id = id;
            this.name = name;
            this.nameEn = nameEn;
            this.price = price;
            this.perishable = perishable;
        }
    }

    /// <summary>A dish you can cook in a kaldero.</summary>
    public class RecipeDef
    {
        public string id;
        public string name;
        public int pricePerServing;
        public int unlockCost;   // 0 = unlocked from the start
        public int servingsPerBatch;
        public float cookSeconds;
        public Color color;
        public Dictionary<string, int> ingredients;
        public string[] steps;   // Filipino: one timing mini-game per step
        public string[] stepsEn; // English
        public string[] Steps => Lang.English && stepsEn != null ? stepsEn : steps;
        public bool merienda;    // afternoon snack (turon, banana cue): sold 3-5 PM, not with rice
        public string shortName; // for tight spots (the counter close-up's name tags); defaults to name
        public string ShortName => string.IsNullOrEmpty(shortName) ? name : shortName;
        public bool premium;     // restaurant dish (lechon kawali, kare-kare): can only be unlocked once you're a restaurant
    }

    public static class GameDatabase
    {
        public const string RiceId = "rice";
        public const string RiceIngredientId = "bigas";
        public const int RicePrice = 12;        // per cup of kanin
        public const int RiceCupsPerKilo = 8;
        // Drinks: bought by the case (Order), served straight from the cooler / jug on the counter.
        public const string SoftdrinksId = "softdrinks", GulamanId = "gulaman";
        public static readonly string[] DrinkIds = { SoftdrinksId, GulamanId };
        public static bool IsDrink(string id) => id == SoftdrinksId || id == GulamanId;
        public const int SoftdrinksPrice = 20, GulamanPrice = 15;
        public const int LeftoverSalePrice = 15;

        // Staff: one-time hire cost + daily wage (paid at closing).
        public const int CleanerHire = 700, CleanerWage = 60;
        public const int StockerHire = 500, StockerWage = 40;
        public const int CookHire = 400, CookWage = 40;
        public const int WaiterHire = 1200, WaiterWage = 90;   // restaurant only
        public const int ServerHire = 900, ServerWage = 70;     // serves at the counter
        public const int CashierHire = 1100, CashierWage = 80;  // takes payment and gives change
        public const int HeadCookHire = 2000, HeadCookWage = 120;   // cooks the ulam
        public const int ManagerHire = 2500, ManagerWage = 150; // wakes slackers, covers for absent staff
        public const int SukiLoanAmount = 250;
        /// <summary>"5-6": borrow 5, pay back 6 — 20% interest, collected daily over LenderDays closings.</summary>
        public const float LenderInterest = 0.20f;
        public const int LenderDays = 10;
        public const int LenderLateFee = 20;
        public static int LenderLimit(int day) => Mathf.Min(3000, 1000 + (day / 3) * 250);

        public static readonly List<IngredientDef> Ingredients = new List<IngredientDef>
        {
            new IngredientDef("baboy",          "Baboy (1 kaldero)",   "Pork (1 pot)",        120, true),
            new IngredientDef("toyo",           "Toyo",                "Soy sauce",            15, false),
            new IngredientDef("suka",           "Suka",                "Vinegar",              15, false),
            new IngredientDef("bawang",         "Bawang",              "Garlic",               10, false),
            new IngredientDef("sibuyas",        "Sibuyas",             "Onion",                10, false),
            new IngredientDef("kamatis",        "Kamatis",             "Tomato",               10, true),
            new IngredientDef("mantika",        "Mantika",             "Cooking oil",          15, false),
            new IngredientDef("sampalok",       "Sinigang mix",        "Tamarind soup mix",    15, false),
            new IngredientDef("gulay_sinigang", "Gulay pang-sinigang", "Sinigang vegetables",  40, true),
            new IngredientDef("tomato_sauce",   "Tomato sauce",        "Tomato sauce",         25, false),
            new IngredientDef("patatas_karot",  "Patatas at karot",    "Potato and carrot",    30, true),
            new IngredientDef("gulay_pinakbet", "Gulay pang-pinakbet", "Pinakbet vegetables",  50, true),
            new IngredientDef("bagoong",        "Bagoong",             "Shrimp paste",         20, false),
            new IngredientDef(RiceIngredientId, "Bigas (1 kilo)",      "Rice (1 kilo)",        55, false),
            new IngredientDef("saba",           "Saging na saba",      "Saba bananas",         35, false),
            new IngredientDef("asukal",         "Asukal na pula",      "Brown sugar",          20, false),
            new IngredientDef("lumpia_wrapper", "Lumpia wrapper",      "Spring roll wrappers", 25, false),
            // Premium (restaurant) dishes
            new IngredientDef("liempo",         "Liempo (1 kaldero)",  "Pork belly (1 pot)",  180, true),
            new IngredientDef("lechon_sauce",   "Sarsa ng lechon",     "Liver sauce",          30, false),
            new IngredientDef("buntot",         "Buntot ng baka (1 kaldero)", "Oxtail (1 pot)", 220, true),
            new IngredientDef("mani",           "Peanut butter",       "Peanut butter",        45, false),
            new IngredientDef("gulay_karekare", "Gulay pang-kare-kare", "Kare-kare vegetables", 50, true),
            // Tinola and Bicol express
            new IngredientDef("manok",          "Manok (1 kaldero)",   "Chicken (1 pot)",     130, true),
            new IngredientDef("luya",           "Luya",                "Ginger",               10, false),
            new IngredientDef("gulay_tinola",   "Sayote at malunggay", "Chayote and moringa",  30, true),
            new IngredientDef("gata",           "Gata",                "Coconut milk",         35, false),
            new IngredientDef("sili",           "Siling haba",         "Green chilies",        15, true),
            // Tortang talong, caldereta, pancit canton
            new IngredientDef("talong",         "Talong",              "Eggplant",             25, true),
            new IngredientDef("itlog",          "Itlog",               "Eggs",                 30, true),
            new IngredientDef("baka",           "Baka (1 kaldero)",    "Beef (1 pot)",        190, true),
            new IngredientDef("pancit",         "Pancit canton",       "Canton noodles",       30, false),
            new IngredientDef(SoftdrinksId,     "Softdrinks (12 bote)", "Softdrinks (12 bottles)", 150, false) { servingsPerPack = 12 },
            new IngredientDef(GulamanId,        "Sago't gulaman (10 baso)", "Sago't gulaman (10 cups)", 70, false) { servingsPerPack = 10 },
            new IngredientDef("supot",          "Supot at baunan (20)", "Take-out packs (20)",  80, false) { servingsPerPack = 20 },
            new IngredientDef("lpg",            "LPG tank (ekstra)",   "LPG tank (spare)",    350, false),
        };

        public static readonly List<RecipeDef> Recipes = new List<RecipeDef>
        {
            new RecipeDef
            {
                id = "adobo", name = "Adobo", pricePerServing = 50, servingsPerBatch = 6, cookSeconds = 6f,
                color = new Color(0.45f, 0.28f, 0.15f),
                ingredients = new Dictionary<string, int> { { "baboy", 1 }, { "toyo", 1 }, { "suka", 1 }, { "bawang", 1 }, { "mantika", 1 } },
                steps = new[] { "Ilagay ang baboy", "Ibuhos ang toyo at suka", "Pakuluan hanggang lumapot" },
                stepsEn = new[] { "Add the pork", "Pour in the soy sauce and vinegar", "Simmer until thick" }
            },
            new RecipeDef
            {
                id = "sinigang", name = "Sinigang", pricePerServing = 55, servingsPerBatch = 6, cookSeconds = 7f,
                color = new Color(0.85f, 0.62f, 0.3f),
                ingredients = new Dictionary<string, int> { { "baboy", 1 }, { "sampalok", 1 }, { "gulay_sinigang", 1 }, { "kamatis", 1 }, { "sibuyas", 1 } },
                steps = new[] { "Pakuluan ang tubig", "Ilagay ang sinigang mix", "Isunod ang gulay (kangkong huli)" },
                stepsEn = new[] { "Boil the water", "Add the sinigang mix", "Add the vegetables (kangkong last)" }
            },
            new RecipeDef
            {
                id = "menudo", name = "Menudo", pricePerServing = 50, unlockCost = 400, servingsPerBatch = 6, cookSeconds = 7f,
                color = new Color(0.8f, 0.25f, 0.15f),
                ingredients = new Dictionary<string, int> { { "baboy", 1 }, { "tomato_sauce", 1 }, { "patatas_karot", 1 }, { "sibuyas", 1 }, { "bawang", 1 }, { "mantika", 1 } },
                steps = new[] { "Igisa ang bawang at sibuyas", "Ilagay ang baboy at sarsa", "Idagdag ang patatas at karot" },
                stepsEn = new[] { "Saute the garlic and onion", "Add the pork and sauce", "Add the potato and carrot" }
            },
            new RecipeDef
            {
                id = "pinakbet", name = "Pinakbet", pricePerServing = 45, unlockCost = 600, servingsPerBatch = 6, cookSeconds = 5f,
                color = new Color(0.3f, 0.6f, 0.25f),
                ingredients = new Dictionary<string, int> { { "gulay_pinakbet", 1 }, { "bagoong", 1 }, { "kamatis", 1 }, { "bawang", 1 }, { "mantika", 1 } },
                steps = new[] { "Igisa ang bagoong", "Ilagay ang kalabasa", "I-toss ang gulay (huwag haluin)" },
                stepsEn = new[] { "Saute the shrimp paste", "Add the squash", "Toss the vegetables (don't stir)" }
            },
            new RecipeDef
            {
                id = "tinola", name = "Tinola", pricePerServing = 55, unlockCost = 500, servingsPerBatch = 6, cookSeconds = 7f,
                color = new Color(0.83f, 0.8f, 0.48f),
                ingredients = new Dictionary<string, int> { { "manok", 1 }, { "luya", 1 }, { "gulay_tinola", 1 }, { "sibuyas", 1 }, { "bawang", 1 } },
                steps = new[] { "Igisa ang luya", "Ilagay ang manok at tubig", "Isunod ang sayote at malunggay" },
                stepsEn = new[] { "Saute the ginger", "Add the chicken and water", "Add the chayote and moringa" }
            },
            new RecipeDef
            {
                id = "bicolexpress", name = "Bicol express", shortName = "Bicol", pricePerServing = 60, unlockCost = 800, servingsPerBatch = 6, cookSeconds = 7f,
                color = new Color(0.92f, 0.78f, 0.55f),
                ingredients = new Dictionary<string, int> { { "baboy", 1 }, { "gata", 1 }, { "sili", 1 }, { "bagoong", 1 }, { "bawang", 1 } },
                steps = new[] { "Igisa ang bawang at baboy", "Ibuhos ang gata", "Ilagay ang sili at palaputin" },
                stepsEn = new[] { "Saute the garlic and pork", "Pour in the coconut milk", "Add the chilies and thicken" }
            },
            new RecipeDef
            {
                id = "tortangtalong", name = "Tortang talong", shortName = "Torta", pricePerServing = 35, unlockCost = 300, servingsPerBatch = 6, cookSeconds = 5f,
                color = new Color(0.86f, 0.66f, 0.2f),
                ingredients = new Dictionary<string, int> { { "talong", 1 }, { "itlog", 1 }, { "sibuyas", 1 }, { "mantika", 1 } },
                steps = new[] { "Ihawin ang talong", "Isawsaw sa binating itlog", "Iprito hanggang golden" },
                stepsEn = new[] { "Grill the eggplant", "Dip in beaten egg", "Fry until golden" }
            },
            new RecipeDef
            {
                id = "caldereta", name = "Caldereta", pricePerServing = 70, unlockCost = 1000, servingsPerBatch = 6, cookSeconds = 8f,
                color = new Color(0.66f, 0.2f, 0.08f),
                ingredients = new Dictionary<string, int> { { "baka", 1 }, { "tomato_sauce", 1 }, { "patatas_karot", 1 }, { "sibuyas", 1 }, { "bawang", 1 } },
                steps = new[] { "Igisa ang bawang at baka", "Ibuhos ang tomato sauce", "Idagdag ang patatas at karot" },
                stepsEn = new[] { "Saute the garlic and beef", "Pour in the tomato sauce", "Add the potato and carrot" }
            },
            // Premium dishes (restaurant only): pricier plates that the sit-down crowd loves
            new RecipeDef
            {
                id = "lechonkawali", name = "Lechon kawali", shortName = "Lechon", pricePerServing = 85, unlockCost = 1500, servingsPerBatch = 6, cookSeconds = 8f,
                color = new Color(0.78f, 0.52f, 0.25f), premium = true,
                ingredients = new Dictionary<string, int> { { "liempo", 1 }, { "bawang", 1 }, { "mantika", 1 }, { "lechon_sauce", 1 } },
                steps = new[] { "Pakuluan ang liempo", "Iprito hanggang lumutong", "Hiwain at ihain kasama ang sarsa" },
                stepsEn = new[] { "Boil the pork belly", "Deep-fry until crispy", "Chop and serve with the sauce" }
            },
            new RecipeDef
            {
                id = "karekare", name = "Kare-kare", pricePerServing = 95, unlockCost = 2000, servingsPerBatch = 6, cookSeconds = 9f,
                color = new Color(0.86f, 0.5f, 0.2f), premium = true,
                ingredients = new Dictionary<string, int> { { "buntot", 1 }, { "mani", 1 }, { "gulay_karekare", 1 }, { "sibuyas", 1 }, { "bagoong", 1 } },
                steps = new[] { "Palambutin ang buntot ng baka", "Ihalo ang peanut butter", "Ilagay ang gulay, ihain kasama ang bagoong" },
                stepsEn = new[] { "Simmer the oxtail until tender", "Stir in the peanut butter", "Add the vegetables, serve with bagoong" }
            },
            // Merienda (unlock one in Upgrades to open the 3-5 PM merienda rush)
            new RecipeDef
            {
                id = "bananacue", name = "Banana cue", shortName = "B. cue", pricePerServing = 15, unlockCost = 350, servingsPerBatch = 8, cookSeconds = 5f,
                color = new Color(0.85f, 0.55f, 0.2f), merienda = true,
                ingredients = new Dictionary<string, int> { { "saba", 1 }, { "asukal", 1 }, { "mantika", 1 } },
                steps = new[] { "Iprito ang saba", "Ibudbod ang asukal", "Ituhog sa stick" },
                stepsEn = new[] { "Fry the saba", "Sprinkle the sugar", "Skewer on sticks" }
            },
            new RecipeDef
            {
                id = "pancit", name = "Pancit canton", shortName = "Pancit", pricePerServing = 20, unlockCost = 500, servingsPerBatch = 8, cookSeconds = 5f,
                color = new Color(0.88f, 0.68f, 0.24f), merienda = true,
                ingredients = new Dictionary<string, int> { { "pancit", 1 }, { "toyo", 1 }, { "bawang", 1 }, { "sibuyas", 1 }, { "mantika", 1 } },
                steps = new[] { "Igisa ang bawang at sibuyas", "Ilagay ang toyo at pancit", "I-toss ang pancit" },
                stepsEn = new[] { "Saute the garlic and onion", "Add soy sauce and noodles", "Toss the noodles" }
            },
            new RecipeDef
            {
                id = "turon", name = "Turon", pricePerServing = 18, unlockCost = 450, servingsPerBatch = 8, cookSeconds = 5f,
                color = new Color(0.9f, 0.68f, 0.3f), merienda = true,
                ingredients = new Dictionary<string, int> { { "saba", 1 }, { "lumpia_wrapper", 1 }, { "asukal", 1 }, { "mantika", 1 } },
                steps = new[] { "Ibalot ang saba sa wrapper", "Iprito hanggang golden", "Ibudbod ang asukal" },
                stepsEn = new[] { "Wrap the saba", "Fry until golden", "Sprinkle the sugar" }
            },
        };

        public static IngredientDef GetIngredient(string id) => Ingredients.Find(i => i.id == id);
        public static RecipeDef GetRecipe(string id) => Recipes.Find(r => r.id == id);

        public static string DisplayName(string itemId)
        {
            if (itemId == RiceId) return Lang.T("Kanin", "Rice");
            if (itemId == SoftdrinksId) return "Softdrinks";
            if (itemId == GulamanId) return "Gulaman";
            var r = GetRecipe(itemId);
            return r != null ? r.name : itemId;
        }

        /// <summary>Menu prices go up after the renovation (1.2). Set from the save when it loads.</summary>
        public static float PriceMultiplier = 1f;
        /// <summary>Your own menu price changes and specialty mark-up, per dish (set by GameManager.Life3.cs).</summary>
        public static System.Func<string, int> PriceAdjust;

        public static int ItemPrice(string itemId)
        {
            int p;
            if (itemId == RiceId) p = RicePrice;
            else if (itemId == SoftdrinksId) p = SoftdrinksPrice;
            else if (itemId == GulamanId) p = GulamanPrice;
            else { var r = GetRecipe(itemId); p = r != null ? r.pricePerServing + (PriceAdjust != null ? PriceAdjust(itemId) : 0) : 0; }
            return Marked(p);
        }

        /// <summary>Applies the price multiplier; dishes and drinks stay on round 5-peso prices so change is easy.</summary>
        public static int Marked(int basePrice)
        {
            if (PriceMultiplier == 1f || basePrice <= 0) return basePrice;
            float m = basePrice * PriceMultiplier;
            return basePrice >= 15 ? Mathf.RoundToInt(m / 5f) * 5 : Mathf.RoundToInt(m);
        }

        /// <summary>Peso text. Uses "P" because the default Unity font may not have the peso sign.</summary>
        public static string Peso(int amount) => "P" + amount.ToString("N0");
    }

    [Serializable]
    public class PlacedDecor
    {
        public string id;
        public int zone, ix, iz, rot, color;
    }

    [Serializable]
    public class StaffLookData
    {
        public string role;
        public int shirt, cap, apron, skin, hair, iris;
        public string eyes;
        // your own avatar only ("Itsura mo"): 0 = boy, 1 = girl; hair style, mouth, hat ("none" / "toque"...), glasses.
        // Empty = the default for that body (older saves).
        public int gender;
        public string hairStyle, mouth, hat;
        public bool glasses;
        public string outfit;          // "" / "barong" / "filipiniana" / "chef" (unlocked as you grow)
        public string accs = "";       // extras, comma separated: mask, flower, towel, hairnet, mole, freckles, beard
        public bool noApron;
        public bool HasAcc(string a) => !string.IsNullOrEmpty(accs) && ("," + accs + ",").Contains("," + a + ",");
        public void SetAcc(string a, bool on)
        {
            var list = new List<string>(string.IsNullOrEmpty(accs) ? new string[0] : accs.Split(','));
            list.Remove(a);
            if (on) list.Add(a);
            accs = string.Join(",", list);
        }

        public StaffLookData Copy() => (StaffLookData)MemberwiseClone();
    }

    /// <summary>Who you hired for a job (from the interview): their name, how hardworking and fast they are, their pay,
    /// and how often you caught them slacking.</summary>
    [Serializable]
    public class StaffProfile
    {
        public string role, name;
        public int age, sipag = 3, bilis = 3, wage;
        public int lazyCount, hiredDay;
        public int lastRaiseDay, raiseAsk, refusals, happyUntilDay;   // staff life (GameManager.Life.cs)
    }

    /// <summary>A customer's review of the stall (the Reviews app).</summary>
    [Serializable]
    public class ReviewEntry
    {
        public int day, stars;
        public string name, fil, en;
    }

    /// <summary>A catering job booked ahead (kasal, binyag, birthday, lamay).</summary>
    [Serializable]
    public class CateringJob
    {
        public int day, servings, delivered, price, deposit;
        public string recipeId, client, kind;
        public bool accepted, settled;
    }

    /// <summary>One day in the kuwaderno (notebook): what came in and went out.</summary>
    [Serializable]
    public class DayLedger
    {
        public int day, sales, tips, spent, wages, bills, profit, endMoney;
    }

    [Serializable]
    public class IntEntry
    {
        public string id;
        public int value;
    }

    /// <summary>Everything written to disk. Bump saveVersion when the shape changes.</summary>
    [Serializable]
    public class SaveData
    {
        public int saveVersion = 2;   // 2: permits & milestones
        public int day = 1;
        public int money = 1000;
        public float reputation = 3f;
        public int burners = 2;
        public int counterSlots = 3;   // 4 = "2nd serving spot" upgrade owned (kept for old saves)
        /// <summary>Customers served at the counter at once: 1, or 2 with the upgrade. Everyone else lines up.</summary>
        public int ServingSpots => counterSlots >= 4 ? 2 : 1;
        public bool hasFan;
        public bool hasSignage;
        public bool calculatorHelper; // old setting, no longer used (change is always shown)
        public bool hideChange;       // hard mode: don't show the change due
        public bool easyMode;         // easy mode (kids / new players): slower patience, no pa-lista, "exact change" button
        public List<IntEntry> pantry = new List<IntEntry>();
        public List<IntEntry> mastery = new List<IntEntry>();
        public List<string> unlockedRecipes = new List<string> { "adobo", "sinigang" };
        public int loan; // suki loan still owed
        public int lenderOwed;   // 5-6 loan: total still owed (principal + 20%)
        public int lenderDaily;  // 5-6 loan: hulog collected at each closing
        public int lenderMissed; // days the hulog could not be paid in full
        public int lenderSinceDay; // 5-6 loan: the day it was taken (the first hulog is the next day's closing)
        public bool lenderIntroSeen;   // Mang Kanor's loan scene has played (he explains 5-6)
        public bool lenderCollectSeen; // his first collection at closing has been explained
        public List<IntEntry> morningDelivery = new List<IntEntry>(); // ordered after closing, arrives next morning
        public bool staffCleaner, staffStocker, staffCook;            // hired helpers (each does one job)
        public bool staffWaiter;                                      // restaurant: takes orders and serves tables
        public bool staffServer, staffCashier, staffHeadCook;         // counter server, cashier, head cook (GameManager.Staff2.cs)
        public bool staffManager;                                     // wakes sleeping staff, covers for absent ones
        public bool staffCleaner2, staffWaiter2, staffHeadCook2;      // a second of each
        public bool restaurant;                                       // stage 3: table service
        public bool bigBuilding;                                      // restaurant: the dining hall wing on the left (4 tables)
        public bool secondFloor;                                      // restaurant: function room upstairs over the hall (4 tables, parties)
        public bool tutorialDone;                                     // first-day guide finished or skipped
        public bool extraTable;                                       // 3rd dining table (3 more seats)
        public bool kitchenExt;                                       // store extension: kitchen annex (refrigerator)
        public bool diningExt;                                        // store extension: dining annex (2 tables, 6 seats)
        public bool renovated;                                        // stage 2: renovation (+20% prices, Cozy +2)
        public string storeName = "";                                 // on the sign out front ("" = default)
        public string playerName = "";                                // asked when starting a new game (the sign says KAINAN NI <NAME>)
        public string looksSeen = "";
        public List<int> stickers = new List<int>();                  // sticker album: how many of each (GameManager.Jobs.cs)                                 // unlocked avatar items already announced (GameManager.Looks.cs)
        public const string DefaultStoreName = "KAIN NA! KAINAN";
        public string StoreName => string.IsNullOrEmpty(storeName) ? DefaultStoreName : storeName;
        public bool AnyExtension => kitchenExt || diningExt;
        public bool decorPlants, decorTv, decorLights;                // cozy decorations: each = +1 Cozy
        /// <summary>Cozy points from decorations: +10% tips and +0.01 reputation per closing, each.</summary>
        public int Cozy => (renovated ? 2 : 0) + (decorPlants ? 1 : 0) + (decorTv ? 1 : 0) + (decorLights ? 1 : 0) + Mathf.Min(4, decor.Count / 2);
        /// <summary>Decorations the player bought and placed (Decorate mode). Every 2 pieces = +1 Cozy (up to +4).</summary>
        public List<PlacedDecor> decor = new List<PlacedDecor>();
        /// <summary>How each staff member looks (Customize staff).</summary>
        public List<StaffLookData> staffLooks = new List<StaffLookData>();
        /// <summary>The hired staff members themselves (name, sipag, bilis, wage) - GameManager.Hiring.cs.</summary>
        public List<StaffProfile> staffProfiles = new List<StaffProfile>();
        public int firedCount;
        // Life (GameManager.Life.cs): bills, the kuwaderno and the ipon jar
        public int billsOwed;
        public bool powerCut;
        public List<DayLedger> ledger = new List<DayLedger>();
        public int ipon, iponGoal, iponDone;
        // More life (GameManager.Life3.cs)
        public List<ReviewEntry> reviews = new List<ReviewEntry>();
        public int featuredDay = -100, competitorDay;
        public List<IntEntry> priceAdj = new List<IntEntry>();   // recipe id -> pesos added to the menu price
        public List<string> specialties = new List<string>();     // dishes with your own twist (Recipe Lab)
        public List<string> labTried = new List<string>();
        public List<CateringJob> catering = new List<CateringJob>();
        public bool nightShift;
        // Restaurant (GameManager.Restaurant2.cs)
        public bool aircon, shareServiceCharge = true;
        public string criticNote = "";
        public List<IntEntry> regularVisits = new List<IntEntry>();   // times each regular has been served
        // ---- realistic growth (GameManager.Permits.cs) ----
        public List<string> permits = new List<string>();             // approved: barangay, business, dti, sanitary, fire
        public List<IntEntry> permitApps = new List<IntEntry>();      // filed: id -> day it is approved
        public int totalServed;                                       // customers served, all days
        public int cleanDays;                                         // closings in a row with a clean floor
        public bool hasExtinguisher;
        public string building = "";                                  // "renovation" / "restaurant" while builders work
        public int buildDaysLeft;
        // ---- kitchen (GameManager.Kitchen.cs) ----
        public float gas = 100f;                                      // LPG left in the tank (100 = full, 200 with the big tank)
        public bool hasSteamer, hasFridge, bigTank;
        /// <summary>Bought by itself, or it came with the kitchen extension.</summary>
        public bool HasFridge => hasFridge || kitchenExt;
        public List<IntEntry> fridge = new List<IntEntry>();          // leftover servings kept overnight
        // ---- plates, take-out, utang (GameManager.Realism.cs) ----
        public int portion = 1;                                       // serving size: 0 tipid (small), 1 tama, 2 busog (big)
        public bool dishRack;                                         // +8 plates
        public List<IntEntry> utang = new List<IntEntry>();           // suki who said "pa-lista": regular id -> amount owed
        public List<IntEntry> utangSince = new List<IntEntry>();      // regular id -> the day they first owed
        public List<IntEntry> utangSkips = new List<IntEntry>();      // regular id -> visits they put off paying
        // ---- scrapbook and suki visits (GameManager.Scrapbook.cs, GameManager.Visits.cs) ----
        public List<IntEntry> memories = new List<IntEntry>();        // scrapbook page id -> the day it happened
    }
}
