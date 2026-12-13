using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>One compartment of the cash drawer. Tapping it during payment adds that coin/bill to the change.</summary>
    public class CashItem : MonoBehaviour
    {
        public int value;
    }

    /// <summary>
    /// The open cash drawer on the cashier table: 3D coins (1, 5, 10, 20) in the front row and bills
    /// (50, 100, 200, 500) in the back row, plus a little change tray in front of the customer that
    /// shows what you're handing over.
    /// </summary>
    public class CashDrawer : MonoBehaviour
    {
        public static readonly int[] Values = { 1, 5, 10, 20, 50, 100, 200, 500 };

        readonly List<CashItem> slots = new List<CashItem>();
        Transform changeTray;
        readonly List<GameObject> shown = new List<GameObject>();

        public IReadOnlyList<CashItem> Slots => slots;
        public int ShownCount => shown.Count;
        public Vector3 Focus { get; private set; }

        static readonly Color TrayDark = new Color(0.27f, 0.29f, 0.33f);
        static readonly Color Divider = new Color(0.4f, 0.42f, 0.47f);
        static readonly Color Silver = new Color(0.82f, 0.84f, 0.88f);
        static readonly Color Gold = new Color(0.96f, 0.8f, 0.4f);

        public static Color BillColor(int v) => v switch
        {
            50 => new Color(0.93f, 0.45f, 0.42f),
            100 => new Color(0.68f, 0.52f, 0.86f),
            200 => new Color(0.47f, 0.76f, 0.47f),
            _ => new Color(0.98f, 0.82f, 0.36f),
        };

        public static Color CoinColor(int v) => v == 5 || v == 20 ? Gold : Silver;
        static float CoinRadius(int v) => v switch { 1 => 0.03f, 5 => 0.034f, 10 => 0.036f, _ => 0.042f };

        /// <summary>Builds the drawer with its centre at <paramref name="top"/> (on the table surface).</summary>
        public void Build(Vector3 top, Vector3 changeTrayAt)
        {
            const float colW = 0.19f, rowD = 0.2f;
            var tray = Prim(PrimitiveType.Cube, "Drawer tray", transform, top + new Vector3(0f, 0.02f, 0f), new Vector3(0.8f, 0.04f, 0.44f), TrayDark);
            if (ModelLibrary.Swap(tray, "Mesh_DrawerTray"))
            {   // the real tray has its walls and compartments
                tray.transform.position = top;
                tray.transform.localScale = Vector3.one;
            }
            else
            {
                for (int c = 1; c < 4; c++)
                    Prim(PrimitiveType.Cube, "Divider", transform, top + new Vector3(0.38f - c * colW, 0.05f, 0f), new Vector3(0.012f, 0.03f, 0.42f), Divider);
                Prim(PrimitiveType.Cube, "Divider", transform, top + new Vector3(0f, 0.05f, 0f), new Vector3(0.78f, 0.03f, 0.012f), Divider);
            }

            for (int i = 0; i < Values.Length; i++)
            {
                int v = Values[i];
                bool coin = v < 50;
                int col = coin ? i : i - 4;
                // The vendor camera looks toward -Z, so +X is on the left of the screen: values go up left -> right.
                float x = 0.285f - col * colW;
                float z = coin ? rowD / 2f : -rowD / 2f;      // coins nearest the vendor, bills behind
                var slot = new GameObject("Cash " + v).transform;
                slot.SetParent(transform, false);
                slot.position = top + new Vector3(x, 0.05f, z);
                var box = slot.gameObject.AddComponent<BoxCollider>();
                box.size = new Vector3(colW - 0.01f, 0.1f, rowD - 0.01f);
                var item = slot.gameObject.AddComponent<CashItem>();
                item.value = v;
                slots.Add(item);
                if (coin)
                    for (int k = 0; k < 4; k++)
                        Coin(slot, new Vector3((k % 2) * 0.03f - 0.015f, -0.02f + k * 0.009f, (k / 2) * 0.03f - 0.015f), v, 1f);
                else
                    for (int k = 0; k < 3; k++)
                        Bill(slot, new Vector3(0f, -0.02f + k * 0.008f, k * 0.006f), v, 1f, k * 4f);
            }

            changeTray = new GameObject("Change tray").transform;
            changeTray.SetParent(transform, false);
            changeTray.position = changeTrayAt;
            var plate = Prim(PrimitiveType.Cube, "Change plate", changeTray, changeTrayAt, new Vector3(0.44f, 0.015f, 0.18f), new Color(0.86f, 0.7f, 0.5f));
            if (ModelLibrary.Swap(plate, "Mesh_ChangePlate")) plate.transform.localScale = Vector3.one;
            Focus = (top + changeTrayAt) / 2f + new Vector3(0f, 0.05f, -0.18f);
        }

        /// <summary>Shows the money you're handing over on the change tray (bills fanned, coins in a row).</summary>
        public void ShowChange(IReadOnlyList<int> given)
        {
            foreach (var g in shown) if (g != null) Destroy(g);
            shown.Clear();
            if (changeTray == null) return;
            int bills = 0, coins = 0;
            foreach (int v in given)
            {
                var holder = new GameObject("Given " + v).transform;
                holder.SetParent(changeTray, false);
                if (v >= 50)
                {
                    holder.position = changeTray.position + new Vector3(0.12f - (bills % 4) * 0.02f, 0.012f + bills * 0.004f, 0f);
                    Bill(holder, Vector3.zero, v, 0.9f, -10f + bills * 7f);
                    bills++;
                }
                else
                {
                    holder.position = changeTray.position + new Vector3(-0.17f + (coins % 6) * 0.05f, 0.012f + (coins / 6) * 0.008f, 0.02f);
                    Coin(holder, Vector3.zero, v, 0.9f);
                    coins++;
                }
                shown.Add(holder.gameObject);
                Juice.Drop(holder, 0.09f, shown.Count * 0.04f);
            }
        }

        void Coin(Transform parent, Vector3 local, int v, float s)
        {
            float r = CoinRadius(v) * s;
            var go = Prim(PrimitiveType.Cylinder, "Coin " + v, parent, parent.position + local, new Vector3(r * 2f, 0.004f, r * 2f), CoinColor(v));
            ModelLibrary.Swap(go, "Mesh_Coin");
            if (v == 20)   // bi-metal coin: gold centre, silver ring
                ModelLibrary.Swap(Prim(PrimitiveType.Cylinder, "Coin centre", go.transform.parent, go.transform.position + Vector3.up * 0.0045f,
                     new Vector3(r * 1.2f, 0.001f, r * 1.2f), Gold), "Mesh_CoinCenter");
            if (v == 20) go.GetComponent<Renderer>().material.color = Silver;
        }

        void Bill(Transform parent, Vector3 local, int v, float s, float yaw)
        {
            var go = Prim(PrimitiveType.Cube, "Bill " + v, parent, parent.position + local, new Vector3(0.15f * s, 0.005f, 0.085f * s), BillColor(v));
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            ModelLibrary.Swap(go, "Mesh_Bill");
            var band = Prim(PrimitiveType.Cube, "Bill mark", go.transform, go.transform.position + Vector3.up * 0.003f, Vector3.one, Color.white * 0.95f);
            ModelLibrary.Swap(band, "Mesh_BillMark");
            band.transform.localScale = new Vector3(0.28f, 1f, 0.55f);
            band.transform.localPosition = new Vector3(-0.22f, 0.6f, 0f);
        }

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 worldPos, Vector3 scale, Color c)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());      // only the slot boxes take taps
            go.transform.SetParent(parent, true);
            go.transform.position = worldPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().material.color = c;
            return go;
        }
    }
}
