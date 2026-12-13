using System.Linq;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// "Customize staff" (Prep, from Upgrades): pick a hired staff member and change their shirt, cap and apron
    /// colours, skin, hair, eye colour and eye style. A turning 3D preview shows the result; the real staff in the
    /// stall change too. Free: it's just for looks.
    /// </summary>
    public partial class GameManager
    {
        StaffRole lookRole;
        GameObject previewRoot, previewModel;
        Camera previewCam;
        RenderTexture previewTex;
        StaffRole previewRoleBuilt = (StaffRole)(-1);
        bool previewOwnerBuilt;
        // "Itsura mo": the same screen dresses your own avatar (OwnerActor), from Settings or when starting a new game
        bool lookOwner, lookForNewGame;
        public static StaffLookData PendingOwnerLook;   // picked before a new game's save exists (applied in LoadGame)

        StaffLookData CurLook() => lookOwner ? OwnerActor.GetLook(Data) : StaffLook.Get(Data, lookRole);
        StaffRole PreviewRole => lookOwner ? StaffRole.Cook : lookRole;

        /// <summary>Dress your avatar. newGame: part of starting a new game (Done starts it).</summary>
        public void OpenOwnerLook(bool newGame = false)
        {
            lookOwner = true;
            lookForNewGame = newGame;
            settingsOpen = false;
            ActiveModal = Modal.StaffLook;
            ShowPreview(true);
            Sfx.Play("tap");
        }

        static readonly StaffRole[] AllRoles = { StaffRole.Cleaner, StaffRole.Stocker, StaffRole.Cook, StaffRole.Waiter,
                                                 StaffRole.Server, StaffRole.Cashier, StaffRole.HeadCook };
        bool Hired(StaffRole r)
        {
            switch (r)
            {
                case StaffRole.Cleaner: return Data.staffCleaner;
                case StaffRole.Stocker: return Data.staffStocker;
                case StaffRole.Waiter: return Data.staffWaiter;
                case StaffRole.Server: return Data.staffServer;
                case StaffRole.Cashier: return Data.staffCashier;
                case StaffRole.HeadCook: return Data.staffHeadCook;
                default: return Data.staffCook;
            }
        }
        static string RoleName(StaffRole r)
        {
            switch (r)
            {
                case StaffRole.Cleaner: return Lang.T("Tagalinis", "Cleaner");
                case StaffRole.Stocker: return Lang.T("Taga-bodega", "Stocker");
                case StaffRole.Waiter: return Lang.T("Weyter", "Waiter");
                case StaffRole.Server: return Lang.T("Taga-hain", "Server");
                case StaffRole.Cashier: return Lang.T("Kahera", "Cashier");
                case StaffRole.HeadCook: return Lang.T("Kusinero", "Head cook");
                default: return Lang.T("Tagasaing", "Rice cook");
            }
        }

        public void OpenStaffLook()
        {
            var hired = AllRoles.Where(Hired).ToList();
            if (hired.Count == 0 || CurrentPhase != Phase.Prep) return;
            if (!hired.Contains(lookRole)) lookRole = hired[0];
            lookOwner = lookForNewGame = false;
            ActiveModal = Modal.StaffLook;
            ShowPreview(true);
            Sfx.Play("tap");
        }

        void CloseStaffLook()
        {
            ShowPreview(false);
            ActiveModal = Modal.None;
            if (lookForNewGame)
            {   // the old save is about to be wiped: carry the look over to the new one
                var d = OwnerActor.GetLook(Data);
                PendingOwnerLook = new StaffLookData { role = OwnerActor.LookRole, shirt = d.shirt, cap = d.cap, apron = d.apron, skin = d.skin, hair = d.hair, iris = d.iris, eyes = d.eyes };
                lookForNewGame = false;
                lookOwner = false;
                menuNewStep = 3;   // last: your name, for the sign out front (GameManager.MainMenu.cs)
                return;
            }
            lookOwner = false;
            SaveGame();
        }

        // ---------------------------------------------------------------- 3D preview (off to the side of the world)
        void ShowPreview(bool on)
        {
            if (!on) { if (previewRoot != null) previewRoot.SetActive(false); return; }
            if (previewRoot == null)
            {
                previewRoot = new GameObject("Staff preview");
                previewRoot.transform.position = new Vector3(0f, -60f, 0f);
                var camGo = new GameObject("Preview camera");
                camGo.transform.SetParent(previewRoot.transform, false);
                camGo.transform.localPosition = new Vector3(0f, 1.0f, -4f);
                camGo.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
                previewCam = camGo.AddComponent<Camera>();
                previewCam.orthographic = true;
                previewCam.orthographicSize = 0.95f;
                previewCam.clearFlags = CameraClearFlags.SolidColor;
                previewCam.backgroundColor = new Color(1f, 0.96f, 0.88f);
                previewCam.nearClipPlane = 0.1f;
                previewCam.farClipPlane = 12f;
                previewTex = new RenderTexture(512, 640, 16) { antiAliasing = 2 };
                previewCam.targetTexture = previewTex;
            }
            previewRoot.SetActive(true);
            BuildPreviewModel();
        }

        void BuildPreviewModel()
        {
            if (previewRoleBuilt == lookRole && previewOwnerBuilt == lookOwner && previewModel != null) { ApplyLookEverywhere(); return; }
            if (previewModel != null) Destroy(previewModel);
            var holder = new GameObject("Model holder");
            holder.transform.SetParent(previewRoot.transform, false);
            previewModel = holder;
            var m = ModelLibrary.Spawn(StaffLook.ModelFor(PreviewRole), holder.transform, Vector3.zero, 180f, Vector3.one);
            if (m != null) CharacterAnimator.Attach(m, StaffLook.ModelFor(PreviewRole));
            previewRoleBuilt = lookRole;
            previewOwnerBuilt = lookOwner;
            ApplyLookEverywhere();
        }

        void ApplyLookEverywhere()
        {
            var d = CurLook();
            if (previewModel != null && previewModel.transform.childCount > 0)
                StaffLook.Apply(previewModel.transform.GetChild(0).gameObject, PreviewRole, d);
            if (lookOwner) { if (Builder != null && Builder.Owner != null) Builder.Owner.ApplyLook(d); }
            else Builder.ApplyStaffLook(lookRole, d);
        }

        // ---------------------------------------------------------------- UI
        void DrawStaffLookModal(float w)
        {
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.55f), 2f, 2));
            float pw = Mathf.Min(1100f, w - 30f);
            var r = new Rect(w / 2f - pw / 2f, 16f, pw, VirtualHeight - 32f);
            if (UiKit.PanelWithHeader(r, lookOwner ? Lang.T("Itsura mo", "Your look") : Lang.T("Itsura ng staff", "Customize staff"),
                                      lookOwner ? Lang.T("Ikaw ang nagluluto at nagbabantay sa tindahan", "You cook and run the stall") : Lang.T("Libre - para sa porma lang", "Free - just for looks"),
                                      UiKit.Teal, "staff"))
            {
                if (lookForNewGame)
                {   // X while starting a new game: back to picking the mode
                    ShowPreview(false);
                    ActiveModal = Modal.None;
                    lookForNewGame = lookOwner = false;
                    menuNewStep = 2;
                    return;
                }
                CloseStaffLook(); return;
            }

            // left: preview + staff tabs
            float px = r.x + 24f, py = r.y + 100f, pwid = 300f, ph = pwid * 1.25f;
            if (previewTex != null) GUI.DrawTexture(new Rect(px, py, pwid, ph), previewTex, ScaleMode.ScaleToFit);
            float ty = py + ph + 12f;
            int col = 0;   // two columns of tabs: you, then the hired staff (only during prep, and not for a new game)
            float tw0 = (pwid - 8f) / 2f;
            var you = new Rect(px, ty, tw0, 46f);
            if (GUI.Button(you, Lang.T("Ikaw", "You"), UiKit.ButtonFor(you, lookOwner ? UiKit.Orange : UiKit.Gray, 18)) && !lookOwner)
            { lookOwner = true; BuildPreviewModel(); Sfx.Play("tap"); }
            col = 1;
            if (!lookForNewGame && CurrentPhase == Phase.Prep && !InMainMenu)
                foreach (var role in AllRoles)
                {
                    if (!Hired(role)) continue;
                    bool on = !lookOwner && role == lookRole;
                    float tw = (pwid - 8f) / 2f;
                    var rr = new Rect(px + col * (tw + 8f), ty, tw, 46f);
                    if (GUI.Button(rr, RoleName(role), UiKit.ButtonFor(rr, on ? UiKit.Teal : UiKit.Gray, 18)) && !on)
                    { lookOwner = false; lookRole = role; BuildPreviewModel(); Sfx.Play("tap"); }
                    if (++col == 2) { col = 0; ty += 52f; }
                }

            // right: options
            var d = CurLook();
            float ox = px + pwid + 30f, ow = r.xMax - 24f - ox, oy = r.y + 100f;
            bool changed = false;
            changed |= SwatchRow(ref oy, ox, ow, Lang.T("Damit", "Shirt"), StaffLook.Uniform, ref d.shirt);
            bool waiter = !lookOwner && StaffLook.ModelRole(lookRole) == StaffRole.Waiter;   // the waiter's "cap" is a bow tie and the "apron" a vest
            var mr = StaffLook.ModelRole(lookRole);
            bool bareHead = !lookOwner && (mr == StaffRole.Cleaner || mr == StaffRole.Stocker);   // no cap or headband any more
            if (!bareHead)
                changed |= SwatchRow(ref oy, ox, ow, waiter ? Lang.T("Bow tie", "Bow tie") : Lang.T("Sombrero", "Cap"), StaffLook.Uniform, ref d.cap);
            changed |= SwatchRow(ref oy, ox, ow, waiter ? Lang.T("Tsaleko", "Vest") : Lang.T("Apron", "Apron"), StaffLook.Uniform, ref d.apron);
            changed |= SwatchRow(ref oy, ox, ow, Lang.T("Balat", "Skin"), StaffLook.Skin, ref d.skin);
            changed |= SwatchRow(ref oy, ox, ow, Lang.T("Buhok", "Hair"), StaffLook.Hair, ref d.hair);
            changed |= SwatchRow(ref oy, ox, ow, Lang.T("Kulay ng mata", "Eye colour"), StaffLook.Iris, ref d.iris);

            GUI.Label(new Rect(ox, oy, ow, 30f), Lang.T("Mata", "Eyes"), UiKit.Label(20, UiKit.Brown, TextAnchor.MiddleLeft, true));
            oy += 34f;
            const int perRow = 6;   // 12 eye styles: two rows of six
            float ew = (ow - (perRow - 1) * 8f) / perRow;
            for (int i = 0; i < StaffLook.Eyes.Length; i++)
            {
                string e = StaffLook.Eyes[i];
                bool on = (d.eyes ?? StaffLook.Default(PreviewRole).eyes) == e;
                var er = new Rect(ox + (i % perRow) * (ew + 8f), oy + (i / perRow) * 54f, ew, 48f);
                if (GUI.Button(er, StaffLook.EyeName(e), UiKit.ButtonFor(er, on ? UiKit.Purple : UiKit.Gray, 17)) && !on)
                { d.eyes = e; changed = true; }
            }
            oy += ((StaffLook.Eyes.Length + perRow - 1) / perRow) * 54f + 6f;

            float bw = 200f;
            if (GUI.Button(new Rect(ox, r.yMax - 84f, bw, 62f), Lang.T("Ibalik", "Reset"), UiKit.ButtonH(62, UiKit.Gray, 22)))
            {
                var def = lookOwner ? OwnerActor.DefaultLook() : StaffLook.Default(lookRole);
                d.shirt = def.shirt; d.cap = def.cap; d.apron = def.apron; d.skin = def.skin; d.hair = def.hair; d.iris = def.iris; d.eyes = def.eyes;
                changed = true;
            }
            if (GUI.Button(new Rect(r.xMax - 24f - bw, r.yMax - 84f, bw, 62f), lookForNewGame ? Lang.T("Susunod", "Next") : Lang.T("Tapos", "Done"), UiKit.ButtonH(62, UiKit.Green, 24)))
            { CloseStaffLook(); return; }
            if (changed) { ApplyLookEverywhere(); Sfx.Play("tap"); }
        }

        bool SwatchRow(ref float y, float x, float width, string label, Color[] colors, ref int value)
        {
            GUI.Label(new Rect(x, y, 150f, 46f), label, UiKit.Label(20, UiKit.Brown, TextAnchor.MiddleLeft, true));
            float sx = x + 150f, size = 34f, gap = 6f;
            int perRow = Mathf.Max(1, Mathf.FloorToInt((width - 150f + gap) / (size + gap)));
            bool changed = false;
            for (int i = 0; i < colors.Length; i++)
            {
                var cr = new Rect(sx + (i % perRow) * (size + gap), y + 3f + (i / perRow) * (size + gap), size, size);
                bool on = value == i;
                if (on) GUI.Box(new Rect(cr.x - 4f, cr.y - 4f, cr.width + 8f, cr.height + 8f), GUIContent.none, UiKit.Slice(UiKit.Brown, 21f, 21));
                GUI.Box(cr, GUIContent.none, UiKit.Slice(colors[i], 17f, 17));
                if (GUI.Button(cr, GUIContent.none, GUIStyle.none) && !on) { value = i; changed = true; }
            }
            int rows = (colors.Length + perRow - 1) / perRow;
            y += Mathf.Max(46f, rows * (size + gap)) + 4f;
            return changed;
        }
    }
}
