using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Plays the short sound effects in Resources/CarinderiaAudio (made by Tools/Audio/make_sfx.py).
    /// Usage: Sfx.Play("coin"). Mute is remembered on the device.
    /// </summary>
    public static class Sfx
    {
        const string MuteKey = "carinderia_mute";
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
        static AudioSource source;

        public static bool Muted
        {
            get => PlayerPrefs.GetInt(MuteKey, 0) == 1;
            set { PlayerPrefs.SetInt(MuteKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>Last sound requested (for tests), even when muted.</summary>
        public static string LastRequested { get; private set; }
        public static int ClipCount => clips.Count;

        public static void Init(GameObject host)
        {
            source = host.GetComponent<AudioSource>();
            if (source == null) source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f; // 2D

            // The camera is created by code, so make sure something can hear.
            if (Object.FindFirstObjectByType<AudioListener>() == null) host.AddComponent<AudioListener>();

            clips.Clear();
            foreach (var clip in Resources.LoadAll<AudioClip>("CarinderiaAudio"))
                clips[clip.name] = clip;
        }

        public static void Play(string name, float volume = 1f)
        {
            LastRequested = name;
            if (source == null || Muted) return;
            if (!clips.TryGetValue(name, out AudioClip clip)) return;

            // Don't stack the same sound many times in one moment (e.g. several customers at once).
            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(name, out float last) && now - last < 0.06f) return;
            lastPlayed[name] = now;

            source.PlayOneShot(clip, volume);
        }
    }
}
