using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Carinderia
{
    public enum Holiday { None, SchoolOpening, Undas, SimbangGabi, Christmas, NewYear }

    /// <summary>
    /// Everyday carinderia life (only with RealisticProgress, except the calendar shown in the top bar):
    ///  - Calendar: day 1 is June 1 (school opening). Undas, Simbang Gabi, Pasko and Bagong Taon change the crowd.
    ///  - Weather: rainy days (more in the rainy season, June-November) bring fewer customers; brownouts make
    ///    people impatient (no electric fan). Unpaid kuryente = brownout every day until it's paid.
    ///  - Bills: every 7th closing, upa + kuryente + tubig (and the barangay fee every 30 days).
    ///  - Spoilage: ulam left on the display too long goes sour (panis). Sniff ("Amuyin") a tray that's been out a
    ///    while, and throw it out if it's gone bad. Serving panis = a sick customer and a hit to your name.
    ///  - Barangay inspection: a surprise visit now and then. Clean = pasado; dirty = a fine.
    ///  - Staff life: raises, sick days, birthdays (buy them pancit), and quitting if you keep saying no.
    ///  - Suki stories: each regular's life moves along as they keep coming (and others make small talk).
    ///  - Kuwaderno: the notebook of every day's money, and the ipon jar for family goals.
    ///  - Takeout: a construction site calls for a big order; pack it by hand before pick-up time.
    ///  - Palengke: haggle (tumawad) once a day; sometimes a pack of vegetables or meat arrives bad.
    ///  - Street sounds: jeepneys, tricycles, the taho vendor, a radio, the rain on the roof.
    /// </summary>
    public partial class GameManager
    {
        // ================================================================== calendar
        public static readonly DateTime StartDate = new DateTime(2026, 6, 1);
        public static DateTime DateOf(int day) => StartDate.AddDays(Mathf.Max(0, day - 1));

        static readonly string[] MonthFil = { "Ene", "Peb", "Mar", "Abr", "May", "Hun", "Hul", "Ago", "Set", "Okt", "Nob", "Dis" };
        static readonly string[] MonthEn = { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
        static readonly string[] DowFil = { "Lin", "Lun", "Mar", "Miy", "Huw", "Biy", "Sab" };
        static readonly string[] DowEn = { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };

        public static string DateText(int day)
        {
            var d = DateOf(day);
            int m = d.Month - 1, w = (int)d.DayOfWeek;
            return Lang.T(DowFil[w] + ", " + MonthFil[m] + " " + d.Day, DowEn[w] + ", " + MonthEn[m] + " " + d.Day);
        }

        public static Holiday HolidayFor(int day)
        {
            var d = DateOf(day);
            if (d.Month == 6 && d.Day <= 7) return Holiday.SchoolOpening;
            if (d.Month == 11 && d.Day <= 2) return Holiday.Undas;
            if (d.Month == 12 && d.Day >= 16 && d.Day <= 24) return Holiday.SimbangGabi;
            if (d.Month == 12 && d.Day == 25) return Holiday.Christmas;
            if (d.Month == 1 && d.Day == 1) return Holiday.NewYear;
            return Holiday.None;
        }

        public static string HolidayName(Holiday h)
        {
            switch (h)
            {
                case Holiday.SchoolOpening: return Lang.T("Pasukan", "School opening");
                case Holiday.Undas: return "Undas";
                case Holiday.SimbangGabi: return "Simbang Gabi";
                case Holiday.Christmas: return Lang.T("Pasko!", "Christmas!");
                case Holiday.NewYear: return Lang.T("Bagong Taon", "New Year");
                default: return "";
            }
        }

        public Holiday TodayHoliday { get; private set; }
        public bool RainToday { get; private set; }
        public bool BrownoutToday { get; private set; }
        float brownoutFrom, brownoutTo;   // fraction of service

        public bool BrownoutNow => BrownoutToday && CurrentPhase == Phase.Service &&
                                   (Data.powerCut || (ServiceElapsed >= brownoutFrom * ServiceLength && ServiceElapsed <= brownoutTo * ServiceLength));

        /// <summary>Crowd from the weather and holidays (multiplies EventCrowd).</summary>
        public float LifeCrowd
        {
            get
            {
                if (!RealisticProgress) return 1f;
                float k = RainToday ? 0.75f : 1f;
                switch (TodayHoliday)
                {
                    case Holiday.SchoolOpening: k *= 1.2f; break;
                    case Holiday.Undas: k *= 0.7f; break;
                    case Holiday.SimbangGabi: k *= 1.25f; break;
                    case Holiday.Christmas: k *= 1.5f; break;
                    case Holiday.NewYear: k *= 0.6f; break;
                }
                return k * Life3Crowd;
            }
        }

        /// <summary>Brownout: no electric fan, so people get impatient faster.</summary>
        public float LifePatienceMul => RealisticProgress && BrownoutNow ? 1.3f : AirconPatience;

        void SetupWeather()
        {
            TodayHoliday = HolidayFor(Data.day);
            var rng = new System.Random(Data.day * 1013 + 7);
            int month = DateOf(Data.day).Month;
            bool rainySeason = month >= 6 && month <= 11;
            RainToday = RealisticProgress && Data.day > 2 && rng.NextDouble() < (rainySeason ? 0.33 : 0.1);
            BrownoutToday = RealisticProgress && (Data.powerCut || (Data.day > 3 && rng.NextDouble() < (RainToday ? 0.2 : 0.07)));
            brownoutFrom = 0.2f + (float)rng.NextDouble() * 0.4f;
            brownoutTo = brownoutFrom + 0.15f + (float)rng.NextDouble() * 0.15f;
        }

        // ================================================================== day start / end hooks
        int moneyAtStart, billsPaidToday;

        /// <summary>Called from StartDay.</summary>
        void StartLifeDay()
        {
            newsLines.Clear();
            collectingNews = true;    // morning messages go into the Balita (GameManager.Life3.cs)
            SetupWeather();
            moneyAtStart = Data.money;
            billsPaidToday = 0;
            cartDiscount = 0f; triedTawadToday = false;
            trayAge.Clear(); traySeen.Clear(); traySniffedAt.Clear();
            inspectionAt = -1f; inspectionDue = -1f; inspectionDone = false;
            if (RealisticProgress && Data.day >= 5 && Random.value < 0.08f) inspectionAt = Random.Range(0.25f, 0.7f);
            takeout = null; takeoutCallAt = -1f;
            if (RealisticProgress && Data.day >= 3 && !TutorialActive)
            {
                float chance = 0.2f + (TodayEvent == DayEvent.Payday ? 0.2f : 0f) + (TodayHoliday == Holiday.Undas ? 0.3f : 0f);
                if (Random.value < chance) takeoutCallAt = Random.value < 0.4f ? 0f : Random.Range(0.05f, 0.25f);   // 0 = during prep
            }
            StaffLifeMorning();
            StartLife3();             // reviews, rival, catering, family, decor (GameManager.Life3.cs)
            nextStreetSound = Time.time + Random.Range(4f, 12f);
            if (RealisticProgress)
            {
                if (TodayHoliday != Holiday.None) Morning(HolidayToast(TodayHoliday));
                if (RainToday) Morning(Lang.T("Umuulan ngayon - mas kaunti ang customer. Mas mabenta ang mainit na sabaw!", "It's raining today - fewer customers. Hot soup sells!"));
                if (Data.powerCut) Morning(Lang.T("Naputol ang kuryente - hindi bayad ang bill! Bayaran sa pagsara para bumalik.", "The power's cut - the bill wasn't paid! Pay it at closing to get it back."));
            }
        }

        static string HolidayToast(Holiday h)
        {
            switch (h)
            {
                case Holiday.SchoolOpening: return Lang.T("Pasukan na! Maraming estudyante at magulang ngayong linggo.", "School's starting! Lots of students and parents this week.");
                case Holiday.Undas: return Lang.T("Undas - nasa sementeryo ang mga tao. Kaunti ang kakain dito, pero may mga takeout.", "Undas - people are at the cemetery. Fewer diners, but takeout orders come in.");
                case Holiday.SimbangGabi: return Lang.T("Simbang Gabi! Maraming galing sa simbahan - mabenta ang merienda.", "Simbang Gabi! Lots of churchgoers - merienda sells well.");
                case Holiday.Christmas: return Lang.T("Maligayang Pasko! Pinakamaraming customer at malalaking tip.", "Merry Christmas! The busiest day, with big tips.");
                case Holiday.NewYear: return Lang.T("Manigong Bagong Taon! Tahimik ang kalye ngayon.", "Happy New Year! The street is quiet today.");
                default: return "";
            }
        }

        /// <summary>Called from EnterClosing (after wages): bills, staff back from sick leave, the day in the kuwaderno.</summary>
        void EndLifeDay()
        {
            if (takeout != null && !takeout.pickedUp) TakeoutPickup();
            if (RealisticProgress) SettleCatering();
            SettleServiceCharge();
            ReturnAbsentStaff();
            if (RealisticProgress) SettleBills();
            var entry = new DayLedger
            {
                day = Data.day, sales = dayEarnings, tips = dayTips, wages = wagesPaidToday, bills = billsPaidToday,
                endMoney = Data.money, profit = Data.money - moneyAtStart
            };
            entry.spent = Mathf.Max(0, moneyAtStart + dayEarnings + dayTips - wagesPaidToday - billsPaidToday - Data.money);
            Data.ledger.Add(entry);
            while (Data.ledger.Count > 14) Data.ledger.RemoveAt(0);
        }

        /// <summary>Called every frame (prep and service).</summary>
        void UpdateLife()
        {
            if (CurrentPhase != Phase.Prep && CurrentPhase != Phase.Service)
            {
                Ambience.SetRain(false); Ambience.SetRadio(false); Ambience.SetBirds(false); Ambience.SetSizzle(0f);
                Ambience.SetCrickets(!InMainMenu && CurrentPhase == Phase.Closing);   // closing up: evening crickets
                DayLight.Dim = 1f; DayLight.Brownout = false; return;
            }
            Ambience.SetRain(RainToday);
            UpdateTimeOfDaySounds();
            DayLight.Dim = RainToday ? 0.78f : 1f;
            DayLight.Brownout = BrownoutNow;
            UpdateStreetSounds();
            if (!RealisticProgress) return;
            UpdateSpoilage();
            UpdateInspection();
            UpdateTakeout();
            UpdateFamily();
            UpdateNight();
            UpdateRestaurant();
            UpdateRush();            // jeepney rush (GameManager.Visits.cs)
            UpdateRushLeftovers();
        }

        // ================================================================== time-of-day sounds
        float nextRooster;

        /// <summary>Morning: birds and the odd rooster. Lunch: the crowd (Ambience.Tick) and jeepneys. Merienda and the
        /// evening: the radio, then crickets after dark. Any pan on the stove sizzles (louder in the kitchen).</summary>
        void UpdateTimeOfDaySounds()
        {
            bool morning = CurrentPhase == Phase.Prep, evening = CurrentPhase == Phase.Service && NightNow;
            Ambience.SetBirds(morning && !RainToday);
            if (morning && !RainToday && Time.timeScale > 0f && Time.time >= nextRooster)
            {
                bool first = nextRooster <= 0f;   // the first time: crow in a couple of seconds
                if (!first) Sfx.Play("rooster", 0.32f);
                nextRooster = Time.time + (first ? 2f : Random.Range(18f, 40f));
            }
            Ambience.SetRadio(RealisticProgress && !BrownoutNow && CurrentPhase == Phase.Service && (IsMerienda || MeriendaPeriod || evening));
            Ambience.SetCrickets(evening);
            int pans = 0;
            foreach (var b in Burners) if (b != null && b.State == BurnerState.Cooking) pans++;
            float near = Rig != null && Rig.View == CameraView.Kitchen ? 1f : 0.45f;
            Ambience.SetSizzle(pans == 0 || Time.timeScale <= 0f ? 0f : Mathf.Min(1f, 0.5f + 0.25f * pans) * near);
        }

        // ================================================================== street sounds
        float nextStreetSound;

        void UpdateStreetSounds()
        {
            if (Time.time < nextStreetSound || Time.timeScale <= 0f) return;
            nextStreetSound = Time.time + Random.Range(10f, 26f);
            float r = Random.value;
            if (RainToday && r < 0.15f) { Sfx.Play("thunder", 0.6f); return; }
            if (CurrentPhase == Phase.Prep && r < 0.35f) { Sfx.Play("taho_bell", 0.45f); return; }   // taho in the morning
            Sfx.Play(r < 0.55f ? "jeep_horn" : r < 0.85f ? "tricycle" : "horn", 0.35f);
        }

        // ================================================================== bills
        public const int BillEvery = 7;
        public int RentBill => Data.restaurant ? 900 : Data.renovated ? 600 : 350;
        public int PowerBill => 120 + 25 * StaffCount + (Data.HasFridge ? 80 : 0) + (Data.hasSteamer ? 40 : 0);
        public int WaterBill => Data.restaurant ? 120 : 60;
        public const int BarangayFee = 200;
        public int NextBillDay => ((Data.day - 1) / BillEvery + 1) * BillEvery;
        public int BillsDueAt(int day) => (day % BillEvery == 0 ? RentBill + PowerBill + WaterBill : 0) + (day % 30 == 0 ? BarangayFee : 0);

        void SettleBills()
        {
            int due = BillsDueAt(Data.day);
            if (due > 0) Data.billsOwed += due;
            if (Data.billsOwed <= 0) return;
            int pay = Mathf.Min(Data.billsOwed, Data.money);
            Data.money -= pay;
            Data.billsOwed -= pay;
            billsPaidToday += pay;
            if (Data.billsOwed == 0)
            {
                if (Data.powerCut) Toast(Lang.T("Bayad na ang lahat ng bill - may kuryente na ulit!", "All bills paid - the power's back!"));
                else if (pay > 0) Toast(Lang.T("Nabayaran ang bayarin: ", "Paid the bills: ") + GameDatabase.Peso(pay) + Lang.T(" (upa, kuryente, tubig)", " (rent, power, water)"));
                Data.powerCut = false;
            }
            else
            {
                Data.powerCut = true;   // the power company doesn't wait
                Toast(Lang.T("Kulang ang pera sa bayarin! Utang pa: ", "Not enough for the bills! Still owed: ") + GameDatabase.Peso(Data.billsOwed)
                      + Lang.T(". Puputulin ang kuryente.", ". The power will be cut."));
            }
        }

        // ================================================================== spoilage
        readonly Dictionary<string, float> trayAge = new Dictionary<string, float>();
        readonly Dictionary<string, int> traySeen = new Dictionary<string, int>();
        readonly Dictionary<string, float> traySniffedAt = new Dictionary<string, float>();
        readonly HashSet<string> trayKnownPanis = new HashSet<string>();

        /// <summary>Seconds on display before an ulam goes sour (soups and vegetables sooner).</summary>
        static float SpoilSecondsFor(RecipeDef r)
        {
            if (r == null) return 9999f;
            if (r.merienda) return ServiceSeconds * 1.2f;
            bool soupOrVeg = r.id == "sinigang" || r.id == "pinakbet" || r.id == "tinola" || r.id == "bicolexpress";
            return ServiceSeconds * (soupOrVeg ? 0.65f : 0.85f);
        }

        public float TrayAge(DishTray t) => t != null && t.Recipe != null && trayAge.TryGetValue(t.Recipe.id, out float a) ? a : 0f;
        public bool IsSpoiled(DishTray t) => RealisticProgress && t != null && t.Servings > 0 && TrayAge(t) >= SpoilSecondsFor(t.Recipe);
        bool SmellsIffy(DishTray t) => RealisticProgress && t != null && t.Servings > 0 && TrayAge(t) >= SpoilSecondsFor(t.Recipe) * 0.7f;

        void UpdateSpoilage()
        {
            foreach (var t in Trays.Values)
            {
                if (t == null || t.Recipe == null) continue;
                string id = t.Recipe.id;
                int was = traySeen.TryGetValue(id, out int w) ? w : 0;
                float age = trayAge.TryGetValue(id, out float a) ? a : 0f;
                if (t.Servings <= 0) { age = 0f; trayKnownPanis.Remove(id); }
                else if (t.Servings > was && was >= 0)
                {   // fresh food mixed in: the tray is "younger" (but don't mix old and new - real carinderia rule!)
                    age = age * was / (float)t.Servings;
                    if (age < SpoilSecondsFor(t.Recipe)) trayKnownPanis.Remove(id);
                }
                if (CurrentPhase == Phase.Service && t.Servings > 0) age += Time.deltaTime * (Data.HasFridge ? FridgeSpoilRate : 1f);
                trayAge[id] = age;
                traySeen[id] = t.Servings;
            }
        }

        /// <summary>Leftovers from the fridge are day-old: they're part-way to spoiling already.</summary>
        void AgeFridgeLeftovers()
        {
            foreach (var t in Trays.Values)
                if (t != null && t.Recipe != null && t.Servings > 0) { trayAge[t.Recipe.id] = SpoilSecondsFor(t.Recipe) * 0.3f; traySeen[t.Recipe.id] = t.Servings; }
        }

        /// <summary>Serving from a spoiled tray (called from ServeStarsFor): the customer gets sick.</summary>
        float SpoiledServe(DishTray tray, float stars)
        {
            if (!IsSpoiled(tray)) return stars;
            ChangeReputation(-0.15f);
            Sfx.Play("wrong");
            Toast(Lang.T("Panis pala ang " + tray.Recipe.name + "! Sumakit ang tiyan ng customer - bumaba ang reputasyon.",
                         "The " + tray.Recipe.name + " had gone sour! The customer got sick - your reputation dropped."));
            return 1f;
        }

        /// <summary>With a refrigerator the ulam goes sour half as fast.</summary>
        const float FridgeSpoilRate = 0.5f;

        /// <summary>Is there anything to gain from putting this tray back on the fire?</summary>
        public bool CanReheat(DishTray t) => RealisticProgress && t != null && t.Recipe != null && t.Servings > 0
            && (t.Heat <= 0f || SmellsIffy(t)) && !trayKnownPanis.Contains(t.Recipe.id);

        /// <summary>Initin: a little gas makes the tray hot again and puts off the panis. Too late once it's sour.</summary>
        public void ReheatTray(DishTray t)
        {
            if (!CanReheat(t)) return;
            string id = t.Recipe.id;
            if (IsSpoiled(t))
            {
                trayKnownPanis.Add(id);
                Sfx.Play("wrong");
                Toast(Lang.T("Panis na ang " + t.Recipe.name + " - hindi na maiinit. Itapon na.", "The " + t.Recipe.name + " has gone sour - too late to reheat. Throw it out."));
                return;
            }
            if (!UseGasForBatch(GasPerBatch / 4f)) return;
            t.Heat = 1f;
            trayAge[id] = TrayAge(t) * 0.25f;
            traySniffedAt.Remove(id);
            Sfx.Play("sizzle");
            FloatText(t.transform.position + Vector3.up, Lang.T("Mainit na ulit!", "Hot again!"), UiKit.DarkGreen, "check");
        }

        public void Test_AgeTray(string id, float seconds) { trayAge[id] = seconds; if (Trays.TryGetValue(id, out var t)) traySeen[id] = t.Servings; }
        public static float Test_SpoilSeconds(string id) => SpoilSecondsFor(GameDatabase.GetRecipe(id));

        public void SniffTray(DishTray t)
        {
            if (t == null || t.Recipe == null) return;
            Sfx.Play("sniff");
            traySniffedAt[t.Recipe.id] = Time.time;
            if (IsSpoiled(t)) { trayKnownPanis.Add(t.Recipe.id); FloatText(t.transform.position + Vector3.up, Lang.T("Panis na!", "It's gone sour!"), UiKit.Red, "close"); }
            else FloatText(t.transform.position + Vector3.up, Lang.T("Ayos pa", "Still fine"), UiKit.DarkGreen, "check");
        }

        public void ThrowOutTray(DishTray t)
        {
            if (t == null || t.Recipe == null) return;
            string id = t.Recipe.id;
            t.Clear();
            trayAge[id] = 0f; traySeen[id] = 0; trayKnownPanis.Remove(id);
            Sfx.Play("clean");
            Toast(Lang.T("Itinapon ang panis na " + t.Recipe.name + ". Magluto ng bago.", "Threw out the sour " + t.Recipe.name + ". Cook a fresh batch."));
        }

        // ================================================================== inspection
        float inspectionAt, inspectionDue;
        bool inspectionDone;
        const float InspectionWarning = 12f;

        int InspectionProblems()
        {
            int p = Builder != null ? Builder.LitterCount : 0;
            if (Builder != null) p += Builder.Seats.Count(s => s.dirty && s.occupant == null);
            if (sinkPlates > 6) p++;
            p += Trays.Values.Count(t => IsSpoiled(t));
            if (RicePot != null && RicePot.IsCold) p++;
            return p;
        }

        void UpdateInspection()
        {
            if (inspectionDone || inspectionAt < 0f || CurrentPhase != Phase.Service) return;
            if (inspectionDue < 0f && ServiceElapsed >= inspectionAt * ServiceLength)
            {
                inspectionDue = Time.time + InspectionWarning;
                Sfx.Play("bell");
                Toast(Lang.T("Parating ang inspektor ng barangay! Linisin agad ang mesa, sahig at lababo!", "The barangay inspector is coming! Clean the tables, floor and sink now!"));
            }
            if (inspectionDue > 0f && Time.time >= inspectionDue) FinishInspection();
        }

        public void FinishInspection()
        {
            inspectionDone = true;
            int p = InspectionProblems();
            bool neat = WearingFoodSafety() && p > 0;   // hairnet, face mask or chef's hat (Itsura mo)
            if (neat) p--;
            if (p <= 1)
            {
                ChangeReputation(0.1f);
                Sfx.Play("unlock");
                Toast(Lang.T("Pasado sa inspeksyon! \"Malinis ang tindahan mo.\" (+reputasyon)", "Passed the inspection! \"Your stall is clean.\" (+reputation)"));
                if (neat) Toast(Lang.T("Inspektor: \"Ayos, malinis ang porma mo sa kusina.\"", "Inspector: \"Good, you dress clean for the kitchen.\""));
            }
            else
            {
                int fine = Mathf.Min(500, 100 * p);
                Data.money = Mathf.Max(0, Data.money - fine);
                ChangeReputation(-0.1f);
                Sfx.Play("wrong");
                Toast(Lang.T("Bagsak sa inspeksyon (" + p + " problema). Multa: ", "Failed the inspection (" + p + " problems). Fine: ") + GameDatabase.Peso(fine));
            }
        }

        public bool InspectionComing => inspectionDue > 0f && !inspectionDone;
        public void Test_ScheduleInspection() { inspectionAt = 0f; inspectionDue = -1f; inspectionDone = false; }

        // ================================================================== staff life
        readonly List<StaffRole> absentToday = new List<StaffRole>();
        StaffRole? birthdayRole;
        bool birthdayGiven;

        void StaffLifeMorning()
        {
            absentToday.Clear();
            birthdayRole = null; birthdayGiven = false;
            if (!RealisticProgress || TutorialActive) return;
            foreach (StaffRole r in Enum.GetValues(typeof(StaffRole)))
            {
                var p = ProfileOf(r);
                if (p == null) continue;
                // asks for a raise every so often
                if (p.raiseAsk == 0 && Data.day - Mathf.Max(p.hiredDay, p.lastRaiseDay) >= 10 && Random.value < 0.5f)
                {
                    p.raiseAsk = Round5(p.wage * 0.15f);
                    Morning(Lang.T(p.name + " ay humihingi ng dagdag sahod. Tingnan sa Staff.", p.name + " is asking for a raise. Check Staff."));
                }
                // birthday
                if (Data.day > p.hiredDay && (Data.day - p.hiredDay) % 30 == 20 && birthdayRole == null)
                {
                    birthdayRole = r;
                    Morning(Lang.T("Birthday ni " + p.name + " ngayon! Ibili mo kaya ng pancit?", "It's " + p.name + "'s birthday! Maybe buy them pancit?"));
                }
                // sick day
                else if (r != StaffRole.Manager && Random.value < 0.05f)
                {
                    absentToday.Add(r);
                    SetHired(r, false);
                    Morning(Data.staffManager
                        ? Lang.T("Absent si " + p.name + " ngayon - may sakit daw. Ang manager muna ang sasalo.",
                                 p.name + " is off sick today. Your manager will cover.")
                        : Lang.T("Absent si " + p.name + " ngayon - may sakit daw. Ikaw muna ang gagawa ng trabaho niya.",
                                 p.name + " is off sick today. You'll have to do their job."));
                }
            }
            if (absentToday.Count > 0) Builder.ApplyUpgrades(Data);
        }

        void ReturnAbsentStaff()
        {
            if (absentToday.Count == 0) return;
            foreach (var r in absentToday) SetHired(r, true);
            absentToday.Clear();
            Builder.ApplyUpgrades(Data);
        }

        public bool IsAbsent(StaffRole r) => absentToday.Contains(r);
        public void Test_MakeAbsent(StaffRole r) { if (!absentToday.Contains(r)) { absentToday.Add(r); SetHired(r, false); } }

        /// <summary>Saving mid-day: absent staff are still employed.</summary>
        void WithAbsentStaffHired(Action save)
        {
            foreach (var r in absentToday) SetHired(r, true);
            try { save(); }
            finally { foreach (var r in absentToday) SetHired(r, false); }
        }

        public void AnswerRaise(StaffRole r, bool yes)
        {
            var p = ProfileOf(r);
            if (p == null || p.raiseAsk <= 0) return;
            if (yes)
            {
                p.wage += p.raiseAsk;
                p.happyUntilDay = Data.day + 3;
                p.refusals = 0;
                Sfx.Play("coin");
                Toast(Lang.T(p.name + ": \"Salamat po, {boss}! Lalo ko pong sisipagan!\"", p.name + ": \"Thank you, {boss}! I'll work even harder!\""));
            }
            else
            {
                p.refusals++;
                Sfx.Play("tap");
                if (p.refusals >= 2)
                {
                    string name = p.name;
                    SetHired(r, false);
                    Data.staffProfiles.Remove(p);
                    Data.firedCount++;
                    Builder.ApplyUpgrades(Data);
                    Toast(Lang.T("Nag-resign si " + name + ": \"Hindi na po sapat ang sahod ko.\"", name + " quit: \"The pay just isn't enough.\""));
                    return;
                }
                Toast(Lang.T(p.name + ": \"Sige po... sana sa susunod.\" (Mas tamad muna siya)", p.name + ": \"Okay... maybe next time.\" (A bit lazier for now)"));
            }
            p.raiseAsk = 0;
            p.lastRaiseDay = Data.day;
            SaveGame();
        }

        /// <summary>Morale: a recent raise or a birthday treat makes them work harder; being underpaid, lazier.</summary>
        float MoraleGap(StaffProfile p)
        {
            if (p == null) return 1f;
            float k = 1f;
            if (p.happyUntilDay >= Data.day) k *= 1.6f;
            if (p.refusals > 0) k *= 0.8f;
            return k;
        }

        public const int PancitCost = 150;
        public void GiveBirthdayTreat()
        {
            if (birthdayRole == null || birthdayGiven) return;
            var p = ProfileOf(birthdayRole.Value);
            if (p == null || Data.money < PancitCost) { Sfx.Play("wrong"); return; }
            Data.money -= PancitCost;
            birthdayGiven = true;
            p.happyUntilDay = Data.day + 5;
            Sfx.Play("unlock");
            var w = Builder.GetStaff(birthdayRole.Value);
            if (w != null) FloatText(w.transform.position + Vector3.up * 2.1f, Lang.T("Salamat, {boss}!", "Thanks, {boss}!"), UiKit.Pink, "star");
            Toast(Lang.T("Pinakain mo ng pancit si " + p.name + " - masayang-masaya siya!", "You treated " + p.name + " to pancit - they're so happy!"));
        }

        void DrawStaffLifeButtons()
        {
            if (birthdayRole == null || birthdayGiven || CurrentPhase == Phase.Closing) return;
            var w = Builder.GetStaff(birthdayRole.Value);
            if (w == null || w.Lazy) return;
            if (WorldButton(w.transform.position + Vector3.up * 2.3f, "star", CompactLabels ? "Pancit" : Lang.T("Birthday! Pancit (", "Birthday! Pancit (") + GameDatabase.Peso(PancitCost) + ")", UiKit.Pink))
                GiveBirthdayTreat();
        }

        // ================================================================== suki stories
        static readonly Dictionary<string, string[][]> SukiStory = new Dictionary<string, string[][]>
        {
            { "nena", new[] {
                new[] { "Bago lang ako dito sa kanto. Amoy masarap kasi!", "I'm new around here. It smelled so good!" },
                new[] { "Yung apo ko, mag-eexam na. Ipagdasal mo siya ha.", "My grandson has exams soon. Say a prayer for him." },
                new[] { "Pumasa ang apo ko! Libre ko siya dito sa susunod.", "My grandson passed! I'll treat him here next time." },
                new[] { "Uuwi na ang anak ko galing Dubai sa Pasko!", "My daughter's coming home from Dubai for Christmas!" },
                new[] { "Dinala ko ang litrato ng anak ko. Ang ganda niya no?", "I brought my daughter's photo. Isn't she lovely?" },
                new[] { "Ikaw na ang paborito kong karinderya, {iho}.", "You're my favorite carinderia now, {iho}." } } },
            { "tonyo", new[] {
                new[] { "Construction ako sa tapat. Kailangan ko ng lakas!", "I work construction across the street. I need my strength!" },
                new[] { "Ang init sa site! Buti may sabaw dito.", "It's so hot at the site! Good thing there's soup here." },
                new[] { "Na-promote ako bilang foreman! Libre ko mga tropa minsan.", "I got promoted to foreman! I'll treat the crew sometime." },
                new[] { "Malapit nang matapos yung building. Ma-mimiss ko 'to.", "The building's almost done. I'll miss this place." },
                new[] { "May bagong project sa kabilang kanto - dito pa rin ako kakain!", "New project around the corner - I'll still eat here!" },
                new[] { "Pare, sinabi ko sa buong crew, dito tayo lagi.", "I told the whole crew, this is our place." } } },
            { "jun", new[] {
                new[] { "Call center ako, pang-gabi. Agahan ko 'tong tanghalian mo!", "I'm on the night shift at a call center. Your lunch is my breakfast!" },
                new[] { "Puyat na naman. Pero ayos lang, may kape at ulam.", "No sleep again. But it's fine, there's coffee and ulam." },
                new[] { "Nag-apply ako ng team lead. Sana makuha ko.", "I applied for team lead. Hope I get it." },
                new[] { "Team lead na ako! Salamat sa mga ulam mo, pampalakas!", "I'm team lead now! Your food kept me going!" },
                new[] { "Ikakasal na ako sa susunod na taon! Ikaw ang caterer ha?", "I'm getting married next year! You'll cater, okay?" },
                new[] { "Pinakilala ko ang fiancee ko sa adobo mo. Approve!", "I introduced my fiancee to your adobo. She approves!" } } },
            { "bea", new[] {
                new[] { "Estudyante po ako sa kolehiyo dyan. Mura po kasi dito!", "I'm a college student nearby. It's affordable here!" },
                new[] { "Hell week po namin. Kanin pa po ng isa!", "It's hell week. One more rice please!" },
                new[] { "Nag-thesis defense po ako kanina... kinakabahan pa ako.", "I had my thesis defense earlier... still nervous." },
                new[] { "Pumasa po ako! Gagraduate na ako!", "I passed! I'm graduating!" },
                new[] { "May trabaho na po ako! Ako na ang manlilibre sa nanay ko.", "I got a job! Now I'll treat my mom." },
                new[] { "Kahit may sweldo na ako, dito pa rin ako, {ka}.", "Even with a salary now, I still eat here, {ka}." } } },
            { "joy", new[] {
                new[] { "Hi guys! Vlog ko 'to - carinderia hopping!", "Hi guys! This is my vlog - carinderia hopping!" },
                new[] { "Ang dami nag-comment sa video natin! Gusto nila ng adobo mo.", "So many comments on our video! They want your adobo." },
                new[] { "10k views na yung episode mo! Sikat ka na!", "Your episode hit 10k views! You're famous!" },
                new[] { "May sponsor na ako! Dito ko gagawin ang next shoot.", "I got a sponsor! I'll shoot the next one here." },
                new[] { "Na-feature ka sa food page! Maraming pupunta, maghanda ka!", "You got featured on a food page! Get ready for crowds!" },
                new[] { "Ikaw ang paborito kong episode, promise!", "You're my favorite episode, promise!" } } },
        };

        static readonly string[][] SmallTalk =
        {
            new[] { "Grabe ang traffic sa EDSA kanina!", "The traffic on EDSA was crazy!" },
            new[] { "Ang init ngayon, no?", "It's so hot today, huh?" },
            new[] { "Tumaas na naman ang pamasahe.", "Fares went up again." },
            new[] { "Ano'ng ulam ngayon? Mukhang masarap lahat!", "What's the ulam today? Everything looks good!" },
            new[] { "Sweldo na sa Biyernes, sa wakas!", "Payday's on Friday, finally!" },
            new[] { "Nanood ka ng laro kagabi? Ang galing!", "Did you watch the game last night? So good!" },
            new[] { "Uulan daw mamaya, may payong ka?", "They say it'll rain later, got an umbrella?" },
            new[] { "Dito ako lagi kumakain pag nasa area ako.", "I always eat here when I'm in the area." },
        };

        /// <summary>What a customer says on arriving: a regular's story so far, or now and then some small talk.</summary>
        public string ArrivalLine(Customer c)
        {
            if (!RealisticProgress || c == null) return null;
            if (!string.IsNullOrEmpty(c.RegularId) && SukiStory.TryGetValue(c.RegularId, out var lines))
            {
                int v = RegularVisits(c.RegularId);
                string visit = StoryVisitLine(c, v);   // their big day: they bring someone (GameManager.Visits.cs)
                if (visit != null) return visit;
                if (v < lines.Length) return Lang.T(lines[v][0], lines[v][1]);
                return Random.value < 0.4f ? Lang.T(lines[lines.Length - 1][0], lines[lines.Length - 1][1]) : null;
            }
            if (Random.value < 0.15f)
            {
                var l = SmallTalk[Random.Range(0, SmallTalk.Length)];
                return Lang.T(l[0], l[1]);
            }
            return null;
        }

        // ================================================================== palengke: tumawad, bad produce
        float cartDiscount;
        bool triedTawadToday;

        public float CartDiscount => cartDiscount;

        /// <summary>Haggle with the suppliers once a day: about half the time you get 10% off today's orders.</summary>
        public bool TryTawad() => TryTawad(Random.value < 0.55f);

        public bool TryTawad(bool ok)
        {
            if (triedTawadToday) return false;
            triedTawadToday = true;
            if (ok)
            {
                cartDiscount = 0.1f;
                Sfx.Play("coin");
                Toast(Lang.T("\"Sige na nga, suki - 10% bawas ngayong araw!\"", "\"Fine, suki - 10% off today!\""));
            }
            else
            {
                Sfx.Play("tap");
                Toast(Lang.T("\"Naku, fixed price na po 'yan, boss.\"", "\"Sorry, that's a fixed price, boss.\""));
            }
            return ok;
        }

        bool CanTawad => RealisticProgress && !triedTawadToday;

        /// <summary>Sometimes a pack in the delivery is bad (bulok) and goes straight in the trash.</summary>
        void CheckBadProduce(Dictionary<string, int> items)
        {
            if (!RealisticProgress || Random.value > 0.1f) return;
            var perish = items.Keys.Select(GameDatabase.GetIngredient).Where(i => i != null && i.perishable).ToList();
            if (perish.Count == 0) return;
            var bad = perish[Random.Range(0, perish.Count)];
            int n = Mathf.Max(1, bad.servingsPerPack);
            AddPantry(bad.id, -Mathf.Min(n, GetPantry(bad.id)));
            Toast(Lang.T("May bulok na " + bad.Name + " sa delivery - itinapon ang isang pack.", "Some " + bad.Name + " in the delivery had gone bad - one pack thrown out."));
        }
    }
}
