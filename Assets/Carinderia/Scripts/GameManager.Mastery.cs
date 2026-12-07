using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Recipe mastery: every pot you cook yourself counts. Cook a dish often and it levels up:
    ///   Lv 1 Baguhan (beginner) - Lv 2 Sanay (5 pots) - Lv 3 Bihasa (15 pots) - Lv 4 Maestro (30 pots).
    /// Each level adds ₱5 to that dish's price (prices stay on 5s) and dresses up its tray on the counter:
    /// herbs on top at Lv 2, a bit of red (chili / tomato) at Lv 3, and a gold rim at Lv 4.
    /// The cooking mini-game already gives mastered dishes more time per step (CookingMiniGame).
    /// </summary>
    public partial class GameManager
    {
        public static readonly int[] MasteryAt = { 0, 5, 15, 30 };
        public const int MasteryPriceStep = 5;

        public int MasteryLevel(string recipeId)
        {
            int n = GetMastery(recipeId), lv = 1;
            for (int i = 1; i < MasteryAt.Length; i++) if (n >= MasteryAt[i]) lv = i + 1;
            return lv;
        }

        public static string MasteryTitle(int lv) => lv >= 4 ? Lang.T("Maestro", "Master") : lv == 3 ? Lang.T("Bihasa", "Skilled")
                                                   : lv == 2 ? Lang.T("Sanay", "Practiced") : Lang.T("Baguhan", "Beginner");

        /// <summary>Pots still to cook for the next level (0 at the top level).</summary>
        public int PotsToNextLevel(string recipeId)
        {
            int lv = MasteryLevel(recipeId);
            return lv >= MasteryAt.Length ? 0 : MasteryAt[lv] - GetMastery(recipeId);
        }

        /// <summary>"Lv 2 Sanay" (+ "3 pa" to the next level).</summary>
        public string MasteryText(string recipeId)
        {
            int lv = MasteryLevel(recipeId), left = PotsToNextLevel(recipeId);
            return "Lv " + lv + " " + MasteryTitle(lv) + (left > 0 ? Lang.T(" (" + left + " luto pa)", " (" + left + " more)") : "");
        }

        /// <summary>Pesos added to a dish's price for its mastery level.</summary>
        public int MasteryPriceBonus(string recipeId) => (MasteryLevel(recipeId) - 1) * MasteryPriceStep;

        /// <summary>Called after the player finishes cooking a pot (the count has already gone up).</summary>
        void OnMasteryCooked(RecipeDef r, int levelBefore)
        {
            int lv = MasteryLevel(r.id);
            ApplyPlating(r.id);
            if (lv <= levelBefore) return;
            Sfx.Play("unlock");
            if (Trays.TryGetValue(r.id, out var t) && t != null)
                FloatText(t.transform.position + Vector3.up * 1.0f, "Lv " + lv + "!", UiKit.Gold, "star");
            Toast(Lang.T(r.name + " Lv " + lv + " - " + MasteryTitle(lv) + "! +₱" + MasteryPriceStep + " sa presyo, at mas magandang plating.",
                         r.name + " Lv " + lv + " - " + MasteryTitle(lv) + "! +₱" + MasteryPriceStep + " on the price, and nicer plating."));
            if (lv >= 4) AddMemory("master");   // scrapbook (GameManager.Scrapbook.cs)
        }

        /// <summary>Dress every tray for its dish's level (on load and after cooking).</summary>
        public void ApplyPlating()
        {
            foreach (var kv in Trays) if (kv.Value != null) kv.Value.SetPlating(MasteryLevel(kv.Key));
        }

        void ApplyPlating(string recipeId)
        {
            if (Trays.TryGetValue(recipeId, out var t) && t != null) t.SetPlating(MasteryLevel(recipeId));
        }
    }
}
