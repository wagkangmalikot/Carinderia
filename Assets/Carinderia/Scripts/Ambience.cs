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
        const float MaxVolume = 0.1f;   // was 0.28: a full stall got loud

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
            // grows quickly for the first few customers, then levels off so a busy lunch stays a soft murmur
            float target = Sfx.Muted || customers <= 0 ? 0f : MaxVolume * Mathf.Clamp01(Mathf.Sqrt(customers / 8f));
            source.volume = Mathf.MoveTowards(source.volume, target, Time.unscaledDeltaTime * 0.15f);
            if (source.volume > 0.001f && !source.isPlaying) source.Play();
            else if (source.volume <= 0.001f && source.isPlaying) source.Pause();
        }

        public static float Volume => source != null ? source.volume : 0f;

        // ---- rain on the tin roof, and a radio playing in the stall (GameManager.Life.cs)
        static AudioSource rain, radio;
        static AudioSource Loop(string clip, string name)
        {
            if (source == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(source.transform.parent, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = true; s.spatialBlend = 0f; s.volume = 0f;
            s.clip = Resources.Load<AudioClip>("CarinderiaAudio/" + clip);
            return s;
        }

        static void Fade(AudioSource s, bool on, float max)
        {
            if (s == null || s.clip == null) return;
            float target = on && !Sfx.Muted ? max : 0f;
            s.volume = Mathf.MoveTowards(s.volume, target, Time.unscaledDeltaTime * 0.2f);
            if (s.volume > 0.001f && !s.isPlaying) s.Play();
            else if (s.volume <= 0.001f && s.isPlaying) s.Pause();
        }

        public static void SetRain(bool on) { if (rain == null && on) rain = Loop("rain_loop", "Rain"); Fade(rain, on, 0.22f); }
        public static void SetRadio(bool on) { if (radio == null && on) radio = Loop("radio_loop", "Radio"); Fade(radio, on, 0.05f); }

        // ---- time of day (GameManager.Life.cs): birds in the morning, crickets in the evening, a pan sizzling
        static AudioSource birds, crickets, sizzle;
        public static void SetBirds(bool on) { if (birds == null && on) birds = Loop("birds_loop", "Birds"); Fade(birds, on, 0.07f); }
        public static void SetCrickets(bool on) { if (crickets == null && on) crickets = Loop("crickets_loop", "Crickets"); Fade(crickets, on, 0.05f); }
        /// <summary>0 = no pan on, up to 1 = several pans and you're in the kitchen.</summary>
        public static void SetSizzle(float amount)
        {
            if (sizzle == null && amount > 0f) sizzle = Loop("sizzle_soft", "Sizzle");
            Fade(sizzle, amount > 0f, 0.09f * Mathf.Clamp01(amount));
        }
    }
}
