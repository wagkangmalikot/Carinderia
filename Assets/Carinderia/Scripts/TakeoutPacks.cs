using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// The take-out packs (supot at baunan) you can see on the cashier table: a stack of white food boxes with a
    /// paper bag beside it. The stack shrinks as packs are used (one per take-out) and grows when you buy more in
    /// Order. A small tag shows how many are left (red at zero). Tap it for a reminder.
    /// </summary>
    public class TakeoutPacks : MonoBehaviour
    {
        const int MaxShown = 8;   // one box drawn for every few packs
        readonly List<GameObject> boxes = new List<GameObject>();
        GameObject bag;
        int shownCount = -1;

        public void Build(Vector3 tablePos)
        {
            transform.position = tablePos;
            var white = new Color(0.97f, 0.97f, 0.95f);
            for (int i = 0; i < MaxShown; i++)
            {
                var b = Part(PrimitiveType.Cube, new Vector3(0f, 0.025f + i * 0.045f, 0f), new Vector3(0.2f, 0.04f, 0.15f), white);
                b.transform.localRotation = Quaternion.Euler(0f, (i % 3 - 1) * 4f, 0f);   // a slightly messy stack
                if (ModelLibrary.Swap(b, "Mesh_Styro")) b.transform.localScale = Vector3.one;
                boxes.Add(b);
            }
            bag = Part(PrimitiveType.Cube, new Vector3(-0.17f, 0.09f, 0.02f), new Vector3(0.1f, 0.18f, 0.08f), new Color(0.78f, 0.6f, 0.38f));
            if (ModelLibrary.Swap(bag, "Mesh_PaperBag")) bag.transform.localScale = Vector3.one;
            var col = gameObject.AddComponent<BoxCollider>();   // tap target for the reminder
            col.center = new Vector3(-0.05f, 0.18f, 0f);
            col.size = new Vector3(0.42f, 0.4f, 0.3f);
            gameObject.AddComponent<Tappable>().onTap = OnTap;
        }

        GameObject Part(PrimitiveType type, Vector3 localPos, Vector3 scale, Color c)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.material.color = c;
            if (r.material.HasProperty("_BaseColor")) r.material.SetColor("_BaseColor", c);
            return go;
        }

        int Count => GameManager.Instance != null && GameManager.Instance.Data != null ? GameManager.Instance.GetPantry(GameManager.PackId) : 0;

        void Update()
        {
            int n = Count;
            if (n == shownCount) return;
            shownCount = n;
            int show = n <= 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(n / 3f), 1, MaxShown);   // 20 packs -> 7 boxes
            for (int i = 0; i < boxes.Count; i++) boxes[i].SetActive(i < show);
            bag.SetActive(n > 0);
        }

        void OnTap()
        {
            var gm = GameManager.Instance;
            int n = Count;
            gm.Toast(n > 0 ? Lang.T("Supot at baunan: " + n + " pa. Isa bawat take-out.", "Take-out packs: " + n + " left. One per take-out.")
                           : Lang.T("Ubos na ang supot! Bumili sa Order (Supot at baunan).", "Out of take-out packs! Buy more in Order."));
            Sfx.Play(n > 0 ? "tap" : "wrong");
        }

        /// <summary>The little count tag (GameManager draws it with the other world labels).</summary>
        public void DrawLabel()
        {
            if (!GameManager.RealisticProgress) return;
            var gm = GameManager.Instance;
            // shown from the counter (the cashier table sits at its edge) and the overview
            if (gm.Rig != null && gm.Rig.View != CameraView.Counter && gm.Rig.View != CameraView.Cashier && gm.Rig.View != CameraView.Overview) return;
            int n = Count;
            gm.WorldChip(transform.position + Vector3.up * 0.45f, "box", Lang.T("Supot ", "Packs ") + n, n <= 0 ? UiKit.Red : n <= 5 ? UiKit.Orange : UiKit.Gray, n <= 0, true);
        }
    }
}
