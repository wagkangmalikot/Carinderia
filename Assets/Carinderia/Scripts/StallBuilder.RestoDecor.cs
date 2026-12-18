using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Restaurant interior dressing (so it stops reading as a carinderia):
    ///  - the kitchen gets its own floor (grey tiles) and white subway tiles on its walls, with a gold threshold
    ///    line between it and the dining room's dark wood floor
    ///  - the dining walls get deep green wallpaper with fine gold pinstripes, and brass wall sconces
    ///  - the stall's red-and-white striped top trim is covered with dark wood crown moulding (gold edge), and the
    ///    green corner posts with dark wood
    ///  - a chalkboard menu easel on the sidewalk; the annex gets the same wallpaper and moulding, and its yellow
    ///    tarp sign becomes a black-and-gold board
    /// Part of the restaurant look (StallBuilder.Restaurant.cs): shown and hidden with it.
    /// </summary>
    public partial class StallBuilder
    {
        /// <summary>z where the dining room's wood floor ends and the kitchen's tiles begin.</summary>
        const float RestoKitchenLineZ = 0.75f;

        static readonly Color KitchenTileLight = new Color(0.88f, 0.89f, 0.9f);
        static readonly Color KitchenTileDark = new Color(0.72f, 0.74f, 0.77f);
        static readonly Color SubwayWhite = new Color(0.97f, 0.97f, 0.95f);
        static readonly Color Grout = new Color(0.8f, 0.8f, 0.78f);
        static readonly Color Wallpaper = new Color(0.17f, 0.33f, 0.27f);
        static readonly Color WallpaperStripe = new Color(0.62f, 0.55f, 0.32f);

        const float WallLow = 1.27f, WallHigh = 2.66f;   // between the wainscot's rail and the top trim
        const float WallIn = 3.84f;                      // just in front of the walls' inner faces (3.85)

        void KitchenTiles(Transform t, float minX, float maxX, float minZ, float maxZ)
        {
            float w = maxX - minX, d = maxZ - minZ;
            ABox("Kitchen floor (ink)", new Vector3((minX + maxX) / 2f, RestoFloorY, (minZ + maxZ) / 2f), new Vector3(w, 0.0008f, d), KitchenTileLight, t);
            int nx = Mathf.RoundToInt(w / 0.4f), nz = Mathf.Max(1, Mathf.RoundToInt(d / 0.4f));
            float tw = w / nx, td = d / nz;
            for (int ix = 0; ix < nx; ix++)
                for (int iz = 0; iz < nz; iz++)
                    if ((ix + iz) % 2 == 0)
                        ABox("Kitchen tile (ink)", new Vector3(minX + (ix + 0.5f) * tw, RestoFloorY + 0.0004f, minZ + (iz + 0.5f) * td), new Vector3(tw, 0.0008f, td), KitchenTileDark, t);
            ABox("Threshold (ink)", new Vector3((minX + maxX) / 2f, RestoFloorY + 0.0008f, minZ), new Vector3(w, 0.001f, 0.05f), RestoGold, t);
        }

        /// <summary>White subway tiles on a wall strip. alongX: the wall runs along x (the back wall); inward: the
        /// direction into the room (+1 / -1 on the wall's axis).</summary>
        void SubwayTiles(Transform t, bool alongX, float wallPos, float from, float to, float low, float high, float inward)
        {
            float len = to - from, mid = (from + to) / 2f, h = high - low;
            Vector3 At(float along, float y, float inset) => alongX ? new Vector3(along, y, wallPos + inward * inset) : new Vector3(wallPos + inward * inset, y, along);
            Vector3 Size(float along, float y) => alongX ? new Vector3(along, y, 0.008f) : new Vector3(0.008f, y, along);
            ABox("Subway tiles", At(mid, (low + high) / 2f, 0f), Size(len, h), SubwayWhite, t);
            for (float y = low + 0.15f; y < high - 0.02f; y += 0.15f)
                ABox("Grout (ink)", At(mid, y, 0.006f), Size(len, 0.008f), Grout, t);
            int row = 0;
            for (float y = low; y < high - 0.02f; y += 0.15f, row++)
                for (float a = from + (row % 2 == 0 ? 0.3f : 0.15f); a < to - 0.02f; a += 0.3f)
                    ABox("Grout (ink)", At(a, y + 0.075f, 0.006f), Size(0.008f, 0.15f), Grout, t);
        }

        void WallpaperStrip(Transform t, bool alongX, float wallPos, float from, float to, float inward)
        {
            float len = to - from, mid = (from + to) / 2f, h = WallHigh - WallLow, y = (WallLow + WallHigh) / 2f;
            Vector3 At(float along, float inset) => alongX ? new Vector3(along, y, wallPos + inward * inset) : new Vector3(wallPos + inward * inset, y, along);
            Vector3 Size(float along) => alongX ? new Vector3(along, h, 0.008f) : new Vector3(0.008f, h, along);
            ABox("Wallpaper", At(mid, 0f), Size(len), Wallpaper, t);
            for (float a = from + 0.25f; a < to - 0.05f; a += 0.5f)
                ABox("Pinstripe (ink)", At(a, 0.006f), Size(0.012f), WallpaperStripe, t);
        }

        void Sconce(Transform t, Vector3 at, float inward)   // at: on the side wall (x = +-WallIn)
        {
            ABox("Sconce plate", at, new Vector3(0.03f, 0.18f, 0.09f), RestoGold, t);
            ABox("Sconce arm", at + new Vector3(inward * 0.07f, 0.02f, 0f), new Vector3(0.12f, 0.02f, 0.02f), RestoGold, t);
            var shade = Cylinder("Sconce shade", t, at + new Vector3(inward * 0.13f, 0.08f, 0f), new Vector3(0.12f, 0.06f, 0.12f), RestoCream);
            Destroy(shade.GetComponent<Collider>());
            var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(bulb.GetComponent<Collider>());
            bulb.name = "Sconce bulb";
            bulb.transform.SetParent(t, false);
            bulb.transform.localPosition = at + new Vector3(inward * 0.13f, 0.04f, 0f);
            bulb.transform.localScale = Vector3.one * 0.07f;
            var m = bulb.GetComponent<Renderer>().material;
            m.color = RestoBulb;
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", RestoBulb);
        }

        void DressStallWalls(Transform t)
        {
            float k = RestoKitchenLineZ;
            // kitchen: white subway tiles (back wall whole; side walls behind the threshold, the left one around the bodega door)
            SubwayTiles(t, true, WallIn, -3.84f, 3.84f, WallLow, WallHigh, -1f);
            SubwayTiles(t, false, WallIn, k, 3.84f, WallLow, WallHigh, -1f);
            SubwayTiles(t, false, -WallIn, 2.0f, 3.84f, WallLow, WallHigh, 1f);
            SubwayTiles(t, false, -WallIn, k, 2.0f, 2.3f, WallHigh, 1f);               // above the bodega door
            // dining: wallpaper
            WallpaperStrip(t, false, -WallIn, -3.84f, k, 1f);
            WallpaperStrip(t, false, WallIn, -3.84f, k, -1f);
            foreach (float z in new[] { -3.1f, -1.45f })
            {
                Sconce(t, new Vector3(-WallIn + 0.02f, 2.15f, z), 1f);
                Sconce(t, new Vector3(WallIn - 0.02f, 2.15f, z), -1f);
            }
            // crown moulding over the striped top trim, and dark wood over the green corner posts
            ABox("Moulding back", new Vector3(0f, 2.84f, 3.92f), new Vector3(8.04f, 0.36f, 0.25f), RestoWainscot, t);
            ABox("Moulding left", new Vector3(-3.92f, 2.84f, 0f), new Vector3(0.25f, 0.36f, 8.04f), RestoWainscot, t);
            ABox("Moulding right", new Vector3(3.92f, 2.84f, 0f), new Vector3(0.25f, 0.36f, 8.04f), RestoWainscot, t);
            ABox("Moulding front", new Vector3(0f, 2.88f, -3.9f), new Vector3(8.04f, 0.32f, 0.25f), RestoWainscot, t);
            ABox("Moulding edge back", new Vector3(0f, 2.67f, 3.79f), new Vector3(7.7f, 0.03f, 0.02f), RestoGold, t);
            ABox("Moulding edge left", new Vector3(-3.79f, 2.67f, 0f), new Vector3(0.02f, 0.03f, 7.7f), RestoGold, t);
            ABox("Moulding edge right", new Vector3(3.79f, 2.67f, 0f), new Vector3(0.02f, 0.03f, 7.7f), RestoGold, t);
            ABox("Moulding edge front", new Vector3(0f, 2.715f, -4.03f), new Vector3(8.04f, 0.03f, 0.02f), RestoGold, t);
            foreach (float x in new[] { -3.9f, 3.9f })
            {
                ABox("Post cover", new Vector3(x, 1.5f, -3.9f), new Vector3(0.21f, 3.0f, 0.21f), RestoWainscot, t);
                ABox("Post ring", new Vector3(x, 1.0f, -3.9f), new Vector3(0.23f, 0.04f, 0.23f), RestoGold, t);
            }
        }

        void MenuEasel(Transform t, Vector3 at)
        {
            var e = new GameObject("Menu easel").transform;
            e.SetParent(t, false);
            e.localPosition = at;
            var board = ABox("Easel board", new Vector3(0f, 0.72f, 0f), new Vector3(0.62f, 0.8f, 0.03f), new Color(0.12f, 0.16f, 0.14f), e);
            board.transform.localRotation = Quaternion.Euler(-10f, 0f, 0f);
            var frame = ABox("Easel frame", new Vector3(0f, 0.72f, 0.012f), new Vector3(0.68f, 0.86f, 0.02f), RestoPlank, e);
            frame.transform.localRotation = Quaternion.Euler(-10f, 0f, 0f);
            for (int i = 0; i < 5; i++)
            {
                var line = ABox("Easel chalk", new Vector3(-0.02f * (i % 2), 0.95f - i * 0.11f, -0.025f + (0.95f - i * 0.11f - 0.72f) * 0.17f), new Vector3(0.4f - (i % 3) * 0.08f, 0.025f, 0.005f),
                                i == 0 ? RestoGold : new Color(0.92f, 0.92f, 0.86f), e);
                line.transform.localRotation = Quaternion.Euler(-10f, 0f, 0f);
            }
            foreach (float x in new[] { -0.26f, 0.26f })
            {
                var leg = ABox("Easel leg", new Vector3(x, 0.55f, 0.05f), new Vector3(0.035f, 1.1f, 0.035f), RestoPlank, e);
                leg.transform.localRotation = Quaternion.Euler(-10f, 0f, 0f);
            }
            var back = ABox("Easel back leg", new Vector3(0f, 0.5f, 0.22f), new Vector3(0.035f, 1.0f, 0.035f), RestoPlank, e);
            back.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);
        }

        void DressAnnexWalls(Transform a)
        {
            float cz = (AnnexFrontZ + AnnexBackZ) / 2f;
            WallpaperStrip(a, true, WallIn, AnnexMinX + 0.05f, AnnexMaxX - 0.16f, -1f);
            WallpaperStrip(a, false, AnnexMaxX - 0.16f, AnnexFrontZ + 0.2f, AnnexBackZ - 0.16f, -1f);
            ABox("Moulding back", new Vector3((AnnexMinX + AnnexMaxX) / 2f, 2.84f, AnnexBackZ - 0.08f), new Vector3(AnnexMaxX - AnnexMinX + 0.02f, 0.36f, 0.25f), RestoWainscot, a);
            ABox("Moulding side", new Vector3(AnnexMaxX - 0.08f, 2.84f, cz), new Vector3(0.25f, 0.36f, AnnexBackZ - AnnexFrontZ + 0.02f), RestoWainscot, a);
            ABox("Post cover", new Vector3(AnnexMaxX - 0.09f, 1.5f, AnnexFrontZ + 0.09f), new Vector3(0.2f, 3.0f, 0.2f), RestoWainscot, a);
            ABox("Post ring", new Vector3(AnnexMaxX - 0.09f, 1.0f, AnnexFrontZ + 0.09f), new Vector3(0.22f, 0.04f, 0.22f), RestoGold, a);
            Sconce(a, new Vector3(AnnexMaxX - 0.18f, 2.15f, -0.3f), -1f);
        }

        // ---- the annex's yellow tarp sign becomes a black board with gold letters while you're a restaurant
        Color? annexSignOriginal;
        void RestyleAnnexSign(bool resto)
        {
            if (annexSignText == null) return;
            var r = annexSignText.transform.parent != null ? annexSignText.transform.parent.GetComponent<Renderer>() : null;
            if (r == null) return;
            if (annexSignOriginal == null) annexSignOriginal = r.sharedMaterial.color;
            r.material.color = resto ? RestoBlack : annexSignOriginal.Value;
            if (r.material.HasProperty("_BaseColor")) r.material.SetColor("_BaseColor", r.material.color);
            annexSignText.color = resto ? RestoGold : new Color(0.6f, 0.1f, 0.1f);
        }
    }
}
