using System.Runtime.InteropServices;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Voss.Core
{
    /// <summary>
    /// Desktop or touch device, decided once at start-up. On the web the browser is asked (user agent,
    /// iPadOS touch Mac, coarse pointer; <c>?mobile=1</c> / <c>?mobile=0</c> in the URL overrides). In
    /// native builds Unity's own platform flag is used. In the editor, Voss &gt; Mobile &gt; Simulate Touch
    /// Device (or <see cref="ForceMobile"/>) lets the touch layout be tested with a mouse.
    /// </summary>
    public static class DeviceProfile
    {
        private static bool? isMobile;

        /// <summary>Editor and test override. Null = detect.</summary>
        public static bool? ForceMobile { get; set; }

        /// <summary>True on phones and tablets: touch controls, no pointer lock, mobile quality.</summary>
        public static bool IsMobile
        {
            get
            {
                if (ForceMobile.HasValue) return ForceMobile.Value;
                if (!isMobile.HasValue) isMobile = Detect();
                return isMobile.Value;
            }
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int VossIsMobileBrowser();
        [DllImport("__Internal")] private static extern void VossLockLandscape();
        [DllImport("__Internal")] private static extern void VossExitPointerLock();
#endif

        private static bool Detect()
        {
#if UNITY_EDITOR
            return UnityEditor.EditorPrefs.GetBool("Voss.SimulateTouch", false);
#elif UNITY_WEBGL
            try { return VossIsMobileBrowser() == 1 || Application.isMobilePlatform; }
            catch { return Application.isMobilePlatform; }
#else
            return Application.isMobilePlatform;
#endif
        }

        /// <summary>Requests landscape where the browser supports it (no-op elsewhere).</summary>
        public static void RequestLandscape()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { VossLockLandscape(); } catch { }
#else
            if (Application.isMobilePlatform) Screen.orientation = ScreenOrientation.LandscapeLeft;
#endif
        }

        /// <summary>Drops any pointer lock (touch browsers cannot use one; asking only causes errors).</summary>
        public static void ReleasePointerLock()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
#if UNITY_WEBGL && !UNITY_EDITOR
            try { VossExitPointerLock(); } catch { }
#endif
        }

        /// <summary>True when a finger touched the screen this frame (any touch device).</summary>
        public static bool AnyTouchBegan()
        {
#if ENABLE_INPUT_SYSTEM
            var ts = Touchscreen.current;
            return ts != null && ts.primaryTouch.press.wasPressedThisFrame;
#else
            for (int i = 0; i < Input.touchCount; i++) if (Input.GetTouch(i).phase == TouchPhase.Began) return true;
            return false;
#endif
        }
    }
}
