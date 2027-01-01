using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Growing the stall the realistic way: money alone isn't enough.
    ///  - Permits, like a real Philippine small business: Barangay clearance → Mayor's (business) permit → DTI name,
    ///    Sanitary permit (keep the floor clean 3 closings in a row) and Fire safety (buy an extinguisher first).
    ///    Each costs a fee and takes a few days to be approved.
    ///  - Milestones: days in business, customers served, stars, staff.
    ///  - Construction: the renovation and the restaurant take days to build (the stall stays open meanwhile).
    /// Upgrades &gt; "Permits" tab applies for them; locked upgrades say what's still missing.
    /// </summary>
    public partial class GameManager
    {
        /// <summary>Tests turn this off so they can buy upgrades directly (old behaviour).</summary>
        public static bool RealisticProgress = true;

        public const int ExtinguisherCost = 1200;
        public const int RenovationBuildDays = 2, RestaurantBuildDays = 3;

        public class PermitDef
        {
            public string id, fil, en, whatFil, whatEn;
            public int cost, days;
            public string[] needs = new string[0];
            public System.Func<GameManager, bool> extra;
            public string extraFil, extraEn;
            public string Name => Lang.T(fil, en);
        }

        public static readonly List<PermitDef> Permits = new List<PermitDef>
        {
            new PermitDef { id = "barangay", fil = "Barangay clearance", en = "Barangay clearance", cost = 200, days = 1,
                            whatFil = "Pahintulot ng barangay na magtinda dito.", whatEn = "Your barangay says you may sell here." },
            new PermitDef { id = "business", fil = "Mayor's permit", en = "Mayor's (business) permit", cost = 1500, days = 2,
                            needs = new[] { "barangay" },
                            whatFil = "Lisensya ng munisipyo para sa negosyo.", whatEn = "The city's licence to run a business." },
            new PermitDef { id = "dti", fil = "DTI business name", en = "DTI business name", cost = 500, days = 1,
                            needs = new[] { "barangay" },
                            whatFil = "Rehistradong pangalan ng tindahan.", whatEn = "Registers your store's name." },
            new PermitDef { id = "sanitary", fil = "Sanitary permit", en = "Sanitary permit", cost = 600, days = 2,
                            needs = new[] { "business" },
                            extra = g => g.Data.cleanDays >= 3,
                            extraFil = "Malinis na sahig sa 3 sunod-sunod na pagsasara", extraEn = "A clean floor at 3 closings in a row",
                            whatFil = "Inspeksyon ng kalinisan ng health office.", whatEn = "The health office checks your stall is clean." },
            new PermitDef { id = "fire", fil = "Fire safety certificate", en = "Fire safety certificate", cost = 800, days = 2,
                            needs = new[] { "business" },
                            extra = g => g.Data.hasExtinguisher,
                            extraFil = "Bumili muna ng fire extinguisher", extraEn = "Buy a fire extinguisher first",
                            whatFil = "Inspeksyon ng BFP: ligtas ba sa sunog?", whatEn = "The fire bureau checks you're safe from fires." },
        };

        public static PermitDef PermitById(string id) => Permits.FirstOrDefault(p => p.id == id);
        public bool HasPermit(string id) => Data.permits.Contains(id);
        int PermitDaysLeft(string id) { var a = Data.permitApps.FirstOrDefault(p => p.id == id); return a == null ? -1 : Mathf.Max(0, a.value - Data.day); }
        bool PermitPending(string id) => Data.permitApps.Any(p => p.id == id);

        /// <summary>First thing still missing before this permit can be applied for (null = can apply).</summary>
        string PermitBlocker(PermitDef p)
        {
            foreach (var n in p.needs) if (!HasPermit(n)) return Lang.T(PermitById(n).fil + " muna", PermitById(n).en + " first");
            if (p.extra != null && !p.extra(this)) return Lang.T(p.extraFil, p.extraEn);
            return null;
        }

        public bool ApplyForPermit(string id)
        {
            var p = PermitById(id);
            if (p == null || HasPermit(id) || PermitPending(id) || PermitBlocker(p) != null) return false;
            if (Data.money < p.cost) { Sfx.Play("wrong"); return false; }
            Data.money -= p.cost;
            Data.permitApps.Add(new IntEntry { id = id, value = Data.day + p.days });
            Sfx.Play("unlock");
            Toast(Lang.T("Naipasa ang aplikasyon! Handa sa loob ng " + p.days + " araw.", "Application filed! Ready in " + p.days + (p.days == 1 ? " day." : " days.")));
            SaveGame();
            return true;
        }

        public bool BuyExtinguisher()
        {
            if (Data.hasExtinguisher) return false;
            if (Data.money < ExtinguisherCost) { Sfx.Play("wrong"); return false; }
            Data.money -= ExtinguisherCost;
            Data.hasExtinguisher = true;
            Sfx.Play("unlock");
            SaveGame();
            return true;
        }

        // ---- milestones / requirements for the big upgrades ---------------------------------------------------------
        struct Req { public bool ok; public string fil, en; public string Text => Lang.T(fil, en); }
        static Req R(bool ok, string fil, string en) => new Req { ok = ok, fil = fil, en = en };
        int StaffCount => (Data.staffCleaner ? 1 : 0) + (Data.staffStocker ? 1 : 0) + (Data.staffCook ? 1 : 0) + (Data.staffWaiter ? 1 : 0)
                        + (Data.staffServer ? 1 : 0) + (Data.staffCashier ? 1 : 0) + (Data.staffHeadCook ? 1 : 0)
                        + (Data.staffManager ? 1 : 0)
                        + (Data.staffCleaner2 ? 1 : 0) + (Data.staffWaiter2 ? 1 : 0) + (Data.staffHeadCook2 ? 1 : 0);

        List<Req> ExtensionReqs(bool dining) => new List<Req>
        {
            R(HasPermit("barangay"), "Barangay clearance", "Barangay clearance"),
            R(Data.day >= 4, "Araw 4 pataas (ngayon: " + Data.day + ")", "Day 4 or later (now: " + Data.day + ")"),
            R(!dining || Data.totalServed >= 60, "60 na customer (" + Data.totalServed + ")", "60 customers served (" + Data.totalServed + ")"),
        };

        List<Req> RenovationReqs() => new List<Req>
        {
            R(Data.AnyExtension, "Isang extension", "An extension (kitchen or dining)"),
            R(HasPermit("business"), "Mayor's permit", "Mayor's permit"),
            R(Data.reputation >= RenovationRepNeeded, "4 na bituin", "4 stars"),
            R(Data.totalServed >= 150, "150 na customer (" + Data.totalServed + ")", "150 customers served (" + Data.totalServed + ")"),
        };

        List<Req> RestaurantReqs() => new List<Req>
        {
            R(Data.renovated, "Renobasyon", "Renovation done"),
            R(Data.diningExt, "Dagdag na kainan", "Dining extension"),
            R(HasPermit("dti"), "DTI business name", "DTI business name"),
            R(HasPermit("sanitary"), "Sanitary permit", "Sanitary permit"),
            R(HasPermit("fire"), "Fire safety certificate", "Fire safety certificate"),
            R(StaffCount >= 1, "May 1 staff man lang", "At least 1 staff member"),
            R(Data.reputation >= RestaurantRepNeeded, "4.5 na bituin", "4.5 stars"),
            R(Data.totalServed >= 400, "400 na customer (" + Data.totalServed + ")", "400 customers served (" + Data.totalServed + ")"),
        };

        static string FirstMissing(List<Req> reqs) { foreach (var r in reqs) if (!r.ok) return r.Text; return null; }
        bool Building => !string.IsNullOrEmpty(Data.building);

        /// <summary>Realistic gate for a big upgrade (null = allowed). Off in tests.</summary>
        string ProgressBlocker(string upgrade)
        {
            if (!RealisticProgress) return null;
            if (Building && (upgrade == "renovation" || upgrade == "restaurant"))
                return Lang.T("May ginagawa pa (" + Data.buildDaysLeft + " araw)", "Building (" + Data.buildDaysLeft + " days left)");
            switch (upgrade)
            {
                case "kitchenExt": return FirstMissing(ExtensionReqs(false));
                case "diningExt": return FirstMissing(ExtensionReqs(true));
                case "renovation": return FirstMissing(RenovationReqs());
                case "restaurant": return FirstMissing(RestaurantReqs());
            }
            return null;
        }

        /// <summary>Renovation / restaurant: pay now, the builders take a few days (the stall stays open).</summary>
        void StartConstruction(string what)
        {
            Data.building = what;
            Data.buildDaysLeft = what == "restaurant" ? RestaurantBuildDays : RenovationBuildDays;
            Toast(Lang.T("Nagsimula na ang mga karpintero! Tapos sa loob ng " + Data.buildDaysLeft + " araw.",
                         "The builders have started! Done in " + Data.buildDaysLeft + " days."));
        }

        /// <summary>Overnight (at closing): permits get approved, construction moves on. Returns news for the morning.</summary>
        void AdvancePermitsAndBuilding()
        {
            var news = new List<string>();
            for (int i = Data.permitApps.Count - 1; i >= 0; i--)
            {
                var a = Data.permitApps[i];
                if (Data.day + 1 < a.value) continue;   // checked before the day counter moves on
                Data.permitApps.RemoveAt(i);
                if (!Data.permits.Contains(a.id)) Data.permits.Add(a.id);
                var p = PermitById(a.id);
                if (p != null) news.Add(Lang.T("Aprubado ang " + p.fil + "!", p.en + " approved!"));
            }
            if (Building)
            {
                Data.buildDaysLeft--;
                if (Data.buildDaysLeft <= 0)
                {
                    string what = Data.building;
                    Data.building = "";
                    Data.buildDaysLeft = 0;
                    // done: takes effect now (saved with the day), shown off in the morning
                    if (what == "renovation") TryBuyUpgrade(0, BuyRenovationNow);
                    else if (what == "restaurant") TryBuyUpgrade(0, BuyRestaurantNow);
                    news.Add(what == "restaurant" ? Lang.T("Tapos na ang restaurant!", "The restaurant is finished!")
                                                  : Lang.T("Tapos na ang renobasyon!", "The renovation is finished!"));
                }
            }
            if (news.Count > 0) permitNews = string.Join("  ", news);
        }

        string permitNews;

        /// <summary>Start of the day: approved permits and finished construction are announced.</summary>
        void ApplyMorningProgress()
        {
            if (!string.IsNullOrEmpty(permitNews)) { Toast(permitNews); permitNews = null; }
        }

        // ------------------------------------------------------------------ Permits tab (Upgrades)
        float PermitsTabHeight => 40f + (Permits.Count + 1) * 92f + 40f;

        void DrawPermitsTab(float lw)
        {
            float y = 0f;
            GUI.Label(new Rect(8f, y, lw - 16f, 34f),
                      Lang.T("Kailangan ang mga ito para lumaki ang tindahan. Ilang araw bago maaprubahan.",
                             "You need these to grow your stall. Each takes a few days to be approved."),
                      UiKit.Label(17, UiKit.Muted, TextAnchor.MiddleLeft));
            y += 40f;
            foreach (var p in Permits) y = PermitRow(lw, y, p);
            // Fire extinguisher (needed for the fire safety certificate)
            const float h = 84f;
            UiKit.RowCard(new Rect(0, y, lw, h));
            GUI.Label(new Rect(16f, y + 6f, lw - 280f, 32f), Lang.T("Fire extinguisher", "Fire extinguisher"), UiKit.Label(22, UiKit.Brown, TextAnchor.MiddleLeft, true));
            GUI.Label(new Rect(16f, y + 40f, lw - 280f, 34f), Lang.T("Kailangan para sa Fire safety certificate.", "Needed for the fire safety certificate."), UiKit.Label(16, UiKit.Muted, TextAnchor.UpperLeft));
            var br = new Rect(lw - 240f, y + 12f, 232f, 60f);
            if (Data.hasExtinguisher) StatusLabel(br, Lang.T("Meron na", "Have it"), UiKit.DarkGreen, "check");
            else
            {
                GUI.enabled = Data.money >= ExtinguisherCost;
                if (GUI.Button(br, Lang.T("Bili ", "Buy ") + GameDatabase.Peso(ExtinguisherCost), UiKit.ButtonH(60, UiKit.Green, 22))) BuyExtinguisher();
                GUI.enabled = true;
            }
        }

        float PermitRow(float lw, float y, PermitDef p)
        {
            const float h = 84f;
            UiKit.RowCard(new Rect(0, y, lw, h));
            GUI.Label(new Rect(16f, y + 6f, lw - 280f, 32f), p.Name, UiKit.Label(22, UiKit.Brown, TextAnchor.MiddleLeft, true));
            string blocker = PermitBlocker(p);
            string sub = HasPermit(p.id) || PermitPending(p.id) || blocker == null ? Lang.T(p.whatFil, p.whatEn) + "  ·  " + Lang.T(p.days + " araw", p.days + (p.days == 1 ? " day" : " days"))
                                                                                  : Lang.T("Kailangan: ", "Needs: ") + blocker;
            GUI.Label(new Rect(16f, y + 40f, lw - 280f, 40f), sub, UiKit.Label(16, blocker != null && !HasPermit(p.id) ? UiKit.Red : UiKit.Muted, TextAnchor.UpperLeft));
            var br = new Rect(lw - 240f, y + 12f, 232f, 60f);
            if (HasPermit(p.id)) StatusLabel(br, Lang.T("Aprubado", "Approved"), UiKit.DarkGreen, "check");
            else if (PermitPending(p.id))
            {
                int d = PermitDaysLeft(p.id);
                StatusLabel(br, d <= 1 ? Lang.T("Bukas na!", "Ready tomorrow!") : Lang.T("Proseso: " + d + " araw", "Processing: " + d + (d == 1 ? " day" : " days")), UiKit.Orange, "clock");
            }
            else
            {
                GUI.enabled = blocker == null && Data.money >= p.cost;
                if (GUI.Button(br, Lang.T("Mag-apply ", "Apply ") + GameDatabase.Peso(p.cost), UiKit.ButtonH(60, UiKit.Blue, 21))) ApplyForPermit(p.id);
                GUI.enabled = true;
            }
            return y + h + 8f;
        }

        void StatusLabel(Rect br, string text, Color c, string icon)
        {
            UiKit.DrawIcon(new Rect(br.x + 4f, br.y + 15f, 30f, 30f), icon, c);
            GUI.Label(new Rect(br.x + 40f, br.y, br.width - 40f, br.height), text, UiKit.Label(19, c, TextAnchor.MiddleLeft, true));
        }

        /// <summary>The checklist for the next big upgrade, under the Stall tab (what's done, what's missing).</summary>
        float DrawChecklist(float x, float y, float lw, string title, List<Req> reqs)
        {
            int n = reqs.Count;
            float rowH = 30f, h = 46f + Mathf.Ceil(n / 2f) * rowH + 8f;
            GUI.Box(new Rect(x, y, lw, h), GUIContent.none, UiKit.Slice(new Color(1f, 0.97f, 0.88f), 16f, 16, UiKit.CardEdge, 2f));
            GUI.Label(new Rect(x + 16f, y + 6f, lw - 32f, 34f), title, UiKit.Label(19, UiKit.Brown, TextAnchor.MiddleLeft, true));
            float cw = (lw - 32f) / 2f;
            for (int i = 0; i < n; i++)
            {
                var r = reqs[i];
                float cx = x + 16f + (i % 2) * cw, cy = y + 42f + (i / 2) * rowH;
                UiKit.DrawIcon(new Rect(cx, cy + 3f, 22f, 22f), r.ok ? "check" : "close", r.ok ? UiKit.DarkGreen : UiKit.Red);
                GUI.Label(new Rect(cx + 28f, cy, cw - 32f, rowH), r.Text, UiKit.Label(16, r.ok ? UiKit.DarkGreen : UiKit.Brown, TextAnchor.MiddleLeft));
            }
            return y + h + 8f;
        }

        float ChecklistHeight(int n) => 46f + Mathf.Ceil(n / 2f) * 30f + 16f;
    }
}
