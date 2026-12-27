// Roda addition (11 Dec 2026, cards 887 and 888): tests for the rules behind the volume popup (VolumeLogic).
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class VolumeLogicTests
    {
        // 1629B (11 Dec 2026): the search fields' volume command
        [Theory]
        [InlineData("vol 40", 40)]
        [InlineData("vol 0", 0)]
        [InlineData("vol 100", 100)]
        [InlineData("Vol 55", 55)]
        [InlineData(" volume 25", 25)]
        [InlineData("volum 30", 30)]
        [InlineData("vol 40%", 40)]
        [InlineData("vol 40 %", 40)]
        [InlineData("vol   7  ", 7)]
        public void A_volume_command_gives_the_percent(string text, int percent)
        {
            Assert.Equal(percent, VolumeLogic.Command(text));
        }

        [Theory]
        [InlineData("vol")]
        [InlineData("vol 101")]
        [InlineData("vol -5")]
        [InlineData("vol 4.5")]
        [InlineData("vol up")]
        [InlineData("volcano 2")]
        [InlineData("vol 40 50")]
        [InlineData("40")]
        [InlineData("")]
        [InlineData(null)]
        public void Other_text_is_no_volume_command(string text)
        {
            Assert.Null(VolumeLogic.Command(text));
        }

        [Fact]
        public void A_wheel_notch_is_two_percent_and_shift_makes_it_one()
        {
            Assert.Equal(0.62f, VolumeLogic.Wheel(0.60f, 1, false), 3);
            Assert.Equal(0.58f, VolumeLogic.Wheel(0.60f, -1, false), 3);
            Assert.Equal(0.61f, VolumeLogic.Wheel(0.60f, 1, true), 3);
            Assert.Equal(0.66f, VolumeLogic.Wheel(0.60f, 3, false), 3);
        }

        [Fact]
        public void The_wheel_stops_at_zero_and_at_full()
        {
            Assert.Equal(0f, VolumeLogic.Wheel(0.01f, -5, false));
            Assert.Equal(1f, VolumeLogic.Wheel(0.99f, 5, false));
        }

        [Fact]
        public void A_level_that_is_not_a_whole_percent_is_rounded_before_it_steps()
        {
            Assert.Equal(0.52f, VolumeLogic.Wheel(0.5049f, 1, false), 3);
        }

        [Fact]
        public void Small_touchpad_movements_are_added_up_to_whole_notches()
        {
            var w = new WheelSteps();
            Assert.Equal(0, w.Add(30));
            Assert.Equal(0, w.Add(30));
            Assert.Equal(0, w.Add(30));
            Assert.Equal(1, w.Add(30));   // 120 in all
            Assert.Equal(0, w.Add(60));
            Assert.Equal(-1, w.Add(-120 - 60 + 0));   // 60 - 180 = -120
        }

        [Fact]
        public void A_big_wheel_jump_gives_several_notches_and_keeps_the_rest()
        {
            var w = new WheelSteps();
            Assert.Equal(2, w.Add(300));
            Assert.Equal(1, w.Add(60));   // 60 left over + 60
        }

        [Fact]
        public void Keys_step_by_two_ten_and_to_the_ends()
        {
            Assert.Equal(52, VolumeLogic.Key(50, "Up"));
            Assert.Equal(48, VolumeLogic.Key(50, "Down"));
            Assert.Equal(60, VolumeLogic.Key(50, "PageUp"));
            Assert.Equal(40, VolumeLogic.Key(50, "PageDown"));
            Assert.Equal(0, VolumeLogic.Key(50, "Home"));
            Assert.Equal(100, VolumeLogic.Key(50, "End"));
            Assert.Equal(100, VolumeLogic.Key(99, "Up"));
            Assert.Equal(50, VolumeLogic.Key(50, "Space"));
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(1, 1)]
        [InlineData(5, 1)]
        [InlineData(50, 6)]
        [InlineData(62, 7)]
        [InlineData(100, 12)]
        public void The_stepped_edge_lights_none_at_zero_and_at_least_one_above(int percent, int lit)
        {
            Assert.Equal(lit, VolumeLogic.LitBars(percent));
        }

        [Fact]
        public void The_bars_grow_from_the_cut_to_the_full_height()
        {
            Assert.Equal(5 + 19.0 / 12, VolumeLogic.BarHeight(0, 5, 24), 6);
            Assert.Equal(24, VolumeLogic.BarHeight(VolumeLogic.Bars - 1, 5, 24), 6);
        }

        [Fact]
        public void A_click_gives_its_place_as_percent_within_the_range()
        {
            Assert.Equal(0, VolumeLogic.PercentAt(-0.2));
            Assert.Equal(62, VolumeLogic.PercentAt(0.62));
            Assert.Equal(100, VolumeLogic.PercentAt(1.4));
        }

        [Fact]
        public void The_icon_state_follows_mute_then_zero_then_half()
        {
            Assert.Equal(VolumeState.Mute, VolumeLogic.State(true, 80));
            Assert.Equal(VolumeState.Off, VolumeLogic.State(false, 0));
            Assert.Equal(VolumeState.Low, VolumeLogic.State(false, 49));
            Assert.Equal(VolumeState.Full, VolumeLogic.State(false, 50));
        }

        [Fact]
        public void The_description_says_muted_or_the_percent()
        {
            Assert.Equal("Volume: muted", VolumeLogic.Describe(true, 40));
            Assert.Equal("Volume: 40 %", VolumeLogic.Describe(false, 40));
        }

        [Fact]
        public void Programs_sort_playing_first_then_by_name_with_system_sounds_last()
        {
            Assert.True(VolumeLogic.CompareProgram(true, "Zed", false, false, "Abe", false) < 0);
            Assert.True(VolumeLogic.CompareProgram(false, "Abe", false, false, "bob", false) < 0);
            Assert.True(VolumeLogic.CompareProgram(false, "System sounds", true, true, "Zed", false) > 0);
            Assert.Equal(0, VolumeLogic.CompareProgram(false, "abe", false, false, "ABE", false));
        }

        [Fact]
        public void The_balance_knob_keeps_the_louder_side_at_the_same_volume()
        {
            Assert.Equal((0.8f, 0.8f), VolumeLogic.Channels(0.8f, 0));
            Assert.Equal((0.4f, 0.8f), VolumeLogic.Channels(0.8f, 0.5f));
            Assert.Equal((0.8f, 0f), VolumeLogic.Channels(0.8f, -1));
            Assert.Equal(0.5f, VolumeLogic.BalanceOf(0.4f, 0.8f));
            Assert.Equal(0f, VolumeLogic.BalanceOf(0, 0));   // muted to nothing: no side to lean to
        }

        [Fact]
        public void A_resource_reference_is_not_a_program_name()
        {
            Assert.Equal("Spotify", VolumeLogic.ProgramName("Spotify", "spotify.exe"));
            Assert.Equal("Firefox", VolumeLogic.ProgramName(@"@%SystemRoot%\System32\AudioSrv.Dll,-203", "Firefox"));
            Assert.Equal("Firefox", VolumeLogic.ProgramName("", "Firefox"));
            Assert.Equal("Program", VolumeLogic.ProgramName(null, null));
        }

        /// <summary>4360A and 4361A: the line names where the sound goes, and keeps the program's own choice while it is unplugged.</summary>
        [Theory]
        [InlineData(null, true, "desk", null)]
        [InlineData("tv", true, "tv", "tv")]
        [InlineData("tv", true, "desk", "tv")]       // the TV is off: Windows plays it on the default
        [InlineData(null, true, "headset", "headset")]   // a call program that picks its own
        [InlineData(null, false, "headset", null)]       // silent: where it played last says nothing
        public void A_programs_line_names_its_own_speaker_or_the_one_it_plays_on(string chosen, bool active, string playsOn, string shown) =>
            Assert.Equal(shown, VolumeLogic.SpeakerShown(chosen, active, playsOn, "desk"));

        [Fact]
        public void The_per_program_device_id_has_the_format_windows_wants_and_comes_back()
        {
            string id = "{0.0.0.00000000}.{8f1a2b3c-0000-0000-0000-000000000000}";
            string policy = VolumeLogic.PolicyDeviceId(id);
            Assert.StartsWith(@"\\?\SWD#MMDEVAPI#", policy);
            Assert.EndsWith("#{e6327cad-dcec-4949-ae8a-991e976a79d2}", policy);
            Assert.Equal(id, VolumeLogic.EndpointIdFromPolicy(policy));
            Assert.Null(VolumeLogic.EndpointIdFromPolicy(""));
            Assert.Null(VolumeLogic.EndpointIdFromPolicy(null));
        }
    }
}
