using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>One decoration the player can buy and place (GameManager.Decor.cs).</summary>
    public class DecorDef
    {
        public string id, name, nameEn;
        public int price;
        public int w = 1, d = 1;        // footprint in 0.5 m cells (before rotating)
        public Color[] colors;          // the main colour the player can switch between ("Color" button)
        public string Name => Lang.T(name, nameEn);
    }

    /// <summary>
    /// The decoration catalog and how each piece is built (simple shapes in the game's toy style, outlined like the
    /// rest of the stall). Every piece is built around its own origin on the floor, facing -Z (the street).
    /// </summary>
    public static class DecorLibrary
    {
        static readonly Color Terracotta = new Color(0.78f, 0.45f, 0.3f), Leaf = new Color(0.36f, 0.68f, 0.35f),
                              LeafLight = new Color(0.48f, 0.78f, 0.42f), WoodC = new Color(0.62f, 0.42f, 0.26f),
                              Dark = new Color(0.22f, 0.2f, 0.22f), Cream = new Color(0.98f, 0.95f, 0.88f);

        public static readonly List<DecorDef> Catalog = new List<DecorDef>
        {
            new DecorDef { id = "plant",   name = "Halaman sa paso", nameEn = "Potted plant", price = 80,
                           colors = new[] { Terracotta, new Color(0.95f, 0.95f, 0.92f), new Color(0.35f, 0.55f, 0.85f), new Color(0.95f, 0.75f, 0.3f) } },
            new DecorDef { id = "palm",    name = "Palmera sa paso", nameEn = "Palm in a pot", price = 160,
                           colors = new[] { Terracotta, new Color(0.3f, 0.3f, 0.32f), new Color(0.9f, 0.9f, 0.86f) } },
            new DecorDef { id = "flowers", name = "Kahon ng bulaklak", nameEn = "Flower box", price = 110, w = 2,
                           colors = new[] { new Color(0.95f, 0.35f, 0.45f), new Color(1f, 0.82f, 0.25f), new Color(0.7f, 0.45f, 0.95f), new Color(0.98f, 0.98f, 0.98f) } },
            new DecorDef { id = "menu",    name = "Menu board", nameEn = "Menu board", price = 120,
                           colors = new[] { new Color(0.22f, 0.4f, 0.3f), Dark, new Color(0.75f, 0.25f, 0.2f) } },
            new DecorDef { id = "parol",   name = "Parol", nameEn = "Parol (star lantern)", price = 220,
                           colors = new[] { new Color(0.95f, 0.3f, 0.3f), new Color(1f, 0.82f, 0.25f), new Color(0.35f, 0.6f, 0.95f), new Color(0.95f, 0.5f, 0.8f) } },
            new DecorDef { id = "bench",   name = "Upuang kahoy", nameEn = "Wooden bench", price = 180, w = 2,
                           colors = new[] { WoodC, new Color(0.45f, 0.3f, 0.2f), new Color(0.35f, 0.6f, 0.75f), new Color(0.85f, 0.35f, 0.3f) } },
            new DecorDef { id = "lamp",    name = "Ilaw na nakatayo", nameEn = "Standing lamp", price = 120,
                           colors = new[] { new Color(1f, 0.9f, 0.6f), new Color(0.95f, 0.6f, 0.45f), new Color(0.7f, 0.9f, 0.75f) } },
            new DecorDef { id = "water",   name = "Dispenser ng tubig", nameEn = "Water dispenser", price = 150,
                           colors = new[] { new Color(0.95f, 0.95f, 0.95f), new Color(0.35f, 0.55f, 0.85f), Dark } },
            new DecorDef { id = "bamboo",  name = "Divider na kawayan", nameEn = "Bamboo screen", price = 140, w = 2,
                           colors = new[] { new Color(0.8f, 0.7f, 0.4f), new Color(0.55f, 0.7f, 0.35f), new Color(0.6f, 0.45f, 0.28f) } },
            new DecorDef { id = "flag",    name = "Bandera", nameEn = "Banner flag", price = 130,
                           colors = new[] { new Color(0.95f, 0.3f, 0.3f), new Color(0.3f, 0.55f, 0.95f), new Color(1f, 0.8f, 0.25f), new Color(0.35f, 0.75f, 0.45f) } },
            new DecorDef { id = "bilao",   name = "Bilao sa estante", nameEn = "Woven tray rack", price = 110,
                           colors = new[] { new Color(0.85f, 0.7f, 0.45f), new Color(0.7f, 0.55f, 0.35f) } },
            new DecorDef { id = "videoke", name = "Videoke", nameEn = "Videoke machine", price = 400,
                           colors = new[] { new Color(0.9f, 0.25f, 0.3f), new Color(0.25f, 0.35f, 0.75f), Dark, new Color(0.95f, 0.6f, 0.2f) } },
        };

        public static DecorDef Get(string id) => Catalog.Find(d => d.id == id);

        /// <summary>Builds the piece (no colliders on the parts; the caller adds one box for tapping).</summary>
        public static GameObject Build(string id, int colorIndex)
        {
            var def = Get(id);
            var root = new GameObject("Decor " + id);
            if (def == null) return root;
            Color c = def.colors[Mathf.Abs(colorIndex) % def.colors.Length];
            var t = root.transform;
            if (BuildModel(id, t, c)) return root;
            switch (id)
            {
                case "plant":
                    Cyl(t, new Vector3(0f, 0.16f, 0f), new Vector3(0.32f, 0.16f, 0.32f), c);
                    Cyl(t, new Vector3(0f, 0.325f, 0f), new Vector3(0.28f, 0.01f, 0.28f), new Color(0.35f, 0.24f, 0.16f));
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        var leaf = Sph(t, new Vector3(Mathf.Cos(a) * 0.11f, 0.5f + (i % 2) * 0.1f, Mathf.Sin(a) * 0.11f), new Vector3(0.18f, 0.3f, 0.18f), i % 2 == 0 ? Leaf : LeafLight);
                        leaf.transform.localRotation = Quaternion.Euler(Mathf.Sin(a) * 25f, 0f, -Mathf.Cos(a) * 25f);
                    }
                    break;
                case "palm":
                    Cyl(t, new Vector3(0f, 0.18f, 0f), new Vector3(0.36f, 0.18f, 0.36f), c);
                    Cyl(t, new Vector3(0f, 0.7f, 0f), new Vector3(0.08f, 0.4f, 0.08f), new Color(0.55f, 0.4f, 0.25f));
                    for (int i = 0; i < 7; i++)
                    {
                        var frond = Box(t, Vector3.zero, new Vector3(0.12f, 0.02f, 0.6f), i % 2 == 0 ? Leaf : LeafLight);
                        frond.transform.localRotation = Quaternion.Euler(28f, i * 360f / 7f, 0f);
                        frond.transform.localPosition = new Vector3(0f, 1.12f, 0f) + frond.transform.localRotation * new Vector3(0f, 0f, 0.25f);
                    }
                    break;
                case "flowers":
                    Box(t, new Vector3(0f, 0.14f, 0f), new Vector3(0.9f, 0.28f, 0.32f), WoodC);
                    Box(t, new Vector3(0f, 0.29f, 0f), new Vector3(0.84f, 0.04f, 0.26f), new Color(0.35f, 0.24f, 0.16f));
                    for (int i = 0; i < 7; i++)
                    {
                        float x = -0.36f + i * 0.12f;
                        Sph(t, new Vector3(x, 0.4f, (i % 2) * 0.06f - 0.03f), new Vector3(0.14f, 0.14f, 0.14f), Leaf);
                        Sph(t, new Vector3(x, 0.48f, (i % 2) * 0.06f - 0.03f), new Vector3(0.09f, 0.09f, 0.09f), i % 3 == 2 ? Cream : c);
                    }
                    break;
                case "menu":
                    var board = Box(t, new Vector3(0f, 0.5f, 0f), new Vector3(0.5f, 0.7f, 0.04f), c);
                    board.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
                    Box(board.transform, new Vector3(0f, 0f, 0.8f), new Vector3(1.1f, 1.08f, 0.6f), WoodC);   // wooden frame behind
                    for (int i = 0; i < 4; i++)   // chalk lines
                        Box(board.transform, new Vector3(-0.1f + (i % 2) * 0.05f, 0.3f - i * 0.18f, -0.7f), new Vector3(0.6f - (i % 2) * 0.2f, 0.04f, 0.1f), Cream);
                    var leg = Box(t, new Vector3(0f, 0.42f, 0.16f), new Vector3(0.04f, 0.84f, 0.04f), WoodC);
                    leg.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);
                    break;
                case "parol":
                    Cyl(t, new Vector3(0f, 0.04f, 0f), new Vector3(0.3f, 0.04f, 0.3f), Dark);
                    Cyl(t, new Vector3(0f, 0.75f, 0f), new Vector3(0.04f, 0.72f, 0.04f), WoodC);
                    var star = new GameObject("Star").transform;
                    star.SetParent(t, false);
                    star.localPosition = new Vector3(0f, 1.55f, 0f);
                    for (int i = 0; i < 5; i++)   // five points
                    {
                        var p = Box(star, Vector3.zero, new Vector3(0.1f, 0.32f, 0.06f), c);
                        p.transform.localRotation = Quaternion.Euler(0f, 0f, i * 72f);
                        p.transform.localPosition = p.transform.localRotation * new Vector3(0f, 0.15f, 0f);
                    }
                    Sph(star, Vector3.zero, new Vector3(0.18f, 0.18f, 0.08f), Cream);
                    for (int i = 0; i < 2; i++)   // tails
                        Box(star, new Vector3(-0.05f + i * 0.1f, -0.36f, 0f), new Vector3(0.025f, 0.28f, 0.01f), c).transform.localRotation = Quaternion.Euler(0f, 0f, (i - 0.5f) * 20f);
                    break;
                case "bench":
                    Box(t, new Vector3(0f, 0.42f, 0f), new Vector3(0.95f, 0.06f, 0.32f), c);
                    Box(t, new Vector3(0f, 0.7f, 0.15f), new Vector3(0.95f, 0.22f, 0.04f), c);
                    foreach (float x in new[] { -0.4f, 0.4f })
                    {
                        Box(t, new Vector3(x, 0.2f, -0.1f), new Vector3(0.05f, 0.4f, 0.05f), WoodC * 0.85f);
                        Box(t, new Vector3(x, 0.4f, 0.12f), new Vector3(0.05f, 0.8f, 0.05f), WoodC * 0.85f);
                    }
                    break;
                case "lamp":
                    Cyl(t, new Vector3(0f, 0.03f, 0f), new Vector3(0.3f, 0.03f, 0.3f), Dark);
                    Cyl(t, new Vector3(0f, 0.7f, 0f), new Vector3(0.035f, 0.68f, 0.035f), Dark);
                    Cyl(t, new Vector3(0f, 1.42f, 0f), new Vector3(0.34f, 0.12f, 0.34f), c);
                    Sph(t, new Vector3(0f, 1.36f, 0f), new Vector3(0.12f, 0.12f, 0.12f), new Color(1f, 0.97f, 0.8f));
                    break;
                case "water":
                    Box(t, new Vector3(0f, 0.45f, 0f), new Vector3(0.36f, 0.9f, 0.34f), c);
                    Cyl(t, new Vector3(0f, 1.12f, 0f), new Vector3(0.3f, 0.2f, 0.3f), new Color(0.55f, 0.78f, 0.95f));
                    Box(t, new Vector3(-0.07f, 0.62f, -0.18f), new Vector3(0.05f, 0.05f, 0.04f), new Color(0.3f, 0.5f, 0.95f));
                    Box(t, new Vector3(0.07f, 0.62f, -0.18f), new Vector3(0.05f, 0.05f, 0.04f), new Color(0.95f, 0.3f, 0.3f));
                    break;
                case "bamboo":
                    for (int i = 0; i < 9; i++)
                    {
                        float x = -0.42f + i * 0.105f;
                        Cyl(t, new Vector3(x, 0.65f, 0f), new Vector3(0.09f, 0.65f, 0.09f), i % 2 == 0 ? c : c * 0.9f);
                        for (int k = 0; k < 3; k++)   // joints
                            Cyl(t, new Vector3(x, 0.35f + k * 0.38f, 0f), new Vector3(0.1f, 0.015f, 0.1f), c * 0.75f);
                    }
                    break;
                case "flag":
                    Cyl(t, new Vector3(0f, 0.05f, 0f), new Vector3(0.24f, 0.05f, 0.24f), Dark);
                    Cyl(t, new Vector3(0f, 1.0f, 0f), new Vector3(0.035f, 1.0f, 0.035f), new Color(0.85f, 0.85f, 0.85f));
                    Box(t, new Vector3(0.24f, 1.7f, 0f), new Vector3(0.45f, 0.3f, 0.02f), c);
                    Box(t, new Vector3(0.24f, 1.62f, -0.012f), new Vector3(0.45f, 0.06f, 0.01f), Cream);
                    Sph(t, new Vector3(0f, 2.02f, 0f), new Vector3(0.07f, 0.07f, 0.07f), new Color(1f, 0.8f, 0.25f));
                    break;
                case "bilao":
                    foreach (float x in new[] { -0.18f, 0.18f })
                        Box(t, new Vector3(x, 0.55f, 0.06f), new Vector3(0.04f, 1.1f, 0.04f), WoodC);
                    for (int i = 0; i < 3; i++)
                    {
                        var tray = Cyl(t, new Vector3(0f, 0.35f + i * 0.33f, -0.02f), new Vector3(0.38f, 0.015f, 0.38f), i % 2 == 0 ? c : c * 0.88f);
                        tray.transform.localRotation = Quaternion.Euler(-70f, 0f, 0f);
                    }
                    break;
                case "videoke":
                    Box(t, new Vector3(0f, 0.45f, 0f), new Vector3(0.5f, 0.9f, 0.4f), c);
                    Box(t, new Vector3(0f, 0.68f, -0.205f), new Vector3(0.38f, 0.28f, 0.02f), new Color(0.3f, 0.75f, 0.95f));
                    foreach (float x in new[] { -0.13f, 0.13f })
                        Cyl(t, new Vector3(x, 0.28f, -0.205f), new Vector3(0.16f, 0.01f, 0.16f), Dark).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Box(t, new Vector3(0f, 0.92f, 0.1f), new Vector3(0.06f, 0.05f, 0.06f), Dark);   // mic holder
                    Cyl(t, new Vector3(0f, 1.0f, 0.1f), new Vector3(0.04f, 0.07f, 0.04f), new Color(0.85f, 0.85f, 0.85f));
                    break;
            }
            return root;
        }

        static readonly Dictionary<Color, Material> tintMats = new Dictionary<Color, Material>();

        /// <summary>The detailed Blender model (Tools/Blender/build_decor.py). Its "Tint_*" part takes the chosen colour.</summary>
        static bool BuildModel(string id, Transform t, Color c)
        {
            var go = ModelLibrary.Spawn("Dec_" + id, t, Vector3.zero, 180f, Vector3.one);
            if (go == null) return false;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.name.StartsWith("Tint") || r.sharedMaterial == null) continue;
                if (!tintMats.TryGetValue(c, out var m) || m == null)
                {
                    m = new Material(r.sharedMaterial) { name = "DecorTint", color = c };
                    tintMats[c] = m;
                }
                r.sharedMaterial = m;
            }
            return true;
        }

        static GameObject Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Color c)
        {
            var g = GameObject.CreatePrimitive(type);
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().material.color = c;
            return g;
        }
        static GameObject Box(Transform p, Vector3 pos, Vector3 s, Color c) => Prim(PrimitiveType.Cube, p, pos, s, c);
        static GameObject Cyl(Transform p, Vector3 pos, Vector3 s, Color c) => Prim(PrimitiveType.Cylinder, p, pos, s, c);
        static GameObject Sph(Transform p, Vector3 pos, Vector3 s, Color c) => Prim(PrimitiveType.Sphere, p, pos, s, c);
    }
}
