using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Carinderia
{
    /// <summary>
    /// Things that come to your counter on their own (only with RealisticProgress):
    ///  - Suki visits: when a regular's story reaches its big moment they actually bring the person they talked
    ///    about - Aling Nena's grandson who passed his exams, Mang Tonyo's crew after he made foreman, Jun's fiancee,
    ///    Bea's mom (Bea treats now), Joy's camera man. The guests order like anyone else; serving the whole group
    ///    earns a thank-you tip and a scrapbook photo.
    ///  - Jeepney rush: once in a while a jeepney stops and 4-6 hungry passengers line up at once, mostly take-out.
    ///    Feed them all for a reputation boost.
    ///  - Rainy days: most people take their food home (CustomerSpawner).
    /// </summary>
    public partial class GameManager
    {
        class StoryVisit
        {
            public int visit;                 // on this visit (served count) the regular brings guests
            public string fil, en;            // what the regular says
            public (string model, string fil, string en)[] guests;
        }

        static readonly Dictionary<string, StoryVisit> StoryVisits = new Dictionary<string, StoryVisit>
        {
            { "nena", new StoryVisit { visit = 3, fil = "Ito ang apo kong pumasa! Libre ko siya ngayon.", en = "This is my grandson who passed! It's my treat today.",
                guests = new[] { ("Customer_Student", "Salamat po, Lola! Gutom na po ako.", "Thanks, Lola! I'm starving.") } } },
            { "tonyo", new StoryVisit { visit = 3, fil = "Mga pare, libre ko kayo ngayon - foreman na ako!", en = "Guys, it's on me today - I'm foreman now!",
                guests = new[] { ("Customer_Worker", "Salamat, boss!", "Thanks, boss!"), ("Customer_Worker", "Ito pala yung sinasabi mo, pare!", "So this is the place you talk about!"),
                                 ("Customer_Athlete", "Dalawang kanin sa akin!", "Two rice for me!") } } },
            { "jun", new StoryVisit { visit = 5, fil = "Kasama ko ang fiancee ko - titikman niya ang adobo mo!", en = "I brought my fiancee - she's trying your adobo!",
                guests = new[] { ("Customer_Office", "Sabi ni Jun, ito raw ang pinakamasarap dito.", "Jun says this is the best food around.") } } },
            { "bea", new StoryVisit { visit = 5, fil = "Si Nanay po! Ako na ang taya ngayon - may sweldo na ako!", en = "This is my mom! My treat today - I get paid now!",
                guests = new[] { ("Customer_Tita", "Ang laki na ng anak ko... Salamat sa pagpapakain sa kanya.", "My girl's all grown up... Thank you for feeding her.") } } },
            { "joy", new StoryVisit { visit = 4, fil = "Rolling na! Kasama ko ang cameraman ko ngayon.", en = "We're rolling! I brought my cameraman today.",
                guests = new[] { ("Customer_Gamer", "Smile sa camera, boss! Para sa sponsor 'to.", "Smile for the camera! This is for the sponsor.") } } },
        };

        /// <summary>A regular who came with guests today -> how many of the group still have to be served.</summary>
        readonly Dictionary<Customer, int> visitGroups = new Dictionary<Customer, int>();
        readonly Dictionary<Customer, Customer> visitGuestOf = new Dictionary<Customer, Customer>();

        /// <summary>From ArrivalLine: is today the regular's big visit? Then queue their guests and return what they say.</summary>
        public static bool StoryVisitsOn = true;   // tests turn it off (extra guests would change their counts)

        string StoryVisitLine(Customer c, int visit)
        {
            if (!StoryVisitsOn || !StoryVisits.TryGetValue(c.RegularId, out var sv) || sv.visit != visit) return null;
            if (visitGroups.ContainsKey(c)) return null;
            visitGroups[c] = 1 + sv.guests.Length;
            var leader = c;
            Spawner.QueueGuests(sv.guests.Select(g => new CustomerSpawner.GuestSpec
            {
                model = g.model, fil = g.fil, en = g.en,
                onSpawn = guest => visitGuestOf[guest] = leader,
                onGiveUp = () => { if (visitGroups.ContainsKey(leader)) visitGroups[leader] = Mathf.Max(1, visitGroups[leader] - 1); },
            }));
            AddMemory("story_visit");
            return Lang.T(sv.fil, sv.en);
        }

        /// <summary>From OnPaymentDone: one of a visiting group paid. The last one earns the thank-you tip.</summary>
        int StoryVisitPaid(Customer c, ref string message)
        {
            var leader = visitGroups.ContainsKey(c) ? c : visitGuestOf.TryGetValue(c, out var l) ? l : null;
            if (leader == null || !visitGroups.ContainsKey(leader)) return 0;
            visitGuestOf.Remove(c);
            int left = visitGroups[leader] - 1;
            if (left > 0) { visitGroups[leader] = left; return 0; }
            visitGroups.Remove(leader);
            ChangeReputation(0.08f);
            message += Lang.T("  \"Salamat sa pag-asikaso sa amin!\" (+₱40 tip)", "  \"Thanks for taking care of us!\" (+₱40 tip)");
            return 40;
        }

        // ------------------------------------------------------------------ jeepney rush
        bool rushToday, rushDone;
        float rushAt;                                  // fraction of lunch when the jeepney stops
        readonly HashSet<Customer> rushCrowd = new HashSet<Customer>();
        int rushTotal, rushServed, rushLost;
        public bool RushActive => rushTotal > 0 && rushServed + rushLost < rushTotal;
        public static float? ForceRush;                // tests: 1 = always, 0 = never
        public int RushCrowdCount => rushCrowd.Count(c => c != null);
        public void Test_TriggerRushNow() { rushToday = true; rushDone = false; rushAt = 0f; }

        /// <summary>Called when lunch opens.</summary>
        void SetupRush()
        {
            rushCrowd.Clear();
            rushTotal = rushServed = rushLost = 0;
            rushDone = false;
            float chance = TodayEvent == DayEvent.Fiesta ? 0.7f : TodayEvent == DayEvent.Payday ? 0.5f : 0.3f;
            rushToday = RealisticProgress && !TutorialActive && Data.day >= 3 && Random.value < (ForceRush ?? chance);
            rushAt = Random.Range(0.2f, 0.55f);
        }

        void UpdateRush()
        {
            if (!rushToday || rushDone || CurrentPhase != Phase.Service || IsMerienda || NightNow) return;
            if (ServiceElapsed < rushAt * ServiceSeconds || !Spawner.Spawning) return;
            rushDone = true;
            int n = Random.Range(4, 7);
            rushTotal = n;
            Sfx.Play("jeep_horn", 0.9f);
            if (Ambient != null) Ambient.SpawnVehicle(true, 0.35f);   // a slow jeepney pulling over
            Toast(Lang.T("Huminto ang jeep! " + n + " gutom na pasahero ang papunta - bilisan!",
                         "A jeepney stopped! " + n + " hungry passengers are coming - be quick!"));
            string[] models = { "Customer_Worker", "Customer_Office", "Customer_Student", "Customer_Nurse", "Customer_Worker", "Customer_Tita" };
            string[][] lines =
            {
                new[] { "Bilisan po, aalis na ang jeep!", "Quick please, the jeep's leaving!" },
                new[] { "Take-out po, nagmamadali ako!", "Take-out please, I'm in a hurry!" },
                new[] { "Isang ulam at kanin, balot po!", "One ulam and rice, to go!" },
                new[] { "Gutom na gutom na kami!", "We're so hungry!" },
            };
            var specs = new List<CustomerSpawner.GuestSpec>();
            for (int i = 0; i < n; i++)
            {
                var l = i < 2 ? lines[i] : Random.value < 0.4f ? lines[Random.Range(2, lines.Length)] : null;
                specs.Add(new CustomerSpawner.GuestSpec
                {
                    model = models[i % models.Length],
                    fil = l?[0], en = l?[1],
                    takeout = Random.value < 0.75f,
                    onSpawn = c => rushCrowd.Add(c),
                });
            }
            Spawner.QueueGuests(specs);
            // anyone who didn't fit in the line went elsewhere: count them lost when the queue gives up on them
        }

        /// <summary>From OnPaymentDone / OnCustomerLost.</summary>
        void RushCustomerDone(Customer c, bool served)
        {
            if (c == null || !rushCrowd.Remove(c)) return;
            if (served) rushServed++; else rushLost++;
            if (rushServed + rushLost >= rushTotal) FinishRush();
        }

        void FinishRush()
        {
            if (rushTotal <= 0) return;
            if (rushLost == 0 && rushServed > 0)
            {
                ChangeReputation(0.12f);
                AddMemory("rush");
                Toast(Lang.T("Napakain mo ang buong jeep! Ikakalat nila ang pangalan mo. (+reputasyon)",
                             "You fed the whole jeepney! They'll spread the word. (+reputation)"));
            }
            else Toast(Lang.T("Natapos ang jeep rush: " + rushServed + " sa " + rushTotal + " ang napakain.",
                              "Jeepney rush over: you fed " + rushServed + " of " + rushTotal + "."));
            rushTotal = 0;
        }

        /// <summary>Passengers who never fit in the line, or walked off some other way, still close out the rush.</summary>
        void UpdateRushLeftovers()
        {
            if (!RushActive || Spawner.GuestsWaiting > 0) return;
            rushLost += rushCrowd.Count(c => c == null);   // gone without paying
            rushCrowd.RemoveWhere(c => c == null);
            rushTotal = Mathf.Min(rushTotal, rushServed + rushLost + rushCrowd.Count);   // some went elsewhere
            if (rushServed + rushLost >= rushTotal) FinishRush();
        }
    }
}
