using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Looping background music (Resources/CarinderiaMusic, made by Tools/Audio/make_music.py).
    /// Has its own on/off switch, separate from sound effects, remembered on the device.
    /// </summary>
    public static class Music
    {
        const string OffKey = "carinderia_music_off";
        public const float Volume = 0.32f;
        static AudioSource source;

        public static bool Off
        {
            get => PlayerPrefs.GetInt(OffKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(OffKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Apply();
            }
        }

        public static bool Playing => source != null && source.isPlaying;
        public static bool HasClip => source != null && source.clip != null;

        public static void Init(GameObject host)
        {
            // A second AudioSource just for music, so sound effects never cut it off.
            var go = new GameObject("Music");
            go.transform.SetParent(host.transform, false);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = Volume;
            source.ignoreListenerPause = true;
            source.clip = Resources.Load<AudioClip>("CarinderiaMusic/bgm_carinderia");
            Apply();
        }

        /// <summary>Busy moments (fiesta, payday, last call): play the loop a little faster.</summary>
        public static void SetRush(bool rush)
        {
            if (source == null) return;
            float target = rush ? 1.07f : 1f;
            source.pitch = Mathf.MoveTowards(source.pitch, target, Time.unscaledDeltaTime * 0.05f);
        }

        static void Apply()
        {
            if (source == null || source.clip == null) return;
            if (Off) source.Stop();
            else if (!source.isPlaying) source.Play();
        }
    }
}
