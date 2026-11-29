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

        public void DrawLabel()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            Draw(gm, soda, GameDatabase.SoftdrinksId, 0f, Lang.T(" bote", " bottles"));
            Draw(gm, gulaman, GameDatabase.GulamanId, 0.55f, Lang.T(" baso", " cups"));
        }

        void Draw(GameManager gm, Transform spot, string id, float raise, string unit)
        {
            if (spot == null) return;
            int n = gm.GetPantry(id);
            bool sel = gm.SelectedItem == id;
            if (gm.CompactLabels)
            {
                gm.WorldChip(spot.position + Vector3.up * (0.35f + raise * 0.5f), null, n.ToString(), n > 0 ? (sel ? UiKit.Yellow : UiKit.Card) : UiKit.Red);
                return;
            }
            string text = GameDatabase.DisplayName(id) + "\n" + (n > 0 ? n + unit : Lang.T("ubos", "empty"));
            Vector3 anchor = gm.Rig != null && gm.Rig.FacingCustomers ? spot.position + Vector3.down * (0.45f - raise * 0.4f)
                                                                      : spot.position + Vector3.up * (labelHeight + raise);
            gm.WorldLabel(anchor, text, 118f, sel);
        }
    }
}
