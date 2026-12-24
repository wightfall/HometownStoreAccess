using HometownStoreAccess.Core;
using Xunit;

namespace HometownStoreAccess.Tests
{
    public class LostSpeechTests
    {
        [Fact]
        public void AFailedMessageIsSaidOnceTheOutputIsBack()
        {
            var l = new LostSpeech();
            l.Failed("You earned 50 baht", true);
            Assert.Equal("You earned 50 baht", l.Take(false));
            Assert.Null(l.Take(false));
        }

        [Fact]
        public void ItIsTriedAgainOnlyOnce()
        {
            var l = new LostSpeech();
            l.Failed("one", true);
            Assert.Equal("one", l.Take(false));
            l.Failed("one", true);
            Assert.Null(l.Take(false));
            // The next message that fails is kept again.
            l.Failed("two", true);
            Assert.Equal("two", l.Take(false));
        }

        [Fact]
        public void NewerSpeechMakesItOld()
        {
            var l = new LostSpeech();
            l.Failed("one", true);
            l.Said();
            Assert.Null(l.Take(false));
            l.Failed("two", true);
            Assert.Null(l.Take(true));
            Assert.Null(l.Take(false));
        }

        [Fact]
        public void MessagesThatFollowEachOtherAreKeptTogether()
        {
            var l = new LostSpeech();
            l.Failed("one", true);
            l.Failed("two", false);
            Assert.Equal("one. two", l.Take(false));
            l.Said();
            l.Failed("one", false);
            l.Failed("two", true);
            Assert.Equal("two", l.Take(false));
        }

        [Fact]
        public void WhenItFailsTwiceTheNextOutputGetsIt()
        {
            var l = new LostSpeech();
            l.Failed("one", true);
            Assert.Equal("one", l.Take(false));
            l.Failed("one", true);
            Assert.Null(l.Take(false));
            Assert.Equal("one", l.Take(false, otherOutput: true));
            l.Said();
            Assert.Null(l.Take(false, otherOutput: true));
            // Newer text makes it old there too.
            l.Failed("two", true);
            l.Take(false);
            l.Failed("two", true);
            Assert.Null(l.Take(true, otherOutput: true));
            Assert.Null(l.Take(false, otherOutput: true));
        }
    }
}
