using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>Restaurant look: a red-and-white checked tablecloth on every table that's in use.</summary>
    public partial class StallBuilder
    {
        public bool RestaurantShown { get; private set; }
        public int TableclothCount { get { int n = 0; foreach (var kv in tablecloths) if (kv.Value != null && kv.Value.activeSelf) n++; return n; } }

        readonly Dictionary<DiningTable, GameObject> tablecloths = new Dictionary<DiningTable, GameObject>();

        static readonly Color ClothRed = new Color(0.85f, 0.25f, 0.24f);
        static readonly Color ClothWhite = new Color(0.98f, 0.96f, 0.92f);

        // The monobloc table top is at y 0.7375 (its little toyo/suka tray sits on it).
        const float ClothTop = 0.7405f;

        GameObject BuildTablecloth(DiningTable t)
        {
            var go = new GameObject("Tablecloth");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(t.center.x, 0f, t.center.z);
            var p = go.transform;
            const float size = 0.88f, cells = 4;
            ABox("Cloth (ink)", new Vector3(0f, ClothTop - 0.003f, 0f), new Vector3(size, 0.006f, size), ClothWhite, p);
            float c = size / cells;
            for (int ix = 0; ix < cells; ix++)
                for (int iz = 0; iz < cells; iz++)
                    if ((ix + iz) % 2 == 0)
                        ABox("Check (ink)", new Vector3(-size / 2f + (ix + 0.5f) * c, ClothTop + 0.0005f, -size / 2f + (iz + 0.5f) * c),
                             new Vector3(c, 0.001f, c), ClothRed, p);
            // the drop over each edge
            const float drop = 0.14f;
            foreach (var (pos, scl) in new[] {
                         (new Vector3(0f, ClothTop - drop / 2f, size / 2f), new Vector3(size, drop, 0.006f)),
                         (new Vector3(0f, ClothTop - drop / 2f, -size / 2f), new Vector3(size, drop, 0.006f)),
                         (new Vector3(size / 2f, ClothTop - drop / 2f, 0f), new Vector3(0.006f, drop, size)),
                         (new Vector3(-size / 2f, ClothTop - drop / 2f, 0f), new Vector3(0.006f, drop, size)) })
                ABox("Cloth edge (ink)", pos, scl, ClothRed, p);
            go.SetActive(false);
            return go;
        }

        void ApplyRestaurant(SaveData d)
        {
            RestaurantShown = d.restaurant && UsingModels;
            foreach (var t in Tables)
            {
                bool inUse = t.seats.Exists(s => !s.locked);
                bool show = RestaurantShown && inUse;
                tablecloths.TryGetValue(t, out var cloth);
                if (show && cloth == null) tablecloths[t] = cloth = BuildTablecloth(t);
                if (cloth != null) cloth.SetActive(show);
            }
        }
    }
}
