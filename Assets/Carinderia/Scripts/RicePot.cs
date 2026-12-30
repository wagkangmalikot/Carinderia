using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Kaldero ng kanin. Tap when empty to magsaing (uses 1 kilo bigas = 8 tasa).
    /// Cooked rice goes straight to the rice tray on the counter (Cups), leaving the pot empty so you can cook a
    /// reserve. Rice cooked while the tray still has rice stays in the pot as a reserve (Reserve) and refills the
    /// tray by itself when the tray runs out (or tap the pot to move it now).
    /// A hired rice cook (staff) keeps it going: starts another kilo when it runs low (if you have bigas).
    /// </summary>
    public class RicePot : MonoBehaviour
    {
        public const float CookTime = 3f;
        /// <summary>Realistic: a kilo takes a while to saing, so start it early (before you run out).</summary>
        public const float CookTimeRealistic = 10f;
        public static float CookSeconds => GameManager.RealisticProgress ? CookTimeRealistic : CookTime;
        /// <summary>Rice on the display cools down (1 = just cooked). Rice kept in the pot stays warm.</summary>
        public float Heat { get; set; }
        public bool IsCold => GameManager.RealisticProgress && Cups > 0 && Heat <= 0f;
        public float labelHeight = 1.4f;
        /// <summary>Cups on the counter's rice tray, ready to serve.</summary>
        public int Cups { get; private set; }
        /// <summary>Cooked cups still in the pot, waiting to refill the tray.</summary>
        public int Reserve { get; private set; }
        public int TotalCups => Cups + Reserve;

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

            if (gm.CurrentPhase == Phase.Service && Cups > 0 && Heat > 0f)
                Heat = Mathf.Max(0f, Heat - Time.deltaTime / (gm.HotSeconds * 1.5f));
            if (cooking)
            {
                timer -= Time.deltaTime;
                if (timer <= 0f)
                {
                    cooking = false;
                    if (Cups == 0)
                    {
                        Cups = GameDatabase.RiceCupsPerKilo;
                        Heat = 1f;
                        gm.Toast(Lang.T("Luto na ang kanin! Nasa display na (+" + GameDatabase.RiceCupsPerKilo + " tasa). Pwede ka nang magsaing ulit.",
                                        "Rice is cooked and on the display (+" + GameDatabase.RiceCupsPerKilo + " cups). The pot is free for more."));
                    }
                    else
                    {
                        Reserve += GameDatabase.RiceCupsPerKilo;
                        gm.Toast(Lang.T("Luto na ang reserbang kanin (" + Reserve + " tasa). Ilalagay sa display pag naubos.",
                                        "Reserve rice is ready (" + Reserve + " cups). It refills the display when that runs out."));
                    }
                }
            }
            UpdateVisual();
        }

        void OnTapped()
        {
            var gm = GameManager.Instance;
            if (cooking) { gm.Toast(Lang.T("Nagsasaing pa... ", "Rice still cooking... ") + Mathf.CeilToInt(timer) + "s"); return; }
            if (Reserve > 0)   // move the reserve to the counter now
            {
                Cups += Reserve;
                Heat = 1f;
                gm.Toast(Lang.T("Inilagay ang " + Reserve + " tasa sa display.", "Moved " + Reserve + " cups to the display."));
                Reserve = 0;
                Sfx.Play("tap");
                return;
            }
            if (gm.GetPantry(GameDatabase.RiceIngredientId) <= 0)
            {
                if (Cups > 0)
                {   // nothing to cook: at least pick up rice for serving, and say why it isn't cooking
                    gm.Select(GameDatabase.RiceId);
                    gm.Toast(Lang.T("Wala nang bigas na isasaing! " + Cups + " tasa na lang - umorder na.",
                                    "No more rice to cook! Only " + Cups + " cups left - order some."));
                }
                else gm.ShowNoRice();
                return;
            }
            System.Action cook = () =>
            {
                if (cooking || gm.GetPantry(GameDatabase.RiceIngredientId) <= 0) return;
                StartCooking();
                gm.Toast(Cups > 0 ? Lang.T("Nagsaing ng reserbang 1 kilo...", "Cooking 1 kilo of reserve rice...")
                                  : Lang.T("Nagsaing ng 1 kilo...", "Cooking 1 kilo of rice..."));
            };
            if (gm.PlayerWashRice(cook)) return;   // realistic: wash the bigas and measure the water first
            cook();
        }

        public const int StaffCookAtCups = 6;

        /// <summary>For the rice cook staff: the counter is down to 6 cups or less, not cooking, and there is bigas.</summary>
        public bool StaffShouldCook
        {
            get
            {
                var gm = GameManager.Instance;
                return gm != null && !cooking && Reserve == 0 && Cups <= StaffCookAtCups && gm.GetPantry(GameDatabase.RiceIngredientId) > 0
                       && (gm.CurrentPhase == Phase.Prep || gm.CurrentPhase == Phase.Service);
            }
        }

        public bool IsCooking => cooking;
        /// <summary>Seconds until the pot is done (0 when not cooking).</summary>
        public int SecondsLeft => cooking ? Mathf.Max(1, Mathf.CeilToInt(timer)) : 0;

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
            timer = CookSeconds;
        }

        public bool TakeCup()
        {
            if (Cups <= 0 && Reserve > 0) { Cups = Reserve; Reserve = 0; Heat = 1f; }
            if (Cups <= 0) return false;
            Cups--;
            if (Cups == 0 && Reserve > 0)   // tray empty: the reserve in the pot refills it
            {
                Cups = Reserve;
                Heat = 1f;
                Reserve = 0;
                GameManager.Instance.Toast(Lang.T("Nilagay ang reserbang kanin sa display.", "Reserve rice moved to the display."));
            }
            UpdateVisual();
            return true;
        }

        public void ResetPot()
        {
            Heat = 0f;
            Cups = 0;
            Reserve = 0;
            cooking = false;
            UpdateVisual();
        }

        void UpdateVisual()
        {
            if (lid != null) lid.SetActive(cooking); // lid on while cooking
            if (contents == null) return;
            contents.gameObject.SetActive(Reserve > 0 || cooking);   // served rice lives on the counter tray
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
                else gm.WorldChip(at, "pot", Reserve > 0 ? "+" + Reserve : null, Reserve > 0 ? UiKit.Card : UiKit.Gray);
                return;
            }
            bool noBigas = gm.GetPantry(GameDatabase.RiceIngredientId) <= 0;
            string text = !cooking && Reserve == 0 && noBigas ? Lang.T("Kaldero ng kanin\n(wala nang bigas)", "Rice pot\n(no rice to cook)")
                        : cooking ? Lang.T("Nagsasaing\n", "Cooking rice\n") + Mathf.CeilToInt(timer) + "s"
                        : Reserve > 0 ? Lang.T("Reserba\n" + Reserve + " tasa", "Reserve\n" + Reserve + " cups")
                        : Cups > 0 ? Lang.T("Kaldero ng kanin\n(tap: reserba)", "Rice pot\n(tap: cook reserve)")
                        : Lang.T("Kaldero ng kanin\n(tap: magsaing)", "Rice pot\n(tap to cook rice)");
            gm.WorldLabel(transform.position + Vector3.up * labelHeight, text, 140f, false);
        }
    }
}
