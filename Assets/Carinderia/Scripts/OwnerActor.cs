using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// "Ikaw": the player's own avatar. Always in the stall: it walks to the area you pick (Kitchen, Counter, Dining,
    /// Storage) and stands there; when you do a job by hand (cooking at the kalan, chopping, washing plates, the morning
    /// jobs) it steps up to that spot and acts it out. While cooking it leans in to drop each ingredient into the pot
    /// and sways while you toss or stir. Uses the cook model with the look you picked ("Itsura mo", saved as role "Owner").
    /// </summary>
    public class OwnerActor : MonoBehaviour
    {
        public const string LookRole = "Owner";

        Transform visual, model;
        CharacterAnimator anim;
        float hideAt = -1f;
        string clip = "Idle";

        // ---- where it's going
        bool onJob;                      // standing at a job (Show) rather than waiting in an area
        Vector3 target, faceAt;
        bool hasTarget;
        readonly List<Vector3> route = new List<Vector3>();
        const float WalkSpeed = 2.6f, JobWalkSpeed = 4.5f;

        // ---- little acting on top of the clip (lean in to add, sway while tossing)
        float leanUntil = -1f, swayUntil = -1f;

        // ---- emotes: a happy hop (3-star dish), wiping sweat (the rush), a droop (burnt food)
        public enum EmoteKind { None, Cheer, Sweat, Droop }
        EmoteKind emote;
        float emoteUntil = -1f, emoteFrom, nextEmoteOk;
        public EmoteKind CurrentEmote => Time.time < emoteUntil ? emote : EmoteKind.None;

        /// <summary>React to something (shown for a moment, with a little bubble drawn by GameManager.DrawOwnerEmote).
        /// A new emote won't cut into one that just started, except a cheer.</summary>
        /// <summary>Photo mode: hold a pose until changed (None = stop).</summary>
        public void SetPose(EmoteKind kind)
        {
            emote = kind;
            emoteFrom = Time.time;
            emoteUntil = kind == EmoteKind.None ? -1f : float.MaxValue;
        }

        public void Emote(EmoteKind kind, float seconds = 1.8f)
        {
            if (visual == null || !Showing) return;
            if (kind != EmoteKind.Cheer && Time.time < nextEmoteOk) return;
            emote = kind;
            emoteFrom = Time.time;
            emoteUntil = Time.time + seconds;
            nextEmoteOk = Time.time + seconds + 0.5f;
        }

        public bool Showing => visual != null && visual.gameObject.activeSelf;
        public bool OnJob => onJob;
        public bool Walking => hasTarget;
        public Vector3 HandPos => transform.position + transform.forward * 0.32f + Vector3.up * 1.05f;

        public static OwnerActor Create(Transform parent)
        {
            var go = new GameObject("Owner (you)");
            go.transform.SetParent(parent, false);
            var actor = go.AddComponent<OwnerActor>();
            var v = new GameObject("Visual").transform;
            v.SetParent(go.transform, false);
            actor.visual = v;
            var look = GameManager.Instance != null && GameManager.Instance.Data != null ? GetLook(GameManager.Instance.Data) : DefaultLook();
            if (!actor.BuildModel(look)) { Destroy(go); return null; }
            v.gameObject.SetActive(false);   // shown once it has a place to stand (GameManager.UpdateOwner)
            return actor;
        }

        string modelName;

        /// <summary>Spawns the boy or girl avatar model (again, when the gender changes) with the look on it.</summary>
        bool BuildModel(StaffLookData look)
        {
            string want = StaffLook.OwnerModel(look != null ? look.gender : 0);
            var m = ModelLibrary.Spawn(want, visual, Vector3.zero, 0f, Vector3.one);
            if (m == null) return false;
            if (model != null) Destroy(model.gameObject);
            model = m.transform;
            modelName = want;
            StaffLook.Apply(m, StaffRole.Cook, look);
            anim = CharacterAnimator.Attach(m, want);
            if (!visibleNow) foreach (var r in m.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            PlayClip(onJob ? clip : "Idle");
            return true;
        }

        /// <summary>The owner's starting look: a warm orange shirt and a yellow apron, so they don't look like the hired cook.</summary>
        public static StaffLookData DefaultLook()
        {
            var d = StaffLook.Default(StaffRole.Cook);
            d.role = LookRole;
            d.shirt = 9; d.cap = 8; d.apron = 8; d.hair = 1; d.eyes = "happy";
            d.gender = 0; d.hairStyle = "short"; d.mouth = "smile"; d.hat = "none"; d.glasses = false;
            return d;
        }

        /// <summary>The saved "Itsura mo" (added with the default look the first time).</summary>
        public static StaffLookData GetLook(SaveData data)
        {
            var d = data.staffLooks.Find(l => l.role == LookRole);
            if (d == null) { d = DefaultLook(); data.staffLooks.Add(d); }
            return d;
        }

        public void ApplyLook(StaffLookData d)
        {
            if (model == null || d == null) return;
            if (StaffLook.OwnerModel(d.gender) != modelName) { BuildModel(d); return; }   // boy <-> girl
            StaffLook.Apply(model.gameObject, StaffRole.Cook, d);
        }

        /// <summary>Stand in an area (not a job): walk there along the stall's lanes.</summary>
        public void Wait(Vector3 standAt, Vector3 faceTowards)
        {
            if (visual == null || onJob) return;
            if (!Showing) { Place(standAt, faceTowards); return; }
            if (hasTarget && (target - standAt).sqrMagnitude < 0.01f) return;
            if (!hasTarget && (transform.position - standAt).sqrMagnitude < 0.01f) return;
            WalkTo(standAt, faceTowards);
        }

        /// <summary>Step up to a job, facing it, and loop a clip ("Chop", "Wash", "Work"). seconds &lt;= 0: until Hide().
        /// Close by: a quick walk; far away (another room): you're just there.</summary>
        public void Show(Vector3 standAt, Vector3 faceTowards, string clipName, float seconds = 0f)
        {
            if (visual == null) return;
            onJob = true;
            clip = clipName;
            hideAt = seconds > 0f ? Time.time + seconds : -1f;
            float dist = (transform.position - standAt).magnitude;
            if (!Showing || dist > 4f) Place(standAt, faceTowards);
            else WalkTo(standAt, faceTowards);
            if (!hasTarget) PlayClip(clip);
        }

        /// <summary>The job is done: back to waiting (GameManager.UpdateOwner sends it to the area you're looking at).</summary>
        public void Hide()
        {
            onJob = false;
            hideAt = -1f;
            clip = "Idle";
            leanUntil = swayUntil = -1f;
            if (!hasTarget) PlayClip("Idle");
        }

        /// <summary>Gone from the stall (main menu / tests).</summary>
        public void Vanish()
        {
            onJob = false;
            hasTarget = false;
            if (visual != null) visual.gameObject.SetActive(false);
        }

        bool visibleNow = true;
        /// <summary>Hide the body without leaving (the cash-drawer close-up is your own view).</summary>
        public void SetVisible(bool on)
        {
            if (on == visibleNow || model == null) return;
            visibleNow = on;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.enabled = on;
        }

        /// <summary>Cooking: lean in over the pot to put something in.</summary>
        public void LeanIn() => leanUntil = Time.time + 0.45f;
        /// <summary>Cooking: sway with the pan while you toss / stir.</summary>
        public void Sway() => swayUntil = Time.time + 0.35f;

        void Place(Vector3 at, Vector3 face)
        {
            transform.position = at;
            Face(face - at, 1f);
            hasTarget = false;
            route.Clear();
            visual.gameObject.SetActive(true);
            Juice.Pop(visual);
            PlayClip(onJob ? clip : "Idle");
        }

        void WalkTo(Vector3 at, Vector3 face)
        {
            target = at;
            faceAt = face;
            hasTarget = true;
            route.Clear();
            var b = GameManager.Instance != null ? GameManager.Instance.Builder : null;
            if (b != null) route.AddRange(b.StaffRoute(transform.position, at));
            PlayClip("Walk");
        }

        void PlayClip(string c)
        {
            if (anim == null) return;
            if (!anim.Play(c, 0.15f) && c != "Work" && c != "Idle") anim.Play("Work", 0.15f);
        }

        void Face(Vector3 dir, float t)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), t);
        }

        void Update()
        {
            if (visual == null || !Showing) return;
            if (hideAt > 0f && Time.time >= hideAt) Hide();
            float dt = Time.deltaTime;
            if (hasTarget)
            {
                Vector3 leg = route.Count > 0 ? route[0] : target;
                leg.y = transform.position.y;
                Vector3 d = leg - transform.position;
                d.y = 0f;
                Face(d, 0.25f);
                transform.position = Vector3.MoveTowards(transform.position, leg, (onJob ? JobWalkSpeed : WalkSpeed) * dt);
                if ((transform.position - leg).sqrMagnitude < 0.0004f)
                {
                    if (route.Count > 0) route.RemoveAt(0);
                    else
                    {
                        hasTarget = false;
                        transform.position = target;
                        PlayClip(onJob ? clip : "Idle");
                    }
                }
            }
            else
            {
                Face(faceAt - transform.position, 0.2f);
                if (anim != null && anim.Current != (onJob ? clip : "Idle") && anim.Current != "Work") PlayClip(onJob ? clip : "Idle");
            }

            // lean in / sway on top of the clip
            float lean = Time.time < leanUntil ? Mathf.Sin((1f - (leanUntil - Time.time) / 0.45f) * Mathf.PI) * 18f : 0f;
            float sway = Time.time < swayUntil ? Mathf.Sin(Time.time * 18f) * 7f : 0f;
            float hop = 0f;
            switch (CurrentEmote)
            {
                case EmoteKind.Cheer:   // two happy hops and a little wiggle
                    hop = Mathf.Abs(Mathf.Sin((Time.time - emoteFrom) * 9f)) * 0.14f;
                    sway += Mathf.Sin((Time.time - emoteFrom) * 14f) * 6f;
                    break;
                case EmoteKind.Sweat:   // leans back, tired, rocking side to side
                    lean -= 6f;
                    sway += Mathf.Sin((Time.time - emoteFrom) * 7f) * 5f;
                    break;
                case EmoteKind.Droop:   // shoulders down, head down
                    lean += 16f;
                    hop = -0.04f;
                    break;
            }
            visual.localRotation = Quaternion.Slerp(visual.localRotation, Quaternion.Euler(lean, 0f, sway), 0.35f);
            visual.localPosition = Vector3.Lerp(visual.localPosition, new Vector3(0f, hop, 0f), 0.4f);
        }

        /// <summary>An ingredient flying from your hand into the pot (a little picture card that drops in).</summary>
        public static void DropInto(Vector3 from, Vector3 pot, string ingredientId)
        {
            var tex = UiKit.IngredientPic(ingredientId);
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Dropping " + ingredientId;
            Destroy(go.GetComponent<Collider>());
            go.transform.localScale = Vector3.one * 0.22f;
            var r = go.GetComponent<Renderer>();
            var sh = Shader.Find("Sprites/Default");   // always in builds
            if (sh != null) r.material = new Material(sh);
            if (tex != null) r.material.mainTexture = tex;
            var fly = go.AddComponent<IngredientFly>();
            fly.from = from; fly.to = pot;
        }
    }

    /// <summary>Moves a picture card in an arc from the hand into the pot, facing the camera, then splashes.</summary>
    public class IngredientFly : MonoBehaviour
    {
        public Vector3 from, to;
        float t;
        const float Duration = 0.5f;

        void Update()
        {
            t += Time.unscaledDeltaTime / Duration;
            float k = Mathf.Clamp01(t);
            Vector3 p = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.25f;
            transform.position = p;
            var cam = Camera.main;
            if (cam != null) transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
            transform.localScale = Vector3.one * Mathf.Lerp(0.24f, 0.12f, k);
            if (t >= 1f)
            {
                Sfx.Play("pour", 0.4f);
                Destroy(gameObject);
            }
        }
    }
}
