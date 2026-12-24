using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HometownStoreAccess.Core;
using Xunit;

namespace HometownStoreAccess.Tests
{
    /// <summary>The game text translations shipped in translations/ (they load under the player's lang files).</summary>
    public class ShippedGameTextTests
    {
        private static readonly string[] Tables =
        {
            "MainMenu", "MainInterface", "BuildingPanel", "CustomerPanel", "ShelfPanel", "DialogPanel", "EventJournal",
            "Congratulation", "ConfirmAndNotify", "Tutorial", "Vehicle_Name", "Location_Name", "Location_Description",
            "Customer_Name", "Customer_Description", "Product_Name", "Product_Description", "Shelf_Name", "Shelf_Description",
            "Journal_Name", "Dialog_Name", "Dialog_Description", "Dialog_Response_Name", "Dialog_Response_Description",
            "MessageBox_Description",
            // Game 0.7.12: the storage list's texts.
            "StartLetter", "StorageSummary",
        };

        private static string Folder()
        {
            string dir = System.AppDomain.CurrentDomain.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "HometownStoreAccess.sln"))) dir = Path.GetDirectoryName(dir);
            Assert.NotNull(dir);
            return Path.Combine(dir, "translations");
        }

        public static IEnumerable<object[]> Files() => new[] { "th", "ja", "id", "zh" }.Select(c => new object[] { c });

        private static string[] EntryLines(string path) =>
            File.ReadAllLines(path).Where(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith("#") && !l.TrimStart().StartsWith("@")).ToArray();

        [Theory]
        [MemberData(nameof(Files))]
        public void ParsesCleanlyWithOneEntryPerLine(string code)
        {
            string path = Path.Combine(Folder(), code + ".game.txt");
            Assert.True(File.Exists(path), path);
            LangFile f = LangFile.Load(path);
            Assert.Empty(f.Errors);
            string[] lines = EntryLines(path);
            // Same count means no duplicate keys and no key that contains '='.
            Assert.Equal(lines.Length, f.Entries.Count);
            foreach (string l in lines) Assert.Contains(" = ", l);
        }

        [Theory]
        [MemberData(nameof(Files))]
        public void KeysBelongToTheGameTables(string code)
        {
            LangFile f = LangFile.Load(Path.Combine(Folder(), code + ".game.txt"));
            var unknown = f.Entries.Keys.Where(k => k.IndexOf('/') <= 0 || !Tables.Contains(k.Substring(0, k.IndexOf('/')))).ToList();
            Assert.True(unknown.Count == 0, "Unknown tables: " + string.Join(", ", unknown.Take(10)));
        }

        [Theory]
        [MemberData(nameof(Files))]
        public void TagsAndPlaceholdersAreBalanced(string code)
        {
            LangFile f = LangFile.Load(Path.Combine(Folder(), code + ".game.txt"));
            var bad = new List<string>();
            foreach (var kv in f.Entries)
            {
                string t = kv.Value;
                if (t.Count(c => c == '{') != t.Count(c => c == '}')) bad.Add(kv.Key);
                else if (Regex.Matches(t, "<color").Count != Regex.Matches(t, "</color>").Count) bad.Add(kv.Key);
                else if (Regex.Matches(t, "<b>").Count != Regex.Matches(t, "</b>").Count) bad.Add(kv.Key);
                else if (Regex.Matches(t, "<i>").Count != Regex.Matches(t, "</i>").Count) bad.Add(kv.Key);
                else if (Regex.Matches(t, "<s>").Count != Regex.Matches(t, "</s>").Count) bad.Add(kv.Key);
                else if (Regex.Matches(t, "<size").Count != Regex.Matches(t, "</size>").Count) bad.Add(kv.Key);
                else if (Regex.Matches(t, "<wave").Count != Regex.Matches(t, "</wave>").Count) bad.Add(kv.Key);
                else if (Regex.Matches(t, "<pulse").Count != Regex.Matches(t, "</pulse>").Count) bad.Add(kv.Key);
            }
            Assert.True(bad.Count == 0, "Unbalanced: " + string.Join(", ", bad.Take(10)));
        }

        [Fact]
        public void ThaiSpellingMistakesOfTheGameAreFixed()
        {
            LangFile f = LangFile.Load(Path.Combine(Folder(), "th.game.txt"));
            // (The game's own since 0.8.2: Washing Powder. New there: a misspelled event name.)
            Assert.DoesNotContain("Product_Name/Washing Powder", f.Entries.Keys);
            Assert.Equal("ไปที่ร้านขายเครื่องเขียน", f.Entries["Journal_Name/Journal_visit_Stationary"]);
            Assert.Equal("ยายสมศรี", f.Entries["Dialog_Name/Event_Grandma_Reveal_Locations_15"]);
            Assert.Contains("{v1}", f.Entries["ConfirmAndNotify/Warning: All items in Delivery Storage"]);
            foreach (string typo in new[] { "ฝงซัก", "น้ัำ", "สิงค้า", "สมสรี" })
            {
                Assert.DoesNotContain(f.Entries.Values, v => v.Contains(typo));
            }
        }

        [Fact]
        public void ThaiMistakesFoundInGame1712AreFixed()
        {
            // 1.5.0: the game's new storage list says "ประเทภ", and older lines it still has wrong.
            LangFile f = LangFile.Load(Path.Combine(Folder(), "th.game.txt"));
            Assert.Equal("ของมาส่ง: {v1} ({v2} ประเภท)", f.Entries["StorageSummary/DeliveryHeader"]);
            Assert.Equal("ปฏิเสธ", f.Entries["Dialog_Response_Name/Response_DontHelpFindDog"]);
            Assert.Equal("สถานีตำรวจ", f.Entries["Product_Name/Police Station"]);
            Assert.Equal("เครื่องสำอาง", f.Entries["Product_Name/Cosmetic"]);
            Assert.Equal("ของฝาก (พวงกุญแจช้าง)", f.Entries["Product_Name/Souvenir (Elephant Keychain)"]);
            foreach (string typo in new[] { "ประเทภ", "ปฎิ", "สถาณี", "ทรมาณ", "สำอางค์", "พกจ", "ไม่่", "คุุณ" })
            {
                Assert.DoesNotContain(f.Entries.Values, v => v.Contains(typo));
            }
        }

        [Theory]
        [InlineData("ja")]
        [InlineData("id")]
        [InlineData("zh")]
        public void CoversTheWholeGame(string code)
        {
            LangFile f = LangFile.Load(Path.Combine(Folder(), code + ".game.txt"));
            Assert.True(f.Entries.Count > 3300, code + " has only " + f.Entries.Count + " entries");
            Assert.Contains("MainMenu/Continue Game", f.Entries.Keys);
            Assert.Contains(f.Entries.Keys, k => k.StartsWith("Dialog_Description/"));
            // The game has no Chinese text of its own at all, so the Chinese file has every line the others have.
            LangFile zh = LangFile.Load(Path.Combine(Folder(), "zh.game.txt"));
            Assert.Empty(f.Entries.Keys.Except(zh.Entries.Keys));
        }

        [Fact]
        public void EveryTranslationKnowsTheLineItWasMadeFor()
        {
            // Without its mark a translation would stay when a game update puts another line under its key, as 0.8.0
            // did with the tutorial. The mod's test command "marks" writes the file from the running game.
            LangFile marks = LangFile.Load(Path.Combine(Folder(), "english.marks.txt"));
            Assert.Empty(marks.Errors);
            foreach (object[] code in Files())
            {
                LangFile f = LangFile.Load(Path.Combine(Folder(), code[0] + ".game.txt"));
                var without = f.Entries.Keys.Except(marks.Entries.Keys).ToList();
                Assert.True(without.Count == 0, code[0] + ", no mark: " + string.Join(", ", without.Take(10)));
            }
            Assert.All(marks.Entries.Values, v => Assert.Matches("^(-|([0-9a-f]{3})+)$", v));
        }

        [Fact]
        public void ThaiMistakesFoundInGame081AreFixed()
        {
            LangFile f = LangFile.Load(Path.Combine(Folder(), "th.game.txt"));
            Assert.Equal("เรื่อง????", f.Entries["Dialog_Description/Event_Aunty_Gossip_Squad_3"]);
            Assert.Equal("ยายสมศรี", f.Entries["Dialog_Name/Event_Tutorial_Shelf_Management_after_0"]);
            // The game now writes this one right itself.
            Assert.DoesNotContain("StorageSummary/DeilveryHeader", f.Entries.Keys);
            // A vowel or tone mark typed twice, which a voice stumbles over.
            foreach (var kv in f.Entries) Assert.False(Regex.IsMatch(kv.Value, "([\u0e31\u0e34-\u0e3a\u0e47-\u0e4e])\\1"), kv.Key);
        }
    }

    public class LangFileMergeTests
    {
        [Fact]
        public void TheUpperFileWins()
        {
            LangFile under = LangFile.Parse("@name = Built-in\na = 1\nb = 2");
            LangFile over = LangFile.Parse("@name = Mine\nb = 20\nc = 30");
            LangFile m = LangFile.Merge(under, over);
            Assert.Equal("1", m.Entries["a"]);
            Assert.Equal("20", m.Entries["b"]);
            Assert.Equal("30", m.Entries["c"]);
            Assert.Equal("Mine", m.Name);
            Assert.Equal("1", under.Entries["a"]);
            Assert.Equal("2", under.Entries["b"]);
        }

        [Fact]
        public void EmptySettingsDoNotHideTheOnesBelow()
        {
            LangFile m = LangFile.Merge(LangFile.Parse("@base = th"), LangFile.Parse("@base = "));
            Assert.Equal("th", m.BaseLocale);
        }

        [Theory]
        [InlineData("zh-HK", "zh")]
        [InlineData("ZH_hk", "zh")]
        [InlineData("ja-JP", "ja")]
        [InlineData("th", "th")]
        [InlineData("en-GB", "en")]
        [InlineData("eo", "eo")]
        [InlineData("pt-BR", "pt-br")]
        [InlineData("idn", "idn")]
        public void MapsFileCodesToLanguages(string code, string expected)
        {
            Assert.Equal(expected, LangFile.GameTextLanguage(code));
        }
    }
}
