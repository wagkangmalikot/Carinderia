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
    ///  - Prep: ingredients are washed and chopped before cooking (the hired cook does it for you).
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
        bool ShowWashButton => RealisticProgress && CurrentPhase == Phase.Service && sinkPlates > 0;

        /// <summary>A cleared plate goes to the sink.</summary>
        void PlateToSink() { if (RealisticProgress) sinkPlates++; }

        public void WashPlates()
        {
            if (sinkPlates <= 0) return;
            int n = sinkPlates;
            sinkPlates = 0;
            Sfx.Play("clean");
            Toast(Lang.T("Nahugasan ang " + n + " pinggan.", "Washed " + n + (n == 1 ? " plate." : " plates.")));
        }

        /// <summary>The cleaner washes a plate every few seconds.</summary>
        void UpdateAutoWash()
        {
            if (!RealisticProgress || !Data.staffCleaner || sinkPlates <= 0 || CurrentPhase != Phase.Service) return;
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
        public const int PrepChops = 5;
        RecipeDef prepRecipe;
        int prepChops;
        public RecipeDef PrepRecipe => prepRecipe;

        bool NeedsPrep(RecipeDef r) => RealisticProgress && !Data.staffCook && !TutorialActive && r != null;

        bool GasAvailable => !RealisticProgress || Data.gas >= GasPerBatch || GetPantry(LpgId) > 0;

        void BeginPrep(RecipeDef r)
        {
            if (!GasAvailable) { UseGasForBatch(); ActiveModal = Modal.None; return; }   // shows the out-of-gas message
            prepRecipe = r;
            prepChops = 0;
            ActiveModal = Modal.Prep;
        }

        /// <summary>One chop. After enough, the ingredients go in and cooking starts.</summary>
        public void PrepChop()
        {
            if (prepRecipe == null) return;
            prepChops++;
            Sfx.Play(prepChops >= PrepChops ? "cook_good" : "tap");
            if (prepChops < PrepChops) return;
            var r = prepRecipe;
            prepRecipe = null;
            ActiveModal = Modal.None;
            StartCookingNow(r);
        }

        void DrawPrepModal(float w)
        {
            if (prepRecipe == null) { ActiveModal = Modal.None; return; }
            float pw = Mathf.Min(760f, w - 40f), ph = 520f;
            Rect r = new Rect(w / 2f - pw / 2f, VirtualHeight / 2f - ph / 2f, pw, ph);
            if (UiKit.PanelWithHeader(r, Lang.T("Maghanda", "Prep"), prepRecipe.name, UiKit.Red, "pot"))
            { prepRecipe = null; ActiveModal = Modal.None; return; }
            float x = r.x + 30f, lw = pw - 60f, y = r.y + 90f;
            GUI.Label(new Rect(x, y, lw, 34f), Lang.T("Hugasan at hiwain muna ang mga sangkap.", "Wash and chop the ingredients first."),
                      UiKit.Label(22, UiKit.Brown, TextAnchor.MiddleCenter, true));
            y += 46f;
            var ids = prepRecipe.ingredients.Keys.ToList();
            float tile = Mathf.Min(96f, (lw - (ids.Count - 1) * 10f) / Mathf.Max(1, ids.Count));
            float sx = x + (lw - (ids.Count * tile + (ids.Count - 1) * 10f)) / 2f;
            for (int i = 0; i < ids.Count; i++)
            {
                var tex = UiKit.IngredientPic(ids[i]);
                if (tex != null) GUI.DrawTexture(new Rect(sx + i * (tile + 10f), y, tile, tile), tex, ScaleMode.ScaleToFit);
            }
            y += tile + 20f;
            float pct = (float)prepChops / PrepChops;
            var bar = new Rect(x + 40f, y, lw - 80f, 26f);
            GUI.Box(bar, GUIContent.none, UiKit.Slice(UiKit.CardEdge, 13f, 13));
            if (pct > 0f) GUI.Box(new Rect(bar.x, bar.y, bar.width * pct, bar.height), GUIContent.none, UiKit.Slice(UiKit.Green, 13f, 13));
            y += 44f;
            var btn = new Rect(x + lw / 2f - 160f, r.yMax - 110f, 320f, 84f);
            if (GUI.Button(btn, Lang.T("Hiwa! (", "Chop! (") + (PrepChops - prepChops) + ")", UiKit.Button(UiKit.Orange, 32))) PrepChop();
            GUI.Label(new Rect(x, btn.y - 34f, lw, 28f), Lang.T("Tip: ang kusinero (staff) ang maghahanda para sa iyo.", "Tip: a hired cook does the prep for you."),
                      UiKit.Label(16, UiKit.Muted, TextAnchor.MiddleCenter));
        }
    }
}
