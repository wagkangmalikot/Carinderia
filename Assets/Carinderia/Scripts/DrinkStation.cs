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
        /// <summary>Distance to the next item on the counter (set by StallBuilder): the counter close-up's name tag is
        /// sized to fit that gap, so tags sit in one row without overlapping.</summary>
        public float counterSpan = 1.1f;
        public bool counterTagAbove;   // back tier of the counter: its tag sits above it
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
            // The crate and the jug are small and side by side on a full counter, so a tap often lands on the crate.
            // Tapping the station again while holding one drink swaps to the other one.
            string other = id == GameDatabase.SoftdrinksId ? GameDatabase.GulamanId : GameDatabase.SoftdrinksId;
            if (gm.SelectedItem == id && gm.GetPantry(other) > 0) { gm.Select(other); return; }
            if (gm.GetPantry(id) > 0) { gm.Select(id); return; }
            if (gm.GetPantry(other) > 0) { gm.Select(other); return; }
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
            if (gm.Rig != null && gm.Rig.FacingCustomers)
            {
                gm.CounterTag(transform.position + (counterTagAbove ? Vector3.up * 0.5f : Vector3.down * 0.45f), Lang.T("Inumin", "Drinks"), soda + " · " + gul, counterSpan, sel, soda + gul <= 0, counterTagAbove);
                return;
            }
            gm.WorldLabel(transform.position + Vector3.up * labelHeight, text, 150f, sel);
        }
    }
}
