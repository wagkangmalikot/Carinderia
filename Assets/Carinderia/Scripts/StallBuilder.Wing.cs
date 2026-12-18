using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Restaurant growth, after the restaurant (Blender-model layout only):
    ///  - Bigger building: a dining hall wing on the left, past the bodega (x -10.6 .. -6.72). 4 tables / 12 seats,
    ///    dressed like the restaurant (wood floor, green wallpaper, wainscot, moulding, pendant lamps). Diners come
    ///    in through a side door in its left wall (a paved path from the sidewalk); its front is a low planter wall
    ///    so the overview still sees in.
    ///  - 2nd floor: stairs along the hall's back wall up to a function room over the hall (4 tables / 12 seats,
    ///    burgundy wallpaper, chandelier, buffet). From outside the hall gets a tall second storey (cut away at the
    ///    top like the rest of the store) with windows and a FUNCTION ROOM sign. Reservations and parties sit up there.
    /// The upstairs room is only drawn in its own close-up (the camera looks down from above, so in every other view
    /// it would cover the hall); people up there are hidden in the other views too.
    /// Everything is built once and switched on by the upgrades, like the annex.
    /// </summary>
    public partial class StallBuilder
    {
        public const float WingMinX = -10.6f, WingMaxX = -6.72f, WingFrontZ = -3.9f, WingBackZ = 2.6f;
        public const float UpLift = 3.3f;                 // the function room's floor is this much above the hall's
        const float WingDoorOutX = -11.05f;               // just outside the hall's side door (diners' doorX)
        const float WingInX = -10.35f;                    // just inside it
        const float WingDoorZ0 = -2.3f, WingDoorZ1 = -1.2f;
        const float StairZ = 2.15f, StairLowX = -10.3f, StairHighX = -7.3f;

        public bool HasWingSite { get; private set; }
        public bool WingShown { get; private set; }
        public bool UpstairsShown { get; private set; }
        public float UpFloorY => floorY + UpLift;
        public Vector3 HallFocus => new Vector3((WingMinX + WingMaxX) / 2f, 0.6f, -1.2f);
        public Vector3 UpFocus => new Vector3((WingMinX + WingMaxX) / 2f, UpFloorY + 0.6f, -1.2f);
        public float HallHalfWidth => 2.9f;
        /// <summary>Reservations / parties: take a function room seat when one is free.</summary>
        public bool PreferUpstairs;

        GameObject wingGround, wingStairs, upOutside, upInside;
        readonly List<Seat> wingSeats = new List<Seat>();
        readonly List<Seat> upSeats = new List<Seat>();
        readonly List<GameObject> wingLand = new List<GameObject>();

        static readonly Color FunctionPaper = new Color(0.42f, 0.1f, 0.14f);
        static readonly Color FunctionStripe = new Color(0.78f, 0.62f, 0.32f);

        void ResetWing()
        {
            wingGround = wingStairs = upOutside = upInside = null;
            wingSeats.Clear(); upSeats.Clear(); wingLand.Clear();
            HasWingSite = WingShown = UpstairsShown = false;
            PreferUpstairs = false;
            floorHidden.Clear(); floorOff.Clear();
        }

        // ================================================================== build
        void BuildWing(float floor)
        {
            HasWingSite = true;
            float cx = (WingMinX + WingMaxX) / 2f, cz = (WingFrontZ + WingBackZ) / 2f;
            float w = WingMaxX - WingMinX, d = WingBackZ - WingFrontZ;

            // ---------------- ground floor: the dining hall ----------------
            wingGround = new GameObject("Dining hall");
            wingGround.transform.SetParent(root, false);
            var g = wingGround.transform;
            ABox("Hall slab", new Vector3(cx, floor / 2f, cz), new Vector3(w, floor, d), Concrete, g);
            RestoFloor(g, WingMinX + 0.08f, WingMaxX - 0.06f, WingFrontZ + 0.02f, WingBackZ - 0.08f);
            const float wallH = 3.0f, t = 0.15f;
            // left wall with the side door
            ABox("Hall wall L", new Vector3(WingMinX, wallH / 2f, (WingFrontZ + WingDoorZ0) / 2f), new Vector3(t, wallH, WingDoorZ0 - WingFrontZ), Wall, g);
            ABox("Hall wall L", new Vector3(WingMinX, wallH / 2f, (WingDoorZ1 + WingBackZ) / 2f), new Vector3(t, wallH, WingBackZ - WingDoorZ1), Wall, g);
            ABox("Hall wall over door", new Vector3(WingMinX, (2.15f + wallH) / 2f, (WingDoorZ0 + WingDoorZ1) / 2f), new Vector3(t, wallH - 2.15f, WingDoorZ1 - WingDoorZ0), Wall, g);
            foreach (float z in new[] { WingDoorZ0, WingDoorZ1 })
                ABox("Hall door jamb", new Vector3(WingMinX, 1.08f, z), new Vector3(0.24f, 2.16f, 0.1f), RestoGold, g);
            ABox("Hall door head", new Vector3(WingMinX, 2.17f, (WingDoorZ0 + WingDoorZ1) / 2f), new Vector3(0.24f, 0.08f, WingDoorZ1 - WingDoorZ0 + 0.1f), RestoGold, g);
            ABox("Hall wall back", new Vector3(cx, wallH / 2f, WingBackZ), new Vector3(w + t, wallH, t), Wall, g);
            ABox("Hall wall R", new Vector3(WingMaxX, wallH / 2f, cz), new Vector3(0.12f, wallH, d), Wall, g);
            // low planter wall at the front (the overview looks over it), with a hedge
            ABox("Hall planter", new Vector3(cx, 0.38f, WingFrontZ), new Vector3(w, 0.76f, 0.24f), RestoWainscot, g);
            ABox("Hall planter rail", new Vector3(cx, 0.77f, WingFrontZ), new Vector3(w + 0.04f, 0.04f, 0.28f), RestoGold, g);
            ABox("Hall hedge", new Vector3(cx, 0.9f, WingFrontZ), new Vector3(w - 0.3f, 0.22f, 0.18f), new Color(0.24f, 0.5f, 0.27f), g);
            foreach (float x in new[] { WingMinX, WingMaxX })
            {
                ABox("Hall post", new Vector3(x, wallH / 2f, WingFrontZ), new Vector3(0.22f, wallH, 0.22f), RestoWainscot, g);
                ABox("Hall post ring", new Vector3(x, 1.0f, WingFrontZ), new Vector3(0.24f, 0.04f, 0.24f), RestoGold, g);
            }
            // inside: wainscot + rail, wallpaper, moulding, sconces, pictures
            float inL = WingMinX + 0.1f, inR = WingMaxX - 0.08f, inB = WingBackZ - 0.1f;
            RestoWall(g, new Vector3(inL, 0f, (WingFrontZ + WingDoorZ0) / 2f), new Vector3(0.04f, 0f, WingDoorZ0 - WingFrontZ - 0.2f));
            RestoWall(g, new Vector3(inL, 0f, (WingDoorZ1 + inB) / 2f), new Vector3(0.04f, 0f, inB - WingDoorZ1));
            RestoWall(g, new Vector3(cx, 0f, inB), new Vector3(w - 0.2f, 0f, 0.04f));
            RestoWall(g, new Vector3(inR, 0f, cz), new Vector3(0.04f, 0f, d - 0.3f));
            WallpaperStrip(g, false, inL - 0.02f, WingFrontZ + 0.2f, WingDoorZ0, 1f);
            WallpaperStrip(g, false, inL - 0.02f, WingDoorZ1, inB, 1f);
            WallpaperStrip(g, true, inB + 0.02f, inL, inR, -1f);
            WallpaperStrip(g, false, inR + 0.02f, WingFrontZ + 0.2f, inB, -1f);
            ABox("Hall moulding back", new Vector3(cx, 2.84f, WingBackZ), new Vector3(w + 0.2f, 0.36f, 0.25f), RestoWainscot, g);
            ABox("Hall moulding L", new Vector3(WingMinX, 2.84f, cz), new Vector3(0.25f, 0.36f, d), RestoWainscot, g);
            ABox("Hall moulding R", new Vector3(WingMaxX, 2.84f, cz), new Vector3(0.25f, 0.36f, d), RestoWainscot, g);
            foreach (float z in new[] { -3.0f, 0.4f }) Sconce(g, new Vector3(inL, 2.15f, z), 1f);
            Sconce(g, new Vector3(inR, 2.15f, -2.0f), -1f);
            Frame(g, new Vector3(inR - 0.02f, 1.65f, 0.6f), true, new Color(0.85f, 0.55f, 0.3f));
            Frame(g, new Vector3(-9.0f, 1.75f, inB - 0.02f), false, new Color(0.35f, 0.6f, 0.75f));
            Plant(g, new Vector3(WingMaxX - 0.4f, 0f, WingBackZ - 0.45f));
            // outside: a paved path from the sidewalk to the side door, a doormat and a standing sign
            ABox("Hall path (ink)", new Vector3(WingDoorOutX - 0.05f, 0.012f, (-4.3f + WingDoorZ1) / 2f), new Vector3(0.9f, 0.02f, WingDoorZ1 + 4.3f), new Color(0.82f, 0.6f, 0.48f), g);
            ABox("Hall doormat", new Vector3(WingMinX - 0.35f, 0.03f, (WingDoorZ0 + WingDoorZ1) / 2f), new Vector3(0.5f, 0.02f, 0.9f), ClothRunner, g);
            var post = ABox("Hall sign post", new Vector3(WingDoorOutX - 0.6f, 0.6f, -4.35f), new Vector3(0.06f, 1.2f, 0.06f), RestoWainscot, g);
            var board = ABox("Hall sign", new Vector3(WingDoorOutX - 0.6f, 1.35f, -4.38f), new Vector3(1.3f, 0.42f, 0.04f), RestoBlack, g);
            var tm = SignText(board.transform, 0.022f);
            if (tm != null) { tm.text = "DINING HALL >"; tm.color = RestoGold; signTexts.Add(tm.gameObject); }

            // 4 tables, 3 chairs each (the walking lane runs between the two rows, like the main dining room)
            foreach (var (tx, tz) in new[] { (-9.6f, -2.9f), (-7.8f, -2.9f), (-9.6f, -0.6f), (-7.8f, -0.6f) })
                AddWingTable(g, new Vector3(tx, floor, tz), null, wingSeats);
            foreach (var tb in new[] { -9.6f, -7.8f })
                foreach (var tz in new[] { -2.9f, -0.6f })
                    PendantLamp(g, new Vector3(tb, floor + 1.99f, tz));

            // ---------------- the stairs (with the 2nd floor) ----------------
            wingStairs = new GameObject("Hall stairs");
            wingStairs.transform.SetParent(root, false);
            var s = wingStairs.transform;
            const int steps = 14;
            float run = (StairHighX - StairLowX) / steps, rise = UpLift / steps;
            for (int i = 0; i < steps; i++)
            {
                float top = floor + (i + 1) * rise;
                ABox("Stair", new Vector3(StairLowX + (i + 0.5f) * run, top / 2f, StairZ), new Vector3(run + 0.01f, top, 0.8f), RestoPlank, s);
                ABox("Stair nosing", new Vector3(StairLowX + (i + 0.5f) * run, top + 0.005f, StairZ - 0.38f), new Vector3(run, 0.012f, 0.05f), RestoGold, s);
            }
            float len = Mathf.Sqrt((StairHighX - StairLowX) * (StairHighX - StairLowX) + UpLift * UpLift);
            float ang = Mathf.Atan2(UpLift, StairHighX - StairLowX) * Mathf.Rad2Deg;
            var rail = ABox("Stair rail", new Vector3((StairLowX + StairHighX) / 2f, floor + UpLift / 2f + 0.9f, StairZ - 0.42f), new Vector3(len, 0.05f, 0.05f), RestoGold, s);
            rail.transform.localRotation = Quaternion.Euler(0f, 0f, ang);
            for (int i = 0; i <= 5; i++)
            {
                float x = Mathf.Lerp(StairLowX + 0.1f, StairHighX - 0.1f, i / 5f);
                float y0 = floor + (x - StairLowX) / (StairHighX - StairLowX) * UpLift;
                ABox("Stair baluster", new Vector3(x, y0 + 0.45f, StairZ - 0.42f), new Vector3(0.04f, 0.9f, 0.04f), RestoWainscot, s);
            }

            // ---------------- 2nd storey outside (always drawn when built; cut away at the top) ----------------
            upOutside = new GameObject("Hall 2F outside");
            upOutside.transform.SetParent(root, false);
            var o = upOutside.transform;
            const float upTop = 6.4f;
            float uh = upTop - wallH, uy = (wallH + upTop) / 2f;
            ABox("2F wall L", new Vector3(WingMinX, uy, cz), new Vector3(t, uh, d), Wall, o);
            ABox("2F wall back", new Vector3(cx, uy, WingBackZ), new Vector3(w + t, uh, t), Wall, o);
            ABox("2F wall R", new Vector3(WingMaxX, uy, cz), new Vector3(0.12f, uh, d), Wall, o);
            ABox("2F floor band", new Vector3(cx, wallH + 0.2f, WingFrontZ), new Vector3(w + 0.22f, 0.4f, 0.24f), RestoWainscot, o);   // low: the overview sees over it
            ABox("2F floor band trim", new Vector3(cx, wallH + 0.41f, WingFrontZ - 0.01f), new Vector3(w + 0.22f, 0.03f, 0.25f), RestoGold, o);
            foreach (float x in new[] { WingMinX, WingMaxX })
                ABox("2F post", new Vector3(x, uy, WingFrontZ), new Vector3(0.22f, uh, 0.22f), RestoWainscot, o);
            ABox("2F parapet back", new Vector3(cx, upTop + 0.12f, WingBackZ), new Vector3(w + 0.3f, 0.24f, 0.28f), RestoWainscot, o);
            ABox("2F parapet L", new Vector3(WingMinX, upTop + 0.12f, cz), new Vector3(0.28f, 0.24f, d + 0.1f), RestoWainscot, o);
            ABox("2F parapet R", new Vector3(WingMaxX, upTop + 0.12f, cz), new Vector3(0.28f, 0.24f, d + 0.1f), RestoWainscot, o);
            foreach (float z in new[] { -2.6f, -0.6f, 1.2f })   // windows on the street side of the left wall
            {
                ABox("2F window frame", new Vector3(WingMinX - 0.08f, wallH + 1.7f, z), new Vector3(0.03f, 1.2f, 0.9f), RestoGold, o);
                ABox("2F window glass (ink)", new Vector3(WingMinX - 0.095f, wallH + 1.7f, z), new Vector3(0.02f, 1.06f, 0.76f), new Color(0.6f, 0.8f, 0.95f), o);
            }
            // the sign, high on the back wall's inner face (seen from the street over the cut-away front)
            var fs = ABox("Function room sign", new Vector3(cx, upTop - 0.55f, WingBackZ - 0.1f), new Vector3(3.0f, 0.55f, 0.05f), RestoBlack, o);
            ABox("Function room sign trim", new Vector3(cx, upTop - 0.55f, WingBackZ - 0.075f), new Vector3(3.1f, 0.65f, 0.02f), RestoGold, o);
            var ftm = SignText(fs.transform, 0.03f);
            if (ftm != null) { ftm.text = "FUNCTION ROOM  2F"; ftm.color = RestoGold; signTexts.Add(ftm.gameObject); }

            // ---------------- 2nd floor inside: the function room (drawn only in its own close-up) ----------------
            upInside = new GameObject("Function room");
            upInside.transform.SetParent(root, false);
            var u = upInside.transform;
            float uf = floor + UpLift;   // its floor surface
            const float slab = 0.16f;
            // the slab, with the stair opening along the back wall (x StairLowX-0.3 .. StairHighX, z > 1.72)
            float holeZ = StairZ - 0.43f;
            ABox("2F slab", new Vector3(cx, uf - slab / 2f, (WingFrontZ + holeZ) / 2f), new Vector3(w, slab, holeZ - WingFrontZ), Concrete, u);
            ABox("2F slab landing", new Vector3((StairHighX + WingMaxX) / 2f, uf - slab / 2f, (holeZ + WingBackZ) / 2f), new Vector3(WingMaxX - StairHighX, slab, WingBackZ - holeZ), Concrete, u);
            UpPlanks(u, WingMinX + 0.08f, WingMaxX - 0.06f, WingFrontZ + 0.02f, holeZ, uf);
            UpPlanks(u, StairHighX, WingMaxX - 0.06f, holeZ, WingBackZ - 0.08f, uf);
            // stair-well railing
            ABox("2F well rail", new Vector3((WingMinX + StairHighX) / 2f, uf + 0.9f, holeZ), new Vector3(StairHighX - WingMinX, 0.05f, 0.05f), RestoGold, u);
            for (float x = WingMinX + 0.3f; x < StairHighX; x += 0.5f)
                ABox("2F well baluster", new Vector3(x, uf + 0.45f, holeZ), new Vector3(0.04f, 0.9f, 0.04f), RestoWainscot, u);
            // walls: wainscot + burgundy wallpaper, gold rail
            foreach (var (at, size) in new[] {
                         (new Vector3(inL, 0f, cz), new Vector3(0.04f, 0f, d - 0.2f)),
                         (new Vector3(cx, 0f, inB), new Vector3(w - 0.2f, 0f, 0.04f)),
                         (new Vector3(inR, 0f, cz), new Vector3(0.04f, 0f, d - 0.3f)) })
            {
                ABox("2F wainscot", new Vector3(at.x, uf + 0.55f, at.z), new Vector3(size.x, 1.1f, size.z), RestoWainscot, u);
                bool alongX = size.x > size.z;
                ABox("2F rail", new Vector3(at.x, uf + 1.12f, at.z), alongX ? new Vector3(size.x, 0.05f, 0.07f) : new Vector3(0.07f, 0.05f, size.z), RestoGold, u);
            }
            UpWallpaper(u, false, inL - 0.02f, WingFrontZ + 0.2f, inB, 1f, uf);
            UpWallpaper(u, true, inB + 0.02f, inL, inR, -1f, uf);
            UpWallpaper(u, false, inR + 0.02f, WingFrontZ + 0.2f, inB, -1f, uf);
            // a glass balustrade along the open front
            ABox("2F balustrade glass (ink)", new Vector3(cx, uf + 0.5f, WingFrontZ + 0.05f), new Vector3(w - 0.2f, 0.9f, 0.02f), new Color(0.78f, 0.9f, 0.95f), u);
            ABox("2F balustrade rail", new Vector3(cx, uf + 0.97f, WingFrontZ + 0.05f), new Vector3(w - 0.2f, 0.05f, 0.07f), RestoGold, u);
            // banner, chandelier, buffet
            var banner = ABox("2F banner", new Vector3(-9.2f, uf + 1.95f, inB - 0.03f), new Vector3(1.9f, 0.45f, 0.02f), RestoCream, u);
            var btm = SignText(banner.transform, 0.02f);
            if (btm != null) { btm.text = "FUNCTION ROOM"; btm.color = FunctionPaper; }
            var crown = Cylinder("Chandelier", u, new Vector3(cx, uf + 2.35f, -1.75f), new Vector3(0.5f, 0.04f, 0.5f), RestoGold);
            Destroy(crown.GetComponent<Collider>());
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(b.GetComponent<Collider>());
                b.name = "Chandelier bulb";
                b.transform.SetParent(u, false);
                b.transform.localPosition = new Vector3(cx + Mathf.Cos(a) * 0.3f, uf + 2.25f, -1.75f + Mathf.Sin(a) * 0.3f);
                b.transform.localScale = Vector3.one * 0.08f;
                var m = b.GetComponent<Renderer>().material;
                m.color = RestoBulb; m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", RestoBulb);
            }
            ABox("Buffet", new Vector3(WingMaxX - 0.4f, uf + 0.4f, -3.0f), new Vector3(0.5f, 0.8f, 1.3f), RestoWainscot, u);
            ABox("Buffet cloth", new Vector3(WingMaxX - 0.4f, uf + 0.81f, -3.0f), new Vector3(0.56f, 0.02f, 1.36f), ClothLinen, u);
            for (int i = 0; i < 3; i++)
            {
                var dish = Cylinder("Chafing dish", u, new Vector3(WingMaxX - 0.4f, uf + 0.9f, -3.45f + i * 0.45f), new Vector3(0.3f, 0.07f, 0.3f), new Color(0.78f, 0.8f, 0.83f));
                Destroy(dish.GetComponent<Collider>());
            }
            // 4 tables up here
            var stairLegs = UpstairsLegs(true);
            foreach (var (tx, tz) in new[] { (-9.65f, -2.9f), (-8.15f, -2.9f), (-9.65f, -0.6f), (-8.15f, -0.6f) })
                AddWingTable(u, new Vector3(tx, uf, tz), stairLegs, upSeats);
            foreach (var tb in new[] { -9.65f, -8.15f })
                foreach (var tz in new[] { -2.9f, -0.6f })
                    PendantLamp(u, new Vector3(tb, uf + 1.99f, tz));

            wingGround.SetActive(false);
            wingStairs.SetActive(false);
            upOutside.SetActive(false);
            upInside.SetActive(false);
        }

        /// <summary>Corners between the hall's lane and the function room's lane, up the stairs (or down: reversed).</summary>
        List<Vector3> UpstairsLegs(bool up)
        {
            float fy = floorY, uy = UpFloorY;
            var legs = new List<Vector3>
            {
                new Vector3(WingInX - 0.05f, fy, laneZ),
                new Vector3(WingInX - 0.05f, fy, StairZ),
                new Vector3(StairHighX + 0.05f, uy, StairZ),
                new Vector3(WingMaxX - 0.32f, uy, StairZ - 0.75f),
                new Vector3(WingMaxX - 0.32f, uy, laneZ),
            };
            if (!up) legs.Reverse();
            return legs;
        }

        void AddWingTable(Transform parent, Vector3 table, List<Vector3> prefix, List<Seat> into)
        {
            ModelLibrary.Spawn("MonoblocTable", parent, table, 180f, Vector3.one);
            var dt = new DiningTable { center = table };
            Tables.Add(dt);
            foreach (var off in new[] { new Vector3(-0.25f, 0f, -0.65f), new Vector3(0.6f, 0f, -0.75f), new Vector3(0.25f, 0f, 0.65f) })
            {
                Vector3 pos = table + off;
                Vector3 dd = table - pos;
                float yaw = Mathf.Atan2(dd.x, dd.z) * Mathf.Rad2Deg;
                ModelLibrary.Spawn("MonoblocChair", parent, pos, yaw, Vector3.one);
                var seat = new Seat { position = pos, yaw = yaw, tableCenter = table, approach = new List<Vector3>(), table = dt, doorX = WingDoorOutX, locked = true };
                seat.upstairs = prefix != null;
                dt.seats.Add(seat);
                if (prefix != null) seat.approach.AddRange(prefix);
                float y = table.y;
                bool laneSide = (pos.z - table.z) * (laneZ - table.z) > 0f;   // between the table and the lane: straight in
                if (laneSide) seat.approach.Add(new Vector3(pos.x, y, laneZ));
                else
                {
                    float side = table.x + 0.85f * (pos.x >= table.x ? 1f : -1f);
                    seat.approach.Add(new Vector3(side, y, laneZ));
                    seat.approach.Add(new Vector3(side, y, pos.z));
                }
                Seats.Add(seat);
                into.Add(seat);
            }
        }

        void PendantLamp(Transform parent, Vector3 at)
        {
            if (ModelLibrary.Spawn("Prop_PendantLamp", parent, at, 0f, Vector3.one) == null)
                ABox("Lamp shade", at + Vector3.up * 0.09f, new Vector3(0.34f, 0.12f, 0.34f), new Color(0.15f, 0.32f, 0.22f), parent);
            var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(b.GetComponent<Collider>());
            b.name = "Lamp bulb";
            b.transform.SetParent(parent, false);
            b.transform.localPosition = at;
            b.transform.localScale = Vector3.one * 0.12f;
            ModelLibrary.Swap(b, "Mesh_Bulb");
            var m = b.GetComponent<Renderer>().material;
            m.color = RestoBulb; m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", RestoBulb);
        }

        void UpPlanks(Transform parent, float minX, float maxX, float minZ, float maxZ, float y)
        {
            float w = maxX - minX, d = maxZ - minZ;
            int n = Mathf.Max(2, Mathf.RoundToInt(w / 0.32f));
            float pw = w / n;
            for (int i = 0; i < n; i++)
                ABox("Plank (ink)", new Vector3(minX + (i + 0.5f) * pw, y + 0.004f, (minZ + maxZ) / 2f), new Vector3(pw - 0.012f, 0.0008f, d), i % 2 == 0 ? RestoPlank : RestoPlankDark, parent);
        }

        void UpWallpaper(Transform t, bool alongX, float wallPos, float from, float to, float inward, float floorAt)
        {
            float low = floorAt + 1.15f, high = floorAt + 2.75f;
            float len = to - from, mid = (from + to) / 2f, h = high - low, y = (low + high) / 2f;
            Vector3 At(float along, float inset) => alongX ? new Vector3(along, y, wallPos + inward * inset) : new Vector3(wallPos + inward * inset, y, along);
            Vector3 Size(float along) => alongX ? new Vector3(along, h, 0.008f) : new Vector3(0.008f, h, along);
            ABox("2F wallpaper", At(mid, 0f), Size(len), FunctionPaper, t);
            for (float a = from + 0.3f; a < to - 0.05f; a += 0.6f)
                ABox("2F pinstripe (ink)", At(a, 0.006f), Size(0.014f), FunctionStripe, t);
        }

        /// <summary>The houses / trees that stand where the hall goes (hidden once it's built).</summary>
        void CollectWingLand(Transform surroundings)
        {
            if (surroundings == null) return;
            foreach (Transform c in surroundings)
            {
                Vector3 p = c.position;
                if (p.x > WingMinX - 1.4f && p.x < WingMaxX + 0.05f && p.z > -4.3f && p.z < WingBackZ + 0.6f) wingLand.Add(c.gameObject);
            }
        }

        // ================================================================== apply
        void ApplyWing(SaveData d)
        {
            if (!HasWingSite) return;
            WingShown = d.restaurant && d.bigBuilding;
            UpstairsShown = WingShown && d.secondFloor;
            wingGround.SetActive(WingShown);
            wingStairs.SetActive(UpstairsShown);
            upOutside.SetActive(UpstairsShown);
            if (!UpstairsShown) upInside.SetActive(false);
            foreach (var go in wingLand) if (go != null) go.SetActive(!WingShown);
            foreach (var s in wingSeats) s.locked = !WingShown;
            foreach (var s in upSeats) s.locked = !UpstairsShown;
            if (WingShown)
            {   // the overview takes in the hall too (the left buttons cover the far left of the screen)
                OverviewPos = new Vector3(d.AnyExtension ? -0.8f : -1.6f, 10f, -11.78f);
                OverviewSize = 6.2f;
            }
            viewShown = null;   // re-check what each view shows
        }

        // ================================================================== per view
        // The function room is only drawn in its own close-up; anyone up there is hidden in the other views.
        readonly Dictionary<Component, bool> floorHidden = new Dictionary<Component, bool>();
        float floorRecheck;

        void UpdateFloors(CameraView v)
        {
            if (!UpstairsShown || upInside == null) return;
            bool up = v == CameraView.Upstairs;
            if (upInside.activeSelf != up) { upInside.SetActive(up); floorRecheck = 0f; }
            bool outside = v != CameraView.Hall;   // the 2nd storey's walls would block the hall close-up
            if (upOutside != null && upOutside.activeSelf != outside) upOutside.SetActive(outside);
            bool force = Time.unscaledTime >= floorRecheck;   // models get swapped (sitting down): re-apply now and then
            if (force) floorRecheck = Time.unscaledTime + 0.5f;
            var gm = GameManager.Instance;
            if (gm != null && gm.Spawner != null)
                foreach (var c in gm.Spawner.Active) if (c != null) HideIfUpstairs(c, up, force);
            foreach (var kv in staff) if (kv.Value != null) HideIfUpstairs(kv.Value, up, force);
            if (Owner != null) HideIfUpstairs(Owner, up, force);
        }

        // only the renderers switched off here are switched back on (the game hides some itself)
        readonly Dictionary<Component, List<Renderer>> floorOff = new Dictionary<Component, List<Renderer>>();

        void HideIfUpstairs(Component who, bool viewingUp, bool force)
        {
            bool hide = !viewingUp && who.transform.position.y > floorY + UpLift * 0.6f;
            if (!force && floorHidden.TryGetValue(who, out bool was) && was == hide) return;
            floorHidden[who] = hide;
            if (!floorOff.TryGetValue(who, out var off)) floorOff[who] = off = new List<Renderer>();
            if (hide)
            {
                foreach (var r in who.GetComponentsInChildren<Renderer>(true))
                    if (r.enabled) { r.enabled = false; off.Add(r); }
            }
            else
            {
                foreach (var r in off) if (r != null) r.enabled = true;
                off.Clear();
            }
        }

        public bool IsUpstairs(Vector3 p) => UpstairsShown && p.y > floorY + UpLift * 0.6f;
        bool InWing(Vector3 p) => WingShown && p.x < WingMaxX + 0.05f && p.x > WingMinX - 0.3f && p.z > WingFrontZ - 0.2f && p.z < WingBackZ + 0.2f;

        /// <summary>Staff walking between the stall and the hall: out the dining entrance, along the sidewalk and in
        /// through the hall's side door (and up / down the stairs). Null when no hall legs are needed.</summary>
        List<Vector3> WingRoute(Vector3 from, Vector3 to)
        {
            if (!WingShown) return null;
            bool fw = InWing(from), tw = InWing(to);
            float y = floorY;
            if (fw && tw)
            {
                bool fu = IsUpstairs(from), tu = IsUpstairs(to);
                return fu == tu ? new List<Vector3>() : UpstairsLegs(tu);
            }
            if (!fw && !tw) return null;
            var inside = new Vector3(WingInX, y, laneZ);
            var outside = new Vector3(WingDoorOutX, y, laneZ);
            var outFront = new Vector3(WingDoorOutX, y, StaffPassZ);
            var stallFront = new Vector3(DiningDoorX, y, StaffPassZ);
            var stallLane = new Vector3(DiningDoorX, y, laneZ);
            var legs = new List<Vector3>();
            if (fw)
            {
                if (IsUpstairs(from)) legs.AddRange(UpstairsLegs(false));
                legs.AddRange(new[] { inside, outside, outFront, stallFront, stallLane });
                legs.AddRange(StaffRoute(stallLane, to));
            }
            else
            {
                legs.AddRange(StaffRoute(from, stallLane));
                legs.AddRange(new[] { stallLane, stallFront, outFront, outside, inside });
                if (IsUpstairs(to)) legs.AddRange(UpstairsLegs(true));
            }
            return legs;
        }

        /// <summary>Seat choice with the function room preference (reservations and parties go upstairs).</summary>
        bool SeatAllowed(Seat s) => !PreferUpstairs || !UpstairsShown || s.upstairs || !upSeats.Exists(u => u.Free);
    }
}
