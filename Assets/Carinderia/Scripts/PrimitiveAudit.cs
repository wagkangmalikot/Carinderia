#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Carinderia
{
    /// <summary>Temporary (editor only): lists every object in the scene built from Unity's built-in shapes
    /// (Cube / Sphere / Cylinder / Capsule / Quad) instead of a Blender model. Writes "Claude outputs/prims.txt"
    /// a few seconds after Play starts, and again every 20 s.
    /// Only runs when "Claude outputs/audit.on" exists (safe to delete this file).</summary>
    public class PrimitiveAudit : MonoBehaviour
    {
        static readonly HashSet<string> Builtin = new HashSet<string> { "Cube", "Sphere", "Cylinder", "Capsule", "Quad", "Plane" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {   // off unless the file "Claude outputs/audit.on" exists in the project folder
            if (!File.Exists(Path.Combine(Application.dataPath, "..", "Claude outputs", "audit.on"))) return;
            var go = new GameObject("PrimitiveAudit");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            go.AddComponent<PrimitiveAudit>();
        }

        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(6f);
            while (true)
            {
                Dump();
                yield return new WaitForSecondsRealtime(20f);
            }
        }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (int i = 0; t != null && i < 6; i++, t = t.parent) parts.Insert(0, t.name);
            return string.Join("/", parts);
        }

        static void Dump()
        {
            var counts = new Dictionary<string, int>();
            int total = 0;
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var m = mf.sharedMesh;
                if (m == null || !Builtin.Contains(m.name)) continue;
                var r = mf.GetComponent<Renderer>();
                if (r == null || !r.enabled) continue;
                total++;
                // group by the parent path (without the shape's own name) so repeated pieces collapse
                string key = PathOf(mf.transform.parent) + "  [" + mf.name + " : " + m.name + "]";
                counts.TryGetValue(key, out int n);
                counts[key] = n + 1;
            }
            var keys = new List<string>(counts.Keys);
            keys.Sort();
            var sb = new StringBuilder();
            sb.AppendLine("time " + Time.realtimeSinceStartup.ToString("0") + "s  total built-in shapes: " + total);
            foreach (var k in keys) sb.AppendLine(counts[k] + "\t" + k);
            string dir = Path.Combine(Application.dataPath, "..", "Claude outputs");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "prims.txt"), sb.ToString());
        }
    }
}
#endif
