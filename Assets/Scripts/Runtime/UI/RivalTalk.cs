using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Ink.Runtime;
using Ink.UnityIntegration;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace IronKnuckle.UI
{
    /// <summary>One spoken line: "Speaker: text".</summary>
    public struct TalkLine
    {
        public string speaker;
        public string text;
    }

    /// <summary>Reads the career rivals' pre- and post-fight talk from the ink story (Resources/Story/rivals.ink).</summary>
    public static class RivalStory
    {
        private static InkFile file;

        public static bool Available
        {
            get
            {
                if (file == null) file = Resources.Load<InkFile>("Story/rivals");
                return file != null && file.isCompiled;
            }
        }

        /// <summary>knotPrefix is "pre_", "win_" or "lose_". Returns no lines when the story or knot is missing.</summary>
        public static List<TalkLine> Lines(string knotPrefix, string opponentId, bool rematch, bool flawless, bool knockout)
        {
            var result = new List<TalkLine>();
            if (!Available || string.IsNullOrEmpty(opponentId)) return result;
            try
            {
                var story = new Story(file.storyJson);
                story.variablesState["rematch"] = rematch;
                story.variablesState["flawless"] = flawless;
                story.variablesState["knockout"] = knockout;
                story.ChoosePathString(knotPrefix + opponentId);
                while (story.canContinue)
                {
                    string line = story.Continue().Trim();
                    if (line.Length == 0) continue;
                    int colon = line.IndexOf(':');
                    result.Add(colon > 0 && colon < 24
                        ? new TalkLine { speaker = line.Substring(0, colon).Trim().ToUpperInvariant(), text = line.Substring(colon + 1).Trim() }
                        : new TalkLine { speaker = "", text = line });
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[RivalStory] " + knotPrefix + opponentId + ": " + ex.Message);
                result.Clear();
            }
            return result;
        }
    }

    /// <summary>
    /// Pre-fight dialogue box with a typewriter effect. Tap, click, Space/Enter or the gamepad A button finishes
    /// the line, then moves to the next one. Built with UniTask so it can simply be awaited.
    /// </summary>
    public class RivalTalkUI : MonoBehaviour
    {
        private Text speakerText;
        private Text bodyText;
        private Text hintText;

        public static UniTask Play(IList<TalkLine> lines)
        {
            if (lines == null || lines.Count == 0) return UniTask.CompletedTask;
            var go = new GameObject("[RivalTalk]");
            var ui = go.AddComponent<RivalTalkUI>();
            ui.Build();
            return ui.Run(lines);
        }

        private void Build()
        {
            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 400;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var box = NewImage("Box", canvasGo.transform, new Color(0.04f, 0.05f, 0.09f, 0.88f));
            var rt = box.rectTransform;
            rt.anchorMin = new Vector2(0.14f, 0.05f);
            rt.anchorMax = new Vector2(0.86f, 0.26f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var edge = NewImage("Edge", box.transform, new Color(1f, 0.62f, 0.15f, 1f));
            edge.rectTransform.anchorMin = new Vector2(0f, 0f);
            edge.rectTransform.anchorMax = new Vector2(0f, 1f);
            edge.rectTransform.sizeDelta = new Vector2(8f, 0f);
            edge.rectTransform.pivot = new Vector2(0f, 0.5f);
            edge.rectTransform.anchoredPosition = Vector2.zero;

            speakerText = NewText("Speaker", box.transform, font, 34, FontStyle.Bold, new Color(1f, 0.74f, 0.25f), TextAnchor.UpperLeft);
            Stretch(speakerText.rectTransform, 0.03f, 0.62f, 0.97f, 0.96f);
            bodyText = NewText("Body", box.transform, font, 40, FontStyle.Normal, Color.white, TextAnchor.UpperLeft);
            Stretch(bodyText.rectTransform, 0.03f, 0.12f, 0.97f, 0.66f);
            hintText = NewText("Hint", box.transform, font, 24, FontStyle.Italic, new Color(1f, 1f, 1f, 0.55f), TextAnchor.LowerRight);
            Stretch(hintText.rectTransform, 0.5f, 0.02f, 0.98f, 0.24f);
            hintText.text = "TAP TO CONTINUE";
        }

        private async UniTask Run(IList<TalkLine> lines)
        {
            var token = this.GetCancellationTokenOnDestroy();
            await UniTask.Yield(PlayerLoopTiming.Update, token); // swallow the press that started the fight
            for (int i = 0; i < lines.Count; i++)
            {
                speakerText.text = lines[i].speaker;
                hintText.text = i == lines.Count - 1 ? "TAP TO FIGHT" : "TAP TO CONTINUE";
                string full = lines[i].text;
                bodyText.text = "";
                bool skipped = false;
                for (int c = 1; c <= full.Length && !skipped; c++)
                {
                    bodyText.text = full.Substring(0, c);
                    float until = Time.unscaledTime + 0.022f;
                    while (Time.unscaledTime < until)
                    {
                        if (PressedAdvance()) { skipped = true; break; }
                        await UniTask.Yield(PlayerLoopTiming.Update, token);
                    }
                }
                bodyText.text = full;
                await UniTask.Yield(PlayerLoopTiming.Update, token);
                while (!PressedAdvance()) await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
            Destroy(gameObject);
        }

        private static bool PressedAdvance()
        {
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) return true;
            var kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)) return true;
            var pad = Gamepad.current;
            return pad != null && pad.buttonSouth.wasPressedThisFrame;
        }

        private static Image NewImage(string n, Transform parent, Color c)
        {
            var go = new GameObject(n);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        private static Text NewText(string n, Transform parent, Font font, int size, FontStyle style, Color c, TextAnchor anchor)
        {
            var go = new GameObject(n);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = c;
            t.alignment = anchor;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        private static void Stretch(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
