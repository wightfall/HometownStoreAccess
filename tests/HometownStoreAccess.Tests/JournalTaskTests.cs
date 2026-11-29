using HometownStoreAccess.Core;
using Xunit;

namespace HometownStoreAccess.Tests
{
    /// <summary>Event journal tasks: the game strikes done tasks through, the mod says "done" (1.3.2).</summary>
    public class JournalTaskTests
    {
        [Fact]
        public void StruckTaskIsDone()
        {
            Assert.True(JournalTasks.IsDone("<s>Go to: Temple</s>"));
            Assert.True(JournalTasks.IsDone("<strikethrough>Money: 271/1000</strikethrough>"));
            Assert.False(JournalTasks.IsDone("Go to: Temple"));
            Assert.False(JournalTasks.IsDone(null));
            Assert.False(JournalTasks.IsDone(string.Empty));
        }

        [Fact]
        public void TheTutorialBuildListIsReadWithoutItsDashes()
        {
            Loc.SetLanguage("en");
            try
            {
                // Nothing built yet: the names, not "minus Cashier minus Shelf".
                Assert.True(JournalTasks.IsChecklist("-Cashier\n-Wooden Storage\n-Wooden Half Shelf\n"));
                Assert.Equal("Cashier, Wooden Storage, Wooden Half Shelf", JournalTasks.DescribeChecklist("-Cashier\n-Wooden Storage\n-Wooden Half Shelf\n"));
                // As the game strikes the built ones through.
                Assert.Equal("Cashier, done, Wooden Half Shelf", JournalTasks.DescribeChecklist("<s>-Cashier</s>\n-Wooden Half Shelf\n"));
                // Not a list: an instruction, an amount, or a sentence with a dash in it.
                Assert.False(JournalTasks.IsChecklist("Place the shelves"));
                Assert.False(JournalTasks.IsChecklist("-5"));
                Assert.False(JournalTasks.IsChecklist("-Cashier\nPress Enter"));
                Assert.False(JournalTasks.IsChecklist("- note"));
                Assert.False(JournalTasks.IsChecklist(null));
            }
            finally
            {
                Loc.SetLanguage("en");
            }
        }

        [Fact]
        public void DoneTaskIsSpokenWithDone()
        {
            Loc.SetLanguage("en");
            try
            {
                Assert.Equal("Go to: Temple, done", JournalTasks.Describe("<s>Go to: Temple</s>", markDone: true));
                Assert.Equal("Go to: Temple", JournalTasks.Describe("<s>Go to: Temple</s>", markDone: false));
                Assert.Equal("Have on shelf: Incense - 0/1", JournalTasks.Describe("Have on shelf: Incense - 0/1", markDone: true));
            }
            finally
            {
                Loc.SetLanguage("en");
            }
        }

        [Fact]
        public void ThaiDoneTask()
        {
            Loc.SetLanguage("th");
            try
            {
                Assert.Equal("ไปที่: วัด, เสร็จแล้ว", JournalTasks.Describe("<s>ไปที่: วัด</s>", markDone: true));
            }
            finally
            {
                Loc.SetLanguage("en");
            }
        }

        [Fact]
        public void EmptyTaskStaysEmpty()
        {
            Assert.Equal(string.Empty, JournalTasks.Describe("<s></s>", markDone: true));
            Assert.Equal(string.Empty, JournalTasks.Describe(null, markDone: true));
        }
    }
}
