using System;
using System.Collections.Generic;

namespace HometownStoreAccess.Core
{
    /// <summary>XInput button bits (XINPUT_GAMEPAD.wButtons).</summary>
    [Flags]
    public enum PadButtons : ushort
    {
        None = 0,
        DPadUp = 0x0001,
        DPadDown = 0x0002,
        DPadLeft = 0x0004,
        DPadRight = 0x0008,
        Start = 0x0010,
        Back = 0x0020,
        LeftThumb = 0x0040,
        RightThumb = 0x0080,
        LeftShoulder = 0x0100,
        RightShoulder = 0x0200,
        A = 0x1000,
        B = 0x2000,
        X = 0x4000,
        Y = 0x8000,
    }

    /// <summary>What a controller press means for the mod.</summary>
    public enum PadAction
    {
        Up,
        Down,
        Left,
        Right,
        Activate,
        ActivateAlt,
        Details,
        Back,
        Pause,
        NextSection,
        PreviousSection,
        Help,
        Repeat,
        Status,
        Customers,
        TogglePause,
        CategoryPrevious,
        CategoryNext,
        HistoryOlder,
        HistoryNewer,
        KeyList,
        ModSettings,
        RecallStory,
        Goal,
        ActivateThird,
        ReadScreen,
        FirstItem,
        LastItem,
        HistoryCategory,
        Restock,
    }

    /// <summary>Snapshot of a controller in logical form (after the stick dead zone).</summary>
    public struct PadState
    {
        public PadButtons Buttons;
        public float LeftX, LeftY;
        public float RightX, RightY;
        public byte LeftTrigger, RightTrigger;

        // One direction at a time, the stronger one, also when a stick is pushed at a slant.
        public bool StickUp => LeftY > 0.55f && Math.Abs(LeftY) >= Math.Abs(LeftX);
        public bool StickDown => LeftY < -0.55f && Math.Abs(LeftY) >= Math.Abs(LeftX);
        public bool StickLeft => LeftX < -0.55f && Math.Abs(LeftX) > Math.Abs(LeftY);
        public bool StickRight => LeftX > 0.55f && Math.Abs(LeftX) > Math.Abs(LeftY);
        public bool RightStickUp => RightY > 0.55f && Math.Abs(RightY) >= Math.Abs(RightX);
        public bool RightStickDown => RightY < -0.55f && Math.Abs(RightY) >= Math.Abs(RightX);
        public bool RightStickLeft => RightX < -0.55f && Math.Abs(RightX) > Math.Abs(RightY);
        public bool RightStickRight => RightX > 0.55f && Math.Abs(RightX) > Math.Abs(RightY);
        public bool LeftTriggerDown => LeftTrigger > 128;
        public bool RightTriggerDown => RightTrigger > 128;
    }

    /// <summary>
    /// Converts controller state changes into mod actions. Directional input (and the right stick's
    /// message history) auto-repeats while held; the right stick's category steps and all buttons fire
    /// once per press.
    /// </summary>
    public sealed class ControllerMapping
    {
        private readonly KeyRepeater _up = new KeyRepeater();
        private readonly KeyRepeater _down = new KeyRepeater();
        private readonly KeyRepeater _left = new KeyRepeater();
        private readonly KeyRepeater _right = new KeyRepeater();
        private readonly KeyRepeater _older = new KeyRepeater();
        private readonly KeyRepeater _newer = new KeyRepeater();
        private readonly List<PadAction> _actions = new List<PadAction>(8);
        private PadState _previous;
        // The axis each stick is pushed along (see Steady).
        private StickAxis _leftAxis, _rightAxis;

        private enum StickAxis { None, Across, Upright }

        /// <summary>
        /// A stick held at a slant keeps the direction it has until the other one is clearly stronger: a trembling
        /// thumb near 45 degrees would press the two in turn.
        /// </summary>
        private static void Steady(ref float x, ref float y, ref StickAxis axis)
        {
            const float pushed = 0.55f, clearly = 1.2f;
            float across = Math.Abs(x), upright = Math.Abs(y);
            if (across <= pushed && upright <= pushed) axis = StickAxis.None;
            else if (axis == StickAxis.None) axis = upright >= across ? StickAxis.Upright : StickAxis.Across;
            else if (axis == StickAxis.Across && (across <= pushed || upright > across * clearly)) axis = StickAxis.Upright;
            else if (axis == StickAxis.Upright && (upright <= pushed || across > upright * clearly)) axis = StickAxis.Across;
            if (axis == StickAxis.Across) y = 0f;
            else if (axis == StickAxis.Upright) x = 0f;
        }

        private void Steady(ref PadState state)
        {
            Steady(ref state.LeftX, ref state.LeftY, ref _leftAxis);
            Steady(ref state.RightX, ref state.RightY, ref _rightAxis);
        }

        /// <summary>Holding a button this long (seconds) gives its second action.</summary>
        public const double LongPress = 0.6;

        /// <summary>The player's own time for that (a setting).</summary>
        public double HoldTime { get; set; } = LongPress;

        /// <summary>How a held direction repeats: seconds until the first repeat, and between repeats.</summary>
        public void SetRepeat(string speed)
        {
            double delay = 0.4, interval = 0.12;
            switch ((speed ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "off": delay = interval = double.PositiveInfinity; break;
                case "slow": delay = 0.8; interval = 0.3; break;
                case "fast": delay = 0.3; interval = 0.07; break;
            }
            foreach (KeyRepeater r in new[] { _up, _down, _left, _right, _older, _newer })
            {
                r.InitialDelay = delay;
                r.RepeatInterval = interval;
            }
        }

        private double _backDownAt = -1, _startDownAt = -1, _ltDownAt = -1, _rtDownAt = -1;
        private bool _backLongFired, _startLongFired, _ltLongFired, _rtLongFired;
        private double _xDownAt = -1, _yDownAt = -1, _lbDownAt = -1, _rbDownAt = -1, _rsDownAt = -1, _lsDownAt = -1;
        private bool _xLongFired, _yLongFired, _lbLongFired, _rbLongFired, _rsLongFired, _lsLongFired;

        // A and B act at once (the most used); the buttons with a second action on hold act on release.
        private static readonly (PadButtons button, PadAction action)[] Presses =
        {
            (PadButtons.A, PadAction.Activate),
            (PadButtons.B, PadAction.Back),
        };

        /// <summary>Every button up and nothing held, as for a newly connected controller.</summary>
        public void Reset()
        {
            _previous = default(PadState);
            _leftAxis = _rightAxis = StickAxis.None;
            _backDownAt = _startDownAt = _ltDownAt = _rtDownAt = -1;
            _xDownAt = _yDownAt = _lbDownAt = _rbDownAt = _rsDownAt = _lsDownAt = -1;
            _backLongFired = _startLongFired = _ltLongFired = _rtLongFired = false;
            _xLongFired = _yLongFired = _lbLongFired = _rbLongFired = _rsLongFired = _lsLongFired = false;
            _up.Reset();
            _down.Reset();
            _left.Reset();
            _right.Reset();
            _older.Reset();
            _newer.Reset();
        }

        /// <summary>
        /// Takes the first state of a controller that just connected as already held: nothing it holds
        /// fires now or when let go (it was not pressed now); later presses act as usual.
        /// </summary>
        public void Seed(PadState state, double now)
        {
            Reset();
            Steady(ref state);
            bool up = (state.Buttons & PadButtons.DPadUp) != 0 || state.StickUp;
            bool down = (state.Buttons & PadButtons.DPadDown) != 0 || state.StickDown;
            bool left = (state.Buttons & PadButtons.DPadLeft) != 0 || state.StickLeft;
            bool right = (state.Buttons & PadButtons.DPadRight) != 0 || state.StickRight;
            if (up) _up.HoldUntilReleased();
            if (down) _down.HoldUntilReleased();
            if (left) _left.HoldUntilReleased();
            if (right) _right.HoldUntilReleased();
            if (state.RightStickLeft) _older.HoldUntilReleased();
            if (state.RightStickRight) _newer.HoldUntilReleased();
            _backLongFired = (state.Buttons & PadButtons.Back) != 0;
            _startLongFired = (state.Buttons & PadButtons.Start) != 0;
            _ltLongFired = state.LeftTriggerDown;
            _rtLongFired = state.RightTriggerDown;
            _xLongFired = (state.Buttons & PadButtons.X) != 0;
            _yLongFired = (state.Buttons & PadButtons.Y) != 0;
            _lbLongFired = (state.Buttons & PadButtons.LeftShoulder) != 0;
            _rbLongFired = (state.Buttons & PadButtons.RightShoulder) != 0;
            _rsLongFired = (state.Buttons & PadButtons.RightThumb) != 0;
            _lsLongFired = (state.Buttons & PadButtons.LeftThumb) != 0;
            _previous = state;
        }

        /// <summary>
        /// Another screen opened: a direction still held for the old one does not go on in it (it would cut the
        /// new screen's title off and leave its first entry), and a held X does not act on it. True when a
        /// direction was held.
        /// </summary>
        public bool ScreenChanged()
        {
            if ((_previous.Buttons & PadButtons.X) != 0) _xLongFired = true;
            return _up.StopRepeating() | _down.StopRepeating() | _left.StopRepeating() | _right.StopRepeating();
        }

        public List<PadAction> Update(PadState state, double now)
        {
            var actions = _actions;
            actions.Clear();
            Steady(ref state);
            bool up = (state.Buttons & PadButtons.DPadUp) != 0 || state.StickUp;
            bool down = (state.Buttons & PadButtons.DPadDown) != 0 || state.StickDown;
            bool left = (state.Buttons & PadButtons.DPadLeft) != 0 || state.StickLeft;
            bool right = (state.Buttons & PadButtons.DPadRight) != 0 || state.StickRight;
            if (_up.Update(up, now)) actions.Add(PadAction.Up);
            if (_down.Update(down, now)) actions.Add(PadAction.Down);
            if (_left.Update(left, now)) actions.Add(PadAction.Left);
            if (_right.Update(right, now)) actions.Add(PadAction.Right);

            foreach (var (button, action) in Presses)
            {
                bool isDown = (state.Buttons & button) != 0;
                bool wasDown = (_previous.Buttons & button) != 0;
                if (isDown && !wasDown) actions.Add(action);
            }
            // X: the second action; held, the third (move one item, delete a save). Y: details; held, read
            // the whole screen. LB and RB: previous and next section; held, the first and last item.
            // Right stick click: pause; held, the next category of the message history.
            Button(state, PadButtons.X, ref _xDownAt, ref _xLongFired, PadAction.ActivateAlt, PadAction.ActivateThird, now, actions);
            Button(state, PadButtons.Y, ref _yDownAt, ref _yLongFired, PadAction.Details, PadAction.ReadScreen, now, actions);
            Button(state, PadButtons.LeftShoulder, ref _lbDownAt, ref _lbLongFired, PadAction.PreviousSection, PadAction.FirstItem, now, actions);
            Button(state, PadButtons.RightShoulder, ref _rbDownAt, ref _rbLongFired, PadAction.NextSection, PadAction.LastItem, now, actions);
            Button(state, PadButtons.RightThumb, ref _rsDownAt, ref _rsLongFired, PadAction.TogglePause, PadAction.HistoryCategory, now, actions);
            // The left stick click: customers (on the map, walk mode); held, the shelves that need goods.
            Button(state, PadButtons.LeftThumb, ref _lsDownAt, ref _lsLongFired, PadAction.Customers, PadAction.Restock, now, actions);
            // Back: tap for the keys of this screen, hold for the key list. Start: tap for the pause menu,
            // hold for the mod settings. Taps fire on release, holds as soon as the time has passed.
            TapOrHold((state.Buttons & PadButtons.Back) != 0, (_previous.Buttons & PadButtons.Back) != 0, now, ref _backDownAt, ref _backLongFired, PadAction.Help, PadAction.KeyList, actions);
            TapOrHold((state.Buttons & PadButtons.Start) != 0, (_previous.Buttons & PadButtons.Start) != 0, now, ref _startDownAt, ref _startLongFired, PadAction.Pause, PadAction.ModSettings, actions);
            // Left trigger: tap repeats the last message, hold repeats the latest conversation line.
            TapOrHold(state.LeftTriggerDown, _previous.LeftTriggerDown, now, ref _ltDownAt, ref _ltLongFired, PadAction.Repeat, PadAction.RecallStory, actions);
            // Right trigger: status; held, the current goal or tutorial step (J on the keyboard).
            TapOrHold(state.RightTriggerDown, _previous.RightTriggerDown, now, ref _rtDownAt, ref _rtLongFired, PadAction.Status, PadAction.Goal, actions);
            // Right stick: up and down step the category, left and right the message history.
            if (state.RightStickUp && !_previous.RightStickUp) actions.Add(PadAction.CategoryPrevious);
            if (state.RightStickDown && !_previous.RightStickDown) actions.Add(PadAction.CategoryNext);
            if (_older.Update(state.RightStickLeft, now)) actions.Add(PadAction.HistoryOlder);
            if (_newer.Update(state.RightStickRight, now)) actions.Add(PadAction.HistoryNewer);
            _previous = state;
            return actions;
        }

        private void Button(PadState state, PadButtons button, ref double downAt, ref bool longFired, PadAction tap, PadAction hold, double now, List<PadAction> actions)
        {
            TapOrHold((state.Buttons & button) != 0, (_previous.Buttons & button) != 0, now, ref downAt, ref longFired, tap, hold, actions);
        }

        private void TapOrHold(bool isDown, bool wasDown, double now, ref double downAt, ref bool longFired, PadAction tap, PadAction hold, List<PadAction> actions)
        {
            if (isDown && !wasDown)
            {
                downAt = now;
                longFired = false;
            }
            else if (isDown && !longFired && downAt >= 0 && now - downAt >= HoldTime)
            {
                longFired = true;
                actions.Add(hold);
            }
            else if (!isDown && wasDown)
            {
                if (!longFired) actions.Add(tap);
                downAt = -1;
            }
        }

        /// <summary>Applies a radial dead zone and normalises a raw thumbstick axis pair to -1..1.</summary>
        public static void NormalizeStick(short rawX, short rawY, short deadZone, out float x, out float y)
        {
            double fx = rawX, fy = rawY;
            double mag = Math.Sqrt(fx * fx + fy * fy);
            if (mag <= deadZone)
            {
                x = 0f;
                y = 0f;
                return;
            }
            double clipped = Math.Min(mag, 32767.0);
            double scale = (clipped - deadZone) / (32767.0 - deadZone) / mag;
            x = (float)(fx * scale);
            y = (float)(fy * scale);
        }
    }
}
