using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace HometownStoreAccess.Input
{
    /// <summary>The keyboard and pointer through Unity's Input System package, by the KeyCode names the mod uses.</summary>
    internal static class InputSystemKeyboard
    {
        private static readonly StringBuilder Characters = new StringBuilder();
        private static Keyboard _keyboard;
        private static string _layout;
        // The key on this keyboard for each letter (A to Z).
        private static readonly KeyControl[] Letters = new KeyControl[26];

        public static string Typed => Characters.Length == 0 ? string.Empty : Characters.ToString();

        public static void ClearTyped() => Characters.Length = 0;

        /// <summary>Follows the current keyboard (it can be plugged in later) and its layout.</summary>
        public static void Listen()
        {
            Keyboard now = Keyboard.current;
            if (now != _keyboard)
            {
                if (_keyboard != null) _keyboard.onTextInput -= OnText;
                _keyboard = now;
                _layout = null;
                System.Array.Clear(Letters, 0, Letters.Length);
                if (_keyboard != null) _keyboard.onTextInput += OnText;
            }
            if (_keyboard == null) return;
            string layout = _keyboard.keyboardLayout ?? string.Empty;
            if (layout == _layout) return;
            _layout = layout;
            for (int i = 0; i < Letters.Length; i++)
            {
                // The Input System names keys by their place on a US keyboard. A letter command follows the letter
                // printed on the key (AZERTY, QWERTZ); a layout without Latin letters (Thai) keeps the place.
                Letters[i] = _keyboard.FindKeyOnCurrentKeyboardLayout(((char)('A' + i)).ToString()) ?? _keyboard[(Key)((int)Key.A + i)];
            }
        }

        private static void OnText(char c)
        {
            if (Characters.Length < 32) Characters.Append(c);
        }

        public static bool Held(KeyCode key)
        {
            KeyControl c = Control(key);
            return c != null && c.isPressed;
        }

        public static bool Down(KeyCode key)
        {
            KeyControl c = Control(key);
            return c != null && c.wasPressedThisFrame;
        }

        public static bool Up(KeyCode key)
        {
            KeyControl c = Control(key);
            return c != null && c.wasReleasedThisFrame;
        }

        public static bool AnyDown => _keyboard != null && _keyboard.anyKey.wasPressedThisFrame || AnyPressedWhileHeld();

        /// <summary>"Any key" only changes with the first key held, so a key pressed while Ctrl is down is looked up.</summary>
        private static bool AnyPressedWhileHeld()
        {
            if (_keyboard == null || !_keyboard.anyKey.isPressed) return false;
            var keys = _keyboard.allKeys;
            for (int i = 0; i < keys.Count; i++)
            {
                if (keys[i] != null && keys[i].wasPressedThisFrame) return true;
            }
            return false;
        }

        public static Vector3 PointerPosition
        {
            get
            {
                Pointer p = Pointer.current;
                return p == null ? Vector3.zero : (Vector3)p.position.ReadValue();
            }
        }

        private static KeyControl Control(KeyCode key)
        {
            if (_keyboard == null) return null;
            if (key >= KeyCode.A && key <= KeyCode.Z) return Letters[key - KeyCode.A];
            Key k = Map(key);
            return k == Key.None ? null : _keyboard[k];
        }

        private static Key Map(KeyCode key)
        {
            if (key >= KeyCode.Alpha1 && key <= KeyCode.Alpha9) return Key.Digit1 + (key - KeyCode.Alpha1);
            if (key >= KeyCode.F1 && key <= KeyCode.F12) return Key.F1 + (key - KeyCode.F1);
            if (key >= KeyCode.Keypad0 && key <= KeyCode.Keypad9) return Key.Numpad0 + (key - KeyCode.Keypad0);
            switch (key)
            {
                case KeyCode.Alpha0: return Key.Digit0;
                case KeyCode.Return: return Key.Enter;
                case KeyCode.KeypadEnter: return Key.NumpadEnter;
                case KeyCode.Escape: return Key.Escape;
                case KeyCode.Space: return Key.Space;
                case KeyCode.Tab: return Key.Tab;
                case KeyCode.Backspace: return Key.Backspace;
                case KeyCode.Delete: return Key.Delete;
                case KeyCode.Insert: return Key.Insert;
                case KeyCode.Home: return Key.Home;
                case KeyCode.End: return Key.End;
                case KeyCode.PageUp: return Key.PageUp;
                case KeyCode.PageDown: return Key.PageDown;
                case KeyCode.UpArrow: return Key.UpArrow;
                case KeyCode.DownArrow: return Key.DownArrow;
                case KeyCode.LeftArrow: return Key.LeftArrow;
                case KeyCode.RightArrow: return Key.RightArrow;
                case KeyCode.LeftShift: return Key.LeftShift;
                case KeyCode.RightShift: return Key.RightShift;
                case KeyCode.LeftControl: return Key.LeftCtrl;
                case KeyCode.RightControl: return Key.RightCtrl;
                case KeyCode.LeftAlt: return Key.LeftAlt;
                case KeyCode.RightAlt: return Key.RightAlt;
                case KeyCode.Comma: return Key.Comma;
                case KeyCode.Period: return Key.Period;
                case KeyCode.Slash: return Key.Slash;
                case KeyCode.Backslash: return Key.Backslash;
                case KeyCode.LeftBracket: return Key.LeftBracket;
                case KeyCode.RightBracket: return Key.RightBracket;
                case KeyCode.Minus: return Key.Minus;
                case KeyCode.Equals: return Key.Equals;
                case KeyCode.Semicolon: return Key.Semicolon;
                case KeyCode.Quote: return Key.Quote;
                case KeyCode.BackQuote: return Key.Backquote;
                default: return Key.None;
            }
        }
    }
}
