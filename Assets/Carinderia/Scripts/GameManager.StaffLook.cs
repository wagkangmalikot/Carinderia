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
        string previewModelBuilt;
        int lookTab;   // 0 body, 1 hair, 2 face, 3 clothes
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
            lookTab = 0; lookScroll = Vector2.zero;
            settingsOpen = false;
            ActiveModal = Modal.StaffLook;
            ShowPreview(true);
            Sfx.Play("tap");
        }

        static readonly StaffRole[] AllRoles = { StaffRole.Cleaner, StaffRole.Stocker, StaffRole.Cook, StaffRole.Waiter,
                                                 StaffRole.Server, StaffRole.Cashier, StaffRole.HeadCook, StaffRole.Manager,
                                                 StaffRole.Cleaner2, StaffRole.Waiter2, StaffRole.HeadCook2 };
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
                case StaffRole.Manager: return Data.staffManager;
                case StaffRole.Cleaner2: return Data.staffCleaner2;
                case StaffRole.Waiter2: return Data.staffWaiter2;
                case StaffRole.HeadCook2: return Data.staffHeadCook2;
                default: return Data.staffCook;
            }
        }
        static string RoleName(StaffRole r)
        {
            if (StaffRoles.Base(r) != r) return RoleName(StaffRoles.Base(r)) + " 2";
            switch (r)
            {
                case StaffRole.Cleaner: return Lang.T("Tagalinis", "Cleaner");
                case StaffRole.Stocker: return Lang.T("Taga-bodega", "Stocker");
                case StaffRole.Waiter: return Lang.T("Weyter", "Waiter");
                case StaffRole.Server: return Lang.T("Taga-hain", "Server");
                case StaffRole.Cashier: return Lang.T("Kahera", "Cashier");
                case StaffRole.HeadCook: return Lang.T("Kusinero", "Head cook");
                case StaffRole.Manager: return "Manager";
                default: return Lang.T("Tagasaing", "Rice cook");
            }
        }

        public void OpenStaffLook()
        {
            var hired = AllRoles.Where(Hired).ToList();
            if (hired.Count == 0 || CurrentPhase != Phase.Prep) return;
            if (!hired.Contains(lookRole)) lookRole = hired[0];
            lookOwner = lookForNewGame = false;
            lookTab = 0; lookScroll = Vector2.zero;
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
                PendingOwnerLook = d.Copy();
                PendingOwnerLook.role = OwnerActor.LookRole;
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
                camGo.transform.localPosition = new Vector3(0f, 1.08f, -4f);
                camGo.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
                previewCam = camGo.AddComponent<Camera>();
                previewCam.orthographic = true;
                previewCam.orthographicSize = 1.1f;   // room for a chef's hat or spiky hair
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

        string PreviewModelName => lookOwner ? StaffLook.OwnerModel(CurLook().gender) : StaffLook.ModelFor(lookRole);

        void BuildPreviewModel()
        {
            string want = PreviewModelName;
            if (previewModelBuilt == want && previewModel != null) { ApplyLookEverywhere(); return; }
            if (previewModel != null) Destroy(previewModel);
            var holder = new GameObject("Model holder");
            holder.transform.SetParent(previewRoot.transform, false);
            previewModel = holder;
            var m = ModelLibrary.Spawn(want, holder.transform, Vector3.zero, 180f, Vector3.one);
            if (m != null) CharacterAnimator.Attach(m, want);
            previewModelBuilt = want;
            ApplyLookEverywhere();
        }

        /// <summary>The preview sways left and right so you mostly see the face (it used to spin all the way round).</summary>
        void SpinPreview()
        {
            if (ActiveModal != Modal.StaffLook || previewModel == null) return;
            previewModel.transform.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.unscaledTime * 0.7f) * 35f, 0f);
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
            bool staffTabs = !lookForNewGame && CurrentPhase == Phase.Prep && !InMainMenu;
            int tabRows = 1 + (staffTabs ? (AllRoles.Count(Hired) + 1) / 2 : 0);   // "You" shares the first row
            float px = r.x + 24f, py = r.y + 100f, pwid = 300f;
            float ph = Mathf.Min(pwid * 1.25f, r.yMax - 12f - py - tabRows * 52f - 12f);   // shrinks with big text so the tabs stay on the panel
            if (previewTex != null) GUI.DrawTexture(new Rect(px, py, pwid, ph), previewTex, ScaleMode.ScaleToFit);
            float ty = py + ph + 12f;
            int col = 0;   // two columns of tabs: you, then the hired staff (only during prep, and not for a new game)
            float tw0 = (pwid - 8f) / 2f;
            var you = new Rect(px, ty, tw0, 46f);
            if (GUI.Button(you, Lang.T("Ikaw", "You"), UiKit.ButtonFor(you, lookOwner ? UiKit.Orange : UiKit.Gray, 18)) && !lookOwner)
            { lookOwner = true; BuildPreviewModel(); Sfx.Play("tap"); }
            col = 1;
            if (staffTabs)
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

            // right: tabs (Body / Hair / Face / Clothes) so every choice fits, even with big text
            var d = CurLook();
            float ox = px + pwid + 30f, ow = r.xMax - 24f - ox, oy = r.y + 96f;
            string[] tabs = { Lang.T("Katawan", "Body"), Lang.T("Buhok", "Hair"), Lang.T("Mukha", "Face"), Lang.T("Damit", "Clothes") };
            float tgap = 8f, tabW = (ow - tgap * (tabs.Length - 1)) / tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
            {
                var tr = new Rect(ox + i * (tabW + tgap), oy, tabW, 52f);
                if (GUI.Button(tr, tabs[i], UiKit.ButtonFor(tr, lookTab == i ? UiKit.Orange : UiKit.Gray, 20)) && lookTab != i)
                { lookTab = i; lookScroll = Vector2.zero; Sfx.Play("tap"); }
            }

            // the options for that tab; drag up/down if they don't fit (bigger text sizes)
            var view = new Rect(ox, oy + 62f, ow, r.yMax - 96f - (oy + 62f));
            bool scroll = lookContentH > view.height + 1f;
            if (scroll) LookDragScroll(view);
            else lookScroll = Vector2.zero;
            lookScroll = GUI.BeginScrollView(view, lookScroll, new Rect(0f, 0f, ow - (scroll ? 14f : 0f), Mathf.Max(view.height, lookContentH)),
                                             false, false, GUIStyle.none, GUIStyle.none);
            float cw = ow - (scroll ? 14f : 0f), y = 6f;
            bool changed = false, rebuild = false;
            var mr = StaffLook.ModelRole(lookRole);
            bool waiter = !lookOwner && mr == StaffRole.Waiter;   // the waiter's "cap" is a bow tie and the "apron" a vest
            bool bareHead = !lookOwner && (mr == StaffRole.Cleaner || mr == StaffRole.Stocker);   // no cap or headband any more
            switch (lookTab)
            {
                case 0:   // body
                    if (lookOwner)
                    {
                        int g = d.gender;
                        if (ChoiceRow(ref y, 0f, cw, Lang.T("Ikaw ay", "You are"), new[] { "0", "1" },
                                      v => v == "1" ? Lang.T("Babae", "Girl") : Lang.T("Lalaki", "Boy"), d.gender.ToString(), 2, out string gs))
                        {
                            d.gender = gs == "1" ? 1 : 0;
                            // a fresh pick of hair and eyes to suit; everything can still be changed
                            d.hairStyle = StaffLook.DefaultHair(d.gender);
                            if (d.eyes == "lashes" || d.eyes == "happy") d.eyes = d.gender == 1 ? "lashes" : "happy";
                            changed = rebuild = g != d.gender;
                        }
                    }
                    changed |= SwatchRow(ref y, 0f, cw, Lang.T("Balat", "Skin"), StaffLook.Skin, ref d.skin);
                    if (!lookOwner)
                    {   // "Gaya ko": this staff member gets your face (skin, hair colour, eyes)
                        var gr = new Rect(150f, y, Mathf.Min(320f, cw - 150f), 52f);
                        if (GUI.Button(gr, Lang.T("Gaya ko (mukha ko)", "Like me (my face)"), UiKit.ButtonFor(gr, UiKit.Teal, 18)))
                        { CopyFace(OwnerActor.GetLook(Data), d); changed = true; }
                        y += 60f;
                    }
                    break;
                case 1:   // hair
                    if (lookOwner)
                    {
                        string cur = string.IsNullOrEmpty(d.hairStyle) ? StaffLook.DefaultHair(d.gender) : d.hairStyle;
                        if (ChoiceRow(ref y, 0f, cw, Lang.T("Estilo", "Style"), StaffLook.HairStyles, StaffLook.HairName, cur, 4, out string hs))
                        { d.hairStyle = hs; changed = true; }
                    }
                    changed |= SwatchRow(ref y, 0f, cw, Lang.T("Kulay", "Colour"), StaffLook.Hair, ref d.hair);
                    if (lookOwner) changed |= AccRow(ref y, cw, Lang.T("Sa ulo", "On your head"), StaffLook.HeadAccs, d);
                    break;
                case 2:   // face
                {
                    string cur = d.eyes ?? StaffLook.Default(PreviewRole).eyes;
                    if (ChoiceRow(ref y, 0f, cw, Lang.T("Mata", "Eyes"), StaffLook.Eyes, StaffLook.EyeName, cur, 4, out string es))
                    { d.eyes = es; changed = true; }
                    changed |= SwatchRow(ref y, 0f, cw, Lang.T("Kulay ng mata", "Eye colour"), StaffLook.Iris, ref d.iris);
                    if (lookOwner)
                    {
                        if (ChoiceRow(ref y, 0f, cw, Lang.T("Bibig", "Mouth"), StaffLook.Mouths, StaffLook.MouthName,
                                      string.IsNullOrEmpty(d.mouth) ? "smile" : d.mouth, 4, out string ms))
                        { d.mouth = ms; changed = true; }
                        if (ChoiceRow(ref y, 0f, cw, Lang.T("Salamin", "Glasses"), new[] { "no", "yes" },
                                      v => v == "yes" ? Lang.T("Meron", "Yes") : Lang.T("Wala", "No"), d.glasses ? "yes" : "no", 4, out string gl))
                        { d.glasses = gl == "yes"; changed = true; }
                        changed |= AccRow(ref y, cw, Lang.T("Dagdag", "Extras"), StaffLook.FaceAccs, d);
                    }
                    break;
                }
                default:  // clothes
                    if (lookOwner)
                    {   // special outfits (barong, Filipiniana, chef jacket) unlock as the stall grows
                        string of = string.IsNullOrEmpty(d.outfit) ? "none" : d.outfit;
                        if (ChoiceRow(ref y, 0f, cw, Lang.T("Suot", "Outfit"), StaffLook.Outfits, LockedName(StaffLook.OutfitName), of, 4, out string ov)
                            && TryUnlocked(ov))
                        {
                            d.outfit = ov == "none" ? "" : ov;
                            d.noApron = ov == "barong" || ov == "filipiniana";   // dressed up: apron off (can be put back on)
                            changed = true;
                        }
                    }
                    changed |= SwatchRow(ref y, 0f, cw, d.outfit == "filipiniana" ? Lang.T("Kulay ng suot", "Dress colour") : Lang.T("Damit", "Shirt"),
                                         StaffLook.Uniform, ref d.shirt);
                    if (lookOwner)
                    {
                        string hat = string.IsNullOrEmpty(d.hat) ? "none" : d.hat;
                        if (ChoiceRow(ref y, 0f, cw, Lang.T("Sombrero", "Hat"), StaffLook.Hats, LockedName(StaffLook.HatName), hat, 4, out string hv)
                            && TryUnlocked(hv))
                        { d.hat = hv; changed = true; hat = hv; }
                        if (hat != "none")
                            changed |= SwatchRow(ref y, 0f, cw, Lang.T("Kulay nito", "Hat colour"), StaffLook.Uniform, ref d.cap);
                    }
                    else if (!bareHead)
                        changed |= SwatchRow(ref y, 0f, cw, waiter ? Lang.T("Bow tie", "Bow tie") : Lang.T("Sombrero", "Cap"), StaffLook.Uniform, ref d.cap);
                    if (lookOwner && ChoiceRow(ref y, 0f, cw, Lang.T("Apron", "Apron"), new[] { "on", "off" },
                                               v => v == "on" ? Lang.T("Suot", "On") : Lang.T("Wala", "Off"), d.noApron ? "off" : "on", 4, out string ap))
                    { d.noApron = ap == "off"; changed = true; }
                    if (!lookOwner || !d.noApron)
                        changed |= SwatchRow(ref y, 0f, cw, waiter ? Lang.T("Tsaleko", "Vest") : Lang.T("Kulay ng apron", "Apron colour"), StaffLook.Uniform, ref d.apron);
                    if (lookOwner) changed |= AccRow(ref y, cw, Lang.T("Dagdag", "Extras"), StaffLook.BodyAccs, d);
                    break;
            }
            lookContentH = y + 6f;
            GUI.EndScrollView();
            if (scroll)
            {   // a thin bar on the right shows there's more below
                float frac = view.height / lookContentH, max = lookContentH - view.height;
                float bh = Mathf.Max(40f, view.height * frac), by = view.y + (view.height - bh) * (max > 0f ? lookScroll.y / max : 0f);
                GUI.Box(new Rect(view.xMax - 8f, by, 8f, bh), GUIContent.none, UiKit.Slice(new Color(0.55f, 0.4f, 0.28f, 0.6f), 4f, 4));
            }

            float bw = 200f;
            if (GUI.Button(new Rect(ox, r.yMax - 84f, bw, 62f), Lang.T("Ibalik", "Reset"), UiKit.ButtonH(62, UiKit.Gray, 22)))
            {
                var def = lookOwner ? OwnerActor.DefaultLook() : StaffLook.Default(lookRole);
                int keepGender = d.gender;
                d.shirt = def.shirt; d.cap = def.cap; d.apron = def.apron; d.skin = def.skin; d.hair = def.hair; d.iris = def.iris; d.eyes = def.eyes;
                d.mouth = def.mouth; d.hat = def.hat; d.glasses = def.glasses;
                d.outfit = ""; d.accs = ""; d.noApron = false;
                d.gender = keepGender; d.hairStyle = lookOwner ? StaffLook.DefaultHair(keepGender) : null;   // reset keeps boy / girl
                if (lookOwner && keepGender == 1) d.eyes = "lashes";
                changed = true;
            }
            var rnd = new Rect(ox + bw + (ow - 3f * bw) / 2f, r.yMax - 84f, bw, 62f);
            if (ow >= 3f * bw + 20f && GUI.Button(rnd, Lang.T("Bahala na!", "Surprise me!"), UiKit.ButtonH(62, UiKit.Purple, 22)))
            {
                int g = d.gender;
                RandomLook(d, lookOwner);
                d.gender = g;
                changed = true;
            }
            if (GUI.Button(new Rect(r.xMax - 24f - bw, r.yMax - 84f, bw, 62f), lookForNewGame ? Lang.T("Susunod", "Next") : Lang.T("Tapos", "Done"), UiKit.ButtonH(62, UiKit.Green, 24)))
            { CloseStaffLook(); return; }
            if (changed)
            {
                if (rebuild) BuildPreviewModel(); else ApplyLookEverywhere();
                Sfx.Play("tap");
            }
        }

        Vector2 lookScroll;
        float lookContentH;
        bool lookDragging;
        float lookDragDist;

        /// <summary>Finger-drag scrolling for the options list. A real drag cancels the button under the finger.</summary>
        void LookDragScroll(Rect view)
        {
            var e = Event.current;
            if (e.type == EventType.MouseDown && view.Contains(e.mousePosition)) { lookDragging = true; lookDragDist = 0f; }
            else if (e.type == EventType.MouseDrag && lookDragging)
            {
                lookScroll.y = Mathf.Clamp(lookScroll.y - e.delta.y, 0f, Mathf.Max(0f, lookContentH - view.height));
                lookDragDist += Mathf.Abs(e.delta.y);
                if (lookDragDist > 10f) { GUIUtility.hotControl = 0; e.Use(); }
            }
            else if (e.type == EventType.MouseUp) lookDragging = false;
            else if (e.type == EventType.ScrollWheel && view.Contains(e.mousePosition))
            {
                lookScroll.y = Mathf.Clamp(lookScroll.y + e.delta.y * 20f, 0f, Mathf.Max(0f, lookContentH - view.height));
                e.Use();
            }
        }

        /// <summary>Names locked pieces with a little lock note ("Barong (lock)").</summary>
        System.Func<string, string> LockedName(System.Func<string, string> name) =>
            v => LookUnlocked(v) ? name(v) : name(v) + Lang.T(" (sarado)", " (locked)");

        /// <summary>A locked piece can't be picked yet: says how to get it.</summary>
        bool TryUnlocked(string item)
        {
            if (LookUnlocked(item)) return true;
            Sfx.Play("wrong");
            Toast(UnlockHint(item));
            return false;
        }

        /// <summary>Extras you can switch on and off together (any number at once).</summary>
        bool AccRow(ref float y, float width, string label, string[] items, StaffLookData d)
        {
            GUI.Label(new Rect(0f, y, 150f, 48f), label, UiKit.Label(20, UiKit.Brown, TextAnchor.MiddleLeft, true));
            const int perRow = 4;
            float gap = 8f, bwid = (width - 150f - gap * (perRow - 1)) / perRow;
            bool changed = false;
            for (int i = 0; i < items.Length; i++)
            {
                var br = new Rect(150f + (i % perRow) * (bwid + gap), y + (i / perRow) * 54f, bwid, 48f);
                bool on = d.HasAcc(items[i]);
                if (GUI.Button(br, StaffLook.AccName(items[i]), UiKit.ButtonFor(br, on ? UiKit.Teal : UiKit.Gray, 17)))
                { d.SetAcc(items[i], !on); changed = true; }
            }
            y += ((items.Length + perRow - 1) / perRow) * 54f + 8f;
            return changed;
        }

        /// <summary>A row of named buttons (label on the left, perRow buttons per line). True when a new one is picked.</summary>
        bool ChoiceRow(ref float y, float x, float width, string label, string[] options, System.Func<string, string> name,
                       string current, int perRow, out string picked)
        {
            picked = current;
            GUI.Label(new Rect(x, y, 150f, 48f), label, UiKit.Label(20, UiKit.Brown, TextAnchor.MiddleLeft, true));
            float bx = x + 150f, gap = 8f, bwid = (width - 150f - gap * (perRow - 1)) / perRow;
            bool changed = false;
            for (int i = 0; i < options.Length; i++)
            {
                var br = new Rect(bx + (i % perRow) * (bwid + gap), y + (i / perRow) * 54f, bwid, 48f);
                bool on = options[i] == current;
                if (GUI.Button(br, name(options[i]), UiKit.ButtonFor(br, on ? UiKit.Purple : UiKit.Gray, 17)) && !on)
                { picked = options[i]; changed = true; }
            }
            y += ((options.Length + perRow - 1) / perRow) * 54f + 8f;
            return changed;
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
