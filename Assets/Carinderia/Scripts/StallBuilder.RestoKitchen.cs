using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Restaurant remodel (Blender-model layout only):
    ///  - Counter: the open food display is replaced by a dark wood order counter with a marble top. The dishes
    ///    and the rice aren't shown on it any more: each one is a standing menu card (MenuCard) in the same spot,
    ///    so tapping and the counter tags work exactly as before. The food is served from the kitchen.
    ///  - Kitchen: all the pots in one room. With the kitchen extension, its stove moves out of the annex into
    ///    the main kitchen. The back line becomes, left to right: hugasan | sangkalan, cook's stove (Kalan 3 + 4)
    ///    | your stove (Kalan 1 + 2) | the annex stove (Kalan 5). The rice pot gets its own side table by the
    ///    right wall, both gas tanks go behind the stoves, and the electric fan moves to the dining side.
    ///  - Annex: its back half (where the second stove was) becomes a service corner: a sideboard with the
    ///    water dispenser, glasses and plates.
    /// Leaving the restaurant puts everything back where it was.
    /// </summary>
    public partial class StallBuilder
    {
        // set in BuildWithModels / BuildAnnex
        GameObject displayCounterModel, kitRightTable, kitYourStove, kitTank, kitStoveB, kitRicePot, kitB1, kitB2;
        GameObject annexKitTable, annexKitStove, annexKitTank;
        readonly List<GameObject> annexKitShelf = new List<GameObject>();
        readonly List<GameObject> annexKitBurners = new List<GameObject>();
        float kitFloor = 0.12f, kitTableTop = 0.92f, kitPotY = 1.24f;

        GameObject restoRiceTable;
        bool restoKitchenOn;

        struct SavedPose { public Vector3 pos, scale; public Quaternion rot; }
        readonly Dictionary<GameObject, SavedPose> kitOriginal = new Dictionary<GameObject, SavedPose>();

        /// <summary>The restaurant kitchen layout applies to restaurants in the model layout.</summary>
        bool RestoKitchenWanted(SaveData d) => d.restaurant && UsingModels;

        void ResetRestoKitchen()
        {
            displayCounterModel = kitRightTable = kitYourStove = kitTank = kitStoveB = kitRicePot = kitB1 = kitB2 = null;
            annexKitTable = annexKitStove = annexKitTank = null;
            annexKitShelf.Clear(); annexKitBurners.Clear();
            kitOriginal.Clear();
            restoRiceTable = null;
            restoKitchenOn = false;
            menuCards.Clear();
        }

        // ------------------------------------------------------------------ kitchen
        void Move(GameObject go, Vector3 localPos, Vector3? scale = null, float? yaw = null)
        {
            if (go == null) return;
            var t = go.transform;
            if (!kitOriginal.ContainsKey(go)) kitOriginal[go] = new SavedPose { pos = t.localPosition, rot = t.localRotation, scale = t.localScale };
            t.localPosition = localPos;
            if (scale.HasValue) t.localScale = scale.Value;
            if (yaw.HasValue) t.localRotation = Quaternion.Euler(0f, yaw.Value, 0f);
        }

        void Restore(GameObject go)
        {
            if (go == null || !kitOriginal.TryGetValue(go, out var p)) return;
            go.transform.localPosition = p.pos;
            go.transform.localRotation = p.rot;
            go.transform.localScale = p.scale;
        }

        void ApplyRestoKitchen(SaveData d)
        {
            if (kitRightTable == null) return;   // gray-box layout
            bool on = RestoKitchenWanted(d);
            float floor = kitFloor, top = kitTableTop, potY = kitPotY;

            if (on)
            {
                // your table slides right to the wall to make room for the third stove
                Move(kitRightTable, new Vector3(2.2f, floor, 2.2f));   // spans x 0.6 .. 3.8
                Move(kitYourStove, new Vector3(1.45f, top, 2.2f));                // rings at x 0.95 and 1.95
                Move(kitB1, new Vector3(0.95f, potY, 2.24f));
                Move(kitB2, new Vector3(1.95f, potY, 2.24f));
                // the gas tank goes behind the stoves (back right corner)
                Move(kitTank, new Vector3(3.5f, floor, 3.3f));
                // the rice pot on its own little table by the right wall
                if (restoRiceTable == null)
                    restoRiceTable = ModelLibrary.Spawn("WorkTable", root, new Vector3(3.3f, floor, 1.15f), 90f, new Vector3(0.6f, 1f, 1f));
                if (restoRiceTable != null) restoRiceTable.SetActive(true);
                Move(kitRicePot, new Vector3(3.3f, top, 1.15f));
                // the fan would stand on the rice table: over to the dining side
                Move(fan, new Vector3(3.45f, floor, -1.15f));

                bool annexStove = d.kitchenExt && annexKitBurners.Count >= 2;
                if (annexStove)
                {
                    // Kalan 4 on the free ring of the cook's stove, Kalan 5 on the annex stove at the end of the line
                    Move(annexKitBurners[0], new Vector3(-0.05f, potY, 2.24f));
                    Move(annexKitBurners[1], new Vector3(2.95f, potY, 2.24f));
                    Move(annexKitStove, new Vector3(3.25f, top, 2.2f), new Vector3(1.2f, K, K));   // a narrower stove: rings at x 2.95 and 3.55
                    Move(annexKitTank, new Vector3(3.05f, floor, 3.3f));
                    if (annexKitTable != null) annexKitTable.SetActive(false);                  // the annex is all dining now
                    foreach (var go in annexKitShelf) if (go != null) go.SetActive(false);
                    if (kitStoveB != null) kitStoveB.SetActive(true);                           // Kalan 4 sits on it
                }
                else RestoreAnnexKitchen(d);
                KitchenEdgeZ = 0.75f;   // the rice table reaches to z ~0.7: tapping it zooms to the kitchen
            }
            else if (restoKitchenOn)
            {
                foreach (var go in new[] { kitRightTable, kitYourStove, kitB1, kitB2, kitTank, kitRicePot, fan }) Restore(go);
                if (restoRiceTable != null) restoRiceTable.SetActive(false);
                RestoreAnnexKitchen(d);
                KitchenEdgeZ = 1.2f;
            }
            restoKitchenOn = on;
            if (kitTank != null) LpgTankPos = kitTank.transform.position;
        }

        void RestoreAnnexKitchen(SaveData d)
        {
            foreach (var go in annexKitBurners) Restore(go);
            Restore(annexKitStove);
            Restore(annexKitTank);
            if (annexKitTable != null) annexKitTable.SetActive(true);
            foreach (var go in annexKitShelf) if (go != null) go.SetActive(true);
            if (kitStoveB != null) kitStoveB.SetActive(d.burners >= 3);
        }

        // ------------------------------------------------------------------ counter
        static readonly Color CounterMarble = new Color(0.93f, 0.91f, 0.86f);

        /// <summary>Dark wood order counter with a marble top, on the display counter's footprint
        /// (5.25 x 0.96 m at z -2.6; its top is where the trays sat, y 1.06).</summary>
        void BuildRestoCounter(Transform t)
        {
            float f = kitFloor;
            const float cz = -2.6f, w = 5.25f, dep = 0.96f;
            float front = cz - dep / 2f;                                                   // the customers' side
            ABox("Resto counter body", new Vector3(0f, f + 0.45f, cz), new Vector3(w, 0.9f, dep), RestoWainscot, t);
            ABox("Resto counter top", new Vector3(0f, f + 0.92f, cz), new Vector3(w + 0.12f, 0.04f, dep + 0.08f), CounterMarble, t);
            ABox("Resto counter top edge", new Vector3(0f, f + 0.92f, front - 0.042f), new Vector3(w + 0.12f, 0.045f, 0.01f), RestoGold, t);
            // raised wooden panels on the front, a gold rail and a dark kick plate
            const int panels = 6;
            float pw = w / panels;
            for (int i = 0; i < panels; i++)
                ABox("Resto counter panel", new Vector3(-w / 2f + (i + 0.5f) * pw, f + 0.48f, front - 0.006f), new Vector3(pw - 0.12f, 0.5f, 0.012f), RestoPlank, t);
            ABox("Resto counter rail", new Vector3(0f, f + 0.8f, front - 0.01f), new Vector3(w, 0.035f, 0.014f), RestoGold, t);
            ABox("Resto counter kick", new Vector3(0f, f + 0.06f, front - 0.01f), new Vector3(w, 0.12f, 0.014f), RestoBlack, t);
            // a little bell at the end nearest the cashier
            var bell = Cylinder("Counter bell", t, new Vector3(2.35f, f + 0.96f, cz - 0.2f), new Vector3(0.1f, 0.03f, 0.1f), RestoGold);
            Destroy(bell.GetComponent<Collider>());
        }

        // ------------------------------------------------------------------ menu cards
        readonly Dictionary<Component, GameObject> menuCards = new Dictionary<Component, GameObject>();
        static Material menuTextMat;
        static Font menuFont;

        void ApplyMenuCards(bool on)
        {
            foreach (var tray in trayOrder)
            {
                if (tray == null) continue;
                menuCards.TryGetValue(tray, out var card);
                if (on && card == null)
                {
                    var r = tray.Recipe;
                    card = BuildMenuCard(tray.transform, () => r.name, () => GameDatabase.ItemPrice(r.id), r.color);
                    menuCards[tray] = card;
                }
                tray.SetMenuMode(on, card);
            }
            if (RiceCounter != null)
            {
                menuCards.TryGetValue(RiceCounter, out var card);
                if (on && card == null)
                {
                    card = BuildMenuCard(RiceCounter.transform, () => Lang.T("Kanin", "Rice"), () => GameDatabase.ItemPrice(GameDatabase.RiceId), new Color(0.97f, 0.96f, 0.9f));
                    menuCards[RiceCounter] = card;
                }
                RiceCounter.SetMenuMode(on, card);
            }
        }

        /// <summary>An A-frame card standing where the tray was: the same face front (customers, overview) and back (you).</summary>
        GameObject BuildMenuCard(Transform spot, System.Func<string> nameOf, System.Func<int> priceOf, Color dish)
        {
            var go = new GameObject("Menu card");
            go.transform.SetParent(spot, false);
            go.transform.localScale = Vector3.one * 1.5f;   // readable in the counter close-up
            var names = new List<TextMesh>();
            var prices = new List<TextMesh>();
            foreach (var (z, yaw) in new[] { (-0.058f, 0f), (0.058f, 180f) })
            {
                var face = new GameObject(yaw == 0f ? "Front" : "Back").transform;
                face.SetParent(go.transform, false);
                face.localPosition = new Vector3(0f, 0f, z);
                face.localRotation = Quaternion.Euler(14f, yaw, 0f);   // leans in: the two faces meet at the top
                ABox("Menu paper", new Vector3(0f, 0.12f, 0f), new Vector3(0.44f, 0.24f, 0.006f), new Color(0.99f, 0.97f, 0.9f), face);
                ABox("Menu header", new Vector3(0f, 0.216f, -0.004f), new Vector3(0.44f, 0.048f, 0.002f), new Color(0.78f, 0.16f, 0.16f), face);
                ABox("Menu rule", new Vector3(0f, 0.184f, -0.004f), new Vector3(0.34f, 0.006f, 0.002f), RestoGold, face);
                ABox("Menu dish", new Vector3(0f, 0.088f, -0.004f), new Vector3(0.09f, 0.032f, 0.002f), dish, face);
                ABox("Menu dish rim", new Vector3(0f, 0.088f, -0.0035f), new Vector3(0.11f, 0.046f, 0.001f), new Color(0.82f, 0.8f, 0.76f), face);
                var n = MenuText(face, new Vector3(0f, 0.148f, -0.006f), 0.01f, new Color(0.28f, 0.16f, 0.1f), FontStyle.Bold);
                var p = MenuText(face, new Vector3(0f, 0.036f, -0.006f), 0.0065f, new Color(0.62f, 0.12f, 0.12f), FontStyle.Bold);
                if (n != null) names.Add(n);
                if (p != null) prices.Add(p);
            }
            var mc = go.AddComponent<MenuCard>();
            mc.nameOf = nameOf; mc.priceOf = priceOf;
            mc.names = names.ToArray(); mc.prices = prices.ToArray();
            mc.Refresh();
            go.SetActive(false);
            return go;
        }

        /// <summary>Text on a menu card. Uses a depth-tested material (Sprites/Default with the font's texture) so the
        /// text on the far face doesn't show through the paper the way the built-in 3D text material would.</summary>
        static TextMesh MenuText(Transform parent, Vector3 at, float scale, Color c, FontStyle style)
        {
            if (menuFont == null) menuFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (menuFont == null) return null;
            if (menuTextMat == null)
            {
                var sh = Shader.Find("Sprites/Default");   // always in builds
                menuTextMat = sh != null ? new Material(sh) : new Material(menuFont.material);
                menuTextMat.mainTexture = menuFont.material.mainTexture;
                Font.textureRebuilt += f => { if (f == menuFont && menuTextMat != null) menuTextMat.mainTexture = menuFont.material.mainTexture; };
            }
            var go = new GameObject("Menu text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = Vector3.one * scale;
            var tm = go.AddComponent<TextMesh>();
            tm.font = menuFont;
            tm.fontSize = 64;
            tm.characterSize = 1f;
            tm.fontStyle = style;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = c;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = menuTextMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return tm;
        }

        // ------------------------------------------------------------------ annex service corner
        /// <summary>Where the annex stove was: a sideboard with the water dispenser, glasses and plates, and a plant.</summary>
        void BuildServiceCorner(Transform a)
        {
            float f = kitFloor;
            const float x = 6.0f, z = AnnexBackZ - 0.55f;
            ABox("Sideboard", new Vector3(x, f + 0.42f, z), new Vector3(2.0f, 0.84f, 0.5f), RestoWainscot, a);
            ABox("Sideboard top", new Vector3(x, f + 0.86f, z), new Vector3(2.08f, 0.04f, 0.56f), CounterMarble, a);
            for (int i = 0; i < 3; i++)   // cabinet doors
                ABox("Sideboard door", new Vector3(x - 0.66f + i * 0.66f, f + 0.42f, z - 0.255f), new Vector3(0.6f, 0.66f, 0.012f), RestoPlank, a);
            float top = f + 0.88f;
            // water dispenser: white base, blue bottle upside down
            ABox("Dispenser", new Vector3(x - 0.65f, top + 0.22f, z), new Vector3(0.3f, 0.44f, 0.3f), new Color(0.95f, 0.95f, 0.95f), a);
            var jug = Cylinder("Dispenser bottle", a, new Vector3(x - 0.65f, top + 0.6f, z), new Vector3(0.24f, 0.16f, 0.24f), new Color(0.55f, 0.75f, 0.95f));
            Destroy(jug.GetComponent<Collider>());
            ABox("Dispenser tap", new Vector3(x - 0.65f, top + 0.26f, z - 0.16f), new Vector3(0.05f, 0.05f, 0.04f), new Color(0.2f, 0.45f, 0.85f), a);
            // glasses
            for (int i = 0; i < 6; i++)
            {
                var g = Cylinder("Glass", a, new Vector3(x - 0.1f + (i % 3) * 0.13f, top + 0.06f, z - 0.08f + (i / 3) * 0.14f), new Vector3(0.08f, 0.06f, 0.08f), new Color(0.82f, 0.92f, 0.95f));
                Destroy(g.GetComponent<Collider>());
            }
            // a stack of plates
            for (int i = 0; i < 5; i++)
            {
                var pl = Cylinder("Plate", a, new Vector3(x + 0.6f, top + 0.012f + i * 0.022f, z), new Vector3(0.3f, 0.01f, 0.3f), Color.white);
                Destroy(pl.GetComponent<Collider>());
            }
            Plant(a, new Vector3(AnnexMaxX - 0.5f, 0f, AnnexBackZ - 0.55f));
            Frame(a, new Vector3(x, 1.75f, AnnexBackZ - 0.25f), false, new Color(0.9f, 0.7f, 0.35f));
        }
    }
}
