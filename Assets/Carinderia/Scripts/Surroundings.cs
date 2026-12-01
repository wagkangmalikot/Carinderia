using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// The barangay around the stall: a row of colourful houses behind it, a sari-sari store and houses on the sides,
    /// mango and coconut trees, electric posts with sagging wires, a concrete fence with potted plants, a little
    /// basketball hoop, and green hills far away. Built from simple shapes with shared materials (statically batched)
    /// and the same ink outline, so it stays cheap on phones. Only placed where it can't block the camera
    /// (behind the stall and at the sides; the camera looks in from the street side).
    /// </summary>
    public static class Surroundings
    {
        static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();
        static Material baseMat;
        static Transform root;

        static readonly Color[] Walls =
        {
            new Color(0.98f, 0.78f, 0.42f), new Color(0.48f, 0.8f, 0.72f), new Color(0.96f, 0.58f, 0.52f),
            new Color(0.58f, 0.66f, 0.92f), new Color(0.98f, 0.88f, 0.5f), new Color(0.66f, 0.84f, 0.48f),
        };
        static readonly Color[] Roofs =
        {
            new Color(0.78f, 0.3f, 0.26f), new Color(0.35f, 0.5f, 0.68f), new Color(0.5f, 0.62f, 0.5f), new Color(0.62f, 0.64f, 0.66f),
        };
        static readonly Color Leaf = new Color(0.4f, 0.68f, 0.36f), LeafDark = new Color(0.3f, 0.56f, 0.3f);
        static readonly Color Trunk = new Color(0.52f, 0.36f, 0.24f), Concrete = new Color(0.82f, 0.8f, 0.76f);
        static readonly Color Window = new Color(0.28f, 0.34f, 0.4f), Frame = new Color(0.98f, 0.98f, 0.95f);

        public static Transform Build(Transform parent, float floorY)
        {
            root = new GameObject("Surroundings").transform;
            root.SetParent(parent, false);
            var rnd = new System.Random(7);   // same neighbourhood every time

            // Row of houses behind the stall
            float x = -12.5f;
            int i = 0;
            while (x < 12.5f)
            {
                float w = 2.8f + (float)rnd.NextDouble() * 1.2f;
                House(new Vector3(x + w / 2f, 0f, 8.6f + (i % 2) * 0.6f), w, 2.6f + (i % 3) * 0.55f, Walls[i % Walls.Length],
                      Roofs[(i * 3) % Roofs.Length], i % 3 == 1);
                x += w + 0.35f;
                i++;
            }

            // Across the street (what you see behind the customers in the counter view). Kept low and far back
            // so in the zoomed-out view they never hide the street or the line of customers.
            Box(new Vector3(0f, 0.06f, -8.25f), new Vector3(40f, 0.12f, 0.5f), Concrete);                   // far curb
            Box(new Vector3(0f, 0.04f, -9.4f), new Vector3(40f, 0.08f, 2.1f), new Color(0.86f, 0.62f, 0.5f)); // pavers
            x = -15f;
            int j = 0;
            while (x < 15f)
            {
                float w = 3f + (float)rnd.NextDouble() * 1.4f;
                Vector3 at = new Vector3(x + w / 2f, 0f, -11.3f - (j % 2) * 0.35f);
                if (j % 4 == 1) Panaderya(at, w);
                else House(at, w, 2.6f + (j % 3) * 0.25f, Walls[(j + 2) % Walls.Length], Roofs[(j + 1) % Roofs.Length], false, 180f);
                x += w + 0.45f;
                j++;
            }
            foreach (float tx in new[] { -9.8f, 1.2f, 10.6f }) Mango(new Vector3(tx, 0f, -14.2f), 1.05f);
            // low things on the far sidewalk: these fill the counter view behind the customers
            FruitStand(new Vector3(-3.2f, 0f, -9.4f));
            var cart = ModelLibrary.Spawn("Kariton", root, new Vector3(4.6f, 0f, -9.3f), 200f, Vector3.one);   // fishball cart
            if (cart != null) foreach (var c in cart.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            Bench(new Vector3(0.9f, 0f, -9.5f));
            Bench(new Vector3(8.4f, 0f, -9.5f));
            foreach (float px in new[] { -7.6f, -5.6f, 2.6f, 6.6f, 10.2f }) Pot(new Vector3(px, 0f, -9.3f));
            ParkedBike(new Vector3(-0.9f, 0f, -9.4f));

            // Concrete fence with plants along the back of the stall's lot
            Box(new Vector3(0f, 0.45f, 5.6f), new Vector3(24f, 0.9f, 0.18f), Concrete);
            Box(new Vector3(0f, 0.93f, 5.6f), new Vector3(24f, 0.08f, 0.26f), Concrete * 0.92f);
            for (float px = -11f; px <= 11f; px += 2.2f)
            {
                if (Mathf.Abs(px) < 4.6f) continue;   // the stall sits in front of this stretch
                Pot(new Vector3(px, 0f, 5.25f));
            }

            // Left side, past the storage room: sari-sari store, a house, and a little backyard with laundry
            SariSari(new Vector3(-10.4f, 0f, 0.6f));
            House(new Vector3(-10.6f, 0f, -3.4f), 3f, 2.8f, Walls[3], Roofs[0], false, 90f);
            Patch(new Vector3(-8.1f, 0f, 0.3f), new Vector3(1.9f, 0f, 6.2f), new Color(0.5f, 0.72f, 0.4f));   // grass yard
            Clothesline(new Vector3(-8.1f, 0f, -1.6f), new Vector3(-8.1f, 0f, 2.4f));
            FlowerBed(new Vector3(-7.4f, 0f, 3.7f), 1.4f);
            FlowerBed(new Vector3(-8.8f, 0f, -3.9f), 1.2f);
            WaterDrum(new Vector3(-7.3f, 0f, -2.6f));
            WaterDrum(new Vector3(-7.0f, 0f, -2.0f));
            Banana(new Vector3(-9.0f, 0f, 3.6f));

            // Right side: house, a painted basketball half-court, a parked tricycle, plants and a bench
            House(new Vector3(10.4f, 0f, 1.6f), 3.2f, 3.1f, Walls[1], Roofs[1], true, -90f);
            Court(new Vector3(7.9f, 0f, -1.2f));
            Hoop(new Vector3(7.9f, 0f, 0.95f), 180f);
            Bench(new Vector3(6.2f, 0f, 3.9f));
            Banana(new Vector3(8.9f, 0f, 4.1f));
            FlowerBed(new Vector3(6.0f, 0f, -3.6f), 1.6f);
            foreach (float pz in new[] { 2.4f, 3.0f }) Pot(new Vector3(5.6f, 0f, pz));
            ParkedTrike(new Vector3(9.6f, 0f, -3.6f));

            // Trees: mangoes and coconut palms in the gaps
            Mango(new Vector3(-7.6f, 0f, 6.6f), 1.1f);
            Mango(new Vector3(6.6f, 0f, 6.8f), 1.25f);
            Mango(new Vector3(-12.6f, 0f, -1.2f), 1.0f);
            Palm(new Vector3(-6.4f, 0f, 4.4f), 8f);
            Palm(new Vector3(12.4f, 0f, -1.6f), -10f);
            Palm(new Vector3(11.6f, 0f, 6.2f), 6f);

            // Electric posts with sagging wires behind the fence
            var tops = new List<Vector3>();
            for (float ex = -12f; ex <= 12f; ex += 6f)
            {
                var top = Post(new Vector3(ex, 0f, 6.4f));
                tops.Add(top);
            }
            for (int k = 0; k + 1 < tops.Count; k++) { Wire(tops[k], tops[k + 1], 0f); Wire(tops[k], tops[k + 1], 0.22f); }

            // Far hills and a couple of clouds
            // (tall enough to peek over the stall roof in the low counter view)
            Hill(new Vector3(-16f, -2f, 26f), new Vector3(26f, 15f, 8f), new Color(0.56f, 0.76f, 0.5f));
            Hill(new Vector3(4f, -3f, 29f), new Vector3(34f, 19f, 8f), new Color(0.5f, 0.72f, 0.48f));
            Hill(new Vector3(20f, -2f, 25f), new Vector3(22f, 13f, 8f), new Color(0.6f, 0.8f, 0.54f));
            ChurchTower(new Vector3(-6.5f, 0f, 15f));
            Mango(new Vector3(3.5f, 0f, 13f), 1.8f);
            Mango(new Vector3(-1.5f, 0f, 14.5f), 1.6f);
            Palm(new Vector3(8.5f, 0f, 12f), -6f);
            Palm(new Vector3(0.8f, 0f, 11.6f), 7f);
            Cloud(new Vector3(-8f, 8.5f, 26f)); Cloud(new Vector3(9f, 9.5f, 27f)); Cloud(new Vector3(1f, 11f, 30f));

            // Background scenery never needs shadows; in the browser it also skips the ink outlines (half the draw calls)
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            if (!Performance.Web) Outline.ApplyTo(root);
            StaticBatchingUtility.Combine(root.gameObject);
            return root;
        }

        // ------------------------------------------------------------------ pieces
        static void House(Vector3 p, float w, float h, Color wall, Color roof, bool twoStorey, float yaw = 0f)
        {
            int wi = Mathf.Max(0, System.Array.IndexOf(Walls, wall));
            string model = twoStorey ? "Scn_House2_" + "ABC"[wi % 3] : "Scn_House1_" + "ABCD"[wi % 4];
            float sy = twoStorey ? Mathf.Clamp((h + 1.2f) / 4.75f, 0.85f, 1.25f) : Mathf.Clamp(h / 2.9f, 0.85f, 1.25f);
            if (Scn(model, p, yaw, new Vector3(w / 3.2f, sy, 1f))) return;
            var t = Group("House", p, yaw);
            float d = 3f;
            if (twoStorey) h += 1.2f;
            Box(new Vector3(0f, h / 2f, 0f), new Vector3(w, h, d), wall, t);
            Box(new Vector3(0f, 0.12f, 0f), new Vector3(w + 0.1f, 0.24f, d + 0.1f), Concrete, t);              // base
            // gable roof: two slabs sloping down from the ridge (an upside-down V), with an overhang
            for (int s = -1; s <= 1; s += 2)
            {
                var slab = Box(new Vector3(0f, h + 0.36f, s * d * 0.27f), new Vector3(w + 0.5f, 0.1f, d * 0.6f), s < 0 ? roof : roof * 0.9f, t);
                slab.transform.localRotation = Quaternion.Euler(s * 24f, 0f, 0f);
                for (int k = 0; k < 5; k++)   // corrugation ribs, so the roof reads as GI sheets from above
                {
                    // (child of the scaled slab: position/size are in slab units)
                    var rib = Box(new Vector3(-0.4f + k * 0.2f, 0.7f, 0f), new Vector3(0.05f / (w + 0.5f), 0.4f, 0.98f), roof * 0.8f, slab.transform);
                    rib.name = "Rib (ink)";
                }
            }
            Box(new Vector3(0f, h + 0.72f, 0f), new Vector3(w + 0.55f, 0.1f, 0.16f), roof * 0.75f, t);         // ridge cap
            Box(new Vector3(0f, h + 0.3f, 0f), new Vector3(w - 0.02f, 0.6f, d * 0.2f), wall, t);              // gable fill
            // front (towards the stall): door + windows
            float fz = -d / 2f - 0.02f;
            Box(new Vector3(-w * 0.22f, 0.95f, fz), new Vector3(0.8f, 1.7f, 0.06f), new Color(0.55f, 0.36f, 0.24f), t);
            WindowAt(t, new Vector3(w * 0.22f, 1.4f, fz), 0.9f, 0.75f);
            if (twoStorey) { WindowAt(t, new Vector3(-w * 0.22f, h - 0.9f, fz), 0.8f, 0.7f); WindowAt(t, new Vector3(w * 0.22f, h - 0.9f, fz), 0.8f, 0.7f); }
        }

        static void WindowAt(Transform t, Vector3 c, float w, float h)
        {
            Box(c, new Vector3(w + 0.12f, h + 0.12f, 0.05f), Frame, t);
            Box(c + new Vector3(0f, 0f, -0.02f), new Vector3(w, h, 0.05f), Window, t);
            Box(c + new Vector3(0f, -h / 2f - 0.1f, -0.06f), new Vector3(w + 0.2f, 0.08f, 0.14f), Frame, t);    // sill
        }

        static void SariSari(Vector3 p)
        {
            if (Scn("Scn_SariSari", p, 90f, Vector3.one)) return;
            var t = Group("Sari-sari store", p, 90f);
            Box(new Vector3(0f, 1.3f, 0f), new Vector3(3f, 2.6f, 2.6f), Walls[0], t);
            Box(new Vector3(0f, 2.75f, 0f), new Vector3(3.3f, 0.12f, 2.9f), Roofs[3], t);
            Box(new Vector3(0f, 1.45f, -1.32f), new Vector3(2.2f, 0.9f, 0.06f), new Color(0.3f, 0.26f, 0.22f), t);   // window opening
            for (float gx = -1f; gx <= 1.01f; gx += 0.25f)                                                       // grill bars
                Box(new Vector3(gx, 1.45f, -1.37f), new Vector3(0.03f, 0.9f, 0.03f), new Color(0.3f, 0.6f, 0.4f), t);
            Box(new Vector3(0f, 0.95f, -1.5f), new Vector3(2.4f, 0.08f, 0.4f), new Color(0.55f, 0.36f, 0.24f), t);   // counter
            var awning = Box(new Vector3(0f, 2.2f, -1.75f), new Vector3(3.1f, 0.06f, 1f), new Color(0.95f, 0.42f, 0.36f), t);
            awning.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);
            Box(new Vector3(0f, 2.48f, -1.36f), new Vector3(1.8f, 0.4f, 0.06f), new Color(0.98f, 0.86f, 0.3f), t);   // sign board
            // colourful snack packs hanging in the window
            Color[] packs = { new Color(0.95f, 0.3f, 0.3f), new Color(0.3f, 0.6f, 0.95f), new Color(0.98f, 0.8f, 0.2f), new Color(0.4f, 0.8f, 0.4f) };
            for (int k = 0; k < 8; k++)
                Box(new Vector3(-0.9f + k * 0.26f, 1.75f, -1.3f), new Vector3(0.14f, 0.22f, 0.04f), packs[k % packs.Length], t);
            // softdrink crates
            Box(new Vector3(1.2f, 0.2f, -1.7f), new Vector3(0.5f, 0.4f, 0.4f), new Color(0.85f, 0.2f, 0.2f), t);
            Box(new Vector3(1.2f, 0.6f, -1.7f), new Vector3(0.5f, 0.4f, 0.4f), new Color(0.2f, 0.45f, 0.85f), t);
        }

        static void FruitStand(Vector3 p)
        {
            if (Scn("Scn_FruitStand", p, 180f, Vector3.one)) return;
            var t = Group("Fruit stand", p, 180f);
            Box(new Vector3(0f, 0.45f, 0f), new Vector3(1.8f, 0.9f, 0.8f), new Color(0.62f, 0.44f, 0.28f), t);
            Color[] fruit = { new Color(0.98f, 0.82f, 0.2f), new Color(0.95f, 0.55f, 0.2f), new Color(0.45f, 0.7f, 0.3f), new Color(0.85f, 0.25f, 0.3f) };
            for (int k = 0; k < 12; k++)   // mangoes, oranges, guavas, apples
                Sphere(new Vector3(-0.7f + (k % 6) * 0.28f, 0.98f, -0.18f + (k / 6) * 0.3f), Vector3.one * 0.2f, fruit[(k / 3) % fruit.Length], t);
            Cyl(new Vector3(0.85f, 1.15f, 0.3f), new Vector3(0.04f, 1.15f, 0.04f), new Color(0.75f, 0.75f, 0.78f), t);
            var top = Sphere(new Vector3(0.85f, 2.25f, 0.3f), new Vector3(1.9f, 0.3f, 1.9f), new Color(0.35f, 0.6f, 0.9f), t);   // umbrella
        }

        static void ParkedBike(Vector3 p)
        {
            var bike = ModelLibrary.Spawn("Motorbike", root, p, 70f, Vector3.one);
            if (bike != null) foreach (var c in bike.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        }

        static void Panaderya(Vector3 p, float w)
        {
            if (Scn("Scn_Panaderya", p, 180f, new Vector3(w / 3.6f, 1f, 1f))) return;
            var t = Group("Panaderya", p, 180f);
            Box(new Vector3(0f, 1.35f, 0f), new Vector3(w, 2.7f, 3f), new Color(0.99f, 0.92f, 0.78f), t);
            Box(new Vector3(0f, 2.8f, 0f), new Vector3(w + 0.3f, 0.14f, 3.3f), Roofs[0], t);
            Box(new Vector3(0f, 1.2f, -1.52f), new Vector3(w * 0.7f, 1.1f, 0.05f), new Color(0.98f, 0.97f, 0.9f), t);   // glass display
            for (int k = 0; k < 6; k++)                                                                                // pandesal trays
                Sphere(new Vector3(-w * 0.28f + k * w * 0.11f, 1.05f, -1.56f), new Vector3(0.18f, 0.12f, 0.12f), new Color(0.85f, 0.6f, 0.32f), t);
            var awning = Box(new Vector3(0f, 2.25f, -1.95f), new Vector3(w, 0.06f, 1f), new Color(0.98f, 0.78f, 0.3f), t);
            awning.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);
            Box(new Vector3(0f, 2.55f, -1.54f), new Vector3(w * 0.6f, 0.36f, 0.06f), new Color(0.75f, 0.35f, 0.25f), t);   // sign board
        }

        static void Mango(Vector3 p, float s)
        {
            if (Scn("Scn_MangoTree", p, p.x * 37f, Vector3.one * s)) return;
            var t = Group("Mango tree", p, 0f);
            Cyl(new Vector3(0f, 0.9f * s, 0f), new Vector3(0.28f * s, 0.9f * s, 0.28f * s), Trunk, t);
            Sphere(new Vector3(0f, 2.3f * s, 0f), new Vector3(2.2f, 1.7f, 2.2f) * s, Leaf, t);
            Sphere(new Vector3(0.7f * s, 2.0f * s, 0.3f * s), new Vector3(1.4f, 1.2f, 1.4f) * s, LeafDark, t);
            Sphere(new Vector3(-0.6f * s, 2.1f * s, -0.4f * s), new Vector3(1.5f, 1.2f, 1.5f) * s, LeafDark, t);
            Sphere(new Vector3(0.1f * s, 3.0f * s, 0.1f * s), new Vector3(1.4f, 1.1f, 1.4f) * s, Leaf, t);
        }

        static void Palm(Vector3 p, float lean)
        {
            if (Scn("Scn_Palm", p, lean * 18f + 90f, Vector3.one)) return;
            var t = Group("Coconut palm", p, 0f);
            var trunk = new GameObject("Trunk").transform;
            trunk.SetParent(t, false);
            trunk.localRotation = Quaternion.Euler(0f, 0f, lean);
            for (int k = 0; k < 6; k++)   // segmented trunk
                Cyl(new Vector3(0f, 0.45f + k * 0.8f, 0f), new Vector3(0.26f - k * 0.015f, 0.42f, 0.26f - k * 0.015f), k % 2 == 0 ? Trunk : Trunk * 1.1f, trunk);
            Vector3 crown = new Vector3(0f, 4.9f, 0f);
            for (int k = 0; k < 7; k++)
            {
                var frond = Box(crown, new Vector3(0.35f, 0.06f, 2.2f), k % 2 == 0 ? Leaf : LeafDark, trunk);
                frond.transform.localRotation = Quaternion.Euler(28f, k * (360f / 7f), 0f);
                frond.transform.localPosition = crown + frond.transform.localRotation * new Vector3(0f, 0f, 0.95f);
            }
            for (int k = 0; k < 3; k++)
                Sphere(crown + new Vector3(Mathf.Cos(k * 2.1f) * 0.22f, -0.2f, Mathf.Sin(k * 2.1f) * 0.22f), Vector3.one * 0.26f, new Color(0.45f, 0.35f, 0.2f), trunk);
        }

        static Vector3 Post(Vector3 p)
        {
            if (Scn("Scn_Post", p, 180f, Vector3.one)) return p + new Vector3(0f, 5.02f, 0f);
            var t = Group("Electric post", p, 0f);
            Cyl(new Vector3(0f, 2.6f, 0f), new Vector3(0.2f, 2.6f, 0.2f), Concrete, t);
            Box(new Vector3(0f, 4.9f, 0f), new Vector3(1.4f, 0.1f, 0.1f), Concrete * 0.85f, t);
            Cyl(new Vector3(0.45f, 4.55f, 0.12f), new Vector3(0.28f, 0.3f, 0.28f), new Color(0.55f, 0.58f, 0.6f), t);   // transformer
            return p + new Vector3(0f, 4.98f, 0f);
        }

        static void Wire(Vector3 a, Vector3 b, float dz)
        {
            const int segs = 8;
            Vector3 prev = a + new Vector3(-0.6f, 0f, dz);
            for (int k = 1; k <= segs; k++)
            {
                float u = k / (float)segs;
                Vector3 pt = Vector3.Lerp(a, b, u) + new Vector3(-0.6f, -Mathf.Sin(u * Mathf.PI) * 0.45f, dz);
                Vector3 mid = (prev + pt) / 2f, d = pt - prev;
                var g = Box(mid, new Vector3(0.025f, 0.025f, d.magnitude), new Color(0.18f, 0.16f, 0.15f));
                g.transform.rotation = Quaternion.LookRotation(d, Vector3.up);
                g.name = "Wire (ink)";   // already dark and thin: no outline
                prev = pt;
            }
        }

        static void Hoop(Vector3 p, float yaw = -90f)
        {
            if (Scn("Scn_Hoop", p, yaw, Vector3.one)) return;
            var t = Group("Basketball hoop", p, yaw);
            Cyl(new Vector3(0f, 1.5f, 0f), new Vector3(0.1f, 1.5f, 0.1f), new Color(0.3f, 0.45f, 0.75f), t);
            Box(new Vector3(0f, 3.1f, -0.25f), new Vector3(1.2f, 0.8f, 0.06f), Frame, t);
            Box(new Vector3(0f, 2.95f, -0.29f), new Vector3(0.4f, 0.3f, 0.02f), new Color(0.9f, 0.35f, 0.3f), t);
            var ring = Cyl(new Vector3(0f, 2.8f, -0.55f), new Vector3(0.45f, 0.02f, 0.45f), new Color(0.95f, 0.45f, 0.2f), t);
            ring.name = "Ring";
        }

        static void Patch(Vector3 c, Vector3 size, Color col)
        {
            var g = Box(new Vector3(c.x, 0.012f, c.z), new Vector3(size.x, 0.02f, size.z), col);
            g.name = "Patch (ink)";
        }

        static void Court(Vector3 c)
        {
            var t = Group("Half court", c, 0f);
            var pad = Box(new Vector3(0f, 0.015f, 0f), new Vector3(3.6f, 0.03f, 4.6f), new Color(0.36f, 0.6f, 0.62f), t);
            pad.name = "Court (ink)";
            var key = Box(new Vector3(0f, 0.033f, 1.2f), new Vector3(1.5f, 0.01f, 2.2f), new Color(0.88f, 0.5f, 0.36f), t);
            key.name = "Key (ink)";
            void Line(Vector3 p, Vector3 s) { var l = Box(p, s, Color.white, t); l.name = "Line (ink)"; }
            Line(new Vector3(0f, 0.04f, 0.1f), new Vector3(1.5f, 0.01f, 0.06f));     // free-throw line
            Line(new Vector3(-0.75f, 0.04f, 1.2f), new Vector3(0.06f, 0.01f, 2.2f));
            Line(new Vector3(0.75f, 0.04f, 1.2f), new Vector3(0.06f, 0.01f, 2.2f));
            Line(new Vector3(0f, 0.04f, -2.27f), new Vector3(3.6f, 0.01f, 0.06f));    // half-court line
            for (int k = 0; k < 9; k++)                                               // three-point arc
            {
                float a = Mathf.Lerp(-80f, 80f, k / 8f) * Mathf.Deg2Rad;
                Line(new Vector3(Mathf.Sin(a) * 1.55f, 0.04f, 2.2f - Mathf.Cos(a) * 1.55f), new Vector3(0.3f, 0.01f, 0.06f));
            }
            Sphere(new Vector3(0.9f, 0.13f, -1.2f), Vector3.one * 0.25f, new Color(0.92f, 0.45f, 0.18f), t);   // ball
        }

        static void Clothesline(Vector3 a, Vector3 b)
        {
            var t = Group("Clothesline", Vector3.zero, 0f);
            foreach (var p in new[] { a, b }) Cyl(p + new Vector3(0f, 0.9f, 0f), new Vector3(0.07f, 0.9f, 0.07f), Trunk, t);
            var rope = Box((a + b) / 2f + new Vector3(0f, 1.72f, 0f), new Vector3(0.025f, 0.025f, (b - a).magnitude), new Color(0.9f, 0.9f, 0.88f), t);
            rope.name = "Rope (ink)";
            Color[] clothes = { new Color(0.95f, 0.4f, 0.4f), new Color(0.4f, 0.6f, 0.95f), new Color(0.98f, 0.85f, 0.3f),
                                new Color(0.5f, 0.82f, 0.5f), Color.white, new Color(0.9f, 0.55f, 0.85f) };
            int n = 6;
            for (int k = 0; k < n; k++)
            {
                float u = (k + 0.5f) / n;
                bool shirt = k % 2 == 0;
                Vector3 p = Vector3.Lerp(a, b, u);
                Box(new Vector3(p.x, shirt ? 1.42f : 1.48f, p.z), shirt ? new Vector3(0.05f, 0.55f, 0.48f) : new Vector3(0.05f, 0.42f, 0.3f), clothes[k % clothes.Length], t);
            }
        }

        static void FlowerBed(Vector3 c, float len)
        {
            var t = Group("Flower bed", c, 0f);
            Box(new Vector3(0f, 0.12f, 0f), new Vector3(len, 0.24f, 0.5f), new Color(0.72f, 0.5f, 0.36f), t);
            Color[] petals = { new Color(0.98f, 0.45f, 0.6f), new Color(0.98f, 0.8f, 0.3f), new Color(0.95f, 0.35f, 0.3f), new Color(0.85f, 0.55f, 0.95f) };
            int n = Mathf.RoundToInt(len / 0.28f);
            for (int k = 0; k < n; k++)
            {
                float x = -len / 2f + 0.14f + k * 0.28f;
                Sphere(new Vector3(x, 0.36f, 0f), new Vector3(0.3f, 0.26f, 0.3f), Leaf, t);
                Sphere(new Vector3(x + 0.04f, 0.48f, -0.05f), Vector3.one * 0.12f, petals[k % petals.Length], t);
            }
        }

        static void WaterDrum(Vector3 p)
        {
            if (Scn("Scn_WaterDrum", p, p.z * 50f, Vector3.one * 0.9f)) return;
            var t = Group("Water drum", p, 0f);
            Cyl(new Vector3(0f, 0.45f, 0f), new Vector3(0.55f, 0.45f, 0.55f), new Color(0.25f, 0.5f, 0.85f), t);
            Cyl(new Vector3(0f, 0.92f, 0f), new Vector3(0.5f, 0.03f, 0.5f), new Color(0.2f, 0.4f, 0.72f), t);
            Cyl(new Vector3(0.12f, 0.96f, 0.05f), new Vector3(0.18f, 0.06f, 0.18f), new Color(0.95f, 0.75f, 0.2f), t);   // tabo
        }

        static void Banana(Vector3 p)
        {
            if (Scn("Scn_Banana", p, p.x * 41f, Vector3.one)) return;
            var t = Group("Banana plant", p, 0f);
            Cyl(new Vector3(0f, 0.8f, 0f), new Vector3(0.22f, 0.8f, 0.22f), new Color(0.55f, 0.65f, 0.35f), t);
            for (int k = 0; k < 6; k++)
            {
                var leaf = Box(new Vector3(0f, 1.7f, 0f), new Vector3(0.45f, 0.05f, 1.5f), k % 2 == 0 ? Leaf : LeafDark, t);
                leaf.transform.localRotation = Quaternion.Euler(-30f, k * 60f, 0f);
                leaf.transform.localPosition = new Vector3(0f, 1.6f, 0f) + leaf.transform.localRotation * new Vector3(0f, 0f, 0.65f);
            }
        }

        static void ParkedTrike(Vector3 p)
        {
            var t = Group("Parked tricycle", p, 90f);
            var bike = ModelLibrary.Spawn("Motorbike", t, new Vector3(0.25f, 0f, 0f), 0f, Vector3.one);
            if (bike != null) foreach (var c in bike.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            var side = new Color(0.25f, 0.5f, 0.85f);
            Box(new Vector3(-0.55f, 0.65f, 0.05f), new Vector3(0.95f, 0.75f, 1.35f), side, t);
            Box(new Vector3(-0.55f, 1.4f, 0.05f), new Vector3(1.05f, 0.07f, 1.5f), side * 0.85f, t);
            Box(new Vector3(-0.55f, 0.9f, 0.05f), new Vector3(0.96f, 0.3f, 1.1f), Window, t);
            Cyl(new Vector3(-0.95f, 0.26f, 0f), new Vector3(0.52f, 0.1f, 0.52f), new Color(0.12f, 0.12f, 0.13f), t).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        static void Bench(Vector3 p)
        {
            if (Scn("Scn_Bench", p, 0f, Vector3.one)) return;
            var t = Group("Bench", p, 0f);
            Box(new Vector3(0f, 0.45f, 0f), new Vector3(1.6f, 0.08f, 0.4f), new Color(0.6f, 0.42f, 0.28f), t);
            foreach (float bx in new[] { -0.65f, 0.65f })
                Box(new Vector3(bx, 0.22f, 0f), new Vector3(0.08f, 0.44f, 0.36f), new Color(0.5f, 0.34f, 0.22f), t);
        }

        static void Pot(Vector3 p)
        {
            if (Scn("Scn_Pot", p, p.x * 53f, Vector3.one * 0.62f)) return;
            var t = Group("Fence plant", p, 0f);
            Cyl(new Vector3(0f, 0.18f, 0f), new Vector3(0.36f, 0.18f, 0.36f), new Color(0.78f, 0.45f, 0.3f), t);
            Sphere(new Vector3(0f, 0.55f, 0f), new Vector3(0.6f, 0.5f, 0.6f), Leaf, t);
            Sphere(new Vector3(0.12f, 0.75f, 0f), new Vector3(0.12f, 0.12f, 0.12f), new Color(0.98f, 0.45f, 0.6f), t);   // gumamela flower
        }

        static void Hill(Vector3 c, Vector3 size, Color col) => Sphere(c, size, col);

        static void ChurchTower(Vector3 p)
        {
            if (Scn("Scn_Church", p, 0f, Vector3.one * 1.5f)) return;
            var t = Group("Church bell tower", p, 0f);
            var wall = new Color(0.94f, 0.9f, 0.8f);
            Box(new Vector3(0f, 3f, 0f), new Vector3(2.2f, 6f, 2.2f), wall, t);
            Box(new Vector3(0f, 6.2f, 0f), new Vector3(2.5f, 0.3f, 2.5f), wall * 0.92f, t);
            Box(new Vector3(0f, 7.3f, 0f), new Vector3(1.8f, 2f, 1.8f), wall, t);
            Box(new Vector3(0f, 7.4f, -0.92f), new Vector3(0.8f, 1.1f, 0.05f), Window, t);    // bell opening
            Sphere(new Vector3(0f, 7.2f, -0.6f), new Vector3(0.5f, 0.6f, 0.5f), new Color(0.85f, 0.68f, 0.3f), t);   // bell
            var roof = Cyl(new Vector3(0f, 8.9f, 0f), new Vector3(2.1f, 0.6f, 2.1f), Roofs[0], t);
            Cyl(new Vector3(0f, 9.9f, 0f), new Vector3(0.9f, 0.5f, 0.9f), Roofs[0], t);
            Box(new Vector3(0f, 10.9f, 0f), new Vector3(0.12f, 1f, 0.12f), new Color(0.85f, 0.68f, 0.3f), t);   // cross
            Box(new Vector3(0f, 11.1f, 0f), new Vector3(0.6f, 0.12f, 0.12f), new Color(0.85f, 0.68f, 0.3f), t);
            Box(new Vector3(0f, 3.8f, -1.12f), new Vector3(0.7f, 1.2f, 0.05f), Window, t);
        }

        static void Cloud(Vector3 c)
        {
            var t = Group("Cloud", c, 0f);
            Sphere(Vector3.zero, new Vector3(3f, 1.4f, 1.4f), Color.white, t);
            Sphere(new Vector3(1.3f, 0.3f, 0f), new Vector3(2f, 1.4f, 1.3f), Color.white, t);
            Sphere(new Vector3(-1.3f, 0.2f, 0f), new Vector3(1.8f, 1.2f, 1.2f), Color.white, t);
        }

        // ------------------------------------------------------------------ helpers
        /// <summary>The detailed Blender model (Tools/Blender/build_scenery.py) if it's there; false = build the
        /// simple-shapes version instead.</summary>
        static bool Scn(string model, Vector3 pos, float yaw, Vector3 scale)
        {
            if (!ModelLibrary.Has(model)) return false;
            var t = Group(model, pos, yaw);
            var go = ModelLibrary.Spawn(model, t, Vector3.zero, 0f, scale);
            if (go == null) return false;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            return true;
        }
        static Transform Group(string name, Vector3 pos, float yaw)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        static GameObject Box(Vector3 p, Vector3 s, Color c, Transform parent = null) => Prim(PrimitiveType.Cube, p, s, c, parent);
        static GameObject Cyl(Vector3 p, Vector3 s, Color c, Transform parent = null) => Prim(PrimitiveType.Cylinder, p, s, c, parent);
        static GameObject Sphere(Vector3 p, Vector3 s, Color c, Transform parent = null) => Prim(PrimitiveType.Sphere, p, s, c, parent);

        static GameObject Prim(PrimitiveType type, Vector3 p, Vector3 s, Color c, Transform parent)
        {
            var g = GameObject.CreatePrimitive(type);
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent != null ? parent : root, false);
            g.transform.localPosition = p;
            g.transform.localScale = s;
            var r = g.GetComponent<Renderer>();
            if (baseMat == null) baseMat = r.sharedMaterial;
            c.a = 1f;
            if (!mats.TryGetValue(c, out var m))
            {
                m = new Material(baseMat) { color = c };
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                mats[c] = m;
            }
            r.sharedMaterial = m;
            return g;
        }
    }
}
