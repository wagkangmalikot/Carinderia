using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Background crowd murmur (Resources/CarinderiaAudio/crowd_loop, made by Tools/Audio/make_sfx2.py). Silent when
    /// the stall is empty and grows with the number of customers. Follows the sound-effects mute switch.
    /// </summary>
    public static class Ambience
    {
        static AudioSource source;
        const float MaxVolume = 0.28f;

        public static void Init(GameObject host)
        {
            var go = new GameObject("Ambience");
            go.transform.SetParent(host.transform, false);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.clip = Resources.Load<AudioClip>("CarinderiaAudio/crowd_loop");
        }

        /// <summary>Call every frame with how many customers are around (0 = quiet).</summary>
        public static void Tick(int customers)
        {
            if (source == null || source.clip == null) return;
            float target = Sfx.Muted ? 0f : Mathf.Min(MaxVolume, customers * 0.05f);
            source.volume = Mathf.MoveTowards(source.volume, target, Time.unscaledDeltaTime * 0.15f);
            if (source.volume > 0.001f && !source.isPlaying) source.Play();
            else if (source.volume <= 0.001f && source.isPlaying) source.Pause();
        }

        public static float Volume => source != null ? source.volume : 0f;
    }
}
