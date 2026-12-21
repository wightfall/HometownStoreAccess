using System;
using System.Collections.Generic;

namespace HometownStoreAccess.Core
{
    /// <summary>
    /// Watches for a part of the mod that fails again and again, as it does when a game update takes away
    /// something the mod uses. One failure means little; failing without a break for some seconds is worth
    /// telling the player, once. Each failure goes into the log at most once a minute (one per frame made the
    /// log grow by megabytes).
    /// </summary>
    public sealed class FailureWatch
    {
        public const double SayAfterSeconds = 5;
        public const double LogAgainAfterSeconds = 60;

        /// <summary>Failures further apart than this are separate ones (parts of the mod look every 0.3 to 1 second).</summary>
        public const double GapSeconds = 1.5;

        private const int MaxRemembered = 200;

        private readonly Dictionary<string, double> _nextLog = new Dictionary<string, double>(StringComparer.Ordinal);
        private double _since = double.NaN;
        private double _last = double.NaN;
        private bool _told;

        /// <summary>A part failed. True when this failure should go into the log.</summary>
        public bool Failed(string what, double now)
        {
            string key = what ?? string.Empty;
            if (double.IsNaN(_last) || now - _last > GapSeconds) _since = now;
            _last = now;
            if (_nextLog.TryGetValue(key, out double next) && now < next) return false;
            if (_nextLog.Count >= MaxRemembered) _nextLog.Clear();
            _nextLog[key] = now + LogAgainAfterSeconds;
            return true;
        }

        /// <summary>True once: when something has kept failing long enough to tell the player.</summary>
        public bool Due(double now)
        {
            if (_told || double.IsNaN(_last) || now - _last > GapSeconds || _last - _since < SayAfterSeconds) return false;
            return _told = true;
        }

        /// <summary>For something known to be missing for good: true when the player has not been told yet.</summary>
        public bool TellNow() => !_told && (_told = true);
    }
}
