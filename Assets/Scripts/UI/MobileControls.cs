using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Voss.Core;
using Voss.Player;

namespace Voss.UI
{
    /// <summary>
    /// The touch layout, built only on phones and tablets (see <see cref="DeviceProfile"/>), on a canvas
    /// nested in the UI manager's so it shares its scaling. It writes <see cref="TouchControls"/> and
    /// nothing else: every game script keeps reading <see cref="VossInput"/> as before.
    ///   left half    floating joystick (move); push to the rim to run
    ///   right half   swipe to look (and to turn an object over while inspecting)
    ///   bottom right contextual USE button, named after what is in front of you; RUN toggle
    ///   top right    EVIDENCE, PAUSE      top left  BACK / CLOSE (while a panel or inspection is open)
    ///   SKIP while a story card or cinematic plays; a "turn your device" card in portrait.
    /// Joystick and look area track their own finger each, so moving and looking work at once.
    /// The two touch areas are switched off while any panel is open, so they never cover its buttons.
    /// </summary>
    public class MobileControls : MonoBehaviour
    {
        private static readonly Color Glass = new Color(0.05f, 0.05f, 0.06f, 0.42f);
        private static readonly Color Rim = new Color(UIFactory.Brass.r, UIFactory.Brass.g, UIFactory.Brass.b, 0.75f);

        private UIManager ui;
        private CanvasGroup group;
        private GameObject moveZone, lookZone;
        private RoundButton use, run, evidence, pause, back, skip;
        private GameObject portraitCard;
        private PlayerInteractor player;
        private float findPlayerAt;
        private bool wasPortrait;

        public static MobileControls Create(UIManager owner)
        {
            var go = new GameObject("MobileControls", typeof(RectTransform));
            go.transform.SetParent(owner.transform, false);
            UIFactory.Stretch(go.GetComponent<RectTransform>());
            var c = go.AddComponent<MobileControls>();
            c.Build(owner);
            return c;
        }

        private void Build(UIManager owner)
        {
            ui = owner;
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 101; // above the HUD and panels (100); hidden whenever the screen is faded
            gameObject.AddComponent<GraphicRaycaster>();
            group = gameObject.AddComponent<CanvasGroup>();
            var t = (RectTransform)transform;

            // Touch areas first, so the buttons drawn after them take their touches.
            var moveRt = Zone(t, "MoveZone", new Vector2(0f, 0f), new Vector2(0.45f, 0.78f));
            moveZone = moveRt.gameObject;
            moveRt.gameObject.AddComponent<VirtualJoystick>().Build(moveRt);
            var lookRt = Zone(t, "LookZone", new Vector2(0.45f, 0f), new Vector2(1f, 0.84f));
            lookZone = lookRt.gameObject;
            lookRt.gameObject.AddComponent<LookPad>();

            use = RoundButton.Create(t, "Use", "USE", new Vector2(1f, 0f), new Vector2(-230f, 250f), 200f, 30, () => TouchControls.Press(TouchButton.Interact));
            run = RoundButton.Create(t, "Run", "RUN", new Vector2(1f, 0f), new Vector2(-470f, 140f), 128f, 22, () => TouchControls.Sprint = !TouchControls.Sprint);
            evidence = RoundButton.Create(t, "Evidence", "EVIDENCE", new Vector2(1f, 1f), new Vector2(-300f, -86f), 132f, 18, () => TouchControls.Press(TouchButton.Evidence));
            pause = RoundButton.Create(t, "Pause", "II", new Vector2(1f, 1f), new Vector2(-110f, -86f), 120f, 34, () => TouchControls.Press(TouchButton.Pause));
            back = RoundButton.Create(t, "Back", "BACK", new Vector2(0f, 1f), new Vector2(110f, -86f), 132f, 22, () => TouchControls.Press(TouchButton.Back));
            skip = RoundButton.Create(t, "Skip", "SKIP", new Vector2(1f, 0f), new Vector2(-150f, 120f), 150f, 24, () => TouchControls.Press(TouchButton.Skip));

            portraitCard = UIFactory.Panel(t, "TurnDevice", new Color(0f, 0f, 0f, 0.96f)).gameObject;
            var msg = UIFactory.Label(portraitCard.transform, "Text", "TURN YOUR DEVICE\n<size=28>The experiment is played in landscape.</size>", 52, UIFactory.Brass, TextAnchor.MiddleCenter, FontStyle.Bold);
            msg.supportRichText = true;
            UIFactory.Stretch(msg.rectTransform, 40f);
            portraitCard.SetActive(false);
        }

        private static RectTransform Zone(RectTransform parent, string name, Vector2 min, Vector2 max)
        {
            var rt = UIFactory.Panel(parent, name, new Color(0f, 0f, 0f, 0f), false);
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        private void Update()
        {
            bool portrait = Screen.height > Screen.width;
            if (portrait != wasPortrait)
            {
                wasPortrait = portrait;
                portraitCard.SetActive(portrait);
                if (!portrait) DeviceProfile.RequestLandscape();
            }

            if ((player == null || !player.isActiveAndEnabled) && Time.unscaledTime >= findPlayerAt)
            {
                player = FindAnyObjectByType<PlayerInteractor>();
                findPlayerAt = Time.unscaledTime + 0.5f;
            }

            bool faded = ui.FadeAlpha > 0.5f;
            group.alpha = faded ? 0f : 1f;
            group.blocksRaycasts = !faded;

            bool menu = ui.IsMainMenuOpen;
            bool modal = ui.IsModalOpen;
            bool story = ui.IsStoryOpen;
            bool inspecting = player != null && player.Inspection != null && player.Inspection.IsInspecting;
            bool locked = player != null && player.Controller != null && player.Controller.ControlLocked;
            bool playing = player != null && !modal && !story && !menu && !ui.BlocksGameplay && !locked && !inspecting;

            Show(moveZone, playing);
            Show(lookZone, playing || inspecting);
            if (!playing) { TouchControls.Move = Vector2.zero; }
            if (!(playing || inspecting)) TouchControls.LookHeld = false;

            string verb = playing && player.CurrentTarget != null ? player.CurrentVerb : null;
            use.SetVisible(!string.IsNullOrEmpty(verb));
            if (!string.IsNullOrEmpty(verb)) use.SetLabel(verb);
            run.SetVisible(playing);
            run.SetLit(TouchControls.Sprint);
            evidence.SetVisible(ui.EvidenceEnabled && !menu && !story && !ui.IsFailureOpen && !ui.IsVictoryOpen && !ui.Letter.IsOpen && (playing || ui.IsEvidenceOpen));
            pause.SetVisible(player != null && !modal && !menu && !story && !inspecting);
            back.SetVisible(!menu && (inspecting || (modal && !ui.IsFailureOpen && !ui.IsVictoryOpen && !ui.Letter.IsOpen)));
            back.SetLabel(inspecting ? "BACK" : "CLOSE");
            skip.SetVisible(story || (player == null && !menu && !modal));
        }

        private static void Show(GameObject go, bool on) { if (go.activeSelf != on) go.SetActive(on); }

        private void OnDisable() => TouchControls.Clear();

        // ------------------------------------------------------------------ parts

        /// <summary>Round on-screen button: reacts on touch-down (no wait for release), brass rim, label.</summary>
        private class RoundButton : MonoBehaviour, IPointerDownHandler
        {
            private System.Action onPress;
            private Image face;
            private Text label;
            private string current;

            public static RoundButton Create(RectTransform parent, string name, string text, Vector2 anchor, Vector2 pos, float size, int fontSize, System.Action press)
            {
                var rt = UIFactory.Panel(parent, name, Rim, false);
                UIFactory.Place(rt, anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
                rt.GetComponent<Image>().sprite = TouchSprites.Disc;
                var faceRt = UIFactory.Panel(rt, "Face", Glass, false);
                UIFactory.Stretch(faceRt, 4f);
                var b = rt.gameObject.AddComponent<RoundButton>();
                b.face = faceRt.GetComponent<Image>();
                b.face.sprite = TouchSprites.Disc;
                b.face.raycastTarget = false;
                b.label = UIFactory.Label(rt, "Label", text, fontSize, UIFactory.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIFactory.Stretch(b.label.rectTransform, size * 0.1f);
                b.label.resizeTextForBestFit = true;
                b.label.resizeTextMinSize = 12;
                b.label.resizeTextMaxSize = fontSize;
                b.label.raycastTarget = false;
                b.current = text;
                b.onPress = press;
                rt.gameObject.SetActive(false);
                return b;
            }

            public void OnPointerDown(PointerEventData e)
            {
                onPress?.Invoke();
                face.color = new Color(0.3f, 0.25f, 0.15f, 0.7f);
                CancelInvoke(nameof(Restore));
                Invoke(nameof(Restore), 0.12f);
            }

            private void Restore() => face.color = lit ? LitColor : Glass;

            private bool lit;
            private static readonly Color LitColor = new Color(0.45f, 0.33f, 0.12f, 0.75f);

            public void SetLit(bool on)
            {
                if (lit == on) return;
                lit = on;
                face.color = on ? LitColor : Glass;
            }

            public void SetVisible(bool on) { if (gameObject.activeSelf != on) gameObject.SetActive(on); }

            public void SetLabel(string text)
            {
                if (text == current) return;
                current = text;
                label.text = text.ToUpperInvariant();
            }
        }
    }

    /// <summary>
    /// Floating joystick: the base appears where the thumb lands inside the left area, the knob follows
    /// it, and the offset (with a small dead zone and a gentle response curve) becomes the move vector.
    /// Pushing to the rim for a moment switches to running until the thumb eases off.
    /// </summary>
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private const float Radius = 130f;      // reference pixels
        private const float DeadZone = 0.12f;
        private RectTransform area, baseRt, knob;
        private Vector2 restPos = new Vector2(280f, 280f);
        private int pointer = -1;
        private float rimSince = -1f;
        private bool autoRun;

        public void Build(RectTransform zone)
        {
            area = zone;
            baseRt = UIFactory.Panel(zone, "Base", new Color(0.05f, 0.05f, 0.06f, 0.35f), false);
            baseRt.anchorMin = baseRt.anchorMax = Vector2.zero;
            baseRt.sizeDelta = Vector2.one * Radius * 2f;
            baseRt.anchoredPosition = restPos;
            var img = baseRt.GetComponent<Image>();
            img.sprite = TouchSprites.Ring;
            img.raycastTarget = false;
            knob = UIFactory.Panel(baseRt, "Knob", new Color(0.78f, 0.62f, 0.32f, 0.6f), false);
            knob.sizeDelta = Vector2.one * 110f;
            var k = knob.GetComponent<Image>();
            k.sprite = TouchSprites.Disc;
            k.raycastTarget = false;
            SetIdle(true);
        }

        private void SetIdle(bool idle)
        {
            baseRt.GetComponent<Image>().color = new Color(0.05f, 0.05f, 0.06f, idle ? 0.22f : 0.4f);
            knob.GetComponent<Image>().color = new Color(0.78f, 0.62f, 0.32f, idle ? 0.35f : 0.7f);
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (pointer != -1) return;
            pointer = e.pointerId;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out var local))
            {
                // Local point is relative to the area's pivot; the base is anchored at the area's corner.
                Vector2 fromCorner = local + area.rect.size * area.pivot;
                baseRt.anchoredPosition = new Vector2(Mathf.Max(fromCorner.x, Radius * 0.6f), Mathf.Max(fromCorner.y, Radius * 0.6f));
            }
            SetIdle(false);
            OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != pointer) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(baseRt, e.position, e.pressEventCamera, out var local)) return;
            Vector2 offset = Vector2.ClampMagnitude(local, Radius);
            knob.anchoredPosition = offset;
            float m = offset.magnitude / Radius;
            float shaped = m < DeadZone ? 0f : Mathf.Pow((m - DeadZone) / (1f - DeadZone), 1.3f);
            TouchControls.Move = m > 0.0001f ? offset / offset.magnitude * shaped : Vector2.zero;

            // Thumb held at the rim, pointing forward: run, as if Shift were held.
            if (m > 0.96f && offset.y > 0f) { if (rimSince < 0f) rimSince = Time.unscaledTime; }
            else rimSince = -1f;
            bool shouldRun = rimSince >= 0f && Time.unscaledTime - rimSince > 0.35f;
            if (shouldRun && !autoRun && !TouchControls.Sprint) { autoRun = true; TouchControls.Sprint = true; }
            else if (!shouldRun && autoRun && m < 0.8f) { autoRun = false; TouchControls.Sprint = false; }
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != pointer) return;
            Release();
        }

        private void Release()
        {
            pointer = -1;
            rimSince = -1f;
            if (autoRun) { autoRun = false; TouchControls.Sprint = false; }
            TouchControls.Move = Vector2.zero;
            if (knob != null) knob.anchoredPosition = Vector2.zero;
            if (baseRt != null) { baseRt.anchoredPosition = restPos; SetIdle(true); }
        }

        private void OnDisable() { if (pointer != -1 || TouchControls.Move != Vector2.zero) Release(); }
    }

    /// <summary>
    /// Swipe-to-look on the right side. Follows one finger; movement is averaged over two frames so
    /// uneven touch event timing in mobile browsers does not make the view stutter (total turn is kept).
    /// </summary>
    public class LookPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private int pointer = -1;
        private Vector2 thisFrame, lastFrame;

        public void OnPointerDown(PointerEventData e)
        {
            if (pointer != -1) return;
            pointer = e.pointerId;
            TouchControls.LookHeld = true;
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId == pointer) thisFrame += e.delta;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != pointer) return;
            pointer = -1;
            TouchControls.LookHeld = false;
        }

        private void LateUpdate()
        {
            Vector2 smoothed = (thisFrame + lastFrame) * 0.5f;
            lastFrame = thisFrame;
            thisFrame = Vector2.zero;
            if (smoothed != Vector2.zero) TouchControls.AddLook(smoothed * GameSettings.MouseSensitivity);
        }

        private void OnDisable()
        {
            pointer = -1;
            thisFrame = lastFrame = Vector2.zero;
            TouchControls.LookHeld = false;
        }
    }

    /// <summary>Procedural round sprites for the touch controls (no texture assets needed).</summary>
    internal static class TouchSprites
    {
        private static Sprite disc, ring;
        public static Sprite Disc => disc ??= Make(false);
        public static Sprite Ring => ring ??= Make(true);

        private static Sprite Make(bool ringOnly)
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    float a = Mathf.Clamp01((1f - d) * n * 0.5f);                        // soft outer edge
                    if (ringOnly) a *= Mathf.Clamp01((d - 0.86f) * n * 0.5f) + 0.25f;      // thick rim, faint fill
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
