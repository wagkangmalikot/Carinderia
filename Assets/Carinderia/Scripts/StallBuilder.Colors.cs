using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Warmer dining and counter areas (the plain stall read as all white): terracotta and sand floor tiles (the
    /// renovation lays its own floor over them later), red-checked tablecloths, and coloured plastic monobloc chairs,
    /// one colour per table, like a real carinderia.
    /// </summary>
    public partial class StallBuilder
    {
        static readonly Color WarmFloor = new Color(0.86f, 0.68f, 0.48f);
        static readonly Color WarmTile = new Color(0.72f, 0.4f, 0.27f);
        static readonly Color[] ChairColors =
        {
            new Color(0.93f, 0.36f, 0.32f),   // red
            new Color(0.33f, 0.6f, 0.9f),     // blue
            new Color(0.4f, 0.75f, 0.42f),    // green
            new Color(1f, 0.72f, 0.3f),       // orange
        };

        GameObject warmFloor, warmAnnexFloor;
        static Material clothMat;
        readonly Dictionary<Color, Material> chairMats = new Dictionary<Color, Material>();

        void BuildWarmFloor()
        {
            warmFloor = new GameObject("Warm floor");
            warmFloor.transform.SetParent(root, false);
            TileFloor(warmFloor.transform, -3.85f, 3.85f, -3.95f, 3.82f, 16, 16, WarmFloor, WarmTile);
            if (HasAnnexSite)
            {
                warmAnnexFloor = new GameObject("Warm annex floor");
                warmAnnexFloor.transform.SetParent(root, false);
                TileFloor(warmAnnexFloor.transform, AnnexMinX + 0.05f, AnnexMaxX - 0.15f, AnnexFrontZ + 0.02f, AnnexBackZ - 0.15f, 8, 12,
                          WarmFloor, WarmTile);
            }
        }

        void TileFloor(Transform parent, float minX, float maxX, float minZ, float maxZ, int nx, int nz, Color baseC, Color tileC)
        {
            float w = maxX - minX, d = maxZ - minZ;
            ABox("Floor base (ink)", new Vector3((minX + maxX) / 2f, RenoBaseY, (minZ + maxZ) / 2f), new Vector3(w, 0.002f, d), baseC, parent);
            float tw = w / nx, td = d / nz;
            for (int ix = 0; ix < nx; ix++)
                for (int iz = 0; iz < nz; iz++)
                    if ((ix + iz) % 2 == 0)
                        ABox("Floor tile (ink)", new Vector3(minX + (ix + 0.5f) * tw, RenoTileY, minZ + (iz + 0.5f) * td),
                             new Vector3(tw - 0.02f, 0.005f, td - 0.02f), tileC, parent);   // a little thickness for the Blender tile's rounded edge
        }

        /// <summary>Tablecloths and chair colours. Safe to call again (skips what's done).</summary>
        void WarmFurniture(SaveData d)
        {
            if (warmFloor != null) warmFloor.SetActive(!d.renovated);
            if (warmAnnexFloor != null) warmAnnexFloor.SetActive(!d.renovated);

            var tables = new List<Transform>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("MonoblocTable")) tables.Add(t);
            foreach (var t in tables)
            {
                if (t.Find("Tablecloth") != null) continue;
                var cloth = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cloth.name = "Tablecloth";
                Destroy(cloth.GetComponent<Collider>());
                cloth.transform.SetParent(t, false);
                cloth.transform.localPosition = new Vector3(0f, 0.7405f, 0f);
                cloth.transform.localScale = new Vector3(0.88f, 0.004f, 0.88f);
                cloth.GetComponent<Renderer>().sharedMaterial = ClothMaterial(cloth.GetComponent<Renderer>().sharedMaterial);
                if (ModelLibrary.Swap(cloth, "Mesh_TableCloth"))
                {   // one cloth: the top and its folded drop on every side
                    cloth.transform.localPosition = new Vector3(0f, 0.743f, 0f);
                    cloth.transform.localScale = Vector3.one;
                    continue;
                }
                // a short drop on each side so it reads as cloth from the angled camera
                foreach (var (pos, sc) in new[] {
                    (new Vector3(0f, 0.705f, 0.441f), new Vector3(0.88f, 0.07f, 0.004f)),
                    (new Vector3(0f, 0.705f, -0.441f), new Vector3(0.88f, 0.07f, 0.004f)),
                    (new Vector3(0.441f, 0.705f, 0f), new Vector3(0.004f, 0.07f, 0.88f)),
                    (new Vector3(-0.441f, 0.705f, 0f), new Vector3(0.004f, 0.07f, 0.88f)) })
                {
                    var side = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    side.name = "Tablecloth drop";
                    Destroy(side.GetComponent<Collider>());
                    side.transform.SetParent(t, false);
                    side.transform.localPosition = pos;
                    side.transform.localScale = sc;
                    side.GetComponent<Renderer>().sharedMaterial = clothMat;
                    BlenderPieces.Apply(side);
                }
            }

            // chairs: the colour of the nearest table's set
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("MonoblocChair")) continue;
                int best = 0; float bd = float.MaxValue;
                for (int i = 0; i < tables.Count; i++)
                {
                    float dd = (tables[i].position - t.position).sqrMagnitude;
                    if (dd < bd) { bd = dd; best = i; }
                }
                Color c = ChairColors[best % ChairColors.Length];
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.sharedMaterial == null) continue;
                    if (!chairMats.TryGetValue(c, out var m) || m == null)
                    {
                        m = new Material(r.sharedMaterial) { name = "Monobloc " + best, color = c };
                        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                        chairMats[c] = m;
                    }
                    r.sharedMaterial = m;
                }
            }
        }

        /// <summary>Red-and-white gingham (point-filtered so the checks stay crisp).</summary>
        static Material ClothMaterial(Material from)
        {
            if (clothMat != null) return clothMat;
            const int n = 16;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            var red = new Color(0.86f, 0.25f, 0.24f);
            var white = new Color(0.98f, 0.95f, 0.9f);
            var mid = Color.Lerp(red, white, 0.5f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    bool a = (x / 2) % 2 == 0, b = (y / 2) % 2 == 0;
                    tex.SetPixel(x, y, a && b ? red : a || b ? mid : white);
                }
            tex.Apply();
            clothMat = new Material(from) { name = "Gingham", color = Color.white, mainTexture = tex };
            if (clothMat.HasProperty("_BaseMap")) clothMat.SetTexture("_BaseMap", tex);
            if (clothMat.HasProperty("_BaseColor")) clothMat.SetColor("_BaseColor", Color.white);
            return clothMat;
        }
    }
}
