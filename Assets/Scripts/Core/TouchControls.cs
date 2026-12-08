using UnityEngine;

namespace Voss.Core
{
    /// <summary>On-screen buttons of the touch layout, each standing in for a keyboard/mouse action.</summary>
    public enum TouchButton { Interact, Back, Evidence, Skip, Pause, Count }

    /// <summary>
    /// Touch input state, written by the on-screen controls (<c>Voss.UI.MobileControls</c>) and read by
    /// <see cref="VossInput"/>, so every existing script gets touch for free through the same calls it
    /// already makes. Button presses and look movement are latched once per frame by
    /// <see cref="TouchInputDriver"/>, which runs before every other script: a press made during the UI
    /// event pass becomes visible to all readers on the next frame, for exactly one frame.
    /// </summary>
    public static class TouchControls
    {
        private static readonly bool[] pending = new bool[(int)TouchButton.Count];
        private static readonly bool[] active = new bool[(int)TouchButton.Count];
        private static Vector2 pendingLook;

        /// <summary>Joystick vector, x strafe / y forward, magnitude 0..1.</summary>
        public static Vector2 Move { get; set; }

        /// <summary>Run toggle (stands in for holding Shift).</summary>
        public static bool Sprint { get; set; }

        /// <summary>A finger is currently dragging on the look area (stands in for holding the left mouse button).</summary>
        public static bool LookHeld { get; set; }

        /// <summary>Look movement this frame, in reference pixels (1080-high screen), latched per frame.</summary>
        public static Vector2 Look { get; private set; }

        public static void Press(TouchButton b) => pending[(int)b] = true;

        public static bool WasPressed(TouchButton b) => active[(int)b];

        /// <summary>Adds look movement in screen pixels; it is normalised to a 1080-pixel-high screen.</summary>
        public static void AddLook(Vector2 screenPixels)
        {
            float h = Mathf.Max(1f, Screen.height);
            pendingLook += screenPixels * (1080f / h);
        }

        /// <summary>Called once per frame, first thing (see <see cref="TouchInputDriver"/>).</summary>
        internal static void Latch()
        {
            for (int i = 0; i < pending.Length; i++)
            {
                active[i] = pending[i];
                pending[i] = false;
            }
            Look = pendingLook;
            pendingLook = Vector2.zero;
        }

        /// <summary>Releases everything (scene change, controls hidden).</summary>
        public static void Clear()
        {
            for (int i = 0; i < pending.Length; i++) pending[i] = active[i] = false;
            pendingLook = Vector2.zero;
            Look = Vector2.zero;
            Move = Vector2.zero;
            LookHeld = false;
        }
    }

    /// <summary>Latches <see cref="TouchControls"/> at the very start of every frame.</summary>
    [DefaultExecutionOrder(-10000)]
    public class TouchInputDriver : MonoBehaviour
    {
        private void Update() => TouchControls.Latch();
    }
}
