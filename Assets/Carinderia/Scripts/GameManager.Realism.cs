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
        bool ShowWashButton => RealisticProgress && CurrentPhase == Phase.Service && sinkPlates > 0 && !Washing && !Covered(StaffRole.Cleaner);   // a cleaner washes for you

        /// <summary>A cleared plate goes to the sink.</summary>
        void PlateToSink() { if (RealisticProgress) sinkPlates++; }

        /// <summary>Pots the hired cook still has to wash and chop for (just for show: the food is already cooking).</summary>
        public int PrepRequests { get; set; }
        /// <summary>The washing screen is open (GameManager.Wash.cs).</summary>
        public bool Washing => ActiveModal == Modal.Wash && choreKind == ChoreKind.Plate;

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
            if (!RealisticProgress || !Covered(StaffRole.Cleaner) || sinkPlates <= 0 || CurrentPhase != Phase.Service) return;
            if (Builder != null && Builder.HasPrepStations) return;   // the cleaner walks to the lababo instead (StaffWorker)
            if (Time.time < autoWashAt) return;
            autoWashAt = Time.time + 3f;
            sinkPlates--;
        }

        /// <summary>Dine-in at the counter: is there a clean plate? (uses nothing; the seated diner counts as a plate)</summary>
        bool HasCleanPlateForDiner() => !RealisticProgress || CleanPlates > 0;
        /// <summary>For the spawner: can someone sit down to eat right now? (a clean plate is free)</summary>
        public bool PlateFreeForDineIn => HasCleanPlateForDiner();

        // ------------------------------------------------------------------ easy mode (Settings)
        /// <summary>Easy mode for kids and new players: customers wait longer, nobody asks for pa-lista, the change is
        /// always shown and an "Exact change" button fills the tray for you.</summary>
        public bool EasyMode => Data != null && Data.easyMode;
        public float EasyPatienceMul => EasyMode ? 0.6f : 1f;   // patience drains 40% slower
        public bool HideChange => Data != null && Data.hideChange && !EasyMode;

        /// <summary>Food to go: one take-out pack. Returns a complaint to add to the message (or "").</summary>
        /// <summary>Is there a take-out pack to use? (Casual mode doesn't count them.)</summary>
        public bool HasTakeoutPack => !RealisticProgress || GetPantry(PackId) > 0;

        /// <summary>A customer who takes the food away: at the counter, not eating at a table.</summary>
        bool IsTakeoutCustomer(Customer c) => !c.TableService && (!c.WantsDineIn || Builder.Seats.Count == 0);

        /// <summary>Can this customer be handed food? A take-out needs a pack first.</summary>
        public bool HasPackFor(Customer c) => HasTakeoutPack || c.Packed || !IsTakeoutCustomer(c);

        /// <summary>Put a take-out customer's food in a pack: one per customer, on the first thing they get.</summary>
        void PackFor(Customer c)
        {
            if (!RealisticProgress || c.Packed || !IsTakeoutCustomer(c)) return;
            UsePack();
            c.Packed = true;
        }

        void UsePack()
        {
            if (!RealisticProgress) return;
            AddPantry(PackId, -1);
            int left = GetPantry(PackId);
            if (left > 0 && left <= 5) Toast(Lang.T(left + " na lang ang take-out pack - umorder na!", "Only " + left + " take-out packs left - order more!"));
        }

        float nextPackWarning;
        /// <summary>The server can't hand over a take-out: say why, but not every frame.</summary>
        public void WarnNoPacks()
        {
            if (Time.time < nextPackWarning) return;
            nextPackWarning = Time.time + 15f;
            Toast(Lang.T("Ubos ang take-out pack! Umorder muna.", "No take-out packs! The server can't serve take-outs. Order more."));
        }

        void ShowNoPacks()
        {
            Sfx.Play("wrong");
            if (TutorialActive || ActiveModal != Modal.None) { Toast(Lang.T("Ubos ang take-out pack! Bumili sa \"Umorder\".", "No take-out packs! Buy some with \"Order\".")); return; }
            ActiveModal = Modal.NoPacks;
        }

        void DrawNoPacksModal(float w)
        {
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.55f), 2f, 2));
            Rect r = new Rect(w / 2f - 320f, VirtualHeight / 2f - 170f, 640f, 340f);
            UiKit.PanelWithHeader(r, Lang.T("Ubos ang take-out pack!", "No more take-out packs!"), null, UiKit.Orange, "box", false);
            bool coming = PendingOf(PackId) > 0;
            GUI.Label(new Rect(r.x + 32, r.y + 118, r.width - 64, 90),
                coming ? Lang.T("Wala nang pambalot, pero may parating na order.", "You can't pack any food, but your order is on the way.")
                       : Lang.T("Hindi makakapag-take-out nang walang pack. Umorder muna.", "You can't serve take-out without a pack. Order some."), sLabel);
            if (GUI.Button(new Rect(r.x + 28, r.yMax - 104, 280, 76), Lang.T("Umorder ng pack", "Order packs"), UiKit.Button(UiKit.Green, 26)))
            {
                ActiveModal = Modal.None;
                OpenOrderScreen();
            }
            if (GUI.Button(new Rect(r.xMax - 308, r.yMax - 104, 280, 76), Lang.T("Sige", "OK"), UiKit.Button(UiKit.Gray, 26)))
                ActiveModal = Modal.None;
        }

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

        public const int UtangMaxSkips = 2;   // put it off twice at most: the third visit they pay it all

        public void AddUtang(string regularId, int amount)
        {
            var e = Data.utang.Find(u => u.id == regularId);
            if (e == null)
            {
                Data.utang.Add(new IntEntry { id = regularId, value = amount });
                Data.utangSince.RemoveAll(u => u.id == regularId);
                Data.utangSince.Add(new IntEntry { id = regularId, value = Data.day });
            }
            else e.value += amount;
        }

        public void ClearUtang(string regularId)
        {
            Data.utang.RemoveAll(u => u.id == regularId);
            Data.utangSince.RemoveAll(u => u.id == regularId);
            Data.utangSkips.RemoveAll(u => u.id == regularId);
        }

        public int UtangSinceDay(string regularId) { var e = Data.utangSince.Find(u => u.id == regularId); return e != null ? e.value : Data.day; }
        public int UtangSkips(string regularId) { var e = Data.utangSkips.Find(u => u.id == regularId); return e != null ? e.value : 0; }

        /// <summary>A suki with utang reaches the cashier. roll &lt; pay-back chance: they pay it all now; otherwise they
        /// put it off ("sa susunod") — but only twice: on the third visit they pay in full, with an apology.
        /// Returns how much of the old utang is added to today's bill (0 = not today) and what they say.</summary>
        public int UtangOnVisit(string regularId, float roll, out string say)
        {
            say = "";
            int owed = UtangOf(regularId);
            if (owed <= 0) return 0;
            int skips = UtangSkips(regularId);
            if (roll < UtangPayBackChance || skips >= UtangMaxSkips)
            {
                ClearUtang(regularId);
                say = skips >= UtangMaxSkips
                    ? Lang.T("Pasensya na po sa tagal! Heto po ang buong " + GameDatabase.Peso(owed) + ".", "Sorry it took so long! Here's the whole " + GameDatabase.Peso(owed) + ".")
                    : Lang.T("Kasama na po ang utang ko na " + GameDatabase.Peso(owed) + ". Salamat!", "This includes my " + GameDatabase.Peso(owed) + " from last time. Thanks!");
                return owed;
            }
            var e = Data.utangSkips.Find(u => u.id == regularId);
            if (e == null) Data.utangSkips.Add(new IntEntry { id = regularId, value = 1 }); else e.value++;
            say = Lang.T("Sa susunod na po ang utang ko, ha?", "I'll pay what I owe next time, okay?");
            return 0;
        }

        static string RegularName(string id) { foreach (var r in Regulars) if (r.id == id) return r.name; return id; }

        /// <summary>The tab list in words: "Aling Nena ₱65 (Araw 3)  ·  Kuya Jun ₱90 (Araw 5)".</summary>
        public string ListahanText()
        {
            var parts = new System.Collections.Generic.List<string>();
            foreach (var u in Data.utang)
                if (u.value > 0) parts.Add(RegularName(u.id) + " " + GameDatabase.Peso(u.value) + Lang.T(" (Araw ", " (Day ") + UtangSinceDay(u.id) + ")");
            return string.Join("  ·  ", parts);
        }

        /// <summary>The Listahan screen (tap "Utang ₱X" on the top bar): every suki who owes you, how much, since when,
        /// and how many times they've put it off.</summary>
        void DrawListahan(float w)
        {
            float pw = Mathf.Min(820f, w - 40f), ph = 600f;
            var r = new Rect(w / 2f - pw / 2f, VirtualHeight / 2f - ph / 2f, pw, ph);
            if (UiKit.PanelWithHeader(r, Lang.T("Listahan", "Tab list"), Lang.T("Kabuuang utang: ", "Total owed: ") + GameDatabase.Peso(UtangTotal), UiKit.Red, "coin"))
            { ActiveModal = Modal.None; return; }
            float x = r.x + 28f, lw = pw - 56f, y = r.y + 108f;
            if (UtangTotal <= 0)
            {
                GUI.Label(new Rect(x, y, lw, 60f), Lang.T("Walang may utang. ", "Nobody owes you. "), UiKit.Label(24, UiKit.Muted, TextAnchor.MiddleCenter, true));
                return;
            }
            foreach (var u in Data.utang)
            {
                if (u.value <= 0) continue;
                var row = new Rect(x, y, lw, 76f);
                UiKit.RowCard(row);
                UiKit.DrawIcon(new Rect(row.x + 14f, row.y + 18f, 40f, 40f), "staff", UiKit.Brown);
                GUI.Label(new Rect(row.x + 66f, row.y + 6f, lw - 280f, 34f), RegularName(u.id), UiKit.Label(24, UiKit.Brown, TextAnchor.MiddleLeft, true));
                int skips = UtangSkips(u.id);
                string info = Lang.T("Mula Araw ", "Since day ") + UtangSinceDay(u.id)
                            + (skips > 0 ? Lang.T("  ·  Ipinagpaliban: " + skips + "x", "  ·  Put off: " + skips + "x") : "")
                            + Lang.T("  ·  babayaran sa susunod na punta", "  ·  pays on their next visit");
                GUI.Label(new Rect(row.x + 66f, row.y + 40f, lw - 280f, 28f), info, FitLabel(UiKit.Label(16, UiKit.Muted, TextAnchor.MiddleLeft), info, lw - 280f, 12));
                GUI.Label(new Rect(row.xMax - 200f, row.y, 186f, 76f), GameDatabase.Peso(u.value), UiKit.Label(30, UiKit.Red, TextAnchor.MiddleRight, true));
                y += 84f;
                if (y > r.yMax - 90f) break;
            }
            GUI.Label(new Rect(x, r.yMax - 64f, lw, 40f), Lang.T("Tip: ang kahera ang maniningil kapag dumating sila.", "Tip: a cashier collects when they come back."),
                      UiKit.Label(17, UiKit.Muted, TextAnchor.MiddleCenter));
        }

        /// <summary>Upgrades: who still owes you (only shown when someone does).</summary>
        float ListahanRow(float x, float y, float lw)
        {
            if (UtangTotal <= 0) return y;
            const float h = 72f;
            UiKit.RowCard(new Rect(x, y, lw, h));
            UiKit.DrawIcon(new Rect(x + 14f, y + 16f, 40f, 40f), "coin", UiKit.Orange);
            GUI.Label(new Rect(x + 64f, y + 4f, lw - 80f, 32f), Lang.T("Listahan (utang ng suki): ", "Tab list (suki owe you): ") + GameDatabase.Peso(UtangTotal),
                      UiKit.Label(22, UiKit.Brown, TextAnchor.MiddleLeft, true));
            string list = ListahanText();
            GUI.Label(new Rect(x + 64f, y + 36f, lw - 80f, 30f), list, FitLabel(UiKit.Label(17, UiKit.Muted, TextAnchor.MiddleLeft), list, lw - 80f, 12));
            return y + h + 8f;
        }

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
        bool NeedsPrep(RecipeDef r) => RealisticProgress && !Covered(StaffRole.Cook) && !TutorialActive && r != null;
    }
}
