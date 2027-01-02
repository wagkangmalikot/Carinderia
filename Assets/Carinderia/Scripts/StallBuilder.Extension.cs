using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Store extension: an annex built onto the right side of the stall (where the basketball court was).
    /// The back half is a kitchen extension (a prep table and a refrigerator), the front half a dining
    /// extension (2 more tables, 6 seats). Each half is its own upgrade; the shell appears with the first one.
    /// Diners walk in through the annex's open front; staff go around the front of the stall's right wall.
    /// </summary>
    public partial class StallBuilder
    {
        // Annex footprint in world space: right of the stall wall (outer face x = 4), same back wall line.
        public const float AnnexMinX = 4.0f, AnnexMaxX = 7.88f, AnnexFrontZ = -3.9f, AnnexBackZ = 4.0f;
        public float AnnexDoorX => 5.95f;          // diners walk in here (between the two annex tables)
        const float StaffPassX = 3.65f;             // staff walk up to the doorway, inside the stall's right wall
        const float StaffPassZ = -4.15f;            // the sidewalk in front of the stall (the restaurant wing's route)
        // The doorway from the dining area into the extension (build_assets.py cuts it: PASS_Y0/Y1/TOP)
        const float PassZ0 = -1.9f, PassZ1 = -0.9f, PassTop = 2.12f;
        const float PassWallX = 3.925f;
        const float KitchenAisleZ = 1.1f;           // in front of the gap that leads to the bodega door
        /// <summary>Wall pieces that fill the doorway until there's an extension behind it.</summary>
        readonly List<GameObject> passFill = new List<GameObject>();

        GameObject PassFillGroup(Transform parent)
        {
            var g = new GameObject("Doorway fill");
            g.transform.SetParent(parent, false);
            passFill.Add(g);
            return g;
        }

        public bool HasAnnexSite { get; private set; }   // only the Blender-model layout has room for it
        public bool KitchenExtShown { get; private set; }
        public bool DiningExtShown { get; private set; }
        public Vector3 OverviewPos { get; private set; }
        public float OverviewSize { get; private set; }
        public int AnnexSeatCount => annexSeats.Count;

        readonly List<GameObject> annexShell = new List<GameObject>();
        readonly List<GameObject> annexKitchen = new List<GameObject>();
        readonly List<GameObject> annexDining = new List<GameObject>();
        readonly List<GameObject> annexLand = new List<GameObject>();   // neighbourhood bits the annex is built over
        readonly List<Seat> annexSeats = new List<Seat>();
        readonly Dictionary<Color, Material> annexMats = new Dictionary<Color, Material>();
        TextMesh annexSignText;

        static readonly Color AnnexCream = new Color(0.96f, 0.9f, 0.76f);
        static readonly Color AnnexTan = new Color(0.84f, 0.7f, 0.52f);
        static readonly Color AnnexGreen = new Color(0.36f, 0.6f, 0.42f);
        static readonly Color AnnexRed = new Color(0.86f, 0.3f, 0.26f);
        static readonly Color AnnexTarp = new Color(0.98f, 0.82f, 0.25f);

        void BuildAnnex(GameManager gm, float floor, Vector3 tableScale, float tableTop, float potY)
        {
            HasAnnexSite = true;
            float cx = (AnnexMinX + AnnexMaxX) / 2f, cz = (AnnexFrontZ + AnnexBackZ) / 2f;
            float w = AnnexMaxX - AnnexMinX, d = AnnexBackZ - AnnexFrontZ;

            // ---- shell: floor, walls, trim, sign ----
            var shell = AnnexGroup("Annex shell", annexShell);
            ABox("Annex floor", new Vector3(cx, floor / 2f, cz), new Vector3(w, floor, d), Concrete, shell);
            ABox("Annex tiles (ink)", new Vector3(cx, floor + 0.001f, cz), new Vector3(w - 0.1f, 0.004f, d - 0.1f), AnnexCream, shell);
            const int tx = 8, tz = 12;
            float tw = (w - 0.1f) / tx, td = (d - 0.1f) / tz;
            for (int ix = 0; ix < tx; ix++)
                for (int iz = 0; iz < tz; iz++)
                    if ((ix + iz) % 2 == 0)
                        ABox("Tile (ink)", new Vector3(AnnexMinX + 0.05f + (ix + 0.5f) * tw, floor + 0.004f, AnnexFrontZ + 0.05f + (iz + 0.5f) * td),
                             new Vector3(tw, 0.004f, td), AnnexTan, shell);

            ABox("Annex back wall", new Vector3(cx, 1.5f, AnnexBackZ - 0.075f), new Vector3(w, 3f, 0.15f), Wall, shell);
            ABox("Annex back wainscot", new Vector3(cx, 0.57f, AnnexBackZ - 0.075f), new Vector3(w, 0.9f, 0.21f), AnnexGreen, shell);
            ABox("Annex side wall", new Vector3(AnnexMaxX - 0.075f, 1.5f, cz), new Vector3(0.15f, 3f, d), Wall, shell);
            ABox("Annex side wainscot", new Vector3(AnnexMaxX - 0.075f, 0.57f, cz), new Vector3(0.21f, 0.9f, d), AnnexGreen, shell);
            ABox("Annex post", new Vector3(AnnexMaxX - 0.09f, 1.5f, AnnexFrontZ + 0.09f), new Vector3(0.18f, 3f, 0.18f), AnnexGreen, shell);
            for (int i = 0; i < 8; i++)   // striped trim like the stall's
            {
                Color c = i % 2 == 0 ? AnnexRed : AnnexCream;
                float x = AnnexMinX + (i + 0.5f) * w / 8f;
                ABox("Trim", new Vector3(x, 2.84f, AnnexBackZ - 0.08f), new Vector3(w / 8f, 0.32f, 0.22f), c, shell);
                // no front beam: from the dining close-up it would hang right over the front chairs
            }
            for (int i = 0; i < 12; i++)
                ABox("Trim", new Vector3(AnnexMaxX - 0.08f, 2.84f, AnnexFrontZ + (i + 0.5f) * d / 12f), new Vector3(0.22f, 0.32f, d / 12f),
                     i % 2 == 0 ? AnnexRed : AnnexCream, shell);
            // Tarp on the back wall, above the spice shelf: readable from the street over the annex.
            var sign = ABox("Annex sign", new Vector3(cx, 2.35f, AnnexBackZ - 0.2f), new Vector3(2.6f, 0.5f, 0.05f), AnnexTarp, shell);
            annexSignText = SignText(sign.transform, 0.04f);
            if (annexSignText != null) signTexts.Add(annexSignText.gameObject);

            // ---- the doorway through the old side wall: a wooden frame round the opening ----
            var passWall = ModelLibrary.FindDeep(root, "PassWall");
            if (passWall != null) passFill.Add(passWall.gameObject);
            var frame = new Color(0.53f, 0.36f, 0.22f);
            foreach (float z in new[] { PassZ0 - 0.045f, PassZ1 + 0.045f })
                ABox("Doorway jamb", new Vector3(PassWallX, PassTop / 2f, z), new Vector3(0.22f, PassTop, 0.09f), frame, shell);
            ABox("Doorway head", new Vector3(PassWallX, PassTop + 0.05f, (PassZ0 + PassZ1) / 2f), new Vector3(0.23f, 0.11f, PassZ1 - PassZ0 + 0.2f), frame, shell);
            ABox("Doorway sill (ink)", new Vector3(PassWallX, floor + 0.008f, (PassZ0 + PassZ1) / 2f), new Vector3(0.22f, 0.012f, PassZ1 - PassZ0), AnnexTan, shell);

            // ---- kitchen extension: a prep table, a spice shelf and the refrigerator ----
            var kitchen = AnnexGroup("Annex kitchen", annexKitchen);
            const float kx = 6.0f;
            annexKitTable = ModelLibrary.Spawn("WorkTable", kitchen, new Vector3(kx, floor, 2.2f), 180f, new Vector3(1.6f, 1f, tableScale.z));
            annexFridge = SpawnFridge(kitchen, new Vector3(7.35f, floor, 2.9f));
            annexKitShelf.Add(ABox("Spice shelf", new Vector3(kx, 1.75f, AnnexBackZ - 0.27f), new Vector3(2f, 0.04f, 0.24f), Wood, kitchen));
            Color[] jars = { AnnexRed, AnnexTarp, AnnexGreen, new Color(0.45f, 0.3f, 0.2f), AnnexCream };
            for (int i = 0; i < jars.Length; i++)
            {
                var jar = Cylinder("Jar", kitchen, new Vector3(kx - 0.8f + i * 0.4f, 1.86f, AnnexBackZ - 0.27f), new Vector3(0.12f, 0.08f, 0.12f), jars[i]);
                Destroy(jar.GetComponent<Collider>());
                ModelLibrary.Swap(jar, "Mesh_Jar");
                annexKitShelf.Add(jar);
            }

            // ---- dining extension: 2 tables x 3 chairs, a doormat at the open front ----
            var dining = AnnexGroup("Annex dining", annexDining);
            ABox("Annex doormat", new Vector3(AnnexDoorX, floor + 0.01f, AnnexFrontZ - 0.45f), new Vector3(0.9f, 0.02f, 0.7f), new Color(0.75f, 0.35f, 0.3f), dining);
            foreach (float t in new[] { 5.0f, 6.9f })
            {
                Vector3 table = new Vector3(t, floor, -0.3f);
                ModelLibrary.Spawn("MonoblocTable", dining, table, 180f, Vector3.one);
                Tables.Add(new DiningTable { center = table });
                int before = Seats.Count, objs = root.childCount;
                AddSeat(new Vector3(t - 0.25f, floor, -0.95f), table, annex: true);
                AddSeat(new Vector3(t + 0.6f, floor, -1.05f), table, annex: true);
                AddSeat(new Vector3(t + 0.25f, floor, 0.35f), table, annex: true);
                for (int i = root.childCount - 1; i >= objs; i--) root.GetChild(i).SetParent(dining, true);   // the chairs
                for (int i = before; i < Seats.Count; i++) { Seats[i].locked = true; annexSeats.Add(Seats[i]); }
            }

            foreach (var go in annexShell) go.SetActive(false);
            foreach (var go in annexKitchen) go.SetActive(false);
            foreach (var go in annexDining) go.SetActive(false);
        }

        /// <summary>The refrigerator model, or a plain box if it isn't there.</summary>
        GameObject SpawnFridge(Transform parent, Vector3 pos)
        {
            var go = ModelLibrary.Spawn("Fridge", parent, pos, 180f, Vector3.one);
            return go != null ? go : Box("Refrigerator", pos + Vector3.up * 0.85f, new Vector3(0.72f, 1.7f, 0.62f), new Color(0.92f, 0.93f, 0.95f), parent);
        }

        /// <summary>The refrigerator stands in the kitchen extension; without one (or once a restaurant turns the
        /// extension into dining) it stands in the back corner of the bodega.</summary>
        void ShowFridge(SaveData d)
        {
            bool inAnnex = HasAnnexSite && d.kitchenExt && !RestoKitchenWanted(d);
            if (annexFridge != null) annexFridge.SetActive(inAnnex);
            if (bodegaFridge != null) bodegaFridge.SetActive(d.HasFridge && !inAnnex);
            FridgeShown = d.HasFridge;
        }

        public bool FridgeShown { get; private set; }

        /// <summary>The court, bench, flower bed and pots that stand where the annex goes (hidden once it's built).</summary>
        void CollectAnnexLand(Transform surroundings)
        {
            if (surroundings == null) return;
            foreach (Transform c in surroundings)
            {
                Vector3 p = c.position;
                if (p.x > AnnexMinX - 0.1f && p.x < 9.5f && p.z > -4.2f && p.z < 4.0f) annexLand.Add(c.gameObject);
            }
        }

        void ApplyExtension(SaveData d)
        {
            if (!HasAnnexSite) return;
            bool any = d.kitchenExt || d.diningExt;
            KitchenExtShown = d.kitchenExt;
            DiningExtShown = d.diningExt;
            foreach (var go in annexShell) if (go != null) go.SetActive(any);
            foreach (var go in passFill) if (go != null) go.SetActive(!any);
            foreach (var go in annexKitchen) if (go != null) go.SetActive(d.kitchenExt);
            foreach (var go in annexDining) if (go != null) go.SetActive(d.diningExt);
            foreach (var go in annexLand) if (go != null) go.SetActive(!any);
            foreach (var s in annexSeats) s.locked = !d.diningExt;
            if (annexSignText != null)   // (a restaurant cooks everything in the main kitchen: the annex is all dining)
                annexSignText.text = d.restaurant && d.diningExt ? "KAINAN" : d.kitchenExt && d.diningExt ? "KUSINA AT KAINAN" : d.diningExt ? "KAINAN" : "KUSINA";

            // Close-ups widen to take in the annex.
            // (Shifted right of centre so the annex clears the column of buttons on the right of the screen.)
            bool annexCooks = d.kitchenExt && !RestoKitchenWanted(d);   // restaurant: the annex stove moved into the kitchen
            KitchenFocus = annexCooks ? new Vector3(2.6f, 1.3f, 2.2f) : new Vector3(0.25f, 1.3f, 2.2f);
            KitchenHalfWidth = annexCooks ? 6.25f : 4.6f;
            DiningFocus = d.diningExt ? new Vector3(3.3f, 0.6f, -0.35f) : new Vector3(0f, 0.6f, -0.35f);
            DiningHalfWidth = d.diningExt ? 6.25f : 3.1f;
            OverviewPos = any ? new Vector3(0.85f, 10f, -11.78f) : new Vector3(0f, 10f, -11.78f);
            OverviewSize = any ? 5.7f : 5.15f;
        }

        /// <summary>Extra corners a staff member walks through to get between the stall and the annex
        /// (through the doorway in the stall's right wall). Empty when no detour is needed.</summary>
        public List<Vector3> StaffRoute(Vector3 from, Vector3 to)
        {
            var wing = WingRoute(from, to);   // the restaurant's dining hall / function room (StallBuilder.Wing.cs)
            if (wing != null) return wing;
            // into / out of the bodega: through the door in the back wall (models layout: the bodega is behind the kitchen)
            float back = StorageMinZ + 0.05f;
            bool fromBodega = UsingModels && from.z > back && from.x < AnnexMinX, toBodega = UsingModels && to.z > back && to.x < AnnexMinX;
            if (fromBodega != toBodega)
            {
                float fy = from.y;
                var aisle = new Vector3(KitchenDoorX, fy, KitchenAisleZ);   // between the stove table and the LPG tank
                var kitchenSide = new Vector3(KitchenDoorX, fy, StorageMinZ - 0.55f);
                var bodegaSide = new Vector3(KitchenDoorX, fy, StorageMinZ + 0.55f);
                var rest = StaffRoute(fromBodega ? aisle : from, toBodega ? aisle : to);   // the annex / hall legs, if any
                var legs2 = new List<Vector3>();
                if (fromBodega) { legs2.Add(bodegaSide); legs2.Add(kitchenSide); legs2.Add(aisle); legs2.AddRange(rest); }
                else { legs2.AddRange(rest); legs2.Add(aisle); legs2.Add(kitchenSide); legs2.Add(bodegaSide); }
                return legs2;
            }
            var legs = new List<Vector3>();
            if (!DiningExtShown && !KitchenExtShown) return legs;
            bool fromAnnex = from.x > AnnexMinX - 0.05f, toAnnex = to.x > AnnexMinX - 0.05f;
            if (fromAnnex == toAnnex) return legs;
            float y = from.y;
            float doorZ = (PassZ0 + PassZ1) / 2f;
            var inside = new[] { new Vector3(StaffPassX, y, laneZ), new Vector3(StaffPassX, y, doorZ) };
            var outside = new[] { new Vector3(AnnexMinX + 0.4f, y, doorZ), new Vector3(AnnexDoorX, y, laneZ) };
            if (toAnnex) { legs.AddRange(inside); legs.AddRange(outside); }
            else { legs.Add(outside[1]); legs.Add(outside[0]); legs.Add(inside[1]); legs.Add(inside[0]); }
            return legs;
        }

        Transform AnnexGroup(string name, List<GameObject> into)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            into.Add(t.gameObject);
            return t;
        }

        /// <summary>A cube with a shared material per colour (the annex has many small pieces) and no collider.</summary>
        GameObject ABox(string name, Vector3 pos, Vector3 scale, Color c, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            if (!annexMats.TryGetValue(c, out var m))
            {
                m = new Material(r.sharedMaterial);
                m.color = c;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                annexMats[c] = m;
            }
            r.sharedMaterial = m;
            BlenderPieces.Apply(go);   // the detailed Blender mesh for this piece, if there is one
            return go;
        }

        /// <summary>Red text on a tarp sign, readable from the street. scale = world size of one TextMesh unit
        /// (a line of 64-pt text is about 6.4 units tall, so 0.04 gives letters about 0.25 m high).</summary>
        static TextMesh SignText(Transform sign, float scale)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) return null;
            var go = new GameObject("Sign text");
            go.transform.SetParent(sign, false);
            go.transform.localPosition = new Vector3(0f, 0f, -0.6f);
            Vector3 s = sign.localScale;
            go.transform.localScale = new Vector3(scale / s.x, scale / s.y, scale / s.z);
            var tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.fontSize = 64;
            tm.characterSize = 1f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(0.6f, 0.1f, 0.1f);
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return tm;
        }
    }
}
