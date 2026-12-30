using System.Collections;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Photo mode ("Litrato", a phone app): the buttons and labels go away, you pick a view (or drag to look around)
    /// and a pose for your avatar, and take a picture with your store's name and the day on it.
    ///  - Android: saved to the phone's Gallery (MediaStore) and to the game's own Photos folder.
    ///  - Browser: the share sheet with the picture (or a download).
    ///  - Elsewhere: the game's Photos folder (the path is shown).
    /// During service the game pauses while you frame the shot (like a real snapshot).
    /// </summary>
    public partial class GameManager
    {
        bool photoMode, photoCapturing;
        float photoPrevTimeScale = 1f;
        Texture2D photoLast;
        string photoMsg = "";
        int photoPose;   // 0 none, 1 cheer, 2 sweat, 3 droop

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int KainNaPhoto(string base64Png, string fileName);
#else
        static int KainNaPhoto(string base64Png, string fileName) => 0;
#endif

        public bool PhotoMode => photoMode;

        public void OpenPhotoMode()
        {
            if (CurrentPhase != Phase.Prep && CurrentPhase != Phase.Service) return;
            ActiveModal = Modal.None;
            photoMode = true;
            photoMsg = "";
            photoPose = 0;
            if (photoLast != null) { Destroy(photoLast); photoLast = null; }
            photoPrevTimeScale = Time.timeScale;
            if (CurrentPhase == Phase.Service) Time.timeScale = 0f;   // freeze the rush while you frame the shot
            Sfx.Play("tap");
        }

        void ClosePhotoMode()
        {
            photoMode = false;
            if (photoLast != null) { Destroy(photoLast); photoLast = null; }
            Time.timeScale = photoPrevTimeScale <= 0f ? 1f : photoPrevTimeScale;
            if (Builder != null && Builder.Owner != null) Builder.Owner.SetPose(OwnerActor.EmoteKind.None);
        }

        /// <summary>Update: drag to look around (no taps on the stall while taking pictures); keeps the pose going.</summary>
        void UpdatePhotoMode()
        {
            if (photoCapturing || photoLast != null) return;
            bool overWorld = TapInput.Pointer(out Vector2 pp, out _, out _, out _) && !PhotoUiHit(ScreenToGui(pp));
            Rig.UpdateFreeLook(overWorld);
        }

        bool PhotoUiHit(Vector2 gui) => gui.y > VirtualHeight - 110f || gui.y < 80f;

        void DrawPhotoMode(float w)
        {
            float h = VirtualHeight;
            if (photoLast != null)
                GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.12f, 0.08f, 0.05f, 0.85f), 2f, 2));
            // the caption that goes on the picture: store name and day (already in the picture once it's taken)
            string cap = Data.StoreName + "  ·  " + Lang.T("Araw ", "Day ") + Data.day;
            var capR = new Rect(w / 2f - 300f, h - 64f - (photoCapturing ? -40f : 70f), 600f, 50f);
            if (photoLast == null)
            {
                GUI.Box(capR, GUIContent.none, UiKit.Slice(new Color(0.36f, 0.22f, 0.14f, 0.85f), 14f, 14));
                GUI.Label(capR, cap, UiKit.Label(24, new Color(0.98f, 0.93f, 0.8f), TextAnchor.MiddleCenter, true));
            }
            if (photoCapturing) return;   // only the caption is in the picture

            if (photoLast != null)
            {   // the picture you just took
                float pw = Mathf.Min(w - 80f, (h - 230f) * photoLast.width / Mathf.Max(1f, photoLast.height));
                float ph = pw * photoLast.height / Mathf.Max(1f, photoLast.width);
                var pr = new Rect(w / 2f - pw / 2f, 30f, pw, ph);
                GUI.Box(new Rect(pr.x - 10f, pr.y - 10f, pr.width + 20f, pr.height + 20f), GUIContent.none, UiKit.Slice(Color.white, 10f, 10));
                GUI.DrawTexture(pr, photoLast, ScaleMode.ScaleToFit);
                if (!string.IsNullOrEmpty(photoMsg))
                    GUI.Label(new Rect(40f, pr.yMax + 16f, w - 80f, 60f), photoMsg, new GUIStyle(UiKit.Label(17, Color.white, TextAnchor.MiddleCenter)) { wordWrap = true });
                float by = h - 84f, bw = 240f;
#if UNITY_WEBGL && !UNITY_EDITOR
                if (GUI.Button(new Rect(w / 2f - bw * 1.5f - 16f, by, bw, 64f), Lang.T("I-share", "Share"), UiKit.ButtonSmall(UiKit.Green, 22)))
                    SharePhoto();
#endif
                if (GUI.Button(new Rect(w / 2f - bw / 2f, by, bw, 64f), Lang.T("Isa pa!", "Another!"), UiKit.ButtonSmall(UiKit.Orange, 22)))
                { Destroy(photoLast); photoLast = null; photoMsg = ""; }
                if (GUI.Button(new Rect(w / 2f + bw / 2f + 16f, by, bw, 64f), Lang.T("Tapos", "Done"), UiKit.ButtonSmall(UiKit.Gray, 22)))
                    ClosePhotoMode();
                return;
            }

            // top: views
            string[] views = { Lang.T("Buo", "All"), Lang.T("Kusina", "Kitchen"), Lang.T("Kainan", "Dining"), Lang.T("Counter", "Counter") };
            CameraView[] cv = { CameraView.Overview, CameraView.Kitchen, CameraView.Dining, CameraView.Counter };
            float vw = 150f, vx = w / 2f - (vw * 4f + 30f) / 2f;
            for (int i = 0; i < 4; i++)
            {
                var vr = new Rect(vx + i * (vw + 10f), 12f, vw, 52f);
                if (GUI.Button(vr, views[i], UiKit.ButtonFor(vr, Rig.View == cv[i] ? UiKit.Orange : UiKit.Gray, 20))) { Rig.SetView(cv[i]); Sfx.Play("tap"); }
            }

            // bottom: pose, shutter, close
            float y = h - 92f;
            if (Time.timeScale > 0f)
            {
                string[] poses = { Lang.T("Pose: wala", "Pose: none"), Lang.T("Pose: Yehey!", "Pose: Yay!"), Lang.T("Pose: Pagod", "Pose: Tired"), Lang.T("Pose: Lungkot", "Pose: Sad") };
                if (GUI.Button(new Rect(30f, y, 260f, 70f), poses[photoPose], UiKit.Button(UiKit.Purple, 20)))
                {
                    photoPose = (photoPose + 1) % 4;
                    if (Builder != null && Builder.Owner != null) Builder.Owner.SetPose((OwnerActor.EmoteKind)photoPose);
                    Sfx.Play("tap");
                }
            }
            else GUI.Label(new Rect(30f, y, 300f, 70f), Lang.T("Naka-pause habang nagpi-picture", "Paused while you take pictures"),
                           UiKit.Label(18, Color.white, TextAnchor.MiddleLeft, true));
            var shot = new Rect(w / 2f - 60f, y - 20f, 120f, 90f);
            if (GUI.Button(shot, Lang.T("Kuha!", "Snap!"), UiKit.Button(UiKit.Red, 26))) StartCoroutine(TakePhoto());
            if (GUI.Button(new Rect(w - 30f - 200f, y, 200f, 70f), Lang.T("Isara", "Close"), UiKit.Button(UiKit.Gray, 22))) ClosePhotoMode();
            GUI.Label(new Rect(0f, 70f, w, 30f), Lang.T("I-drag para tumingin sa paligid", "Drag to look around"), UiKit.Label(17, Color.white, TextAnchor.MiddleCenter, true));
        }

        IEnumerator TakePhoto()
        {
            photoCapturing = true;
            Sfx.Play("register");
            yield return new WaitForEndOfFrame();   // this frame's GUI has only the caption
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            photoCapturing = false;
            if (tex == null) { photoMsg = Lang.T("Hindi nakuha ang litrato.", "Couldn't take the picture."); yield break; }
            photoLast = tex;
            photoMsg = SavePhoto(tex);
        }

        string PhotoFileName => "KainNa_Day" + Data.day + "_" + System.DateTime.Now.ToString("HHmmss") + ".png";

        /// <summary>Saves the picture where it can be found; returns the message to show.</summary>
        string SavePhoto(Texture2D tex)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return Lang.T("Tap ang I-share para i-save o ipadala.", "Tap Share to save or send it.");
#else
            try
            {
                byte[] png = tex.EncodeToPNG();
                string dir = Path.Combine(Application.persistentDataPath, "Photos");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, PhotoFileName);
                File.WriteAllBytes(path, png);
#if UNITY_ANDROID && !UNITY_EDITOR
                if (AddToAndroidGallery(path)) return Lang.T("Nai-save sa Gallery!", "Saved to your Gallery!");
#endif
                return Lang.T("Nai-save: ", "Saved: ") + path;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Photo save failed: " + e.Message);
                return Lang.T("Hindi mai-save ang litrato.", "Couldn't save the picture.");
            }
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        /// <summary>Puts the picture in the phone's Gallery (MediaStore). No extra plugin needed.</summary>
        static bool AddToAndroidGallery(string path)
        {
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var resolver = activity.Call<AndroidJavaObject>("getContentResolver"))
                using (var media = new AndroidJavaClass("android.provider.MediaStore$Images$Media"))
                {
                    string uri = media.CallStatic<string>("insertImage", resolver, path, "Kain Na!", "Kain Na! photo");
                    return !string.IsNullOrEmpty(uri);
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Gallery save failed: " + e.Message);
                return false;
            }
        }
#endif

        void SharePhoto()
        {
            if (photoLast == null) return;
            int r = KainNaPhoto(System.Convert.ToBase64String(photoLast.EncodeToPNG()), PhotoFileName);
            photoMsg = r == 1 ? "" : r == 2 ? Lang.T("Na-download ang litrato!", "Picture downloaded!") : Lang.T("Hindi mai-share.", "Couldn't share.");
        }
    }
}
