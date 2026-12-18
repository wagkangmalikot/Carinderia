using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Carinderia
{
    public enum GoalKind { ServeDish, Earn, Customers, PerfectChange }

    /// <summary>A regular: same face and name every visit, always orders "the usual".</summary>
    public class Regular
    {
        public string id, name, model, favorite;
    }

    /// <summary>Daily goals and suki regulars.</summary>
    public partial class GameManager
    {
        // ---------------------------------------------------------------- Regulars
        public static readonly Regular[] Regulars =
        {
            new Regular { id = "nena",  name = "Aling Nena", model = "Customer_Tita",    favorite = "adobo" },
            new Regular { id = "tonyo", name = "Mang Tonyo", model = "Customer_Worker",  favorite = "sinigang" },
            new Regular { id = "jun",   name = "Kuya Jun",   model = "Customer_Office",  favorite = "menudo" },
            new Regular { id = "bea",   name = "Bea",        model = "Customer_Student", favorite = "pinakbet" },
            new Regular { id = "joy",   name = "Ate Joy",    model = "Customer_Vlogger", favorite = "adobo" },
        };
        public const int RegularBonus = 15;
        readonly HashSet<string> regularsSeenToday = new HashSet<string>();
        public int RegularsServedToday { get; private set; }

        public int RegularVisits(string id) => Data.regularVisits.FirstOrDefault(e => e.id == id)?.value ?? 0;

        /// <summary>Maybe send a regular instead of a random customer (from day 2, once per day each, only if
        /// their favourite is on today's menu).</summary>
        public Regular PickRegular()
        {
            if (Data.day < 2 || Random.value > 0.3f) return null;
            var options = Regulars.Where(r => !regularsSeenToday.Contains(r.id) && (MenuToday.Contains(r.favorite) ||
                                              (MenuToday.Count == 0 && IsUnlocked(r.favorite)))).ToList();
            if (options.Count == 0) return null;
            var pick = options[Random.Range(0, options.Count)];
            regularsSeenToday.Add(pick.id);
            return pick;
        }

        /// <summary>Called when a regular pays: bonus tip + rep for remembering the usual, and the visit is counted.</summary>
        int RewardRegular(Customer c)
        {
            if (c.RegularId == null) return 0;
            var e = Data.regularVisits.FirstOrDefault(x => x.id == c.RegularId);
            if (e == null) Data.regularVisits.Add(e = new IntEntry { id = c.RegularId, value = 0 });
            e.value++;
            RegularsServedToday++;
            ChangeReputation(0.05f);
            return c.HidesOrder ? RegularBonus : 0;     // only when you served "the usual" from memory
        }

        // ---------------------------------------------------------------- Daily goal
        public GoalKind GoalKindToday { get; private set; }
        public string GoalDish { get; private set; }
        public int GoalTarget { get; private set; }
        public bool GoalRewarded { get; private set; }
        int goalDishServed;
        public int GoalReward => 100 + Data.day * 10;

        void PickDailyGoal()
        {
            PickDailyJobs();   // the three small jobs with stickers (GameManager.Jobs.cs)
            var rnd = new System.Random(Data.day * 7919 + 13);
            GoalRewarded = false;
            goalDishServed = 0;
            RegularsServedToday = 0;
            regularsSeenToday.Clear();
            var dishes = UnlockedRecipes.Select(r => r.id).ToList();
            GoalKindToday = (GoalKind)rnd.Next(0, 4);
            switch (GoalKindToday)
            {
                case GoalKind.ServeDish:
                    GoalDish = dishes[rnd.Next(dishes.Count)];
                    GoalTarget = 4 + rnd.Next(0, 3) + Mathf.Min(4, Data.day / 4);
                    break;
                case GoalKind.Earn: GoalTarget = (400 + Data.day * 40) / 50 * 50; break;
                case GoalKind.Customers: GoalTarget = 5 + Mathf.Min(8, Data.day / 2); break;
                default: GoalTarget = 3 + Mathf.Min(4, Data.day / 4); break;
            }
        }

        public int GoalProgress
        {
            get
            {
                switch (GoalKindToday)
                {
                    case GoalKind.ServeDish: return goalDishServed;
                    case GoalKind.Earn: return dayEarnings;
                    case GoalKind.Customers: return served;
                    default: return paymentsCorrect;
                }
            }
        }

        public bool GoalDone => GoalProgress >= GoalTarget;

        public string GoalText
        {
            get
            {
                switch (GoalKindToday)
                {
                    case GoalKind.ServeDish: return Lang.T("Magbenta ng ", "Sell ") + GoalTarget + " " + GameDatabase.DisplayName(GoalDish);
                    case GoalKind.Earn: return Lang.T("Kumita ng ", "Earn ") + GameDatabase.Peso(GoalTarget);
                    case GoalKind.Customers: return Lang.T("Magsilbi ng ", "Serve ") + GoalTarget + Lang.T(" customer", " customers");
                    default: return GoalTarget + Lang.T(" tamang sukli", " correct change");
                }
            }
        }

        void CountGoalServe(string id)
        {
            if (GoalKindToday == GoalKind.ServeDish && id == GoalDish) goalDishServed++;
        }

        /// <summary>At closing: pay the goal reward once, plus the little daily Cozy bonus from decorations.</summary>
        void SettleGoalAndCozy()
        {
            if (Data.Cozy > 0) ChangeReputation(0.01f * Data.Cozy);
            if (GoalDone && !GoalRewarded)
            {
                GoalRewarded = true;
                Data.money += GoalReward;
                ChangeReputation(0.1f);
            }
        }

        void DrawGoalPill(float w)
        {
            string prog = GoalKindToday == GoalKind.Earn ? GameDatabase.Peso(Mathf.Min(GoalProgress, GoalTarget)) + "/" + GameDatabase.Peso(GoalTarget)
                                                         : Mathf.Min(GoalProgress, GoalTarget) + "/" + GoalTarget;
            string text = GoalText + "  ·  " + prog;
            var st = UiKit.Label(18, GoalDone ? UiKit.DarkGreen : UiKit.Brown, TextAnchor.MiddleLeft, true);
            float tw = st.CalcSize(new GUIContent(text)).x + 64f, h = 36f;
            var r = new Rect(w / 2f - tw / 2f, M + TopH + 6f, tw, h);
            goalPillRect = r;   // the daily jobs pill sits next to it (GameManager.Jobs.cs)
            GUI.Box(r, GUIContent.none, UiKit.Slice(GoalDone ? new Color(0.88f, 0.97f, 0.84f) : UiKit.Card, 18f, 20));
            UiKit.DrawIcon(new Rect(r.x + 12f, r.y + 5f, 24f, 24f), GoalDone ? "check" : "star", GoalDone ? UiKit.DarkGreen : UiKit.Gold);
            GUI.Label(new Rect(r.x + 42f, r.y, r.width - 48f, h - 3f), text, st);
        }
    }
}
