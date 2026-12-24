using System;
using System.IO;
using System.Threading;
using HometownStoreAccess.Core;

namespace HometownStoreAccess.Speech
{
    /// <summary>
    /// Sends text to the user's screen reader (NVDA, JAWS, ZDSR, ...) or a TTS engine through
    /// Prism. Text queued during a frame is combined and spoken once at the end of the frame.
    /// When a screen reader starts or stops while the game runs, Prism's availability poll tells
    /// us and the best backend is selected again on the main thread.
    /// </summary>
    internal static class SpeechService
    {
        private static IntPtr _ctx = IntPtr.Zero;
        private static IntPtr _backend = IntPtr.Zero;
        private static PrismNative.AvailabilityCallback _callbackKeepAlive;
        private static int _reselectRequested;
        // Set when speaking failed: the backend is made anew even if it is the same one (its old instance is broken).
        private static int _replaceRequested;
        private static int _lastReplaceTick;
        private static bool _initialized;
        private static string _preferredBackend = "Auto";

        public static readonly SpeechBuffer Buffer = new SpeechBuffer(historyLimit: 0);

        public static string BackendName { get; private set; } = "none";
        public static bool LogSpeech { get; set; } = true;

        public static void Initialize(string pluginDirectory, string preferredBackend)
        {
            if (_initialized) return;
            _initialized = true;
            _preferredBackend = string.IsNullOrEmpty(preferredBackend) ? "Auto" : preferredBackend.Trim();
            try
            {
                string dllPath = Path.Combine(pluginDirectory, "prism.dll");
                if (File.Exists(dllPath))
                {
                    IntPtr module = PrismNative.LoadLibraryW(dllPath);
                    if (module == IntPtr.Zero)
                    {
                        Log.Error("Could not load prism.dll from " + dllPath + " (Win32 error " + System.Runtime.InteropServices.Marshal.GetLastWin32Error() + ")");
                    }
                }
                else
                {
                    Log.Warn("prism.dll not found next to the plugin at " + dllPath + "; relying on the default search path.");
                }

                Log.Info("Prism version " + PrismNative.FromUtf8(PrismNative.prism_version_string()));
                _ctx = CreateContext();
                if (_ctx == IntPtr.Zero)
                {
                    Log.Error("prism_init failed; speech is unavailable.");
                    return;
                }
                SelectBackend(announce: false);
            }
            catch (Exception e)
            {
                Log.Error("Speech initialisation failed: " + e);
            }
        }

        private static IntPtr CreateContext()
        {
            try
            {
                PrismNative.PrismConfig cfg = PrismNative.prism_config_init();
                if (cfg.version != PrismNative.PrismConfigVersion)
                {
                    Log.Warn("Unexpected Prism config version " + cfg.version + "; starting without availability monitoring.");
                    return PrismNative.prism_init(IntPtr.Zero);
                }
                _callbackKeepAlive = OnAvailabilityChanged;
                cfg.availability_callback = System.Runtime.InteropServices.Marshal.GetFunctionPointerForDelegate(_callbackKeepAlive);
                IntPtr ctx = PrismNative.prism_init(ref cfg);
                if (ctx != IntPtr.Zero) return ctx;
                Log.Warn("prism_init with availability monitoring failed; retrying with defaults.");
            }
            catch (Exception e)
            {
                Log.Warn("Prism availability monitoring unavailable: " + e.Message);
            }
            return PrismNative.prism_init(IntPtr.Zero);
        }

        // Called on Prism's poll thread. Only records that a reselection is needed.
        private static void OnAvailabilityChanged(IntPtr userdata, ulong backend, IntPtr name, bool available)
        {
            Interlocked.Exchange(ref _reselectRequested, 1);
        }

        /// <summary>Picks the configured backend, or the best available one ("Auto").</summary>
        public static void SelectBackend(bool announce) => SelectBackend(announce, false, announceFailure: announce);

        /// <param name="replace">Use the newly made backend even when it is the same kind as the current one.</param>
        private static void SelectBackend(bool announce, bool replace, bool announceFailure = false)
        {
            if (_ctx == IntPtr.Zero) return;
            IntPtr chosen = IntPtr.Zero;
            bool preferredFailed = false;
            try
            {
                if (!string.Equals(_preferredBackend, "Auto", StringComparison.OrdinalIgnoreCase))
                {
                    chosen = CreateNamedBackend(_preferredBackend);
                    if (chosen == IntPtr.Zero)
                    {
                        preferredFailed = true;
                        Log.Warn("Preferred speech backend '" + _preferredBackend + "' is not available; using the best available backend.");
                    }
                }
                if (chosen == IntPtr.Zero) chosen = PrismNative.prism_registry_create_best(_ctx);
            }
            catch (Exception e)
            {
                Log.Error("Selecting a speech backend failed: " + e.Message);
            }

            if (chosen == IntPtr.Zero)
            {
                Log.Error("No speech backend is available.");
                return;
            }

            string newName = PrismNative.FromUtf8(PrismNative.prism_backend_name(chosen));
            if (_backend != IntPtr.Zero)
            {
                bool same = string.Equals(newName, BackendName, StringComparison.Ordinal);
                if (same && !replace)
                {
                    PrismNative.prism_backend_free(chosen);
                    if (announceFailure && preferredFailed) Say(Loc.Get("speech_backend_unavailable", _preferredBackend, BackendName), true);
                    return;
                }
                PrismNative.prism_backend_free(_backend);
                // The same output started again: nothing to tell the player.
                if (same) announce = false;
            }
            _backend = chosen;
            _asksBackend = true;
            BackendName = newName;
            Log.Info("Speech backend: " + BackendName);
            ReadVoices();
            ApplyVoice();
            if (announce)
            {
                Say(preferredFailed ? Loc.Get("speech_backend_unavailable", _preferredBackend, BackendName) : Loc.Get("speech_backend_changed", BackendName), true);
            }
        }

        // Windows speech (OneCore, SAPI): what it offers, and what it was set to when it was made. Empty for
        // screen readers, which keep their own voice, speed and volume.
        private static readonly System.Collections.Generic.List<SpeechVoice> _voices = new System.Collections.Generic.List<SpeechVoice>();
        private static int _ownVoice = -1, _voiceNow = -1;
        private static float _ownRate = -1f, _ownVolume = -1f;
        private static string _voiceLanguage;
        private static readonly System.Collections.Generic.HashSet<string> _toldNoVoice = new System.Collections.Generic.HashSet<string>();

        /// <summary>The voices to choose from; none while a screen reader speaks.</summary>
        public static System.Collections.Generic.IReadOnlyList<SpeechVoice> Voices => _voices;
        public static bool HasRate => _ownRate >= 0f;
        public static bool HasVolume => _ownVolume >= 0f;

        private static void ReadVoices()
        {
            _voices.Clear();
            _ownVoice = _voiceNow = -1;
            _ownRate = _ownVolume = -1f;
            try
            {
                ulong can = PrismNative.prism_backend_get_features(_backend);
                if ((can & PrismNative.FeatureSetRate) != 0 && PrismNative.prism_backend_get_rate(_backend, out float rate) == PrismNative.PrismOk) _ownRate = rate;
                if ((can & PrismNative.FeatureSetVolume) != 0 && PrismNative.prism_backend_get_volume(_backend, out float volume) == PrismNative.PrismOk) _ownVolume = volume;
                if ((can & PrismNative.FeatureSetVoice) == 0 || PrismNative.prism_backend_count_voices(_backend, out UIntPtr count) != PrismNative.PrismOk) return;
                for (int i = 0; i < (int)count; i++)
                {
                    PrismNative.prism_backend_get_voice_name(_backend, (UIntPtr)(uint)i, out IntPtr name);
                    PrismNative.prism_backend_get_voice_language(_backend, (UIntPtr)(uint)i, out IntPtr language);
                    _voices.Add(new SpeechVoice(PrismNative.FromUtf8(name), PrismNative.FromUtf8(language)));
                }
                if (PrismNative.prism_backend_get_voice(_backend, out UIntPtr own) == PrismNative.PrismOk) _ownVoice = _voiceNow = (int)own;
            }
            catch (Exception e)
            {
                Log.Warn("Reading the speech voices: " + e.Message);
            }
        }

        /// <summary>
        /// Whether the mod's language is the player's yet: until the game tells, it is English, and a missing English
        /// voice is nothing to tell a player whose language has one.
        /// </summary>
        public static bool LanguageKnown
        {
            get => _languageKnown;
            set
            {
                if (value && !_languageKnown) _voiceLanguage = null;
                _languageKnown = value;
            }
        }

        private static bool _languageKnown;

        /// <summary>Gives Windows speech the voice, speed and volume of the settings (nothing for a screen reader).</summary>
        public static void ApplyVoice()
        {
            _voiceLanguage = Loc.Language;
            ModSettings s = Plugin.Settings;
            if (_backend == IntPtr.Zero || s == null) return;
            try
            {
                if (_voices.Count > 0)
                {
                    int voice = VoicePick.Choose(_voices, _ownVoice, s.WindowsVoice.Value, Loc.Language);
                    if (voice >= 0 && voice != _voiceNow && PrismNative.prism_backend_set_voice(_backend, (UIntPtr)(uint)voice) == PrismNative.PrismOk)
                    {
                        _voiceNow = voice;
                        Log.Info("Speech voice: " + _voices[voice].Name + " (" + _voices[voice].Language + ")");
                    }
                    if (_voiceNow >= 0 && !VoicePick.Speaks(_voices[_voiceNow], Loc.Language))
                    {
                        Log.Warn("The voice " + _voices[_voiceNow].Name + " may not speak the mod's language (" + Loc.Language + ").");
                        // With no voice at all for it, everything would be silent: say so once, in English, which
                        // nearly every Windows voice can read.
                        bool automatic = !_voices.Exists(v => string.Equals(v.Name, s.WindowsVoice.Value, StringComparison.OrdinalIgnoreCase));
                        if (automatic && _languageKnown && _toldNoVoice.Add(Loc.Language)) Say(string.Format(Loc.EnglishText("speech_no_voice"), VoicePick.EnglishName(Loc.Language)), false);
                    }
                }
                if (HasRate) PrismNative.prism_backend_set_rate(_backend, VoicePick.Percent(s.WindowsSpeed.Value) ?? _ownRate);
                if (HasVolume) PrismNative.prism_backend_set_volume(_backend, VoicePick.Percent(s.WindowsVolume.Value) ?? _ownVolume);
            }
            catch (Exception e)
            {
                Log.Warn("Setting the speech voice: " + e.Message);
            }
        }

        private static IntPtr CreateNamedBackend(string name)
        {
            int count = (int)PrismNative.prism_registry_count(_ctx);
            for (int i = 0; i < count; i++)
            {
                ulong id = PrismNative.prism_registry_id_at(_ctx, (UIntPtr)i);
                string n = PrismNative.FromUtf8(PrismNative.prism_registry_name(_ctx, id));
                if (!string.Equals(n, name, StringComparison.OrdinalIgnoreCase)) continue;
                IntPtr backend = PrismNative.prism_registry_create(_ctx, id);
                if (backend == IntPtr.Zero) return IntPtr.Zero;
                // Created by name, the backend has to be started before it can speak.
                int err = PrismNative.prism_backend_initialize(backend);
                if (err == PrismNative.PrismOk || err == PrismNative.PrismErrorAlreadyInitialized) return backend;
                Log.Warn("Speech backend '" + n + "' could not start: " + PrismNative.FromUtf8(PrismNative.prism_error_string(err)) + ".");
                PrismNative.prism_backend_free(backend);
                return IntPtr.Zero;
            }
            return IntPtr.Zero;
        }

        /// <summary>Switches the preferred backend ("Auto" or a name) and reselects immediately.</summary>
        public static void SetPreferred(string name)
        {
            _preferredBackend = string.IsNullOrEmpty(name) ? "Auto" : name.Trim();
            SelectBackend(announce: true);
        }

        // Prism 0.18.4 backends that are not speech for a player: one copies every message over the
        // clipboard, the other says nothing. They stay out of the settings list (PRISM_BACKEND_CLIPBOARD,
        // PRISM_BACKEND_NO_SPEECH in prism.h).
        private const ulong ClipboardBackendId = 0x7056908DE8F9F991UL;
        private const ulong NoSpeechBackendId = 0xC2C0EAB0BF97A5F0UL;

        /// <summary>Names of the backends Prism knows on this system (available or not) that a player can choose.</summary>
        public static System.Collections.Generic.List<string> BackendNames()
        {
            var list = new System.Collections.Generic.List<string>();
            if (_ctx == IntPtr.Zero) return list;
            int count = (int)PrismNative.prism_registry_count(_ctx);
            for (int i = 0; i < count; i++)
            {
                ulong id = PrismNative.prism_registry_id_at(_ctx, (UIntPtr)i);
                if (id == ClipboardBackendId || id == NoSpeechBackendId) continue;
                list.Add(PrismNative.FromUtf8(PrismNative.prism_registry_name(_ctx, id)));
            }
            return list;
        }

        /// <summary>Queues text to be spoken at the end of this frame.</summary>
        public static void Say(string text, bool interrupt = true, MsgCategory category = MsgCategory.All) => SayCleaned(TextCleaner.Clean(text), interrupt, category);

        /// <summary>As <see cref="Say"/>, for what the player wrote: never taken for one of the game's captions.</summary>
        public static void SayOwn(string text, bool interrupt = true) => SayCleaned(TextCleaner.CleanOwn(text), interrupt, MsgCategory.All);

        private static void SayCleaned(string clean, bool interrupt, MsgCategory category)
        {
            if (string.IsNullOrEmpty(clean)) return;
            Buffer.AddCleaned(clean, interrupt);
            float now = UnityEngine.Time.unscaledTime;
            bool isImmediateDuplicate = clean == _lastLogged && now - _lastLoggedAt < 1.0f;
            if (!isImmediateDuplicate && (HistoryEnabled == null || HistoryEnabled()))
            {
                _lastLogged = clean;
                _lastLoggedAt = now;
                History.Add(clean, category);
            }
        }

        /// <summary>Categorised history of everything spoken (reviewed with , . [ ]).</summary>
        public static readonly MessageLog History = new MessageLog();

        /// <summary>Clears the message history and duplicate-suppression state.</summary>
        public static void ClearHistory()
        {
            History.Clear();
            _lastLogged = null;
            _lastLoggedAt = -10f;
        }

        /// <summary>Whether spoken messages are kept in the history now: only while playing.</summary>
        public static Func<bool> HistoryEnabled;

        /// <summary>The latest conversation, for Backslash and Shift+Backslash inside it.</summary>
        public static readonly StoryRecall Recall = new StoryRecall();
        private static string _lastLogged;
        private static float _lastLoggedAt = -10f;

        /// <summary>Speaks text without recording it in the history (used while reviewing the history).</summary>
        public static void SpeakReview(string text)
        {
            Buffer.ClearPending();
            Send(TextCleaner.Clean(text), true);
        }

        /// <summary>Main-thread pump: handles backend reselection and flushes the frame buffer.</summary>
        public static void Update(double now)
        {
            bool replace = Interlocked.Exchange(ref _replaceRequested, 0) == 1;
            if (Interlocked.Exchange(ref _reselectRequested, 0) == 1 || replace)
            {
                bool newer = Buffer.HasPending;
                string outputBefore = BackendName;
                SelectBackend(true, replace, announceFailure: false);
                // The message the output broke on is said again (Ctrl+R still has it too).
                bool other = !string.Equals(outputBefore, BackendName, StringComparison.Ordinal);
                string lost = replace || other ? Lost.Take(newer, other) : null;
                // (On its own not through the buffer, which takes the same text again so soon for a repeat.)
                if (lost != null && Buffer.HasPending) Buffer.AddCleaned(lost, false);
                else if (lost != null) Send(lost, false);
            }
            // (Another language of the mod may need another Windows voice.)
            if (!string.Equals(_voiceLanguage, Loc.Language, StringComparison.Ordinal)) ApplyVoice();
            Flush(now);
        }

        private static void Flush(double now)
        {
            Utterance? u = Buffer.Flush(now);
            if (!u.HasValue) return;
            Send(u.Value.Text, u.Value.Interrupt);
        }

        // When the last text should have been said, judged from its length (see StillTalking).
        private static double _talkingUntil;
        private static bool _asksBackend = true;

        /// <summary>
        /// Whether the voice is still saying something: the speech output tells, or (NVDA cannot) it is judged
        /// from how long the last texts were.
        /// </summary>
        public static bool StillTalking
        {
            get
            {
                // A text sent this moment may not have started yet.
                double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
                if (Buffer.HasPending || now - _sentAt < 0.25) return true;
                if (_asksBackend && _backend != IntPtr.Zero)
                {
                    try
                    {
                        if (PrismNative.prism_backend_is_speaking(_backend, out bool speaking) == PrismNative.PrismOk) return speaking;
                    }
                    catch (Exception e)
                    {
                        Log.Debug("Asking whether the voice is speaking: " + e.Message);
                    }
                    _asksBackend = false;
                }
                return now < _talkingUntil;
            }
        }

        private static double _sentAt = -1;
        private static readonly LostSpeech Lost = new LostSpeech();

        private static void Send(string text, bool interrupt)
        {
            if (string.IsNullOrEmpty(text)) return;
            _sentAt = UnityEngine.Time.realtimeSinceStartupAsDouble;
            _talkingUntil = (interrupt ? _sentAt : Math.Max(_sentAt, _talkingUntil)) + SpeechTime.Seconds(text);
            if (LogSpeech) Log.Info("[Speech" + (interrupt ? "!" : "") + "] " + text);
            Diagnostics.TestTrace.Speech(text);
            if (_backend == IntPtr.Zero) return;
            try
            {
                int err = PrismNative.prism_backend_output(_backend, PrismNative.Utf8Z(text), interrupt);
                if (err == 0) Lost.Said();
                else
                {
                    Lost.Failed(text, interrupt);
                    // At most once a second, so a backend that keeps failing is not made anew every frame.
                    int tick = Environment.TickCount;
                    if (unchecked(tick - _lastReplaceTick) > 1000 || _lastReplaceTick == 0)
                    {
                        _lastReplaceTick = tick;
                        Log.Warn("Prism output failed: " + PrismNative.FromUtf8(PrismNative.prism_error_string(err)) + "; starting the speech backend again.");
                        Interlocked.Exchange(ref _replaceRequested, 1);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("Prism output threw: " + e.Message);
            }
        }

        public static void Shutdown()
        {
            try
            {
                if (_backend != IntPtr.Zero) PrismNative.prism_backend_free(_backend);
                _backend = IntPtr.Zero;
                if (_ctx != IntPtr.Zero) PrismNative.prism_shutdown(_ctx);
                _ctx = IntPtr.Zero;
            }
            catch (Exception e)
            {
                Log.Warn("Speech shutdown: " + e.Message);
            }
        }
    }
}
