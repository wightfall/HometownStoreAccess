using HometownStoreAccess.Core;
using Xunit;

namespace HometownStoreAccess.Tests
{
    public class LangFileLoadTests
    {
        [Fact]
        public void AFileThatMayNotBeOpenedIsReportedNotThrown()
        {
            using (var temp = new TempDir())
            {
                // Opening a folder as a file is refused as a file without the rights to it is: UnauthorizedAccessException.
                LangFile f = LangFile.Load(temp.Path);
                Assert.Single(f.Errors);
                Assert.Empty(f.Entries);
            }
        }
    }
}
