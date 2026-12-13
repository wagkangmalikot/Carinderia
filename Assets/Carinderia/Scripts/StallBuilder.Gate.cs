using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// The front of the stall in the morning: a roll-up steel door (rolling door) across the front opening and the
    /// hanging "SARADO / BUKAS" sign. Before the store opens the door is down and the sign leans on it; the "sign"
    /// morning job rolls the door up, hangs the sign on its nail and turns it round, and the 3D props follow the
    /// hands-on panel step for step (GameManager.Gate.cs drives them).
    /// </summary>
    public partial class StallBuilder
    {
        public bool HasGate => gateRoot != null;

        const float GateZ = -3.98f, GateHalfW = 3.85f, GateTop = 2.0f, GateSlat = 0.127f;
        const int GateSlats = 14;
        static readonly Vector3 GateNailLocal = new Vector3(2.0f, GateTop - 0.03f, GateZ - 0.13f);

        GameObject gateRoot;
        readonly List<Transform> gateSlats = new List<Transform>();
        Transform gateBar, gateHandle, gateSignPivot, gateBoardPivot;
        TextMesh gateTextClosed, gateTextOpen;
        float gateFloor;
        bool gateVisible = true;

        /// <summary>World point the "open up" camera looks at: the door and the sign's nail.</summary>
        public Vector3 GateFocus => root != null ? root.TransformPoint(new Vector3(1.5f, 1.0f, GateZ)) : Vector3.zero;
        /// <summary>Where you stand to roll the door up (on the sidewalk, left of the sign).</summary>
        public Vector3 GateStand => root != null ? root.TransformPoint(new Vector3(0.75f, gateFloor, GateZ - 0.45f)) : Vector3.zero;

        public Vector3 GateNailWorld => root.TransformPoint(GateNailLocal);
        public Vector3 GateSignRestWorld => root.TransformPoint(GateRestLocal + new Vector3(0f, -0.4f, 0f));
        public Vector3 GateSignBoardWorld => gateBoardPivot != null ? gateBoardPivot.position : Vector3.zero;
        /// <summary>The middle of the door's bottom bar when it's this far up (0 down .. 1 up).</summary>
        public Vector3 GateBarWorldAt(float lift)
            => root.TransformPoint(new Vector3(1.5f, Mathf.Min(GateTop - 0.05f, gateFloor + 0.05f + Mathf.Clamp01(lift) * GateSlats * GateSlat), GateZ));
        Vector3 GateRestLocal => new Vector3(2.6f, gateFloor + 0.57f, GateZ - 0.17f);

        void BuildGate(float floor)
        {
            gateFloor = floor;
            gateRoot = new GameObject("Rolling door");
            gateRoot.transform.SetParent(root, false);
            var t = gateRoot.transform;
            float h = GateTop - floor;
            var steel = new Color(0.4f, 0.41f, 0.44f);
            ABox("Rolling door box", new Vector3(0f, GateTop + 0.085f, GateZ + 0.02f), new Vector3(GateHalfW * 2f + 0.16f, 0.17f, 0.17f), steel, t);
            ABox("Rolling door rail L", new Vector3(-GateHalfW - 0.03f, floor + h / 2f, GateZ), new Vector3(0.06f, h, 0.08f), steel, t);
            ABox("Rolling door rail R", new Vector3(GateHalfW + 0.03f, floor + h / 2f, GateZ), new Vector3(0.06f, h, 0.08f), steel, t);

            var c1 = new Color(0.68f, 0.7f, 0.72f); var c2 = new Color(0.56f, 0.58f, 0.61f);
            for (int i = 0; i < GateSlats; i++)
                gateSlats.Add(ABox("Rolling door slat", Vector3.zero, new Vector3(GateHalfW * 2f, GateSlat - 0.008f, 0.025f), i % 2 == 0 ? c1 : c2, t).transform);
            gateBar = ABox("Rolling door bottom bar", Vector3.zero, new Vector3(GateHalfW * 2f, 0.1f, 0.04f), new Color(0.3f, 0.31f, 0.34f), t).transform;
            gateHandle = ABox("Rolling door handle", Vector3.zero, new Vector3(0.34f, 0.05f, 0.05f), new Color(0.2f, 0.2f, 0.22f), t).transform;

            // the sign: a pivot on the nail (swings), strings, and the board (turns round)
            ABox("Sign nail", GateNailLocal + new Vector3(0f, 0f, 0.05f), new Vector3(0.03f, 0.03f, 0.1f), new Color(0.6f, 0.6f, 0.64f), t);
            gateSignPivot = new GameObject("Sign pivot").transform;
            gateSignPivot.SetParent(t, false);
            var str = new Color(0.33f, 0.24f, 0.15f);
            foreach (float sx in new[] { -1f, 1f })
            {
                var s = ABox("Sign string", new Vector3(sx * 0.15f, -0.12f, 0f), new Vector3(0.012f, 0.385f, 0.012f), str, gateSignPivot);
                s.transform.localRotation = Quaternion.Euler(0f, 0f, sx * 51f);
            }
            gateBoardPivot = new GameObject("Sign board").transform;
            gateBoardPivot.SetParent(gateSignPivot, false);
            gateBoardPivot.localPosition = new Vector3(0f, -0.4f, 0f);
            ABox("Sign frame", Vector3.zero, new Vector3(0.74f, 0.32f, 0.03f), new Color(0.48f, 0.3f, 0.16f), gateBoardPivot);
            ABox("Sign SARADO face", new Vector3(0f, -0.02f, -0.017f), new Vector3(0.64f, 0.2f, 0.005f), new Color(0.8f, 0.17f, 0.13f), gateBoardPivot);
            ABox("Sign BUKAS face", new Vector3(0f, -0.02f, 0.017f), new Vector3(0.64f, 0.2f, 0.005f), new Color(0.16f, 0.55f, 0.27f), gateBoardPivot);
            gateTextClosed = GateText("SARADO", -0.03f, 0f);
            gateTextOpen = GateText("BUKAS", 0.03f, 180f);
            SetGate(true, 1f, 1f, 0f, 1f, false);
        }

        TextMesh GateText(string text, float z, float yaw)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) return null;
            var go = new GameObject("Sign text " + text);
            go.transform.SetParent(gateBoardPivot, false);
            go.transform.localPosition = new Vector3(0f, -0.02f, z);
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * 0.022f;
            var tm = go.AddComponent<TextMesh>();
            tm.font = font; tm.fontSize = 64; tm.characterSize = 1f; tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.color = Color.white; tm.text = text;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            go.SetActive(false);
            return tm;
        }

        /// <summary>Pose the door and sign. lift: 0 door down .. 1 rolled up. carry: 0 sign leaning on the floor ..
        /// 1 hanging on its nail. swing: degrees side to side. flip: 0 SARADO .. 1 BUKAS facing the street.
        /// showText: the lettering (drawn over everything, so only while the camera is on the door).</summary>
        public void SetGate(bool visible, float lift, float carry, float swing, float flip, bool showText)
        {
            if (gateRoot == null) return;
            if (gateVisible != visible) { gateVisible = visible; gateRoot.SetActive(visible); }
            if (!visible) return;
            float run = GateSlats * GateSlat, up = Mathf.Clamp01(lift) * run;
            for (int i = 0; i < gateSlats.Count; i++)
            {
                float y = GateTop - (i + 0.5f) * GateSlat + up;
                bool shown = y + GateSlat * 0.5f <= GateTop + 0.002f;   // the rest is rolled up in the box
                if (gateSlats[i].gameObject.activeSelf != shown) gateSlats[i].gameObject.SetActive(shown);
                gateSlats[i].localPosition = new Vector3(0f, y, GateZ);
            }
            float barY = Mathf.Min(GateTop - 0.05f, gateFloor + 0.05f + up);
            gateBar.localPosition = new Vector3(0f, barY, GateZ - 0.005f);
            gateHandle.localPosition = new Vector3(0.6f, barY + 0.02f, GateZ - 0.045f);

            // sign: from leaning on the door (on the floor) up to the nail
            var restPos = GateRestLocal;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(carry));
            var pos = Vector3.Lerp(restPos, GateNailLocal, k);
            pos.y += Mathf.Sin(k * Mathf.PI) * 0.25f;   // lifted in an arc
            gateSignPivot.localPosition = pos;
            gateSignPivot.localRotation = Quaternion.Slerp(Quaternion.Euler(14f, 0f, 6f), Quaternion.Euler(0f, 0f, -swing), k);
            float ang = Mathf.Clamp01(flip) * 180f;
            gateBoardPivot.localRotation = Quaternion.Euler(0f, ang, 0f);
            bool frontShows = ang < 90f;
            if (gateTextClosed != null) gateTextClosed.gameObject.SetActive(showText && frontShows);
            if (gateTextOpen != null) gateTextOpen.gameObject.SetActive(showText && !frontShows);
        }
    }
}
