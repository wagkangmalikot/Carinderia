using System.Linq;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// More of real carinderia life (only with RealisticProgress):
    ///  - Plates: dine-in needs a clean plate. Cleared plates go to the sink and must be washed ("Hugasan").
    ///    The cleaner washes them for you; a dish rack upgrade adds more plates.
    ///  - Take-out packs: every take-out uses a pack (supot at baunan) bought in Order. No packs = unhappy customer.
    ///  - Utang (pa-lista): a suki sometimes asks to pay next time. Say yes and they usually pay it back on their
    ///    next visit (with a thank-you tip); say no and they're a bit disappointed.
    ///  - Palengke prices: ingredient prices change every day (cheap pork today, pricey vegetables tomorrow).
    ///  - Rice timing: a kilo takes longer to saing, and rice on the display cools down. Cook it in time.
    ///  - Portions: tipid (more servings, smaller) / tama / busog (fewer servings, happier customers).
    ///  - Prep: washing and chopping is the first cooking step (the hired cook does it for you).
    /// </summary>
    public partial class GameManager
    {
        public const string PackId = "supot";
        public const int BasePlates = 8, RackPlates = 8, DishRackCost = 500;
        public const float UtangAskChance = 0.2f, UtangPayBackChance = 0.85f;

        int sinkPlates;                 // used plates waiting to be washed
        float autoWashAt;

        public int PlatesOwned => BasePlates + (Data.dishRack ? RackPlates : 0);
        int PlatesOnTables => Builder == null ? 0 : Builder.Seats.Count(s => s.occupant != null || s.dirty);
        public int CleanPlates => Mathf.Max(0, PlatesOwned - PlatesOnTables - sinkPlates);
        public int SinkPlates => sinkPlates;
        bool ShowWashButton => RealisticProgress && CurrentPhase == Phase.Service && sinkPlates > 0 && !Washing && !Data.staffCleaner;   // a cleaner washes for you

        /// <summary>A cleared plate goes to the sink.</summary>
        void PlateToSink() { if (RealisticProgress) sinkPlates++; }

        /// <summary>Pots the hired cook still has to wash and chop for (just for show: the food is already cooking).</summary>
        public int PrepRequests { get; set; }
        /// <summary>The washing screen is open (GameManager.Wash.cs).</summary>
        public bool Washing => ActiveModal == Modal.Wash;

        /// <summary>Wash the dishes in the lababo: opens the washing screen (scrub each plate).
        /// instant = all done right away (the cleaner already spent the time at the sink, and tests).</summary>
        public void WashPlates(bool instant = false)
        {
            if (sinkPlates <= 0 || Washing) return;
            if (instant) { FinishWashing(); return; }
            OpenWashScreen();
        }

        void FinishWashing()
        {
            int n = sinkPlates;
            sinkPlates = 0;
            if (n <= 0) return;
            Sfx.Play("clean");
            Toast(Lang.T("Nahugasan ang " + n + " pinggan.", "Washed " + n + (n == 1 ? " plate." : " plates.")));
        }

        /// <summary>Without a sink model, a hired cleaner washes a plate every few seconds.</summary>
        void UpdateAutoWash()
        {
            if (!RealisticProgress || !Data.staffCleaner || sinkPlates <= 0 || CurrentPhase != Phase.Service) return;
            if (Builder != null && Builder.HasPrepStations) return;   // the cleaner walks to the lababo instead (StaffWorker)
            if (Time.time < autoWashAt) return;
            autoWashAt = Time.time + 3f;
            sinkPlates--;
        }

        /// <summary>Dine-in at the counter: is there a clean plate? (uses nothing; the seated diner counts as a plate)</summary>
        bool HasCleanPlateForDiner() => !RealisticProgress || CleanPlates > 0;

        /// <summary>Food to go: one take-out pack. Returns a complaint to add to the message (or "").</summary>
        string UseTakeoutPack()
        {
            if (!RealisticProgress) return "";
            if (GetPantry(PackId) > 0) { AddPantry(PackId, -1); return ""; }
            ChangeReputation(-0.03f);
            return Lang.T("  \"Walang supot? Hawak ko na lang...\" (Bumili ng supot sa Order)", "  \"No bag? I'll just carry it...\" (Buy take-out packs in Order)");
        }

        // ------------------------------------------------------------------ utang (pa-lista)
        public int UtangOf(string regularId)
        {
            if (string.IsNullOrEmpty(regularId)) return 0;
            var e = Data.utang.Find(u => u.id == regularId);
            return e != null ? e.value : 0;
        }

        public int UtangTotal => Data.utang.Sum(u => u.value);

        public void AddUtang(string regularId, int amount)
        {
            var e = Data.utang.Find(u => u.id == regularId);
            if (e == null) Data.utang.Add(new IntEntry { id = regularId, value = amount });
            else e.value += amount;
        }

        public void ClearUtang(string regularId) => Data.utang.RemoveAll(u => u.id == regularId);

        /// <summary>Said yes to "pa-lista": they take the food now and owe the total.</summary>
        public void AcceptUtang(Customer c, int total)
        {
            AddUtang(c.RegularId, total);
            ChangeReputation(0.03f);
            OnPaymentDone(c, 0, 0, true, Lang.T("Nailista: " + c.RegularName + " " + GameDatabase.Peso(total) + ". \"Salamat, babayaran ko sa susunod!\"",
                                                "On the list: " + c.RegularName + " " + GameDatabase.Peso(total) + ". \"Thanks, I'll pay next time!\""));
        }
    
        // ------------------------------------------------------------------ palengke daily prices
        /// <summary>Today's market price: each ingredient goes 20% cheaper to 25% pricier, changing every day.</summary>
        public int PriceOf(IngredientDef ing)
        {
            if (ing == null) return 0;
            if (!RealisticProgress || ing.id == LpgId || ing.id == PackId) return ing.price;
            return Mathf.Max(1, Mathf.RoundToInt(ing.price * PriceFactor(ing.id, Data.day)));
        }

        static float PriceFactor(string id, int day)
        {
            unchecked
            {
                int h = 17;
                foreach (char ch in id) h = h * 31 + ch;
                h = h * 31 + day * 7919;
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                float t = (h & 0xffff) / 65535f;
                return 0.8f + t * 0.45f;
            }
        }

        /// <summary>Morning: the palengke news (the best deal and the biggest price jump today).</summary>
        void MarketNewsToast()
        {
            if (!RealisticProgress || Data.day <= 1) return;
            var list = MarketIngredients().Where(i => i.id != LpgId && i.id != PackId).ToList();
            if (list.Count == 0) return;
            var cheap = list.OrderBy(i => PriceFactor(i.id, Data.day)).First();
            var dear = list.OrderByDescending(i => PriceFactor(i.id, Data.day)).First();
            Toast(Lang.T("Palengke ngayon: mura ang " + cheap.Name + ", mahal ang " + dear.Name + ".",
                         "Market today: " + cheap.Name + " is cheap, " + dear.Name + " is expensive."));
        }

        // ------------------------------------------------------------------ rice timing
        bool coldRiceToastShown;
        float ColdRiceStars()
        {
            if (!coldRiceToastShown)
            {
                coldRiceToastShown = true;
                Toast(Lang.T("Malamig na ang kanin. Magsaing ng bago bago maubos!", "The rice has gone cold. Cook a fresh pot before it runs out!"));
            }
            return 1f;
        }

        // ------------------------------------------------------------------ portions
        public int ServingsPerBatch(RecipeDef r)
        {
            if (r == null) return 0;
            if (!RealisticProgress) return r.servingsPerBatch;
            return Data.portion == 0 ? r.servingsPerBatch + 2 : Data.portion == 2 ? Mathf.Max(1, r.servingsPerBatch - 1) : r.servingsPerBatch;
        }

        float PortionStars(float stars) => Data.portion == 0 ? Mathf.Max(1f, stars - 0.5f) : Data.portion == 2 ? stars + 0.5f : stars;

        float PortionRow(float x, float y, float lw)
        {
            const float h = 72f;
            UiKit.RowCard(new Rect(x, y, lw, h));
            GUI.Label(new Rect(x + 16f, y + 6f, 220f, 30f), Lang.T("Sukat ng ulam", "Portion size"), UiKit.Label(22, UiKit.Brown, TextAnchor.MiddleLeft, true));
            string note = Data.portion == 0 ? Lang.T("Tipid: +2 serving bawat kaldero, mas kaunting tip", "Small: +2 servings a pot, smaller tips")
                        : Data.portion == 2 ? Lang.T("Busog: -1 serving, mas masaya ang customer", "Big: 1 serving less, happier customers")
                        : Lang.T("Tama lang: 6 serving bawat kaldero", "Regular: 6 servings a pot");
            GUI.Label(new Rect(x + 16f, y + 38f, lw - 420f, 30f), note, FitLabel(UiKit.Label(16, UiKit.Muted, TextAnchor.MiddleLeft), note, lw - 420f, 12));
            string[] names = { Lang.T("Tipid", "Small"), Lang.T("Tama", "Regular"), Lang.T("Busog", "Big") };
            float bw = 120f;
            for (int i = 0; i < 3; i++)
            {
                var b = new Rect(x + lw - 3 * (bw + 6f) - 2f + i * (bw + 6f), y + 8f, bw, 56f);
                if (GUI.Button(b, names[i], UiKit.ButtonH(56, Data.portion == i ? UiKit.Orange : UiKit.Gray, 20)) && Data.portion != i)
                {
                    Data.portion = i;
                    Sfx.Play("tap");
                }
            }
            return y + h + 8f;
        }

        // ------------------------------------------------------------------ prep: wash and chop
        /// <summary>Realistic: you wash and chop before cooking — the first step of the cooking mini-game.
        /// A hired cook does it for you (and is shown chopping at the sangkalan).</summary>
        bool NeedsPrep(RecipeDef r) => RealisticProgress && !Data.staffCook && !TutorialActive && r != null;
    }
}
