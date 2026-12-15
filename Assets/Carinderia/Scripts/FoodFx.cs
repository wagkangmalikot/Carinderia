using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Little bits of life over the food: steam curling up from hot trays, pots on the stove and the rice pot, and
    /// oil sparks popping from a frying pan (merienda, lechon kawali). Made of a small pool of round puffs (no
    /// particle system needed), only while the stall is open.
    /// </summary>
    public class FoodFx : MonoBehaviour
    {
        class Puff { public Transform t; public Renderer r; public float age, life, size; public Vector3 vel; public bool spark; }

        const int MaxPuffs = 48;
        readonly List<Puff> live = new List<Puff>();
        readonly Stack<Puff> pool = new Stack<Puff>();
        readonly Dictionary<Object, float> nextEmit = new Dictionary<Object, float>();
        Material steamMat, sparkMat;
        Transform holder;

        void Start()
        {
            holder = new GameObject("Food FX").transform;
            holder.SetParent(transform, false);
        }

        void Update()
        {
            var gm = GameManager.Instance;
            bool open = gm != null && !gm.InMainMenu && (gm.CurrentPhase == Phase.Prep || gm.CurrentPhase == Phase.Service) && Time.timeScale > 0f;
            if (open) Emit(gm);
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var p = live[i];
                p.age += Time.deltaTime;
                if (p.age >= p.life || !open) { Recycle(p, i); continue; }
                float k = p.age / p.life;
                if (p.spark) p.vel += Vector3.down * 5f * Time.deltaTime;   // oil drops fall back
                else p.vel = Vector3.Lerp(p.vel, new Vector3(Mathf.Sin(p.age * 3f + p.size * 40f) * 0.08f, 0.45f, 0f), Time.deltaTime * 2f);
                p.t.position += p.vel * Time.deltaTime;
                float s = p.spark ? p.size * (1f - k) : p.size * (0.5f + 1.1f * k) * (k > 0.7f ? (1f - k) / 0.3f : 1f);
                p.t.localScale = Vector3.one * Mathf.Max(0.001f, s);
            }
        }

        void Emit(GameManager gm)
        {
            float now = Time.time;
            // hot trays on the counter: a lazy wisp now and then
            foreach (var t in gm.Trays.Values)
                if (t != null && t.gameObject.activeInHierarchy && t.Servings > 0 && t.Heat > 0.35f && Due(t, now, 0.9f, 1.6f))
                    Spawn(t.transform.position + Vector3.up * 0.22f + Jitter(0.12f), 0.07f, 1.5f, false);
            // pots on the stove: steady steam; frying pans also pop oil
            foreach (var b in gm.Burners)
            {
                if (b == null || (b.State != BurnerState.Cooking && b.State != BurnerState.Done)) continue;
                bool fry = b.Recipe != null && (b.Recipe.merienda || b.Recipe.id.Contains("lechon"));
                Vector3 top = b.transform.position + Vector3.up * 0.55f;
                if (Due(b, now, b.State == BurnerState.Done ? 0.25f : 0.4f, 0.65f)) Spawn(top + Jitter(0.1f), 0.09f, 1.3f, false);
                if (fry && b.State == BurnerState.Cooking && Due(b.transform, now, 0.12f, 0.3f))
                    Spawn(top + Jitter(0.12f) - Vector3.up * 0.1f, 0.035f, 0.45f, true);
            }
            // the rice pot while it cooks
            if (gm.RicePot != null && gm.RicePot.IsCooking && Due(gm.RicePot, now, 0.45f, 0.8f))
                Spawn(gm.RicePot.transform.position + Vector3.up * 0.5f + Jitter(0.08f), 0.08f, 1.4f, false);
        }

        bool Due(Object key, float now, float min, float max)
        {
            if (nextEmit.TryGetValue(key, out float at) && now < at) return false;
            nextEmit[key] = now + Random.Range(min, max);
            return live.Count < MaxPuffs;
        }

        static Vector3 Jitter(float r) => new Vector3(Random.Range(-r, r), 0f, Random.Range(-r, r));

        void Spawn(Vector3 pos, float size, float life, bool spark)
        {
            var p = pool.Count > 0 ? pool.Pop() : MakePuff();
            p.t.gameObject.SetActive(true);
            p.t.position = pos;
            p.age = 0f; p.life = life * Random.Range(0.85f, 1.15f); p.size = size * Random.Range(0.8f, 1.2f); p.spark = spark;
            p.vel = spark ? new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(1.2f, 2f), Random.Range(-0.4f, 0.4f)) : Vector3.up * 0.3f;
            p.r.sharedMaterial = spark ? sparkMat : steamMat;
            p.t.localScale = Vector3.one * 0.001f;
            live.Add(p);
        }

        Puff MakePuff()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Puff";
            ModelLibrary.Swap(go, "Mesh_Puff");   // a soft little cloud from Blender instead of a ball
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(holder, false);
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (steamMat == null)
            {
                steamMat = new Material(r.sharedMaterial) { name = "Steam", color = new Color(0.97f, 0.97f, 0.97f) };
                if (steamMat.HasProperty("_BaseColor")) steamMat.SetColor("_BaseColor", new Color(0.97f, 0.97f, 0.97f));
                sparkMat = new Material(r.sharedMaterial) { name = "Oil spark", color = new Color(1f, 0.78f, 0.25f) };
                if (sparkMat.HasProperty("_BaseColor")) sparkMat.SetColor("_BaseColor", new Color(1f, 0.78f, 0.25f));
            }
            return new Puff { t = go.transform, r = r };
        }

        void Recycle(Puff p, int index)
        {
            p.t.gameObject.SetActive(false);
            live.RemoveAt(index);
            pool.Push(p);
        }

        public int LiveCount => live.Count;
    }
}
