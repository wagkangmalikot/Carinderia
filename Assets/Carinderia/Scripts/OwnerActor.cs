using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// "Ikaw": the owner, shown in the kitchen while you do a job by hand — chopping at the sangkalan while the
    /// Prep screen is open, washing plates at the lababo. Hidden the rest of the time (you're everywhere at once).
    /// Uses the cook model with its own colours.
    /// </summary>
    public class OwnerActor : MonoBehaviour
    {
        Transform visual;
        CharacterAnimator anim;
        float hideAt = -1f;
        string clip = "Idle";

        public bool Showing => visual != null && visual.gameObject.activeSelf;

        public static OwnerActor Create(Transform parent)
        {
            var go = new GameObject("Owner (you)");
            go.transform.SetParent(parent, false);
            var actor = go.AddComponent<OwnerActor>();
            var v = new GameObject("Visual").transform;
            v.SetParent(go.transform, false);
            var model = ModelLibrary.Spawn(StaffLook.ModelFor(StaffRole.Cook), v, Vector3.zero, 0f, Vector3.one);
            if (model == null) { Destroy(go); return null; }
            StaffLook.Apply(model, StaffRole.Cook, Look);
            actor.visual = v;
            actor.anim = CharacterAnimator.Attach(model, StaffLook.ModelFor(StaffRole.Cook));
            v.gameObject.SetActive(false);
            return actor;
        }

        /// <summary>The owner's look: a warm orange shirt and a yellow apron, so they don't look like the hired cook.</summary>
        static StaffLookData Look
        {
            get
            {
                var d = StaffLook.Default(StaffRole.Cook);
                d.shirt = 9; d.cap = 8; d.apron = 8; d.hair = 1; d.eyes = "happy";
                return d;
            }
        }

        /// <summary>Stand at a spot facing the job and loop a clip ("Chop", "Wash"). seconds &lt;= 0: until Hide().</summary>
        public void Show(Vector3 standAt, Vector3 faceTowards, string clipName, float seconds = 0f)
        {
            if (visual == null) return;
            transform.position = standAt;
            Vector3 dir = faceTowards - standAt;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            visual.gameObject.SetActive(true);
            clip = clipName;
            if (anim != null && !anim.Play(clip, 0.1f)) anim.Play("Work", 0.1f);
            hideAt = seconds > 0f ? Time.time + seconds : -1f;
        }

        public void Hide()
        {
            if (visual != null) visual.gameObject.SetActive(false);
            hideAt = -1f;
        }

        void Update()
        {
            if (hideAt > 0f && Time.time >= hideAt) Hide();
            else if (Showing && anim != null && !anim.Play(clip)) anim.Play("Work");
        }
    }
}
