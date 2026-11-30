using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Decorate mode (Prep, from Upgrades): buy decorations, drag them onto a 0.5 m grid in the free spots of the
    /// stall (back wall and right side of the dining area, and the yard on both sides of the front), rotate them,
    /// change their colour, or sell them back for half. Every 2 pieces add +1 Cozy (bigger tips), up to +4.
    /// The spots stay out of the customers' walking paths, the tables and the staff's places.
    /// </summary>
    public partial class GameManager
    {
        public const float DecorCell = 0.5f;

        struct DecorZone { public Vector2 origin; public int nx, nz; }

        // Free floor (models layout): x/z of the zone's min corner, and how many cells across / deep.
        static readonly DecorZone[] DecorZones =
        {
            new DecorZone { origin = new Vector2(-3.4f, 0.7f),  nx = 14, nz = 1 },   // dining: along the back wall
            new DecorZone { origin = new Vector2(3.4f, -1.45f), nx = 1,  nz = 4 },   // dining: right side
            new DecorZone { origin = new Vector2(-6.0f, -4.3f), nx = 3,  nz = 5 },   // yard: front-left
            new DecorZone { origin = new Vector2(4.35f, -4.3f), nx = 2,  nz = 5 },   // yard: front-right
            new DecorZone { origin = new Vector2(4.2f, 0.7f),   nx = 7,  nz = 1 },   // dining extension: along its back
        };
        const int AnnexDecorZone = 4;

        /// <summary>The dining extension's spot only opens once it's built.</summary>
        bool DecorZoneOpen(int zone) => zone != AnnexDecorZone || Data.diningExt;

        public bool DecorMode { get; private set; }
        public bool CanDecorate => Builder != null && Builder.UsingModels;

        GameObject decorRoot;
        readonly List<GameObject> decorObjects = new List<GameObject>();   // same order as Data.decor

        PlacedDecor sel;             // selected piece (in Data.decor, or a new one not bought yet)
        bool selIsNew, dragging, catalogOpen;
        PlacedDecor selBefore;       // to undo a move when "Cancel" is pressed on an existing piece
        GameObject selGo;
        Rect decorToolbarRect, decorTopRect, decorCatalogRect;

        // ---------------------------------------------------------------- building the placed pieces
        public void RebuildDecor()
        {
            if (!CanDecorate) return;
            if (decorRoot == null) decorRoot = new GameObject("Player decorations");
            foreach (var g in decorObjects) if (g != null) Destroy(g);
            decorObjects.Clear();
            Data.decor.RemoveAll(d => DecorLibrary.Get(d.id) == null || d.zone < 0 || d.zone >= DecorZones.Length);
            foreach (var d in Data.decor) decorObjects.Add(SpawnDecor(d));
        }

        GameObject SpawnDecor(PlacedDecor d)
        {
            var go = DecorLibrary.Build(d.id, d.color);
            go.transform.SetParent(decorRoot.transform, false);
            // tap box from the parts' bounds (built at the origin, unrotated)
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                var col = go.AddComponent<BoxCollider>();
                col.center = b.center;
                col.size = b.size + new Vector3(0.1f, 0.1f, 0.1f);
                col.enabled = DecorMode;
            }
            Outline.ApplyTo(go.transform);
            PlaceDecorObject(go, d);
            return go;
        }

        void PlaceDecorObject(GameObject go, PlacedDecor d)
        {
            go.transform.position = DecorCenter(d);
            go.transform.rotation = Quaternion.Euler(0f, d.rot * 90f, 0f);
        }

        static void Footprint(PlacedDecor d, out int fw, out int fd)
        {
            var def = DecorLibrary.Get(d.id);
            int w = def != null ? def.w : 1, dd = def != null ? def.d : 1;
            bool turned = d.rot % 2 == 1;
            fw = turned ? dd : w;
            fd = turned ? w : dd;
        }

        Vector3 DecorCenter(PlacedDecor d)
        {
            Footprint(d, out int fw, out int fd);
            var z = DecorZones[d.zone];
            float x = z.origin.x + (d.ix + fw / 2f) * DecorCell, zz = z.origin.y + (d.iz + fd / 2f) * DecorCell;
            return new Vector3(x, Builder.FloorY, zz);
        }

        /// <summary>Fits inside its zone and doesn't overlap another piece.</summary>
        bool DecorFits(PlacedDecor d, PlacedDecor ignore)
        {
            Footprint(d, out int fw, out int fd);
            var z = DecorZones[d.zone];
            if (!DecorZoneOpen(d.zone)) return false;
            if (d.ix < 0 || d.iz < 0 || d.ix + fw > z.nx || d.iz + fd > z.nz) return false;
            foreach (var o in Data.decor)
            {
                if (o == ignore || o == d || o.zone != d.zone) continue;
                Footprint(o, out int ow, out int od);
                if (d.ix < o.ix + ow && o.ix < d.ix + fw && d.iz < o.iz + od && o.iz < d.iz + fd) return false;
            }
            return true;
        }

        /// <summary>Moves d to the free cell nearest to a world point. False when there's no room anywhere.</summary>
        bool SnapDecor(PlacedDecor d, Vector3 near, PlacedDecor ignore)
        {
            float best = float.MaxValue;
            int bz = -1, bx = 0, bzz = 0;
            var probe = new PlacedDecor { id = d.id, rot = d.rot };
            for (int zi = 0; zi < DecorZones.Length; zi++)
                for (int ix = 0; ix < DecorZones[zi].nx; ix++)
                    for (int iz = 0; iz < DecorZones[zi].nz; iz++)
                    {
                        probe.zone = zi; probe.ix = ix; probe.iz = iz;
                        if (!DecorFits(probe, ignore)) continue;
                        Vector3 c = DecorCenter(probe);
                        float dist = (new Vector2(c.x, c.z) - new Vector2(near.x, near.z)).sqrMagnitude;
                        if (dist < best) { best = dist; bz = zi; bx = ix; bzz = iz; }
                    }
            if (bz < 0) return false;
            d.zone = bz; d.ix = bx; d.iz = bzz;
            return true;
        }

        // ---------------------------------------------------------------- entering / leaving
        public void EnterDecorMode()
        {
            if (!CanDecorate || CurrentPhase != Phase.Prep) return;
            ActiveModal = Modal.None;
            DecorMode = true;
            catalogOpen = false;
            sel = null;
            Rig.SetView(CameraView.Overview, false);
            foreach (var g in decorObjects) if (g != null && g.TryGetComponent(out BoxCollider c)) c.enabled = true;
            Sfx.Play("tap");
        }

        public void ExitDecorMode()
        {
            if (!DecorMode) return;
            if (sel != null && selIsNew && selGo != null) Destroy(selGo);
            sel = null; selGo = null; selIsNew = false; dragging = false; catalogOpen = false;
            DecorMode = false;
            foreach (var g in decorObjects) if (g != null && g.TryGetComponent(out BoxCollider c)) c.enabled = false;
            SaveGame();
            if (Data.decor.Count > 0)
                Toast(Lang.T("Ang ganda! Cozy +", "Looking good! Cozy +") + Mathf.Min(4, Data.decor.Count / 2) + Lang.T(" mula sa dekorasyon", " from decorations"));
        }

        // ---------------------------------------------------------------- input
        void UpdateDecor()
        {
            if (!TapInput.Pointer(out Vector2 pos, out bool down, out bool held, out bool up)) return;
            Vector2 gui = ScreenToGui(pos);
            bool onUi = catalogOpen || decorToolbarRect.Contains(gui) || decorTopRect.Contains(gui);

            if (down && !onUi)
            {
                Ray ray = Cam.ScreenPointToRay(pos);
                GameObject hitGo = null;
                if (Physics.Raycast(ray, out RaycastHit hit, 200f))
                {
                    var t = hit.collider.transform;
                    if (selGo != null && (t == selGo.transform || t.IsChildOf(selGo.transform))) hitGo = selGo;
                    else hitGo = decorObjects.FirstOrDefault(g => g != null && (t == g.transform || t.IsChildOf(g.transform)));
                }
                if (hitGo != null)
                {
                    if (hitGo != selGo) SelectDecor(decorObjects.IndexOf(hitGo));
                    dragging = true;
                }
                else if (sel != null && !selIsNew) { sel = null; selGo = null; }   // tap on empty floor: done with this one
            }
            if (dragging && held && sel != null && selGo != null)
            {
                Ray ray = Cam.ScreenPointToRay(pos);
                var plane = new Plane(Vector3.up, new Vector3(0f, Builder.FloorY, 0f));
                if (plane.Raycast(ray, out float enter) && SnapDecor(sel, ray.GetPoint(enter), sel))
                    PlaceDecorObject(selGo, sel);
            }
            if (up) dragging = false;
        }

        void SelectDecor(int index)
        {
            if (index < 0 || index >= Data.decor.Count) return;
            if (sel != null && selIsNew && selGo != null) Destroy(selGo);
            selIsNew = false;
            sel = Data.decor[index];
            selGo = decorObjects[index];
            selBefore = new PlacedDecor { id = sel.id, zone = sel.zone, ix = sel.ix, iz = sel.iz, rot = sel.rot, color = sel.color };
            Sfx.Play("tap");
        }

        void StartNewDecor(DecorDef def)
        {
            if (Data.money < def.price) { Sfx.Play("wrong"); Toast(Lang.T("Kulang ang pera!", "Not enough money!")); return; }
            var d = new PlacedDecor { id = def.id };
            Vector3 aim = Rig.View == CameraView.Overview ? new Vector3(0f, 0f, 0f) : Rig.transform.position;
            if (!SnapDecor(d, aim, null)) { Toast(Lang.T("Wala nang bakanteng pwesto.", "No free spot left.")); return; }
            if (sel != null && selIsNew && selGo != null) Destroy(selGo);
            sel = d; selIsNew = true; catalogOpen = false;
            selGo = SpawnDecor(d);
            if (selGo.TryGetComponent(out BoxCollider c)) c.enabled = true;
            Juice.Drop(selGo.transform, 0.3f);
            Sfx.Play("tap");
        }

        bool BuySelectedNew()
        {
            if (sel == null || !selIsNew) return false;
            var def = DecorLibrary.Get(sel.id);
            if (Data.money < def.price) { Sfx.Play("wrong"); Toast(Lang.T("Kulang ang pera!", "Not enough money!")); return false; }
            Data.money -= def.price;
            Data.decor.Add(sel);
            decorObjects.Add(selGo);
            Sfx.Play("buy");
            Juice.Pop(selGo.transform, 0.2f);
            Toast(def.Name + Lang.T(" - nailagay!", " placed!"));
            sel = null; selGo = null; selIsNew = false;
            return true;
        }

        void RotateSelected()
        {
            int before = sel.rot;
            sel.rot = (sel.rot + 1) % 4;
            if (!DecorFits(sel, sel) && !SnapDecor(sel, DecorCenter(sel), sel)) sel.rot = before;
            PlaceDecorObject(selGo, sel);
        }

        void RecolorSelected()
        {
            var def = DecorLibrary.Get(sel.id);
            sel.color = (sel.color + 1) % def.colors.Length;
            int idx = decorObjects.IndexOf(selGo);
            Destroy(selGo);
            selGo = SpawnDecor(sel);
            if (selGo.TryGetComponent(out BoxCollider c)) c.enabled = true;
            if (idx >= 0) decorObjects[idx] = selGo;
        }

        // ---------------------------------------------------------------- UI
        void DrawDecorUI(float w)
        {
            // Free spots: little dots on the floor
            var probe = new PlacedDecor { id = "plant" };
            for (int zi = 0; zi < DecorZones.Length; zi++)
                for (int ix = 0; ix < DecorZones[zi].nx; ix++)
                    for (int iz = 0; iz < DecorZones[zi].nz; iz++)
                    {
                        probe.zone = zi; probe.ix = ix; probe.iz = iz;
                        if (!DecorFits(probe, sel) || !WorldToGui(DecorCenter(probe), out Vector2 p)) continue;
                        GUI.Box(new Rect(p.x - 6f, p.y - 6f, 12f, 12f), GUIContent.none, UiKit.Slice(new Color(1f, 1f, 1f, 0.75f), 6f, 6));
                    }
            if (sel != null && selGo != null && WorldToGui(selGo.transform.position + Vector3.up * 0.1f, out Vector2 sp))   // ring under the selected piece
                GUI.Box(new Rect(sp.x - 26f, sp.y - 12f, 52f, 24f), GUIContent.none, UiKit.Slice(new Color(1f, 0.8f, 0.25f, 0.85f), 12f, 12));

            // Top: what to do + Done
            float tw = Mathf.Min(900f, w - 40f);
            decorTopRect = new Rect(w / 2f - tw / 2f, M, tw, 72f);
            GUI.Box(decorTopRect, GUIContent.none, UiKit.Slice(UiKit.Card, 22f, 22));
            GUI.Label(new Rect(decorTopRect.x + 20f, decorTopRect.y, tw - 220f, 72f),
                Lang.T("Disenyo ng tindahan: tap \"Dagdag\", tapos i-drag para ilipat. Bawat 2 dekorasyon = Cozy +1.",
                       "Decorate: tap \"Add\", then drag pieces to move them. Every 2 pieces = Cozy +1."),
                UiKit.Label(19, UiKit.Brown, TextAnchor.MiddleLeft, true));
            var doneR = new Rect(decorTopRect.xMax - 180f, decorTopRect.y + 8f, 166f, 56f);
            if (GUI.Button(doneR, Lang.T("Tapos", "Done"), UiKit.ButtonFor(doneR, UiKit.Green, 24)))
                ExitDecorMode();

            // Bottom toolbar
            float bh = 72f, by = VirtualHeight - M - bh;
            if (sel == null)
            {
                decorToolbarRect = new Rect(w / 2f - 160f, by, 320f, bh);
                if (GUI.Button(decorToolbarRect, "+ " + Lang.T("Dagdag na dekorasyon", "Add decoration"), UiKit.Button(UiKit.Pink, 24)))
                { catalogOpen = true; Sfx.Play("tap"); }
            }
            else
            {
                var def = DecorLibrary.Get(sel.id);
                float bw = 170f, gap = 12f, total = 4 * bw + 3 * gap;
                decorToolbarRect = new Rect(w / 2f - total / 2f, by, total, bh);
                float x = decorToolbarRect.x;
                if (GUI.Button(new Rect(x, by, bw, bh), Lang.T("Ikot", "Rotate"), UiKit.Button(UiKit.Blue, 22))) RotateSelected();
                x += bw + gap;
                if (GUI.Button(new Rect(x, by, bw, bh), Lang.T("Kulay", "Colour"), UiKit.Button(UiKit.Purple, 22))) RecolorSelected();
                x += bw + gap;
                if (selIsNew)
                {
                    if (GUI.Button(new Rect(x, by, bw, bh), Lang.T("Kanselahin", "Cancel"), UiKit.Button(UiKit.Gray, 22)))
                    { Destroy(selGo); sel = null; selGo = null; selIsNew = false; }
                    x += bw + gap;
                    if (sel != null && GUI.Button(new Rect(x, by, bw, bh), Lang.T("Bilhin ", "Buy ") + GameDatabase.Peso(def.price), UiKit.Button(UiKit.Green, 22)))
                        BuySelectedNew();
                }
                else
                {
                    int refund = def.price / 2;
                    if (GUI.Button(new Rect(x, by, bw, bh), Lang.T("Ibenta +", "Sell +") + GameDatabase.Peso(refund), UiKit.Button(UiKit.Orange, 20)))
                    {
                        int idx = Data.decor.IndexOf(sel);
                        Data.money += refund;
                        if (idx >= 0) { Data.decor.RemoveAt(idx); decorObjects.RemoveAt(idx); }
                        Destroy(selGo);
                        sel = null; selGo = null;
                        Sfx.Play("coin");
                    }
                    x += bw + gap;
                    if (sel != null && GUI.Button(new Rect(x, by, bw, bh), "OK", UiKit.Button(UiKit.Green, 24))) { sel = null; selGo = null; }
                }
            }

            if (catalogOpen) DrawDecorCatalog(w);
        }

        void DrawDecorCatalog(float w)
        {
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.5f), 2f, 2));
            float pw = Mathf.Min(980f, w - 40f), ph = 560f;
            decorCatalogRect = new Rect(w / 2f - pw / 2f, VirtualHeight / 2f - ph / 2f, pw, ph);
            if (UiKit.PanelWithHeader(decorCatalogRect, Lang.T("Mga dekorasyon", "Decorations"), Lang.T("Pera: ", "Money: ") + GameDatabase.Peso(Data.money), UiKit.Pink, "store"))
            { catalogOpen = false; return; }
            int cols = 4;
            float gap = 14f, x0 = decorCatalogRect.x + 24f, y0 = decorCatalogRect.y + 104f;
            float cw = (pw - 48f - gap * (cols - 1)) / cols, ch = 132f;
            var nameStyle = UiKit.Label(19, UiKit.Brown, TextAnchor.UpperCenter, true);
            var priceStyle = UiKit.Label(18, UiKit.DarkGreen, TextAnchor.LowerCenter, true);
            for (int i = 0; i < DecorLibrary.Catalog.Count; i++)
            {
                var def = DecorLibrary.Catalog[i];
                var r = new Rect(x0 + (i % cols) * (cw + gap), y0 + (i / cols) * (ch + gap), cw, ch);
                bool afford = Data.money >= def.price;
                GUI.Box(r, GUIContent.none, UiKit.Slice(afford ? UiKit.Card : new Color(0.93f, 0.9f, 0.85f), 18f, 20));
                for (int k = 0; k < def.colors.Length; k++)   // colour choices as little dots
                    GUI.Box(new Rect(r.center.x - def.colors.Length * 13f + k * 26f + 2f, r.y + 46f, 22f, 22f), GUIContent.none, UiKit.Slice(def.colors[k], 11f, 11));
                GUI.Label(new Rect(r.x + 8f, r.y + 10f, r.width - 16f, 30f), def.Name, nameStyle);
                GUI.Label(new Rect(r.x + 8f, r.y + 74f, r.width - 16f, 22f), def.w > 1 ? Lang.T("2 pwesto", "2 spaces") : "", UiKit.Label(15, UiKit.Muted, TextAnchor.UpperCenter));
                GUI.Label(new Rect(r.x + 8f, r.y, r.width - 16f, r.height - 10f), GameDatabase.Peso(def.price), afford ? priceStyle : UiKit.Label(18, UiKit.Red, TextAnchor.LowerCenter, true));
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) StartNewDecor(def);
            }
        }
    }
}
