using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Carinderia
{
    /// <summary>
    /// Plays the Blender clips (Idle, Walk, Carry, Sit, Eat, Cheer, Work) on a rigged character model.
    /// Uses the Playables API, so no AnimatorController asset is needed. Clips cross-fade and loop.
    /// Attach() returns null when the model has no rig or no clips; callers then keep the old bob/swap look.
    /// </summary>
    public class CharacterAnimator : MonoBehaviour
    {
        public const float DefaultFade = 0.18f;

        static readonly Dictionary<string, Dictionary<string, AnimationClip>> clipCache =
            new Dictionary<string, Dictionary<string, AnimationClip>>();

        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        readonly List<AnimationClipPlayable> inputs = new List<AnimationClipPlayable>();
        readonly List<string> names = new List<string>();
        readonly List<float> lengths = new List<float>();
        float[] weights;
        int current = -1;
        float fade = DefaultFade;

        public string Current => current >= 0 ? names[current] : null;
        public float Speed { get; set; } = 1f;

        /// <summary>Clips stored in an FBX under Resources/CarinderiaModels/, keyed by short name ("Walk").</summary>
        public static Dictionary<string, AnimationClip> ClipsFor(string modelName)
        {
            if (string.IsNullOrEmpty(modelName)) return null;
            if (clipCache.TryGetValue(modelName, out var found)) return found;
            var dict = new Dictionary<string, AnimationClip>();
            foreach (var clip in Resources.LoadAll<AnimationClip>("CarinderiaModels/" + modelName))
            {
                if (clip == null || clip.name.StartsWith("__preview__")) continue;
                dict[ShortName(clip.name)] = clip;
            }
            clipCache[modelName] = dict;
            return dict;
        }

        /// <summary>"Customer_Worker|Customer_Worker|Walk" → "Walk".</summary>
        public static string ShortName(string clipName)
        {
            int bar = clipName.LastIndexOf('|');
            return bar >= 0 ? clipName.Substring(bar + 1) : clipName;
        }

        /// <summary>Starts animating a spawned model. Returns null if it can't be animated.</summary>
        public static CharacterAnimator Attach(GameObject model, string modelName, string startClip = "Idle")
        {
            if (model == null) return null;
            var clips = ClipsFor(modelName);
            if (clips == null || clips.Count == 0) return null;
            var animator = model.GetComponentInChildren<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var ca = model.AddComponent<CharacterAnimator>();
            ca.Build(animator, clips);
            ca.Play(startClip, 0f);
            return ca;
        }

        void Build(Animator animator, Dictionary<string, AnimationClip> clips)
        {
            graph = PlayableGraph.Create("Character " + name);
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);    // pauses with Time.timeScale = 0
            mixer = AnimationMixerPlayable.Create(graph, clips.Count);
            int i = 0;
            foreach (var kv in clips)
            {
                var cp = AnimationClipPlayable.Create(graph, kv.Value);
                cp.SetApplyFootIK(false);
                graph.Connect(cp, 0, mixer, i);
                mixer.SetInputWeight(i, 0f);
                inputs.Add(cp);
                names.Add(kv.Key);
                lengths.Add(Mathf.Max(0.05f, kv.Value.length));
                i++;
            }
            weights = new float[inputs.Count];
            var output = AnimationPlayableOutput.Create(graph, "Anim", animator);
            output.SetSourcePlayable(mixer);
            graph.Play();
        }

        public bool Has(string clip) => names.IndexOf(clip) >= 0;

        /// <summary>Cross-fades to a clip. Calling it every frame with the same clip is cheap.</summary>
        public bool Play(string clip, float fadeTime = DefaultFade)
        {
            int idx = names.IndexOf(clip);
            if (idx < 0) return false;
            if (idx == current) return true;
            current = idx;
            fade = fadeTime;
            inputs[idx].SetTime(0);
            if (fadeTime <= 0f)
                for (int i = 0; i < weights.Length; i++) weights[i] = i == idx ? 1f : 0f;
            Apply();
            return true;
        }

        void Update()
        {
            if (!graph.IsValid() || weights == null) return;
            float step = fade <= 0f ? 1f : Time.deltaTime / fade;
            for (int i = 0; i < inputs.Count; i++)
            {
                weights[i] = Mathf.MoveTowards(weights[i], i == current ? 1f : 0f, step);
                inputs[i].SetSpeed(Speed);
                if (weights[i] <= 0f) continue;
                double t = inputs[i].GetTime();
                if (t >= lengths[i]) inputs[i].SetTime(t % lengths[i]);    // loop
            }
            Apply();
        }

        void Apply()
        {
            for (int i = 0; i < weights.Length; i++) mixer.SetInputWeight(i, weights[i]);
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
