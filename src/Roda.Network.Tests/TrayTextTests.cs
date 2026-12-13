using Roda.MenuBarExtensions;
using Xunit;

namespace Roda.Network.Tests
{
    /// <summary>Card 2833 (B3): texts other programs hand the tray are cut to Windows' own lengths, and may be missing.</summary>
    public class TrayTextTests
    {
        /// <summary>13 Dec 2026: a grey program icon is grey all through and keeps its see-through edge.</summary>
        [Fact]
        public void A_grey_icon_loses_its_colour_but_not_its_see_through_parts()
        {
            // two pixels, blue-green-red-alpha: pure red, and half see-through green
            byte[] colour = { 0, 0, 255, 255, 0, 255, 0, 128 };
            var icon = System.Windows.Media.Imaging.BitmapSource.Create(2, 1, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null, colour, 8);
            var grey = (System.Windows.Media.Imaging.BitmapSource)GreyIcon.Of(icon);
            var pixels = new byte[8];
            grey.CopyPixels(pixels, 8, 0);
            Assert.Equal(new byte[] { 76, 76, 76, 255 }, pixels[0..4]);
            Assert.Equal(pixels[4], pixels[5]);
            Assert.Equal(pixels[5], pixels[6]);
            Assert.Equal(128, pixels[7]);
        }

        [Fact]
        public void A_text_within_the_length_is_left_alone()
        {
            Assert.Equal("Volume: 40 %", TrayText.Cut("Volume: 40 %", TrayText.TooltipMax));
            Assert.Equal(new string('a', 128), TrayText.Cut(new string('a', 128), TrayText.TooltipMax));
        }

        [Fact]
        public void A_longer_text_is_cut()
        {
            Assert.Equal(new string('a', 128), TrayText.Cut(new string('a', 5000), TrayText.TooltipMax));
            Assert.Equal(64, TrayText.Cut(new string('b', 65), TrayText.BalloonTitleMax).Length);
            Assert.Equal(256, TrayText.Cut(new string('c', 100000), TrayText.BalloonTextMax).Length);
        }

        [Fact]
        public void Nothing_stays_nothing_and_is_never_null()
        {
            Assert.Equal("", TrayText.Cut(null, 10));
            Assert.Equal("", TrayText.Cut("", 10));
            Assert.Equal("", TrayText.Cut("text", 0));
        }

        [Fact]
        public void A_cut_does_not_leave_half_a_character()
        {
            string text = "ab\U0001F600cd";   // a b (two code units) c d
            Assert.Equal("ab", TrayText.Cut(text, 3));
            Assert.Equal("ab\U0001F600", TrayText.Cut(text, 4));
        }

        [Fact]
        public void The_balloon_line_takes_the_text_then_the_title_then_the_icons_tooltip()
        {
            Assert.Equal("Download done", TrayText.BalloonLine("Download done", "Browser", "Browser icon"));
            Assert.Equal("Browser", TrayText.BalloonLine("", "Browser", "Browser icon"));
            Assert.Equal("Browser icon", TrayText.BalloonLine(null, null, "Browser icon"));
            Assert.Equal("", TrayText.BalloonLine(null, null, null));   // threw before: a balloon with nothing in it
            Assert.Equal("two lines", TrayText.BalloonLine("two\nlines", null, null));
            Assert.Equal(256, TrayText.BalloonLine(new string('x', 9000), null, null).Length);
        }

        [Fact]
        public void The_converter_cuts_to_its_parameter_and_gives_no_empty_tooltip()
        {
            var converter = new TrayTextConverter();
            Assert.Equal("abc", converter.Convert("abcdef", typeof(string), "3", null));
            Assert.Equal(new string('a', 128), converter.Convert(new string('a', 300), typeof(string), null, null));
            Assert.Null(converter.Convert(null, typeof(string), "64", null));
            Assert.Null(converter.Convert("", typeof(string), "64", null));
        }
    }
}
