using System.Runtime.InteropServices;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// "I-share": a QR code of the game's link (scan it with a phone camera to play) plus buttons to share or copy
    /// the link. In the browser, Share opens the phone's share sheet (Messenger, Facebook, Viber...) through
    /// Plugins/WebGL/KainNaShare.jslib; elsewhere it copies the link. From the main menu and the phone.
    /// </summary>
    public partial class GameManager
    {
        public const string ShareUrl = "https://wagkangmalikot.github.io/Carinderia/";

        /// <summary>Send feedback (formsubmit.co) and Share (a web link) exist only in the browser version. The phone
        /// apps (Google Play, App Store) are listed for kids too, so nothing there sends data off the phone or links
        /// out of the game.</summary>
#if (UNITY_ANDROID || UNITY_IOS)
        public const bool OnlineFeatures = false;
#else
        public const bool OnlineFeatures = true;
#endif
        static string ShareText => Lang.T("Laro tayo ng Kain Na! - patakbuhin ang sarili mong karinderya:", "Play Kain Na! - run your own carinderia:");

        bool menuShare;
        string shareMsg = "";
        static Texture2D shareQr;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int KainNaShare(string url, string text);
        [DllImport("__Internal")] static extern int KainNaCopy(string url);
#else
        static int KainNaShare(string url, string text) { GUIUtility.systemCopyBuffer = url; return 2; }
        static int KainNaCopy(string url) { GUIUtility.systemCopyBuffer = url; return 1; }
#endif

        public void OpenShare()
        {
            if (!OnlineFeatures) return;
            shareMsg = "";
            if (InMainMenu) menuShare = true;
            else if (ActiveModal == Modal.None || ActiveModal == Modal.Phone) ActiveModal = Modal.Share;
            Sfx.Play("tap");
        }

        void CloseShare()
        {
            menuShare = false;
            if (ActiveModal == Modal.Share) ActiveModal = Modal.None;
        }

        public void ShareLink()
        {
            int r = KainNaShare(ShareUrl, ShareText);
            shareMsg = r == 1 ? "" : r == 2 ? Lang.T("Nakopya ang link! I-paste sa Messenger o Facebook.", "Link copied! Paste it in Messenger or Facebook.")
                                            : Lang.T("I-scan na lang ang QR code.", "Just scan the QR code.");
            Sfx.Play("coin", 0.6f);
        }

        public void CopyShareLink()
        {
            shareMsg = KainNaCopy(ShareUrl) == 1 ? Lang.T("Nakopya ang link!", "Link copied!") : Lang.T("Hindi makopya - i-scan ang QR code.", "Couldn't copy - scan the QR code.");
            Sfx.Play("tap");
        }

        void DrawShare(float w)
        {
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.55f), 2f, 2));
            float pw = Mathf.Min(720f, w - 40f), ph = Mathf.Min(760f, VirtualHeight - 30f);
            Rect r = new Rect(w / 2f - pw / 2f, VirtualHeight / 2f - ph / 2f, pw, ph);
            if (UiKit.PanelWithHeader(r, Lang.T("I-share ang Kain Na!", "Share Kain Na!"), Lang.T("I-scan gamit ang camera ng phone", "Scan with a phone camera"), UiKit.Green, "star"))
            { CloseShare(); return; }
            if (shareQr == null) shareQr = Resources.Load<Texture2D>("CarinderiaUI/share_qr");
            float x = r.x + 30f, lw = pw - 60f, y = r.y + 100f;
            float qs = Mathf.Min(lw, ph - 100f - 290f);
            var qr = new Rect(r.center.x - qs / 2f, y, qs, qs);
            GUI.Box(new Rect(qr.x - 10f, qr.y - 10f, qr.width + 20f, qr.height + 20f), GUIContent.none, UiKit.Slice(Color.white, 16f, 16, UiKit.CardEdge, 3f));
            if (shareQr != null) GUI.DrawTexture(qr, shareQr, ScaleMode.ScaleToFit);
            y += qs + 20f;
            GUI.Label(new Rect(x, y, lw, 30f), ShareUrl, UiKit.Label(18, UiKit.Muted, TextAnchor.MiddleCenter, true));
            y += 36f;
            float bw = (lw - 16f) / 2f;
            if (GUI.Button(new Rect(x, y, bw, 70f), Lang.T("I-share", "Share"), UiKit.ButtonH(70f, UiKit.Green, 26))) ShareLink();
            if (GUI.Button(new Rect(x + bw + 16f, y, bw, 70f), Lang.T("Kopyahin ang link", "Copy link"), UiKit.ButtonH(70f, UiKit.Teal, 22))) CopyShareLink();
            y += 82f;
            if (!string.IsNullOrEmpty(shareMsg)) GUI.Label(new Rect(x, y, lw, 30f), shareMsg, UiKit.Label(18, UiKit.DarkGreen, TextAnchor.MiddleCenter, true));
            if (GUI.Button(new Rect(x, r.yMax - 84f, lw, 64f), Lang.T("Bumalik", "Back"), UiKit.ButtonH(64f, UiKit.Gray, 22))) CloseShare();
        }
    }
}
