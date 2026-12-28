using UnityEngine;

namespace Carinderia
{
    public enum BurnerState { Empty, Cooking, Done, Burnt }

    /// <summary>One kalan with a kaldero. Tap: empty -> pick recipe, done -> move to tray, burnt -> clear.</summary>
    public class Burner : MonoBehaviour
    {
        public const float DoneWindow = 15f; // seconds before a finished dish burns

        public float labelHeight = 1.6f;
        public float labelWidth = 150f;
        public BurnerState State { get; private set; }
        public RecipeDef Recipe { get; private set; }
        public int Stars { get; private set; }

        float timer;
        Renderer potContents;
        /// <summary>The flat "dish in the pot" disc (PotContents hides it while you cook up close).</summary>
        public Renderer Laman => potContents;

        // ---- Tending the pot (realistic): while it cooks, the pot needs you now and then — stir it, lower the
        //      flame, add sabaw. Tap the pot within a few seconds; ignore it and the dish loses a star.
        //      Pots the head cook started are looked after by the cook.
        public bool ByStaff { get; private set; }
        string tend;
        float tendUntil, nextTendAt;
        const float TendWindow = 4.5f;
        public string TendNeed => tend;
        static bool TendingOn => GameManager.RealisticProgress && GameManager.Instance != null && !GameManager.Instance.TutorialActive;
        static readonly string[] Tends = { "stir", "flame", "sabaw" };
        public static string TendText(string t) => t == "stir" ? Lang.T("HALUIN!", "STIR!") : t == "flame" ? Lang.T("HINAAN ANG APOY!", "LOWER THE FLAME!") : Lang.T("LAGYAN NG SABAW!", "ADD BROTH!");

        /// <summary>You looked after the pot in time.</summary>
        public void Tend()
        {
            if (tend == null) return;
            var gm = GameManager.Instance;
            gm.FloatText(transform.position + Vector3.up * 1.3f, Lang.T("Ayos!", "Nice!"), UiKit.DarkGreen, "check");
            Sfx.Play(tend == "sabaw" ? "pour" : "cook_good", 0.6f);
            tend = null;
            nextTendAt = Time.time + Random.Range(5f, 8f);
        }

        void UpdateTending()
        {
            if (!TendingOn || ByStaff || State != BurnerState.Cooking) { tend = null; return; }
            if (tend == null)
            {
                if (Time.time >= nextTendAt && timer > 2.5f)
                {
                    tend = Tends[Random.Range(0, Tends.Length)];
                    tendUntil = Time.time + TendWindow;
                    Sfx.Play("bell", 0.4f);
                }
            }
            else if (Time.time > tendUntil)
            {   // ignored: a star less
                tend = null;
                Stars = Mathf.Max(1, Stars - 1);
                nextTendAt = Time.time + Random.Range(5f, 8f);
                Sfx.Play("cook_miss", 0.6f);
                GameManager.Instance.Toast(Lang.T("Napabayaan ang " + Recipe.name + "! (-1 bituin)", "You neglected the " + Recipe.name + "! (-1 star)"));
            }
        }
        static readonly Color EmptyColor = new Color(0.25f, 0.25f, 0.25f);
        static readonly Color BurntColor = new Color(0.08f, 0.08f, 0.08f);

        public void Init(Renderer contents)
        {
            potContents = contents;
            var tap = gameObject.AddComponent<Tappable>();
            tap.onTap = OnTapped;
            Clear();
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || (gm.CurrentPhase != Phase.Prep && gm.CurrentPhase != Phase.Service)) return;

            if (State == BurnerState.Cooking)
            {
                timer -= Time.deltaTime;
                UpdateTending();
                if (timer <= 0f) { State = BurnerState.Done; timer = DoneWindow; tend = null; Sfx.Play("food_ready"); }
            }
            else if (State == BurnerState.Done)
            {
                if (!gm.TutorialActive) timer -= Time.deltaTime;   // during the guide a finished dish waits for you
                if (timer <= 0f)
                {
                    State = BurnerState.Burnt;
                    Sfx.Play("burn");
                    if (gm.Builder != null && gm.Builder.Owner != null) gm.Builder.Owner.Emote(OwnerActor.EmoteKind.Droop);
                    gm.Toast(Lang.T("Nasunog ang " + Recipe.name + "!", "The " + Recipe.name + " burned!"));
                }
            }
            UpdateVisual();
        }

        void OnTapped()
        {
            var gm = GameManager.Instance;
            switch (State)
            {
                case BurnerState.Empty:
                    gm.OpenRecipePicker(this);
                    break;
                case BurnerState.Cooking:
                    if (tend != null) { Tend(); break; }
                    gm.Toast(Recipe.name + Lang.T(" niluluto pa... ", " still cooking... ") + Mathf.CeilToInt(timer) + "s");
                    break;
                case BurnerState.Done:
                    gm.Trays[Recipe.id].Add(gm.ServingsPerBatch(Recipe), Stars);
                    Sfx.Play("serve");
                    gm.Toast(Recipe.name + Lang.T(" nasa tray na! (+", " is on the tray! (+") + gm.ServingsPerBatch(Recipe) + ")");
                    Clear();
                    break;
                case BurnerState.Burnt:
                    gm.Toast(Lang.T("Tinapon ang sunog na " + Recipe.name, "Threw out the burnt " + Recipe.name));
                    Clear();
                    break;
            }
        }

        /// <summary>Staff: a finished pot goes to the tray; a burnt one is thrown out.</summary>
        public void CollectToTray()
        {
            if (State == BurnerState.Done || State == BurnerState.Burnt) OnTapped();
        }

        public void StartCooking(RecipeDef r, int stars, bool byStaff = false)
        {
            Recipe = r;
            Stars = stars;
            timer = r.cookSeconds;
            State = BurnerState.Cooking;
            ByStaff = byStaff;
            tend = null;
            nextTendAt = Time.time + Mathf.Clamp(r.cookSeconds * 0.25f, 3f, 6f);
        }

        /// <summary>At closing, anything still cooking or done goes to the tray.</summary>
        public void ForceFinishToTray()
        {
            if ((State == BurnerState.Cooking || State == BurnerState.Done) && Recipe != null)
                GameManager.Instance.Trays[Recipe.id].Add(GameManager.Instance.ServingsPerBatch(Recipe), Stars);
            Clear();
        }

        void Clear()
        {
            State = BurnerState.Empty;
            Recipe = null;
            Stars = 0;
            timer = 0f;
            tend = null;
            ByStaff = false;
            UpdateVisual();
        }

        void UpdateVisual()
        {
            if (potContents == null) return;
            potContents.enabled = State != BurnerState.Empty;
            switch (State)
            {
                case BurnerState.Empty: potContents.material.color = EmptyColor; break;
                case BurnerState.Cooking:
                    // Gentle pulse while cooking
                    float k = 0.75f + 0.25f * Mathf.Sin(Time.time * 6f);
                    potContents.material.color = Recipe.color * k;
                    break;
                case BurnerState.Done:
                    // Flash faster as it gets close to burning
                    float speed = Mathf.Lerp(18f, 4f, timer / DoneWindow);
                    potContents.material.color = Mathf.Sin(Time.time * speed) > 0f ? Recipe.color : Color.white;
                    break;
                case BurnerState.Burnt: potContents.material.color = BurntColor; break;
            }
        }

        public void DrawLabel()
        {
            var gm = GameManager.Instance;
            if (gm == null || (State != BurnerState.Empty && Recipe == null)) return;
            if (State != BurnerState.Empty)
            {
                // The dish's picture and name stay over the pot until it's taken off (players forgot what was cooking)
                float total = Recipe.cookSeconds;
                float progress = State == BurnerState.Cooking ? 1f - timer / Mathf.Max(0.1f, total)
                               : State == BurnerState.Done ? timer / DoneWindow : 1f;   // done: the bar runs down to "burnt"
                Vector3 tagAt = transform.position + Vector3.up * Mathf.Max(0.75f, labelHeight * 0.8f);
                gm.PotTag(tagAt, Recipe.id, Recipe.ShortName,
                          progress, State == BurnerState.Cooking ? 1 : State == BurnerState.Done ? 2 : 3, Mathf.CeilToInt(timer));
                if (State == BurnerState.Cooking && tend != null)
                {   // the pot needs you: a pulsing button with what to do and how long you have, drawn after the dish card
                    // and just under it (it used to sit behind the card, where you couldn't read it)
                    float left = Mathf.Max(0f, tendUntil - Time.time);
                    string icon = tend == "sabaw" ? "pot" : tend == "flame" ? "clock" : "pot";
                    float drop = (gm.CompactLabels ? 44f : 56f) + 10f;
                    if (gm.WorldButton(tagAt, icon,
                                       gm.CompactLabels ? "!" : TendText(tend) + "  " + Mathf.CeilToInt(left) + "s",
                                       left < 1.5f ? UiKit.Red : UiKit.Orange, drop))
                        Tend();
                }
                return;
            }
            bool cooksStove = State == BurnerState.Empty && gm.IsStaffStove(this);   // not yours to cook on: say so
            if (gm.CompactLabels)
            {
                // Same height for every stove (the big labels are staggered so they don't overlap; chips don't need that).
                Vector3 at = transform.position + Vector3.up * Mathf.Min(labelHeight, 0.65f);
                switch (State)
                {
                    case BurnerState.Empty:   gm.WorldChip(at, cooksStove ? "staff" : "pot", null, cooksStove ? UiKit.Gray : UiKit.Card); break;   // free stove
                    case BurnerState.Cooking: gm.WorldChip(at, "clock", Mathf.CeilToInt(timer) + "s", UiKit.Orange); break;
                    case BurnerState.Done:    gm.WorldChip(at, "check", Mathf.CeilToInt(timer) + "s", UiKit.Green, true); break;
                    default:                  gm.WorldChip(at, "close", null, UiKit.Red, true); break;               // burnt
                }
                return;
            }
            string text = State switch
            {
                BurnerState.Empty => cooksStove ? Lang.T("Kalan ng\nkusinero", "Cook's\nstove") : Lang.T("Tap para\nmagluto", "Tap to\ncook"),
                BurnerState.Cooking => Recipe.name + "\n" + Mathf.CeilToInt(timer) + "s",
                BurnerState.Done => Recipe.name + Lang.T(" LUTO NA!\nTap! ", " DONE!\nTap! ") + Mathf.CeilToInt(timer) + "s",
                _ => Lang.T("SUNOG!\n(tap para itapon)", "BURNT!\n(tap to clear)"),
            };
            gm.WorldLabel(transform.position + Vector3.up * labelHeight, text, labelWidth, State == BurnerState.Done);
        }
    }
}
