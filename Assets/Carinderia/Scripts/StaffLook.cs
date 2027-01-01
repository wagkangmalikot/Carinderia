using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Staff looks. The staff models (Tools/Blender/build_staff_faces.py: big-head chibi, toque / bandana / headband) paint their uniform with palette swatches
    /// nothing else on them uses, so each person gets their own copy of the palette texture with those swatches
    /// repainted: shirt, cap, apron, skin, hair and eye colour. The eyes are separate meshes ("Eyes_happy",
    /// "Eyes_dot"...) and only the chosen style is shown.
    /// </summary>
    public static class StaffLook
    {
        public static readonly Color[] Uniform =
        {
            C(0.45f, 0.82f, 0.80f), C(0.55f, 0.82f, 0.48f), C(0.99f, 0.99f, 0.97f), C(0.94f, 0.45f, 0.40f),
            C(0.47f, 0.77f, 0.66f), C(0.45f, 0.68f, 0.93f), C(0.99f, 0.68f, 0.76f), C(0.78f, 0.70f, 0.94f),
            C(0.96f, 0.78f, 0.36f), C(0.98f, 0.56f, 0.48f), C(0.33f, 0.40f, 0.62f), C(0.25f, 0.24f, 0.26f),
            C(1.00f, 0.97f, 0.90f), C(0.62f, 0.42f, 0.26f),
        };
        public static readonly Color[] Skin =
        {
            C(0.98f, 0.86f, 0.74f), C(0.96f, 0.80f, 0.66f), C(0.82f, 0.62f, 0.45f), C(0.72f, 0.52f, 0.36f),
            C(0.63f, 0.44f, 0.30f), C(0.48f, 0.32f, 0.22f),
        };
        public static readonly Color[] Hair =
        {
            C(0.10f, 0.08f, 0.07f), C(0.30f, 0.18f, 0.10f), C(0.50f, 0.30f, 0.17f), C(0.82f, 0.48f, 0.24f),
            C(0.96f, 0.92f, 0.86f), C(0.98f, 0.68f, 0.76f), C(0.40f, 0.45f, 0.85f), C(0.55f, 0.55f, 0.58f),
        };
        public static readonly Color[] Iris =
        {
            C(0.46f, 0.28f, 0.17f), C(0.32f, 0.56f, 0.86f), C(0.24f, 0.62f, 0.62f), C(0.35f, 0.62f, 0.3f),
            C(0.55f, 0.35f, 0.75f), C(0.15f, 0.12f, 0.1f),
        };
        public static readonly string[] Eyes = { "sparkle", "happy", "round", "bead", "dot", "sleepy", "lashes",
                                                 "anime", "tsurime", "tareme", "star", "wink" };

        // ---- your own avatar ("Itsura mo"): Staff_OwnerM / Staff_OwnerF (Tools/Blender/build_staff_faces.py) carry every
        // hair style ("Hair_short"...), mouth ("Mouth_smile"...), hat ("Hat_toque"...) and "Acc_glasses" as separate meshes.
        public static readonly string[] HairStyles = { "short", "spiky", "shonen", "buzz", "curly", "bob", "long", "ponytail",
                                                       "pigtails", "twintails", "bun", "hime" };
        public static readonly string[] Mouths = { "smile", "grin", "cat", "o" };
        public static readonly string[] Hats = { "none", "toque", "bandana", "headband", "hardhat" };
        public static readonly string[] Outfits = { "none", "barong", "filipiniana", "chef" };
        public static readonly string[] HeadAccs = { "flower", "hairnet" };
        public static readonly string[] FaceAccs = { "mole", "freckles", "beard", "mask" };
        public static readonly string[] BodyAccs = { "towel" };

        public static string OutfitName(string o)
        {
            switch (o)
            {
                case "barong": return Lang.T("Barong", "Barong");
                case "filipiniana": return Lang.T("Filipiniana", "Filipiniana");
                case "chef": return Lang.T("Chef jacket", "Chef jacket");
                default: return Lang.T("Wala", "None");
            }
        }
        public static string AccName(string a)
        {
            switch (a)
            {
                case "flower": return Lang.T("Gumamela", "Flower");
                case "hairnet": return Lang.T("Hairnet", "Hairnet");
                case "mole": return Lang.T("Nunal", "Mole");
                case "freckles": return Lang.T("Pekas", "Freckles");
                case "beard": return Lang.T("Balbas", "Beard");
                case "mask": return Lang.T("Face mask", "Face mask");
                case "towel": return Lang.T("Bimpo", "Towel");
                default: return a;
            }
        }

        public static string HairName(string h)
        {
            switch (h)
            {
                case "short": return Lang.T("Maikli", "Short");
                case "spiky": return Lang.T("Tusok", "Spiky");
                case "shonen": return Lang.T("Bida", "Hero");
                case "buzz": return Lang.T("Kalbo-kalbo", "Buzz cut");
                case "curly": return Lang.T("Kulot", "Curly");
                case "bob": return Lang.T("Bob", "Bob");
                case "long": return Lang.T("Mahaba", "Long");
                case "ponytail": return Lang.T("Ponytail", "Ponytail");
                case "pigtails": return Lang.T("Dalawang tali", "Pigtails");
                case "twintails": return Lang.T("Twintails", "Twintails");
                case "bun": return Lang.T("Pusod", "Bun");
                default: return Lang.T("Prinsesa", "Princess");
            }
        }
        public static string MouthName(string m)
        {
            switch (m)
            {
                case "grin": return Lang.T("Tawa", "Laugh");
                case "cat": return Lang.T("Pusa :3", "Cat :3");
                case "o": return Lang.T("Gulat", "Surprised");
                default: return Lang.T("Ngiti", "Smile");
            }
        }
        public static string HatName(string h)
        {
            switch (h)
            {
                case "toque": return Lang.T("Toque", "Chef hat");
                case "bandana": return Lang.T("Bandana", "Bandana");
                case "headband": return Lang.T("Headband", "Headband");
                case "hardhat": return Lang.T("Hard hat", "Hard hat");
                default: return Lang.T("Wala", "None");
            }
        }

        /// <summary>The avatar model for a boy (0) or a girl (1). Falls back to the cook if the new models aren't imported.</summary>
        public static string OwnerModel(int gender)
        {
            string n = gender == 1 ? "Staff_OwnerF" : "Staff_OwnerM";
            return ModelLibrary.Has(n) ? n : ModelFor(StaffRole.Cook);
        }

        public static string EyeName(string e)
        {
            switch (e)
            {
                case "sparkle": return Lang.T("Makislap", "Sparkly");
                case "happy": return Lang.T("Masaya", "Happy");
                case "round": return Lang.T("Bilog", "Round");
                case "bead": return Lang.T("Maliit", "Small");
                case "dot": return Lang.T("Tuldok", "Dots");
                case "sleepy": return Lang.T("Antok", "Sleepy");
                case "anime": return Lang.T("Anime", "Anime");
                case "tsurime": return Lang.T("Matapang", "Cool");
                case "tareme": return Lang.T("Malumanay", "Gentle");
                case "star": return Lang.T("Bituin", "Starry");
                case "wink": return Lang.T("Kindat", "Wink");
                default: return Lang.T("Pilik", "Lashes");
            }
        }

        // Palette swatch indices (build_assets.PALETTE order; 8 columns x 10 rows)
        const int ShirtSw = 47, CapSw = 53, ApronSw = 52;
        /// <summary>Hair shine swatch ("hair_hi"): a lighter version of whatever the hair colour is.</summary>
        public const int HairHighlightSw = 76;
        public static Color Highlight(Color hair) => Color.Lerp(hair, new Color(1f, 0.97f, 0.93f), hair.grayscale < 0.2f ? 0.28f : 0.4f);
        /// <summary>FBX for a role. The waiter (vest, bow tie, serving tray) shares the cleaner's skin / hair / iris
        /// swatches (see the *Sw mappings below); their shirt / bow tie / vest use the shirt / cap / apron swatches.</summary>
        public static string ModelFor(StaffRole r) => "Staff_" + ModelRole(r);
        /// <summary>The newer staff wear one of the four uniforms (in their own colours): the counter server the
        /// waiter's vest and tray, the cashier the stocker's look with a clipboard (the ledger), the head cook the toque.</summary>
        public static StaffRole ModelRole(StaffRole r) => StaffRoles.Base(r) != r ? ModelRole(StaffRoles.Base(r))
                                                        : r == StaffRole.Server ? StaffRole.Waiter : r == StaffRole.Cashier ? StaffRole.Stocker
                                                        : r == StaffRole.HeadCook ? StaffRole.Cook
                                                        : r == StaffRole.Manager ? StaffRole.Waiter : r;
        static int SkinSw(StaffRole r) { r = ModelRole(r); return r == StaffRole.Cleaner || r == StaffRole.Waiter ? 33 : r == StaffRole.Stocker ? 34 : 32; }
        static int HairSw(StaffRole r) { r = ModelRole(r); return r == StaffRole.Cleaner || r == StaffRole.Waiter ? 67 : r == StaffRole.Stocker ? 35 : 64; }
        static int IrisSw(StaffRole r) { r = ModelRole(r); return r == StaffRole.Cleaner || r == StaffRole.Waiter ? 69 : r == StaffRole.Stocker ? 68 : 70; }

        static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

        /// <summary>How each role looked before any customising (the original staff).</summary>
        public static StaffLookData Default(StaffRole role)
        {
            var first = StaffRoles.Base(role);
            if (first != role)
            {   // same uniform, another shirt colour and face so you can tell them apart
                var second = Default(first);
                second.role = role.ToString(); second.shirt = (second.shirt + 4) % 8; second.skin = (second.skin % 4) + 1; second.eyes = "round";
                return second;
            }
            switch (role)
            {
                case StaffRole.Cleaner: return new StaffLookData { role = role.ToString(), shirt = 0, cap = 6, apron = 12, skin = 2, hair = 2, iris = 1, eyes = "happy" };
                case StaffRole.Stocker: return new StaffLookData { role = role.ToString(), shirt = 1, cap = 4, apron = 12, skin = 4, hair = 0, iris = 0, eyes = "bead" };
                case StaffRole.Waiter:  return new StaffLookData { role = role.ToString(), shirt = 2, cap = 3, apron = 11, skin = 3, hair = 1, iris = 0, eyes = "sparkle" };
                case StaffRole.Server:  return new StaffLookData { role = role.ToString(), shirt = 6, cap = 5, apron = 8, skin = 1, hair = 0, iris = 0, eyes = "round" };
                case StaffRole.Cashier: return new StaffLookData { role = role.ToString(), shirt = 7, cap = 10, apron = 12, skin = 2, hair = 1, iris = 4, eyes = "lashes" };
                case StaffRole.Manager: return new StaffLookData { role = role.ToString(), shirt = 12, cap = 10, apron = 8, skin = 2, hair = 0, iris = 0, eyes = "happy" };
                case StaffRole.HeadCook: return new StaffLookData { role = role.ToString(), shirt = 12, cap = 12, apron = 11, skin = 3, hair = 0, iris = 0, eyes = "bead" };
                default:                return new StaffLookData { role = role.ToString(), shirt = 3, cap = 2, apron = 12, skin = 1, hair = 3, iris = 2, eyes = "sparkle" };
            }
        }

        public static StaffLookData Get(SaveData data, StaffRole role)
        {
            var d = data.staffLooks.Find(l => l.role == role.ToString());
            if (d == null) { d = Default(role); data.staffLooks.Add(d); }
            return d;
        }

        static readonly Dictionary<GameObject, Material> materials = new Dictionary<GameObject, Material>();

        /// <summary>Recolours this staff model (its own material + palette copy) and shows the chosen eyes.</summary>
        public static void Apply(GameObject model, StaffRole role, StaffLookData d)
        {
            if (model == null || d == null) return;
            var baseMat = ModelLibrary.Palette;
            var src = baseMat != null ? baseMat.mainTexture as Texture2D : null;
            if (src != null && src.isReadable)
            {
                if (!materials.TryGetValue(model, out Material mat) || mat == null)
                {
                    var tex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false) { filterMode = src.filterMode, wrapMode = TextureWrapMode.Clamp };
                    mat = new Material(baseMat) { mainTexture = tex };
                    materials[model] = mat;
                }
                var t = (Texture2D)mat.mainTexture;
                var px = src.GetPixels32();
                Paint(px, t.width, t.height, ShirtSw, Pick(Uniform, d.shirt));
                Paint(px, t.width, t.height, CapSw, Pick(Uniform, d.cap));
                Paint(px, t.width, t.height, ApronSw, Pick(Uniform, d.apron));
                Paint(px, t.width, t.height, SkinSw(role), Pick(Skin, d.skin));
                Paint(px, t.width, t.height, HairSw(role), Pick(Hair, d.hair));
                Paint(px, t.width, t.height, HairHighlightSw, Highlight(Pick(Hair, d.hair)));
                Paint(px, t.width, t.height, IrisSw(role), Pick(Iris, d.iris));
                t.SetPixels32(px);
                t.Apply(false);
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.gameObject.name.EndsWith(" (ink)")) continue;
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) if (mats[i] == baseMat) mats[i] = mat;
                    r.sharedMaterials = mats;
                }
            }
            var all = model.GetComponentsInChildren<Transform>(true);
            Show(all, "Eyes_", string.IsNullOrEmpty(d.eyes) ? Default(role).eyes : d.eyes);
            // the avatar models only (staff models have none of these pieces, so nothing changes there)
            string hair = string.IsNullOrEmpty(d.hairStyle) ? DefaultHair(d.gender) : d.hairStyle;
            string hat = string.IsNullOrEmpty(d.hat) ? "none" : d.hat;
            // under a hat: the same style without the top-knot / spikes (so nothing pokes through the hat)
            bool hatHair = hat != "none" && Has(all, "HatHair_" + hair);
            if (Has(all, "Hair_" + hair))
            {
                Show(all, "Hair_", hatHair ? "" : hair, true);
                Show(all, "HatHair_", hatHair ? hair : "", true);
            }
            Show(all, "Mouth_", string.IsNullOrEmpty(d.mouth) ? "smile" : d.mouth);
            Show(all, "Hat_", hat, true);
            Show(all, "Outfit_", string.IsNullOrEmpty(d.outfit) ? "none" : d.outfit, true);
            foreach (var c in all)
            {
                string n = BaseName(c.name);
                if (n == "Apron_on") c.gameObject.SetActive(!d.noApron);
                else if (n == "Acc_glasses") c.gameObject.SetActive(d.glasses);
                else if (n.StartsWith("Acc_") && !c.name.EndsWith(" (ink)")) c.gameObject.SetActive(d.HasAcc(n.Substring(4)));
            }
        }

        static bool Has(Transform[] all, string piece)
        {
            foreach (var c in all) if (BaseName(c.name) == piece) return true;
            return false;
        }

        public static string DefaultHair(int gender) => gender == 1 ? "ponytail" : "short";

        /// <summary>Shows the one piece called prefix+style and hides the others with that prefix. Does nothing if the
        /// model has no such piece (an older model), unless noneOk (e.g. "no hat": hide them all).</summary>
        static void Show(Transform[] all, string prefix, string style, bool noneOk = false)
        {
            string want = prefix + style;
            bool found = false;
            foreach (var c in all) if (BaseName(c.name) == want) { found = true; break; }
            if (!found && !noneOk) return;
            foreach (var c in all)
                if (c.name.StartsWith(prefix) && !c.name.EndsWith(" (ink)")) c.gameObject.SetActive(BaseName(c.name) == want);
        }

        /// <summary>"Eyes_dot.002" -> "Eyes_dot" (Blender adds a number when names repeat in one file).</summary>
        public static string BaseName(string n)
        {
            int dot = n.IndexOf('.');
            return dot < 0 ? n : n.Substring(0, dot);
        }

        static Color Pick(Color[] list, int i) => list[((i % list.Length) + list.Length) % list.Length];

        /// <summary>Repaints one swatch block (works whatever size Unity imported the palette at).</summary>
        public static void Paint(Color32[] px, int w, int h, int swatch, Color c)
        {
            int col = swatch % 8, row = swatch / 8;
            int x0 = Mathf.FloorToInt(col / 8f * w), x1 = Mathf.CeilToInt((col + 1) / 8f * w);
            // texture rows start at the bottom; swatch row 0 is the top of the image
            int y1 = Mathf.CeilToInt((1f - row / 10f) * h), y0 = Mathf.FloorToInt((1f - (row + 1) / 10f) * h);
            Color32 c32 = c;
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(h, y1); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(w, x1); x++)
                    px[y * w + x] = c32;
        }
    }
}
