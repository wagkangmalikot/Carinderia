using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Typing names without the phone's keyboard: an on-screen ABC keypad drawn in the game (works on every phone,
    /// in the browser build and in the editor). The phone keyboard can still be used by tapping the text box;
    /// <see cref="PollKeyboard"/> keeps whatever was typed there, however the keyboard was closed.
    /// </summary>
    public partial class GameManager
    {
        static readonly string[] KeypadRows = { "QWERTYUIOP", "ASDFGHJKLÑ", "ZXCVBNM" };

        /// <summary>Draws the keypad in area and returns the text after this frame's taps.</summary>
        static string Keypad(Rect area, string text, int max)
        {
            text = text ?? "";
            const float gap = 6f;
            float kh = (area.height - gap * 3f) / 4f;
            float kw = (area.width - gap * 9f) / 10f;
            for (int row = 0; row < KeypadRows.Length; row++)
            {
                string keys = KeypadRows[row];
                float rowW = keys.Length * kw + (keys.Length - 1) * gap;
                if (row == 2) rowW += gap + kw * 2f;                    // room for the delete key
                float x = area.x + (area.width - rowW) / 2f, y = area.y + row * (kh + gap);
                for (int i = 0; i < keys.Length; i++)
                {
                    var kr = new Rect(x + i * (kw + gap), y, kw, kh);
                    if (GUI.Button(kr, keys[i].ToString(), UiKit.ButtonFor(kr, UiKit.Card, 22)) && text.Length < max)
                    { text += keys[i]; Sfx.Play("tap"); }
                }
                if (row == 2)
                {
                    var del = new Rect(x + keys.Length * (kw + gap), y, kw * 2f, kh);
                    if (GUI.Button(del, Lang.T("Bura", "Delete"), UiKit.ButtonFor(del, UiKit.Red, 18)) && text.Length > 0)
                    { text = text.Substring(0, text.Length - 1); Sfx.Play("tap"); }
                }
            }
            float by = area.y + 3f * (kh + gap);
            var space = new Rect(area.x + area.width * 0.2f, by, area.width * 0.6f, kh);
            if (GUI.Button(space, Lang.T("puwang", "space"), UiKit.ButtonFor(space, UiKit.Card, 18)) && text.Length > 0 && text.Length < max && !text.EndsWith(" "))
            { text += " "; Sfx.Play("tap"); }
            var clear = new Rect(space.xMax + gap, by, area.xMax - space.xMax - gap, kh);
            if (GUI.Button(clear, Lang.T("Burahin lahat", "Clear"), UiKit.ButtonFor(clear, UiKit.Gray, 16)) && text.Length > 0)
            { text = ""; Sfx.Play("tap"); }
            return text;
        }

        /// <summary>Copies what was typed on the phone keyboard into draft. Unlike before, the text is kept when the
        /// keyboard is closed by tapping outside it or with the back button (Android reports those as LostFocus /
        /// Canceled, and the name used to be thrown away).</summary>
        static string PollKeyboard(ref TouchScreenKeyboard kb, string draft)
        {
            if (kb == null) return draft;
            string t = kb.text;
            if (t != null) draft = t;
            if (kb.status != TouchScreenKeyboard.Status.Visible) kb = null;
            return draft;
        }

        static void CloseKeyboard(ref TouchScreenKeyboard kb)
        {
            if (kb != null) kb.active = false;
            kb = null;
        }
    }
}
