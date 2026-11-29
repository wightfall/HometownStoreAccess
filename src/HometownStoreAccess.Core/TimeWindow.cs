namespace HometownStoreAccess.Core
{
    /// <summary>
    /// A short while during which something holds and after which it lapses on its own (the next screen
    /// announcement queues after a message instead of cutting it off, but only right after that message).
    /// </summary>
    public sealed class TimeWindow
    {
        private readonly float _length;
        private float _until = float.NegativeInfinity;

        public TimeWindow(float seconds)
        {
            _length = seconds;
        }

        /// <summary>Starts the window at <paramref name="now"/> (seconds).</summary>
        public void Open(float now) => _until = now + _length;

        public void Close() => _until = float.NegativeInfinity;

        public bool IsOpen(float now) => now <= _until;
    }
}
