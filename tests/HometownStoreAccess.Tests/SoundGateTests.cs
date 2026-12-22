using System.Collections.Generic;
using HometownStoreAccess.Core;
using Xunit;

namespace HometownStoreAccess.Tests
{
    public class SoundGateTests
    {
        private static List<KeyValuePair<string, float>> Tick(SoundGate<string> g, int frame, bool holding = false)
        {
            var due = new List<KeyValuePair<string, float>>();
            g.Tick(frame, holding, due);
            return due;
        }

        [Fact]
        public void CuePlays_WhenTheGameStaysQuiet()
        {
            var g = new SoundGate<string>();
            int mark = g.Mark;
            g.Request("activate", mark, 10, 0.5f);
            Assert.Empty(Tick(g, 10));
            Assert.Empty(Tick(g, 11));
            var due = Tick(g, 12);
            Assert.Single(due);
            Assert.Equal("activate", due[0].Key);
            Assert.Equal(0.5f, due[0].Value);
            Assert.False(g.Pending);
        }

        [Fact]
        public void CueDropped_WhenTheGamePlayedDuringTheAction()
        {
            var g = new SoundGate<string>();
            int mark = g.Mark;
            Assert.True(g.GameSound(1, 10, true)); // the button's click sound
            g.Request("activate", mark, 10);
            Assert.False(g.Pending);
            Assert.Empty(Tick(g, 12));
        }

        [Fact]
        public void CueDropped_WhenTheGamePlaysInTheNextFrame()
        {
            var g = new SoundGate<string>();
            g.Request("open", g.Mark, 10);
            g.GameSound(2, 11, true);
            Assert.Empty(Tick(g, 11));
            Assert.Empty(Tick(g, 12));
            Assert.False(g.Pending);
        }

        [Fact]
        public void CueWaits_WhileAClickWaitsForItsPopup()
        {
            var g = new SoundGate<string>();
            g.Request("activate", g.Mark, 10);
            Assert.Empty(Tick(g, 12, holding: true));
            Assert.Empty(Tick(g, 30, holding: true));
            Assert.Empty(Tick(g, 31));
            Assert.Single(Tick(g, 32));
        }

        [Fact]
        public void SameSoundTwiceInOneFrame_PlaysOnce()
        {
            var g = new SoundGate<string>();
            Assert.True(g.GameSound(3, 50, true));  // close sound of the storage half
            Assert.False(g.GameSound(3, 50, true)); // close sound of the shelf half
            Assert.True(g.GameSound(1, 50, true));  // another sound is kept
            Assert.True(g.GameSound(3, 51, true));  // the next frame plays it again
        }

        [Fact]
        public void OwnSourceSounds_AreNeverSkipped()
        {
            var g = new SoundGate<string>();
            Assert.True(g.GameSound(3, 50, false));
            Assert.True(g.GameSound(3, 50, false));
        }

        [Fact]
        public void NonActionWorldSound_DoesNotCancelWaitingUiCue_ButStillDeduplicates()
        {
            var g = new SoundGate<string>();
            int mark = g.Mark;
            g.Request("activate", mark, 10);
            // A cashier chime on frame 10 and 11 does not cancel the UI cue, and duplicates on the same frame are still skipped.
            Assert.True(g.GameSound(0, 10, true, cancelsPending: false));
            Assert.False(g.GameSound(0, 10, true, cancelsPending: false));
            Assert.True(g.GameSound(0, 11, true, cancelsPending: false));
            Assert.Single(Tick(g, 12));
        }

        [Fact]
        public void TheModsOwnAnswerReplacesTheActivateCue()
        {
            // An error or edge played by the action itself: no Activate after it.
            var g = new SoundGate<string>();
            int mark = g.Mark;
            g.Answered();
            g.Request("activate", mark, 10);
            Assert.False(g.Pending);
            // A click that waited for its popup and then failed: the waiting Activate goes.
            g.Request("activate", g.Mark, 20);
            g.Answered();
            Assert.Empty(Tick(g, 22));
            // The next key press has its cue again.
            g.Request("activate", g.Mark, 30);
            Assert.Single(Tick(g, 32));
        }

        [Fact]
        public void Clear_DropsPendingCues()
        {
            var g = new SoundGate<string>();
            g.Request("open", g.Mark, 10);
            Assert.True(g.Pending);
            g.Clear();
            Assert.False(g.Pending);
            Assert.Empty(Tick(g, 20));
        }

        [Fact]
        public void MultipleDueCuesFireInFifoOrder()
        {
            var g = new SoundGate<string>();
            int mark = g.Mark;
            g.Request("first", mark, 10, 0.1f);
            g.Request("second", mark, 10, 0.2f);
            g.Request("third", mark, 11, 0.3f);
            var due12 = Tick(g, 12);
            Assert.Equal(2, due12.Count);
            Assert.Equal("first", due12[0].Key);
            Assert.Equal("second", due12[1].Key);
            Assert.True(g.Pending);
            var due13 = Tick(g, 13);
            Assert.Single(due13);
            Assert.Equal("third", due13[0].Key);
            Assert.False(g.Pending);
        }

        [Fact]
        public void OwnSourceSoundCanCancelPendingCue_AndClearKeepsSameFrameDedup()
        {
            var g = new SoundGate<string>();
            g.Request("place", g.Mark, 10);
            Assert.True(g.GameSound(7, 10, sharedSource: false, cancelsPending: true));
            Assert.Empty(Tick(g, 12));
            Assert.False(g.Pending);

            Assert.True(g.GameSound(9, 20, sharedSource: true));
            g.Clear();
            Assert.False(g.GameSound(9, 20, sharedSource: true));
        }
    }
}
