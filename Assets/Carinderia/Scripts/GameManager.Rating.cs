using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// What your star rating means. Four levels, each with its own colour and name on the top bar, its own crowd and
    /// tips, and customers who say what they heard about you.
    ///   below 2.0  Matumal (Quiet)   fewer customers, half tips
    ///   2.0 - 3.4  Sakto   (Okay)    normal
    ///   3.5 - 4.4  Patok   (Popular) more customers, +25% tips
    ///   4.5 and up Sikat   (Famous)  many more customers, +50% tips
    /// </summary>
    public partial class GameManager
    {
        public enum RatingTier { Quiet, Okay, Popular, Famous }

        public static RatingTier TierOf(float stars) =>
            stars < 1.95f ? RatingTier.Quiet : stars < 3.45f ? RatingTier.Okay : stars < 4.45f ? RatingTier.Popular : RatingTier.Famous;   // matches the 1-decimal number shown

        public RatingTier Rating => TierOf(Data.reputation);

        public static string TierName(RatingTier t) =>
            t == RatingTier.Quiet ? Lang.T("Matumal", "Quiet") : t == RatingTier.Okay ? Lang.T("Sakto", "Okay")
            : t == RatingTier.Popular ? Lang.T("Patok", "Popular") : Lang.T("Sikat", "Famous");

        public static Color TierColor(RatingTier t) =>
            t == RatingTier.Quiet ? UiKit.Red : t == RatingTier.Okay ? UiKit.Orange : t == RatingTier.Popular ? UiKit.DarkGreen : UiKit.Purple;

        /// <summary>Multiplier on the wait between customers.</summary>
        public float RatingGap => TutorialActive ? 1f
            : Rating == RatingTier.Quiet ? 1.5f : Rating == RatingTier.Okay ? 1f : Rating == RatingTier.Popular ? 0.85f : 0.7f;

        float RatingTipMul => Rating == RatingTier.Quiet ? 0.5f : Rating == RatingTier.Okay ? 1f : Rating == RatingTier.Popular ? 1.25f : 1.5f;

        int RatedTip(int tip) => tip <= 0 ? tip : Mathf.Max(1, Mathf.RoundToInt(tip * RatingTipMul));

        /// <summary>Now and then an arriving customer says what they've heard (nothing at the normal level).</summary>
        public string RatingLine()
        {
            if (TutorialActive || Rating == RatingTier.Okay || Random.value > 0.35f) return null;
            return Rating == RatingTier.Quiet ? Lang.T("Sana masarap na ngayon...", "I hope it's better today...")
                 : Rating == RatingTier.Popular ? Lang.T("Masarap daw dito!", "I heard the food's good!")
                 : Lang.T("Sikat na sikat kayo!", "You're famous around here!");
        }

        float ratingChangedAt = -10f;
        bool ratingWentUp;

        void RatingChanged(float before)
        {
            float now = Data.reputation;
            if (Mathf.Approximately(before, now)) return;
            ratingWentUp = now > before;
            ratingChangedAt = Time.unscaledTime;
            RatingTier was = TierOf(before), tier = TierOf(now);
            if (was == tier || TutorialActive) return;
            bool up = tier > was;
            Sfx.Play(up ? "fiesta" : "wrong", 0.7f);
            string effect = tier == RatingTier.Quiet ? Lang.T("Kaunti ang customer at kalahati ang tip.", "Fewer customers and half tips.")
                          : tier == RatingTier.Okay ? Lang.T("Normal ang dami ng customer at tip.", "Normal crowd and tips.")
                          : tier == RatingTier.Popular ? Lang.T("Mas maraming customer, +25% tip.", "More customers, +25% tips.")
                          : Lang.T("Dagsa ang customer, +50% tip!", "Big crowds, +50% tips!");
            Toast((up ? Lang.T("Umangat ka! ", "Moved up! ") : Lang.T("Bumaba ang rating. ", "Rating dropped. ")) + TierName(tier) + ": " + effect);
        }

        // ---- top bar -----------------------------------------------------------------------------
        string RatingText => Data.reputation.ToString("0.0") + "  " + TierName(Rating);

        float RatingPillWidth => UiKit.Label(22, Color.white, TextAnchor.MiddleLeft, true).CalcSize(new GUIContent(RatingText)).x + 100f;

        /// <summary>The rating in its level's colour; an arrow shows for a moment when it goes up or down.</summary>
        void DrawRatingPill(Rect r)
        {
            GUI.Box(r, GUIContent.none, UiKit.Slice(TierColor(Rating), 20f, 20, Color.white, 3f));
            float s = r.height - 18f;
            UiKit.DrawIcon(new Rect(r.x + 10f, r.y + 9f, s, s), "star", UiKit.Yellow);
            GUI.Label(new Rect(r.x + 18f + s, r.y, r.width - s - 22f, r.height), RatingText, UiKit.Label(22, Color.white, TextAnchor.MiddleLeft, true));
            if (Time.unscaledTime - ratingChangedAt < 1.5f)
                GUI.Label(new Rect(r.xMax - 40f, r.y, 32f, r.height), ratingWentUp ? "+" : "-",
                          UiKit.Label(32, ratingWentUp ? UiKit.Yellow : Color.white, TextAnchor.MiddleCenter, true));
        }
    }
}
