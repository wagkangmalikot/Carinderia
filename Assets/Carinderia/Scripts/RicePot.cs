using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Kaldero ng kanin. Tap when empty to magsaing (uses 1 kilo bigas = 8 tasa).
    /// Tap when it has rice to select "Kanin" for serving.
    /// A hired rice cook (staff) keeps it going: starts another kilo when it runs low (if you have bigas).
    /// </summary>
    public class RicePot : MonoBehaviour
    {
        public const float CookTime = 5f;
        public float labelHeight = 1.4f;
        public int Cups { get; private set; }

        bool cooking;
        float timer;
        Renderer contents;
        GameObject lid;

        public void Init(Renderer riceContents, GameObject potLid = null)
        {
            contents = riceContents;
            lid = potLid;
            var tap = gameObject.AddComponent<Tappable>();
            tap.onTap = OnTapped;
            UpdateVisual();
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || (gm.CurrentPhase != Phase.Prep && gm.CurrentPhase != Phase.Service)) return;

            if (cooking)
            {
                timer -= Time.deltaTime;
                if (timer <= 0f)
                {
                    cooking = false;
                    Cups += GameDatabase.RiceCupsPerKilo;
                    gm.Toast(Lang.T("Luto na ang kanin! (+" + GameDatabase.RiceCupsPerKilo + " tasa)", "Rice is cooked! (+" + GameDatabase.RiceCupsPerKilo + " cups)"));
                }
            }
            UpdateVisual();
        }

        void OnTapped()
        {
            var gm = GameManager.Instance;
            if (Cups > 0) { gm.Select(GameDatabase.RiceId); return; }
            if (cooking) { gm.Toast(Lang.T("Nagsasaing pa... ", "Rice still cooking... ") + Mathf.CeilToInt(timer) + "s"); return; }
            if (gm.GetPantry(GameDatabase.RiceIngredientId) <= 0) { gm.Toast(Lang.T("Walang bigas! Bumili sa palengke.", "No rice! Buy some at the market.")); return; }
            StartCooking();
            gm.Toast(Lang.T("Nagsaing ng 1 kilo...", "Cooking 1 kilo of rice..."));
        }

        /// <summary>For the rice cook staff: pot is low (2 cups or less), not cooking, and there is bigas.</summary>
        public bool StaffShouldCook
        {
            get
            {
                var gm = GameManager.Instance;
                return gm != null && !cooking && Cups <= 2 && gm.GetPantry(GameDatabase.RiceIngredientId) > 0
                       && (gm.CurrentPhase == Phase.Prep || gm.CurrentPhase == Phase.Service);
            }
        }

        public bool IsCooking => cooking;

        public bool TryStartCooking()
        {
            if (!StaffShouldCook) return false;
            StartCooking();
            GameManager.Instance.Toast(Lang.T("Nagsaing ang tagasaing ng 1 kilo.", "Your rice cook started 1 kilo of rice."));
            return true;
        }

        void StartCooking()
        {
            GameManager.Instance.AddPantry(GameDatabase.RiceIngredientId, -1);
            cooking = true;
            timer = CookTime;
        }

        public bool TakeCup()
        {
            if (Cups <= 0) return false;
            Cups--;
            UpdateVisual();
            return true;
        }

        public void ResetPot()
        {
            Cups = 0;
            cooking = false;
            UpdateVisual();
        }

        void UpdateVisual()
        {
            if (lid != null) lid.SetActive(cooking); // lid on while cooking
            if (contents == null) return;
            contents.gameObject.SetActive(Cups > 0 || cooking);
            contents.material.color = cooking ? new Color(0.85f, 0.85f, 0.75f) : Color.white;
        }

        public void DrawLabel()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            if (gm.CompactLabels)
            {
                Vector3 at = transform.position + Vector3.up * Mathf.Min(labelHeight, 0.65f);   // level with the stove chips
                if (cooking) gm.WorldChip(at, "clock", Mathf.CeilToInt(timer) + "s", UiKit.Orange);
                else gm.WorldChip(at, "pot", Cups > 0 ? Cups.ToString() : null, Cups > 0 ? UiKit.Card : UiKit.Gray);
                return;
            }
            string text = cooking ? Lang.T("Nagsasaing\n", "Cooking rice\n") + Mathf.CeilToInt(timer) + "s"
                        : Cups > 0 ? Lang.T("Kanin\n" + Cups + " tasa", "Rice\n" + Cups + " cups")
                        : Lang.T("Kaldero ng kanin\n(tap: magsaing)", "Rice pot\n(tap to cook rice)");
            gm.WorldLabel(transform.position + Vector3.up * labelHeight, text, 140f, gm.SelectedItem == GameDatabase.RiceId);
        }
    }
}
