using UnityEngine;

namespace Carinderia
{
    /// <summary>Tiny "game feel" animations: squash-and-stretch pops and drop-in bounces. Self-removing.</summary>
    public class Juice : MonoBehaviour
    {
        Vector3 baseScale, basePos;
        bool hasBase;
        float t = -1f, dur, amt, delay, height;
        bool drop;

        /// <summary>Squash and stretch, e.g. food landing on a tray.</summary>
        public static void Pop(Component c, float amount = 0.22f, float duration = 0.38f)
        {
            if (c == null) return;
            var j = Get(c);
            j.drop = false; j.amt = amount; j.dur = duration; j.delay = 0f; j.t = 0f; j.enabled = true;
        }

        /// <summary>Falls in from a little above its spot and bounces, e.g. coins landing in the change tray.</summary>
        public static void Drop(Component c, float fromHeight = 0.08f, float delaySeconds = 0f, float duration = 0.4f)
        {
            if (c == null) return;
            var j = Get(c);
            j.basePos = c.transform.localPosition;
            j.drop = true; j.height = fromHeight; j.dur = duration; j.delay = delaySeconds; j.t = 0f; j.enabled = true;
            j.transform.localPosition = j.basePos + Vector3.up * fromHeight;
        }

        static Juice Get(Component c)
        {
            var j = c.GetComponent<Juice>();
            if (j == null) j = c.gameObject.AddComponent<Juice>();
            if (!j.hasBase) { j.baseScale = c.transform.localScale; j.hasBase = true; }
            return j;
        }

        void Update()
        {
            if (t < 0f) { enabled = false; return; }
            if (delay > 0f) { delay -= Time.deltaTime; return; }
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / dur);
            if (drop)
            {
                // ease-in fall, then two small bounces
                float y = u < 0.55f ? 1f - (u / 0.55f) * (u / 0.55f)
                        : Mathf.Abs(Mathf.Sin((u - 0.55f) / 0.45f * Mathf.PI * 2f)) * 0.18f * (1f - u);
                transform.localPosition = basePos + Vector3.up * height * y;
                if (u >= 1f) { transform.localPosition = basePos; Stop(); }
                return;
            }
            float s = Mathf.Sin(u * Mathf.PI * 2.5f) * (1f - u) * amt;
            transform.localScale = new Vector3(baseScale.x * (1f - s * 0.5f), baseScale.y * (1f + s), baseScale.z * (1f - s * 0.5f));
            if (u >= 1f) { transform.localScale = baseScale; Stop(); }
        }

        void Stop() { t = -1f; enabled = false; }
    }
}
