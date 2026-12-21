using System;
using UnityEngine;

namespace HometownStoreAccess.Input
{
    /// <summary>
    /// The real keyboard and mouse pointer. Game 0.8 moved to Unity's Input System package and switched the old
    /// input manager off: every call to UnityEngine.Input throws there. Earlier builds only have the old one. So the
    /// mod never calls UnityEngine.Input anywhere else: this class asks once which of the two works and uses it.
    /// </summary>
    internal static class KeyboardState
    {
        private static bool? _legacy;

        /// <summary>True when the game still has Unity's old input manager on.</summary>
        public static bool Legacy
        {
            get
            {
                if (!_legacy.HasValue)
                {
                    try
                    {
                        UnityEngine.Input.GetKey(KeyCode.F1);
                        _legacy = true;
                    }
                    catch (Exception)
                    {
                        _legacy = false;
                    }
                    Log.Info("Keyboard input: " + (_legacy.Value ? "Unity's old input manager" : "Unity's Input System package"));
                }
                return _legacy.Value;
            }
        }

        // The Input System calls are in a class of their own, so a build without that package still loads this one.
        public static bool GetKey(KeyCode key) => Legacy ? UnityEngine.Input.GetKey(key) : InputSystemKeyboard.Held(key);
        public static bool GetKeyDown(KeyCode key) => Legacy ? UnityEngine.Input.GetKeyDown(key) : InputSystemKeyboard.Down(key);
        public static bool GetKeyUp(KeyCode key) => Legacy ? UnityEngine.Input.GetKeyUp(key) : InputSystemKeyboard.Up(key);

        /// <summary>A keyboard key went down this frame (the old input manager also counts mouse buttons).</summary>
        public static bool AnyKeyDown => Legacy ? UnityEngine.Input.anyKeyDown : InputSystemKeyboard.AnyDown;

        /// <summary>The characters typed this frame, in the player's keyboard layout.</summary>
        public static string Typed => Legacy ? UnityEngine.Input.inputString : InputSystemKeyboard.Typed;

        public static Vector3 PointerPosition => Legacy ? UnityEngine.Input.mousePosition : InputSystemKeyboard.PointerPosition;

        /// <summary>Start of the mod's frame.</summary>
        public static void BeginFrame()
        {
            if (!Legacy) InputSystemKeyboard.Listen();
        }

        /// <summary>End of the mod's frame: the typed characters belong to one frame only.</summary>
        public static void EndFrame()
        {
            if (!Legacy) InputSystemKeyboard.ClearTyped();
        }

        /// <summary>Unsubscribes keyboard callbacks on teardown.</summary>
        public static void Shutdown()
        {
            if (_legacy.HasValue && !_legacy.Value) InputSystemKeyboard.Shutdown();
        }
    }
}
