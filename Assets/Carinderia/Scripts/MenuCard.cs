using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Restaurant: a little standing menu card on the counter in place of a tray of food (the food stays in the
    /// kitchen). An A-frame of cream paper with a red header, the dish name, a swatch of the dish's colour and its
    /// price, on both faces (customers' side and your side). Keeps its name and price current (language, price changes).
    /// Built by StallBuilder.Restaurant.cs.
    /// </summary>
    public class MenuCard : MonoBehaviour
    {
        public System.Func<string> nameOf;
        public System.Func<int> priceOf;
        public TextMesh[] names, prices;
        string shownName;
        int shownPrice = -1;
        float nextCheck;

        void OnEnable() => Refresh();

        void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.5f;
            Refresh();
        }

        public void Refresh()
        {
            if (nameOf == null || priceOf == null) return;
            string n = nameOf();
            int p = priceOf();
            if (n == shownName && p == shownPrice) return;
            shownName = n; shownPrice = p;
            // long names get smaller letters so they stay on the card
            float s = Mathf.Min(0.01f, 0.38f / (Mathf.Max(1, n.Length) * 3.4f));
            if (names != null) foreach (var t in names) if (t != null) { t.text = n; t.transform.localScale = Vector3.one * s; }
            if (prices != null) foreach (var t in prices) if (t != null) t.text = GameDatabase.Peso(p);
        }
    }
}
