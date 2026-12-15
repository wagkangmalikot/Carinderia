using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Carinderia
{
    /// <summary>
    /// Even more of the business:
    ///  - Balita sa umaga: one morning report (weather, events, staff, bookings...) instead of a string of messages.
    ///  - The phone: one place for Order, Kuwaderno, Listahan, Balita, Reviews, Presyo, Recipe Lab, Catering, Backup.
    ///  - Reviews: customers rate the stall; a good average brings people (and a food vlogger), a bad one keeps them away.
    ///  - Kakumpitensya: from day 15 a rival carinderia across the street pulls customers unless you're better or cheaper.
    ///  - Presyo: set your own menu prices. Cheaper = more customers, pricier = fewer.
    ///  - Recipe Lab: try a twist on a dish; find the right one and it becomes your specialty (+P10, tastier).
    ///  - Catering: kasal, binyag, birthday, lamay - booked days ahead with a deposit; send the servings on the day.
    ///  - Pamilya: baon for the kids on school days, help from them on weekends, graduation in March.
    ///  - Hapunan: an upgrade to stay open until 8 PM (dinner rush after merienda, lamps on).
    ///  - Seasonal decor: a parol in December, banderitas on Independence Day.
    ///  - Backup code: copy your whole save as text and paste it back on any device.
    /// </summary>
    public partial class GameManager
    {
        // ================================================================== morning news (Balita)
        readonly List<string> newsLines = new List<string>();
        bool collectingNews;

        /// <summary>A morning message: into today's Balita while the day is being set up, else a normal message.</summary>
        void Morning(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (collectingNews) newsLines.Add(text); else Toast(text);
        }

        void ShowMorningNews()
        {
            collectingNews = false;
            if (newsLines.Count == 0 || !RealisticProgress || TutorialActive || Data.day < 2 || ActiveModal != Modal.None) return;
            ActiveModal = Modal.News;
            Sfx.Play("bell", 0.5f);
        }

        void DrawNews(float w)
        {
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.55f), 2f, 2));
            float pw = Mathf.Min(860f, w - 40f), ph = Mathf.Min(150f + newsLines.Count * 74f + 100f, VirtualHeight - 30f);
            Rect r = new Rect(w / 2f - pw / 2f, VirtualHeight / 2f - ph / 2f, pw, ph);
            if (UiKit.PanelWithHeader(r, Lang.T("Balita sa umaga", "Morning news"), Lang.T("Araw ", "Day ") + Data.day + "  ·  " + DateText(Data.day), UiKit.Orange, "clock"))
            { ActiveModal = Modal.None; return; }
            float x = r.x + 28f, lw = pw - 56f, y = r.y + 104f;
            foreach (var line in newsLines)
            {
                if (y + 70f > r.yMax - 90f) break;
                UiKit.RowCard(new Rect(x, y, lw, 66f));
                GUI.Label(new Rect(x + 16f, y, lw - 32f, 66f), line, FitLabelPublic(UiKit.Label(18, UiKit.Brown, TextAnchor.MiddleLeft), line, lw - 32f, 13));
                y += 74f;
            }
            if (GUI.Button(new Rect(x, r.yMax - 84f, lw, 64f), Lang.T("Sige, simulan na!", "Okay, let's go!"), UiKit.ButtonH(64f, UiKit.Green, 24))) ActiveModal = Modal.None;
        }

        // ================================================================== the phone
        enum PhoneApp { Home, Reviews, Prices, Lab, Catering, Backup, Restaurant, Scrapbook, Stickers }
        PhoneApp phoneApp;
        Vector2 phoneScroll;
        string backupMsg = "";

        public void OpenPhone()
        {
            if (ActiveModal != Modal.None) return;
            phoneApp = PhoneApp.Home;
            backupMsg = "";
            ActiveModal = Modal.Phone;
            Sfx.Play("tap");
        }

        void DrawPhone(float w)
        {
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.55f), 2f, 2));
            float pw = Mathf.Min(900f, w - 40f), ph = Mathf.Min(840f, VirtualHeight - 30f);
            Rect r = new Rect(w / 2f - pw / 2f, VirtualHeight / 2f - ph / 2f, pw, ph);
            string title = phoneApp == PhoneApp.Home ? "Cellphone" : phoneApp == PhoneApp.Reviews ? "Reviews" : phoneApp == PhoneApp.Prices ? Lang.T("Presyo", "Prices")
                         : phoneApp == PhoneApp.Lab ? "Recipe Lab" : phoneApp == PhoneApp.Catering ? "Catering" : phoneApp == PhoneApp.Restaurant ? "Restaurant"
                         : phoneApp == PhoneApp.Scrapbook ? "Scrapbook" : phoneApp == PhoneApp.Stickers ? "Stickers" : "Backup";
            if (UiKit.PanelWithHeader(r, title, Lang.T("Pera: ", "Money: ") + GameDatabase.Peso(Data.money), new Color(0.2f, 0.2f, 0.26f), "point"))
            {
                if (phoneApp == PhoneApp.Home) ActiveModal = Modal.None; else phoneApp = PhoneApp.Home;
                return;
            }
            var area = new Rect(r.x + 28f, r.y + 104f, pw - 56f, ph - 124f);
            switch (phoneApp)
            {
                case PhoneApp.Home: DrawPhoneHome(area); break;
                case PhoneApp.Reviews: DrawReviewsApp(area); break;
                case PhoneApp.Prices: DrawPricesApp(area); break;
                case PhoneApp.Lab: DrawLabApp(area); break;
                case PhoneApp.Catering: DrawCateringApp(area); break;
                case PhoneApp.Restaurant: DrawRestaurantApp(area); break;
                case PhoneApp.Scrapbook: DrawScrapbookApp(area); break;
                case PhoneApp.Stickers: DrawStickerApp(area); break;
                default: DrawBackupApp(area); break;
            }
        }

        void DrawPhoneHome(Rect a)
        {
            var apps = new List<(string label, Color c, string icon, Action open, string badge)>
            {
                (Lang.T("Order", "Order"), UiKit.Green, "truck", () => { ActiveModal = Modal.None; OpenOrderScreen(); }, null),
                ("Kuwaderno", UiKit.Teal, "coin", () => { ActiveModal = Modal.None; OpenKuwaderno(); }, null),
                (Lang.T("Listahan", "Tab list"), UiKit.Red, "staff", () => ActiveModal = Modal.Listahan, UtangTotal > 0 ? GameDatabase.Peso(UtangTotal) : null),
                (Lang.T("Balita", "News"), UiKit.Orange, "clock", () => ActiveModal = newsLines.Count > 0 ? Modal.News : Modal.Phone, null),
                ("Reviews", UiKit.Yellow, "star", () => phoneApp = PhoneApp.Reviews, Data.reviews.Count > 0 ? ReviewAverage.ToString("0.0") : null),
                (Lang.T("Presyo", "Prices"), UiKit.Blue, "coin", () => phoneApp = PhoneApp.Prices, null),
                ("Recipe Lab", UiKit.Purple, "pot", () => phoneApp = PhoneApp.Lab, null),
                ("Catering", UiKit.Pink, "table", () => phoneApp = PhoneApp.Catering, PendingCatering != null ? "!" : null),
                ("Scrapbook", UiKit.Orange, "star", () => phoneApp = PhoneApp.Scrapbook, MemoryCount + "/" + MemoryTotal),
                ("Backup", UiKit.Gray, "box", () => phoneApp = PhoneApp.Backup, null),
                (Lang.T("Litrato", "Photo"), UiKit.Purple, "heart", () => OpenPhotoMode(), null),
                ("Stickers", UiKit.Yellow, "star", () => phoneApp = PhoneApp.Stickers, null),
            };
            if (OnlineFeatures) apps.Insert(apps.FindIndex(a => a.label == "Backup") + 1, (Lang.T("I-share", "Share"), UiKit.Green, "star", () => { ActiveModal = Modal.None; OpenShare(); }, null));
            if (Data.restaurant) apps.Add(("Restaurant", new Color(0.55f, 0.15f, 0.18f), "table", () => phoneApp = PhoneApp.Restaurant, Reservations.Count(r => !r.done) > 0 ? Reservations.Count(r => !r.done).ToString() : null));
            if (takeout != null && takeout.accepted && !takeout.pickedUp)
                apps.Insert(0, ("Takeout", UiKit.Blue, "box", () => { ActiveModal = Modal.None; OpenPacking(); }, takeout.packed + "/" + takeout.packs));
            int cols = 3, rows = Mathf.Max(4, (apps.Count + cols - 1) / cols);   // more apps: smaller tiles, still all on screen
            float gap = 16f, tw = (a.width - gap * (cols - 1)) / cols, th = Mathf.Min(150f, (a.height - gap * (rows - 1)) / rows);
            for (int i = 0; i < apps.Count; i++)
            {
                var (label, c, icon, open, badge) = apps[i];
                var tr = new Rect(a.x + (i % cols) * (tw + gap), a.y + (i / cols) * (th + gap), tw, th);
                if (GUI.Button(tr, GUIContent.none, UiKit.ButtonH(th, c, 20))) { Sfx.Play("tap"); open(); }
                UiKit.DrawIcon(new Rect(tr.center.x - 26f, tr.y + 16f, 52f, 52f), icon, Color.white);
                GUI.Label(new Rect(tr.x, tr.yMax - 50f, tr.width, 40f), label, UiKit.Label(21, Color.white, TextAnchor.MiddleCenter, true));
                if (badge != null) GUI.Box(new Rect(tr.xMax - 90f, tr.y + 6f, 84f, 28f), badge, UiKit.Button(UiKit.Red, 15));
            }
        }

        // ================================================================== reviews
        static readonly string[] ReviewNames = { "Mark D.", "Liza P.", "JR", "Tita Cora", "Kevin S.", "Aiza", "Ronald M.", "Jessa", "Bong G.", "Pia" };
        static readonly string[][] ReviewText =
        {
            new[] { "Panis yata yung ulam, sumakit tiyan ko.", "Food seemed spoiled, my stomach hurt." },
            new[] { "Ang tagal ng serbisyo. Hindi na ako babalik.", "Service was so slow. Not coming back." },
            new[] { "Okay lang. Pwede na pang-tawid gutom.", "It's okay. Fills you up." },
            new[] { "Masarap at mura! Babalik ako.", "Tasty and cheap! I'll be back." },
            new[] { "Lasang lutong-bahay! Best carinderia sa lugar!", "Tastes like home cooking! Best carinderia around!" },
        };

        public float ReviewAverage => Data.reviews.Count == 0 ? 0f : (float)Data.reviews.Skip(Mathf.Max(0, Data.reviews.Count - 20)).Average(r => r.stars);

        /// <summary>After paying, now and then a customer posts a review (vloggers always do).</summary>
        void MaybeReview(Customer c, int moneyIn)
        {
            if (!RealisticProgress || c == null || moneyIn <= 0) return;
            bool vlogger = c.RegularId == "joy";
            if (!vlogger && Random.value > 0.2f) return;
            float q = 0.5f * c.Happiness + 0.5f * Mathf.Clamp01((c.AvgStars - 1f) / 2f);
            AddReview(Mathf.Clamp(Mathf.RoundToInt(1f + q * 4f), 1, 5), vlogger ? c.RegularName : null);
        }

        void AddReview(int stars, string name = null)
        {
            var t = ReviewText[Mathf.Clamp(stars - 1, 0, 4)];
            Data.reviews.Add(new ReviewEntry { day = Data.day, stars = stars, name = name ?? ReviewNames[Random.Range(0, ReviewNames.Length)], fil = t[0], en = t[1] });
            while (Data.reviews.Count > 40) Data.reviews.RemoveAt(0);
        }

        /// <summary>Angry customers who left post bad reviews more often.</summary>
        void ReviewLost() { if (RealisticProgress && Random.value < 0.3f) AddReview(Random.value < 0.5f ? 1 : 2); }

        public float ReviewCrowd => Data.reviews.Count < 3 ? 1f : Mathf.Clamp(0.8f + 0.08f * ReviewAverage, 0.85f, 1.2f);
        public bool FeaturedToday => Data.featuredDay == Data.day;

        void DrawReviewsApp(Rect a)
        {
            GUI.Label(new Rect(a.x, a.y, a.width, 40f), Data.reviews.Count == 0 ? Lang.T("Wala pang review.", "No reviews yet.")
                      : Lang.T("Average: ", "Average: ") + ReviewAverage.ToString("0.0") + " / 5  ·  " + Data.reviews.Count + " reviews",
                      UiKit.Label(24, UiKit.Brown, TextAnchor.MiddleLeft, true));
            var view = new Rect(a.x, a.y + 50f, a.width, a.height - 50f);
            float rowH = 92f, contentH = Data.reviews.Count * rowH;
            UiKit.DragScroll(view, ref phoneScroll, contentH, "reviews");
            phoneScroll = GUI.BeginScrollView(view, phoneScroll, new Rect(0, 0, view.width - 20f, contentH));
            float y = 0f;
            for (int i = Data.reviews.Count - 1; i >= 0; i--)
            {
                var rv = Data.reviews[i];
                UiKit.RowCard(new Rect(0, y, view.width - 24f, rowH - 8f));
                for (int s = 0; s < 5; s++) UiKit.DrawIcon(new Rect(14f + s * 26f, y + 10f, 22f, 22f), "star", s < rv.stars ? UiKit.Yellow : new Color(0.85f, 0.8f, 0.72f));
                GUI.Label(new Rect(160f, y + 6f, view.width - 200f, 30f), rv.name + "  ·  " + Lang.T("Araw ", "Day ") + rv.day, UiKit.Label(17, UiKit.Muted, TextAnchor.MiddleLeft, true));
                GUI.Label(new Rect(14f, y + 38f, view.width - 52f, 44f), "\"" + Lang.T(rv.fil, rv.en) + "\"", UiKit.Label(18, UiKit.Brown, TextAnchor.MiddleLeft));
                y += rowH;
            }
            GUI.EndScrollView();
        }

        // ================================================================== competitor
        public const int CompetitorFromDay = 15;
        public const string CompetitorName = "Kainan ni Aling Baby";
        public bool CompetitorOpen => RealisticProgress && Data.day >= CompetitorFromDay;
        bool competitorSaleToday;

        /// <summary>The rival takes some customers unless your reviews are good or your prices are lower.</summary>
        public float CompetitorCrowd
        {
            get
            {
                if (!CompetitorOpen) return 1f;
                float k = Data.reviews.Count >= 3 && ReviewAverage >= 4f ? 1f : 0.88f;
                if (MenuPriceRatio < -0.05f) k += 0.06f;
                if (competitorSaleToday) k *= 0.8f;
                return Mathf.Min(1f, k);
            }
        }

        // ================================================================== menu prices
        public const int PriceStep = 5, PriceMin = -15, PriceMax = 25, SpecialtyMarkup = 10;

        public int PriceAdjOf(string id)
        {
            var e = Data.priceAdj.FirstOrDefault(x => x.id == id);
            return (e != null ? e.value : 0) + (Data.specialties.Contains(id) ? SpecialtyMarkup : 0) + MasteryPriceBonus(id);   // mastery: +₱5 a level
        }

        public void ChangePrice(string id, int delta)
        {
            var e = Data.priceAdj.FirstOrDefault(x => x.id == id);
            if (e == null) Data.priceAdj.Add(e = new IntEntry { id = id, value = 0 });
            e.value = Mathf.Clamp(e.value + delta, PriceMin, PriceMax);
            Sfx.Play("tap");
        }

        /// <summary>How much your prices differ from the usual, on average (-0.2 = 20% cheaper). Specialty mark-ups don't count.</summary>
        public float MenuPriceRatio
        {
            get
            {
                var dishes = UnlockedRecipes;
                if (dishes.Count == 0) return 0f;
                float baseSum = dishes.Sum(r => r.pricePerServing), adj = dishes.Sum(r => Data.priceAdj.FirstOrDefault(x => x.id == r.id)?.value ?? 0);
                return baseSum > 0f ? adj / baseSum : 0f;
            }
        }

        public float PriceCrowd => Mathf.Clamp(1f - MenuPriceRatio * 1.2f, 0.6f, 1.25f);

        void DrawPricesApp(Rect a)
        {
            GUI.Label(new Rect(a.x, a.y, a.width, 56f), Lang.T("Mas mura = mas maraming customer. Mas mahal = mas malaki ang kita kada plato, pero mas kaunti ang bibili.",
                                                              "Cheaper = more customers. Pricier = more per plate, but fewer buyers."),
                      UiKit.Label(17, UiKit.Muted, TextAnchor.MiddleLeft));
            float y = a.y + 64f;
            foreach (var rec in UnlockedRecipes)
            {
                if (y + 74f > a.yMax) break;
                UiKit.RowCard(new Rect(a.x, y, a.width, 66f));
                var pic = UiKit.DishPic(rec.id);
                if (pic != null) GUI.DrawTexture(new Rect(a.x + 8f, y + 5f, 56f, 56f), pic, ScaleMode.ScaleToFit);
                int adj = Data.priceAdj.FirstOrDefault(x => x.id == rec.id)?.value ?? 0;
                GUI.Label(new Rect(a.x + 74f, y, 300f, 66f), rec.name + (Data.specialties.Contains(rec.id) ? Lang.T("  (specialty)", "  (specialty)") : ""), UiKit.Label(21, UiKit.Brown, TextAnchor.MiddleLeft, true));
                GUI.Label(new Rect(a.x + a.width - 330f, y, 120f, 66f), GameDatabase.Peso(GameDatabase.ItemPrice(rec.id)), UiKit.Label(24, adj < 0 ? UiKit.DarkGreen : adj > 0 ? UiKit.Red : UiKit.Brown, TextAnchor.MiddleCenter, true));
                if (GUI.Button(new Rect(a.x + a.width - 200f, y + 8f, 90f, 50f), "-" + PriceStep, UiKit.ButtonH(50f, UiKit.Gray, 20))) ChangePrice(rec.id, -PriceStep);
                if (GUI.Button(new Rect(a.x + a.width - 100f, y + 8f, 90f, 50f), "+" + PriceStep, UiKit.ButtonH(50f, UiKit.Orange, 20))) ChangePrice(rec.id, PriceStep);
                y += 74f;
            }
            if (CompetitorOpen)
                GUI.Label(new Rect(a.x, a.yMax - 40f, a.width, 40f), Lang.T("Kakumpitensya: " + CompetitorName + " sa tapat" + (competitorSaleToday ? " - may SALE ngayon!" : ""),
                                                                           "Rival: " + CompetitorName + " across the street" + (competitorSaleToday ? " - SALE today!" : "")),
                          UiKit.Label(18, UiKit.Red, TextAnchor.MiddleLeft, true));
        }

        // ================================================================== recipe lab
        public static readonly string[][] Twists =
        {
            new[] { "Sili (maanghang)", "Chili (spicy)" },
            new[] { "Gata", "Coconut milk" },
            new[] { "Pinya", "Pineapple" },
            new[] { "Tanglad", "Lemongrass" },
        };
        public const int LabCost = 150;
        string labDish;

        static int RightTwist(string recipeId) { int h = 0; foreach (char ch in recipeId) h = h * 31 + ch; return Mathf.Abs(h) % Twists.Length; }

        /// <summary>Try a twist on a dish. Right twist = your specialty. Costs a test batch either way.</summary>
        public bool TryTwist(string recipeId, int twist)
        {
            if (Data.specialties.Contains(recipeId) || Data.money < LabCost) { Sfx.Play("wrong"); return false; }
            string key = recipeId + ":" + twist;
            if (Data.labTried.Contains(key)) return false;
            Data.money -= LabCost;
            Data.labTried.Add(key);
            var r = GameDatabase.GetRecipe(recipeId);
            if (twist == RightTwist(recipeId))
            {
                Data.specialties.Add(recipeId);
                Sfx.Play("cook_perfect");
                Toast(Lang.T("Natuklasan mo ang specialty mo: " + r.name + " na may " + Twists[twist][0] + "! (+" + GameDatabase.Peso(SpecialtyMarkup) + " sa presyo, mas masarap)",
                             "You found your specialty: " + r.name + " with " + Twists[twist][1] + "! (+" + GameDatabase.Peso(SpecialtyMarkup) + " price, tastier)"));
                SaveGame();
                return true;
            }
            Sfx.Play("cook_miss");
            Toast(Lang.T("Hmm, hindi bagay ang " + Twists[twist][0] + " sa " + r.name + ". Subukan ang iba.", "Hmm, " + Twists[twist][1] + " doesn't suit " + r.name + ". Try another."));
            return false;
        }

        /// <summary>A specialty tastes better (a little more on the star rating).</summary>
        float SpecialtyStars(DishTray tray, float stars) => tray != null && tray.Recipe != null && Data.specialties.Contains(tray.Recipe.id) ? Mathf.Min(3f, stars + 0.3f) : stars;

        void DrawLabApp(Rect a)
        {
            var dishes = UnlockedRecipes;
            if (labDish == null || !dishes.Any(d => d.id == labDish)) labDish = dishes.Count > 0 ? dishes[0].id : null;
            GUI.Label(new Rect(a.x, a.y, a.width, 56f), Lang.T("Pumili ng ulam at subukan ang isang sangkap (" + GameDatabase.Peso(LabCost) + " kada subok). Kapag tama, magiging specialty mo ito.",
                                                              "Pick a dish and try an ingredient (" + GameDatabase.Peso(LabCost) + " a try). Get it right and it becomes your specialty."),
                      UiKit.Label(17, UiKit.Muted, TextAnchor.MiddleLeft));
            float y = a.y + 64f, cw = (a.width - 10f * 3f) / 4f;
            for (int i = 0; i < dishes.Count; i++)
            {
                var d = dishes[i];
                var cr = new Rect(a.x + (i % 4) * (cw + 10f), y + (i / 4) * 64f, cw, 56f);
                string label = d.ShortName + (Data.specialties.Contains(d.id) ? " *" : "");
                if (GUI.Button(cr, label, UiKit.ButtonH(56f, d.id == labDish ? UiKit.Purple : UiKit.Gray, 18))) labDish = d.id;
            }
            y += ((dishes.Count + 3) / 4) * 64f + 16f;
            if (labDish == null) return;
            var rec = GameDatabase.GetRecipe(labDish);
            if (Data.specialties.Contains(labDish))
            {
                GUI.Label(new Rect(a.x, y, a.width, 60f), Lang.T(rec.name + " - specialty mo na ito!", rec.name + " - this is already your specialty!"),
                          UiKit.Label(24, UiKit.DarkGreen, TextAnchor.MiddleCenter, true));
                return;
            }
            for (int t = 0; t < Twists.Length; t++)
            {
                bool tried = Data.labTried.Contains(labDish + ":" + t);
                GUI.enabled = !tried && Data.money >= LabCost;
                if (GUI.Button(new Rect(a.x, y, a.width, 64f), rec.name + " + " + Lang.T(Twists[t][0], Twists[t][1]) + (tried ? Lang.T("  (hindi bagay)", "  (didn't work)") : ""),
                               UiKit.ButtonH(64f, tried ? UiKit.Gray : UiKit.Purple, 20)))
                    TryTwist(labDish, t);
                GUI.enabled = true;
                y += 72f;
            }
        }

        // ================================================================== catering
        static readonly string[][] CateringKinds =
        {
            new[] { "Kasal", "Wedding" }, new[] { "Binyag", "Baptism" }, new[] { "Birthday", "Birthday" }, new[] { "Lamay", "Wake" },
        };
        static readonly string[] CateringClients = { "pamilya Reyes", "pamilya Dizon", "Mang Ruben", "Aling Tess", "pamilya Gomez" };

        public CateringJob PendingCatering => Data.catering.FirstOrDefault(j => !j.accepted && !j.settled && j.day > Data.day);
        public CateringJob TodayCatering => Data.catering.FirstOrDefault(j => j.accepted && !j.settled && j.day == Data.day);

        void MaybeBookCatering()
        {
            if (!RealisticProgress || Data.day < 6 || Data.catering.Any(j => !j.settled) || Random.value > 0.15f) return;
            var dishes = UnlockedRecipes.Where(r => !r.merienda).ToList();
            if (dishes.Count == 0) return;
            var rec = dishes[Random.Range(0, dishes.Count)];
            int kind = Random.Range(0, CateringKinds.Length), servings = 30 + 5 * Random.Range(0, 7);
            int price = Mathf.RoundToInt(servings * GameDatabase.ItemPrice(rec.id) * 0.9f / 5f) * 5;
            var job = new CateringJob { day = Data.day + Random.Range(2, 4), servings = servings, price = price, deposit = Mathf.RoundToInt(price * 0.2f / 5f) * 5,
                                        recipeId = rec.id, client = CateringClients[Random.Range(0, CateringClients.Length)], kind = CateringKinds[kind][0] };
            Data.catering.Add(job);
            Morning(Lang.T("May nagtanong para sa catering (" + job.kind + "): " + servings + " na " + rec.name + " sa Araw " + job.day + ". Tingnan sa cellphone.",
                           "A catering request (" + CateringKinds[kind][1] + "): " + servings + " " + rec.name + " on Day " + job.day + ". Check your phone."));
        }

        public void AcceptCatering(CateringJob j, bool yes)
        {
            if (j == null) return;
            if (!yes) { Data.catering.Remove(j); Sfx.Play("tap"); return; }
            j.accepted = true;
            Data.money += j.deposit;
            Sfx.Play("coin");
            Toast(Lang.T("Tinanggap ang catering! Paunang bayad: ", "Catering accepted! Deposit: ") + GameDatabase.Peso(j.deposit));
            SaveGame();
        }

        /// <summary>Send what's on the tray (up to what's still needed) to today's catering.</summary>
        public int SendCatering()
        {
            var j = TodayCatering;
            if (j == null || !Trays.TryGetValue(j.recipeId, out var t)) return 0;
            int n = 0;
            while (j.delivered < j.servings && t.Take(out _)) { j.delivered++; n++; }
            if (n > 0) Sfx.Play("serve");
            else Toast(Lang.T("Walang " + RecipeName(j.recipeId) + " sa tray - magluto muna!", "No " + RecipeName(j.recipeId) + " on the tray - cook first!"));
            return n;
        }

        /// <summary>At closing: pay for a catering job that was due today (or a missed one).</summary>
        void SettleCatering()
        {
            foreach (var j in Data.catering.Where(j => !j.settled && j.day <= Data.day).ToList())
            {
                j.settled = true;
                if (!j.accepted) continue;
                int each = j.price / Mathf.Max(1, j.servings);
                if (j.delivered >= j.servings)
                {
                    int rest = j.price - j.deposit;
                    Data.money += rest;
                    dayEarnings += rest;
                    ChangeReputation(0.2f);
                    AddReview(5, j.client);
                    Toast(Lang.T("Tagumpay ang catering! Natanggap ang balanse: ", "The catering was a hit! Balance received: ") + GameDatabase.Peso(rest));
                }
                else
                {
                    int owed = Mathf.Max(0, each * j.delivered - j.deposit);
                    Data.money += owed;
                    dayEarnings += owed;
                    ChangeReputation(-0.2f);
                    AddReview(j.delivered == 0 ? 1 : 2, j.client);
                    Toast(Lang.T("Kulang ang catering (" + j.delivered + "/" + j.servings + ") - nadismaya ang " + j.client + ".",
                                 "The catering was short (" + j.delivered + "/" + j.servings + ") - the " + j.client + " were let down."));
                }
            }
            Data.catering.RemoveAll(j => j.settled && j.day < Data.day - 3);
        }

        void DrawCateringApp(Rect a)
        {
            float y = a.y;
            var pending = PendingCatering;
            var today = TodayCatering;
            var upcoming = Data.catering.Where(j => j.accepted && !j.settled && j.day > Data.day).ToList();
            if (pending == null && today == null && upcoming.Count == 0)
                GUI.Label(new Rect(a.x, y, a.width, 60f), Lang.T("Walang catering ngayon. May tatawag minsan para sa kasal, binyag, birthday o lamay.",
                                                               "No catering now. Sometimes people call for weddings, baptisms, birthdays or wakes."),
                          UiKit.Label(19, UiKit.Muted, TextAnchor.MiddleLeft));
            if (pending != null)
            {
                UiKit.RowCard(new Rect(a.x, y, a.width, 170f));
                GUI.Label(new Rect(a.x + 16f, y + 8f, a.width - 32f, 70f),
                          Lang.T(pending.kind + " ng " + pending.client + ": " + pending.servings + " na " + RecipeName(pending.recipeId) + " sa Araw " + pending.day + ". Bayad " + GameDatabase.Peso(pending.price) + " (paunang " + GameDatabase.Peso(pending.deposit) + ").",
                                 pending.kind + " for the " + pending.client + ": " + pending.servings + " " + RecipeName(pending.recipeId) + " on Day " + pending.day + ". Pays " + GameDatabase.Peso(pending.price) + " (deposit " + GameDatabase.Peso(pending.deposit) + ")."),
                          UiKit.Label(19, UiKit.Brown, TextAnchor.MiddleLeft, true));
                float bw = (a.width - 52f) / 2f;
                if (GUI.Button(new Rect(a.x + 16f, y + 96f, bw, 60f), Lang.T("Hindi po kaya", "Can't do it"), UiKit.ButtonH(60f, UiKit.Gray, 20))) AcceptCatering(pending, false);
                if (GUI.Button(new Rect(a.x + 36f + bw, y + 96f, bw, 60f), Lang.T("Tanggapin", "Accept"), UiKit.ButtonH(60f, UiKit.Green, 20))) AcceptCatering(pending, true);
                y += 186f;
            }
            if (today != null)
            {
                UiKit.RowCard(new Rect(a.x, y, a.width, 150f));
                GUI.Label(new Rect(a.x + 16f, y + 8f, a.width - 32f, 60f),
                          Lang.T("NGAYON: " + today.kind + " ng " + today.client + " - " + today.delivered + "/" + today.servings + " na " + RecipeName(today.recipeId) + " naipadala. Bago magsara!",
                                 "TODAY: " + today.kind + " for the " + today.client + " - " + today.delivered + "/" + today.servings + " " + RecipeName(today.recipeId) + " sent. Before closing!"),
                          UiKit.Label(19, UiKit.Red, TextAnchor.MiddleLeft, true));
                int have = Trays.TryGetValue(today.recipeId, out var t) ? t.Servings : 0;
                if (GUI.Button(new Rect(a.x + 16f, y + 78f, a.width - 32f, 60f), Lang.T("Ipadala ang nasa tray (" + have + ")", "Send what's on the tray (" + have + ")"), UiKit.ButtonH(60f, UiKit.Pink, 20)))
                    SendCatering();
                y += 166f;
            }
            foreach (var j in upcoming)
            {
                UiKit.RowCard(new Rect(a.x, y, a.width, 56f));
                GUI.Label(new Rect(a.x + 16f, y, a.width - 32f, 56f), Lang.T("Araw " + j.day + ": " + j.kind + " - " + j.servings + " na " + RecipeName(j.recipeId), "Day " + j.day + ": " + j.kind + " - " + j.servings + " " + RecipeName(j.recipeId)),
                          UiKit.Label(18, UiKit.Brown, TextAnchor.MiddleLeft));
                y += 64f;
            }
        }

        // ================================================================== family
        public const int BaonCost = 60;
        public static bool SchoolDay(int day)
        {
            var d = DateOf(day);
            bool term = d.Month >= 6 || d.Month <= 3;
            return term && d.DayOfWeek != DayOfWeek.Saturday && d.DayOfWeek != DayOfWeek.Sunday && HolidayFor(day) != Holiday.Undas
                   && !(d.Month == 12 && d.Day >= 20) && !(d.Month == 1 && d.Day <= 3);
        }
        public static bool Weekend(int day) { var d = DateOf(day); return d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday; }
        float kidsWashAt;

        void FamilyMorning()
        {
            if (!RealisticProgress || Data.day < 2) return;
            var d = DateOf(Data.day);
            if (SchoolDay(Data.day))
            {
                int pay = Mathf.Min(BaonCost, Data.money);
                Data.money -= pay;
                Morning(Lang.T("Baon nina Miko at Ella sa school: " + GameDatabase.Peso(pay) + ".", "Miko and Ella's school allowance: " + GameDatabase.Peso(pay) + "."));
            }
            else if (Weekend(Data.day))
                Morning(Lang.T("Walang pasok - tutulong sina Miko at Ella sa paghuhugas ngayon!", "No school - Miko and Ella will help wash the dishes today!"));
            if (d.Month == 3 && d.Day == 25)
            {
                ChangeReputation(0.1f);
                Morning(Data.iponDone > 0 ? Lang.T("Graduation nina Miko at Ella - may medalya pa! Salamat sa ipon mo.", "Miko and Ella's graduation - with medals! Thanks to your savings.")
                                          : Lang.T("Graduation nina Miko at Ella ngayon! Proud ang buong pamilya.", "Miko and Ella graduate today! The whole family is proud."));
            }
        }

        /// <summary>Weekends: the kids wash a plate every so often.</summary>
        void UpdateFamily()
        {
            if (!Weekend(Data.day) || CurrentPhase != Phase.Service || sinkPlates <= 0 || Time.time < kidsWashAt) return;
            kidsWashAt = Time.time + 12f;
            sinkPlates--;
        }

        // ================================================================== night shift (hapunan)
        public const float NightSeconds = 90f;
        const int NightGameMinutes = 180;   // 5:00 -> 8:00 PM
        public const int NightShiftCost = 3000;
        public bool NightToday => Data.nightShift && RealisticProgress;
        float NightStart => ServiceSeconds + (MeriendaToday ? MeriendaSeconds : 0f);
        public bool NightNow => NightToday && CurrentPhase == Phase.Service && ServiceElapsed >= NightStart;
        bool announcedNight;
        /// <summary>Real seconds left to sell ulam today (lunch, plus dinner when open at night).</summary>
        public float UlamSellLeft => NightToday ? (NightNow ? ServiceTimeLeft : LunchSecondsLeft + NightSeconds) : MeriendaToday ? LunchSecondsLeft : ServiceTimeLeft;
        public float MeriendaSellLeft => NightToday ? Mathf.Max(0f, NightStart - ServiceElapsed) : ServiceTimeLeft;

        void UpdateNight()
        {
            if (!NightNow || announcedNight) return;
            announcedNight = true;
            Sfx.Play("bell", 0.7f);
            Toast(Lang.T("Hapunan na! Ulam ulit ang hanap ng customer hanggang 8:00 PM.", "Dinner time! Customers want ulam again until 8:00 PM."));
        }

        float NightRow(float x, float y, float lw) =>
            UpgradeRow(x, y, lw, Lang.T("Bukas hanggang gabi (hapunan 5-8 PM)", "Open until night (dinner 5-8 PM)"), NightShiftCost, Data.nightShift, () => Data.nightShift = true,
                       Lang.T("Bukas sa gabi", "Open at night"), Data.day < 10, Lang.T("Araw 10 pataas", "From day 10"));

        // ================================================================== seasonal decor
        GameObject parol;

        void SetupSeasonDecor()
        {
            var d = DateOf(Data.day);
            bool dec = RealisticProgress && d.Month == 12;
            if (TodayHoliday == Holiday.Christmas || (d.Month == 6 && d.Day == 12)) Builder.SetFiesta(true);   // banderitas for Pasko / Araw ng Kalayaan
            if (dec && parol == null) parol = BuildParol();
            if (parol != null) parol.SetActive(dec);
        }

        /// <summary>A simple five-pointed parol (star lantern) with tails, hanging at the front of the stall.</summary>
        GameObject BuildParol()
        {
            var root = new GameObject("Parol");
            root.transform.SetParent(Builder.transform, false);
            float fy = Builder.SinkSpot.y;
            root.transform.position = new Vector3(-1.6f, fy + 2.35f, -2.75f);
            var lit = new Color(1f, 0.25f, 0.3f);
            Mesh starM = ModelLibrary.Mesh("PropMeshes", "Mesh_ParolStar"), tailM = ModelLibrary.Mesh("PropMeshes", "Mesh_ParolTails");
            if (starM != null && tailM != null)
            {   // the Blender parol: a real star with a rim and a round centre, and tasselled tails
                var star = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(star.GetComponent<Collider>());
                star.name = "Parol star";
                star.transform.SetParent(root.transform, false);
                star.GetComponent<MeshFilter>().sharedMesh = starM;
                var sm = star.GetComponent<Renderer>().material;
                sm.color = lit;
                sm.EnableKeyword("_EMISSION");
                sm.SetColor("_EmissionColor", lit * 0.8f);
                var tails = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(tails.GetComponent<Collider>());
                tails.name = "Parol tails";
                tails.transform.SetParent(root.transform, false);
                tails.GetComponent<MeshFilter>().sharedMesh = tailM;
                tails.GetComponent<Renderer>().material.color = new Color(1f, 0.85f, 0.2f);
                return root;
            }
            for (int i = 0; i < 5; i++)
            {
                var ray = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(ray.GetComponent<Collider>());
                ray.transform.SetParent(root.transform, false);
                ray.transform.localRotation = Quaternion.Euler(0f, 0f, i * 72f);
                ray.transform.localPosition = ray.transform.localRotation * new Vector3(0f, 0.16f, 0f);
                ray.transform.localScale = new Vector3(0.1f, 0.32f, 0.04f);
                var mr = ray.GetComponent<Renderer>();
                mr.material.color = lit;
                mr.material.EnableKeyword("_EMISSION");
                mr.material.SetColor("_EmissionColor", lit * 0.8f);
            }
            for (int i = 0; i < 2; i++)
            {
                var tail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(tail.GetComponent<Collider>());
                tail.transform.SetParent(root.transform, false);
                tail.transform.localPosition = new Vector3(-0.06f + i * 0.12f, -0.38f, 0f);
                tail.transform.localScale = new Vector3(0.03f, 0.4f, 0.01f);
                tail.GetComponent<Renderer>().material.color = new Color(1f, 0.85f, 0.2f);
            }
            return root;
        }

        // ================================================================== backup code
        public string ExportSaveCode()
        {
            SaveGame();
            string json = JsonUtility.ToJson(Data);
            using (var ms = new MemoryStream())
            {
                using (var gz = new GZipStream(ms, System.IO.Compression.CompressionLevel.Optimal, true))
                {
                    var bytes = Encoding.UTF8.GetBytes(json);
                    gz.Write(bytes, 0, bytes.Length);
                }
                return "KAINNA1:" + Convert.ToBase64String(ms.ToArray());
            }
        }

        public bool ImportSaveCode(string code)
        {
            try
            {
                code = (code ?? "").Trim();
                if (!code.StartsWith("KAINNA1:")) return false;
                var raw = Convert.FromBase64String(code.Substring(8));
                string json;
                using (var gz = new GZipStream(new MemoryStream(raw), CompressionMode.Decompress))
                using (var sr = new StreamReader(gz, Encoding.UTF8)) json = sr.ReadToEnd();
                var data = JsonUtility.FromJson<SaveData>(json);
                if (data == null || data.day < 1) return false;
                File.WriteAllText(SavePath, json);
                LoadGame();
                Builder.ApplyUpgrades(Data);
                InitCameraViews();
                RebuildDecor();
                StartDay();
                return true;
            }
            catch (Exception e) { Debug.LogWarning("Backup import failed: " + e.Message); return false; }
        }

        void DrawBackupApp(Rect a)
        {
            GUI.Label(new Rect(a.x, a.y, a.width, 110f),
                      Lang.T("Kopyahin ang backup code at itabi (hal. i-send sa sarili mo sa Messenger o email). Sa ibang device, kopyahin ito at tap ang \"I-load\".",
                             "Copy the backup code and keep it somewhere (e.g. send it to yourself). On another device, copy it and tap \"Load\"."),
                      UiKit.Label(19, UiKit.Brown, TextAnchor.MiddleLeft));
            float y = a.y + 120f;
            if (GUI.Button(new Rect(a.x, y, a.width, 70f), Lang.T("Kopyahin ang backup code", "Copy backup code"), UiKit.ButtonH(70f, UiKit.Teal, 22)))
            {
                GUIUtility.systemCopyBuffer = ExportSaveCode();
                backupMsg = Lang.T("Nakopya na! I-paste at itabi kung saan mo gusto.", "Copied! Paste it somewhere safe.");
                Sfx.Play("coin");
            }
            y += 84f;
            if (GUI.Button(new Rect(a.x, y, a.width, 70f), Lang.T("I-load mula sa nakopyang code", "Load from copied code"), UiKit.ButtonH(70f, UiKit.Orange, 22)))
            {
                bool ok = ImportSaveCode(GUIUtility.systemCopyBuffer);
                backupMsg = ok ? Lang.T("Na-load ang save!", "Save loaded!") : Lang.T("Hindi valid ang code. Kopyahin muna ang buong backup code.", "That code isn't valid. Copy the whole backup code first.");
                Sfx.Play(ok ? "unlock" : "wrong");
                if (ok) ActiveModal = Modal.None;
            }
            y += 90f;
            if (!string.IsNullOrEmpty(backupMsg)) GUI.Label(new Rect(a.x, y, a.width, 60f), backupMsg, UiKit.Label(20, UiKit.DarkGreen, TextAnchor.MiddleLeft, true));
        }

        // ================================================================== hooks
        /// <summary>Called from StartLifeDay.</summary>
        void StartLife3()
        {
            GameDatabase.PriceAdjust = PriceAdjOf;
            announcedNight = false;
            competitorSaleToday = CompetitorOpen && Random.value < 0.15f;
            if (RealisticProgress && Data.day == CompetitorFromDay)
                Morning(Lang.T("May bagong karinderya sa tapat: " + CompetitorName + "! Kailangan mong galingan - o mag-mura.", "A new carinderia opened across the street: " + CompetitorName + "! Be better - or cheaper."));
            if (competitorSaleToday) Morning(Lang.T("May SALE sa " + CompetitorName + " ngayon - mas kaunti ang pupunta dito.", CompetitorName + " has a SALE today - fewer people will come here."));
            // a good review streak gets you featured by a food vlogger
            if (RealisticProgress && Data.reviews.Count >= 8 && ReviewAverage >= 4.5f && Data.day - Data.featuredDay > 10)
            {
                Data.featuredDay = Data.day;
                Morning(Lang.T("Na-feature ka ng isang food vlogger dahil sa magagandang review! Maraming pupunta ngayon.", "A food vlogger featured you for your great reviews! Expect a crowd today."));
            }
            var tc = Data.catering.FirstOrDefault(j => j.accepted && !j.settled && j.day == Data.day);
            if (tc != null) Morning(Lang.T("Ngayon ang catering (" + tc.kind + "): " + tc.servings + " na " + RecipeName(tc.recipeId) + ". Ipadala mula sa cellphone > Catering.",
                                           "Catering today (" + tc.kind + "): " + tc.servings + " " + RecipeName(tc.recipeId) + ". Send it from Phone > Catering."));
            MaybeBookCatering();
            StartRestaurantDay();     // reservations, food critic (GameManager.Restaurant2.cs)
            FamilyMorning();
            SetupSeasonDecor();
        }

        /// <summary>All the crowd effects of Life3 together.</summary>
        public float Life3Crowd => !RealisticProgress ? 1f : ReviewCrowd * CompetitorCrowd * PriceCrowd * (FeaturedToday ? 1.3f : 1f);

        public void Test_AddReviews(int stars, int n) { for (int i = 0; i < n; i++) AddReview(stars); }
        public static int Test_RightTwist(string id) => RightTwist(id);
        public void Test_SettleCatering() => SettleCatering();
        public void Test_News(params string[] lines) { newsLines.Clear(); newsLines.AddRange(lines); ActiveModal = Modal.News; }
        public void Test_PhoneApp(int app) { ActiveModal = Modal.Phone; phoneApp = (PhoneApp)app; }
    }
}
