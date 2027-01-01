using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// What's inside the wok while you cook (CookingMiniGame), seen up close: real little pieces of each
    /// ingredient (minced garlic, pork cubes, liempo slabs, tomato wedges, leaves, saba...), a liquid layer that fills
    /// up and changes colour as oil, water, soy sauce and vinegar go in, and what the heat does to it all:
    /// pieces turn golden and brown (and black if you burn them), oil shimmers and spits, broth bubbles and steams,
    /// stirring swirls everything round, tossing makes it jump. Pieces sit in the sauce, poking out of it.
    /// </summary>
    public class PotContents : MonoBehaviour
    {
        // The wok model (scale 2): a round bowl, floor at 0.06, rim radius 0.52 at 0.4 (burner-local).
        const float Radius = 0.40f, Floor = 0.065f, Rim = 0.39f;

        // the inside of the bowl, as (distance from the middle, height)
        static readonly float[] BowlR = { 0f, 0.16f, 0.28f, 0.37f, 0.44f, 0.49f, 0.52f };
        static readonly float[] BowlY = { 0.06f, 0.066f, 0.096f, 0.144f, 0.216f, 0.30f, 0.38f };

        static float Along(float[] from, float[] to, float v)
        {
            for (int i = 1; i < from.Length; i++)
                if (v <= from[i]) return Mathf.Lerp(to[i - 1], to[i], Mathf.InverseLerp(from[i - 1], from[i], v));
            return to[to.Length - 1];
        }

        /// <summary>How high the curved bottom is at this distance from the middle.</summary>
        static float BedAt(float dist) => Along(BowlR, BowlY, dist);

        /// <summary>How wide the bowl is at this height.</summary>
        static float WidthAt(float height) => Along(BowlY, BowlR, height);

        class Piece
        {
            public Transform t;
            public Renderer[] rs;
            public string id;
            public Color raw, cooked;
            public float brown;          // 0 raw -> 0.7 golden/brown -> 1 burnt
            public float size, angle, dist, spin, vy, hop, sauce;
            public bool floats;          // leaves and veg sit on top of the broth
            public bool real;            // a real ingredient mesh (CookPieces.fbx), not a simple shape
        }

        // ------------------------------------------------------------------ real meshes (CookPieces.fbx)
        static Dictionary<string, Mesh> meshes;

        /// <summary>A mesh from CookPieces.fbx by object name (null if the model isn't there).</summary>
        static Mesh M(string name)
        {
            if (meshes == null)
            {
                meshes = new Dictionary<string, Mesh>();
                var go = ModelLibrary.Get("CookPieces");
                if (go != null)
                    foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                        if (mf.sharedMesh != null) meshes[mf.gameObject.name] = mf.sharedMesh;
            }
            return name != null && meshes.TryGetValue(name, out var m) ? m : null;
        }

        /// <summary>A cooking-ingredient mesh for other code (the restaurant and merienda trays).</summary>
        public static Mesh CookMesh(string name) => M(name);

        static string V(string name, int variants) => name + Random.Range(0, variants);

        /// <summary>One ingredient piece from a real mesh; falls back to a simple shape if the mesh is missing.</summary>
        Piece Real(string id, string mesh, Color raw, Color cooked, bool floats, PrimitiveType fbType, Vector3 fbScale, float gloss = 0.35f)
        {
            var m = M(mesh);
            var p = NewPiece(id, m != null ? PrimitiveType.Cube : fbType, m != null ? Vector3.one : fbScale, raw, cooked, floats);
            if (m == null) return p;
            p.real = true;
            var child = p.t.GetChild(0);
            child.GetComponent<MeshFilter>().sharedMesh = m;
            float k = Random.Range(0.85f, 1.15f);
            p.t.localScale = Vector3.one * k;
            var b = m.bounds.size;
            p.size = (b.y * 0.7f + Mathf.Max(b.x, b.y, b.z) * 0.3f) * k;
            Gloss(p.rs[0], gloss);
            return p;
        }

        /// <summary>Another part of the same piece (the fat on pork, the bone in oxtail...): real mesh, or a simple shape.</summary>
        void Part(Piece p, string mesh, Color c, float gloss, PrimitiveType fbType, Vector3 fbPos, Vector3 fbScale)
        {
            if (!p.real) { Detail(p, fbType, fbPos, fbScale, c); return; }
            var m = M(mesh);
            if (m == null) return;
            MeshObj(p.t, m, c, gloss, mesh);
            p.rs = p.t.GetComponentsInChildren<Renderer>();
        }

        readonly List<Piece> pieces = new List<Piece>();
        Transform liquid, stream;
        Renderer liquidR, streamR;
        float level = Floor, targetLevel = Floor;
        Color liquidColor = new Color(0.95f, 0.78f, 0.3f), targetColor = new Color(0.95f, 0.78f, 0.3f);
        bool oily = true;
        Renderer laman;

        /// <summary>Burner flame 0..1 (bubbles, steam, sizzle).</summary>
        public float Heat { get; set; }
        float nextFx;
        readonly List<Transform> fx = new List<Transform>();
        readonly List<Vector3> fxVel = new List<Vector3>();
        readonly List<float> fxLife = new List<float>();

        public static PotContents For(Burner b)
        {
            var pc = b.GetComponentInChildren<PotContents>(true);
            if (pc == null)
            {
                var go = new GameObject("Pot contents (cooking)");
                go.transform.SetParent(b.transform, false);
                pc = go.AddComponent<PotContents>();
            }
            pc.laman = b.Laman;
            return pc;
        }

        public void Begin()
        {
            Clear();
            gameObject.SetActive(true);
            BuildHands();
            if (laman != null) laman.enabled = false;   // the flat "cooked dish" disc hides while you cook
        }

        public void End()
        {
            Clear();
            if (handsRoot != null) Destroy(handsRoot.gameObject);
            if (laman != null) laman.enabled = true;
            gameObject.SetActive(false);
        }

        void Clear()
        {
            foreach (var p in pieces) if (p.t != null) Destroy(p.t.gameObject);
            pieces.Clear();
            foreach (var f in fx) if (f != null) Destroy(f.gameObject);
            fx.Clear(); fxVel.Clear(); fxLife.Clear();
            level = targetLevel = Floor;
            oily = true;
            poured.Clear();   // or the next dish thinks its oil and sauce are already in, and the wok stays dry
            liquidColor = targetColor = new Color(0.95f, 0.78f, 0.3f);
            if (liquid != null) liquid.gameObject.SetActive(false);
            if (stream != null) stream.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ building pieces
        static GameObject Prim(PrimitiveType type, Transform parent, Color c)
        {
            var g = GameObject.CreatePrimitive(type);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            var r = g.GetComponent<Renderer>();
            r.material.color = c;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        Piece NewPiece(string id, PrimitiveType type, Vector3 scale, Color raw, Color cooked, bool floats = false)
        {
            var holder = new GameObject(id).transform;
            holder.SetParent(transform, false);
            var g = Prim(type, holder, raw);
            g.transform.localScale = scale;
            var p = new Piece
            {
                t = holder, id = id, raw = raw, cooked = cooked, size = Mathf.Max(scale.x, scale.y, scale.z),
                angle = Random.Range(0f, 360f), dist = Mathf.Sqrt(Random.value) * (Radius - 0.06f),
                spin = Random.Range(0f, 360f), floats = floats,
            };
            holder.localRotation = Quaternion.Euler(Random.Range(-25f, 25f), p.spin, Random.Range(-25f, 25f));
            // it falls in from above the rim
            p.vy = 0f; p.hop = Random.Range(0.25f, 0.45f);
            pieces.Add(p);
            p.rs = holder.GetComponentsInChildren<Renderer>();
            return p;
        }

        /// <summary>A second, differently coloured bit on a piece (the fat on pork, the bone in oxtail...).</summary>
        static void Detail(Piece p, PrimitiveType type, Vector3 pos, Vector3 scale, Color c)
        {
            var g = Prim(type, p.t, c);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            p.rs = p.t.GetComponentsInChildren<Renderer>();
        }

        static Color C(float r, float g, float b) => new Color(r, g, b);
        static Color Vary(Color c, float k = 0.06f) => new Color(Mathf.Clamp01(c.r + Random.Range(-k, k)), Mathf.Clamp01(c.g + Random.Range(-k, k)), Mathf.Clamp01(c.b + Random.Range(-k, k)));

        /// <summary>An ingredient goes into the pot.</summary>
        public void Add(string id)
        {
            switch (id)
            {
                case "bawang":   // minced garlic
                    for (int i = 0; i < 22; i++) Real(id, V("Ing_Garlic", 3), Vary(C(0.96f, 0.93f, 0.8f), 0.03f), C(0.86f, 0.6f, 0.24f), false, PrimitiveType.Sphere, Vector3.one * Random.Range(0.028f, 0.04f), 0.45f);
                    break;
                case "sibuyas":  // onion slivers
                    for (int i = 0; i < 14; i++) Real(id, V("Ing_Onion", 2), Vary(C(0.94f, 0.88f, 0.93f), 0.03f), C(0.8f, 0.6f, 0.38f), false, PrimitiveType.Cube, new Vector3(0.09f, 0.012f, 0.025f), 0.55f);
                    break;
                case "kamatis":  // tomato wedges: skin, juicy flesh, seeds
                    for (int i = 0; i < 8; i++)
                    {
                        var p = Real(id, "Ing_TomatoSkin", Vary(C(0.88f, 0.16f, 0.1f), 0.04f), C(0.68f, 0.18f, 0.09f), true, PrimitiveType.Sphere, new Vector3(0.08f, 0.05f, 0.06f), 0.7f);
                        Part(p, "Ing_TomatoFlesh", C(0.96f, 0.45f, 0.32f), 0.75f, PrimitiveType.Sphere, new Vector3(0f, 0.012f, 0f), new Vector3(0.05f, 0.03f, 0.035f));
                        Part(p, "Ing_TomatoSeeds", C(0.96f, 0.86f, 0.52f), 0.7f, PrimitiveType.Sphere, Vector3.zero, Vector3.zero);
                    }
                    break;
                case "baboy":    // pork cubes with a cap of fat
                    for (int i = 0; i < 12; i++)
                    {
                        int v = Random.Range(0, 2);
                        float s = Random.Range(0.07f, 0.09f);
                        var p = Real(id, "Ing_PorkMeat" + v, Vary(C(0.86f, 0.5f, 0.47f), 0.04f), C(0.55f, 0.3f, 0.17f), false, PrimitiveType.Cube, new Vector3(s, s * 0.85f, s), 0.45f);
                        Part(p, "Ing_PorkFat" + v, C(0.97f, 0.92f, 0.86f), 0.55f, PrimitiveType.Cube, new Vector3(0f, s * 0.48f, 0f), new Vector3(s * 1.02f, s * 0.18f, s * 1.02f));
                    }
                    break;
                case "liempo":   // pork belly slabs: meat and fat layers under the skin
                    for (int i = 0; i < 6; i++)
                    {
                        var p = Real(id, "Ing_LiempoMeat", Vary(C(0.86f, 0.52f, 0.48f), 0.03f), C(0.78f, 0.47f, 0.18f), false, PrimitiveType.Cube, new Vector3(0.15f, 0.07f, 0.08f), 0.45f);
                        Part(p, "Ing_LiempoFat", C(0.98f, 0.93f, 0.86f), 0.55f, PrimitiveType.Cube, new Vector3(0f, 0.012f, 0f), new Vector3(0.152f, 0.016f, 0.082f));
                        Part(p, "Ing_LiempoSkin", C(0.95f, 0.8f, 0.6f), 0.6f, PrimitiveType.Cube, new Vector3(0f, 0.037f, 0f), new Vector3(0.152f, 0.01f, 0.082f));
                    }
                    break;
                case "buntot":   // oxtail rounds: meat round the bone, marrow in the middle
                    for (int i = 0; i < 7; i++)
                    {
                        var p = Real(id, "Ing_OxtailMeat", Vary(C(0.6f, 0.24f, 0.2f), 0.04f), C(0.42f, 0.22f, 0.14f), false, PrimitiveType.Cylinder, new Vector3(0.11f, 0.025f, 0.11f), 0.45f);
                        Part(p, "Ing_OxtailBone", C(0.94f, 0.9f, 0.82f), 0.3f, PrimitiveType.Cylinder, new Vector3(0f, 0.004f, 0f), new Vector3(0.04f, 0.026f, 0.04f));
                        Part(p, "Ing_OxtailMarrow", C(0.76f, 0.46f, 0.36f), 0.5f, PrimitiveType.Sphere, Vector3.zero, Vector3.zero);
                    }
                    break;
                case "patatas_karot":   // roll-cut carrots and potato cubes
                    for (int i = 0; i < 8; i++) Real(id, V("Ing_Carrot", 2), Vary(C(0.96f, 0.5f, 0.1f), 0.04f), C(0.88f, 0.45f, 0.12f), false, PrimitiveType.Cube, Vector3.one * 0.065f, 0.45f);
                    for (int i = 0; i < 8; i++) Real(id, V("Ing_Potato", 2), Vary(C(0.96f, 0.9f, 0.62f), 0.03f), C(0.92f, 0.78f, 0.45f), false, PrimitiveType.Cube, Vector3.one * 0.07f, 0.35f);
                    break;
                case "gulay_sinigang":   // kangkong leaves and stems, labanos rounds, sitaw, okra
                    for (int i = 0; i < 12; i++)
                    {
                        var p = Real(id, "Ing_Kangkong", Vary(C(0.2f, 0.56f, 0.22f), 0.05f), C(0.14f, 0.4f, 0.16f), true, PrimitiveType.Sphere, new Vector3(0.11f, 0.012f, 0.05f), 0.5f);
                        Part(p, "Ing_KangkongStem", C(0.5f, 0.72f, 0.4f), 0.5f, PrimitiveType.Sphere, Vector3.zero, Vector3.zero);
                    }
                    for (int i = 0; i < 5; i++) Real(id, "Ing_Radish", Vary(C(0.97f, 0.96f, 0.92f), 0.02f), C(0.9f, 0.88f, 0.78f), true, PrimitiveType.Cylinder, new Vector3(0.08f, 0.012f, 0.08f), 0.45f);
                    for (int i = 0; i < 5; i++) Real(id, "Ing_Sitaw", Vary(C(0.36f, 0.64f, 0.26f), 0.04f), C(0.26f, 0.48f, 0.2f), true, PrimitiveType.Capsule, new Vector3(0.025f, 0.06f, 0.025f), 0.45f);
                    for (int i = 0; i < 3; i++) Real(id, "Ing_Okra", Vary(C(0.4f, 0.66f, 0.28f), 0.04f), C(0.3f, 0.5f, 0.2f), true, PrimitiveType.Capsule, new Vector3(0.028f, 0.05f, 0.028f), 0.45f);
                    break;
                case "gulay_pinakbet":   // eggplant, squash, okra, ampalaya
                    for (int i = 0; i < 6; i++)
                    {
                        var p = Real(id, "Ing_EggplantFlesh", C(0.93f, 0.9f, 0.75f), C(0.8f, 0.72f, 0.5f), true, PrimitiveType.Cylinder, new Vector3(0.08f, 0.015f, 0.08f), 0.4f);
                        Part(p, "Ing_EggplantSkin", C(0.3f, 0.12f, 0.36f), 0.7f, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.088f, 0.012f, 0.088f));
                    }
                    for (int i = 0; i < 7; i++)
                    {
                        var p = Real(id, V("Ing_Squash", 2), Vary(C(0.98f, 0.62f, 0.12f), 0.04f), C(0.88f, 0.5f, 0.12f), true, PrimitiveType.Cube, Vector3.one * 0.06f, 0.4f);
                        Part(p, "Ing_SquashSkin", C(0.36f, 0.46f, 0.22f), 0.4f, PrimitiveType.Cube, Vector3.zero, Vector3.zero);
                    }
                    for (int i = 0; i < 5; i++) Real(id, "Ing_Okra", Vary(C(0.4f, 0.66f, 0.28f), 0.04f), C(0.3f, 0.5f, 0.2f), true, PrimitiveType.Capsule, new Vector3(0.028f, 0.05f, 0.028f), 0.45f);
                    for (int i = 0; i < 5; i++) Real(id, "Ing_Ampalaya", Vary(C(0.42f, 0.7f, 0.3f), 0.04f), C(0.3f, 0.5f, 0.22f), true, PrimitiveType.Cube, new Vector3(0.07f, 0.02f, 0.04f), 0.5f);
                    break;
                case "manok":   // chicken pieces
                    for (int i = 0; i < 9; i++) Real(id, "Ing_PorkMeat" + (i % 2 == 0 ? "" : "2"), Vary(C(0.96f, 0.76f, 0.64f), 0.04f), C(0.82f, 0.56f, 0.27f), false, PrimitiveType.Sphere, new Vector3(0.11f, 0.07f, 0.085f), 0.45f);
                    break;
                case "luya":    // ginger strips
                    for (int i = 0; i < 14; i++) Real(id, "Ing_Ginger", Vary(C(0.93f, 0.83f, 0.5f), 0.03f), C(0.8f, 0.6f, 0.26f), false, PrimitiveType.Cube, new Vector3(0.07f, 0.012f, 0.016f), 0.5f);
                    break;
                case "gulay_tinola":   // sayote wedges and malunggay leaves
                    for (int i = 0; i < 8; i++) Real(id, "Ing_Sayote", Vary(C(0.76f, 0.88f, 0.56f), 0.03f), C(0.66f, 0.76f, 0.45f), true, PrimitiveType.Cube, new Vector3(0.08f, 0.04f, 0.05f), 0.4f);
                    for (int i = 0; i < 18; i++) Real(id, "Ing_Malunggay", Vary(C(0.2f, 0.5f, 0.2f), 0.05f), C(0.15f, 0.38f, 0.16f), true, PrimitiveType.Sphere, new Vector3(0.045f, 0.008f, 0.03f), 0.5f);
                    break;
                case "sili":    // long green chilies, a red one or two
                    for (int i = 0; i < 8; i++) Real(id, "Ing_Sili", i % 4 == 0 ? C(0.82f, 0.18f, 0.12f) : Vary(C(0.34f, 0.64f, 0.2f), 0.04f), C(0.28f, 0.44f, 0.15f), true, PrimitiveType.Capsule, new Vector3(0.026f, 0.07f, 0.026f), 0.45f);
                    break;
                case "gata":    // coconut milk: a creamy sauce
                    Tint(C(0.97f, 0.94f, 0.86f), 0.06f);
                    break;
                case "talong":   // eggplant slices
                    for (int i = 0; i < 7; i++)
                    {
                        var p = Real(id, "Ing_EggplantFlesh", C(0.93f, 0.9f, 0.75f), C(0.7f, 0.55f, 0.3f), false, PrimitiveType.Cylinder, new Vector3(0.1f, 0.018f, 0.1f), 0.4f);
                        Part(p, "Ing_EggplantSkin", C(0.3f, 0.12f, 0.36f), 0.7f, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.108f, 0.015f, 0.108f));
                    }
                    break;
                case "itlog":    // beaten egg
                    for (int i = 0; i < 10; i++) Real(id, "Ing_Egg", Vary(C(0.99f, 0.83f, 0.25f), 0.04f), C(0.8f, 0.52f, 0.15f), false, PrimitiveType.Sphere, new Vector3(0.12f, 0.02f, 0.1f), 0.4f);
                    break;
                case "baka":     // beef cubes
                    for (int i = 0; i < 10; i++) Real(id, "Ing_PorkMeat" + (i % 2 == 0 ? "" : "2"), Vary(C(0.66f, 0.18f, 0.18f), 0.03f), C(0.34f, 0.16f, 0.09f), false, PrimitiveType.Cube, Vector3.one * 0.085f, 0.45f);
                    break;
                case "pancit":   // noodle strands
                    for (int i = 0; i < 40; i++) Real(id, "Ing_Noodle", Vary(C(0.96f, 0.8f, 0.34f), 0.03f), C(0.82f, 0.56f, 0.18f), false, PrimitiveType.Cube, new Vector3(0.12f, 0.012f, 0.012f), 0.55f);
                    break;
                case "gulay_karekare":   // pechay, sitaw, eggplant
                    for (int i = 0; i < 8; i++)
                    {
                        var p = Real(id, "Ing_Pechay", Vary(C(0.18f, 0.5f, 0.22f), 0.05f), C(0.14f, 0.4f, 0.16f), true, PrimitiveType.Sphere, new Vector3(0.12f, 0.014f, 0.06f), 0.5f);
                        Part(p, "Ing_PechayStem", C(0.92f, 0.95f, 0.85f), 0.5f, PrimitiveType.Sphere, Vector3.zero, Vector3.zero);
                    }
                    for (int i = 0; i < 8; i++) Real(id, "Ing_Sitaw", Vary(C(0.32f, 0.6f, 0.24f), 0.04f), C(0.24f, 0.46f, 0.18f), true, PrimitiveType.Capsule, new Vector3(0.022f, 0.08f, 0.022f), 0.45f);
                    for (int i = 0; i < 5; i++)
                    {
                        var p = Real(id, "Ing_EggplantFlesh", C(0.93f, 0.9f, 0.75f), C(0.8f, 0.72f, 0.5f), true, PrimitiveType.Cylinder, new Vector3(0.08f, 0.015f, 0.08f), 0.4f);
                        Part(p, "Ing_EggplantSkin", C(0.3f, 0.12f, 0.36f), 0.7f, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.088f, 0.012f, 0.088f));
                    }
                    break;
                case "saba":     // saba bananas, halved lengthwise
                    for (int i = 0; i < 6; i++)
                    {
                        var p = Real(id, "Ing_Saba", Vary(C(0.98f, 0.86f, 0.42f), 0.03f), C(0.72f, 0.42f, 0.12f), false, PrimitiveType.Capsule, new Vector3(0.06f, 0.09f, 0.05f), 0.5f);
                        if (!p.real) p.t.GetChild(0).localRotation = Quaternion.Euler(0f, 0f, 90f);
                    }
                    break;
                case "lumpia_wrapper":   // turon rolls (wrapped saba)
                    for (int i = 0; i < 5; i++)
                    {
                        var p = Real(id, "Ing_Turon", Vary(C(0.96f, 0.9f, 0.72f), 0.02f), C(0.8f, 0.52f, 0.18f), false, PrimitiveType.Capsule, new Vector3(0.06f, 0.09f, 0.06f), 0.5f);
                        if (!p.real) p.t.GetChild(0).localRotation = Quaternion.Euler(0f, 0f, 90f);
                    }
                    break;
                case "mani":     // ground peanuts
                    for (int i = 0; i < 18; i++) Real(id, V("Ing_Peanut", 3), Vary(C(0.82f, 0.62f, 0.38f), 0.04f), C(0.68f, 0.45f, 0.24f), true, PrimitiveType.Sphere, new Vector3(0.03f, 0.022f, 0.022f), 0.3f);
                    Tint(C(0.82f, 0.55f, 0.26f), 0.04f);
                    break;
                case "asukal":   // sugar: melts into caramel
                    for (int i = 0; i < 26; i++) NewPiece(id, PrimitiveType.Cube, Vector3.one * 0.016f, C(0.99f, 0.98f, 0.95f), C(0.75f, 0.42f, 0.12f));
                    Tint(C(0.8f, 0.45f, 0.12f), 0.0f);
                    break;
                case "bagoong":  // shrimp paste
                    for (int i = 0; i < 10; i++) Real(id, V("Ing_Bagoong", 2), Vary(C(0.58f, 0.32f, 0.3f), 0.04f), C(0.45f, 0.24f, 0.2f), false, PrimitiveType.Sphere, Vector3.one * 0.035f, 0.6f);
                    Tint(C(0.55f, 0.34f, 0.24f), 0.02f);
                    break;
                case "sampalok": // sinigang mix: the broth turns cloudy and sour-yellow
                    Tint(C(0.82f, 0.78f, 0.52f), 0f);
                    break;
                case "mantika": case "tubig": case "toyo": case "suka": case "tomato_sauce": case "lechon_sauce":
                    Pour(id, 1f);
                    break;
                default:
                    for (int i = 0; i < 8; i++) Real(id, V("Ing_Chunk", 2), Vary(C(0.8f, 0.7f, 0.5f)), C(0.6f, 0.45f, 0.25f), false, PrimitiveType.Sphere, Vector3.one * 0.06f);
                    break;
            }
            Sfx.Play(oily && Heat > 0.4f ? "fry" : "pour", 0.45f);
            DropHand();
        }

        // ------------------------------------------------------------------ liquids
        static readonly Dictionary<string, (Color c, float add)> Liquids = new Dictionary<string, (Color, float)>
        {
            ["mantika"] = (new Color(0.95f, 0.76f, 0.28f), 0.03f),
            ["tubig"] = (new Color(0.72f, 0.8f, 0.84f), 0.26f),
            ["toyo"] = (new Color(0.3f, 0.16f, 0.07f), 0.13f),    // (adobo pours soy and vinegar together)
            ["suka"] = (new Color(0.4f, 0.24f, 0.12f), 0.05f),
            ["tomato_sauce"] = (new Color(0.8f, 0.24f, 0.1f), 0.1f),
            ["lechon_sauce"] = (new Color(0.46f, 0.28f, 0.12f), 0.05f),
        };
        readonly Dictionary<string, float> poured = new Dictionary<string, float>();

        /// <summary>Pouring a liquid in: amount 0..1 of the usual measure (follows the Pour gauge).</summary>
        public void Pour(string id, float amount)
        {
            if (!Liquids.TryGetValue(id, out var l)) return;
            poured.TryGetValue(id, out float before);
            float now = Mathf.Max(before, Mathf.Clamp01(amount));
            if (now <= before) return;
            poured[id] = now;
            float add = (now - before) * l.add;
            float w = Mathf.Clamp01(add / Mathf.Max(0.02f, targetLevel - Floor + add));
            targetLevel = Mathf.Min(Rim - 0.12f, Mathf.Max(targetLevel, Floor + 0.015f) + add);
            targetColor = Color.Lerp(targetColor, l.c, id == "mantika" ? 1f : Mathf.Max(w, 0.35f));
            if (id != "mantika") oily = false;
            EnsureLiquid();
        }

        void Tint(Color c, float addLevel)
        {
            targetColor = Color.Lerp(targetColor, c, 0.6f);
            targetLevel = Mathf.Min(Rim - 0.12f, targetLevel + addLevel);
            EnsureLiquid();
        }

        /// <summary>Simmering it down: the sauce reduces and darkens.</summary>
        public void Reduce(float dt)
        {
            if (oily) return;
            targetLevel = Mathf.Max(Floor + 0.05f, targetLevel - dt * 0.004f);
            targetColor = Color.Lerp(targetColor, targetColor * 0.85f, dt * 0.05f);
        }

        void EnsureLiquid()
        {
            if (liquid == null)
            {
                var g = Prim(PrimitiveType.Cylinder, transform, liquidColor);
                g.name = "Liquid";
                ModelLibrary.Swap(g, "Mesh_Liquid");   // Blender: a little meniscus and ripples instead of a flat disc
                liquid = g.transform;
                liquidR = g.GetComponent<Renderer>();
                if (liquidR.material.HasProperty("_Glossiness")) liquidR.material.SetFloat("_Glossiness", 0.85f);
                if (liquidR.material.HasProperty("_Smoothness")) liquidR.material.SetFloat("_Smoothness", 0.85f);
            }
            liquid.gameObject.SetActive(true);
        }

        /// <summary>A stream of liquid from above while pouring (null = stop).</summary>
        public void PourStream(string id)
        {
            if (id == null || !Liquids.TryGetValue(id, out var l)) { if (stream != null) stream.gameObject.SetActive(false); return; }
            if (stream == null)
            {
                var g = Prim(PrimitiveType.Cylinder, transform, l.c);
                g.name = "Pouring";
                ModelLibrary.Swap(g, "Mesh_Stream");   // Blender: a wobbly stream with a splash at the bottom
                stream = g.transform;
                streamR = g.GetComponent<Renderer>();
            }
            streamR.material.color = l.c;
            stream.gameObject.SetActive(true);
        }

        // ------------------------------------------------------------------ cooking
        /// <summary>Browning: pieces of these ingredients (null = everything solid) cook towards golden/brown
        /// (doneness 0..1 like the Brown bar: ~0.7 is golden, 1 is burnt).</summary>
        public void Brown(ICollection<string> ids, float doneness)
        {
            foreach (var p in pieces)
                if (ids == null || ids.Count == 0 || ids.Contains(p.id)) p.brown = Mathf.Max(p.brown, doneness);
        }

        /// <summary>Everything in there cooks a little (simmering).</summary>
        public void CookAll(float amount)
        {
            foreach (var p in pieces) p.brown = Mathf.Min(0.72f, p.brown + amount);
        }

        /// <summary>Stirring: everything swirls round by this many degrees.</summary>
        public void Stir(float degrees)
        {
            stirAngle += degrees;
            stirringUntil = Time.unscaledTime + 0.3f;
            foreach (var p in pieces)
            {
                float k = 1f - p.dist / Radius * 0.5f;     // the middle turns faster
                p.angle += degrees * k * Random.Range(0.6f, 1.1f);
                p.spin += degrees * Random.Range(-1.5f, 1.5f);
                p.dist = Mathf.Clamp(p.dist + Random.Range(-0.01f, 0.01f), 0f, Radius - 0.05f);
            }
        }

        /// <summary>A toss of the pan: everything jumps.</summary>
        public void Toss()
        {   // the pan jumps, the sandok stays put: a toss must not look like stirring
            foreach (var p in pieces)
                if (Random.value < 0.8f) { p.vy = Random.Range(0.5f, 1.0f); p.angle += Random.Range(-25f, 25f); }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            level = Mathf.MoveTowards(level, targetLevel, dt * 0.12f);
            liquidColor = Color.Lerp(liquidColor, targetColor, dt * 1.5f);
            if (liquid != null)
            {
                float d = WidthAt(level) * 2f, half = Mathf.Clamp((level - Floor) / 2f, 0.002f, 0.008f);
                float wobble = Heat > 0.5f && !oily ? Mathf.Sin(Time.time * 9f) * 0.002f * Heat : 0f;
                liquid.localScale = new Vector3(d, half, d);
                liquid.localPosition = new Vector3(0f, level - half + wobble, 0f);
                liquidR.material.color = liquidColor;
            }
            if (stream != null && stream.gameObject.activeSelf)
            {
                float top = Rim + 0.35f;
                stream.localPosition = new Vector3(0.12f, (top + level) / 2f, 0f);
                stream.localScale = new Vector3(0.025f + Mathf.Sin(Time.time * 30f) * 0.003f, (top - level) / 2f, 0.025f);
            }

            foreach (var p in pieces)
            {
                // where it rests: on the bottom, or in the sauce with the top poking out (leaves float on top)
                float bed = BedAt(p.dist) + p.size * 0.45f, rest = bed;
                if (level > Floor + 0.02f) rest = Mathf.Max(bed, p.floats ? level + p.size * 0.15f : level - p.size * 0.25f);
                Vector3 lp = p.t.localPosition;
                float y = lp.y;
                if (p.hop > 0f || p.vy != 0f || y > rest + 0.001f)
                {   // falling in / tossed
                    if (p.hop > 0f) { y = rest + p.hop; p.hop = 0f; }
                    p.vy -= 3.2f * dt;
                    y += p.vy * dt;
                    if (y <= rest) { y = rest; p.vy = 0f; }
                }
                else y = Mathf.MoveTowards(y, rest, dt * 0.2f);
                // simmering: things bob in the bubbles
                if (Heat > 0.55f && level > Floor + 0.06f && !oily) y += Mathf.Sin(Time.time * 6f + p.angle) * 0.004f * Heat;
                float a = p.angle * Mathf.Deg2Rad;
                p.t.localPosition = new Vector3(Mathf.Cos(a) * p.dist, y, Mathf.Sin(a) * p.dist);
                var e = p.t.localRotation.eulerAngles;
                p.t.localRotation = Quaternion.Euler(e.x, p.spin, e.z);

                // colour: raw -> golden/brown (0.7) -> burnt (1); in a dark sauce it soaks up the colour
                if (!oily && level > Floor + 0.04f) p.sauce = Mathf.MoveTowards(p.sauce, 0.45f, dt * 0.03f);
                float b = p.brown;
                Color c = b < 0.7f ? Color.Lerp(p.raw, p.cooked, b / 0.7f) : Color.Lerp(p.cooked, new Color(0.12f, 0.08f, 0.05f), (b - 0.7f) / 0.3f);
                if (p.sauce > 0f && liquidColor.grayscale < 0.45f) c = Color.Lerp(c, liquidColor * 1.3f, p.sauce);
                if (p.id == "asukal") { c = Color.Lerp(p.raw, p.cooked, b); if (b > 0.5f && p.t.localScale.x > 0.01f) p.t.localScale *= 1f - dt * 0.8f; }   // melting
                var m = p.rs[0].material;
                m.color = Color.Lerp(m.color, c, dt * 4f);
                if (p.rs.Length > 1)
                    for (int k = 1; k < p.rs.Length; k++)
                    {   // the details (fat, skin, bone) brown too, less
                        var mk = p.rs[k].material;
                        if (!mk.HasProperty("_Color")) continue;
                        var dk = mk.color;
                        Color target = b > 0.3f ? Color.Lerp(dk, Color.Lerp(dk, p.cooked, 0.6f), dt * 0.4f * b) : dk;
                        mk.color = target;
                    }
            }

            UpdateFx(dt);
            UpdateHands(dt);
        }

        // ------------------------------------------------------------------ your hands (the avatar is hidden in the close-up)
        //   right (screen right): holds the wooden sandok; it rests in the food and goes round when you stir or toss
        //   left (screen left): rests on the rim; picks the ingredient up in a pinch, lets go over the pot, comes back
        // Real hand meshes come from CookPieces.fbx (Tools/Blender/build_cook_pieces.py); simple shapes if it's missing.
        // The pot is seen from the +z side, so screen right is -x here.
        const float HandScale = 1.6f;
        Transform handsRoot, rightHand, leftHand, sandok;
        MeshFilter leftSkin, leftNails, leftSleeve;
        bool realHands, leftPinching;
        float stirAngle, stirringUntil = -10f, dropAt = -10f;
        Vector3 leftRest = new Vector3(0.5f, 0.49f, 0.34f);

        static void Gloss(Renderer r, float v)
        {
            var m = r.material;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", v);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", v);
        }

        static MeshFilter MeshObj(Transform parent, Mesh mesh, Color c, float gloss, string name)
        {
            var g = Prim(PrimitiveType.Cube, parent, c);
            g.name = name;
            var mf = g.GetComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            Gloss(g.GetComponent<Renderer>(), gloss);
            return mf;
        }

        static Transform Hand(Transform parent, Color skin, Color sleeve, string name)
        {   // fallback: simple shapes
            var h = new GameObject(name).transform;
            h.SetParent(parent, false);
            var palm = Prim(PrimitiveType.Sphere, h, skin); palm.transform.localScale = new Vector3(0.1f, 0.06f, 0.12f);
            for (int i = 0; i < 4; i++)
            {
                var f = Prim(PrimitiveType.Capsule, h, skin);
                f.transform.localPosition = new Vector3(-0.033f + i * 0.022f, -0.01f, -0.07f);
                f.transform.localRotation = Quaternion.Euler(80f, 0f, 0f);
                f.transform.localScale = new Vector3(0.022f, 0.03f, 0.022f);
            }
            var arm = Prim(PrimitiveType.Cylinder, h, sleeve);
            arm.transform.localPosition = new Vector3(0f, 0.02f, 0.42f);
            arm.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            arm.transform.localScale = new Vector3(0.11f, 0.28f, 0.11f);
            return h;
        }

        void BuildHands()
        {
            if (handsRoot != null) Destroy(handsRoot.gameObject);
            var gm = GameManager.Instance;
            Color skin = new Color(0.86f, 0.64f, 0.48f), sleeve = new Color(0.96f, 0.55f, 0.35f);
            if (gm != null && gm.Data != null)
            {
                var look = OwnerActor.GetLook(gm.Data);
                skin = StaffLook.Skin[((look.skin % StaffLook.Skin.Length) + StaffLook.Skin.Length) % StaffLook.Skin.Length];
                sleeve = StaffLook.Uniform[((look.shirt % StaffLook.Uniform.Length) + StaffLook.Uniform.Length) % StaffLook.Uniform.Length];
            }
            Color nail = Color.Lerp(skin, new Color(1f, 0.87f, 0.85f), 0.55f);
            var wood = new Color(0.66f, 0.45f, 0.27f);
            handsRoot = new GameObject("Your hands").transform;
            handsRoot.SetParent(transform, false);
            sandok = new GameObject("Sandok").transform;
            sandok.SetParent(handsRoot, false);
            realHands = M("Hand_Grip") != null && M("Hand_Relaxed") != null && M("Sandok") != null;
            if (realHands)
            {
                sandok.localScale = Vector3.one * HandScale;
                MeshObj(sandok, M("Sandok"), wood, 0.25f, "Wood");
                // the fist sits on the handle near the top, thumb toward the top end
                rightHand = new GameObject("Right hand").transform;
                rightHand.SetParent(sandok, false);
                rightHand.localPosition = new Vector3(0f, 0.27f, 0f);
                rightHand.localRotation = Quaternion.Euler(0f, 0f, 90f);
                MeshObj(rightHand, M("Hand_Grip"), skin, 0.3f, "Skin");
                MeshObj(rightHand, M("Hand_Grip_Nails"), nail, 0.6f, "Nails");
                MeshObj(rightHand, M("Hand_Grip_Sleeve"), sleeve, 0.1f, "Sleeve");
                // left hand: the right-hand mesh mirrored
                leftHand = new GameObject("Left hand").transform;
                leftHand.SetParent(handsRoot, false);
                leftHand.localScale = new Vector3(-HandScale, HandScale, HandScale);
                leftSkin = MeshObj(leftHand, M("Hand_Relaxed"), skin, 0.3f, "Skin");
                leftNails = MeshObj(leftHand, M("Hand_Relaxed_Nails"), nail, 0.6f, "Nails");
                leftSleeve = MeshObj(leftHand, M("Hand_Relaxed_Sleeve"), sleeve, 0.1f, "Sleeve");
                leftPinching = false;
            }
            else
            {
                var handle = Prim(PrimitiveType.Cylinder, sandok, wood);
                handle.transform.localPosition = new Vector3(0f, 0.2f, 0f);
                handle.transform.localScale = new Vector3(0.024f, 0.2f, 0.024f);
                var bowl = Prim(PrimitiveType.Sphere, sandok, wood);
                bowl.transform.localScale = new Vector3(0.09f, 0.03f, 0.11f);
                rightHand = Hand(handsRoot, skin, sleeve, "Right hand");
                leftHand = Hand(handsRoot, skin, sleeve, "Left hand");
            }
            leftHand.localPosition = leftRest;
            leftHand.localRotation = LeftFacing(leftRest);
        }

        /// <summary>The left hand's fingers point in toward the middle of the pot (its forearm points away).</summary>
        static Quaternion LeftFacing(Vector3 at)
        {
            var inward = new Vector3(-at.x, 0f, -at.z);
            if (inward.sqrMagnitude < 0.001f) inward = Vector3.back;
            return Quaternion.LookRotation(-inward.normalized, Vector3.up) * Quaternion.Euler(-8f, 0f, 0f);
        }

        void SetLeftPose(bool pinch)
        {
            if (!realHands || pinch == leftPinching) return;
            leftPinching = pinch;
            string n = pinch ? "Hand_Pinch" : "Hand_Relaxed";
            leftSkin.sharedMesh = M(n); leftNails.sharedMesh = M(n + "_Nails"); leftSleeve.sharedMesh = M(n + "_Sleeve");
        }

        /// <summary>Your left hand drops an ingredient in (called by Add).</summary>
        void DropHand() => dropAt = Time.unscaledTime;

        void UpdateHands(float dt)
        {
            if (handsRoot == null) return;
            bool stirring = Time.unscaledTime < stirringUntil;
            float a = (stirAngle + (stirring ? 0f : 35f)) * Mathf.Deg2Rad;
            float r = stirring ? 0.17f : 0.12f;
            float food = Mathf.Max(level, Floor + 0.02f);

            if (realHands)
            {
                // the paddle sits in the food; the handle leans out toward the right of the screen, your fist on top,
                // your forearm coming toward you over the near rim
                Vector3 tip = new Vector3(Mathf.Cos(a) * r + 0.06f, food + 0.07f, Mathf.Sin(a) * r * 0.8f - 0.02f);
                Vector3 up = new Vector3(-0.42f, 0.9f, 0.06f).normalized;
                Vector3 toYou = new Vector3(0f, 0.15f, 1f);
                toYou = (toYou - up * Vector3.Dot(toYou, up)).normalized;
                sandok.localPosition = Vector3.Lerp(sandok.localPosition, tip, dt * 12f);
                sandok.localRotation = Quaternion.Slerp(sandok.localRotation, Quaternion.LookRotation(toYou, up), dt * 10f);
            }
            else
            {
                Vector3 tip = new Vector3(Mathf.Cos(a) * r - 0.05f, food + 0.01f, Mathf.Sin(a) * r * 0.8f + 0.04f);
                Vector3 grip = tip + new Vector3(-0.12f, 0.36f, 0.26f);
                sandok.localPosition = Vector3.Lerp(sandok.localPosition, tip, dt * 12f);
                sandok.localRotation = Quaternion.Slerp(sandok.localRotation, Quaternion.FromToRotation(Vector3.up, (grip - tip).normalized), dt * 12f);
                rightHand.localPosition = Vector3.Lerp(rightHand.localPosition, grip + new Vector3(0f, 0.02f, 0.02f), dt * 12f);
                rightHand.localRotation = Quaternion.Slerp(rightHand.localRotation, Quaternion.Euler(35f, 20f, 0f), dt * 8f);
            }

            // left: from the rim it carries the ingredient in a pinch over the middle, opens to let go, comes back
            const float drop = 0.9f;
            float t = Time.unscaledTime - dropAt;
            Vector3 target = leftRest;
            Vector3 over = new Vector3(0.12f, Mathf.Max(0.62f, food + 0.4f), 0.12f);
            if (t < drop) target = Vector3.Lerp(leftRest, over, Mathf.Sin(Mathf.Clamp01(t / drop) * Mathf.PI));
            SetLeftPose(t < drop * 0.45f);
            leftHand.localPosition = Vector3.Lerp(leftHand.localPosition, target, dt * 14f);
            if (realHands)
            {
                float open = t < drop ? Mathf.Sin(Mathf.Clamp01(t / drop) * Mathf.PI) : 0f;
                leftHand.localRotation = Quaternion.Slerp(leftHand.localRotation, LeftFacing(leftRest) * Quaternion.Euler(open * 18f, 0f, 0f), dt * 10f);
            }
            else
            {
                float open = t < drop ? Mathf.Sin(Mathf.Clamp01(t / drop) * Mathf.PI) : 0f;
                leftHand.localRotation = Quaternion.Euler(20f + open * 40f, -30f + open * 20f, 0f);
            }
        }

        void UpdateFx(float dt)
        {
            bool broth = !oily && level > Floor + 0.06f;
            bool hasLiquid = liquid != null && liquid.gameObject.activeSelf;
            if (Time.time >= nextFx && Heat > 0.35f && hasLiquid)
            {
                nextFx = Time.time + Mathf.Lerp(0.25f, 0.04f, Heat);
                float a = Random.Range(0f, Mathf.PI * 2f), r = Mathf.Sqrt(Random.value) * (Mathf.Min(Radius, WidthAt(Mathf.Max(level, Floor + 0.02f))) - 0.03f);
                if (broth)
                {   // a bubble on the surface, and now and then a puff of steam
                    Spawn(new Vector3(Mathf.Cos(a) * r, level + 0.005f, Mathf.Sin(a) * r), Vector3.zero, 0.5f, Color.Lerp(liquidColor, Color.white, 0.35f), 0.03f, PrimitiveType.Sphere);
                    if (Random.value < Heat * 0.5f)
                        Spawn(new Vector3(Mathf.Cos(a) * r * 0.6f, level + 0.03f, Mathf.Sin(a) * r * 0.6f), new Vector3(Random.Range(-0.03f, 0.03f), 0.28f, Random.Range(-0.03f, 0.03f)), 1.6f, new Color(0.96f, 0.96f, 0.96f), 0.05f, PrimitiveType.Sphere);
                }
                else if (oily)
                {   // hot oil spits little bright drops
                    Spawn(new Vector3(Mathf.Cos(a) * r, level + 0.01f, Mathf.Sin(a) * r), new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(0.4f, 0.8f), Random.Range(-0.15f, 0.15f)), 0.35f, new Color(1f, 0.92f, 0.55f), 0.012f, PrimitiveType.Sphere);
                }
            }
            for (int i = fx.Count - 1; i >= 0; i--)
            {
                var f = fx[i];
                fxLife[i] -= dt;
                if (f == null || fxLife[i] <= 0f)
                {
                    if (f != null) Destroy(f.gameObject);
                    fx.RemoveAt(i); fxVel.RemoveAt(i); fxLife.RemoveAt(i);
                    continue;
                }
                var v = fxVel[i];
                if (v.y > 0.35f || v.y < 0f) v.y -= 2.5f * dt;   // spitting oil falls back
                fxVel[i] = v;
                f.localPosition += v * dt;
                bool steam = v.y > 0.2f && v.y < 0.35f;
                f.localScale = steam ? f.localScale * (1f + dt * 0.9f) : f.localScale * (v == Vector3.zero ? 1f + dt * 2.2f : 1f);   // steam spreads, bubbles swell then pop
            }
        }

        void Spawn(Vector3 pos, Vector3 vel, float life, Color c, float size, PrimitiveType t)
        {
            if (fx.Count > 60) return;
            var g = Prim(t, transform, c);
            g.transform.localPosition = pos;
            g.transform.localScale = new Vector3(size, size * (vel == Vector3.zero ? 0.5f : 1f), size);
            fx.Add(g.transform); fxVel.Add(vel); fxLife.Add(life);
        }
    }
}
