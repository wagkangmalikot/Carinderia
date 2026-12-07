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

        // ---- Mastery plating: a cooked-often dish looks nicer on the counter (GameManager.Mastery.cs).
        //      Lv 2: herbs on top. Lv 3: plus a little red (chili / tomato). Lv 4: plus a gold rim around the tray.
        GameObject garnish;
        int platingLevel = 1;
        static Material garnishMat;
        public int PlatingLevel => platingLevel;

        public void SetPlating(int level)
        {
            if (level == platingLevel && (garnish != null || level <= 1)) return;
            platingLevel = level;
            if (garnish != null) Destroy(garnish);
            garnish = null;
            if (level <= 1 || food == null) return;
            var rends = food.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) return;
            Bounds b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
            garnish = new GameObject("Plating Lv" + level);
            garnish.transform.SetParent(food, true);   // hides with the food when the tray is empty
            float top = b.max.y, rx = b.extents.x * 0.55f, rz = b.extents.z * 0.45f;
            float size = Mathf.Clamp(Mathf.Min(b.extents.x, b.extents.z) * 0.22f, 0.03f, 0.08f);
            var green = new Color(0.32f, 0.68f, 0.28f);
            var red = new Color(0.86f, 0.22f, 0.18f);
            Vector3[] spots = { new Vector3(-rx, 0f, rz * 0.4f), new Vector3(rx * 0.6f, 0f, -rz), new Vector3(rx * 0.1f, 0f, rz),
                                new Vector3(-rx * 0.5f, 0f, -rz * 0.7f), new Vector3(rx, 0f, rz * 0.3f) };
            for (int i = 0; i < 3; i++)   // herbs: flat green leaves
                Bit(PrimitiveType.Sphere, b.center + spots[i] + Vector3.up * (top - b.center.y), new Vector3(size * 1.6f, size * 0.35f, size), green, i * 50f);
            if (level >= 3)
                for (int i = 3; i < 5; i++)   // a little red: chili / tomato
                    Bit(PrimitiveType.Sphere, b.center + spots[i] + Vector3.up * (top - b.center.y + size * 0.2f), Vector3.one * size * 0.9f, red, 0f);
            if (level >= 4)   // gold rim: a thin ring under the tray
            {
                var rim = Bit(PrimitiveType.Cylinder, new Vector3(b.center.x, b.min.y + 0.005f, b.center.z),
                              new Vector3(b.size.x * 1.08f, 0.006f, b.size.z * 1.08f), new Color(0.95f, 0.75f, 0.2f), 0f);
                rim.name = "Gold rim";
            }
        }

        GameObject Bit(PrimitiveType type, Vector3 worldPos, Vector3 worldScale, Color c, float yaw)
        {
            var go = GameObject.CreatePrimitive(type);
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var r = go.GetComponent<Renderer>();
            if (garnishMat == null) garnishMat = new Material(r.sharedMaterial);
            r.sharedMaterial = garnishMat;
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", c);
            mpb.SetColor("_Color", c);
            r.SetPropertyBlock(mpb);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.SetParent(garnish.transform, false);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var ps = garnish.transform.lossyScale;
            go.transform.localScale = new Vector3(worldScale.x / Mathf.Max(0.0001f, ps.x), worldScale.y / Mathf.Max(0.0001f, ps.y), worldScale.z / Mathf.Max(0.0001f, ps.z));
            return go;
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
