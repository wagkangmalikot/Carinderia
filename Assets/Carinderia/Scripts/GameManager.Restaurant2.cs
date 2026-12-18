using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Running a real restaurant (with RealisticProgress, once you're a restaurant):
    ///  - Bill out: table diners ask for the bill when they finish ("Bill out po!") and wait for it. You bring the
    ///    resibo (itemised, plus a 10% service charge); a waiter does it for you. Wait too long and they're annoyed.
    ///  - Kitchen tickets: every table's order hangs on a rail at the top-left with how long it's been waiting.
    ///  - Reservations: parties book a time in the morning; when they arrive, seat and serve the whole group for a
    ///    bonus and a 5-star review. Lose one and it hurts.
    ///  - Food critic: some days a critic eats here in secret. Their review comes out the next morning - a great
    ///    one gets you featured, a bad one costs reputation.
    ///  - Service charge: share half with the staff (they work happier) or keep it all.
    ///  - Aircon (upgrade): diners wait longer - except in a brownout.
    ///  - Opening: the tables get set (plates and cutlery) as part of the morning checklist.
    ///  - The phone's Restaurant app: today's reservations, service charge, tables served.
    /// </summary>
    public partial class GameManager
    {
        public const float ServiceChargeRate = 0.10f;
        public const int AirconCost = 8000;
        public bool BillOutOn => Data.restaurant && RealisticProgress;

        int serviceChargeToday, tablesBilledToday;

        // ================================================================== bill out
        Customer billCustomer;

        public int ServiceChargeFor(Customer c) => Mathf.RoundToInt(c.Total * ServiceChargeRate);

        /// <summary>Open the resibo for a diner who asked for the bill (player), or hand it over (waiter).</summary>
        public void BringBill(Customer c, bool byWaiter)
        {
            if (c == null || !c.WaitingBill) return;
            if (byWaiter) { HandBill(c); return; }
            billCustomer = c;
            ActiveModal = Modal.Bill;
            Sfx.Play("tap");
        }

        void HandBill(Customer c)
        {
            c.BillPaid();   // next frame they stand up and pay (OnDinerFinished -> PayTableBill)
            c.Say(Lang.T("Salamat po, babalik kami!", "Thank you, we'll be back!"));
            Sfx.Play("register", 0.6f);
        }

        /// <summary>Extra money on a restaurant bill: the 10% service charge (counted for the day).</summary>
        int ServiceChargeOnBill(Customer c)
        {
            if (!BillOutOn) return 0;
            int sc = ServiceChargeFor(c);
            serviceChargeToday += sc;
            tablesBilledToday++;
            return sc;
        }

        void DrawBillModal(float w)
        {
            var c = billCustomer;
            if (c == null || !c.WaitingBill) { ActiveModal = Modal.None; return; }
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.55f), 2f, 2));
            var items = c.OrderedItems.ToList();
            float pw = Mathf.Min(560f, w - 40f), ph = Mathf.Min(260f + items.Count * 36f + 200f, VirtualHeight - 30f);
            Rect r = new Rect(w / 2f - pw / 2f, VirtualHeight / 2f - ph / 2f, pw, ph);
            // a paper receipt
            GUI.Box(r, GUIContent.none, UiKit.Slice(new Color(0.99f, 0.98f, 0.94f), 10f, 10, new Color(0.8f, 0.78f, 0.7f), 2f));
            float x = r.x + 30f, lw = pw - 60f, y = r.y + 20f;
            var mono = UiKit.Label(19, UiKit.Brown, TextAnchor.MiddleLeft);
            var monoR = UiKit.Label(19, UiKit.Brown, TextAnchor.MiddleRight);
            GUI.Label(new Rect(x, y, lw, 34f), Data.StoreName, UiKit.Label(24, UiKit.Brown, TextAnchor.MiddleCenter, true)); y += 34f;
            GUI.Label(new Rect(x, y, lw, 26f), "RESTAURANT  ·  " + DateText(Data.day) + "  ·  " + ClockText(), UiKit.Label(15, UiKit.Muted, TextAnchor.MiddleCenter)); y += 34f;
            GUI.DrawTexture(new Rect(x, y, lw, 2f), Solid(UiKit.CardEdge)); y += 10f;
            foreach (var kv in items)
            {
                GUI.Label(new Rect(x, y, lw - 120f, 34f), GameDatabase.DisplayName(kv.Key) + " x" + kv.Value, mono);
                GUI.Label(new Rect(x + lw - 120f, y, 120f, 34f), GameDatabase.Peso(GameDatabase.ItemPrice(kv.Key) * kv.Value), monoR);
                y += 36f;
            }
            GUI.DrawTexture(new Rect(x, y + 4f, lw, 2f), Solid(UiKit.CardEdge)); y += 14f;
            int sc = ServiceChargeFor(c);
            GUI.Label(new Rect(x, y, lw, 30f), "Subtotal", mono); GUI.Label(new Rect(x, y, lw, 30f), GameDatabase.Peso(c.Total), monoR); y += 32f;
            GUI.Label(new Rect(x, y, lw, 30f), Lang.T("Service charge (10%)", "Service charge (10%)"), mono); GUI.Label(new Rect(x, y, lw, 30f), GameDatabase.Peso(sc), monoR); y += 32f;
            GUI.Label(new Rect(x, y, lw, 38f), "TOTAL", UiKit.Label(24, UiKit.Brown, TextAnchor.MiddleLeft, true));
            GUI.Label(new Rect(x, y, lw, 38f), GameDatabase.Peso(c.Total + sc), UiKit.Label(24, UiKit.Brown, TextAnchor.MiddleRight, true)); y += 44f;
            GUI.Label(new Rect(x, y, lw, 26f), Lang.T("Salamat po! Balik po kayo!", "Thank you! Please come again!"), UiKit.Label(15, UiKit.Muted, TextAnchor.MiddleCenter));
            if (GUI.Button(new Rect(x, r.yMax - 86f, lw, 66f), Lang.T("Iabot ang resibo", "Hand over the bill"), UiKit.ButtonH(66f, UiKit.Green, 24)))
            {
                ActiveModal = Modal.None;
                HandBill(c);
            }
        }

        /// <summary>A "Bill out" button over every diner waiting for the bill.</summary>
        void DrawBillButtons()
        {
            if (!BillOutOn || CurrentPhase != Phase.Service || Spawner == null) return;
            foreach (var c in Spawner.Active)
                if (c != null && c.WaitingBill && WorldButton(c.transform.position + Vector3.up * 2.2f, "coin", CompactLabels ? "Bill" : "Bill out", UiKit.Gold))
                    BringBill(c, false);
        }

        // ================================================================== kitchen tickets
        void DrawTickets(float w)
        {
            if (!BillOutOn || CurrentPhase != Phase.Service || ActiveModal != Modal.None || Spawner == null || Rig == null) return;
            if (Rig.View != CameraView.Kitchen && Rig.View != CameraView.Dining) return;
            var waiting = Spawner.Active.Where(c => c != null && c.State == CustomerState.AtTable && c.OrderTaken && c.TableSeat != null && c.TableSeat.table != null)
                                        .GroupBy(c => c.TableSeat.table).OrderBy(g => g.Min(c => c.OrderTakenAt)).Take(5).ToList();
            if (waiting.Count == 0) return;
            float x = M, y = M + TopH + 70f, tw = 230f;
            foreach (var g in waiting)
            {
                int tableNo = Builder.Tables.IndexOf(g.Key) + 1;
                var items = g.SelectMany(c => c.NeededItems.Select(id => (id, n: c.NeededOf(id)))).GroupBy(p => p.id).Select(p => GameDatabase.DisplayName(p.Key) + " x" + p.Sum(q => q.n)).ToList();
                float secs = Time.time - g.Min(c => c.OrderTakenAt);
                float th = 40f + items.Count * 24f;
                var tr = new Rect(x, y, tw, th);
                bool late = secs > 30f;
                GUI.Box(tr, GUIContent.none, UiKit.Slice(late ? new Color(1f, 0.88f, 0.84f) : new Color(1f, 0.98f, 0.9f), 6f, 6, late ? UiKit.Red : UiKit.CardEdge, 2f));
                GUI.Label(new Rect(tr.x + 10f, tr.y + 4f, tw - 20f, 28f), Lang.T("Mesa ", "Table ") + tableNo + "  ·  " + Mathf.FloorToInt(secs) + "s",
                          UiKit.Label(17, late ? UiKit.Red : UiKit.Brown, TextAnchor.MiddleLeft, true));
                for (int i = 0; i < items.Count; i++)
                    GUI.Label(new Rect(tr.x + 14f, tr.y + 32f + i * 24f, tw - 24f, 24f), items[i], UiKit.Label(15, UiKit.Brown, TextAnchor.MiddleLeft));
                y += th + 8f;
                if (y > VirtualHeight - 220f) break;
            }
        }

        // ================================================================== reservations
        public class Reservation
        {
            public string name;
            public int party, arrived, paid;
            public float at;   // fraction of service
            public bool spawned, done;
            public bool function;   // a party in the 2nd-floor function room (bigger bonus)
        }

        static readonly string[] PartyNames = { "Birthday ni Lola Ising", "despedida ng barkada", "binyag ng pamilya Reyes",
                                                "reunion ng Batch 2005", "team lunch ng opisina" };

        static readonly string[] ResNames = { "pamilya Cruz", "pamilya Santos", "Atty. Ramos", "Dr. Lim", "barkada ni Jessa", "pamilya Villanueva" };
        public readonly List<Reservation> Reservations = new List<Reservation>();
        readonly Dictionary<Customer, Reservation> resGuests = new Dictionary<Customer, Reservation>();
        float nextResSpawn;

        void StartRestaurantDay()
        {
            Reservations.Clear();
            resGuests.Clear();
            serviceChargeToday = tablesBilledToday = 0;
            criticToday = false; criticDone = false;
            if (!BillOutOn) return;
            int n = Random.value < 0.6f ? (Random.value < 0.4f ? 2 : 1) : 0;
            if (Data.secondFloor && Random.value < 0.7f)   // the function room gets parties booked
            {
                var party = new Reservation { name = PartyNames[Random.Range(0, PartyNames.Length)], party = Random.Range(4, 8), at = Random.Range(0.15f, 0.6f), function = true };
                Reservations.Add(party);
                Morning(Lang.T("Function room (2F): " + party.name + ", " + party.party + " tao, " + ClockAt(party.at * ServiceSeconds) + ".",
                               "Function room (2F): " + party.name + ", party of " + party.party + ", " + ClockAt(party.at * ServiceSeconds) + "."));
            }
            for (int i = 0; i < n; i++)
            {
                var res = new Reservation { name = ResNames[Random.Range(0, ResNames.Length)], party = Random.Range(2, 5), at = Random.Range(0.15f, 0.7f), function = Data.secondFloor };
                Reservations.Add(res);
                Morning(Lang.T("Reserbasyon: " + res.name + ", " + res.party + " tao, " + ClockAt(res.at * ServiceSeconds) + ".",
                               "Reservation: " + res.name + ", party of " + res.party + ", " + ClockAt(res.at * ServiceSeconds) + "."));
            }
            if (!string.IsNullOrEmpty(Data.criticNote)) { Morning(Data.criticNote); Data.criticNote = ""; }
            criticToday = Random.value < 0.12f;
            if (criticToday) Morning(Lang.T("Usap-usapan: may food critic daw na kakain sa lugar ngayon. Galingan ang serbisyo!", "Word is a food critic is eating around here today. Give your best service!"));
        }

        float resPlateWarnAt;
        void UpdateRestaurant()
        {
            if (!BillOutOn || CurrentPhase != Phase.Service) return;
            foreach (var res in Reservations)
            {
                if (res.done || res.spawned && res.arrived >= res.party) continue;
                if (ServiceElapsed < res.at * ServiceSeconds || Time.time < nextResSpawn) continue;
                if (!PlateFreeForDineIn)   // no clean plate to seat them with: they wait outside until one is washed
                {
                    if (Time.time >= resPlateWarnAt) { resPlateWarnAt = Time.time + 20f; Toast(Lang.T("Naghihintay ang reserbasyon - walang malinis na PINGGAN! Hugasan.", "The reservation is waiting - no clean PLATES! Wash some.")); }
                    continue;
                }
                if (!res.spawned) { res.spawned = true; Toast(Lang.T("Dumating ang reserbasyon: " + res.name + " (" + res.party + ").", "The reservation's here: " + res.name + " (" + res.party + ").")); Sfx.Play("bell", 0.6f); }
                Builder.PreferUpstairs = res.function;   // parties and reservations sit in the function room
                var c = Spawner.SpawnTableGuest();
                Builder.PreferUpstairs = false;
                nextResSpawn = Time.time + 1.2f;
                res.arrived++;
                if (c != null && c.TableService) { resGuests[c] = res; if (res.arrived == 1) c.Say(Lang.T("May reservation po kami.", "We have a reservation.")); }
                else if (res.arrived >= res.party && !resGuests.ContainsValue(res))
                {   // no table for them at all
                    res.done = true;
                    ChangeReputation(-0.15f);
                    AddReview(1, res.name);
                    Toast(Lang.T("Walang bakanteng mesa para sa reserbasyon ng " + res.name + "! Umalis sila.", "No free table for the " + res.name + " reservation! They left."));
                }
            }
        }

        /// <summary>A reservation guest paid: when the whole party has, a bonus and a great review.</summary>
        void ReservationPaid(Customer c)
        {
            if (!resGuests.TryGetValue(c, out var res)) return;
            resGuests.Remove(c);
            res.paid++;
            if (res.done || res.paid < res.party && resGuests.ContainsValue(res)) return;
            res.done = true;
            int bonus = (res.function ? 100 : 50) * res.paid;   // the function room's parties tip more
            Data.money += bonus;
            dayTips += bonus;
            ChangeReputation(0.1f);
            AddReview(5, res.name);
            Toast(Lang.T("Masaya ang reserbasyon ng " + res.name + "! Dagdag na tip: ", "The " + res.name + " reservation loved it! Extra tip: ") + GameDatabase.Peso(bonus));
        }

        void ReservationLost(Customer c)
        {
            if (!resGuests.TryGetValue(c, out var res)) return;
            resGuests.Remove(c);
            if (res.done) return;
            res.done = true;
            ChangeReputation(-0.1f);
            Toast(Lang.T("Hindi naasikaso ang reserbasyon ng " + res.name + " - nadismaya sila.", "The " + res.name + " reservation wasn't looked after - they're disappointed."));
        }

        // ================================================================== food critic
        bool criticToday, criticDone;

        void MaybeCritic(Customer c)
        {
            if (!criticToday || criticDone || Random.value > 0.3f) return;
            criticDone = true;
            float score = 0.5f * c.Happiness + 0.5f * Mathf.Clamp01((c.AvgStars - 1f) / 2f);
            if (score >= 0.75f)
            {
                ChangeReputation(0.3f);
                Data.featuredDay = Data.day + 1;
                Data.criticNote = Lang.T("Lumabas ang review ng food critic: \"Isang tagong hiyas! Masarap at maasikaso.\" Dadagsa ang tao ngayon!",
                                         "The food critic's review is out: \"A hidden gem! Delicious and attentive.\" Expect crowds today!");
            }
            else if (score < 0.45f)
            {
                ChangeReputation(-0.3f);
                Data.criticNote = Lang.T("Lumabas ang review ng food critic: \"Mabagal at hindi pantay ang luto.\" Bumaba ang reputasyon.",
                                         "The food critic's review is out: \"Slow, and the cooking was uneven.\" Your reputation dropped.");
            }
            else Data.criticNote = Lang.T("Lumabas ang review ng food critic: \"Disente, pero may kulang pa.\"", "The food critic's review is out: \"Decent, but something's missing.\"");
        }

        // ================================================================== service charge, aircon
        /// <summary>At closing: share half the service charge with the staff (they're happier tomorrow).</summary>
        void SettleServiceCharge()
        {
            if (!BillOutOn || serviceChargeToday <= 0 || !Data.shareServiceCharge || StaffCount == 0) return;
            int share = Mathf.Min(serviceChargeToday / 2, Data.money);
            Data.money -= share;
            wagesPaidToday += share;
            foreach (var p in Data.staffProfiles) p.happyUntilDay = Mathf.Max(p.happyUntilDay, Data.day + 1);
            Toast(Lang.T("Hinati ang service charge sa staff: ", "Shared the service charge with the staff: ") + GameDatabase.Peso(share));
        }

        public float AirconPatience => Data.aircon && Data.restaurant && RealisticProgress && !BrownoutNow ? 0.85f : 1f;

        float AirconRow(float x, float y, float lw) =>
            UpgradeRow(x, y, lw, Lang.T("Aircon (mas matiyaga ang kumakain)", "Aircon (diners wait longer)"), AirconCost, Data.aircon, () => Data.aircon = true,
                       Lang.T("May aircon", "Air-conditioned"), !Data.restaurant, Lang.T("Restaurant muna", "Restaurant first"));

        // ================================================================== Restaurant app (phone)
        void DrawRestaurantApp(Rect a)
        {
            float y = a.y;
            if (!Data.restaurant)
            {
                GUI.Label(new Rect(a.x, y, a.width, 60f), Lang.T("Para sa restaurant lang ito.", "This is for restaurants."), UiKit.Label(20, UiKit.Muted, TextAnchor.MiddleLeft));
                return;
            }
            GUI.Label(new Rect(a.x, y, a.width, 34f), Lang.T("Ngayong araw: " + tablesBilledToday + " mesa ang nagbayad  ·  service charge " + GameDatabase.Peso(serviceChargeToday),
                                                            "Today: " + tablesBilledToday + " tables billed  ·  service charge " + GameDatabase.Peso(serviceChargeToday)),
                      UiKit.Label(20, UiKit.Brown, TextAnchor.MiddleLeft, true));
            y += 46f;
            GUI.Label(new Rect(a.x, y, a.width, 30f), Lang.T("Mga reserbasyon", "Reservations"), UiKit.Label(19, UiKit.Muted, TextAnchor.MiddleLeft, true));
            y += 34f;
            if (Reservations.Count == 0) { GUI.Label(new Rect(a.x, y, a.width, 30f), Lang.T("Wala ngayon.", "None today."), UiKit.Label(18, UiKit.Muted, TextAnchor.MiddleLeft)); y += 36f; }
            foreach (var res in Reservations)
            {
                UiKit.RowCard(new Rect(a.x, y, a.width, 52f));
                string state = res.done ? Lang.T("tapos", "done") : res.spawned ? Lang.T("nandito na", "arrived") : ClockAt(res.at * ServiceSeconds);
                GUI.Label(new Rect(a.x + 16f, y, a.width - 32f, 52f), res.name + "  ·  " + res.party + Lang.T(" tao  ·  ", " people  ·  ") + state, UiKit.Label(19, UiKit.Brown, TextAnchor.MiddleLeft));
                y += 60f;
            }
            y += 10f;
            if (GUI.Button(new Rect(a.x, y, a.width, 64f), Data.shareServiceCharge ? Lang.T("Service charge: kalahati sa staff (masaya sila)", "Service charge: half to the staff (they're happier)")
                                                                                    : Lang.T("Service charge: sa iyo lahat", "Service charge: all yours"),
                           UiKit.ButtonH(64f, Data.shareServiceCharge ? UiKit.Green : UiKit.Gray, 19)))
            { Data.shareServiceCharge = !Data.shareServiceCharge; Sfx.Play("tap"); }
            y += 76f;
            GUI.Label(new Rect(a.x, y, a.width, 60f), Data.aircon ? Lang.T("May aircon - mas matiyaga ang kumakain (maliban kung brownout).", "Air-conditioned - diners wait longer (except in a brownout).")
                                                                 : Lang.T("Walang aircon pa. Mabibili sa Upgrades.", "No aircon yet. Buy it in Upgrades."),
                      UiKit.Label(18, UiKit.Muted, TextAnchor.MiddleLeft));
        }

        public void Test_SetCritic(bool on) { criticToday = on; criticDone = false; }
        public Customer Test_BillCustomer => billCustomer;
    }
}
