using UnityEngine;
using UnityEngine.UI;

namespace Voss.UI
{
    /// <summary>Full-screen black card for narrated story text (prologue, scene transitions). Sits under the fade.</summary>
    public class StoryPanel
    {
        private readonly GameObject root;
        private readonly Text text;
        private readonly Text hint;

        public bool IsOpen => root.activeSelf;

        public StoryPanel(Transform parent)
        {
            var panel = UIFactory.Panel(parent, "StoryPanel", Color.black);
            panel.GetComponent<Image>().raycastTarget = false;
            root = panel.gameObject;

            text = UIFactory.Label(panel, "StoryText", "", 34, UIFactory.Ink, TextAnchor.MiddleCenter, FontStyle.Normal);
            UIFactory.Center(text.rectTransform, new Vector2(1300f, 320f));

            hint = UIFactory.Label(panel, "SkipHint", "", 15, UIFactory.Dim, TextAnchor.LowerRight);
            UIFactory.Place(hint.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 30f), new Vector2(400f, 30f));

            // Briefing page: a title, a short rule, and the instructions as a left-aligned column.
            var brief = UIFactory.Empty(panel, "Briefing");
            UIFactory.Center(brief, new Vector2(1100f, 820f));
            briefing = brief.gameObject;
            briefingGroup = briefing.AddComponent<CanvasGroup>();
            briefingGroup.blocksRaycasts = false;
            briefTitle = UIFactory.Label(brief, "Title", "", 40, UIFactory.Brass, TextAnchor.UpperCenter, FontStyle.Bold);
            UIFactory.Place(briefTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1100f, 60f));
            var rule = UIFactory.Panel(brief, "Rule", new Color(UIFactory.Brass.r, UIFactory.Brass.g, UIFactory.Brass.b, 0.5f), false);
            UIFactory.Place(rule, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(520f, 1f));
            rule.GetComponent<Image>().raycastTarget = false;
            briefBody = UIFactory.Label(brief, "Body", "", 25, UIFactory.Ink, TextAnchor.UpperLeft);
            UIFactory.Place(briefBody.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(1000f, 650f));
            briefBody.lineSpacing = 1.15f;
            briefBody.resizeTextForBestFit = true;
            briefBody.resizeTextMinSize = 16;
            briefBody.resizeTextMaxSize = 25;
            briefContinue = UIFactory.Label(brief, "Continue", "", 20, UIFactory.Brass, TextAnchor.LowerCenter, FontStyle.Italic);
            UIFactory.Place(briefContinue.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1000f, 40f));
            briefing.SetActive(false);

            root.SetActive(false);
        }

        private readonly GameObject briefing;
        private readonly CanvasGroup briefingGroup;
        private readonly Text briefTitle, briefBody, briefContinue;

        public void Open(string skipHint)
        {
            SetText(string.Empty, 0f);
            HideBriefing();
            hint.text = skipHint ?? string.Empty;
            root.SetActive(true);
        }

        /// <summary>Shows the briefing page (title, instructions, how to continue) at the given opacity.</summary>
        public void ShowBriefing(string title, string body, string continueHint, float alpha)
        {
            briefTitle.text = title ?? string.Empty;
            briefBody.text = body ?? string.Empty;
            briefContinue.text = continueHint ?? string.Empty;
            hint.text = string.Empty;
            briefingGroup.alpha = Mathf.Clamp01(alpha);
            briefing.SetActive(true);
        }

        public void HideBriefing() { briefing.SetActive(false); }

        public void Close()
        {
            HideBriefing();
            root.SetActive(false);
        }

        public void SetText(string value, float alpha)
        {
            text.text = value ?? string.Empty;
            var c = text.color;
            c.a = Mathf.Clamp01(alpha);
            text.color = c;
        }
    }
}
