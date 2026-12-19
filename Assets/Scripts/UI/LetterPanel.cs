using System;
using UnityEngine;
using UnityEngine.UI;
using Voss.Audio;
using Voss.Core;

namespace Voss.UI
{
    /// <summary>
    /// Reading view for Voss's letters. Hierarchy, top to bottom: the envelope / letter, the written
    /// content on the paper, and - separately, below the paper and never over it - a quiet command bar.
    /// The opening letter arrives folded (its envelope was opened on the table) and unfolds; the cards
    /// found in the laboratory (READ, BACKWARDS) arrive as a closed envelope that opens on screen: the
    /// seal breaks, the flap turns back, the folded letter rises out and opens to full size. Any
    /// key skips the animation. Text is never stretched: the sheet keeps one proportion for every letter.
    /// </summary>
    public class LetterPanel
    {
        private static readonly Vector2 SheetSize = new Vector2(640f, 860f);
        private static readonly Vector2 EnvelopeSize = new Vector2(600f, 380f);
        // Voss's envelopes are black, but on the dark backdrop they need a lighter charcoal and a brass
        // edge to read as an object at all.
        private static readonly Color EnvelopeColor = new Color(0.17f, 0.16f, 0.17f, 1f);
        private static readonly Color EnvelopeEdge = new Color(0.1f, 0.095f, 0.1f, 1f);
        private static readonly Color FlapColor = new Color(0.21f, 0.2f, 0.21f, 1f);
        private static readonly Color SealColor = new Color(0.62f, 0.07f, 0.06f, 1f);

        private enum Mode { Letter, Card }

        private readonly GameObject root;
        private readonly RectTransform stage;
        private readonly RectTransform envelope;
        private readonly RectTransform envBack;
        private readonly RectTransform folded;
        private readonly RectTransform pocket;
        private readonly RectTransform flap;
        private readonly CanvasGroup envelopeGroup;
        private readonly Image seal;
        private readonly Text sealMark;
        private readonly RectTransform paper;
        private readonly CanvasGroup contentGroup;
        private readonly Text body;
        private readonly Text word;
        private readonly GameObject ticket;
        private readonly CanvasGroup barGroup;
        private readonly Text barHint;
        private readonly Text primaryLabel;
        private readonly GameObject secondary;

        private Mode mode;
        private Action onTake;
        private float t;
        private bool animating;
        private int openedFrame;

        public bool IsOpen => root.activeSelf;
        public bool IsAnimating => IsOpen && animating;

        public LetterPanel(Transform parent)
        {
            var backdrop = UIFactory.Panel(parent, "LetterPanel", new Color(0f, 0f, 0f, 0.8f));
            root = backdrop.gameObject;

            // 1. Envelope and letter, centred a little above the middle to leave room for the bar.
            stage = UIFactory.Empty(backdrop, "Stage");
            UIFactory.Center(stage, SheetSize, new Vector2(0f, 46f));

            envelope = UIFactory.Empty(stage, "Envelope");
            UIFactory.Center(envelope, EnvelopeSize, new Vector2(0f, -120f));
            envelopeGroup = envelope.gameObject.AddComponent<CanvasGroup>();
            envelopeGroup.blocksRaycasts = false;
            envBack = UIFactory.Panel(envelope, "Back", EnvelopeEdge, true);
            AddEdge(envBack);

            // 2. The sheet: aged paper with a darker margin, the content, and (for the first letter) the ticket.
            paper = UIFactory.Panel(stage, "Paper", new Color(0.5f, 0.43f, 0.31f, 1f), false);
            UIFactory.Center(paper, SheetSize);
            var edge = paper.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(0.16f, 0.1f, 0.06f, 1f);
            edge.effectDistance = new Vector2(2f, -2f);
            var shadow = paper.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
            shadow.effectDistance = new Vector2(10f, -10f);
            var inner = UIFactory.Panel(paper, "Inner", new Color(0.64f, 0.56f, 0.42f, 1f), false);
            UIFactory.Stretch(inner, 18f);
            inner.GetComponent<Image>().raycastTarget = false;
            // A fold line across the middle: it was folded to fit the envelope.
            var fold = UIFactory.Panel(inner, "Fold", new Color(0.45f, 0.38f, 0.27f, 0.35f), false);
            UIFactory.Place(fold, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(SheetSize.x - 36f, 2f));
            fold.GetComponent<Image>().raycastTarget = false;

            var content = UIFactory.Empty(inner, "Content");
            UIFactory.Stretch(content);
            contentGroup = content.gameObject.AddComponent<CanvasGroup>();
            contentGroup.blocksRaycasts = false;
            var crest = UIFactory.Label(content, "Crest", "V", 56, new Color(0.42f, 0.06f, 0.05f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(crest.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(120f, 70f));

            body = UIFactory.Label(content, "Body", "", 30, new Color(0.12f, 0.075f, 0.045f), TextAnchor.UpperLeft, FontStyle.Italic);
            // Natural margins: 48 px either side, well clear of the darker border.
            UIFactory.Place(body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(SheetSize.x - 36f - 96f, 520f));
            body.lineSpacing = 1.1f;
            body.resizeTextForBestFit = true;
            body.resizeTextMinSize = 22;
            body.resizeTextMaxSize = 30;

            word = UIFactory.Label(content, "Word", "", 92, new Color(0.11f, 0.07f, 0.045f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(word.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(SheetSize.x - 36f - 96f, 200f));
            word.resizeTextForBestFit = true;
            word.resizeTextMinSize = 40;
            word.resizeTextMaxSize = 92;

            var tk = UIFactory.Panel(content, "Ticket", new Color(0.84f, 0.77f, 0.58f, 1f), false);
            UIFactory.Place(tk, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 36f), new Vector2(270f, 108f));
            tk.localRotation = Quaternion.Euler(0f, 0f, 4f);
            tk.gameObject.AddComponent<Outline>().effectColor = new Color(0.3f, 0.2f, 0.1f, 0.8f);
            var admit = UIFactory.Label(tk, "Admit", "VOSS  -  PRIVATE PERFORMANCE", 14, new Color(0.25f, 0.15f, 0.08f), TextAnchor.UpperCenter, FontStyle.Bold);
            UIFactory.Place(admit.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(260f, 24f));
            var number = UIFactory.Label(tk, "Number", "7314", 50, new Color(0.12f, 0.07f, 0.04f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(number.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(260f, 72f));
            ticket = tk.gameObject;

            // The folded letter inside the envelope: its own small sheet (the full-size paper only appears
            // once it opens), so nothing is squashed and the layering inside the envelope never changes:
            // Back, [Flap when open], Folded, Pocket, [Flap when closed].
            folded = UIFactory.Panel(envelope, "Folded", new Color(0.62f, 0.54f, 0.4f, 1f), false);
            UIFactory.Place(folded, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(EnvelopeSize.x - 70f, EnvelopeSize.y - 60f));
            folded.GetComponent<Image>().raycastTarget = false;
            var foldedEdge = folded.gameObject.AddComponent<Outline>();
            foldedEdge.effectColor = new Color(0.3f, 0.22f, 0.13f, 1f);
            foldedEdge.effectDistance = new Vector2(2f, -2f);
            var crease = UIFactory.Panel(folded, "Crease", new Color(0.45f, 0.38f, 0.27f, 0.6f), false);
            UIFactory.Place(crease, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(EnvelopeSize.x - 70f, 2f));
            crease.GetComponent<Image>().raycastTarget = false;

            // The envelope's front pocket: drawn over the folded letter while it is inside.
            pocket = UIFactory.Panel(envelope, "Pocket", EnvelopeColor, false);
            UIFactory.Place(pocket, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(EnvelopeSize.x, EnvelopeSize.y * 0.86f));
            pocket.GetComponent<Image>().raycastTarget = false;
            AddEdge(pocket);
            foreach (float side in new[] { -1f, 1f })
            {
                // The two diagonal folds of the pocket, from the bottom corners to the middle.
                var seam = UIFactory.Panel(pocket, "Seam", new Color(0.29f, 0.27f, 0.27f, 1f), false);
                UIFactory.Place(seam, new Vector2(0.5f + side * 0.25f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -36f), new Vector2(3f, 330f));
                seam.localRotation = Quaternion.Euler(0f, 0f, side * 58f);
                seam.GetComponent<Image>().raycastTarget = false;
            }
            pocket.gameObject.AddComponent<RectMask2D>();
            flap = UIFactory.Empty(envelope, "Flap");
            UIFactory.Place(flap, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(EnvelopeSize.x, EnvelopeSize.y * 0.56f));
            var flapImage = flap.gameObject.AddComponent<Image>();
            flapImage.sprite = Triangle();
            flapImage.color = FlapColor;
            flapImage.raycastTarget = false;
            var flapEdge = flap.gameObject.AddComponent<Outline>();
            flapEdge.effectColor = new Color(UIFactory.Brass.r, UIFactory.Brass.g, UIFactory.Brass.b, 0.45f);
            flapEdge.effectDistance = new Vector2(1.5f, -1.5f);
            var sealRt = UIFactory.Panel(flap, "Seal", SealColor, false);
            UIFactory.Place(sealRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 12f), new Vector2(64f, 64f));
            seal = sealRt.GetComponent<Image>();
            seal.sprite = Circle();
            seal.raycastTarget = false;
            sealMark = UIFactory.Label(sealRt, "V", "V", 30, new Color(0.25f, 0.02f, 0.02f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Stretch(sealMark.rectTransform);

            // 3. The command bar: below the sheet, on the dark backdrop, never on the paper.
            var bar = UIFactory.Empty(backdrop, "CommandBar");
            UIFactory.Place(bar, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(900f, 58f));
            barGroup = bar.gameObject.AddComponent<CanvasGroup>();
            var rule = UIFactory.Panel(bar, "Rule", new Color(UIFactory.Brass.r, UIFactory.Brass.g, UIFactory.Brass.b, 0.35f), false);
            UIFactory.Place(rule, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(900f, 1f));
            rule.GetComponent<Image>().raycastTarget = false;
            barHint = UIFactory.Label(bar, "Hint", "", 17, UIFactory.Dim, TextAnchor.MiddleLeft, FontStyle.Italic);
            UIFactory.Place(barHint.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, -4f), new Vector2(420f, 40f));
            var primary = UIFactory.Button(bar, "Primary", "", 19, Primary, new Color(0.08f, 0.06f, 0.05f, 0.95f));
            UIFactory.Place(primary.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -4f), new Vector2(250f, 42f));
            primaryLabel = primary.GetComponentInChildren<Text>();
            var close = UIFactory.Button(bar, "Secondary", VossInput.Hint("[Esc]  Close", "CLOSE"), 19, Primary, new Color(0.08f, 0.06f, 0.05f, 0.95f));
            UIFactory.Place(close.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-266f, -4f), new Vector2(190f, 42f));
            secondary = close.gameObject;

            root.SetActive(false);
        }

        /// <summary>The letter from the table: arrives folded (its envelope is already open) and unfolds.</summary>
        public void Open(string text, Action take)
        {
            mode = Mode.Letter;
            body.text = text;
            body.rectTransform.anchoredPosition = new Vector2(0f, -104f);
            body.alignment = TextAnchor.UpperLeft;
            word.text = string.Empty;
            body.gameObject.SetActive(true);
            word.gameObject.SetActive(false);
            ticket.SetActive(true);
            barHint.text = "Read as long as you like.";
            primaryLabel.text = VossInput.Hint("[Enter]  Take Letter", "TAKE LETTER");
            secondary.SetActive(false);
            Begin(take, false);
        }

        /// <summary>
        /// A letter that still lies in its closed envelope (the READ and BACKWARDS letters). The content
        /// is shown exactly as given. With <paramref name="animate"/> false (read again later) the sheet
        /// simply unfolds.
        /// </summary>
        public void OpenEnvelope(string content, Action closed, bool animate = true)
        {
            mode = Mode.Card;
            // "WORD\n\nmessage": the word is set large at the top, Voss's message beneath it.
            SplitCard(content, out string title, out string message);
            word.text = title;
            body.text = message;
            bool hasMessage = message.Length > 0;
            body.gameObject.SetActive(hasMessage);
            word.gameObject.SetActive(true);
            word.rectTransform.anchoredPosition = hasMessage ? new Vector2(0f, 250f) : new Vector2(0f, 10f);
            word.rectTransform.sizeDelta = new Vector2(SheetSize.x - 36f - 96f, hasMessage ? 140f : 200f);
            body.rectTransform.anchoredPosition = hasMessage ? new Vector2(0f, -250f) : new Vector2(0f, -104f);
            body.alignment = TextAnchor.UpperCenter;
            ticket.SetActive(false);
            barHint.text = string.Empty;
            primaryLabel.text = VossInput.Hint("[E]  Put Away", "PUT AWAY");
            secondary.SetActive(true);
            Begin(closed, animate);
        }

        private bool withEnvelope;

        private void Begin(Action callback, bool envelopeFirst)
        {
            onTake = callback;
            withEnvelope = envelopeFirst;
            t = 0f;
            animating = true;
            openedFrame = Time.frameCount;
            root.SetActive(true);
            Apply();
        }

        public void Close() { root.SetActive(false); animating = false; }

        // Timeline (seconds). With the envelope: appear, seal breaks, flap turns back, folded letter
        // rises, envelope sinks away while the letter opens. Without: the folded letter just opens.
        private const float Appear = 0.35f, SealBreak = 0.6f, FlapEnd = 1.15f, RiseEnd = 1.75f, OpenEnd = 2.4f;
        private const float UnfoldOnly = 0.6f;

        private float Duration => withEnvelope ? OpenEnd : UnfoldOnly;

        private void Apply()
        {
            float D(float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));
            const float foldedHeight = 0.4f;
            Vector2 envPos = new Vector2(0f, -120f);
            if (withEnvelope)
            {
                envelope.gameObject.SetActive(t < OpenEnd);
                float appear = D(0f, Appear);
                float sink = D(RiseEnd, OpenEnd);
                envelopeGroup.alpha = appear * (1f - sink);
                envelope.anchoredPosition = envPos + new Vector2(0f, -30f * (1f - appear) - 260f * sink);
                envelope.localScale = Vector3.one * (0.94f + 0.06f * appear);

                float sealGone = D(Appear, SealBreak);
                seal.color = new Color(SealColor.r, SealColor.g, SealColor.b, 1f - sealGone);
                sealMark.color = new Color(0.25f, 0.02f, 0.02f, 1f - sealGone);
                seal.rectTransform.localScale = Vector3.one * (1f + 0.25f * sealGone);

                // The flap turns back about its hinge (the top edge); past halfway it is behind the letter.
                // Layer order is set absolutely every frame (never relative to a moving sibling).
                float flapK = D(SealBreak, FlapEnd);
                flap.localRotation = Quaternion.Euler(180f * flapK, 0f, 0f);
                bool flapBehind = flapK > 0.5f;
                envBack.SetSiblingIndex(0);
                if (flapBehind) { flap.SetSiblingIndex(1); folded.SetSiblingIndex(2); pocket.SetSiblingIndex(3); }
                else { folded.SetSiblingIndex(1); pocket.SetSiblingIndex(2); flap.SetSiblingIndex(3); }

                // The folded letter rises out of the pocket; then the full sheet takes its place and opens.
                float rise = D(FlapEnd, RiseEnd);
                float open = D(RiseEnd, OpenEnd);
                folded.gameObject.SetActive(open <= 0f);
                folded.anchoredPosition = new Vector2(0f, Mathf.Lerp(-30f, 200f, rise));
                paper.gameObject.SetActive(open > 0f);
                paper.SetParent(stage, false);
                paper.SetAsLastSibling();
                Vector2 start = envPos + new Vector2(0f, 200f);
                Vector2 startScale = new Vector2((EnvelopeSize.x - 70f) / SheetSize.x, (EnvelopeSize.y - 60f) / SheetSize.y);
                paper.anchoredPosition = Vector2.Lerp(start, Vector2.zero, open);
                paper.localScale = new Vector3(Mathf.Lerp(startScale.x, 1f, open), Mathf.Lerp(startScale.y, 1f, open), 1f);
                contentGroup.alpha = D(RiseEnd + 0.25f, OpenEnd);
            }
            else
            {
                envelope.gameObject.SetActive(false);
                paper.gameObject.SetActive(true);
                paper.SetParent(stage, false);
                paper.SetAsLastSibling();
                float open = D(0f, UnfoldOnly);
                paper.anchoredPosition = new Vector2(0f, -30f * (1f - open));
                paper.localScale = new Vector3(Mathf.Lerp(0.92f, 1f, open), Mathf.Lerp(foldedHeight, 1f, open), 1f);
                contentGroup.alpha = D(UnfoldOnly * 0.4f, UnfoldOnly);
            }
            barGroup.alpha = D(Duration - 0.25f, Duration + 0.2f);
            barGroup.interactable = barGroup.blocksRaycasts = !animating;
        }

        /// <summary>Animation and keys: Enter takes the first letter; E, Enter or Esc put a card letter away.</summary>
        public void Update()
        {
            if (!IsOpen) return;
            bool fresh = Time.frameCount <= openedFrame + 1; // the key that opened it is not also a command
            if (animating)
            {
                t += Time.unscaledDeltaTime;
                if (!fresh && t > 0.2f && (VossInput.SkipPressed() || VossInput.InteractPressed())) t = Duration;
                if (t >= Duration + 0.2f) { t = Duration + 0.2f; animating = false; }
                Apply();
                return;
            }
            if (fresh) return;
            if (mode == Mode.Letter)
            {
                if (VossInput.SkipPressed()) Primary();
            }
            else if (VossInput.SkipPressed() || VossInput.InteractPressed() || VossInput.BackPressed()) Primary();
        }

        private void Primary()
        {
            if (!IsOpen || animating) return;
            GameManager.Instance?.Audio.Play(SfxId.Paper, 0.8f);
            root.SetActive(false);
            var cb = onTake;
            onTake = null;
            cb?.Invoke();
        }

        /// <summary>Splits "WORD\n\nmessage" into the word and the message (the message may be empty).</summary>
        public static void SplitCard(string content, out string title, out string message)
        {
            content = (content ?? string.Empty).Replace("\r", string.Empty);
            int cut = content.IndexOf("\n\n", StringComparison.Ordinal);
            title = (cut < 0 ? content : content.Substring(0, cut)).Trim();
            message = cut < 0 ? string.Empty : content.Substring(cut + 2).Trim();
        }

        /// <summary>A thin brass rim so the dark envelope reads against the dark backdrop.</summary>
        private static void AddEdge(RectTransform rt)
        {
            var o = rt.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(UIFactory.Brass.r, UIFactory.Brass.g, UIFactory.Brass.b, 0.55f);
            o.effectDistance = new Vector2(1.5f, -1.5f);
        }

        // ---------------------------------------------------------------- sprites

        private static Sprite triangle, circle;

        /// <summary>A downward-pointing triangle (the envelope flap), drawn once.</summary>
        private static Sprite Triangle()
        {
            if (triangle != null) return triangle;
            const int w = 256, h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    // Apex at the bottom centre, base along the top edge; 1 px soft edge.
                    float half = (y + 0.5f) / h * (w * 0.5f);
                    float d = half - Mathf.Abs(x + 0.5f - w * 0.5f);
                    byte a = (byte)(Mathf.Clamp01(d) * 255f);
                    px[y * w + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px);
            tex.Apply();
            triangle = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 1f), 100f);
            return triangle;
        }

        private static Sprite Circle()
        {
            if (circle != null) return circle;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = n * 0.5f - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(d) * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return circle;
        }
    }

    /// <summary>Small, quiet current-objective line in the top-left corner.</summary>
    public class ObjectiveHud
    {
        private readonly GameObject root;
        private readonly Text text;
        private readonly CanvasGroup group;
        private float target;

        public ObjectiveHud(Transform parent)
        {
            var r = UIFactory.Empty(parent, "Objective");
            UIFactory.Place(r, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -32f), new Vector2(620f, 70f));
            root = r.gameObject;
            group = root.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var bar = UIFactory.Panel(r, "Bar", new Color(0.82f, 0.13f, 0.1f, 0.9f), false);
            bar.GetComponent<Image>().raycastTarget = false;
            UIFactory.Place(bar, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -4f), new Vector2(3f, 52f));
            var label = UIFactory.Label(r, "Label", "OBJECTIVE", 14, UIFactory.Brass, TextAnchor.UpperLeft, FontStyle.Bold);
            UIFactory.Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -2f), new Vector2(600f, 22f));
            text = UIFactory.Label(r, "Text", "", 21, UIFactory.Ink, TextAnchor.UpperLeft);
            UIFactory.Place(text.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -24f), new Vector2(600f, 40f));
            text.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1f, -1f);
            group.alpha = 0f;
        }

        public void Show(string objective)
        {
            text.text = objective;
            target = 1f;
        }

        public void Hide() { target = 0f; }

        public void HideInstant() { target = 0f; group.alpha = 0f; }

        public void Update()
        {
            group.alpha = Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime * 1.5f);
        }
    }
}
