using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Bandehado ng kanin on the counter, next to the ulam trays. It serves from the same cups
    /// as the rice pot in the kitchen, so you can pick up rice without leaving the counter view.
    /// Cooking rice still happens at the pot.
    /// </summary>
    public class RiceCounter : MonoBehaviour
    {
        /// <summary>Distance to the next item on the counter (set by StallBuilder): the counter close-up's name tag is
        /// sized to fit that gap, so tags sit in one row without overlapping.</summary>
        public float counterSpan = 1.1f;
        public bool counterTagAbove;   // back tier of the counter: its tag sits above it
        public float labelHeight = 0.35f;
        public float labelWidth = 118f;
        GameObject riceMound;

        public void Init(GameObject mound)
        {
            riceMound = mound;
            gameObject.AddComponent<Tappable>().onTap = OnTapped;
            UpdateVisual();
        }

        void OnTapped()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.RicePot == null) return;
            if (gm.RicePot.Cups > 0) { gm.Select(GameDatabase.RiceId); return; }
            Sfx.Play("wrong");
            if (gm.RicePot.IsCooking)
            {
                gm.Toast(Lang.T("Nagsasaing pa ang kanin... " + gm.RicePot.SecondsLeft + "s. Ibigay muna ang ulam!",
                                "The rice is still cooking... " + gm.RicePot.SecondsLeft + "s. Serve the ulam first!"));
                return;
            }
            gm.Toast(Lang.T("Walang kanin! Magsaing sa kaldero sa kusina.", "No rice! Cook some in the rice pot in the kitchen."));
        }

        void Update() => UpdateVisual();

        // ---- Restaurant: no rice basin on the counter, just a menu card (the rice is served from the kitchen).
        GameObject menuCard;
        public bool MenuMode { get; private set; }

        public void SetMenuMode(bool on, GameObject card = null)
        {
            if (card != null) menuCard = card;
            MenuMode = on && menuCard != null;
            foreach (Transform c in transform)
            {
                if (c.gameObject == menuCard) c.gameObject.SetActive(MenuMode);
                else if (c.gameObject != riceMound) c.gameObject.SetActive(!MenuMode);   // the basin
            }
            UpdateVisual();
        }

        void UpdateVisual()
        {
            var gm = GameManager.Instance;
            bool has = !MenuMode && gm != null && gm.RicePot != null && gm.RicePot.Cups > 0;
            if (riceMound != null && riceMound.activeSelf != has) riceMound.SetActive(has);
        }

        public void DrawLabel()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.RicePot == null) return;
            int cups = gm.RicePot.Cups;
            bool cooking = cups <= 0 && gm.RicePot.IsCooking;   // empty, but a pot is on: say so instead of a red 0
            if (gm.CompactLabels) return;   // zoomed out: no number bubbles (they cluttered the overview)
            string text = cups > 0 ? Lang.T("Kanin\n" + cups + " tasa", "Rice\n" + cups + (cups == 1 ? " cup" : " cups"))
                                   : cooking ? Lang.T("Kanin\nniluluto " + gm.RicePot.SecondsLeft + "s", "Rice\ncooking " + gm.RicePot.SecondsLeft + "s")
                                   : Lang.T("Kanin\nubos", "Rice\nempty");
            if (gm.Rig != null && gm.Rig.FacingCustomers)
            {
                gm.CounterTag(transform.position + (counterTagAbove ? Vector3.up * 0.5f : Vector3.down * 0.45f), Lang.T("Kanin", "Rice"),
                              cooking ? Lang.T("luto ", "cook ") + gm.RicePot.SecondsLeft + "s" : cups.ToString(), counterSpan,
                              gm.SelectedItem == GameDatabase.RiceId, cups <= 0 && !cooking, counterTagAbove, GetComponent<Tappable>(),
                              gm.RicePot != null && gm.RicePot.IsCold, GameManager.SideTagAccent, cooking);
                return;
            }
            gm.WorldLabel(transform.position + Vector3.up * labelHeight, text, labelWidth, gm.SelectedItem == GameDatabase.RiceId);
        }
    }
}
