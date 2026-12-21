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
        // The key on this keyboard for each letter (A to Z) and layout-sensitive punctuation hotkeys.
        private static readonly KeyControl[] Letters = new KeyControl[26];
        private static KeyControl _comma, _period, _leftBracket, _rightBracket, _backslash;
        private static int _anyDownFrame = -1;
        private static bool _anyDownCached;

        public static string Typed => Characters.Length == 0 ? string.Empty : Characters.ToString();

        public static void ClearTyped() => Characters.Length = 0;

        /// <summary>Unsubscribes text input listeners cleanly on teardown.</summary>
        public static void Shutdown()
        {
            if (_keyboard != null) _keyboard.onTextInput -= OnText;
            _keyboard = null;
            _layout = null;
            System.Array.Clear(Letters, 0, Letters.Length);
            _comma = _period = _leftBracket = _rightBracket = _backslash = null;
            Characters.Length = 0;
        }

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
                _comma = _period = _leftBracket = _rightBracket = _backslash = null;
                if (_keyboard != null) _keyboard.onTextInput += OnText;
            }
            if (_keyboard == null) return;
            string layout = _keyboard.keyboardLayout ?? string.Empty;
            if (layout == _layout) return;
            _layout = layout;
            for (int i = 0; i < Letters.Length; i++)
            {
                // The Input System names keys by their place on a US keyboard. A letter command follows the letter
                // printed on the key (AZERTY, QWERTZ, Dvorak); a layout without Latin letters (Thai) keeps the place.
                Letters[i] = _keyboard.FindKeyOnCurrentKeyboardLayout(((char)('A' + i)).ToString()) ?? _keyboard[(Key)((int)Key.A + i)];
            }
            // Match punctuation hotkeys to the active layout too so Dvorak/AZERTY/ISO never collide with letters.
            _comma = FindLayoutOrPhysical(",", Key.Comma);
            _period = FindLayoutOrPhysical(".", Key.Period);
            _leftBracket = FindLayoutOrPhysical("[", Key.LeftBracket);
            _rightBracket = FindLayoutOrPhysical("]", Key.RightBracket);
            _backslash = FindLayoutOrPhysical("\\", Key.Backslash);
        }

        private static KeyControl FindLayoutOrPhysical(string symbol, Key fallback)
        {
            KeyControl found = _keyboard.FindKeyOnCurrentKeyboardLayout(symbol);
            return found ?? _keyboard[fallback];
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

        public static bool AnyDown
        {
            get
            {
                int frame = Time.frameCount;
                if (_anyDownFrame == frame) return _anyDownCached;
                _anyDownFrame = frame;
                _anyDownCached = _keyboard != null && (_keyboard.anyKey.wasPressedThisFrame || AnyPressedWhileHeld());
                return _anyDownCached;
            }
        }

        /// <summary>"Any key" only changes with the first key held, so a key pressed while Ctrl is down (even if released in the same frame) is looked up.</summary>
        private static bool AnyPressedWhileHeld()
        {
            if (_keyboard == null || (!_keyboard.anyKey.isPressed && !_keyboard.anyKey.wasReleasedThisFrame)) return false;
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
            switch (key)
            {
                case KeyCode.Comma: return _comma;
                case KeyCode.Period: return _period;
                case KeyCode.LeftBracket: return _leftBracket;
                case KeyCode.RightBracket: return _rightBracket;
                case KeyCode.Backslash: return _backslash;
            }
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
