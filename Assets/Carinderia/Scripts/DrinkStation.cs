using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// One drink on the counter: the red crate of softdrinks, or the jug of sago't gulaman. They are separate
    /// stations with their own label, so it's clear which is which: tap one to pick up that drink, then tap the
    /// customer. Stock lives in the pantry (bought in Order); the bottles / jug look empty when you run out.
    /// </summary>
    public class DrinkStation : MonoBehaviour
    {
        /// <summary>Distance to the next item on the counter (set by StallBuilder): the counter close-up's name tag is
        /// sized to fit that gap, so tags sit in one row without overlapping.</summary>
        public float counterSpan = 1.1f;
        public bool counterTagAbove;   // back tier of the counter: its tag sits above it
        public float labelHeight = 0.35f;
        public string DrinkId { get; private set; }
        GameObject full;

        public void Init(string drinkId, GameObject contents, Transform tapTarget)
        {
            DrinkId = drinkId;
            full = contents;
            tapTarget.gameObject.AddComponent<Tappable>().onTap = Pick;   // the model (with its collider)
            UpdateVisual();
        }

        void Pick()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            if (gm.GetPantry(DrinkId) > 0) { gm.Select(DrinkId); return; }
            Sfx.Play("wrong");
            gm.Toast(Lang.T("Ubos na ang " + GameDatabase.DisplayName(DrinkId) + "! Bumili sa \"Umorder\".",
                            "No " + GameDatabase.DisplayName(DrinkId) + " left! Buy more with \"Order\"."));
        }

        void Update() => UpdateVisual();

        void UpdateVisual()
        {
            var gm = GameManager.Instance;
            if (gm == null || full == null) return;
            bool have = gm.GetPantry(DrinkId) > 0;
            if (full.activeSelf != have) full.SetActive(have);
        }

        string ShortName => DrinkId == GameDatabase.SoftdrinksId ? Lang.T("Softdrinks", "Softdrinks") : Lang.T("Gulaman", "Gulaman");

        public void DrawLabel()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            int n = gm.GetPantry(DrinkId);
            bool sel = gm.SelectedItem == DrinkId;
            if (gm.CompactLabels)
            {
                gm.WorldChip(transform.position + Vector3.up * 0.45f, null, n.ToString(), n > 0 ? (sel ? UiKit.Yellow : UiKit.Card) : UiKit.Red);
                return;
            }
            if (gm.Rig != null && gm.Rig.FacingCustomers)
            {
                gm.CounterTag(transform.position + (counterTagAbove ? Vector3.up * 0.5f : Vector3.down * 0.45f), ShortName,
                              n > 0 ? n.ToString() : Lang.T("ubos", "out"), counterSpan, sel, n <= 0, counterTagAbove, GetComponentInChildren<Tappable>(), false, GameManager.SideTagAccent);
                return;
            }
            gm.WorldLabel(transform.position + Vector3.up * labelHeight, ShortName + " " + (n > 0 ? n.ToString() : Lang.T("ubos", "out")), 130f, sel);
        }
    }
}
