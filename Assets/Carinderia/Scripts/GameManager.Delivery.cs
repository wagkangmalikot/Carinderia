using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Ingredient delivery: order from your phone at any time.
    /// - During the day (prep or lunch): a rider on a scooter brings it to the bodega (storage room)
    ///   after about DeliverySeconds, fee DeliveryFee.
    /// - After closing (closing / upgrades screen): free morning delivery, waiting in the bodega next day.
    /// Tap the box (zoomed into the bodega) to unpack it into the pantry.
    /// </summary>
    public partial class GameManager
    {
        public const int DeliveryFee = 20;
        public const float DeliverySeconds = 15f;
        const float RiderLead = 5f;   // the scooter sets off this long before the box is due

        class Delivery
        {
            public Dictionary<string, int> items;
            public float timeLeft;
            public DeliveryRun run;
        }

        readonly Dictionary<string, int> orderCart = new Dictionary<string, int>();
        readonly List<Delivery> inTransit = new List<Delivery>();
        Vector2 orderScroll, quickScroll;
        int orderTab;   // Order screen: 0 = one-tap menu, 1 = single ingredients
        // Where the guide points on the Order screen (virtual GUI coords, refreshed every frame the screen is drawn).
        Rect tutOrderRice, tutOrderQuick, tutOrderPlace;

        bool DayDelivery => CurrentPhase == Phase.Prep || CurrentPhase == Phase.Service;
        public int OrderFeeNow => DayDelivery ? DeliveryFee : 0;
        public int CartTotal => Mathf.RoundToInt(orderCart.Sum(kv => PriceOf(GameDatabase.GetIngredient(kv.Key)) * kv.Value) * (1f - cartDiscount));   // tumawad: GameManager.Life.cs
        public int CartCount => orderCart.Values.Sum();
        public int InTransitCount => inTransit.Count;
        public int CartOf(string id) => orderCart.TryGetValue(id, out int n) ? n : 0;

        /// <summary>Ingredients already paid for but not in the pantry yet (on the way, boxes waiting, tomorrow morning).</summary>
        public int PendingOf(string id)
        {
            int n = 0;
            foreach (var d in inTransit) if (d.items.TryGetValue(id, out int k)) n += k;
            foreach (var box in Builder.DeliveryBoxes) if (box.items.TryGetValue(id, out int k)) n += k;
            foreach (var e in Data.morningDelivery) if (e.id == id) n += e.value;
            return n;
        }

        // ---- Cart ------------------------------------------------------------------------------
        public bool AddToCart(IngredientDef ing)
        {
            if (Data.money < CartTotal + PriceOf(ing) + OrderFeeNow)
            {
                Sfx.Play("wrong");
                Toast(Lang.T("Kulang ang pera!", "Not enough money!"));
                return false;
            }
            orderCart[ing.id] = CartOf(ing.id) + 1;
            Sfx.Play("tap");
            return true;
        }

        public void RemoveFromCart(IngredientDef ing)
        {
            int n = CartOf(ing.id);
            if (n <= 1) orderCart.Remove(ing.id); else orderCart[ing.id] = n - 1;
        }

        /// <summary>Batches planned with Quick add in this order (recipe id -> kaldero count).</summary>
        readonly Dictionary<string, int> cartPlan = new Dictionary<string, int>();

        /// <summary>Adds what is missing for one more batch (kaldero) of this dish. Shared ingredients (pork for both
        /// adobo and sinigang) are counted across every dish planned in this order, so each dish gets its own.</summary>
        public void AddMissingToCart(RecipeDef r)
        {
            int Stock(string id) => GetPantry(id) + PendingOf(id);
            if (!cartPlan.ContainsKey(r.id)) cartPlan[r.id] = r.ingredients.Min(kv => Stock(kv.Key) / kv.Value);   // what you can already make
            cartPlan[r.id]++;
            foreach (var kv in r.ingredients)
            {
                var ing = GameDatabase.GetIngredient(kv.Key);
                int need = 0;
                foreach (var plan in cartPlan) { var pr = GameDatabase.GetRecipe(plan.Key); if (pr != null && pr.ingredients.TryGetValue(kv.Key, out int q)) need += q * plan.Value; }
                while (Stock(kv.Key) + CartOf(kv.Key) < need)
                    if (!AddToCart(ing)) return;
            }
        }

        /// <summary>Full ingredient cost of one batch (kaldero) of a dish.</summary>
        public int BatchCost(RecipeDef r) => r.ingredients.Sum(kv => PriceOf(GameDatabase.GetIngredient(kv.Key)) * kv.Value);

        public bool PlaceOrder()
        {
            if (orderCart.Count == 0) return false;
            int cost = CartTotal + OrderFeeNow;
            if (Data.money < cost) { Sfx.Play("wrong"); Toast(Lang.T("Kulang ang pera!", "Not enough money!")); return false; }
            Data.money -= cost;
            var items = new Dictionary<string, int>(orderCart);
            orderCart.Clear();
            cartPlan.Clear();
            Sfx.Play("buy");

            if (DayDelivery)
            {
                inTransit.Add(new Delivery { items = items, timeLeft = DeliverySeconds });
                Toast(Lang.T("Naka-order na! Darating sa loob ng " + (int)DeliverySeconds + "s.", "Order placed! Arriving in " + (int)DeliverySeconds + "s."));
            }
            else
            {
                foreach (var kv in items)
                {
                    var e = Data.morningDelivery.Find(x => x.id == kv.Key);
                    if (e != null) e.value += kv.Value;
                    else Data.morningDelivery.Add(new IntEntry { id = kv.Key, value = kv.Value });
                }
                SaveGame(); // paid for, so keep it even if the app closes
                Toast(Lang.T("Naka-order na! Darating bukas ng umaga (libreng delivery).", "Order placed! Arrives tomorrow morning (free delivery)."));
            }
            ActiveModal = Modal.None;
            return true;
        }

        // ---- Arrival ---------------------------------------------------------------------------
        void UpdateDeliveries()
        {
            for (int i = inTransit.Count - 1; i >= 0; i--)
            {
                var d = inTransit[i];
                d.timeLeft -= Time.deltaTime;
                if (d.run == null && d.timeLeft <= RiderLead)
                {
                    d.run = Builder.StartDeliveryRun(slot => BoxDropped(d, slot));
                    Toast(Lang.T("Parating na ang rider!", "The delivery rider is on the way!"));
                }
                // Safety net: if the rider never made it (e.g. destroyed), drop the box anyway.
                else if (d.run == null && d.timeLeft < -20f) BoxDropped(d, -1);
            }
        }

        void BoxDropped(Delivery d, int slot)
        {
            if (!inTransit.Remove(d)) return;
            Builder.SpawnDeliveryBox(d.items, slot);
            Sfx.Play("bell");
            Toast(Lang.T("Dumating ang delivery! Nasa bodega - lumapit at tap ang kahon.", "Delivery is here! It's in the bodega - zoom in and tap the box."));
        }

        /// <summary>Morning: yesterday evening's order is waiting in the bodega.</summary>
        void DeliverMorningOrder()
        {
            if (Data.morningDelivery.Count == 0) return;
            var items = Data.morningDelivery.ToDictionary(e => e.id, e => e.value);
            Data.morningDelivery.Clear();
            Builder.SpawnDeliveryBox(items);
        }

        public void ReceiveBox(DeliveryBox box)
        {
            if (box == null) return;
            foreach (var kv in box.items) ReceiveIngredient(kv.Key, kv.Value);
            // Short: the first few items, then "+N more" (a full box doesn't fit the message bar)
            var parts = box.items.Select(kv => GameDatabase.GetIngredient(kv.Key).Name + " x" + kv.Value).ToList();
            string list = parts.Count <= 4 ? string.Join(", ", parts)
                        : string.Join(", ", parts.Take(3)) + Lang.T("  +" + (parts.Count - 3) + " pa", "  +" + (parts.Count - 3) + " more");
            Builder.RemoveDeliveryBox(box);
            Sfx.Play("buy");
            Toast(Lang.T("Naitabi: ", "Put away: ") + list);
            CheckBadProduce(box.items);
        }

        /// <summary>Closing time: anything on the way or still boxed goes straight to the pantry.</summary>
        void ReceiveAllDeliveries()
        {
            foreach (var d in inTransit)
            {
                foreach (var kv in d.items) ReceiveIngredient(kv.Key, kv.Value);
                if (d.run != null) Destroy(d.run.gameObject);
            }
            inTransit.Clear();
            Builder.ReleaseAllSlots();
            foreach (var box in Builder.DeliveryBoxes.ToList())
            {
                foreach (var kv in box.items) ReceiveIngredient(kv.Key, kv.Value);
                Builder.RemoveDeliveryBox(box);
            }
        }

        // ---- UI --------------------------------------------------------------------------------
        public void OpenOrderScreen()
        {
            if (ActiveModal != Modal.None) return;
            orderCart.Clear();
            cartPlan.Clear();
            orderTab = 0;
            quickScroll = orderScroll = Vector2.zero;
            ActiveModal = Modal.Order;
            Sfx.Play("tap");
        }

        string OrderButtonLabel()
        {
            string label = Lang.T("Umorder", "Order");
            if (inTransit.Count > 0) label += Lang.T(" (" + inTransit.Count + " parating)", " (" + inTransit.Count + " coming)");
            return label;
        }

        /// <summary>Order screen sections: 0 rice, drinks & supplies, 1 for lunch (ulam), 2 for merienda, 3 used by both.
        /// Inside a section: meat, then vegetables & fruit, then sauces & pantry.</summary>
        int OrderGroup(string id)
        {
            if (id == GameDatabase.RiceIngredientId || GameDatabase.IsDrink(id) || id == LpgId || id == PackId) return 0;
            bool lunch = false, merienda = false;
            foreach (var r in UnlockedRecipes)
                if (r.ingredients.ContainsKey(id)) { if (r.merienda) merienda = true; else lunch = true; }
            return lunch && merienda ? 3 : merienda ? 2 : 1;
        }

        static int OrderKind(string id)
        {
            switch (id)
            {
                case "baboy": case "liempo": case "buntot": case "manok": case "baka": case "itlog": return 1;
                case "kamatis": case "sibuyas": case "bawang": case "gulay_sinigang": case "patatas_karot":
                case "gulay_pinakbet": case "gulay_karekare": case "saba": case "luya": case "gulay_tinola": case "sili": case "talong": return 2;
                default: return 3;
            }
        }

        static readonly Dictionary<(GUIStyle, int), GUIStyle> fitStyles = new Dictionary<(GUIStyle, int), GUIStyle>();

        /// <summary>The style at the biggest size (down to min) at which text fits in width.</summary>
        public static GUIStyle FitLabelPublic(GUIStyle style, string text, float width, int min) => FitLabel(style, text, width, min);

        static GUIStyle FitLabel(GUIStyle style, string text, float width, int min)
        {
            int size = style.fontSize;
            var gc = new GUIContent(text);
            if (style.CalcSize(gc).x <= width) return style;
            for (size = style.fontSize - 1; size > min; size--)
            {
                if (!fitStyles.TryGetValue((style, size), out var st)) { st = new GUIStyle(style) { fontSize = size, wordWrap = false, clipping = TextClipping.Clip }; fitStyles[(style, size)] = st; }
                if (st.CalcSize(gc).x <= width) return st;
            }
            if (!fitStyles.TryGetValue((style, min), out var m)) { m = new GUIStyle(style) { fontSize = min, wordWrap = false, clipping = TextClipping.Clip }; fitStyles[(style, min)] = m; }
            return m;
        }

        static string OrderGroupName(int g)
        {
            switch (g)
            {
                case 0: return Lang.T("KANIN, INUMIN AT GAMIT  ·  huwag kalimutan!", "RICE, DRINKS & SUPPLIES  ·  don't forget these!");
                case 1: return Lang.T("PANG-TANGHALIAN (ULAM)", "FOR LUNCH (ULAM)");
                case 2: return Lang.T("PANG-MERIENDA", "FOR MERIENDA");
                default: return Lang.T("PAREHO (TANGHALIAN AT MERIENDA)", "FOR BOTH (LUNCH & MERIENDA)");
            }
        }

        void DrawOrderModal(float w)
        {
            // Dim the game and swallow taps behind the panel.
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.55f), 2f, 2));
            Rect r = new Rect(40f, 26f, w - 80f, VirtualHeight - 52f);
            string when = DayDelivery
                ? Lang.T("Darating sa " + (int)DeliverySeconds + "s  ·  " + GameDatabase.Peso(DeliveryFee) + " delivery",
                         "Arrives in " + (int)DeliverySeconds + "s  ·  " + GameDatabase.Peso(DeliveryFee) + " delivery")
                : Lang.T("Darating bukas ng umaga  ·  libreng delivery", "Arrives tomorrow morning  ·  free delivery");
            if (UiKit.PanelWithHeader(r, Lang.T("Umorder ng sangkap", "Order ingredients"), when, UiKit.Orange, "truck"))
            {
                orderCart.Clear();
                cartPlan.Clear();
                ActiveModal = Modal.None;
                return;
            }

            // Left: two tabs, each with the whole space (one-tap menu / single ingredients). Right: total, place order.
            float top = r.y + 116f;
            float rightW = 340f;
            // Left margin 26, then the rows, a lane for the scrollbar, a gap, and the right column (+26 margin).
            const float scrollLane = 24f, colGap = 28f;
            float listW = r.width - rightW - 26f - 26f - scrollLane - colGap;
            const float tabH = 66f, tabGap = 12f;
            if (TutorialActive && OrderGuideStage < 2) orderTab = OrderGuideStage == 0 ? 1 : 0;   // the guide shows the right tab
            float tabW = (listW - tabGap) / 2f;
            if (GUI.Button(new Rect(r.x + 26f, top, tabW, tabH), Lang.T("Menu (1-tap)", "Menu (1-tap)"), UiKit.ButtonH(tabH, orderTab == 0 ? UiKit.Orange : UiKit.Gray, 22)))
            { orderTab = 0; Sfx.Play("tap"); }
            if (GUI.Button(new Rect(r.x + 26f + tabW + tabGap, top, tabW, tabH), Lang.T("Isa-isang sangkap", "Ingredients"), UiKit.ButtonH(tabH, orderTab == 1 ? UiKit.Orange : UiKit.Gray, 22)))
            { orderTab = 1; Sfx.Play("tap"); }
            float listTop = top + tabH + 10f;
            Rect view = new Rect(r.x + 26f, listTop, listW + scrollLane, r.yMax - listTop - 26f);
            if (orderTab == 1) DrawIngredientList(view, listW);
            else tutOrderRice = Rect.zero;

            if (orderTab == 0) DrawQuickMenu(view, listW);
            else tutOrderQuick = Rect.zero;

            // Right: total, place order
            float rx = r.xMax - rightW - 26f;
            float by = r.yMax - 26f - 84f;
            float boxH = OrderFeeNow > 0 ? 128f : 96f;
            Rect tot = new Rect(rx, by - 14f - boxH, rightW, boxH);

            UiKit.RowCard(tot);
            var line = UiKit.Label(21, UiKit.Brown, TextAnchor.MiddleLeft);
            var lineR = UiKit.Label(21, UiKit.Brown, TextAnchor.MiddleRight);
            float ly = tot.y + 8f;
            GUI.Label(new Rect(tot.x + 16, ly, 200, 30), Lang.T("Sangkap", "Items"), line);
            GUI.Label(new Rect(tot.xMax - 216, ly, 200, 30), GameDatabase.Peso(CartTotal), lineR); ly += 32;
            if (OrderFeeNow > 0)
            {
                GUI.Label(new Rect(tot.x + 16, ly, 200, 30), "Delivery", line);
                GUI.Label(new Rect(tot.xMax - 216, ly, 200, 30), GameDatabase.Peso(OrderFeeNow), lineR); ly += 32;
            }
            GUI.Label(new Rect(tot.x + 16, ly, 200, 36), "Total", UiKit.Label(26, UiKit.Brown, TextAnchor.MiddleLeft, true));
            GUI.Label(new Rect(tot.xMax - 236, ly, 220, 36), GameDatabase.Peso(CartTotal + OrderFeeNow) + "  /  " + GameDatabase.Peso(Data.money),
                      UiKit.Label(20, UiKit.Muted, TextAnchor.MiddleRight));

            tutOrderPlace = new Rect(rx, by, rightW, 84);
            float tawadW = CanTawad ? 124f : 0f;
            if (CanTawad && GUI.Button(new Rect(rx, by, tawadW - 10f, 84), Lang.T("Tumawad", "Haggle"), UiKit.Button(UiKit.Purple, 22))) TryTawad();
            else if (cartDiscount > 0f) GUI.Label(new Rect(tot.x + 16, tot.y - 30f, rightW, 26f), Lang.T("Suki discount: -10% ngayong araw", "Suki discount: -10% today"), UiKit.Label(17, UiKit.Purple, TextAnchor.MiddleLeft, true));
            GUI.enabled = CartCount > 0;
            if (GUI.Button(new Rect(rx + tawadW, by, rightW - tawadW, 84), Lang.T("I-order (", "Place order (") + CartCount + ")", UiKit.Button(UiKit.Green, CanTawad ? 22 : 30)))
                PlaceOrder();
            GUI.enabled = true;
        }

        void DrawIngredientList(Rect view, float listW)
        {
            const float rowH = 84f, headH = 44f;
            var items = MarketIngredients();
            // Grouped: rice & drinks first (the easy ones to forget), then lunch, merienda, and what both use.
            var groups = items.GroupBy(i => OrderGroup(i.id)).OrderBy(g => g.Key)
                              .Select(g => (key: g.Key, items: g.OrderBy(i => g.Key == 0 ? 0 : OrderKind(i.id)).ToList())).ToList();
            float contentH = 0f;
            foreach (var g in groups) contentH += headH + rowH * g.items.Count;
            Rect content = new Rect(0, 0, listW, contentH);
            UiKit.DragScroll(view, ref orderScroll, content.height, "order");
            orderScroll = GUI.BeginScrollView(view, orderScroll, content);
            var small = UiKit.Label(17, UiKit.Muted, TextAnchor.UpperLeft);
            var name = UiKit.Label(23, UiKit.Brown, TextAnchor.UpperLeft, true);
            var count = UiKit.Label(26, UiKit.Brown, TextAnchor.MiddleCenter, true);
            var head = UiKit.Label(20, UiKit.Muted, TextAnchor.MiddleLeft, true);
            float gy = 0f;
            foreach (var g in groups)
            {
                bool staples = g.key == 0;
                var hr = new Rect(0, gy + 4f, listW, headH - 10f);
                if (staples) GUI.Box(hr, GUIContent.none, UiKit.Slice(new Color(1f, 0.86f, 0.55f), 14f, 14));
                GUI.Label(new Rect(hr.x + 14f, hr.y, hr.width - 28f, hr.height), OrderGroupName(g.key), staples ? UiKit.Label(20, UiKit.Brown, TextAnchor.MiddleLeft, true) : head);
                gy += headH;
                foreach (var ing in g.items)
                {
                float y = gy;
                gy += rowH;
                int pending = PendingOf(ing.id);
                bool isRice = ing.id == GameDatabase.RiceIngredientId;
                bool riceMissing = isRice && GetPantry(ing.id) + pending + CartOf(ing.id) == 0;
                bool drinkMissing = GameDatabase.IsDrink(ing.id) && GetPantry(ing.id) + pending + CartOf(ing.id) == 0;
                if (isRice)
                {
                    float sy = view.y + y + 6f - orderScroll.y;
                    tutOrderRice = sy >= view.y - 4f && sy + 58f <= view.yMax + 4f ? new Rect(view.x + listW - 80f, sy, 62f, 58f) : Rect.zero;
                }
                if (riceMissing || drinkMissing)   // none at all: make the row stand out
                    GUI.Box(new Rect(0, y, listW, rowH - 12f), GUIContent.none, UiKit.Slice(new Color(1f, 0.93f, 0.66f), 18f, 20, UiKit.Orange, 4f));
                else UiKit.RowCard(new Rect(0, y, listW, rowH - 12f));
                string info = drinkMissing
                    ? Lang.T("Wala ka pa nito!", "You have none!")
                    : riceMissing
                    ? Lang.T("Wala ka pa!  ·  1 kilo = " + GameDatabase.RiceCupsPerKilo + " tasa",
                             "You have none!  ·  1 kg = " + GameDatabase.RiceCupsPerKilo + " cups")
                    : (ing.perishable ? Lang.T("Nasisira magdamag  ·  ", "Spoils overnight  ·  ") : "") +
                      Lang.T("Meron ", "Have ") + GetPantry(ing.id) + (pending > 0 ? Lang.T("  ·  +" + pending + " parating", "  ·  +" + pending + " on the way") : "") +
                      (isRice ? Lang.T("  ·  1 kilo = " + GameDatabase.RiceCupsPerKilo + " tasa", "  ·  1 kg = " + GameDatabase.RiceCupsPerKilo + " cups") : "");
                // Picture of the ingredient (rendered from its 3D model) on a soft round plate
                float tx = 18f;
                var pic = UiKit.IngredientPic(ing.id);
                if (pic != null)
                {
                    var plate = new Rect(12f, y + 4f, rowH - 20f, rowH - 20f);
                    GUI.Box(plate, GUIContent.none, UiKit.Slice(UiKit.Paper, 32f, 32));
                    GUI.DrawTexture(new Rect(plate.x + 2f, plate.y + 2f, plate.width - 4f, plate.height - 4f), pic, ScaleMode.ScaleToFit, true);
                    tx = plate.xMax + 12f;
                }
                // How many you already have, as a badge on the picture (green = some, red = none), so it reads at a glance
                {
                    int have = GetPantry(ing.id);
                    string hs = have.ToString();
                    var hst = UiKit.Label(17, Color.white, TextAnchor.MiddleCenter, true);
                    float bw = Mathf.Max(34f, hst.CalcSize(new GUIContent(hs)).x + 16f);
                    var br = new Rect(12f + (rowH - 20f) - bw * 0.6f, y + 0f, bw, 30f);
                    GUI.Box(br, GUIContent.none, UiKit.Slice(have > 0 ? UiKit.DarkGreen : UiKit.Red, 15f, 15));
                    GUI.Label(br, hs, hst);
                }
                // Name across the row (up to the - / + buttons); the price leads the second line. Long text
                // shrinks to fit instead of being cut off (narrow phone screens).
                float nameW = listW - 212 - tx;
                GUI.Label(new Rect(tx, y + 6, nameW, 32), ing.Name, FitLabel(name, ing.Name, nameW, 15));
                int todayPrice = PriceOf(ing);
                string ps = GameDatabase.Peso(todayPrice) + (todayPrice < ing.price ? Lang.T(" mura", " low") : todayPrice > ing.price ? Lang.T(" mahal", " high") : "");
                var pst = UiKit.Label(19, todayPrice < ing.price ? UiKit.DarkGreen : todayPrice > ing.price ? UiKit.Red : UiKit.Brown, TextAnchor.UpperLeft, true);
                float pw = pst.CalcSize(new GUIContent(ps)).x + 10f;
                GUI.Label(new Rect(tx, y + 37, pw, 28), ps, pst);
                GUI.Label(new Rect(tx + pw, y + 39, nameW - pw, 26), info, FitLabel(small, info, nameW - pw, 12));
                int inCart = CartOf(ing.id);
                GUI.enabled = inCart > 0;
                if (GUI.Button(new Rect(listW - 200, y + 6, 62, 58), GUIContent.none, UiKit.ButtonH(58, UiKit.Gray, 20))) RemoveFromCart(ing);
                UiKit.DrawIcon(new Rect(listW - 186, y + 15, 34, 34), "minus", Color.white);
                GUI.enabled = true;
                GUI.Label(new Rect(listW - 136, y, 54, rowH - 16), inCart.ToString(), count);
                if (GUI.Button(new Rect(listW - 80, y + 6, 62, 58), GUIContent.none, UiKit.ButtonH(58, UiKit.Green, 20))) AddToCart(ing);
                UiKit.DrawIcon(new Rect(listW - 66, y + 15, 34, 34), "plus", Color.white);
            }
            }
            GUI.EndScrollView();
            if (!items.Exists(i => i.id == GameDatabase.RiceIngredientId)) tutOrderRice = Rect.zero;
        }

        /// <summary>One-tap menu: a picture card per dish, sized so the whole menu fits without scrolling when it can.
        /// One tap adds what's missing for one more pot of that dish; the badge shows how many pots you can cook.</summary>
        void DrawQuickMenu(Rect view, float listW)
        {
            var recipes = UnlockedRecipes;
            const float gap = 8f, minW = 104f, minH = 90f, maxH = 150f, lane = 24f;
            int count = Mathf.Max(1, recipes.Count);
            int maxCols = Mathf.Max(2, Mathf.FloorToInt((listW + gap) / (minW + gap)));
            int cols = Mathf.Min(3, maxCols), rows = (count + cols - 1) / cols;
            while (cols < maxCols && rows * (minH + gap) - gap > view.height) { cols++; rows = (count + cols - 1) / cols; }
            float tileH = Mathf.Clamp((view.height - gap * (rows - 1)) / rows, minH, maxH);
            float content = rows * (tileH + gap) - gap;
            bool scroll = content > view.height + 0.5f;
            float w = listW;   // the scrollbar, if any, sits in the lane beside the list
            float tileW = (w - gap * (cols - 1)) / cols;
            if (scroll)
            {
                UiKit.DragScroll(view, ref quickScroll, content, "quickadd");
                quickScroll = GUI.BeginScrollView(view, quickScroll, new Rect(0, 0, view.width - lane, content));
            }
            else quickScroll = Vector2.zero;
            float x0 = scroll ? 0f : view.x, y0 = scroll ? 0f : view.y;
            tutOrderQuick = recipes.Count == 0 ? Rect.zero : new Rect(view.x, view.y - quickScroll.y, tileW, tileH);

            var nameStyle = UiKit.Label(17, UiKit.Brown, TextAnchor.MiddleCenter, true);
            var priceStyle = UiKit.Label(17, UiKit.DarkGreen, TextAnchor.MiddleCenter, true);
            var badgeStyle = UiKit.Label(16, Color.white, TextAnchor.MiddleCenter, true);
            for (int i = 0; i < recipes.Count; i++)
            {
                var rec = recipes[i];
                var tile = new Rect(x0 + (i % cols) * (tileW + gap), y0 + (i / cols) * (tileH + gap), tileW, tileH);
                if (GUI.Button(tile, GUIContent.none, UiKit.ButtonH(tileH, UiKit.Card, 18))) AddMissingToCart(rec);
                var pic = UiKit.DishPic(rec.id);
                float size = tileH - 50f;
                if (pic != null) GUI.DrawTexture(new Rect(tile.center.x - size / 2f, tile.y + 3f, size, size), pic, ScaleMode.ScaleToFit);
                GUI.Label(new Rect(tile.x + 3f, tile.yMax - 49f, tile.width - 6f, 21f), rec.ShortName, FitLabel(nameStyle, rec.ShortName, tile.width - 6f, 12));
                GUI.Label(new Rect(tile.x + 3f, tile.yMax - 29f, tile.width - 6f, 20f), GameDatabase.Peso(BatchCost(rec)), priceStyle);
                int pots = rec.ingredients.Min(kv => (GetPantry(kv.Key) + PendingOf(kv.Key) + CartOf(kv.Key)) / kv.Value);
                if (pots > 0)
                {
                    var b = new Rect(tile.xMax - 40f, tile.y + 2f, 38f, 26f);
                    GUI.Box(b, GUIContent.none, UiKit.Slice(UiKit.DarkGreen, 13f, 13));
                    GUI.Label(b, "x" + pots, badgeStyle);
                }
            }
            if (scroll) GUI.EndScrollView();
        }
    }

    /// <summary>A cardboard delivery box waiting in the kitchen.</summary>
    public class DeliveryBox : MonoBehaviour
    {
        public Dictionary<string, int> items = new Dictionary<string, int>();
    }
}
