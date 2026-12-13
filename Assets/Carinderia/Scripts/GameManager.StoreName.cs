using System.Text;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Store name on the renovation signboard. The player types any name (up to 20 letters); it is saved and
    /// drawn on the wooden board out front. Opened from the "Signboard" row in Upgrades once renovated.
    /// On phones and tablets the system keyboard is used; in the editor / desktop a normal text field.
    /// </summary>
    public partial class GameManager
    {
        public const int StoreNameMax = 20;
        static readonly string[] StoreNamePresets = { "KAINAN NI INAY", "LUTONG BAHAY", "KAINAN SA KANTO" };
        const string StoreNameAllowed = " !'.&-,";

        Modal storeNameReturn;
        string storeNameDraft = "";
        TouchScreenKeyboard storeNameKeyboard;
        GUIStyle storeNameField;

        /// <summary>Upper case, letters/digits/spaces and a little punctuation, single spaces, at most 20 characters.</summary>
        public static string SanitizeStoreName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            var sb = new StringBuilder();
            foreach (char ch in raw.ToUpperInvariant())
            {
                if (!char.IsLetterOrDigit(ch) && StoreNameAllowed.IndexOf(ch) < 0) continue;
                if (ch == ' ' && (sb.Length == 0 || sb[sb.Length - 1] == ' ')) continue;
                sb.Append(ch);
            }
            string s = sb.ToString().Trim();
            return s.Length > StoreNameMax ? s.Substring(0, StoreNameMax).TrimEnd() : s;
        }

        /// <summary>The sign a new player gets: "KAINAN NI ALFIE" (just the name if that's too long for the board).</summary>
        public static string StoreNameFor(string playerName)
        {
            string n = SanitizeStoreName(playerName);
            if (n.Length == 0) return "";
            string full = "KAINAN NI " + n;
            return full.Length <= StoreNameMax ? full : n;
        }

        /// <summary>Saves a new store name (empty = back to the default) and repaints the signboard.</summary>
        public void SetStoreName(string raw)
        {
            string s = SanitizeStoreName(raw);
            Data.storeName = s == SaveData.DefaultStoreName ? "" : s;
            Builder.SetSignName(Data.StoreName);
            SaveGame();
        }

        void OpenStoreName()
        {
            storeNameReturn = ActiveModal;
            storeNameDraft = Data.StoreName;
            storeNameKeyboard = null;
            ActiveModal = Modal.StoreName;
            Sfx.Play("tap");
        }

        public void Test_OpenStoreName() => OpenStoreName();

        void CloseStoreName()
        {
            if (storeNameKeyboard != null) storeNameKeyboard.active = false;
            storeNameKeyboard = null;
            ActiveModal = storeNameReturn == Modal.StoreName ? Modal.None : storeNameReturn;
        }

        static bool UseSystemKeyboard => TouchScreenKeyboard.isSupported && Application.isMobilePlatform;

        void DrawStoreNameModal(float w)
        {
            // keep the draft in step with the phone keyboard
            if (storeNameKeyboard != null)
            {
                if (storeNameKeyboard.status == TouchScreenKeyboard.Status.Canceled || storeNameKeyboard.status == TouchScreenKeyboard.Status.LostFocus)
                    storeNameKeyboard = null;
                else
                {
                    storeNameDraft = storeNameKeyboard.text ?? "";
                    if (storeNameKeyboard.status == TouchScreenKeyboard.Status.Done) storeNameKeyboard = null;
                }
            }

            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.55f), 2f, 2));
            float pw = Mathf.Min(900f, w - 40f), ph = 470f;
            var r = new Rect(w / 2f - pw / 2f, VirtualHeight / 2f - ph / 2f, pw, ph);
            if (UiKit.PanelWithHeader(r, Lang.T("Pangalan ng tindahan", "Store name"),
                                      Lang.T("Nakasulat sa karatula sa harap", "Shown on the signboard out front"), UiKit.Orange, "store"))
            { CloseStoreName(); return; }

            float x = r.x + 32f, cw = pw - 64f, y = r.y + 104f;
            string shown = SanitizeStoreName(storeNameDraft);

            // the signboard, as it will look
            var board = new Rect(x + cw * 0.1f, y, cw * 0.8f, 84f);
            GUI.Box(board, GUIContent.none, UiKit.Slice(new Color(0.36f, 0.22f, 0.14f), 14f, 14, new Color(0.46f, 0.29f, 0.18f), 4f));
            GUI.Label(board, shown.Length > 0 ? shown : SaveData.DefaultStoreName,
                      UiKit.Label(shown.Length > 15 ? 28 : 34, new Color(0.96f, 0.92f, 0.8f), TextAnchor.MiddleCenter, true));
            y += 100f;

            // the name itself
            var field = new Rect(x, y, cw, 66f);
            if (UseSystemKeyboard)
            {
                if (GUI.Button(field, storeNameDraft.Length > 0 ? storeNameDraft : Lang.T("Tap para mag-type", "Tap to type"), FieldStyle()))
                    storeNameKeyboard = TouchScreenKeyboard.Open(storeNameDraft, TouchScreenKeyboardType.Default, false, false, false, false,
                                                                 Lang.T("Pangalan ng tindahan", "Store name"), StoreNameMax);
            }
            else
            {
                GUI.SetNextControlName("storeName");
                storeNameDraft = GUI.TextField(field, storeNameDraft, StoreNameMax, FieldStyle());
            }
            GUI.Label(new Rect(x, y + 68f, cw, 28f), Lang.T("Hanggang " + StoreNameMax + " letra", "Up to " + StoreNameMax + " letters"),
                      UiKit.Label(17, UiKit.Muted, TextAnchor.MiddleRight));
            y += 100f;

            // quick picks
            float gap = 10f, chipW = (cw - gap * (StoreNamePresets.Length - 1)) / StoreNamePresets.Length;
            for (int i = 0; i < StoreNamePresets.Length; i++)
            {
                var cr = new Rect(x + i * (chipW + gap), y, chipW, 52f);
                if (GUI.Button(cr, StoreNamePresets[i], UiKit.ButtonFor(cr, UiKit.Yellow, 17))) { storeNameDraft = StoreNamePresets[i]; Sfx.Play("tap"); }
            }
            y += 70f;

            // actions
            float bw = (cw - 2 * gap) / 3f;
            var resetR = new Rect(x, y, bw, 66f);
            var cancelR = new Rect(x + bw + gap, y, bw, 66f);
            var saveR = new Rect(x + 2 * (bw + gap), y, bw, 66f);
            if (GUI.Button(resetR, Lang.T("Orihinal", "Default"), UiKit.ButtonFor(resetR, UiKit.Blue, 22))) storeNameDraft = SaveData.DefaultStoreName;
            if (GUI.Button(cancelR, Lang.T("Kanselahin", "Cancel"), UiKit.ButtonFor(cancelR, UiKit.Gray, 22))) { CloseStoreName(); return; }
            if (GUI.Button(saveR, Lang.T("I-save", "Save"), UiKit.ButtonFor(saveR, UiKit.Green, 22)))
            {
                SetStoreName(shown);
                Sfx.Play("unlock");
                Toast(Lang.T("Bagong karatula: " + Data.StoreName, "New signboard: " + Data.StoreName));
                CloseStoreName();
            }
        }

        GUIStyle FieldStyle()
        {
            if (storeNameField == null)
            {
                storeNameField = new GUIStyle(GUI.skin.textField)
                {
                    font = UiKit.Bold, fontSize = 30, alignment = TextAnchor.MiddleCenter,
                    padding = new RectOffset(16, 16, 8, 8),
                };
                var bg = UiKit.Slice(UiKit.Card, 16f, 16, UiKit.CardEdge, 3f).normal.background;
                storeNameField.normal.background = storeNameField.focused.background = storeNameField.hover.background =
                    storeNameField.active.background = bg;
                storeNameField.border = new RectOffset(16, 16, 16, 16);
                storeNameField.normal.textColor = storeNameField.focused.textColor = storeNameField.hover.textColor =
                    storeNameField.active.textColor = UiKit.Brown;
            }
            return storeNameField;
        }

        /// <summary>Row under the renovation in Upgrades: the current name and a Rename button.</summary>
        float StoreNameRow(float x, float y, float lw)
        {
            UiKit.RowCard(new Rect(x, y, lw, 64f));
            GUI.Label(new Rect(x + 16, y + 4, lw - 280, 52), Lang.T("Karatula: ", "Signboard: ") + Data.StoreName,
                      UiKit.Label(21, UiKit.Brown, TextAnchor.MiddleLeft));
            var br = new Rect(x + lw - 240, y + 2, 232, 60);
            if (GUI.Button(br, Lang.T("Palitan ang pangalan", "Rename store"), UiKit.ButtonH(60, UiKit.Orange, 20))) OpenStoreName();
            return y + 72f;
        }
    }
}
