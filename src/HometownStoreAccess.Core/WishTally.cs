using System.Collections.Generic;
using System.Linq;

namespace HometownStoreAccess.Core
{
    /// <summary>
    /// Goods customers asked for and did not find, as the game's message box showed them ("why don't
    /// you have Stationery?"), counted for the shop day: the most asked for first, and among equals the
    /// one asked for first.
    /// </summary>
    public sealed class WishTally
    {
        private readonly List<string> _order = new List<string>();
        private readonly Dictionary<string, int> _counts = new Dictionary<string, int>();

        public void Add(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (_counts.TryGetValue(key, out int n)) _counts[key] = n + 1;
            else
            {
                _counts[key] = 1;
                _order.Add(key);
            }
        }

        public int Count(string key) => key != null && _counts.TryGetValue(key, out int n) ? n : 0;

        public bool Any => _order.Count > 0;

        public void Clear()
        {
            _order.Clear();
            _counts.Clear();
        }

        /// <summary>The goods with how often they were asked for, the most asked for first.</summary>
        public IList<KeyValuePair<string, int>> Entries() => _order
            .Select((key, i) => new { key, i })
            .OrderByDescending(x => _counts[x.key])
            .ThenBy(x => x.i)
            .Select(x => new KeyValuePair<string, int>(x.key, _counts[x.key]))
            .ToList();
    }
}
