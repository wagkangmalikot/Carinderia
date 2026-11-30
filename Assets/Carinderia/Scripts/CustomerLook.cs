using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Gives every walk-in customer their own look, so the line isn't full of twins. The customer models
    /// (Tools/Blender/build_people_looks.py) carry every eye style ("Eyes_sparkle"...), mouth ("Mouth_grin"...),
    /// hair style ("Hair_bob"...), outfit piece ("Outfit_jacket"...) and round glasses ("Acc_glasses") as separate
    /// meshes; one of each is shown.
    /// Skin, hair, iris, shirt and pants are repainted in a per-customer copy of the palette (like StaffLook), and
    /// the height varies a little. Regulars keep their original, designed look so you can recognise them.
    /// </summary>
    public static class CustomerLook
    {
        class TypeInfo
        {
            public int skin, hair, iris, shirt, pants;      // palette swatches (build_assets.PALETTE) used only by that part
            public string eyes, hairStyle;                  // the original look
            public string[] hairStyles;
            public Color[] hairColours;                     // null: the usual mix
            public float glasses = 0.22f;                   // chance of round glasses
            public bool pantsMatchShirt;                    // scrubs: top and trousers the same colour
            public string[] outfits = new string[0];        // outfit pieces this type can wear over the shirt
            public int extraSwatch = -1;                    // one more part to recolour (the worker's safety vest)
            public Color[] extraColours;
        }

        /// <summary>The customer's second outfit colour ("outfit_2nd" swatch): jackets, vests, stripes, dots, dresses.</summary>
        const int OutfitSw = 77;

        static readonly Dictionary<string, TypeInfo> Types = new Dictionary<string, TypeInfo>
        {
            { "Customer_Worker",  new TypeInfo { skin = 34, hair = 35, iris = 68, shirt = 44, pants = 37, eyes = "bead",    hairStyle = "short",
                                                 hairStyles = new[] { "short", "curly", "buzz" }, extraSwatch = 38, extraColours = new[] { C(1.00f, 0.66f, 0.33f), C(0.80f, 0.95f, 0.30f), C(1.00f, 0.86f, 0.32f), C(0.98f, 0.45f, 0.30f) } } },
            { "Customer_Student", new TypeInfo { skin = 32, hair = 64, iris = 69, shirt = 73, pants = 40, eyes = "round",   hairStyle = "short",
                                                 hairStyles = new[] { "short", "spiky", "curly", "pigtails", "bob", "buzz" }, outfits = new[] { "stripes", "dots", "jacket", "sweater" } } },
            { "Customer_Tita",    new TypeInfo { skin = 33, hair = 66, iris = 68, shirt = 74, pants = 43, eyes = "happy",   hairStyle = "bun",
                                                 hairStyles = new[] { "bun", "bob", "curly", "long", "short" }, outfits = new[] { "dots", "stripes", "jacket", "vest" } } },
            { "Customer_Office",  new TypeInfo { skin = 32, hair = 66, iris = 70, shirt = 6,  pants = 41, eyes = "sleepy",  hairStyle = "short",
                                                 hairStyles = new[] { "short", "buzz", "spiky", "curly", "bob", "long" }, outfits = new[] { "jacket", "vest", "sweater", "stripes" } } },
            { "Customer_Vlogger", new TypeInfo { skin = 32, hair = 65, iris = 70, shirt = 47, pants = 37, eyes = "lashes",  hairStyle = "bob",
                                                 hairStyles = new[] { "bob", "long", "pigtails", "bun", "short", "curly" }, outfits = new[] { "dots", "stripes", "jacket", "sweater", "dress" } } },
            // anime-style types
            { "Customer_Schoolgirl", new TypeInfo { skin = 32, hair = 35, iris = 69, shirt = 4,  pants = 40, eyes = "anime",   hairStyle = "twintails",
                                                 hairStyles = new[] { "twintails", "hime", "long", "ponytail", "bob" }, outfits = new[] { "vest", "sweater", "jacket" }, glasses = 0.12f } },
            { "Customer_Gamer",   new TypeInfo { skin = 33, hair = 67, iris = 70, shirt = 1,  pants = 2,  eyes = "anime",   hairStyle = "shonen",
                                                 hairStyles = new[] { "shonen", "short", "bob", "ponytail", "spiky", "hime" }, outfits = new[] { "stripes", "dots" }, glasses = 0.3f } },
            { "Customer_Athlete", new TypeInfo { skin = 34, hair = 35, iris = 68, shirt = 25, pants = 26, eyes = "sparkle", hairStyle = "short",
                                                 hairStyles = new[] { "short", "buzz", "spiky", "shonen", "curly", "ponytail" }, outfits = new[] { "stripes", "jacket" }, glasses = 0f } },
            { "Customer_Nurse",   new TypeInfo { skin = 33, hair = 66, iris = 68, shirt = 28, pants = 59, eyes = "round",   hairStyle = "bun",
                                                 hairStyles = new[] { "bun", "ponytail", "bob", "hime", "short" }, outfits = new[] { "jacket", "sweater" }, pantsMatchShirt = true } },
            { "Customer_Lolo",    new TypeInfo { skin = 34, hair = 44, iris = 68, shirt = 11, pants = 1,  eyes = "happy",   hairStyle = "buzz",
                                                 hairStyles = new[] { "buzz", "short", "curly" }, outfits = new[] { "vest", "jacket", "sweater", "stripes" }, glasses = 0.75f,
                                                 hairColours = new[] { C(0.62f, 0.62f, 0.64f), C(0.85f, 0.85f, 0.86f), C(0.45f, 0.45f, 0.47f), C(0.96f, 0.95f, 0.93f) } } },
        };

        /// <summary>Every customer type (the spawner and the street use this list).</summary>
        public static readonly string[] AllTypes =
        {
            "Customer_Worker", "Customer_Student", "Customer_Tita", "Customer_Office", "Customer_Vlogger",
            "Customer_Schoolgirl", "Customer_Gamer", "Customer_Athlete", "Customer_Nurse", "Customer_Lolo",
        };

        /// <summary>Customer eye styles (each is an "Eyes_x" mesh in the customer models).</summary>
        public static readonly string[] Eyes =
            { "happy", "dot", "bead", "sparkle", "round", "sleepy", "lashes", "anime", "tsurime", "tareme", "star", "wink" };

        // The eye styles handed out most recently: the next customers get different ones, so faces in a line differ.
        static readonly List<string> recentEyes = new List<string>();
        const int RecentEyes = 6;

        static string PickEyes(System.Random rng)
        {
            var choices = new List<string>();
            foreach (var e in Eyes) if (!recentEyes.Contains(e)) choices.Add(e);
            string pick = choices.Count > 0 ? choices[rng.Next(choices.Count)] : Eyes[rng.Next(Eyes.Length)];
            recentEyes.Add(pick);
            if (recentEyes.Count > RecentEyes) recentEyes.RemoveAt(0);
            return pick;
        }

        static readonly string[] Mouths = { "smile", "smile", "grin", "cat", "o" };

        // Mostly natural hair (black and browns), sometimes grey, now and then a dyed colour.
        static readonly Color[] Hair =
        {
            C(0.10f, 0.08f, 0.07f), C(0.10f, 0.08f, 0.07f), C(0.10f, 0.08f, 0.07f), C(0.18f, 0.12f, 0.08f),
            C(0.30f, 0.18f, 0.10f), C(0.30f, 0.18f, 0.10f), C(0.50f, 0.30f, 0.17f), C(0.62f, 0.62f, 0.64f),
            C(0.82f, 0.48f, 0.24f), C(0.98f, 0.68f, 0.76f), C(0.40f, 0.45f, 0.85f), C(0.85f, 0.70f, 0.42f),
        };
        static readonly Color[] Iris =
        {
            C(0.46f, 0.28f, 0.17f), C(0.46f, 0.28f, 0.17f), C(0.30f, 0.18f, 0.10f), C(0.15f, 0.12f, 0.1f),
            C(0.32f, 0.56f, 0.86f), C(0.24f, 0.62f, 0.62f), C(0.35f, 0.62f, 0.3f),
        };
        static readonly Color[] Shirt =
        {
            C(0.45f, 0.82f, 0.80f), C(0.55f, 0.82f, 0.48f), C(0.99f, 0.99f, 0.97f), C(0.94f, 0.45f, 0.40f),
            C(0.45f, 0.68f, 0.93f), C(0.99f, 0.68f, 0.76f), C(0.78f, 0.70f, 0.94f), C(0.96f, 0.78f, 0.36f),
            C(0.98f, 0.56f, 0.48f), C(0.33f, 0.40f, 0.62f), C(0.74f, 0.76f, 0.80f), C(0.64f, 0.88f, 0.80f),
            C(1.00f, 0.93f, 0.64f), C(0.68f, 0.85f, 0.98f), C(0.25f, 0.24f, 0.26f),
        };
        static readonly Color[] Pants =
        {
            C(0.45f, 0.57f, 0.80f), C(0.33f, 0.40f, 0.62f), C(0.86f, 0.78f, 0.60f), C(0.25f, 0.24f, 0.26f),
            C(0.55f, 0.58f, 0.42f), C(0.62f, 0.42f, 0.26f), C(0.74f, 0.76f, 0.80f),
        };

        static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

        /// <summary>Is this a customer model with swappable looks?</summary>
        public static bool Supports(string modelName) => modelName != null && Types.ContainsKey(modelName);

        /// <summary>Gives this customer model a look. original: the designed look (regulars); otherwise random from seed.</summary>
        public static void Apply(GameObject model, string modelName, int seed, bool original)
        {
            if (model == null || !Types.TryGetValue(modelName, out TypeInfo t)) return;
            var rng = new System.Random(seed);
            string eyes = original ? t.eyes : PickEyes(rng);
            string mouth = original ? "smile" : Mouths[rng.Next(Mouths.Length)];
            string hair = original ? t.hairStyle : t.hairStyles[rng.Next(t.hairStyles.Length)];
            bool glasses = rng.NextDouble() < t.glasses && (!original || modelName == "Customer_Lolo");
            ShowOnly(model, "Eyes_", eyes);
            ShowOnly(model, "Mouth_", mouth);
            ShowOnly(model, "Hair_", hair);
            ShowOnly(model, "Acc_", glasses ? "glasses" : null);
            // About 3 in 4 walk-ins wear something over the shirt: a jacket, vest, sweater, stripes, dots or a dress.
            string outfit = !original && t.outfits.Length > 0 && rng.NextDouble() < 0.75 ? t.outfits[rng.Next(t.outfits.Length)] : null;
            ShowOnly(model, "Outfit_", outfit);
            if (!original)
            {
                float h = 0.93f + (float)rng.NextDouble() * 0.13f;          // a little taller or shorter
                float w = h * (0.96f + (float)rng.NextDouble() * 0.08f);     // ...and a little rounder or slimmer
                model.transform.localScale = new Vector3(w, h, w);
            }

            var baseMat = ModelLibrary.Palette;
            var src = baseMat != null ? baseMat.mainTexture as Texture2D : null;
            if (src == null || !src.isReadable) return;
            var tex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false)
                { filterMode = src.filterMode, wrapMode = TextureWrapMode.Clamp };
            var px = src.GetPixels32();
            Color hairColour;
            if (original)
                hairColour = SwatchColour(px, tex.width, tex.height, t.hair);
            else
            {
                var hairList = t.hairColours ?? Hair;
                hairColour = hairList[rng.Next(hairList.Length)];
                StaffLook.Paint(px, tex.width, tex.height, t.skin, StaffLook.Skin[rng.Next(StaffLook.Skin.Length)]);
                StaffLook.Paint(px, tex.width, tex.height, t.hair, hairColour);
                StaffLook.Paint(px, tex.width, tex.height, t.iris, Iris[rng.Next(Iris.Length)]);
                var shirt = Shirt[rng.Next(Shirt.Length)];
                StaffLook.Paint(px, tex.width, tex.height, t.shirt, shirt);
                StaffLook.Paint(px, tex.width, tex.height, t.pants, t.pantsMatchShirt ? shirt : Pants[rng.Next(Pants.Length)]);
                Color second;   // a second colour that isn't the shirt colour
                do second = rng.NextDouble() < 0.7 ? Shirt[rng.Next(Shirt.Length)] : Pants[rng.Next(Pants.Length)];
                while (second == shirt);
                StaffLook.Paint(px, tex.width, tex.height, OutfitSw, second);
                if (t.extraSwatch >= 0 && t.extraColours != null)
                    StaffLook.Paint(px, tex.width, tex.height, t.extraSwatch, t.extraColours[rng.Next(t.extraColours.Length)]);
            }
            StaffLook.Paint(px, tex.width, tex.height, StaffLook.HairHighlightSw, StaffLook.Highlight(hairColour));   // hair shine
            tex.SetPixels32(px);
            tex.Apply(false);
            var mat = new Material(baseMat) { mainTexture = tex, name = "CustomerLook (runtime)" };
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) if (mats[i] == baseMat) mats[i] = mat;
                r.sharedMaterials = mats;
            }
            model.AddComponent<LookCleanup>().Track(tex, mat);
        }

        /// <summary>The colour in the middle of one palette swatch (8 columns x 10 rows, row 0 at the top).</summary>
        static Color SwatchColour(Color32[] px, int w, int h, int swatch)
        {
            int x = Mathf.Clamp(Mathf.FloorToInt((swatch % 8 + 0.5f) / 8f * w), 0, w - 1);
            int y = Mathf.Clamp(Mathf.FloorToInt((1f - (swatch / 8 + 0.5f) / 10f) * h), 0, h - 1);
            return px[y * w + x];
        }

        /// <summary>Shows the child mesh named prefix+want (any Blender ".001" suffix ignored) and hides the rest of
        /// that group. want null hides the whole group. Models without the group are left alone.</summary>
        static void ShowOnly(GameObject model, string prefix, string want)
        {
            foreach (Transform c in model.GetComponentsInChildren<Transform>(true))
                if (c.name.StartsWith(prefix))
                    c.gameObject.SetActive(want != null && StaffLook.BaseName(c.name) == prefix + want);
        }

        /// <summary>Frees the customer's palette copy when they leave.</summary>
        class LookCleanup : MonoBehaviour
        {
            Texture2D tex;
            Material mat;
            public void Track(Texture2D t, Material m) { tex = t; mat = m; }
            void OnDestroy()
            {
                if (tex != null) Destroy(tex);
                if (mat != null) Destroy(mat);
            }
        }
    }
}
