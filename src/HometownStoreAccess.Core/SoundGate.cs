using System.Collections.Generic;

namespace HometownStoreAccess.Core
{
    /// <summary>
    /// Keeps the mod's sounds from playing on top of the game's own. A cue that confirms an action (a click,
    /// opening a panel, placing a building) waits a couple of frames, and is dropped when the game played a
    /// sound of its own for that action meanwhile. The game's sound then says the same thing on its own.
    /// It also lets the game play each sound once per frame: closing a shelf, truck or machine screen closes
    /// its two halves in one go, each with its own "close" sound, which sounded doubled.
    /// </summary>
    public sealed class SoundGate<TCue>
    {
        /// <summary>Frames a cue waits for the game's sound (the game plays it in the same or the next frame).</summary>
        public const int WaitFrames = 2;

        private struct Waiting
        {
            public TCue Cue;
            public float Pan;
            public int Mark;
            public int Frame;
        }

        private readonly List<Waiting> _waiting = new List<Waiting>();
        private readonly HashSet<int> _playedThisFrame = new HashSet<int>();
        private int _frame = int.MinValue;

        /// <summary>How many sounds have answered an action so far (the game's, and the mod's own answers).</summary>
        public int Mark { get; private set; }

        /// <summary>
        /// The game is about to play sound <paramref name="sound"/> in <paramref name="frame"/>. False when the
        /// same sound already played in that frame on the game's shared source (it would only double it).
        /// Pass <paramref name="cancelsPending"/> = false for background/world sounds (such as the cashier or
        /// truck horn) so they do not silence a waiting UI cue.
        /// </summary>
        public bool GameSound(int sound, int frame, bool sharedSource, bool cancelsPending = true)
        {
            if (frame != _frame)
            {
                _frame = frame;
                _playedThisFrame.Clear();
            }
            if (cancelsPending) Mark++;
            if (!sharedSource) return true;
            return _playedThisFrame.Add(sound);
        }

        /// <summary>
        /// The mod itself answered the action with a sound that says how it went (an edge, an error): a cue that
        /// waits for the same action is dropped, so one key press is never heard as two sounds.
        /// </summary>
        public void Answered() => Mark++;

        /// <summary>
        /// Asks for <paramref name="cue"/> unless the game plays a sound of its own: one since
        /// <paramref name="mark"/> (taken just before the action) or within the next frames.
        /// </summary>
        public void Request(TCue cue, int mark, int frame, float pan = 0f)
        {
            if (Mark != mark) return;
            _waiting.Add(new Waiting { Cue = cue, Pan = pan, Mark = mark, Frame = frame });
        }

        /// <summary>True while a cue waits.</summary>
        public bool Pending => _waiting.Count > 0;

        /// <summary>
        /// Every frame: the cues whose wait is over and that the game did not answer with its own sound.
        /// While <paramref name="holding"/> (a click waiting for its popup) the wait starts again.
        /// </summary>
        public void Tick(int frame, bool holding, List<KeyValuePair<TCue, float>> due)
        {
            int write = 0;
            for (int i = 0; i < _waiting.Count; i++)
            {
                Waiting w = _waiting[i];
                if (w.Mark != Mark) continue;
                if (holding)
                {
                    w.Frame = frame;
                    _waiting[write++] = w;
                    continue;
                }
                if (frame - w.Frame < WaitFrames)
                {
                    _waiting[write++] = w;
                    continue;
                }
                due.Add(new KeyValuePair<TCue, float>(w.Cue, w.Pan));
            }
            if (write < _waiting.Count) _waiting.RemoveRange(write, _waiting.Count - write);
        }

        public void Clear() => _waiting.Clear();
    }
}
