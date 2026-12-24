using HometownStoreAccess.Core;
using Xunit;

namespace HometownStoreAccess.Tests
{
    public class SaveNameValidatorTests
    {
        [Theory]
        [InlineData("Save Game", true)]
        [InlineData("AutoSave", true)]
        [InlineData("Day 12 - Morning", true)]
        [InlineData("เซฟวันที่ 5", true)]
        [InlineData("セーブ1", true)]
        [InlineData("my.save.1", true)]
        [InlineData("", false)]
        [InlineData("   ", false)]
        [InlineData(null, false)]
        [InlineData(".", false)]
        [InlineData("..", false)]
        [InlineData("save.", false)]
        [InlineData("bad/name", false)]
        [InlineData("bad\\name", false)]
        [InlineData("bad:name", false)]
        [InlineData("bad*name", false)]
        [InlineData("bad?name", false)]
        [InlineData("bad\"name", false)]
        [InlineData("bad<name>", false)]
        [InlineData("bad|name", false)]
        [InlineData("CON", false)]
        [InlineData("nul", false)]
        [InlineData("COM1", false)]
        [InlineData("LPT9", false)]
        [InlineData("con.txt", false)]
        [InlineData("CON .txt", false)]
        [InlineData("NUL .save", false)]
        [InlineData("PRN", false)]
        [InlineData("AUX", false)]
        [InlineData("COM0", true)]
        [InlineData("COM10", true)]
        [InlineData("CON1", true)]
        [InlineData(".hidden", true)]
        public void ValidatesSaveNames(string name, bool expected)
        {
            Assert.Equal(expected, SaveNameValidator.IsValid(name));
        }

        [Fact]
        public void ASaveThatExistsLoadsWhateverItsName()
        {
            foreach (string name in new[] { "Day 5.", new string('a', SaveNameValidator.MaxLength + 1), "Day 5" })
            {
                Assert.True(SaveNameValidator.CanLoad(name, n => n == name));
                Assert.False(SaveNameValidator.CanLoad(name, n => false));
            }
            Assert.False(SaveNameValidator.CanLoad(null, n => true));
            Assert.False(SaveNameValidator.CanLoad(" ", n => true));
        }

        [Fact]
        public void RejectsControlCharactersAndOverlongNames()
        {
            Assert.False(SaveNameValidator.IsValid("abc\ndef"));
            Assert.False(SaveNameValidator.IsValid("abc\0def"));
            Assert.False(SaveNameValidator.IsValid("abc\tdef"));
            Assert.False(SaveNameValidator.IsValid("abc\u001Fdef"));
            Assert.False(SaveNameValidator.IsValid(new string('a', SaveNameValidator.MaxLength + 1)));
            Assert.True(SaveNameValidator.IsValid(new string('a', SaveNameValidator.MaxLength)));
            Assert.True(SaveNameValidator.IsValid("  " + new string('a', SaveNameValidator.MaxLength) + "  "));
        }

        [Theory]
        [InlineData("Day 5.", true, true)]
        [InlineData("Day 5.", false, false)]
        [InlineData("Day 5", false, true)]
        [InlineData("..\\AutoSave", true, false)]
        [InlineData("a/b", true, false)]
        [InlineData("", true, false)]
        public void ASaveThatExistsCanBeSavedOver(string name, bool exists, bool can)
        {
            Assert.Equal(can, SaveNameValidator.CanSave(name, n => exists));
        }
    }
}
