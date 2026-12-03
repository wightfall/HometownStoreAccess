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
        public void Clear_DropsPendingCues()
        {
            var g = new SoundGate<string>();
            g.Request("open", g.Mark, 10);
            Assert.True(g.Pending);
            g.Clear();
            Assert.False(g.Pending);
            Assert.Empty(Tick(g, 20));
        }
    }
}
