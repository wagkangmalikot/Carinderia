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
                if (timer <= 0f) { State = BurnerState.Done; timer = DoneWindow; Sfx.Play("food_ready"); }
            }
            else if (State == BurnerState.Done)
            {
                timer -= Time.deltaTime;
                if (timer <= 0f)
                {
                    State = BurnerState.Burnt;
                    Sfx.Play("burn");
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

        public void StartCooking(RecipeDef r, int stars)
        {
            Recipe = r;
            Stars = stars;
            timer = r.cookSeconds;
            State = BurnerState.Cooking;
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
                gm.PotTag(transform.position + Vector3.up * Mathf.Max(0.75f, labelHeight * 0.8f), Recipe.id, Recipe.ShortName,
                          progress, State == BurnerState.Cooking ? 1 : State == BurnerState.Done ? 2 : 3, Mathf.CeilToInt(timer));
                return;
            }
            if (gm.CompactLabels)
            {
                // Same height for every stove (the big labels are staggered so they don't overlap; chips don't need that).
                Vector3 at = transform.position + Vector3.up * Mathf.Min(labelHeight, 0.65f);
                switch (State)
                {
                    case BurnerState.Empty:   gm.WorldChip(at, "pot", null, UiKit.Card); break;                     // free stove
                    case BurnerState.Cooking: gm.WorldChip(at, "clock", Mathf.CeilToInt(timer) + "s", UiKit.Orange); break;
                    case BurnerState.Done:    gm.WorldChip(at, "check", Mathf.CeilToInt(timer) + "s", UiKit.Green, true); break;
                    default:                  gm.WorldChip(at, "close", null, UiKit.Red, true); break;               // burnt
                }
                return;
            }
            string text = State switch
            {
                BurnerState.Empty => Lang.T("Tap para\nmagluto", "Tap to\ncook"),
                BurnerState.Cooking => Recipe.name + "\n" + Mathf.CeilToInt(timer) + "s",
                BurnerState.Done => Recipe.name + Lang.T(" LUTO NA!\nTap! ", " DONE!\nTap! ") + Mathf.CeilToInt(timer) + "s",
                _ => Lang.T("SUNOG!\n(tap para itapon)", "BURNT!\n(tap to clear)"),
            };
            gm.WorldLabel(transform.position + Vector3.up * labelHeight, text, labelWidth, State == BurnerState.Done);
        }
    }
}
