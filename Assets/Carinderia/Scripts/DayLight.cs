using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Time of day: soft morning light while prepping, bright noon during the lunch rush, warm orange afternoon for the
    /// last customers, then dusk with the stall's lamps switched on at closing.
    /// </summary>
    public class DayLight : MonoBehaviour
    {
        Light sun;
        Light[] lamps = new Light[0];
        Camera cam;
        public float DayT { get; private set; }

        struct Look { public Color sun, ambient, sky; public float intensity, pitch, yaw; }
        static readonly Look Morning = new Look { sun = new Color(1f, 0.93f, 0.82f), ambient = new Color(0.45f, 0.46f, 0.5f), sky = new Color(0.55f, 0.76f, 0.95f), intensity = 0.82f, pitch = 32f, yaw = -60f };
        static readonly Look Noon    = new Look { sun = new Color(1f, 0.97f, 0.92f), ambient = new Color(0.47f, 0.46f, 0.44f), sky = new Color(0.44f, 0.71f, 0.96f), intensity = 0.86f, pitch = 62f, yaw = -20f };
        static readonly Look Late    = new Look { sun = new Color(1f, 0.8f, 0.58f),  ambient = new Color(0.5f, 0.42f, 0.38f), sky = new Color(0.96f, 0.66f, 0.44f), intensity = 0.86f, pitch = 30f, yaw = 25f };
        static readonly Look Dusk    = new Look { sun = new Color(1f, 0.62f, 0.45f), ambient = new Color(0.45f, 0.41f, 0.5f),  sky = new Color(0.45f, 0.36f, 0.62f), intensity = 0.6f, pitch = 14f, yaw = 40f };

        public void Setup(Camera camera, Vector3[] lampPositions)
        {
            cam = camera;
            sun = FindFirstObjectByType<Light>();
            lamps = new Light[lampPositions.Length];
            for (int i = 0; i < lampPositions.Length; i++)
            {
                var go = new GameObject("Lamp light " + i);
                go.transform.position = lampPositions[i];
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.82f, 0.55f);
                l.range = 6f;
                l.intensity = 0f;
                l.shadows = LightShadows.None;
                lamps[i] = l;
                // a little glowing bulb
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(bulb.GetComponent<Collider>());
                bulb.transform.SetParent(go.transform, false);
                bulb.transform.localScale = Vector3.one * 0.14f;
                ModelLibrary.Swap(bulb, "Mesh_Bulb");
                bulb.GetComponent<Renderer>().material.color = new Color(1f, 0.92f, 0.7f);
            }
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || sun == null) return;
            float target;
            if (gm.InMainMenu) target = 0.3f;     // bright late morning behind the title screen
            else switch (gm.CurrentPhase)
            {
                case Phase.Prep: target = 0.1f; break;
                case Phase.Service:
                    target = gm.ServiceTimeLeft > 0f ? Mathf.Lerp(0.3f, gm.NightToday ? 0.97f : gm.MeriendaToday ? 0.72f : 0.62f, 1f - gm.ServiceTimeLeft / gm.ServiceLength) : 0.78f; break;
                default: target = 1f; break;
            }
            DayT = Mathf.MoveTowards(DayT, target, Time.deltaTime * 0.25f);
            Look a, b; float u;
            if (DayT < 0.4f) { a = Morning; b = Noon; u = DayT / 0.4f; }
            else if (DayT < 0.75f) { a = Noon; b = Late; u = (DayT - 0.4f) / 0.35f; }
            else { a = Late; b = Dusk; u = (DayT - 0.75f) / 0.25f; }
            sun.color = Color.Lerp(a.sun, b.sun, u);
            sun.intensity = Mathf.Lerp(a.intensity, b.intensity, u) * Dim;
            if (Dim < 1f) sun.color = Color.Lerp(sun.color, new Color(0.7f, 0.75f, 0.85f), 1f - Dim);   // grey rainy light
            sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(a.pitch, b.pitch, u), Mathf.Lerp(a.yaw, b.yaw, u), 0f);
            RenderSettings.ambientLight = Color.Lerp(a.ambient, b.ambient, u) * (Brownout ? 0.75f : 1f) * Mathf.Lerp(1f, Dim, 0.5f);
            if (cam != null) cam.backgroundColor = Color.Lerp(a.sky, b.sky, u);
            float lampOn = Mathf.Clamp01((DayT - 0.72f) / 0.2f);
            if (Brownout) lampOn = 0f;   // no power, no bulbs
            foreach (var l in lamps) if (l != null) l.intensity = lampOn * 1.6f;
        }

        /// <summary>Rainy day: dimmer, greyer light (1 = normal). Set by GameManager.Life.cs.</summary>
        public static float Dim = 1f;
        /// <summary>Brownout: the bulbs are off and the inside is darker.</summary>
        public static bool Brownout;

        public bool LampsOn => lamps.Length > 0 && lamps[0] != null && lamps[0].intensity > 0.5f;
    }
}
