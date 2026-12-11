// Roda addition (11 Dec 2026, make it just work; PR 77's known limit). The one-time move of the window bar's second line
// from the old default, the file name (1), to the program's own name (3, 2592A): a settings.json from before 2592A moves
// once, and a choice made after it is kept.
using System.IO;
using Roda.Common;
using Xunit;
using RodaSettings = Roda.Common.Settings;

namespace Roda.Settings.Tests
{
    public class ProgramTextMoveTests
    {
        private static SettingsFile<RodaSettings> Load(TempDir t, string json)
        {
            string file = Path.Combine(t.Path, "settings.json");
            File.WriteAllText(file, json);
            return new SettingsFile<RodaSettings>(file, new RodaSettings());
        }

        [Fact]
        public void A_file_from_before_2592A_moves_from_the_file_name_to_the_program_name()
        {
            using var t = new TempDir();
            RodaSettings s = Load(t, "{\"RodaBarProgramText\":1}").Settings;

            Assert.True(s.MoveOldProgramText());
            Assert.Equal(3, s.RodaBarProgramText);
            Assert.True(s.RodaBarProgramTextMoved);
        }

        [Fact]
        public void The_move_is_saved_and_a_file_name_picked_afterwards_is_kept()
        {
            using var t = new TempDir();
            var sf = Load(t, "{\"RodaBarProgramText\":1}");
            sf.Settings.MoveOldProgramText();
            sf.Settings.RodaBarProgramText = 1;   // the user picks the file name again in Settings > Taskbar
            sf.Settings = sf.Settings;            // saves

            RodaSettings again = new SettingsFile<RodaSettings>(Path.Combine(t.Path, "settings.json"), new RodaSettings()).Settings;
            Assert.True(again.RodaBarProgramTextMoved);
            Assert.False(again.MoveOldProgramText());
            Assert.Equal(1, again.RodaBarProgramText);
        }

        [Theory]
        [InlineData(0)]   // nothing
        [InlineData(2)]   // the full path
        [InlineData(3)]   // the program's own name
        public void Other_choices_are_left_alone(int choice)
        {
            using var t = new TempDir();
            RodaSettings s = Load(t, "{\"RodaBarProgramText\":" + choice + "}").Settings;

            Assert.False(s.MoveOldProgramText());
            Assert.Equal(choice, s.RodaBarProgramText);
            Assert.True(s.RodaBarProgramTextMoved);
        }

        [Fact]
        public void A_file_already_moved_is_not_moved_again()
        {
            using var t = new TempDir();
            RodaSettings s = Load(t, "{\"RodaBarProgramText\":1,\"RodaBarProgramTextMoved\":true}").Settings;

            Assert.False(s.MoveOldProgramText());
            Assert.Equal(1, s.RodaBarProgramText);
        }

#if !RODAPE
        [Fact]
        public void New_settings_keep_the_program_name_and_get_the_marker()
        {
            var s = new RodaSettings();
            Assert.False(s.MoveOldProgramText());
            Assert.Equal(3, s.RodaBarProgramText);
            Assert.True(s.RodaBarProgramTextMoved);
        }
#endif
    }
}
