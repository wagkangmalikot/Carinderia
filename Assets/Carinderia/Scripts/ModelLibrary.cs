using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Loads the Blender models from Assets/Carinderia/Resources/CarinderiaModels/ and gives them
    /// the shared palette material. If the models are missing, the game falls back to gray boxes.
    /// </summary>
    public static class ModelLibrary
    {
        const string Folder = "CarinderiaModels/";
        static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();
        static Material palette;
        static bool paletteTried;

        public static GameObject Get(string name)
        {
            if (!cache.TryGetValue(name, out GameObject go))
            {
                go = Resources.Load<GameObject>(Folder + name);
                cache[name] = go;
            }
            return go;
        }

        public static bool Has(string name) => Get(name) != null;

        static readonly Dictionary<string, Dictionary<string, Mesh>> meshSets = new Dictionary<string, Dictionary<string, Mesh>>();

        /// <summary>One mesh, by object name, out of a multi-mesh FBX (CookPieces, PropMeshes...); null if missing.</summary>
        public static Mesh Mesh(string fbx, string name)
        {
            if (!meshSets.TryGetValue(fbx, out var set))
            {
                set = new Dictionary<string, Mesh>();
                var go = Get(fbx);
                if (go != null)
                    foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                        if (mf.sharedMesh != null) set[mf.gameObject.name] = mf.sharedMesh;
                meshSets[fbx] = set;
            }
            return name != null && set.TryGetValue(name, out var m) ? m : null;
        }

        /// <summary>Gives a primitive the real mesh from PropMeshes.fbx (Tools/Blender/build_prop_meshes.py), keeping its
        /// material, colour and scale. False (nothing changed) if the mesh is missing.</summary>
        public static bool Swap(GameObject go, string mesh, string fbx = "PropMeshes")
        {
            if (go == null) return false;
            var m = Mesh(fbx, mesh);
            var mf = go.GetComponent<MeshFilter>();
            if (m == null || mf == null) return false;
            mf.sharedMesh = m;
            return true;
        }

        /// <summary>A material from the active render pipeline's default material, with palette.png as its texture.</summary>
        public static Material Palette
        {
            get
            {
                if (paletteTried) return palette;
                paletteTried = true;
                var tex = Resources.Load<Texture2D>(Folder + "palette");
                if (tex == null) return null;
                tex.filterMode = FilterMode.Point;
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                palette = new Material(tmp.GetComponent<Renderer>().sharedMaterial)
                {
                    name = "CarinderiaPalette (runtime)",
                    mainTexture = tex,
                    color = Color.white
                };
                Object.Destroy(tmp);
                return palette;
            }
        }

        static Material sceneryPalette;
        static bool sceneryTried;

        /// <summary>The neighbourhood models (Scn_*, Tools/Blender/build_scenery.py) use a bigger palette of their own.</summary>
        public static Material SceneryPalette
        {
            get
            {
                if (sceneryTried) return sceneryPalette;
                sceneryTried = true;
                var tex = Resources.Load<Texture2D>(Folder + "palette_scenery");
                var basePal = Palette;
                if (tex == null || basePal == null) return basePal;
                tex.filterMode = FilterMode.Point;
                sceneryPalette = new Material(basePal) { name = "CarinderiaSceneryPalette (runtime)", mainTexture = tex };
                return sceneryPalette;
            }
        }

        /// <summary>Instantiate a model. yRot 180 turns a Blender-front-facing prop toward the game camera.</summary>
        public static GameObject Spawn(string name, Transform parent, Vector3 localPos, float yRot, Vector3 scale)
        {
            var prefab = Get(name);
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, parent);
            go.name = name;
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yRot, 0f);
            go.transform.localScale = scale;

            var mat = name.StartsWith("Scn_") || name.StartsWith("Dec_") ? SceneryPalette : Palette;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.StartsWith("Glass")) { r.enabled = false; continue; } // keep the trays visible
                if (mat == null) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }
            return go;
        }

        public static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                var found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>Adds a BoxCollider around everything visible under go, so it can be tapped.</summary>
        public static BoxCollider AddBoundsCollider(GameObject go, float pad = 1.1f)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            bool any = false;
            Bounds b = default;
            foreach (var r in renderers)
            {
                if (!r.enabled) continue;
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            if (!any) return null;

            var col = go.AddComponent<BoxCollider>();
            col.center = go.transform.InverseTransformPoint(b.center);
            Vector3 ls = go.transform.lossyScale;
            col.size = new Vector3(b.size.x / Mathf.Abs(ls.x), b.size.y / Mathf.Abs(ls.y), b.size.z / Mathf.Abs(ls.z)) * pad;
            return col;
        }
    }
}
