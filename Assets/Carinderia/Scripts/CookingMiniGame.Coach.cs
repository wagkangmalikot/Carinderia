using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// The first time you cook a dish: before each new kind of step a card says in plain words what to do, shows the
    /// finger movement, and the timer waits until you tap "Got it". Until you touch the screen, a ghost finger then
    /// does the movement right where you have to do it.
    /// </summary>
    public partial class CookingMiniGame
    {
        bool firstCook;                                   // you've never cooked this dish
        bool coachOpen;                                   // the card is up: everything waits
        bool coachFinger;                                 // show the ghost finger until you try it
        readonly HashSet<Action> coached = new HashSet<Action>();

        public bool CoachOpen => coachOpen;

        void CoachNewCook(int masteryCount)
        {
            firstCook = GameManager.RealisticProgress && masteryCount == 0;
            coachOpen = coachFinger = false;
            coached.Clear();
        }

        void CoachNewStep()
        {
            coachFinger = firstCook;
            coachOpen = firstCook && Cur != null && coached.Add(Cur.act);
        }

        string CoachTitle(Action a)
        {
            switch (a)
            {
                case Action.Chop: return Lang.T("HIWAIN", "CHOP");
                case Action.Fry: return Lang.T("IGISA (i-toss)", "TOSS THE PAN");
                case Action.Stir: return Lang.T("HALUIN", "STIR");
                case Action.Boil: return Lang.T("BANTAYAN ANG APOY", "WATCH THE FLAME");
                case Action.Heat: return Lang.T("PAINITIN ANG MANTIKA", "HEAT THE OIL");
                case Action.Brown: return Lang.T("PAPULAHIN (golden)", "COOK UNTIL GOLDEN");
                case Action.Pour: return Lang.T("MAGBUHOS", "POUR");
                case Action.Sprinkle: return Lang.T("MAGWISIK", "SPRINKLE");
                case Action.Wrap: return Lang.T("IBALOT", "WRAP");
                case Action.Skewer: return Lang.T("ITUHOG", "SKEWER");
                default: return Lang.T("ILAGAY ANG SANGKAP", "ADD THE INGREDIENT");
            }
        }

        /// <summary>When the step is finished, in a few words.</summary>
        string CoachGoal(Action a)
        {
            switch (a)
            {
                case Action.Brown: return Lang.T("Tapikin ang \"Tama na!\" kapag nasa GOLDEN ang guhit.", "Tap \"Done!\" when the marker is in GOLDEN.");
                case Action.Boil:
                case Action.Heat: return Lang.T("Manatili sa berde hanggang mapuno ang berdeng bar sa ibaba.", "Stay in the green until the bar at the bottom is full.");
                case Action.Pour: return Lang.T("Bumitaw kapag sinabing \"Bitaw na!\".", "Lift your finger when it says \"Let go!\".");
                case Action.Add: return Lang.T("Hanapin ang mangkok na may dilaw na bilog.", "Look for the bowl with the yellow ring.");
                default: return Lang.T("Ulitin hanggang mapuno ang berdeng bar sa ibaba.", "Keep going until the bar at the bottom is full.");
            }
        }

        /// <summary>Where the demonstrating finger is, inside an area whose middle is c (scale 1 = the little demo box).
        /// stage is used for the real thing: then it goes to the bowls, the knob and the Done button.</summary>
        Vector2 FingerAt(Action a, Vector2 c, float scale, float t, Rect? stage, out bool down)
        {
            float k = Mathf.Repeat(t / 1.4f, 1f), wave = Mathf.Sin(t * 5f);
            down = true;
            switch (a)
            {
                case Action.Chop: down = k < 0.7f; return c + new Vector2(0f, Mathf.Lerp(-60f, 60f, Mathf.Clamp01(k / 0.7f))) * scale;
                case Action.Wrap: down = k < 0.7f; return c + new Vector2(0f, Mathf.Lerp(60f, -60f, Mathf.Clamp01(k / 0.7f))) * scale;
                case Action.Skewer: down = k < 0.7f; return c + new Vector2(Mathf.Lerp(-90f, 90f, Mathf.Clamp01(k / 0.7f)), 0f) * scale;
                case Action.Fry: return c + new Vector2(wave * 100f, 0f) * scale;
                case Action.Sprinkle: return c + new Vector2(0f, wave * 60f) * scale;
                case Action.Stir: return c + new Vector2(Mathf.Cos(t * 4f) * 90f, Mathf.Sin(t * 4f) * 50f) * scale;
                case Action.Brown:
                    if (stage.HasValue && Cur != null && doneness >= Cur.lo) { down = k < 0.5f; return DoneButton(stage.Value).center; }
                    return c + new Vector2(Mathf.Cos(t * 4f) * 80f, Mathf.Sin(t * 4f) * 45f) * scale;
                case Action.Boil:
                case Action.Heat:
                {
                    if (!stage.HasValue || Cur == null) return c + new Vector2(Mathf.Lerp(-80f, 40f, Mathf.Clamp01(k / 0.7f)), 0f) * scale;
                    var knob = KnobRect(stage.Value);
                    float to = (Cur.lo + Cur.hi) / 2f;
                    return new Vector2(knob.x + knob.width * Mathf.Lerp(heat, to, Mathf.Clamp01(k / 0.7f)), knob.center.y);
                }
                case Action.Pour: down = k < 0.75f; return c;
                default:
                {
                    Vector2 from = c + new Vector2(-90f, 55f) * scale;
                    if (stage.HasValue)
                        for (int i = 0; i < bowls.Count; i++)
                            if (Accepts(bowls[i])) { from = BowlPos(stage.Value, i); break; }
                    down = k < 0.8f;
                    return Vector2.Lerp(from, c, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((k - 0.15f) / 0.6f)));
                }
            }
        }

        static void DrawFinger(Vector2 at, bool down)
        {
            float r = down ? 25f : 33f;
            GUI.Box(new Rect(at.x - r, at.y - r, r * 2f, r * 2f), GUIContent.none,
                    UiKit.Slice(new Color(1f, 1f, 1f, down ? 0.8f : 0.3f), r, 24, new Color(1f, 0.55f, 0.1f, 0.95f), 5f));
            UiKit.DrawIcon(new Rect(at.x - 24f, at.y - r - 50f, 48f, 48f), "point", UiKit.Orange);
        }

        /// <summary>The ghost finger on the real view, until you touch it yourself.</summary>
        void DrawCoachFinger(Rect stage)
        {
            if (!coachFinger || coachOpen) return;
            if (dragging && CurrentAction != Action.Brown) { coachFinger = false; return; }
            if (CurrentAction == Action.Brown && dragging && !InBand(doneness)) return;   // you're doing it; it comes back to point at Done
            var at = FingerAt(CurrentAction, PotCenter(stage), 1f, Time.unscaledTime, stage, out bool down);
            DrawFinger(at, down);
        }

        void DrawCoachCard(Rect view)
        {
            if (!coachOpen) return;
            var a = CurrentAction;
            GUI.Box(view, GUIContent.none, UiKit.Slice(new Color(0.2f, 0.12f, 0.06f, 0.55f), 22f, 22));
            float cw = Mathf.Min(660f, view.width - 24f), ch = Mathf.Min(440f, view.height - 12f);
            var card = new Rect(view.center.x - cw / 2f, view.center.y - ch / 2f, cw, ch);
            DrawCard(card);

            string title = CoachTitle(a);
            GUI.Label(new Rect(card.x, card.y + 10f, cw, 24f), Lang.T("GANITO ANG GAGAWIN", "WHAT TO DO NOW"), UiKit.Label(16, UiKit.Muted, TextAnchor.MiddleCenter, true));
            GUI.Label(new Rect(card.x, card.y + 34f, cw, 44f), title, UiKit.Label(34, UiKit.Orange, TextAnchor.MiddleCenter, true));
            string how = GestureHint(a);
            GUI.Label(new Rect(card.x + 20f, card.y + 82f, cw - 40f, 32f), how,
                      GameManager.FitLabelPublic(UiKit.Label(22, UiKit.Brown, TextAnchor.MiddleCenter, true), how, cw - 40f, 14));

            var demo = new Rect(card.x + 40f, card.y + 120f, cw - 80f, Mathf.Max(90f, ch - 236f));
            GUI.Box(demo, GUIContent.none, UiKit.Slice(UiKit.CardEdge, 18f, 18));
            float scale = Mathf.Min(1f, demo.height / 210f);
            var at = FingerAt(a, demo.center + new Vector2(0f, 20f * scale), scale, Time.unscaledTime, null, out bool down);
            DrawFinger(at, down);

            string goal = CoachGoal(a);
            GUI.Label(new Rect(card.x + 20f, demo.yMax + 6f, cw - 40f, 30f), goal,
                      GameManager.FitLabelPublic(UiKit.Label(18, UiKit.Brown, TextAnchor.MiddleCenter, true), goal, cw - 40f, 12));

            var ok = new Rect(card.center.x - 130f, card.yMax - 70f, 260f, 60f);
            if (GUI.Button(ok, Lang.T("Sige, gets ko!", "Got it!"), UiKit.ButtonH(ok.height, UiKit.Green, 24))) coachOpen = false;
            if (GUI.Button(new Rect(card.x + 14f, card.yMax - 58f, Mathf.Min(150f, ok.x - card.x - 24f), 40f), Lang.T("Laktawan", "Skip tips"),
                           UiKit.ButtonH(40f, UiKit.Gray, 16)))
                coachOpen = coachFinger = firstCook = false;
        }
    }
}
