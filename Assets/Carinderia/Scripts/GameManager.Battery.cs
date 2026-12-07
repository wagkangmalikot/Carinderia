using UnityEngine;
using UnityEngine.Rendering;

namespace Carinderia
{
    /// <summary>
    /// Saving the phone's battery:
    ///  - While you play (prep and service) the game draws about 60 frames a second, or 30 with "Tipid baterya" on.
    ///    Phones and iPads with 90/120 Hz screens no longer draw at 120 in the browser.
    ///  - On calm screens (main menu, paused, palengke, upgrades, day summary, guide book, typing feedback) it draws
    ///    about 15 a second. Taps still work every frame; only the drawing slows down.
    ///  - The screen only stays awake during a day. On menus and when paused the phone may dim and lock as usual.
    /// </summary>
    public partial class GameManager
    {
        const string BatterySaverPref = "battery_saver";
        public static bool BatterySaver
        {
            get => PlayerPrefs.GetInt(BatterySaverPref, 0) == 1;
            set { PlayerPrefs.SetInt(BatterySaverPref, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        float smoothFrameDt = 1f / 60f;   // how fast the browser/phone runs Update (its screen refresh)
        float nextPowerCheck;

        /// <summary>A screen where nothing moves much: draw slowly.</summary>
        public bool CalmScreen => InMainMenu || quitPrompt || Time.timeScale <= 0f
                                  || (CurrentPhase != Phase.Prep && CurrentPhase != Phase.Service);

        /// <summary>Frames drawn per second we aim for right now (for tests and the settings label).</summary>
        public int TargetDrawRate => CalmScreen ? 15 : BatterySaver ? 30 : 60;

        void UpdatePower()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt > 0f && dt < 0.25f) smoothFrameDt = Mathf.Lerp(smoothFrameDt, dt, 0.05f);
            if (Time.unscaledTime < nextPowerCheck) return;
            nextPowerCheck = Time.unscaledTime + 0.25f;

            int want = TargetDrawRate;
#if UNITY_WEBGL && !UNITY_EDITOR
            // The browser runs us at the screen's refresh rate (60/90/120). Skip drawing frames to get near "want".
            float hz = 1f / Mathf.Max(0.004f, smoothFrameDt);
            int interval = Mathf.Max(1, Mathf.RoundToInt(hz / want));
            if (OnDemandRendering.renderFrameInterval != interval) OnDemandRendering.renderFrameInterval = interval;
#elif !UNITY_EDITOR
            // Phones: run the whole loop slower on calm screens, and at 30 with the saver on.
            int fps = want <= 15 ? 20 : want;   // 20 on calm screens keeps menu taps snappy
            if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;
#endif
            // (In the Unity editor the frame rate is left alone, so play tests run as before.)
            int sleep = !CalmScreen ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
            if (Screen.sleepTimeout != sleep) Screen.sleepTimeout = sleep;
        }

        string BatterySaverLabel => BatterySaver ? Lang.T("Tipid baterya: ON", "Battery saver: ON")
                                                 : Lang.T("Tipid baterya: OFF", "Battery saver: OFF");
    }
}
