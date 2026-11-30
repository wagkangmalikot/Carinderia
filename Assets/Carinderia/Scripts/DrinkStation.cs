using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Drinks on the counter, next to the rice: a red crate of softdrinks (left) and a jug of sago't gulaman (right).
    /// Each half is its own tap target: tap one to pick up that drink, then tap the customer. Stock lives in the
    /// pantry (bought by the case in Order), so the bottles / jug empty out when you run out.
    /// </summary>
    public class DrinkStation : MonoBehaviour
    {
        /// <summary>Counter close-up: labels on a full counter alternate between two rows (set by StallBuilder).</summary>
        public int counterRow;
        public float labelHeight = 0.35f;
        GameObject sodaFull, gulamanFull;
        Transform soda, gulaman;

        public void Init(Transform sodaSpot, GameObject sodaContents, Transform gulamanSpot, GameObject gulamanContents)
        {
            soda = sodaSpot; gulaman = gulamanSpot;
            sodaFull = sodaContents; gulamanFull = gulamanContents;
            sodaSpot.gameObject.AddComponent<Tappable>().onTap = () => Pick(GameDatabase.SoftdrinksId);
            gulamanSpot.gameObject.AddComponent<Tappable>().onTap = () => Pick(GameDatabase.GulamanId);
            UpdateVisual();
        }

        void Pick(string id)
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            if (gm.GetPantry(id) > 0) { gm.Select(id); return; }
            Sfx.Play("wrong");
            gm.Toast(Lang.T("Ubos na ang " + GameDatabase.DisplayName(id) + "! Bumili sa \"Umorder\".",
                            "No " + GameDatabase.DisplayName(id) + " left! Buy a case with \"Order\"."));
        }

        void Update() => UpdateVisual();

        void UpdateVisual()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            bool s = gm.GetPantry(GameDatabase.SoftdrinksId) > 0, g = gm.GetPantry(GameDatabase.GulamanId) > 0;
            if (sodaFull != null && sodaFull.activeSelf != s) sodaFull.SetActive(s);
            if (gulamanFull != null && gulamanFull.activeSelf != g) gulamanFull.SetActive(g);
        }

        /// <summary>One label for both drinks, centred on the station (two side-by-side labels overlap the rice's).</summary>
        public void DrawLabel()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            int soda = gm.GetPantry(GameDatabase.SoftdrinksId), gul = gm.GetPantry(GameDatabase.GulamanId);
            bool sel = gm.SelectedItem == GameDatabase.SoftdrinksId || gm.SelectedItem == GameDatabase.GulamanId;
            if (gm.CompactLabels)
            {
                gm.WorldChip(transform.position + Vector3.up * 0.45f, null, soda + " · " + gul,
                             soda + gul > 0 ? (sel ? UiKit.Yellow : UiKit.Card) : UiKit.Red);
                return;
            }
            string text = "Softdrinks " + (soda > 0 ? soda.ToString() : Lang.T("ubos", "out")) + "\n" +
                          "Gulaman " + (gul > 0 ? gul.ToString() : Lang.T("ubos", "out"));
            Vector3 anchor = gm.Rig != null && gm.Rig.FacingCustomers ? transform.position + Vector3.down * (0.45f + 0.3f * counterRow)
                                                                      : transform.position + Vector3.up * labelHeight;
            gm.WorldLabel(anchor, text, 150f, sel);
        }
    }
}
