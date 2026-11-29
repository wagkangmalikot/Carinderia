using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Thin cartoon ink outline for meshes built in code (cubes, cylinders): an inverted hull — a copy of the mesh pushed
    /// out along smoothed normals with its triangles flipped, so normal back-face culling leaves only a dark rim.
    /// Imported models get the same hull baked in Blender, so this only touches readable (built-in) meshes.
    /// </summary>
    public static class Outline
    {
        public const float Width = 0.012f;
        static readonly Color Ink = new Color(0.16f, 0.1f, 0.07f);
        static readonly Dictionary<Mesh, Mesh> hulls = new Dictionary<Mesh, Mesh>();
        static Material inkMat;

        /// <summary>Outlines every eligible renderer under root. Skips huge flat ground pieces, see-through glass and
        /// anything already outlined.</summary>
        public static int ApplyTo(Transform root)
        {
            int n = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (Eligible(mf) && Add(mf)) n++;
            }
            return n;
        }

        static bool Eligible(MeshFilter mf)
        {
            var mesh = mf.sharedMesh;
            if (mesh == null || !mesh.isReadable || mf.name.EndsWith(" (ink)")) return false;
            var r = mf.GetComponent<MeshRenderer>();
            if (r == null || !r.enabled) return false;
            if (r.sharedMaterial != null && r.sharedMaterial.HasProperty("_Color") && r.sharedMaterial.color.a < 0.99f) return false;
            Vector3 s = mf.transform.lossyScale;
            if (Mathf.Max(s.x, s.z) > 12f) return false;                 // ground / street slabs
            foreach (Transform c in mf.transform) if (c.name.EndsWith(" (ink)")) return false;
            return true;
        }

        static bool Add(MeshFilter mf)
        {
            var hull = HullFor(mf.sharedMesh);
            if (hull == null) return false;
            var go = new GameObject(mf.name + " (ink)");
            go.transform.SetParent(mf.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = hull;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = InkMaterial(mf.GetComponent<MeshRenderer>().sharedMaterial);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            // Hull is built in mesh space, so undo the object's scale to keep the line the same thickness everywhere.
            var block = new HullScale { scale = mf.transform.lossyScale };
            ScaleHull(go.GetComponent<MeshFilter>(), mf.sharedMesh, block.scale);
            return true;
        }

        struct HullScale { public Vector3 scale; }

        /// <summary>Unscaled template hull (positions + smoothed normals); per-object widths are applied in ScaleHull.</summary>
        static Mesh HullFor(Mesh src)
        {
            if (hulls.TryGetValue(src, out var h)) return h;
            var tris = src.triangles;
            if (tris.Length == 0) return null;
            var flipped = new int[tris.Length];
            for (int i = 0; i < tris.Length; i += 3) { flipped[i] = tris[i]; flipped[i + 1] = tris[i + 2]; flipped[i + 2] = tris[i + 1]; }
            h = new Mesh { name = src.name + " hull" };
            h.vertices = src.vertices;
            h.normals = SmoothNormals(src.vertices, src.normals);
            h.triangles = flipped;
            hulls[src] = h;
            return h;
        }

        /// <summary>Hard-edged meshes (a cube has 3 normals per corner) would split apart; average normals per position.</summary>
        static Vector3[] SmoothNormals(Vector3[] v, Vector3[] n)
        {
            var sum = new Dictionary<Vector3, Vector3>();
            for (int i = 0; i < v.Length; i++)
            {
                var key = new Vector3(Mathf.Round(v[i].x * 1e4f), Mathf.Round(v[i].y * 1e4f), Mathf.Round(v[i].z * 1e4f));
                sum[key] = (sum.TryGetValue(key, out var s) ? s : Vector3.zero) + n[i];
            }
            var outN = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var key = new Vector3(Mathf.Round(v[i].x * 1e4f), Mathf.Round(v[i].y * 1e4f), Mathf.Round(v[i].z * 1e4f));
                outN[i] = sum[key].normalized;
            }
            return outN;
        }

        static void ScaleHull(MeshFilter mf, Mesh src, Vector3 scale)
        {
            var template = mf.sharedMesh;
            var v = template.vertices;
            var n = template.normals;
            var sx = Mathf.Max(1e-4f, Mathf.Abs(scale.x)); var sy = Mathf.Max(1e-4f, Mathf.Abs(scale.y)); var sz = Mathf.Max(1e-4f, Mathf.Abs(scale.z));
            var outV = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                // world-space push of Width along the (scaled) normal, expressed back in local space
                var wn = new Vector3(n[i].x / sx, n[i].y / sy, n[i].z / sz).normalized * Width;
                outV[i] = v[i] + new Vector3(wn.x / sx, wn.y / sy, wn.z / sz);
            }
            var m = new Mesh { name = template.name };
            m.vertices = outV;
            m.triangles = template.triangles;
            m.RecalculateBounds();
            mf.sharedMesh = m;
        }

        static Material InkMaterial(Material like)
        {
            if (inkMat == null)
            {
                inkMat = like != null ? new Material(like) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                inkMat.name = "Ink";
                if (inkMat.HasProperty("_BaseColor")) inkMat.SetColor("_BaseColor", Ink);
                if (inkMat.HasProperty("_Color")) inkMat.color = Ink;
                if (inkMat.HasProperty("_Smoothness")) inkMat.SetFloat("_Smoothness", 0f);
                if (inkMat.HasProperty("_MainTex")) inkMat.mainTexture = null;
                if (inkMat.HasProperty("_BaseMap")) inkMat.SetTexture("_BaseMap", null);
            }
            return inkMat;
        }
    }
}
