using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Voss.Core
{
    /// <summary>
    /// Single input abstraction so the project compiles with either the legacy Input Manager
    /// or the Input System package (Project Settings > Player > Active Input Handling).
    /// Keyboard and mouse always work; on touch devices the on-screen controls
    /// (<see cref="TouchControls"/>) are merged in, and the mouse is ignored there: mobile browsers
    /// turn every tap into a synthetic click, which would otherwise read as "interact" wherever the
    /// screen was touched (on the joystick, say).
    /// </summary>
    public static class VossInput
    {
        /// <summary>True when the touch layout is in use (phones, tablets, or simulated in the editor).</summary>
        public static bool IsTouch => DeviceProfile.IsMobile;

        /// <summary>Picks the hint text for the current device, e.g. Hint("TAB to review", "tap EVIDENCE").</summary>
        public static string Hint(string keyboard, string touch) => IsTouch ? touch : keyboard;

        public static Vector2 Move()
        {
            Vector2 keys = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                float x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
                float y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
                keys = new Vector2(x, y);
            }
#else
            keys = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
            return Vector2.ClampMagnitude(keys + TouchControls.Move, 1f);
        }

        /// <summary>Mouse delta normalised to roughly the legacy "Mouse X/Y" axis scale, plus touch look.</summary>
        public static Vector2 LookDelta()
        {
            // Touch look arrives in reference pixels; 0.05 is the same scale as the mouse below.
            Vector2 touch = TouchControls.Look * 0.05f;
            if (IsTouch) return touch;
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            if (m == null) return touch;
            return m.delta.ReadValue() * 0.05f + touch;
#else
            return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) + touch;
#endif
        }

        public static bool SprintHeld()
        {
            if (TouchControls.Sprint) return true;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
#else
            return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#endif
        }

        public static bool InteractPressed()
        {
            if (TouchControls.WasPressed(TouchButton.Interact)) return true;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var m = IsTouch ? null : Mouse.current;
            return (kb != null && kb.eKey.wasPressedThisFrame) || (m != null && m.leftButton.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.E) || (!IsTouch && Input.GetMouseButtonDown(0));
#endif
        }

        public static bool BackPressed()
        {
            if (TouchControls.WasPressed(TouchButton.Back)) return true;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var m = IsTouch ? null : Mouse.current;
            return (kb != null && kb.escapeKey.wasPressedThisFrame) || (m != null && m.rightButton.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.Escape) || (!IsTouch && Input.GetMouseButtonDown(1));
#endif
        }

        /// <summary>The touch PAUSE button. (On desktop, Esc opens the pause menu through <see cref="BackPressed"/>.)</summary>
        public static bool PausePressed() => TouchControls.WasPressed(TouchButton.Pause);

        public static bool EvidencePressed()
        {
            if (TouchControls.WasPressed(TouchButton.Evidence)) return true;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.tabKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Tab);
#endif
        }

        /// <summary>Skips story cards: Space or Enter, or the touch SKIP button.</summary>
        public static bool SkipPressed()
        {
            if (TouchControls.WasPressed(TouchButton.Skip)) return true;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
        }

        public static bool AnyKeyPressed()
        {
            if (DeviceProfile.AnyTouchBegan()) return true;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var m = Mouse.current;
            return (kb != null && kb.anyKey.wasPressedThisFrame) || (m != null && m.leftButton.wasPressedThisFrame);
#else
            return Input.anyKeyDown;
#endif
        }

        /// <summary>Left mouse held, or a finger dragging on the touch look area (turns inspected objects).</summary>
        public static bool LeftMouseHeld()
        {
            if (TouchControls.LookHeld) return true;
            if (IsTouch) return false;
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            return m != null && m.leftButton.isPressed;
#else
            return Input.GetMouseButton(0);
#endif
        }
    }
}
