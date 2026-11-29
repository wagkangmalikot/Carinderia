using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>Floating "+₱45" / star texts that rise from a spot in the world and fade.</summary>
    public partial class GameManager
    {
        struct Floater { public Vector3 world; public string text; public Color color; public float born; public string icon; }
        readonly List<Floater> floaters = new List<Floater>();
        const float FloaterLife = 1.6f;
        GUIStyle sFloater;

        public void FloatText(Vector3 world, string text, Color color, string icon = null)
        {
            floaters.Add(new Floater { world = world, text = text, color = color, born = Time.unscaledTime, icon = icon });
        }

        public int FloaterCount => floaters.Count;

        void DrawFloaters()
        {
            if (floaters.Count == 0) return;
            if (sFloater == null)
            {
                sFloater = UiKit.Label(30, Color.white, TextAnchor.MiddleCenter, true);
            }
            var old = GUI.color;
            for (int i = floaters.Count - 1; i >= 0; i--)
            {
                var f = floaters[i];
                float age = Time.unscaledTime - f.born;
                if (age > FloaterLife) { floaters.RemoveAt(i); continue; }
                if (!WorldToGui(f.world, out Vector2 p)) continue;
                float u = age / FloaterLife;
                float rise = 90f * (1f - (1f - u) * (1f - u));
                float pop = age < 0.15f ? Mathf.Lerp(0.6f, 1.15f, age / 0.15f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((age - 0.15f) / 0.2f));
                float a = u < 0.7f ? 1f : 1f - (u - 0.7f) / 0.3f;
                float w = sFloater.CalcSize(new GUIContent(f.text)).x * pop + (f.icon != null ? 44f : 0f) + 28f, h = 50f * pop;
                var r = new Rect(p.x - w / 2f, p.y - rise - h, w, h);
                GUI.color = new Color(1f, 1f, 1f, a);
                GUI.Box(r, GUIContent.none, UiKit.Slice(f.color, h / 2f, 24));
                float tx = r.x + 14f;
                if (f.icon != null) { UiKit.DrawIcon(new Rect(tx, r.y + (h - 34f) / 2f - 2f, 34f, 34f), f.icon, Color.white); tx += 42f; }
                GUI.Label(new Rect(tx, r.y, r.xMax - tx - 14f, h - 5f), f.text, sFloater);
            }
            GUI.color = old;
        }
    }
}
