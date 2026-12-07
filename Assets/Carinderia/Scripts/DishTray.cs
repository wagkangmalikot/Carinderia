using UnityEngine;

namespace Carinderia
{
    /// <summary>Display tray of one ulam on the counter. Tap to select that dish for serving.</summary>
    public class DishTray : MonoBehaviour
    {
        /// <summary>Distance to the next item on the counter (set by StallBuilder): the counter close-up's name tag is
        /// sized to fit that gap, so tags sit in one row without overlapping.</summary>
        public float counterSpan = 1.1f;
        public bool counterTagAbove;   // back tier of the counter: its tag sits above it
        public RecipeDef Recipe { get; private set; }
        public int Servings { get; private set; }
        public float AvgStars { get; private set; }
        /// <summary>1 = just cooked, 0 = cold (served a star lower). Cools during service; the steamer slows it.</summary>
        public float Heat { get; set; }

        public float labelHeight = 0.7f;
        public float labelWidth = 140f;
        Transform food;
        GameObject emptyVisual;
        bool scaleFood;
        const int VisualMax = 12;

        /// <param name="foodVisual">Shown when there are servings.</param>
        /// <param name="emptyTray">Optional: shown when the tray is empty (model version).</param>
        /// <param name="scaleByServings">Gray box: squash the food block as servings run out.</param>
        public void Init(RecipeDef r, Transform foodVisual, GameObject emptyTray = null, bool scaleByServings = true)
        {
            Recipe = r;
            food = foodVisual;
            emptyVisual = emptyTray;
            scaleFood = scaleByServings;
            var tap = gameObject.AddComponent<Tappable>();
            tap.onTap = OnTapped;
            UpdateVisual();
        }

        void OnTapped()
        {
            var gm = GameManager.Instance;
            if (Servings <= 0) { gm.Toast(Lang.T("Walang " + Recipe.name + ". Magluto muna sa kalan.", "No " + Recipe.name + " yet. Cook some on a stove first.")); return; }
            gm.Select(Recipe.id);
        }

        public void Add(int n, int stars)
        {
            if (n <= 0) return;
            AvgStars = (AvgStars * Servings + stars * n) / (Servings + n);
            Heat = (Heat * Servings + 1f * n) / (Servings + n);   // a fresh batch warms the tray
            Servings += n;
            UpdateVisual();
            Juice.Pop(this, 0.18f);
        }

        public bool Take(out float stars)
        {
            stars = AvgStars;
            if (Servings <= 0) return false;
            Servings--;
            UpdateVisual();
            return true;
        }

        public void Clear()
        {
            Servings = 0;
            AvgStars = 0f;
            Heat = 0f;
            UpdateVisual();
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || Servings <= 0 || Heat <= 0f || gm.CurrentPhase != Phase.Service) return;
            Heat = Mathf.Max(0f, Heat - Time.deltaTime / gm.HotSeconds);
        }

        public bool IsCold => GameManager.RealisticProgress && Servings > 0 && Heat <= 0f;

        void UpdateVisual()
        {
            if (emptyVisual != null) emptyVisual.SetActive(Servings <= 0);
            if (food == null) return;
            food.gameObject.SetActive(Servings > 0);
            if (!scaleFood) return;
            float fill = Mathf.Clamp01(Servings / (float)VisualMax);
            var s = food.localScale;
            food.localScale = new Vector3(s.x, Mathf.Lerp(0.15f, 1f, fill), s.z);
        }

        public void DrawLabel(bool selected)
        {
            if (GameManager.Instance == null || Recipe == null) return;
            string stars = Servings > 0 ? "  " + new string('*', Mathf.Clamp(Mathf.RoundToInt(AvgStars), 1, 3)) : "";
            // Counter close-up (vendor's view): labels go on the counter front, under the food,
            // so they never cover the customers' faces.
            var rig = GameManager.Instance.Rig;
            if (GameManager.Instance.CompactLabels)
            {
                // Just the servings left; red when the tray is empty.
                GameManager.Instance.WorldChip(transform.position + Vector3.up * 0.35f, null, Servings.ToString(),
                    Servings > 0 ? (selected ? UiKit.Yellow : UiKit.Card) : UiKit.Red);
                return;
            }
            if (rig != null && rig.FacingCustomers)   // counter close-up: a compact tag on the counter front, one row
            {
                GameManager.Instance.CounterTag(transform.position + (counterTagAbove ? Vector3.up * 0.5f : Vector3.down * 0.45f), Recipe.ShortName, Servings.ToString(),
                                                counterSpan, selected, Servings <= 0, counterTagAbove, GetComponent<Tappable>(), IsCold, GameManager.UlamTagAccent);
                return;
            }
            Vector3 anchor = transform.position + Vector3.up * labelHeight;
            GameManager.Instance.WorldLabel(anchor,
                Recipe.name + "\n" + Servings + Lang.T(" serving", (Servings == 1 ? " serving" : " servings")) + stars,
                labelWidth, selected);
        }
    }
}
