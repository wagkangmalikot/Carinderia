using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Street life: people strolling past and the odd jeepney or tricycle rolling by, on the far side of the street.
    /// Purely decorative (no colliders). Hidden in the close counter/cashier views so nothing blocks the customers.
    /// </summary>
    public class AmbientLife : MonoBehaviour
    {
        public const float WalkerZ = -7.15f, VehicleZ = -7.7f;
        class Mover { public Transform t; public float speed; public float endX; public Renderer[] rends; }
        readonly List<Mover> movers = new List<Mover>();
        float nextWalker = 2f, nextVehicle = 8f;
        static readonly string[] Walkers = CustomerLook.AllTypes;
        static readonly Color[] JeepColors = { new Color(0.85f, 0.25f, 0.22f), new Color(0.2f, 0.45f, 0.8f), new Color(0.95f, 0.75f, 0.2f), new Color(0.75f, 0.77f, 0.8f) };

        public int Count => movers.Count;

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            bool street = gm.CurrentPhase == Phase.Prep || gm.CurrentPhase == Phase.Service || gm.InMainMenu;
            bool closeView = gm.Rig != null && (gm.Rig.View == CameraView.Counter || gm.Rig.View == CameraView.Cashier);

            if (street)
            {
                nextWalker -= Time.deltaTime;
                nextVehicle -= Time.deltaTime;
                if (nextWalker <= 0f) { SpawnWalker(); nextWalker = Random.Range(5f, 11f); }
                if (nextVehicle <= 0f) { SpawnVehicle(); nextVehicle = Random.Range(18f, 32f); }
            }
            for (int i = movers.Count - 1; i >= 0; i--)
            {
                var m = movers[i];
                if (m.t == null) { movers.RemoveAt(i); continue; }
                m.t.position += Vector3.right * m.speed * Time.deltaTime;
                foreach (var r in m.rends) if (r != null) r.enabled = !closeView;
                if ((m.speed > 0f && m.t.position.x > m.endX) || (m.speed < 0f && m.t.position.x < m.endX) || !street)
                {
                    Destroy(m.t.gameObject);
                    movers.RemoveAt(i);
                }
            }
        }

        public void SpawnWalker()
        {
            bool fromLeft = Random.value < 0.5f;
            var go = new GameObject("Passer-by");
            go.transform.position = new Vector3(fromLeft ? -13f : 13f, 0f, WalkerZ + Random.Range(-0.15f, 0.15f));
            go.transform.rotation = Quaternion.Euler(0f, fromLeft ? 90f : -90f, 0f);
            string pick = Walkers[Random.Range(0, Walkers.Length)];
            var model = ModelLibrary.Spawn(pick, go.transform, Vector3.zero, 0f, Vector3.one);
            CustomerLook.Apply(model, pick, Random.Range(int.MinValue, int.MaxValue), false);   // own face, colours and height
            if (model == null)
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Destroy(body.GetComponent<Collider>());
                body.transform.SetParent(go.transform, false);
                body.transform.localPosition = Vector3.up * 0.8f;
                body.transform.localScale = new Vector3(0.5f, 0.8f, 0.5f);
            }
            else
            {
                var ca = CharacterAnimator.Attach(model, pick, "Walk");
                if (ca != null) ca.Speed = 0.85f;
                foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
            }
            Add(go.transform, (fromLeft ? 1f : -1f) * Random.Range(1.1f, 1.5f), fromLeft ? 13f : -13f);
        }

        public void SpawnVehicle() => SpawnVehicle(Random.value < 0.55f);

        /// <summary>A jeepney (or a tricycle) drives past on the street. The jeepney rush sends a slow one.</summary>
        public void SpawnVehicle(bool jeepney, float speedMul = 1f)
        {
            bool fromLeft = Random.value < 0.5f;
            var go = new GameObject(jeepney ? "Jeepney" : "Tricycle");
            go.transform.position = new Vector3(fromLeft ? -16f : 16f, 0f, VehicleZ);
            go.transform.rotation = Quaternion.Euler(0f, fromLeft ? 90f : -90f, 0f);
            if (go.name == "Jeepney") BuildJeepney(go.transform); else BuildTricycle(go.transform);
            Outline.ApplyTo(go.transform);
            Add(go.transform, (fromLeft ? 1f : -1f) * Random.Range(4.5f, 6f) * speedMul, fromLeft ? 16f : -16f);
        }

        void Add(Transform t, float speed, float endX)
        {
            movers.Add(new Mover { t = t, speed = speed, endX = endX, rends = t.GetComponentsInChildren<Renderer>(true) });
        }

        // ---- Simple vehicles built from boxes (forward = +Z)
        static void BuildJeepney(Transform p)
        {
            int pick = Random.Range(0, JeepColors.Length);
            if (ModelLibrary.Spawn("Veh_Jeepney_" + pick, p, Vector3.zero, 0f, Vector3.one) != null) return;   // red, blue, yellow, silver
            Color body = JeepColors[pick];
            Part(p, PrimitiveType.Cube, new Vector3(0f, 0.75f, -0.3f), new Vector3(1.2f, 0.9f, 2.9f), body);                // passenger body
            Part(p, PrimitiveType.Cube, new Vector3(0f, 0.62f, 1.55f), new Vector3(1.1f, 0.62f, 0.9f), body * 0.9f);        // hood
            Part(p, PrimitiveType.Cube, new Vector3(0f, 1.28f, -0.2f), new Vector3(1.32f, 0.08f, 3.4f), new Color(0.95f, 0.95f, 0.92f)); // roof
            Part(p, PrimitiveType.Cube, new Vector3(0f, 1.0f, -0.3f), new Vector3(1.22f, 0.32f, 2.6f), new Color(0.15f, 0.17f, 0.2f));  // windows
            Part(p, PrimitiveType.Cube, new Vector3(0f, 0.55f, -0.3f), new Vector3(1.23f, 0.08f, 2.92f), new Color(0.98f, 0.85f, 0.3f)); // stripe
            Part(p, PrimitiveType.Cube, new Vector3(0f, 0.95f, 1.12f), new Vector3(1.05f, 0.42f, 0.06f), new Color(0.55f, 0.75f, 0.85f)); // windshield
            Part(p, PrimitiveType.Cube, new Vector3(0f, 0.55f, 2.02f), new Vector3(0.9f, 0.3f, 0.06f), new Color(0.82f, 0.84f, 0.86f));  // grille
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Part(p, PrimitiveType.Sphere, new Vector3(sx * 0.4f, 0.65f, 2.05f), new Vector3(0.16f, 0.16f, 0.06f), new Color(1f, 0.97f, 0.8f)); // headlights
                foreach (float z in new[] { 1.3f, -1.2f })
                    Wheel(p, new Vector3(sx * 0.6f, 0.28f, z));
            }
        }

        static void BuildTricycle(Transform p)
        {
            var bike = ModelLibrary.Spawn("Motorbike", p, new Vector3(0.25f, 0f, 0f), 0f, Vector3.one);
            if (bike != null) foreach (var c in bike.GetComponentsInChildren<Collider>()) Destroy(c);
            else
            {
                Part(p, PrimitiveType.Cube, new Vector3(0.25f, 0.55f, 0f), new Vector3(0.3f, 0.35f, 1.3f), new Color(0.2f, 0.2f, 0.25f));
                Wheel(p, new Vector3(0.25f, 0.3f, 0.6f)); Wheel(p, new Vector3(0.25f, 0.3f, -0.6f));
            }
            var rider = ModelLibrary.Spawn("Rider", p, new Vector3(0.25f, 0.25f, -0.1f), 0f, Vector3.one);
            if (rider != null)
            {
                foreach (var c in rider.GetComponentsInChildren<Collider>()) Destroy(c);
                var ca = CharacterAnimator.Attach(rider, "Rider", "Sit");
            }
            int pick = Random.Range(0, JeepColors.Length);
            if (ModelLibrary.Spawn("Veh_Sidecar_" + pick, p, Vector3.zero, 0f, Vector3.one) != null) return;
            Color side = JeepColors[pick];
            Part(p, PrimitiveType.Cube, new Vector3(-0.55f, 0.65f, 0.05f), new Vector3(0.95f, 0.75f, 1.35f), side);          // sidecar
            Part(p, PrimitiveType.Cube, new Vector3(-0.55f, 1.4f, 0.05f), new Vector3(1.05f, 0.07f, 1.5f), side * 0.85f);     // sidecar roof
            Part(p, PrimitiveType.Cube, new Vector3(-0.55f, 0.9f, 0.05f), new Vector3(0.96f, 0.3f, 1.1f), new Color(0.15f, 0.17f, 0.2f)); // window
            Wheel(p, new Vector3(-0.95f, 0.26f, 0f));
        }

        static void Wheel(Transform p, Vector3 pos)
        {
            var w = Part(p, PrimitiveType.Cylinder, pos, new Vector3(0.52f, 0.1f, 0.52f), new Color(0.12f, 0.12f, 0.13f));
            w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        static GameObject Part(Transform p, PrimitiveType type, Vector3 pos, Vector3 size, Color c)
        {
            var g = GameObject.CreatePrimitive(type);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(p, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            c.a = 1f;
            g.GetComponent<Renderer>().material.color = c;
            return g;
        }
    }
}
