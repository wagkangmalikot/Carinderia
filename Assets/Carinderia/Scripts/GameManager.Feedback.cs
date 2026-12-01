using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Carinderia
{
    /// <summary>
    /// Settings > Send feedback: stars + a message, emailed to the developer through FormSubmit
    /// (https://formsubmit.co — no server of our own; the first message sends an activation email that must be
    /// confirmed once). Works from the web build and the Android app.
    /// </summary>
    public partial class GameManager
    {
        /// <summary>Where feedback goes. After activating, FormSubmit gives a random alias that can replace the
        /// address here so it isn't visible in the game files.</summary>
        public const string FeedbackTo = "";   // FormSubmit alias goes here (never the plain email)
        const int FeedbackMax = 600;

        /// <summary>The alias above; in the Unity editor only, a local file (feedback_to.local.txt next to Assets/,
        /// never committed or built) can hold the plain address so the one-time FormSubmit activation can be done.</summary>
        static string FeedbackAddress
        {
            get
            {
                if (!string.IsNullOrEmpty(FeedbackTo)) return FeedbackTo;
#if UNITY_EDITOR
                try
                {
                    string f = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "feedback_to.local.txt");
                    if (System.IO.File.Exists(f)) return System.IO.File.ReadAllText(f).Trim();
                }
                catch { }
#endif
                return "";
            }
        }

        enum FeedbackState { Writing, Sending, Sent, Failed }

        bool feedbackOpen;
        int feedbackStars;
        string feedbackText = "";
        FeedbackState feedbackState;
        TouchScreenKeyboard feedbackKeyboard;
        float feedbackPrevTimeScale = 1f;

        public bool FeedbackOpen => feedbackOpen;

        public void OpenFeedback()
        {
            if (feedbackOpen) return;
            settingsOpen = false;
            menuSettings = false;
            feedbackOpen = true;
            feedbackState = FeedbackState.Writing;
            feedbackPrevTimeScale = Time.timeScale;
            Time.timeScale = 0f;      // customers wait while the player types
            Sfx.Play("tap");
        }

        void CloseFeedback()
        {
            if (feedbackKeyboard != null) feedbackKeyboard.active = false;
            feedbackKeyboard = null;
            feedbackOpen = false;
            if (!quitPrompt) Time.timeScale = feedbackPrevTimeScale <= 0f ? 1f : feedbackPrevTimeScale;
            if (feedbackState == FeedbackState.Sent) { feedbackText = ""; feedbackStars = 0; }
        }

        void DrawFeedback(float w)
        {
            if (feedbackKeyboard != null)
            {
                if (feedbackKeyboard.status == TouchScreenKeyboard.Status.Canceled || feedbackKeyboard.status == TouchScreenKeyboard.Status.LostFocus)
                    feedbackKeyboard = null;
                else
                {
                    feedbackText = feedbackKeyboard.text ?? "";
                    if (feedbackKeyboard.status == TouchScreenKeyboard.Status.Done) feedbackKeyboard = null;
                }
            }
            if (feedbackText.Length > FeedbackMax) feedbackText = feedbackText.Substring(0, FeedbackMax);

            GUI.enabled = true;
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.6f), 2f, 2));
            float pw = Mathf.Min(900f, w - 40f), ph = Mathf.Min(560f, VirtualHeight - 30f);
            var r = new Rect(w / 2f - pw / 2f, VirtualHeight / 2f - ph / 2f, pw, ph);
            if (UiKit.PanelWithHeader(r, Lang.T("Puna", "Feedback"),
                                      Lang.T("Sabihin kung ano ang gusto mo o ang ayusin namin", "Tell us what you like or what to fix"), UiKit.Teal, "star"))
            { CloseFeedback(); return; }

            float x = r.x + 32f, cw = pw - 64f, y = r.y + 100f;

            if (feedbackState == FeedbackState.Sent)
            {
                GUI.Label(new Rect(x, y + 40f, cw, 120f), Lang.T("Salamat sa puna mo!", "Thanks for the feedback!"),
                          UiKit.Label(34, UiKit.Brown, TextAnchor.MiddleCenter, true));
                GUI.Label(new Rect(x, y + 160f, cw, 60f), Lang.T("Ipinadala na sa gumawa ng laro.", "It's on its way to the game's maker."),
                          UiKit.Label(22, UiKit.Muted, TextAnchor.MiddleCenter));
                if (GUI.Button(new Rect(r.center.x - 160f, r.yMax - 100f, 320f, 72f), Lang.T("Sige", "OK"), UiKit.Button(UiKit.Green, 28)))
                    CloseFeedback();
                return;
            }

            // How much do you like it? (optional)
            GUI.Label(new Rect(x, y, cw * 0.4f, 60f), Lang.T("Gaano mo kagusto?", "Do you like it?"), UiKit.Label(22, UiKit.Brown, TextAnchor.MiddleLeft, true));
            float sw = 64f, sx = x + cw - 5 * (sw + 8f);
            for (int i = 1; i <= 5; i++)
            {
                var sr = new Rect(sx + (i - 1) * (sw + 8f), y, sw, 60f);
                bool on = i <= feedbackStars;
                if (GUI.Button(sr, GUIContent.none, UiKit.ButtonFor(sr, UiKit.Card, 18)))
                { feedbackStars = feedbackStars == i ? 0 : i; Sfx.Play("tap"); }
                UiKit.DrawIcon(new Rect(sr.center.x - 22f, sr.center.y - 22f, 44f, 44f), "star", on ? Color.white : new Color(0.62f, 0.55f, 0.48f, 0.45f));   // gold when picked, faded grey when not
            }
            y += 76f;

            // The message
            float fh = r.yMax - 110f - y - 30f;
            var field = new Rect(x, y, cw, fh);
            var style = StoreFieldStyleMultiline();
            bool sending = feedbackState == FeedbackState.Sending;
            GUI.enabled = !sending;
            if (UseSystemKeyboard)
            {
                if (GUI.Button(field, feedbackText.Length > 0 ? feedbackText : Lang.T("Tap para mag-type...", "Tap to type..."), style))
                    feedbackKeyboard = TouchScreenKeyboard.Open(feedbackText, TouchScreenKeyboardType.Default, true, true, false, false,
                                                                Lang.T("Ang puna mo", "Your feedback"), FeedbackMax);
            }
            else
            {
                GUI.SetNextControlName("feedback");
                feedbackText = GUI.TextArea(field, feedbackText, FeedbackMax, style);
            }
            GUI.Label(new Rect(x, y + fh + 2f, cw, 26f), feedbackText.Length + " / " + FeedbackMax, UiKit.Label(16, UiKit.Muted, TextAnchor.MiddleRight));
            GUI.enabled = true;

            // Status + buttons
            string status = feedbackState == FeedbackState.Failed
                ? Lang.T("Hindi naipadala. Tingnan ang internet at subukan ulit.", "Couldn't send. Check your internet and try again.")
                : string.IsNullOrEmpty(FeedbackAddress) ? Lang.T("Hindi pa naka-set ang email.", "Feedback email isn't set up yet.") : "";
            if (status.Length > 0)
                GUI.Label(new Rect(x, r.yMax - 100f, cw * 0.55f, 72f), status,
                          UiKit.Label(18, feedbackState == FeedbackState.Failed ? UiKit.Red : UiKit.Muted, TextAnchor.MiddleLeft));
            bool canSend = !sending && feedbackText.Trim().Length >= 3 && !string.IsNullOrEmpty(FeedbackAddress);
            GUI.enabled = canSend;
            var sendR = new Rect(r.xMax - 32f - 300f, r.yMax - 100f, 300f, 72f);
            if (GUI.Button(sendR, sending ? Lang.T("Ipinapadala...", "Sending...") : Lang.T("Ipadala", "Send"), UiKit.Button(UiKit.Green, 28)))
                StartCoroutine(SendFeedback());
            GUI.enabled = true;
        }

        GUIStyle feedbackFieldStyle;
        GUIStyle StoreFieldStyleMultiline()
        {
            if (feedbackFieldStyle == null)
            {
                feedbackFieldStyle = new GUIStyle(FieldStyle()) { wordWrap = true, alignment = TextAnchor.UpperLeft, fontSize = 22 };
                feedbackFieldStyle.padding = new RectOffset(16, 16, 12, 12);
            }
            return feedbackFieldStyle;
        }

        IEnumerator SendFeedback()
        {
            feedbackState = FeedbackState.Sending;
            string stars = feedbackStars > 0 ? new string('*', feedbackStars) + " (" + feedbackStars + "/5)" : "not rated";
            string details = "Day " + Data.day + ", money P" + Data.money + ", stars " + Data.reputation.ToString("0.0") +
                             ", " + Application.platform + ", " + SystemInfo.deviceModel + ", " + Screen.width + "x" + Screen.height +
                             ", v" + Application.version + ", " + (Lang.English ? "English" : "Filipino");
            string json = "{" +
                          J("name", "Kain Na! player") + "," +
                          J("_subject", "Kain Na! feedback " + (feedbackStars > 0 ? feedbackStars + "/5" : "")) + "," +
                          J("rating", stars) + "," +
                          J("message", feedbackText.Trim()) + "," +
                          J("game", details) + "," +
                          J("_template", "table") + "," +
                          J("_captcha", "false") + "}";
            using (var req = new UnityWebRequest("https://formsubmit.co/ajax/" + FeedbackAddress, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("Accept", "application/json");
                req.timeout = 20;
                yield return req.SendWebRequest();
                bool ok = req.result == UnityWebRequest.Result.Success && req.downloadHandler.text.Contains("true");
                feedbackState = ok ? FeedbackState.Sent : FeedbackState.Failed;
                if (!ok) Debug.LogWarning("Feedback send failed: " + req.error + " " + req.downloadHandler.text);
            }
        }

        static string J(string k, string v)
        {
            var sb = new StringBuilder();
            sb.Append('"').Append(k).Append("\":\"");
            foreach (char c in v ?? "")
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }
    }
}
