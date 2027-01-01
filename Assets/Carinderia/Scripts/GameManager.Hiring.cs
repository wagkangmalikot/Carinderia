using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Hiring like a real carinderia owner: for each job, 3 applicants come in. You interview them (ask why they
    /// want the job, ask about experience, try to haggle the pay) and pick one. Each person has:
    ///   Sipag (1-5)  how hardworking: lazy ones slack off ("tamad") more often
    ///   Bilis (1-5)  experience: faster walking and working
    ///   Sahod        the daily wage they ask for (better people ask more)
    /// Staff you caught slacking get counted, and you can fire (tanggalin) them from the Staff screen
    /// (they get their last day's pay). Then interview someone new.
    /// </summary>
    public partial class GameManager
    {
        public class Applicant
        {
            public string name;
            public int age, sipag, bilis, wage;
            public bool askedWhy, askedExp, haggled;
            public string answer;
        }

        static readonly string[] FirstNames = { "Jun", "Marites", "Bong", "Lorna", "Jomar", "Rowena", "Dodong", "Cherry", "Ramil",
                                                "Jhoanna", "Nonoy", "Tess", "Boyet", "Joy", "Carlo", "Inday", "Rico", "Mylene", "Dante",
                                                "Weng", "Arnel", "Liza", "Toto", "Grace" };
        static readonly string[] LastNames = { "Santos", "Reyes", "Cruz", "Bautista", "Ocampo", "Garcia", "Mendoza", "Villanueva",
                                               "Ramos", "Dela Cruz", "Flores", "Navarro", "Castillo", "Pascual" };

        static readonly string[] WhyFil = {
            "Eh... kailangan ko lang po ng pera. Basta wag masyadong nakakapagod.",
            "Pang-load lang po. Pwede po bang madalas ang break?",
            "Para makatulong po sa pamilya ko.",
            "Gusto ko pong matuto. Maaga po akong pumapasok lagi.",
            "Hindi po ako tumitigil hangga't may trabaho. Sanay po ako sa hirap!" };
        static readonly string[] WhyEn = {
            "Uh... I just need money. As long as it's not too tiring.",
            "Just for phone load. Can I take breaks often?",
            "To help my family.",
            "I want to learn. I always come in early.",
            "I don't stop while there's work. I'm used to hard work!" };
        static readonly string[] ExpFil = {
            "Wala pa po, first time ko po.",
            "Konti lang po, sa bahay lang.",
            "Isang taon po sa kantina ng school.",
            "Tatlong taon po sa karinderya sa palengke.",
            "Limang taon po sa malaking restaurant. Mabilis po ako!" };
        static readonly string[] ExpEn = {
            "None yet, this is my first job.",
            "A little, just at home.",
            "One year at a school canteen.",
            "Three years at a carinderia in the market.",
            "Five years at a big restaurant. I'm fast!" };

        StaffRole interviewRole;
        List<Applicant> applicants = new List<Applicant>();
        int applicantSel;
        string applicantsKey;
        StaffRole? fireConfirm;

        // ------------------------------------------------------------------ jobs: hire cost and base pay
        public static int HireCost(StaffRole r)
        {
            switch (StaffRoles.Base(r))
            {
                case StaffRole.Cleaner: return GameDatabase.CleanerHire;
                case StaffRole.Stocker: return GameDatabase.StockerHire;
                case StaffRole.Waiter: return GameDatabase.WaiterHire;
                case StaffRole.Server: return GameDatabase.ServerHire;
                case StaffRole.Cashier: return GameDatabase.CashierHire;
                case StaffRole.HeadCook: return GameDatabase.HeadCookHire;
                case StaffRole.Manager: return GameDatabase.ManagerHire;
                default: return GameDatabase.CookHire;
            }
        }

        public static int BaseWage(StaffRole r)
        {
            switch (StaffRoles.Base(r))
            {
                case StaffRole.Cleaner: return GameDatabase.CleanerWage;
                case StaffRole.Stocker: return GameDatabase.StockerWage;
                case StaffRole.Waiter: return GameDatabase.WaiterWage;
                case StaffRole.Server: return GameDatabase.ServerWage;
                case StaffRole.Cashier: return GameDatabase.CashierWage;
                case StaffRole.HeadCook: return GameDatabase.HeadCookWage;
                case StaffRole.Manager: return GameDatabase.ManagerWage;
                default: return GameDatabase.CookWage;
            }
        }

        void SetHired(StaffRole r, bool v)
        {
            switch (r)
            {
                case StaffRole.Cleaner: Data.staffCleaner = v; break;
                case StaffRole.Stocker: Data.staffStocker = v; break;
                case StaffRole.Waiter: Data.staffWaiter = v; break;
                case StaffRole.Server: Data.staffServer = v; break;
                case StaffRole.Cashier: Data.staffCashier = v; break;
                case StaffRole.HeadCook: Data.staffHeadCook = v; break;
                case StaffRole.Manager: Data.staffManager = v; break;
                case StaffRole.Cleaner2: Data.staffCleaner2 = v; break;
                case StaffRole.Waiter2: Data.staffWaiter2 = v; break;
                case StaffRole.HeadCook2: Data.staffHeadCook2 = v; break;
                default: Data.staffCook = v; break;
            }
        }

        public bool IsHired(StaffRole r) => Hired(r);

        /// <summary>The person doing this job (made up for older saves that hired before interviews existed).</summary>
        public StaffProfile ProfileOf(StaffRole r)
        {
            if (!Hired(r) && !IsAbsent(r)) return null;
            string key = r.ToString();
            var p = Data.staffProfiles.FirstOrDefault(x => x.role == key);
            if (p == null)
            {
                var rng = new System.Random(Data.day * 7 + (int)r * 31);
                p = new StaffProfile { role = key, name = FirstNames[rng.Next(FirstNames.Length)], age = 20 + rng.Next(25),
                                       sipag = 3, bilis = 3, wage = BaseWage(r), hiredDay = Data.day };
                Data.staffProfiles.Add(p);
            }
            return p;
        }

        public int WageOf(StaffRole r) { var p = ProfileOf(r); return p == null || IsAbsent(r) ? 0 : p.wage; }   // no work, no pay

        /// <summary>Walk/work speed multiplier from experience (bilis 1 = 0.875x ... 5 = 1.375x).</summary>
        public float StaffSpeed(StaffRole r) { var p = ProfileOf(r); return p == null ? 1f : 0.75f + 0.125f * p.bilis; }

        /// <summary>How long until they slack again, as a multiplier (sipag 1 = 0.75x ... 5 = 1.75x).</summary>
        public float StaffLazyGap(StaffRole r) { var p = ProfileOf(r); return p == null ? 1f : (0.5f + 0.25f * p.sipag) * MoraleGap(p); }

        public void NoteStaffLazy(StaffRole r) { var p = ProfileOf(r); if (p != null) p.lazyCount++; }

        // ------------------------------------------------------------------ applicants
        static int Round5(float v) => Mathf.Max(5, Mathf.RoundToInt(v / 5f) * 5);

        public List<Applicant> ApplicantsFor(StaffRole r)
        {
            string key = Data.day + ":" + r + ":" + Data.firedCount;
            if (key == applicantsKey && applicants.Count > 0) return applicants;   // same people all day
            applicantsKey = key;
            applicants = new List<Applicant>();
            var rng = new System.Random(Data.day * 97 + (int)r * 13 + Data.firedCount * 7919);
            var used = new HashSet<string>(Data.staffProfiles.Select(p => p.name));
            for (int i = 0; i < 3; i++)
            {
                string first;
                do first = FirstNames[rng.Next(FirstNames.Length)]; while (used.Contains(first));
                used.Add(first);
                var a = new Applicant { name = first + " " + LastNames[rng.Next(LastNames.Length)], age = 18 + rng.Next(30),
                                        sipag = 1 + rng.Next(5), bilis = 1 + rng.Next(5) };
                applicants.Add(a);
            }
            // Always at least one decent person in the line-up.
            if (applicants.All(a => a.sipag + a.bilis < 6)) { applicants[rng.Next(3)].sipag = 4; }
            foreach (var a in applicants) a.wage = Round5(BaseWage(r) * (0.7f + 0.06f * (a.sipag + a.bilis)));
            return applicants;
        }

        public void OpenInterview(StaffRole r)
        {
            interviewRole = r;
            ApplicantsFor(r);
            applicantSel = 0;
            fireConfirm = null;
            ActiveModal = Modal.Interview;
            Sfx.Play("tap");
        }

        public void AskWhy(Applicant a)
        {
            a.askedWhy = true;
            a.answer = Lang.T(WhyFil[a.sipag - 1], WhyEn[a.sipag - 1]);
            Sfx.Play("tap");
        }

        public void AskExperience(Applicant a)
        {
            a.askedExp = true;
            a.answer = Lang.T(ExpFil[a.bilis - 1], ExpEn[a.bilis - 1]);
            Sfx.Play("tap");
        }

        /// <summary>Ask for a lower wage once. Desperate (or less skilled) people agree more often.</summary>
        public bool Haggle(Applicant a)
        {
            if (a.haggled) return false;
            a.haggled = true;
            float chance = 0.75f - 0.1f * (a.bilis - 1);   // the experienced know their worth
            bool ok = Random.value < chance;
            if (ok)
            {
                a.wage = Round5(a.wage * 0.85f);
                a.answer = Lang.T("Sige po, payag na po ako sa " + GameDatabase.Peso(a.wage) + ".", "Okay, I'll take " + GameDatabase.Peso(a.wage) + ".");
                Sfx.Play("coin");
            }
            else
            {
                a.answer = Lang.T("Ay, hindi na po. Yan na po ang pinakamababa ko.", "Sorry, no. That's the lowest I can go.");
                Sfx.Play("wrong");
            }
            return ok;
        }

        /// <summary>Hire this applicant for the job: pays the hiring cost, they start tomorrow... well, right away.</summary>
        public bool HireApplicant(StaffRole r, Applicant a)
        {
            if (Hired(r) || IsAbsent(r) || HireBlocker(r) != null) return false;
            if (StaffRoles.Base(r) == StaffRole.Waiter && !Data.restaurant) return false;
            Data.staffProfiles.RemoveAll(p => p.role == r.ToString());
            bool ok = TryBuyUpgrade(HireCost(r), () =>
            {
                Data.staffProfiles.Add(new StaffProfile { role = r.ToString(), name = a.name, age = a.age, sipag = a.sipag, bilis = a.bilis,
                                                          wage = a.wage, hiredDay = Data.day });
                SetHired(r, true);
            });
            if (ok) Toast(Lang.T("Bagong " + RoleName(r) + ": si " + a.name + "!", "New " + RoleName(r) + ": " + a.name + "!"));
            return ok;
        }

        /// <summary>Let someone go. They get their last day's pay.</summary>
        public bool FireStaff(StaffRole r)
        {
            var p = ProfileOf(r);
            if (p == null) return false;
            int last = Mathf.Min(p.wage, Data.money);
            Data.money -= last;
            SetHired(r, false);
            Data.staffProfiles.Remove(p);
            Data.firedCount++;
            Builder.ApplyUpgrades(Data);
            SaveGame();
            Sfx.Play("wrong");
            Toast(Lang.T("Tinanggal si " + p.name + ". Huling sahod: " + GameDatabase.Peso(last),
                         p.name + " was let go. Last pay: " + GameDatabase.Peso(last)));
            return true;
        }

        // ------------------------------------------------------------------ Staff screen row
        static string JobText(StaffRole r)
        {
            if (StaffRoles.Base(r) != r) return Lang.T("Pangalawa - ", "Second - ") + JobText(StaffRoles.Base(r));
            switch (r)
            {
                case StaffRole.Cleaner: return Lang.T("Tagalinis: pinggan, mesa, kalat", "Cleaner: plates, tables, spills");
                case StaffRole.Stocker: return Lang.T("Taga-bodega: delivery at takeout packing", "Stocker: deliveries and takeout packing");
                case StaffRole.Waiter: return Lang.T("Weyter: order at hain sa mesa", "Waiter: takes orders, serves tables");
                case StaffRole.Server: return Lang.T("Taga-hain: naghahain sa counter", "Server: serves at the counter");
                case StaffRole.Cashier: return Lang.T("Kahera: bayad at sukli", "Cashier: payment and change");
                case StaffRole.HeadCook: return Lang.T("Kusinero: nagluluto ng ulam", "Head cook: cooks the ulam");
                case StaffRole.Manager: return Lang.T("Manager: ginigising ang tamad, sumasalo sa absent", "Manager: wakes staff, covers absences");
                default: return Lang.T("Tagasaing: laging may kanin", "Rice cook: keeps rice going");
            }
        }

        const float StaffRowH = 104f;

        float StaffRow(float x, float y, float lw, StaffRole r, bool locked, string lockedText)
        {
            UiKit.RowCard(new Rect(x, y, lw, StaffRowH - 8f));
            float bw = 220f;
            var p = ProfileOf(r);
            if (p != null && IsAbsent(r))
            {
                GUI.Label(new Rect(x + 16, y + 6, lw - 30, 30), JobText(r), UiKit.Label(19, UiKit.Muted, TextAnchor.MiddleLeft));
                GUI.Label(new Rect(x + 16, y + 34, lw - 30, 56), p.name + Lang.T("  ·  Absent ngayon (may sakit). Babalik bukas.", "  ·  Off sick today. Back tomorrow."),
                          UiKit.Label(20, UiKit.Orange, TextAnchor.MiddleLeft, true));
                return y + StaffRowH;
            }
            if (p != null && p.raiseAsk > 0)
            {
                GUI.Label(new Rect(x + 16, y + 6, lw - bw - 30, 30), p.name + "  ·  " + GameDatabase.Peso(p.wage) + Lang.T("/araw", "/day"), UiKit.Label(20, UiKit.Brown, TextAnchor.MiddleLeft, true));
                GUI.Label(new Rect(x + 16, y + 36, lw - bw - 30, 56), Lang.T("\"{boss}, pwede po bang dagdag na " + GameDatabase.Peso(p.raiseAsk) + " sa sahod?\"",
                                                                             "\"{boss}, could I get " + GameDatabase.Peso(p.raiseAsk) + " more a day?\""),
                          UiKit.Label(18, UiKit.Purple, TextAnchor.MiddleLeft, true));
                if (GUI.Button(new Rect(x + lw - bw - 8, y + 6, bw, 40), Lang.T("Payag", "Yes"), UiKit.ButtonH(40, UiKit.Green, 18))) AnswerRaise(r, true);
                if (GUI.Button(new Rect(x + lw - bw - 8, y + 50, bw, 40), Lang.T("Hindi muna", "Not now"), UiKit.ButtonH(40, UiKit.Gray, 18))) AnswerRaise(r, false);
                return y + StaffRowH;
            }
            if (p != null)
            {
                GUI.Label(new Rect(x + 16, y + 6, lw - bw - 30, 30), JobText(r), UiKit.Label(19, UiKit.Muted, TextAnchor.MiddleLeft));
                GUI.Label(new Rect(x + 16, y + 34, lw - bw - 30, 30), p.name + "  ·  " + GameDatabase.Peso(p.wage) + Lang.T("/araw", "/day"),
                          UiKit.Label(22, UiKit.Brown, TextAnchor.MiddleLeft, true));
                bool bad = p.lazyCount >= 3;
                GUI.Label(new Rect(x + 16, y + 62, lw - bw - 30, 28),
                          Lang.T("Sipag ", "Hardwork ") + p.sipag + "/5  ·  " + Lang.T("Bilis ", "Speed ") + p.bilis + "/5  ·  "
                          + Lang.T("Nahuling tamad: ", "Caught slacking: ") + p.lazyCount + (bad ? Lang.T("  (madalas!)", "  (often!)") : ""),
                          UiKit.Label(17, bad ? UiKit.Red : UiKit.DarkGreen, TextAnchor.MiddleLeft, bad));
                if (fireConfirm == r)
                {
                    if (GUI.Button(new Rect(x + lw - bw - 8, y + 6, bw, 40), Lang.T("Oo, tanggalin", "Yes, fire"), UiKit.ButtonH(40, UiKit.Red, 18)))
                    { FireStaff(r); fireConfirm = null; }
                    if (GUI.Button(new Rect(x + lw - bw - 8, y + 50, bw, 40), Lang.T("Huwag", "Cancel"), UiKit.ButtonH(40, UiKit.Gray, 18)))
                        fireConfirm = null;
                }
                else if (GUI.Button(new Rect(x + lw - bw - 8, y + 16, bw, 60), Lang.T("Tanggalin", "Fire"), UiKit.ButtonH(60, UiKit.Red, 21)))
                {
                    fireConfirm = r;
                    Sfx.Play("tap");
                }
            }
            else
            {
                GUI.Label(new Rect(x + 16, y + 6, lw - bw - 30, 52), JobText(r), UiKit.Label(21, UiKit.Brown, TextAnchor.MiddleLeft));
                GUI.Label(new Rect(x + 16, y + 56, lw - bw - 30, 32),
                          Lang.T("Pag-hire ", "Hiring ") + GameDatabase.Peso(HireCost(r)) + "  ·  " + Lang.T("sahod mga ", "pay about ")
                          + GameDatabase.Peso(BaseWage(r)) + Lang.T("/araw", "/day"), UiKit.Label(17, UiKit.Muted, TextAnchor.MiddleLeft));
                if (locked)
                {
                    UiKit.DrawIcon(new Rect(x + lw - bw - 8, y + 30, 28, 28), "upgrade", UiKit.Muted);
                    GUI.Label(new Rect(x + lw - bw + 26, y + 10, bw - 30, 70), lockedText, UiKit.Label(18, UiKit.Muted, TextAnchor.MiddleLeft, true));
                }
                else
                {
                    if (Event.current.type == EventType.Repaint) NoteTutorialBuyButton(new Rect(x + lw - bw - 8, y + 16, bw, 60));
                    if (GUI.Button(new Rect(x + lw - bw - 8, y + 16, bw, 60), Lang.T("Mag-interview", "Interview"), UiKit.ButtonH(60, UiKit.Teal, 21)))
                        OpenInterview(r);
                }
            }
            return y + StaffRowH;
        }

        // ------------------------------------------------------------------ Interview screen
        void DrawStars(Rect r, int n, bool known)
        {
            for (int i = 0; i < 5; i++)
            {
                var c = !known ? new Color(0.75f, 0.68f, 0.6f, 0.5f) : i < n ? UiKit.Yellow : new Color(0.85f, 0.8f, 0.72f);
                UiKit.DrawIcon(new Rect(r.x + i * (r.height + 4f), r.y, r.height, r.height), "star", c);
            }
            if (!known) GUI.Label(new Rect(r.x + 5 * (r.height + 4f) + 6f, r.y, 60f, r.height), "?", UiKit.Label(24, UiKit.Muted, TextAnchor.MiddleLeft, true));
        }

        // header 108 + applicants 110 + card 264 + questions 86 + hire button 72 + margin 20
        const float InterviewHeight = 660f;

        void DrawInterviewModal(float w)
        {
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.55f), 2f, 2));
            float pw = Mathf.Min(960f, w - 40f), ph = InterviewHeight;
            Rect r = new Rect(w / 2f - pw / 2f, VirtualHeight / 2f - ph / 2f, pw, ph);
            string sub = Lang.T("Pag-hire: ", "Hiring: ") + GameDatabase.Peso(HireCost(interviewRole)) + "   ·   " + Lang.T("Pera: ", "Money: ") + GameDatabase.Peso(Data.money);
            if (UiKit.PanelWithHeader(r, "Interview: " + RoleName(interviewRole), sub, UiKit.Teal, "staff")) { ActiveModal = Modal.Staff; return; }
            var list = ApplicantsFor(interviewRole);
            applicantSel = Mathf.Clamp(applicantSel, 0, list.Count - 1);
            float x = r.x + 28f, lw = pw - 56f, y = r.y + 108f;

            // The three applicants waiting
            float cw = (lw - 20f) / 3f;
            for (int i = 0; i < list.Count; i++)
            {
                var a = list[i];
                var cr = new Rect(x + i * (cw + 10f), y, cw, 96f);
                if (GUI.Button(cr, GUIContent.none, UiKit.ButtonH(96f, i == applicantSel ? UiKit.Orange : UiKit.Gray, 18))) { applicantSel = i; Sfx.Play("tap"); }
                UiKit.DrawIcon(new Rect(cr.x + 10f, cr.y + 22f, 44f, 44f), "staff", Color.white);
                GUI.Label(new Rect(cr.x + 60f, cr.y + 6f, cr.width - 66f, 48f), a.name, UiKit.Label(19, Color.white, TextAnchor.MiddleLeft, true));
                GUI.Label(new Rect(cr.x + 60f, cr.y + 52f, cr.width - 66f, 34f), a.age + Lang.T(" taon", " yrs") + "  ·  " + GameDatabase.Peso(a.wage),
                          UiKit.Label(17, Color.white, TextAnchor.MiddleLeft));
            }
            y += 110f;

            var ap = list[applicantSel];
            var card = new Rect(x, y, lw, 250f);
            UiKit.RowCard(card);
            GUI.Label(new Rect(x + 20f, y + 10f, lw - 40f, 36f), ap.name + "  (" + ap.age + Lang.T(" taong gulang)", " years old)"),
                      UiKit.Label(24, UiKit.Brown, TextAnchor.MiddleLeft, true));
            GUI.Label(new Rect(x + 20f, y + 52f, 200f, 32f), Lang.T("Sipag", "Hardwork"), UiKit.Label(20, UiKit.Muted, TextAnchor.MiddleLeft));
            DrawStars(new Rect(x + 220f, y + 54f, 0f, 28f), ap.sipag, ap.askedWhy);
            GUI.Label(new Rect(x + 20f, y + 88f, 200f, 32f), Lang.T("Karanasan", "Experience"), UiKit.Label(20, UiKit.Muted, TextAnchor.MiddleLeft));
            DrawStars(new Rect(x + 220f, y + 90f, 0f, 28f), ap.bilis, ap.askedExp);
            GUI.Label(new Rect(x + 20f, y + 124f, lw - 40f, 32f), Lang.T("Hinihinging sahod: ", "Asking pay: ") + GameDatabase.Peso(ap.wage) + Lang.T("/araw", "/day"),
                      UiKit.Label(20, UiKit.Brown, TextAnchor.MiddleLeft, true));
            string said = string.IsNullOrEmpty(ap.answer) ? Lang.T("\"Magandang araw po! Ako po si " + ap.name.Split(' ')[0] + ".\"",
                                                                   "\"Good day! I'm " + ap.name.Split(' ')[0] + ".\"")
                                                          : "\"" + ap.answer + "\"";
            var bubble = new Rect(x + 16f, y + 164f, lw - 32f, 76f);
            GUI.Box(bubble, GUIContent.none, UiKit.Slice(UiKit.Paper, 16f, 16, UiKit.CardEdge, 2f));
            GUI.Label(new Rect(bubble.x + 14f, bubble.y + 4f, bubble.width - 28f, bubble.height - 8f), said, UiKit.Label(19, UiKit.Brown, TextAnchor.MiddleLeft));
            y += 264f;

            // Questions: three side by side. An asked one turns into a grey "asked" card (not a faded button).
            bool prev = GUI.enabled;
            float qh = 72f, qw = (lw - 20f) / 3f;
            string[] qs = { Lang.T("\"Bakit gusto mong magtrabaho dito?\"", "\"Why do you want to work here?\""),
                            Lang.T("\"May karanasan ka na ba?\"", "\"Do you have experience?\""),
                            Lang.T("\"Pwede bang mas mababa ang sahod?\"", "\"Can you take a lower pay?\"") };
            bool[] asked = { ap.askedWhy, ap.askedExp, ap.haggled };
            Color[] cols = { UiKit.Blue, UiKit.Blue, UiKit.Purple };
            for (int i = 0; i < 3; i++)
            {
                var qr = new Rect(x + i * (qw + 10f), y, qw, qh);
                if (!asked[i])
                {
                    if (GUI.Button(qr, GUIContent.none, UiKit.Button(cols[i], 16)))
                    { if (i == 0) AskWhy(ap); else if (i == 1) AskExperience(ap); else Haggle(ap); }
                    GUI.Label(new Rect(qr.x + 10f, qr.y + 2f, qr.width - 20f, qr.height - 12f), qs[i], UiKit.Label(16, Color.white, TextAnchor.MiddleCenter, true));
                }
                else
                {
                    GUI.Box(qr, GUIContent.none, UiKit.Slice(new Color(0.93f, 0.9f, 0.84f), 16f, 16, UiKit.CardEdge, 2f));
                    UiKit.DrawIcon(new Rect(qr.x + 10f, qr.center.y - 13f, 26f, 26f), "check", UiKit.DarkGreen);
                    GUI.Label(new Rect(qr.x + 40f, qr.y + 2f, qr.width - 48f, qr.height - 4f), qs[i], UiKit.Label(15, UiKit.Muted, TextAnchor.MiddleCenter));
                }
            }
            y += qh + 14f;

            // Hire: green when you can pay; otherwise it says how much more you need (and still isn't a mystery grey bar)
            int cost = HireCost(interviewRole);
            bool canPay = Data.money >= cost;
            var hireR = new Rect(x, y, lw, 72f);
            string first = ap.name.Split(' ')[0];
            if (canPay)
            {
                if (GUI.Button(hireR, Lang.T("I-HIRE si ", "HIRE ") + first + "  (" + GameDatabase.Peso(cost) + ")", UiKit.ButtonH(72f, UiKit.Green, 24)))
                { if (HireApplicant(interviewRole, ap)) ActiveModal = Modal.Staff; }
            }
            else
            {
                GUI.Box(hireR, GUIContent.none, UiKit.Slice(new Color(0.93f, 0.9f, 0.84f), 22f, 22, UiKit.Red, 3f));
                GUI.Label(new Rect(hireR.x, hireR.y + 4f, hireR.width, 36f), Lang.T("Kulang ang pera para i-hire si ", "Not enough money to hire ") + first,
                          UiKit.Label(21, UiKit.Red, TextAnchor.MiddleCenter, true));
                GUI.Label(new Rect(hireR.x, hireR.y + 38f, hireR.width, 28f),
                          Lang.T("Kailangan pa ng ", "You need ") + GameDatabase.Peso(cost - Data.money) + Lang.T(" (bayad sa pag-hire: ", " more (hiring costs ") + GameDatabase.Peso(cost) + ")",
                          UiKit.Label(17, UiKit.Brown, TextAnchor.MiddleCenter));
            }
            GUI.enabled = prev;
        }
    }
}
