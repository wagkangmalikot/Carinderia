using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// "Mga gawain": three small, kid-friendly jobs every day (serve customers, cook a 3-star dish, wipe tables,
    /// give the right change, serve a suki...). Each finished job gives a sticker; all three give a bonus sticker.
    /// Stickers are kept in the sticker album (phone app "Stickers"). The jobs sit behind a button on the left
    /// ("Gawain 1/3"); tap it to see the list.
    /// </summary>
    public partial class GameManager
    {
        public enum JobKind { Serve, ThreeStar, WipeTable, RightChange, Suki, Earn }

        public class DailyJob
        {
            public JobKind kind;
            public int target, progress;
            public bool done;
        }

        public readonly List<DailyJob> JobsToday = new List<DailyJob>();
        bool jobsOpen, jobsBonusGiven;

        /// <summary>The 12 stickers (an icon and a colour each). Data.stickers counts how many of each you have.</summary>
        public static readonly (string icon, Color color, string fil, string en)[] Stickers =
        {
            ("star", new Color(1f, 0.79f, 0.24f), "Bituin", "Star"),
            ("heart", new Color(0.91f, 0.44f, 0.63f), "Puso", "Heart"),
            ("pot", new Color(0.91f, 0.35f, 0.29f), "Kaldero", "Pot"),
            ("yum", new Color(1f, 0.65f, 0.17f), "Sarap!", "Yum!"),
            ("coin", new Color(0.85f, 0.63f, 0.29f), "Barya", "Coin"),
            ("truck", new Color(0.31f, 0.64f, 0.89f), "Trak", "Truck"),
            ("broom", new Color(0.24f, 0.76f, 0.71f), "Walis", "Broom"),
            ("table", new Color(0.48f, 0.29f, 0.16f), "Mesa", "Table"),
            ("store", new Color(0.42f, 0.76f, 0.29f), "Tindahan", "Store"),
            ("basket", new Color(0.61f, 0.48f, 0.89f), "Bayong", "Basket"),
            ("clock", new Color(0.36f, 0.45f, 0.7f), "Orasan", "Clock"),
            ("staff", new Color(0.95f, 0.55f, 0.35f), "Barkada", "Friends"),
        };

        void PickDailyJobs()
        {
            JobsToday.Clear();
            jobsOpen = false;
            jobsBonusGiven = false;
            if (Data == null) return;
            var rnd = new System.Random(Data.day * 4337 + 7);
            var kinds = new List<JobKind> { JobKind.Serve, JobKind.ThreeStar, JobKind.RightChange, JobKind.Earn };
            if (Builder != null && Builder.Seats.Count > 0) kinds.Add(JobKind.WipeTable);
            if (Data.day >= 2) kinds.Add(JobKind.Suki);
            int extra = Mathf.Min(4, Data.day / 5);   // a little harder as the days go by
            for (int i = 0; i < 3 && kinds.Count > 0; i++)
            {
                var k = kinds[rnd.Next(kinds.Count)];
                kinds.Remove(k);
                int t;
                switch (k)
                {
                    case JobKind.Serve: t = 5 + extra * 2; break;
                    case JobKind.ThreeStar: t = 1 + extra / 2; break;
                    case JobKind.WipeTable: t = 2 + extra / 2; break;
                    case JobKind.RightChange: t = 3 + extra; break;
                    case JobKind.Suki: t = 1; break;
                    default: t = 300 + extra * 150; break;   // earn (pesos)
                }
                JobsToday.Add(new DailyJob { kind = k, target = t });
            }
        }

        static string JobText(DailyJob j)
        {
            switch (j.kind)
            {
                case JobKind.Serve: return Lang.T("Magsilbi ng " + j.target + " customer", "Serve " + j.target + " customers");
                case JobKind.ThreeStar: return Lang.T("Magluto ng " + j.target + " ulam na 3 bituin", "Cook " + j.target + " dish" + (j.target > 1 ? "es" : "") + " with 3 stars");
                case JobKind.WipeTable: return Lang.T("Punasan ang " + j.target + " mesa", "Wipe " + j.target + " tables");
                case JobKind.RightChange: return Lang.T("Tamang sukli " + j.target + " beses", "Right change " + j.target + " times");
                case JobKind.Suki: return Lang.T("Pagsilbihan ang isang suki", "Serve a regular (suki)");
                default: return Lang.T("Kumita ng " + GameDatabase.Peso(j.target), "Earn " + GameDatabase.Peso(j.target));
            }
        }

        static string JobIcon(JobKind k)
        {
            switch (k)
            {
                case JobKind.Serve: return "basket";
                case JobKind.ThreeStar: return "star";
                case JobKind.WipeTable: return "broom";
                case JobKind.RightChange: return "coin";
                case JobKind.Suki: return "heart";
                default: return "coin";
            }
        }

        /// <summary>Counts something you did toward today's jobs.</summary>
        public void JobProgress(JobKind kind, int amount = 1)
        {
            if (CurrentPhase != Phase.Service && CurrentPhase != Phase.Prep) return;
            foreach (var j in JobsToday)
            {
                if (j.kind != kind || j.done) continue;
                j.progress += amount;
                if (j.progress < j.target) continue;
                j.done = true;
                int s = GiveSticker();
                Sfx.Play("unlock");
                Toast(Lang.T("Tapos ang gawain: " + JobText(j) + "! Bagong sticker: " + Stickers[s].fil,
                             "Job done: " + JobText(j) + "! New sticker: " + Stickers[s].en));
            }
            if (!jobsBonusGiven && JobsToday.Count > 0 && JobsToday.TrueForAll(x => x.done))
            {
                jobsBonusGiven = true;
                int s = GiveSticker();
                Data.money += 50;
                Toast(Lang.T("Lahat ng gawain, tapos! Bonus sticker (" + Stickers[s].fil + ") at ₱50!",
                             "All jobs done! Bonus sticker (" + Stickers[s].en + ") and ₱50!"));
            }
        }

        int GiveSticker()
        {
            while (Data.stickers.Count < Stickers.Length) Data.stickers.Add(0);
            // a sticker you don't have yet, if there are any left
            var missing = new List<int>();
            for (int i = 0; i < Stickers.Length; i++) if (Data.stickers[i] == 0) missing.Add(i);
            int s = missing.Count > 0 ? missing[Random.Range(0, missing.Count)] : Random.Range(0, Stickers.Length);
            Data.stickers[s]++;
            return s;
        }

        int JobsDone { get { int n = 0; foreach (var j in JobsToday) if (j.done) n++; return n; } }

        Rect goalPillRect;
        Rect JobsButtonRect => new Rect(goalPillRect.xMax + 10f, goalPillRect.y, 150f, Mathf.Max(36f, goalPillRect.height));
        Rect JobsCardRect
        {
            get
            {
                var b = JobsButtonRect;
                float cw = 440f, x = Mathf.Clamp(b.center.x - cw / 2f, M, VWNow - M - cw);
                return new Rect(x, b.yMax + 8f, cw, 24f + JobsToday.Count * 62f + 16f);
            }
        }

        /// <summary>The "Gawain 1/3" button on the left and, when open, the list.</summary>
        void DrawJobs()
        {
            if (JobsToday.Count == 0 || TutorialActive) return;
            bool all = JobsDone == JobsToday.Count;
            var jb = JobsButtonRect;
            if (GUI.Button(jb, GUIContent.none, GUIStyle.none)) { jobsOpen = !jobsOpen; Sfx.Play("tap"); }
            GUI.Box(jb, GUIContent.none, UiKit.Slice(all ? new Color(0.88f, 0.97f, 0.84f) : UiKit.Card, 18f, 20, jobsOpen ? UiKit.Orange : UiKit.CardEdge, 2f));
            UiKit.DrawIcon(new Rect(jb.x + 10f, jb.y + 6f, 24f, 24f), all ? "check" : "heart", all ? UiKit.DarkGreen : UiKit.Pink);
            GUI.Label(new Rect(jb.x + 38f, jb.y, jb.width - 42f, jb.height - 3f), Lang.T("Gawain ", "Jobs ") + JobsDone + "/" + JobsToday.Count,
                      UiKit.Label(18, all ? UiKit.DarkGreen : UiKit.Brown, TextAnchor.MiddleLeft, true));
            if (!jobsOpen) return;
            var r = JobsCardRect;
            GUI.Box(r, GUIContent.none, UiKit.Slice(UiKit.Card, 18f, 20, UiKit.CardEdge, 3f));
            GUI.Label(new Rect(r.x + 16f, r.y + 6f, r.width - 32f, 26f), Lang.T("Mga gawain ngayon (may sticker!)", "Today's jobs (win stickers!)"),
                      UiKit.Label(18, UiKit.Brown, TextAnchor.MiddleLeft, true));
            float y = r.y + 36f;
            foreach (var j in JobsToday)
            {
                var row = new Rect(r.x + 12f, y, r.width - 24f, 54f);
                GUI.Box(row, GUIContent.none, UiKit.Slice(j.done ? new Color(0.88f, 0.97f, 0.84f) : UiKit.Paper, 14f, 14));
                UiKit.DrawIcon(new Rect(row.x + 10f, row.y + 11f, 32f, 32f), j.done ? "check" : JobIcon(j.kind), j.done ? UiKit.DarkGreen : UiKit.Gold);
                GUI.Label(new Rect(row.x + 50f, row.y, row.width - 140f, row.height), JobText(j), UiKit.Label(18, UiKit.Brown, TextAnchor.MiddleLeft));
                string prog = j.kind == JobKind.Earn ? GameDatabase.Peso(Mathf.Min(j.progress, j.target)) : Mathf.Min(j.progress, j.target) + "/" + j.target;
                GUI.Label(new Rect(row.xMax - 96f, row.y, 86f, row.height), prog, UiKit.Label(18, j.done ? UiKit.DarkGreen : UiKit.Muted, TextAnchor.MiddleRight, true));
                y += 62f;
            }
        }

        bool TapOnJobs(Vector2 gui) => JobsToday.Count > 0 && !TutorialActive && !CleanupBannerUp && (JobsButtonRect.Contains(gui) || (jobsOpen && JobsCardRect.Contains(gui)));

        /// <summary>Phone app "Stickers": the album.</summary>
        void DrawStickerApp(Rect a)
        {
            while (Data.stickers.Count < Stickers.Length) Data.stickers.Add(0);
            int have = 0;
            foreach (var n in Data.stickers) if (n > 0) have++;
            GUI.Label(new Rect(a.x, a.y, a.width, 34f), Lang.T("Sticker album  ·  " + have + "/" + Stickers.Length, "Sticker album  ·  " + have + "/" + Stickers.Length),
                      UiKit.Label(22, UiKit.Brown, TextAnchor.MiddleCenter, true));
            const int cols = 4;
            float gap = 14f, tw = (a.width - gap * (cols - 1)) / cols, th = Mathf.Min(tw, (a.height - 50f - gap * 2f) / 3f);
            for (int i = 0; i < Stickers.Length; i++)
            {
                var (icon, color, fil, en) = Stickers[i];
                var tr = new Rect(a.x + (i % cols) * (tw + gap), a.y + 46f + (i / cols) * (th + gap), tw, th);
                bool got = Data.stickers[i] > 0;
                GUI.Box(tr, GUIContent.none, UiKit.Slice(got ? color : new Color(0.85f, 0.8f, 0.72f), 22f, 22, Color.white, got ? 5f : 0f));
                float s = Mathf.Min(tr.width, tr.height) * 0.45f;
                UiKit.DrawIcon(new Rect(tr.center.x - s / 2f, tr.y + 10f, s, s), icon, got ? Color.white : new Color(1f, 1f, 1f, 0.35f));
                GUI.Label(new Rect(tr.x, tr.yMax - 34f, tr.width, 28f), got ? Lang.T(fil, en) : "?", UiKit.Label(17, Color.white, TextAnchor.MiddleCenter, true));
                if (Data.stickers[i] > 1)
                    GUI.Box(new Rect(tr.xMax - 46f, tr.y + 4f, 42f, 26f), "x" + Data.stickers[i], UiKit.Button(UiKit.Red, 14));
            }
            if (have == 0)
                GUI.Label(new Rect(a.x, a.yMax - 40f, a.width, 34f), Lang.T("Tapusin ang mga gawain para makakuha ng sticker!", "Finish the daily jobs to get stickers!"),
                          UiKit.Label(17, UiKit.Muted, TextAnchor.MiddleCenter));
        }
    }
}
