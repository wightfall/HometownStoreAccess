using HometownStoreAccess.Core;

namespace HometownStoreAccess
{
    /// <summary>
    /// The mod's own key hints and instructions ("press N to go to the map", the Ctrl+I instructions):
    /// spoken only while the setting Key hints is on. F1 and the key list always say every key.
    /// </summary>
    internal static class Hints
    {
        public static bool On => Plugin.Settings == null || Plugin.Settings.KeyHints.Value;

        /// <summary>The message, followed by the hint with this key when hints are on.</summary>
        public static string Add(string text, string hintKey, params object[] args) =>
            On ? TextCleaner.Join(" ", text, Loc.Get(hintKey, args)) : text;

        /// <summary>The hint with this key, or null when hints are off.</summary>
        public static string Get(string hintKey, params object[] args) => On ? Loc.Get(hintKey, args) : null;
    }
}
