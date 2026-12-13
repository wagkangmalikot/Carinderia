using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Restaurant look - a real makeover, not just more room:
    ///  - dark wood plank floor over the tiles, taller dark wainscot with a gold rail on every wall
    ///  - a red-and-cream striped awning over the front and a black-and-gold lit signboard ("... RESTAURANT")
    ///    with a row of warm bulbs, in place of the wooden board
    ///  - warm pendant lamps over the tables, wooden-looking chairs, red-and-white checked tablecloths
    ///  - framed pictures and a chalkboard menu on the walls, potted plants at the corners
    /// Built once when the store becomes a restaurant; turning it off brings the renovated look back.
    /// </summary>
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

        GameObject restoLook, restoAnnexLook, restoBoard, restoFront;
        TextMesh restoSignText;
        readonly List<Renderer> restoChairs = new List<Renderer>();

        static readonly Color RestoPlank = new Color(0.42f, 0.26f, 0.16f);
        static readonly Color RestoPlankDark = new Color(0.34f, 0.2f, 0.12f);
        static readonly Color RestoWainscot = new Color(0.3f, 0.16f, 0.12f);
        static readonly Color RestoGold = new Color(0.86f, 0.68f, 0.3f);
        static readonly Color RestoCream = new Color(0.98f, 0.92f, 0.78f);
        static readonly Color RestoBlack = new Color(0.1f, 0.08f, 0.07f);
        static readonly Color RestoBulb = new Color(1f, 0.86f, 0.55f);
        static readonly Color RestoChairTint = new Color(0.62f, 0.4f, 0.25f);
        const float RestoFloorY = 0.1257f;   // just over the renovation tiles, under the spills (0.126+)

        void BuildRestaurantLook()
        {
            restoLook = new GameObject("Restaurant look");
            restoLook.transform.SetParent(root, false);
            var t = restoLook.transform;
            RestoFloor(t, -3.85f, 3.85f, -3.95f, 3.82f);
            RestoWall(t, new Vector3(0f, 0f, 3.78f), new Vector3(7.6f, 0f, 0.04f));
            {   // left wall, with a gap for the door into the bodega
                float g0 = KitchenDoorZ - KitchenDoorW / 2f, g1 = KitchenDoorZ + KitchenDoorW / 2f;
                RestoWall(t, new Vector3(-3.78f, 0f, (-3.78f + g0) / 2f), new Vector3(0.04f, 0f, g0 + 3.78f));
                RestoWall(t, new Vector3(-3.78f, 0f, (g1 + 3.78f) / 2f), new Vector3(0.04f, 0f, 3.78f - g1));
            }
            RestoWall(t, new Vector3(3.78f, 0f, 0f), new Vector3(0.04f, 0f, 7.56f));

            // the street front (awning + sign): only in the whole-store view, it would block the close-ups
            restoFront = new GameObject("Restaurant front");
            restoFront.transform.SetParent(t, false);
            var front = restoFront.transform;
            // striped awning over the front
            const int stripes = 12;
            float aw = 7.4f, sw = aw / stripes;
            for (int i = 0; i < stripes; i++)
            {
                var st = ABox("Awning stripe", new Vector3(-aw / 2f + (i + 0.5f) * sw, 2.06f, -4.32f), new Vector3(sw, 0.03f, 0.75f), i % 2 == 0 ? new Color(0.78f, 0.16f, 0.16f) : RestoCream, front);
                st.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);
            }
            for (int i = 0; i < stripes; i++)   // the scalloped edge
                ABox("Awning valance", new Vector3(-aw / 2f + (i + 0.5f) * sw, 1.86f, -4.66f), new Vector3(sw * 0.96f, 0.14f, 0.02f), i % 2 == 0 ? new Color(0.78f, 0.16f, 0.16f) : RestoCream, front);

            // the lit signboard
            restoBoard = new GameObject("Restaurant signboard");
            restoBoard.transform.SetParent(front, false);
            var board = ABox("Resto board", new Vector3(0f, 2.55f, -4.1f), new Vector3(5.2f, 0.8f, 0.1f), RestoBlack, restoBoard.transform);
            ABox("Resto board trim", new Vector3(0f, 2.55f, -4.16f), new Vector3(5.0f, 0.66f, 0.01f), RestoGold, restoBoard.transform);
            ABox("Resto board face", new Vector3(0f, 2.55f, -4.17f), new Vector3(4.9f, 0.58f, 0.01f), RestoBlack, restoBoard.transform);
            for (int i = 0; i < 14; i++)
            {
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(bulb.GetComponent<Collider>());
                bulb.name = "Sign bulb";
                bulb.transform.SetParent(restoBoard.transform, false);
                bulb.transform.localPosition = new Vector3(-2.47f + i * 0.38f, 2.98f, -4.12f);
                bulb.transform.localScale = Vector3.one * 0.07f;
                ModelLibrary.Swap(bulb, "Mesh_Bulb");
                var m = bulb.GetComponent<Renderer>().material;
                m.color = RestoBulb;
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", RestoBulb * 1.2f);
            }
            restoSignText = SignText(board.transform, 0.06f);
            if (restoSignText != null)
            {
                restoSignText.color = RestoGold;
                restoSignText.transform.localPosition = new Vector3(0f, 0f, -0.9f);
                signTexts.Add(restoSignText.gameObject);
            }

            // pendant lamps over the tables
            foreach (var tb in Tables)
            {
                if (ModelLibrary.Spawn("Prop_PendantLamp", t, new Vector3(tb.center.x, 2.11f, tb.center.z), 0f, Vector3.one) == null)
                {
                    ABox("Lamp cord", new Vector3(tb.center.x, 2.42f, tb.center.z), new Vector3(0.015f, 0.36f, 0.015f), RestoBlack, t);
                    ABox("Lamp shade", new Vector3(tb.center.x, 2.2f, tb.center.z), new Vector3(0.34f, 0.12f, 0.34f), new Color(0.15f, 0.32f, 0.22f), t);
                }
                var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(b.GetComponent<Collider>());
                b.name = "Lamp bulb";
                b.transform.SetParent(t, false);
                b.transform.localPosition = new Vector3(tb.center.x, 2.11f, tb.center.z);
                b.transform.localScale = Vector3.one * 0.12f;
                ModelLibrary.Swap(b, "Mesh_Bulb");
                var m = b.GetComponent<Renderer>().material;
                m.color = RestoBulb;
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", RestoBulb);
            }

            // pictures and a chalkboard menu on the side walls, plants in the front corners
            Frame(t, new Vector3(-3.74f, 1.65f, 2.9f), true, new Color(0.35f, 0.6f, 0.75f));   // (moved off the bodega door)
            Frame(t, new Vector3(-3.74f, 1.65f, -0.6f), true, new Color(0.85f, 0.55f, 0.3f));
            Frame(t, new Vector3(3.74f, 1.65f, -0.4f), true, new Color(0.45f, 0.65f, 0.35f));
            ABox("Chalkboard", new Vector3(3.74f, 1.7f, 1.4f), new Vector3(0.04f, 0.8f, 1.1f), new Color(0.12f, 0.2f, 0.16f), t);
            ABox("Chalkboard frame", new Vector3(3.755f, 1.7f, 1.4f), new Vector3(0.03f, 0.88f, 1.18f), RestoPlank, t);
            for (int i = 0; i < 5; i++)   // chalk lines (the menu)
                ABox("Chalk line", new Vector3(3.715f, 1.95f - i * 0.12f, 1.4f - (i % 2) * 0.08f), new Vector3(0.005f, 0.025f, 0.7f - (i % 3) * 0.12f), new Color(0.92f, 0.92f, 0.86f), t);
            Plant(t, new Vector3(-3.5f, 0f, -3.65f));
            Plant(t, new Vector3(3.5f, 0f, -3.65f));
            restoLook.SetActive(false);

            if (!HasAnnexSite) return;
            restoAnnexLook = new GameObject("Restaurant annex look");
            restoAnnexLook.transform.SetParent(root, false);
            var a = restoAnnexLook.transform;
            RestoFloor(a, AnnexMinX + 0.05f, AnnexMaxX - 0.15f, AnnexFrontZ + 0.02f, AnnexBackZ - 0.15f);
            float cx = (AnnexMinX + AnnexMaxX) / 2f, cz = (AnnexFrontZ + AnnexBackZ) / 2f;
            RestoWall(a, new Vector3(cx, 0f, AnnexBackZ - 0.22f), new Vector3(AnnexMaxX - AnnexMinX - 0.25f, 0f, 0.04f));
            RestoWall(a, new Vector3(AnnexMaxX - 0.22f, 0f, cz), new Vector3(0.04f, 0f, AnnexBackZ - AnnexFrontZ - 0.3f));
            Plant(a, new Vector3(AnnexMaxX - 0.45f, 0f, AnnexFrontZ + 0.4f));
            restoAnnexLook.SetActive(false);
        }

        /// <summary>Dark wood planks (alternating shades) over a floor area.</summary>
        void RestoFloor(Transform parent, float minX, float maxX, float minZ, float maxZ)
        {
            float w = maxX - minX, d = maxZ - minZ;
            int n = Mathf.Max(4, Mathf.RoundToInt(w / 0.32f));
            float pw = w / n;
            for (int i = 0; i < n; i++)
                ABox("Plank (ink)", new Vector3(minX + (i + 0.5f) * pw, RestoFloorY, (minZ + maxZ) / 2f), new Vector3(pw - 0.012f, 0.0008f, d), i % 2 == 0 ? RestoPlank : RestoPlankDark, parent);
        }

        /// <summary>Tall dark wainscot (1.1 m) with a gold rail - in front of the renovation panelling.</summary>
        void RestoWall(Transform parent, Vector3 at, Vector3 size)
        {
            ABox("Resto wainscot", new Vector3(at.x, 0.67f, at.z), new Vector3(size.x, 1.1f, size.z), RestoWainscot, parent);
            bool alongX = size.x > size.z;
            ABox("Resto rail", new Vector3(at.x, 1.24f, at.z), alongX ? new Vector3(size.x, 0.05f, 0.07f) : new Vector3(0.07f, 0.05f, size.z), RestoGold, parent);
        }

        void Frame(Transform parent, Vector3 at, bool onSideWall, Color picture)
        {
            Vector3 frame = onSideWall ? new Vector3(0.03f, 0.5f, 0.66f) : new Vector3(0.66f, 0.5f, 0.03f);
            Vector3 pic = onSideWall ? new Vector3(0.02f, 0.38f, 0.54f) : new Vector3(0.54f, 0.38f, 0.02f);
            ABox("Picture frame", at, frame, RestoGold, parent);
            ABox("Picture", at + (onSideWall ? new Vector3(-Mathf.Sign(at.x) * 0.012f, 0f, 0f) : new Vector3(0f, 0f, -0.012f)), pic, picture, parent);
        }

        void Plant(Transform parent, Vector3 at)
        {
            var pm = ModelLibrary.Spawn("Prop_PottedPlant", parent, new Vector3(at.x, 0.12f, at.z), at.x * 50f, Vector3.one * 1.15f);
            if (pm != null) return;
            ABox("Plant pot", new Vector3(at.x, 0.32f, at.z), new Vector3(0.36f, 0.4f, 0.36f), new Color(0.72f, 0.38f, 0.24f), parent);
            for (int i = 0; i < 5; i++)
            {
                var leaf = ABox("Plant leaf", new Vector3(at.x, 0.75f + i * 0.08f, at.z), new Vector3(0.12f, 0.5f, 0.04f), new Color(0.2f, 0.52f, 0.26f), parent);
                leaf.transform.localRotation = Quaternion.Euler(18f, i * 72f, 0f);
            }
        }

        /// <summary>Restaurant chairs look like wood instead of white plastic.</summary>
        void TintChairs(bool wood)
        {
            if (wood)
            {
                foreach (var r in restoChairs) if (r != null) r.material.color = Color.white;
                restoChairs.Clear();   // seats get rebuilt when the store grows: collect them fresh
            }
            if (wood)
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    if (r.transform.root == root.root && HasAncestorNamed(r.transform, "MonoblocChair")) restoChairs.Add(r);
            foreach (var r in restoChairs) if (r != null) r.material.color = wood ? RestoChairTint : Color.white;
        }

        static bool HasAncestorNamed(Transform t, string name)
        {
            for (var p = t; p != null; p = p.parent) if (p.name == name) return true;
            return false;
        }

        public bool RestaurantLookShown => restoLook != null && restoLook.activeSelf;

        void ApplyRestaurant(SaveData d)
        {
            RestaurantShown = d.restaurant && UsingModels;
            if (RestaurantShown && restoLook == null) BuildRestaurantLook();
            if (restoLook != null) restoLook.SetActive(RestaurantShown);
            if (restoAnnexLook != null) restoAnnexLook.SetActive(RestaurantShown && d.AnyExtension);
            if (RestaurantShown || restoChairs.Count > 0) TintChairs(RestaurantShown);
            if (restoSignText != null) SetRestoSign(d.StoreName);
            viewShown = null;   // re-pick which signboard shows (UpdateForView)
            foreach (var t in Tables)
            {
                bool inUse = t.seats.Exists(s => !s.locked);
                bool show = RestaurantShown && inUse;
                tablecloths.TryGetValue(t, out var cloth);
                if (show && cloth == null) tablecloths[t] = cloth = BuildTablecloth(t);
                if (cloth != null) cloth.SetActive(show);
            }
        }

        void SetRestoSign(string name)
        {
            if (restoSignText == null || name == null) return;
            string text = name.ToUpperInvariant().Contains("RESTAURANT") ? name : name + "\nRESTAURANT";
            restoSignText.text = text;
            float scale = 0.06f * Mathf.Min(1f, 16f / Mathf.Max(1, name.Length));
            Vector3 s = restoSignText.transform.parent.localScale;
            restoSignText.transform.localScale = new Vector3(scale / s.x, scale / s.y, scale / s.z);
        }
    }
}
