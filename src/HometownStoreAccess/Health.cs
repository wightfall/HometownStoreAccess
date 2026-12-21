using System;
using System.Collections.Generic;
using HometownStoreAccess.Core;
using HometownStoreAccess.Speech;
using UnityEngine;

namespace HometownStoreAccess
{
    /// <summary>
    /// Keeps one broken part of the mod from taking the rest with it, and tells the player when a part stays
    /// broken. Game 0.8 changed how the keyboard is read, every frame of the mod failed, and the player only
    /// heard silence.
    /// </summary>
    internal static class Health
    {
        private static readonly FailureWatch Watch = new FailureWatch();

        /// <summary>What could not be set up at the start: patches whose game method is gone, screens that failed to load.</summary>
        public static readonly List<string> Missing = new List<string>();

        /// <summary>Runs one part of the frame. When it fails, the parts after it still run.</summary>
        public static void Run(string part, Action work)
        {
            try { work(); }
            catch (Exception e) { Failed(part, e); }
        }

        public static void Failed(string part, Exception e)
        {
            // Key on part + exception type so dynamic exception messages (IDs, indices) cannot bypass the 60 s log throttle.
            if (Watch.Failed(part + ":" + e.GetType().Name, Time.realtimeSinceStartupAsDouble)) Log.Error(part + " failed: " + e);
        }

        public static void NotLoaded(string what, Exception e)
        {
            Missing.Add(what);
            Log.Error(what + " could not be applied: " + (e.InnerException ?? e).Message);
        }

        /// <summary>At the end of a frame: says once that part of the mod does not work.</summary>
        public static void EndFrame(bool welcomed)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            // Wait until welcome (or 10 s if startup itself broke) so the message speaks in the right language.
            bool ready = welcomed || now >= 10.0;
            if (!ready) return;
            if (Watch.Due(now) || (Missing.Count > 0 && Watch.TellNow()))
            {
                SpeechService.Say(Loc.Get("mod_not_working", Application.version, Plugin.MadeForGame), false);
            }
        }
    }
}
