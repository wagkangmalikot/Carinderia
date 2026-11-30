using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Text size. The whole UI is drawn on a virtual canvas VirtualHeight units tall and scaled to the screen, so a
    /// shorter canvas makes every button, panel and letter bigger. Phones get "Big" automatically; Settings has
    /// Normal / Big / Bigger. The HUD keeps its place (it scales with K); panels and text grow.
    /// </summary>
    public partial class GameManager
    {
        public enum UiSize { Auto = -1, Normal = 0, Big = 1, Bigger = 2 }
        static readonly float[] SizeHeights = { 720f, 630f, 560f };
        const string UiSizePref = "ui_size";

        public static UiSize UiSizeSetting
        {
            get => (UiSize)PlayerPrefs.GetInt(UiSizePref, (int)UiSize.Auto);
            set { PlayerPrefs.SetInt(UiSizePref, (int)value); PlayerPrefs.Save(); ApplyUiSize(); }
        }

        /// <summary>A phone (not a tablet or a computer): small screen held sideways.</summary>
        public static bool IsPhone
        {
            get
            {
                if (!Application.isMobilePlatform) return false;
                float shortSide = Mathf.Min(Screen.width, Screen.height), longSide = Mathf.Max(Screen.width, Screen.height);
                if (shortSide < 1f) return false;
                if (Screen.dpi > 0f && shortSide / Screen.dpi < 3.6f) return true;
                return longSide / shortSide >= 1.7f;      // phones are long and thin; iPads are about 4:3
            }
        }

        /// <summary>The size actually used right now (Auto resolved).</summary>
        public static UiSize EffectiveUiSize
        {
            get
            {
                var s = UiSizeSetting;
                if (s == UiSize.Auto) return IsPhone ? UiSize.Big : UiSize.Normal;
                return s;
            }
        }

        public static void ApplyUiSize() => VirtualHeight = SizeHeights[Mathf.Clamp((int)EffectiveUiSize, 0, SizeHeights.Length - 1)];

        public static string UiSizeLabel(UiSize s)
        {
            switch (s)
            {
                case UiSize.Normal: return Lang.T("Normal", "Normal");
                case UiSize.Big: return Lang.T("Malaki", "Big");
                case UiSize.Bigger: return Lang.T("Mas malaki", "Bigger");
                default: return Lang.T("Auto", "Auto") + " (" + UiSizeLabel(EffectiveUiSize) + ")";
            }
        }

        /// <summary>Settings button: Auto → Normal → Big → Bigger → Auto.</summary>
        public static void CycleUiSize()
        {
            var s = UiSizeSetting;
            UiSizeSetting = s == UiSize.Bigger ? UiSize.Auto : (UiSize)((int)s + 1);
        }

        /// <summary>
        /// Fixed-height panels (mini-game, payment, recipe picker...) were laid out for the 720 canvas. On a shorter
        /// canvas, shrink just that panel around the screen centre so it still fits; buttons keep working because
        /// IMGUI maps taps through GUI.matrix. Returns the matrix to restore with EndFit.
        /// </summary>
        public static Matrix4x4 BeginFit(float w, float panelHeight)
        {
            var old = GUI.matrix;
            float room = VirtualHeight - 16f;
            if (panelHeight <= room) return old;
            float f = room / panelHeight;
            var c = new Vector3(w / 2f, VirtualHeight / 2f, 0f);
            GUI.matrix = old * Matrix4x4.TRS(c, Quaternion.identity, new Vector3(f, f, 1f)) * Matrix4x4.TRS(-c, Quaternion.identity, Vector3.one);
            return old;
        }

        public static void EndFit(Matrix4x4 old) => GUI.matrix = old;
    }
}
