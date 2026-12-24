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
                Assert.True(f.ReadFailed);
            }
        }

        [Fact]
        public void AFileAnotherProgramHasOpenIsNotTakenForAnEmptyOne()
        {
            using (var temp = new TempDir())
            {
                string path = System.IO.Path.Combine(temp.Path, "es.mod.txt");
                System.IO.File.WriteAllText(path, "mod_ready = Cargado");
                using (new System.IO.FileStream(path, System.IO.FileMode.Open, System.IO.FileAccess.ReadWrite, System.IO.FileShare.None))
                {
                    Assert.True(LangFile.Load(path).ReadFailed);
                }
                // An editor that lets others read is no obstacle.
                using (new System.IO.FileStream(path, System.IO.FileMode.Open, System.IO.FileAccess.ReadWrite, System.IO.FileShare.ReadWrite))
                {
                    Assert.True(LangFile.CanRead(path));
                    Assert.False(LangFile.Load(path).ReadFailed);
                }
                LangFile f = LangFile.Load(path);
                Assert.False(f.ReadFailed);
                Assert.Equal("Cargado", f.Entries["mod_ready"]);
            }
        }
    }
}
