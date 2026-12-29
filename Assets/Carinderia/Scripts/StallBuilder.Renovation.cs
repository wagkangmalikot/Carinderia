using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Renovation (step 2 toward a restaurant): polished floor tiles over the old checkerboard, wood panelling
    /// in place of the green wainscot, a window on the back wall and a wooden "KAIN NA! KAINAN" signboard
    /// instead of the tarp. The annex gets the same floor and panelling. Everything is laid over the stall
    /// model, so turning it off brings the old look back.
    /// </summary>
    public partial class StallBuilder
    {
        public bool RenovationShown { get; private set; }

        GameObject renovation, annexRenovation, renoBoard;
        // Sign lettering uses the font's GUI shader, which draws on top of everything (no depth test): show it only in
        // the whole-store view, where nothing stands in front of the signs.
        readonly System.Collections.Generic.List<GameObject> signTexts = new System.Collections.Generic.List<GameObject>();
        CameraView? viewShown;
        TextMesh renoSignText;
        public string SignName => renoSignText != null ? renoSignText.text : null;

        static readonly Color RenoFloor = new Color(0.94f, 0.91f, 0.85f);
        static readonly Color RenoTile = new Color(0.83f, 0.77f, 0.67f);
        static readonly Color RenoWood = new Color(0.55f, 0.36f, 0.22f);
        static readonly Color RenoRail = new Color(0.96f, 0.92f, 0.8f);
        static readonly Color RenoBoard = new Color(0.36f, 0.22f, 0.14f);

        // The stall model's floor tiles are a flat plane at y 0.122; spills sit at 0.126 and up.
        const float RenoBaseY = 0.1235f, RenoTileY = 0.125f;

        void BuildRenovation(float floor)
        {
            BuildWarmFloor();   // the plain stall's floor (StallBuilder.Colors.cs); the renovation covers it

            // ---- stall ----
            renovation = new GameObject("Renovation");
            renovation.transform.SetParent(root, false);
            var t = renovation.transform;
            RenoFloorArea(t, -3.85f, 3.85f, -3.95f, 3.82f, 16, 16);
            RenoPanel(t, new Vector3(0f, 0f, 3.8f), new Vector3(7.64f, 0f, 0.03f));     // back wall
            {   // left wall, with a gap for the door into the bodega
                float g0 = KitchenDoorZ - KitchenDoorW / 2f, g1 = KitchenDoorZ + KitchenDoorW / 2f;
                RenoPanel(t, new Vector3(-3.8f, 0f, (-3.8f + g0) / 2f), new Vector3(0.03f, 0f, g0 + 3.8f));
                RenoPanel(t, new Vector3(-3.8f, 0f, (g1 + 3.8f) / 2f), new Vector3(0.03f, 0f, 3.8f - g1));
            }
            // right wall, with a gap for the doorway into the extension (filled until it's built)
            RenoPanel(t, new Vector3(3.8f, 0f, (-3.8f + PassZ0) / 2f), new Vector3(0.03f, 0f, PassZ0 + 3.8f));
            RenoPanel(t, new Vector3(3.8f, 0f, (PassZ1 + 3.8f) / 2f), new Vector3(0.03f, 0f, 3.8f - PassZ1));
            RenoPanel(PassFillGroup(t).transform, new Vector3(3.8f, 0f, (PassZ0 + PassZ1) / 2f), new Vector3(0.03f, 0f, PassZ1 - PassZ0));

            // Window on the back wall, between the menu board and the clock (above the stoves).
            ABox("Window frame", new Vector3(0.15f, 1.95f, 3.83f), new Vector3(1.34f, 0.84f, 0.04f), RenoRail, t);
            ABox("Window glass (ink)", new Vector3(0.15f, 1.95f, 3.805f), new Vector3(1.2f, 0.7f, 0.02f), new Color(0.62f, 0.82f, 0.95f), t);
            ABox("Window bar (ink)", new Vector3(0.15f, 1.95f, 3.795f), new Vector3(0.05f, 0.7f, 0.02f), RenoRail, t);
            ABox("Window bar (ink)", new Vector3(0.15f, 1.95f, 3.795f), new Vector3(1.2f, 0.05f, 0.02f), RenoRail, t);
            ABox("Window sill", new Vector3(0.15f, 1.5f, 3.76f), new Vector3(1.44f, 0.05f, 0.12f), RenoWood, t);

            // Wooden signboard over the front, where the tarp hangs.
            renoBoard = new GameObject("Signboard");
            renoBoard.transform.SetParent(t, false);
            var board = ABox("Signboard", new Vector3(0f, 2.42f, -4.08f), new Vector3(4.8f, 0.72f, 0.08f), RenoBoard, renoBoard.transform);
            ABox("Signboard trim", new Vector3(0f, 2.42f, -4.125f), new Vector3(4.6f, 0.56f, 0.01f), new Color(0.46f, 0.29f, 0.18f), renoBoard.transform);
            renoSignText = SignText(board.transform, 0.07f);
            if (renoSignText != null)
            {
                renoSignText.color = RenoRail;
                renoSignText.transform.localPosition = new Vector3(0f, 0f, -0.9f);
                signTexts.Add(renoSignText.gameObject);
            }
            SetSignName(SaveData.DefaultStoreName);
            renovation.SetActive(false);
            BuildStarterSign();

            // ---- annex (shown when it's built) ----
            if (!HasAnnexSite) return;
            annexRenovation = new GameObject("Annex renovation");
            annexRenovation.transform.SetParent(root, false);
            var a = annexRenovation.transform;
            RenoFloorArea(a, AnnexMinX + 0.05f, AnnexMaxX - 0.15f, AnnexFrontZ + 0.02f, AnnexBackZ - 0.15f, 8, 12);
            float cx = (AnnexMinX + AnnexMaxX) / 2f, cz = (AnnexFrontZ + AnnexBackZ) / 2f;
            RenoPanel(a, new Vector3(cx, 0f, AnnexBackZ - 0.2f), new Vector3(AnnexMaxX - AnnexMinX - 0.25f, 0f, 0.03f));
            RenoPanel(a, new Vector3(AnnexMaxX - 0.2f, 0f, cz), new Vector3(0.03f, 0f, AnnexBackZ - AnnexFrontZ - 0.3f));
            annexRenovation.SetActive(false);
        }

        /// <summary>Light base with a soft checker of larger tiles, laid just over the old floor.</summary>
        void RenoFloorArea(Transform parent, float minX, float maxX, float minZ, float maxZ, int nx, int nz)
        {
            float w = maxX - minX, d = maxZ - minZ;
            ABox("Reno floor (ink)", new Vector3((minX + maxX) / 2f, RenoBaseY, (minZ + maxZ) / 2f), new Vector3(w, 0.002f, d), RenoFloor, parent);
            float tw = w / nx, td = d / nz;
            for (int ix = 0; ix < nx; ix++)
                for (int iz = 0; iz < nz; iz++)
                    if ((ix + iz) % 2 == 0)
                        ABox("Reno tile (ink)", new Vector3(minX + (ix + 0.5f) * tw, RenoTileY, minZ + (iz + 0.5f) * td),
                             new Vector3(tw - 0.02f, 0.001f, td - 0.02f), RenoTile, parent);
        }

        /// <summary>Wood panelling (0.9 m high) with a cream rail on top, in front of a wall's green wainscot.
        /// size.x / size.z give the length along the wall and its thickness.</summary>
        void RenoPanel(Transform parent, Vector3 at, Vector3 size)
        {
            ABox("Wood panel", new Vector3(at.x, 0.57f, at.z), new Vector3(size.x, 0.9f, size.z), RenoWood, parent);
            bool alongX = size.x > size.z;
            Vector3 rail = alongX ? new Vector3(size.x, 0.06f, 0.06f) : new Vector3(0.06f, 0.06f, size.z);
            ABox("Panel rail", new Vector3(at.x, 1.04f, at.z), rail, RenoRail, parent);
        }

        /// <summary>The store name on the signboard. Long names get smaller letters so they still fit the board.</summary>
        // ---- The store's name out front from day 1 (before the renovation's wooden board): a hand-painted plywood
        //      board, which becomes a printed tarp once you buy the Tarp sign. Replaces the model's own tarp.
        GameObject starterSign, starterPlywood, starterTarp;
        TextMesh starterText;
        bool starterIsTarp;

        void BuildStarterSign()
        {
            starterSign = new GameObject("Store sign (starter)");
            starterSign.transform.SetParent(root, false);
            var st = starterSign.transform;
            starterPlywood = new GameObject("Plywood");
            starterPlywood.transform.SetParent(st, false);
            var ply = ABox("Plywood sign", new Vector3(0f, 2.42f, -4.08f), new Vector3(3.4f, 0.56f, 0.05f), new Color(0.93f, 0.86f, 0.7f), starterPlywood.transform);
            ABox("Plywood edge", new Vector3(0f, 2.42f, -4.06f), new Vector3(3.52f, 0.66f, 0.03f), new Color(0.6f, 0.42f, 0.26f), starterPlywood.transform);
            starterTarp = new GameObject("Tarp");
            starterTarp.transform.SetParent(st, false);
            ABox("Tarp sign", new Vector3(0f, 2.42f, -4.08f), new Vector3(4.8f, 0.72f, 0.04f), new Color(0.98f, 0.84f, 0.22f), starterTarp.transform);
            ABox("Tarp stripe (ink)", new Vector3(0f, 2.12f, -4.105f), new Vector3(4.8f, 0.08f, 0.01f), new Color(0.85f, 0.2f, 0.15f), starterTarp.transform);
            starterText = SignText(ply.transform, 0.06f);
            if (starterText != null)
            {
                starterText.color = new Color(0.7f, 0.12f, 0.1f);
                starterText.transform.localPosition = new Vector3(0f, 0f, -1.4f);   // in front of the tarp too
                signTexts.Add(starterText.gameObject);
            }
            starterTarp.SetActive(false);
        }

        /// <summary>Which early sign shows (none once renovated) and its lettering.</summary>
        void ApplyStarterSign(SaveData d)
        {
            if (starterSign == null) return;
            starterIsTarp = d.hasSignage;
            starterSign.SetActive(!RenovationShown && !RestaurantShown);
            starterPlywood.SetActive(true);   // holds the lettering; the tarp hangs right behind it
            var plyR = starterPlywood.GetComponentsInChildren<Renderer>(true);
            foreach (var r in plyR) r.enabled = !starterIsTarp;
            starterTarp.SetActive(starterIsTarp);
            if (starterText != null)
            {
                starterText.text = d.StoreName;
                float scale = (starterIsTarp ? 0.07f : 0.06f) * Mathf.Min(1f, (starterIsTarp ? 15f : 13f) / Mathf.Max(1, d.StoreName.Length));
                Vector3 s = starterText.transform.parent.localScale;
                starterText.transform.localScale = new Vector3(scale / s.x, scale / s.y, scale / s.z);
                foreach (var r in starterText.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
            }
        }

        public void SetSignName(string name)
        {
            if (starterText != null && name != null && GameManager.Instance != null && GameManager.Instance.Data != null) ApplyStarterSign(GameManager.Instance.Data);
            if (renoSignText == null || name == null) return;
            renoSignText.text = name;
            SetRestoSign(name);
            float scale = 0.07f * Mathf.Min(1f, 15f / Mathf.Max(1, name.Length));
            Vector3 s = renoSignText.transform.parent.localScale;
            renoSignText.transform.localScale = new Vector3(scale / s.x, scale / s.y, scale / s.z);
        }

        /// <summary>Called every frame with the camera view: the signboard would block the counter close-up (the
        /// camera looks out under it), and sign lettering only shows in the whole-store view.</summary>
        public void UpdateForView(CameraView v)
        {
            UpdateFloors(v);   // the function room shows only in its own close-up (StallBuilder.Wing.cs)
            if (viewShown == v) return;
            viewShown = v;
            foreach (var g in signTexts) if (g != null) g.SetActive(v == CameraView.Overview);
            bool boardOk = v != CameraView.Counter && v != CameraView.Cashier;
            if (renoBoard != null) renoBoard.SetActive(boardOk && !RestaurantShown);
            if (starterSign != null) starterSign.SetActive(boardOk && !RenovationShown && !RestaurantShown);   // also blocks the counter close-up
            if (restoBoard != null) restoBoard.SetActive(boardOk && RestaurantShown);   // the restaurant's lit board replaces it
            if (restoFront != null) restoFront.SetActive(RestaurantShown && (v == CameraView.Overview || v == CameraView.Storage));   // awning + sign block the close-ups
            if (renoSignText != null) renoSignText.gameObject.SetActive(v == CameraView.Overview && !RestaurantShown);
        }

        void ApplyRenovation(SaveData d)
        {
            SetSignName(d.StoreName);
            RenovationShown = d.renovated && renovation != null;
            if (renovation != null) renovation.SetActive(d.renovated);
            if (annexRenovation != null) annexRenovation.SetActive(d.renovated && d.AnyExtension);
            if (sign != null) sign.SetActive(starterSign == null && d.hasSignage && !RenovationShown);   // our own sign (with the store name) replaces the model's tarp
            ApplyStarterSign(d);
            WarmFurniture(d);
        }
    }
}
