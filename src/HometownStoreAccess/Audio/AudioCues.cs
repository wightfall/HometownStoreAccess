using System;
using System.Collections.Generic;
using UnityEngine;

namespace HometownStoreAccess.Audio
{
    internal enum Cue
    {
        Move,
        Wrap,
        Edge,
        Activate,
        Error,
        PlaceOk,
        PlaceBlocked,
        CursorTick,
        BuildingHere,
        CustomerArrive,
        CustomerAngry,
        Step,
        Arrive,
        Beacon,
        Open,
        Close,
    }

    /// <summary>
    /// Small synthesized earcons for navigation and spatial feedback. Generated at start-up so the
    /// mod ships no sound files. A pool of 2D sources allows overlapping, independently panned cues.
    /// </summary>
    internal static class AudioCues
    {
        private const int SampleRate = 44100;
        private const int PoolSize = 8;

        private static readonly Dictionary<Cue, AudioClip> Clips = new Dictionary<Cue, AudioClip>();
        private static readonly List<AudioSource> Pool = new List<AudioSource>();
        private static int _next;

        public static void Initialize(GameObject host)
        {
            if (Pool.Count > 0) return;
            for (int i = 0; i < PoolSize; i++)
            {
                var src = host.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                src.ignoreListenerPause = true;
                src.ignoreListenerVolume = false;
                src.bypassEffects = true;
                src.priority = 0;
                Pool.Add(src);
            }
            MakeClips();
            // Another sound device (a headset plugged in): Unity starts its sound anew, and a clip made in memory may
            // come out of that empty.
            AudioSettings.OnAudioConfigurationChanged += _ => MakeClips();
        }

        private static void MakeClips()
        {
            try
            {
                foreach (AudioClip old in Clips.Values)
                {
                    if (old != null) UnityEngine.Object.Destroy(old);
                }
                Clips.Clear();
                Clips[Cue.Move] = Tone("move", 0.028, 880, 0.25, Wave.Sine);
                Clips[Cue.Wrap] = Sequence("wrap", new[] { 1175.0, 784.0 }, 0.045, 0.3);
                // Low cues need overtones above 300 Hz, or small speakers hardly play them: these four
                // (Edge, Error, PlaceBlocked, CustomerAngry) are as loud as the others (about -25 dB A).
                Clips[Cue.Edge] = Tone("edge", 0.07, 220, 0.55, Wave.Square);
                Clips[Cue.Activate] = Sequence("activate", new[] { 660.0, 990.0 }, 0.035, 0.3);
                Clips[Cue.Error] = Tone("error", 0.18, 262, 0.5, Wave.Square);
                Clips[Cue.PlaceOk] = Sequence("placeok", new[] { 523.0, 659.0, 784.0 }, 0.06, 0.35);
                Clips[Cue.PlaceBlocked] = Sequence("placeblocked", new[] { 494.0, 330.0 }, 0.08, 0.45);
                Clips[Cue.CursorTick] = Tone("tick", 0.018, 1200, 0.3, Wave.Sine);
                Clips[Cue.BuildingHere] = Tone("building", 0.06, 520, 0.45, Wave.Triangle);
                Clips[Cue.CustomerArrive] = Sequence("arrive_customer", new[] { 1319.0, 988.0 }, 0.12, 0.3);
                Clips[Cue.CustomerAngry] = Tone("angry", 0.22, 196, 0.5, Wave.Square, vibrato: 12);
                Clips[Cue.Step] = Tone("step", 0.03, 700, 0.25, Wave.Triangle);
                Clips[Cue.Arrive] = Sequence("arrive", new[] { 784.0, 1047.0, 1319.0 }, 0.07, 0.3);
                Clips[Cue.Beacon] = Tone("beacon", 0.12, 1568, 0.35, Wave.Sine);
                Clips[Cue.Open] = Sequence("open", new[] { 587.0, 880.0 }, 0.04, 0.25);
                Clips[Cue.Close] = Sequence("close", new[] { 880.0, 587.0 }, 0.04, 0.25);
            }
            catch (Exception e)
            {
                Log.Error("Generating audio cues failed: " + e);
            }
        }

        /// <param name="pan">-1 (left) .. 1 (right).</param>
        /// <param name="pitch">Playback pitch multiplier (used to encode height / distance).</param>
        public static void Play(Cue cue, float pan = 0f, float pitch = 1f, float volume = 1f)
        {
            if (Pool.Count == 0 || Plugin.Settings == null || !Plugin.Settings.AudioCues.Value) return;
            if (IsMenuCue(cue) && !Plugin.Settings.MenuSounds.Value) return;
            if (IsAnswer(cue)) Gate.Answered();
            PlayClip(cue, pan, pitch, volume);
        }

        /// <summary>The cues that say how a key press went: no Activate, Open or Close cue on top of one of these.</summary>
        private static bool IsAnswer(Cue c) => c == Cue.Edge || c == Cue.Error || c == Cue.Wrap || c == Cue.Move || c == Cue.PlaceBlocked;

        private static readonly Core.SoundGate<Cue> Gate = new Core.SoundGate<Cue>();
        private static readonly List<KeyValuePair<Cue, float>> Due = new List<KeyValuePair<Cue, float>>();

        /// <summary>How many sounds have answered an action: take it just before one, for <see cref="PlayUnlessGame"/>.</summary>
        public static int GameSoundMark => Gate.Mark;

        /// <summary>
        /// Plays <paramref name="cue"/> for an action, unless the game plays its own sound for it (since
        /// <paramref name="mark"/> or in the next two frames): only one of the two sounds is heard.
        /// </summary>
        public static void PlayUnlessGame(Cue cue, int mark, float pan = 0f)
        {
            if (Pool.Count == 0 || Plugin.Settings == null || !Plugin.Settings.AudioCues.Value) return;
            if (IsMenuCue(cue) && !Plugin.Settings.MenuSounds.Value) return;
            Gate.Request(cue, mark, Time.frameCount, pan);
        }

        /// <summary>The game is about to play a sound; false to skip a copy of one it already played this frame.</summary>
        public static bool OnGameSound(int sound, SoundType kind, bool sharedSource, bool cancelsPending)
        {
            bool play = Gate.GameSound(sound, Time.frameCount, sharedSource, cancelsPending);
            if (Plugin.Settings != null && Plugin.Settings.TestHooks.Value)
            {
                string name = kind.ToString();
                Log.Info("[gamesound] " + name + (play ? "" : " (again in the same frame, skipped)"));
                if (play) Diagnostics.TestTrace.Cue("game:" + name);
            }
            return play;
        }

        /// <summary>Drops any pending gated cues (on scene change).</summary>
        public static void Reset() => Gate.Clear();

        /// <summary>Every frame: plays the waiting cues the game did not answer with a sound of its own.</summary>
        public static void Tick()
        {
            if (!Gate.Pending) return;
            Due.Clear();
            Gate.Tick(Time.frameCount, UI.UiUtil.ClickPending, Due);
            foreach (var d in Due) PlayClip(d.Key, d.Value, 1f, 1f);
        }

        /// <summary>Plays a cue for the key list or the volume settings, even if cues are switched off.</summary>
        public static void Preview(Cue cue)
        {
            if (Pool.Count == 0 || Plugin.Settings == null) return;
            PlayClip(cue, 0f, 1f, 1f);
        }

        private static void PlayClip(Cue cue, float pan, float pitch, float volume)
        {
            if (!Clips.TryGetValue(cue, out AudioClip clip) || clip == null) return;
            AudioSource src = Pool[_next];
            _next = (_next + 1) % Pool.Count;
            if (src == null) return;
            src.Stop();
            src.clip = clip;
            src.panStereo = Mathf.Clamp(pan, -1f, 1f);
            src.pitch = Mathf.Clamp(pitch, 0.25f, 3f);
            src.volume = Mathf.Clamp01(volume * Plugin.Settings.AudioCueVolume.Value * Plugin.Settings.CueVolume(cue).Value);
            src.Play();
            // For tests: which cues a key played (only with the test commands on).
            if (Plugin.Settings.TestHooks.Value)
            {
                Log.Info("[cue] " + cue);
                Diagnostics.TestTrace.Cue(cue.ToString());
            }
        }

        /// <summary>Length (ms) and peak level of each generated cue, for the "cues" test command.</summary>
        public static IEnumerable<string> Describe()
        {
            foreach (Cue cue in Enum.GetValues(typeof(Cue)))
            {
                if (!Clips.TryGetValue(cue, out AudioClip clip) || clip == null)
                {
                    yield return cue + ": MISSING";
                    continue;
                }
                var data = new float[clip.samples * clip.channels];
                clip.GetData(data, 0);
                float peak = 0f;
                foreach (float v in data) peak = Math.Max(peak, Math.Abs(v));
                float volume = Plugin.Settings != null ? Plugin.Settings.AudioCueVolume.Value * Plugin.Settings.CueVolume(cue).Value : 1f;
                yield return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}: {1:0} ms, peak {2:0.00}, volume {3:0.00}", cue, clip.length * 1000f, peak, volume);
            }
        }

        /// <summary>Localized name and purpose of a cue, for the key list and settings.</summary>
        public static string Name(Cue cue) => Core.Loc.Get("cue_" + cue.ToString().ToLowerInvariant());

        private static bool IsMenuCue(Cue c) => c == Cue.Move || c == Cue.Wrap || c == Cue.Edge || c == Cue.Activate || c == Cue.Open || c == Cue.Close;

        private enum Wave { Sine, Square, Triangle }

        private static AudioClip Tone(string name, double seconds, double hz, double amp, Wave wave, double vibrato = 0)
        {
            int n = Math.Max(1, (int)(seconds * SampleRate));
            var data = new float[n];
            Render(data, 0, n, hz, amp, wave, vibrato);
            return Make(name, data);
        }

        private static AudioClip Sequence(string name, double[] notes, double noteSeconds, double amp)
        {
            int per = Math.Max(1, (int)(noteSeconds * SampleRate));
            var data = new float[per * notes.Length];
            for (int i = 0; i < notes.Length; i++) Render(data, i * per, per, notes[i], amp, Wave.Sine, 0);
            return Make(name, data);
        }

        private static void Render(float[] data, int offset, int count, double hz, double amp, Wave wave, double vibrato)
        {
            double phase = 0;
            int attack = Math.Min(count / 4, (int)(0.004 * SampleRate));
            for (int i = 0; i < count; i++)
            {
                double t = (double)i / SampleRate;
                double f = vibrato > 0 ? hz * (1 + 0.04 * Math.Sin(2 * Math.PI * vibrato * t)) : hz;
                phase += 2 * Math.PI * f / SampleRate;
                double s;
                switch (wave)
                {
                    case Wave.Square: s = Math.Sign(Math.Sin(phase)) * 0.6; break;
                    case Wave.Triangle: s = 2 / Math.PI * Math.Asin(Math.Sin(phase)); break;
                    default: s = Math.Sin(phase); break;
                }
                // Short attack, exponential decay: clean, click-free earcons.
                double env = i < attack ? (double)i / Math.Max(1, attack) : Math.Exp(-4.0 * (i - attack) / Math.Max(1, count - attack));
                data[offset + i] = (float)(s * env * amp);
            }
        }

        private static AudioClip Make(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create("hsa_" + name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
