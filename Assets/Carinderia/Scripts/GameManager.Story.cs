using System;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Little story scenes: movie bars top and bottom, and a talk box at the bottom with the speaker's name, a round
    /// picture, big text and a Next button. The last line can offer choices. A line can wait for something in the
    /// world (say, Mang Kanor walking up to the counter) before it shows.
    /// </summary>
    public partial class GameManager
    {
        public class StoryLine
        {
            public string speaker;          // null = narrator
            public string fil, en;
            public string icon = "store";
            public Color color = UiKit.Orange;
            public Func<bool> waitFor;      // not shown until this is true
        }

        public class StoryChoice
        {
            public string fil, en;
            public Color color = UiKit.Green;
            public Action act;              // may start a follow-up story
        }

        StoryLine[] storyLines;
        StoryChoice[] storyChoices;
        Action storyOnEnd;
        int storyIndex, storyVersion;
        float storyLineShownAt;

        public bool StoryActive => ActiveModal == Modal.Story && storyLines != null;
        public int StoryLineIndex => storyIndex;
        public int StoryLineCount => storyLines?.Length ?? 0;
        public bool StoryShowingChoices => StoryActive && storyIndex == storyLines.Length - 1 && storyChoices != null && StoryLineReady;
        public string StoryCurrentText => StoryActive ? storyLines[storyIndex].en : null;
        bool StoryLineReady => storyLines[storyIndex].waitFor == null || storyLines[storyIndex].waitFor();

        public void StartStory(StoryLine[] lines, StoryChoice[] choices = null, Action onEnd = null)
        {
            storyLines = lines;
            storyChoices = choices;
            storyOnEnd = onEnd;
            storyIndex = 0;
            storyVersion++;
            storyLineShownAt = Time.unscaledTime;
            settingsOpen = false;
            ActiveModal = Modal.Story;
        }

        public void StoryNext()
        {
            if (!StoryActive || !StoryLineReady) return;
            if (storyIndex < storyLines.Length - 1)
            {
                storyIndex++;
                storyLineShownAt = Time.unscaledTime;
                Sfx.Play("tap");
                return;
            }
            if (storyChoices == null) EndStory();
        }

        public void StoryChoose(int i)
        {
            if (!StoryShowingChoices || i < 0 || i >= storyChoices.Length) return;
            Sfx.Play("tap");
            var c = storyChoices[i];
            int v = storyVersion;
            var end = storyOnEnd;
            storyOnEnd = null;
            c.act?.Invoke();
            if (storyVersion == v)          // the choice didn't start a follow-up: the scene is over
            {
                storyLines = null; storyChoices = null;
                if (ActiveModal == Modal.Story) ActiveModal = Modal.None;
                end?.Invoke();
            }
            else if (storyOnEnd == null) storyOnEnd = end;   // follow-up inherits the scene's ending
        }

        void EndStory()
        {
            storyLines = null; storyChoices = null;
            if (ActiveModal == Modal.Story) ActiveModal = Modal.None;
            var a = storyOnEnd;
            storyOnEnd = null;
            a?.Invoke();
        }

        void DrawStory(float w)
        {
            if (storyLines == null) { ActiveModal = Modal.None; return; }
            var line = storyLines[storyIndex];
            bool ready = StoryLineReady;

            // Movie bars
            var bar = UiKit.Slice(new Color(0.08f, 0.05f, 0.03f, 0.88f), 2f, 2);
            GUI.Box(new Rect(-2000f, -2000f, w + 4000f, 2000f + 44f), GUIContent.none, bar);
            GUI.Box(new Rect(-2000f, VirtualHeight - 30f, w + 4000f, 2000f), GUIContent.none, bar);

            bool choices = ready && storyIndex == storyLines.Length - 1 && storyChoices != null;
            float bw = Mathf.Min(1060f, w - 60f);
            float sideW = choices ? 330f : 190f;
            var body = UiKit.Label(27, UiKit.Brown, TextAnchor.MiddleLeft, true);
            body.wordWrap = true;
            float pic = 96f;
            float textW = bw - 24f - pic - 20f - sideW - 24f;
            string text = ready ? Lang.T(line.fil, line.en) : "...";
            float textH = body.CalcHeight(new GUIContent(text), textW);
            float choiceH = choices ? storyChoices.Length * 66f + 20f : 0f;
            float bh = Mathf.Max(170f, Mathf.Max(textH + 56f, choiceH));
            var box = new Rect(w / 2f - bw / 2f, VirtualHeight - 30f - 14f - bh, bw, bh);
            GUI.Box(box, GUIContent.none, UiKit.Slice(UiKit.Card, 26f, 28, UiKit.CardEdge, 4f));

            // Name tag on the top edge
            string who = line.speaker ?? Lang.T("Kuwento", "Story");
            var nameStyle = UiKit.Label(22, Color.white, TextAnchor.MiddleCenter, true);
            float nw = nameStyle.CalcSize(new GUIContent(who)).x + 40f;
            var tag = new Rect(box.x + 24f + pic + 10f, box.y - 22f, nw, 42f);
            GUI.Box(tag, GUIContent.none, UiKit.Slice(line.color, 21f, 22));
            GUI.Label(tag, who, nameStyle);

            // Picture
            var circle = new Rect(box.x + 22f, box.y + (bh - pic) / 2f, pic, pic);
            GUI.Box(circle, GUIContent.none, UiKit.Slice(line.color, pic / 2f, Mathf.RoundToInt(pic / 2f)));
            UiKit.DrawIcon(new Rect(circle.x + pic * 0.2f, circle.y + pic * 0.2f, pic * 0.6f, pic * 0.6f), line.icon ?? "store", Color.white);

            // Text: a quick type-on so it feels like talking (any tap shows it all)
            if (ready)
            {
                int shown = Mathf.Clamp(Mathf.FloorToInt((Time.unscaledTime - storyLineShownAt) * 60f), 0, text.Length);
                GUI.Label(new Rect(circle.xMax + 20f, box.y + 18f, textW, bh - 36f), text.Substring(0, shown), body);
            }
            else GUI.Label(new Rect(circle.xMax + 20f, box.y + 18f, textW, bh - 36f), text, UiKit.Label(40, UiKit.Muted, TextAnchor.MiddleLeft, true));

            float sx = box.xMax - sideW - 18f;
            if (choices)
            {
                float cy = box.y + (bh - storyChoices.Length * 66f + 6f) / 2f;
                for (int i = 0; i < storyChoices.Length; i++)
                {
                    var c = storyChoices[i];
                    if (GUI.Button(new Rect(sx, cy + i * 66f, sideW, 60f), Lang.T(c.fil, c.en), UiKit.ButtonH(60f, c.color, 21)))
                    {
                        StoryChoose(i);   // may end the scene and clear the choices: stop drawing them
                        break;
                    }
                }
            }
            else if (ready)
            {
                bool typing = Time.unscaledTime - storyLineShownAt < text.Length / 60f;
                if (GUI.Button(new Rect(sx, box.y + (bh - 72f) / 2f, sideW, 72f), Lang.T("Sige ›", "Next ›"), UiKit.Button(UiKit.Green, 26)))
                {
                    if (typing) storyLineShownAt = -999f;   // first tap finishes the sentence
                    else StoryNext();
                }
            }
        }
    }
}
