using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Media.Imaging;
using ManagedShell.Common.Enums;
using ManagedShell.Common.Helpers;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    /// <summary>26 Dec 2026: grey squares in the Programs menu and the search, when the window bar's thread had asked for
    /// Windows' icon list first.</summary>
    public class ShellIconsTests
    {
        private static T On<T>(ApartmentState state, Func<T> ask)
        {
            T answer = default;
            Exception failed = null;
            var thread = new Thread(() =>
            {
                try { answer = ask(); }
                catch (Exception ex) { failed = ex; }
            });
            thread.SetApartmentState(state);
            thread.Start();
            thread.Join();
            if (failed != null) throw new Exception(failed.Message, failed);
            return answer;
        }

        private static byte[] Picture(string path, IconSize size)
        {
            var icon = (BitmapSource)IconImageConverter.GetImageFromHIcon(ShellIcons.ForFile(path, size), false);
            if (icon == null) return null;
            var pixels = new byte[icon.PixelWidth * icon.PixelHeight * 4];
            icon.CopyPixels(pixels, icon.PixelWidth * 4, 0);
            return pixels;
        }

        [Theory]
        [InlineData(IconSize.Small)]
        [InlineData(IconSize.Large)]
        [InlineData(IconSize.ExtraLarge)]
        public void Every_thread_gets_a_programs_own_icon_whichever_thread_asked_first(IconSize size)
        {
            string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            string registry = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "regedit.exe");
            On(ApartmentState.STA, () => { DestroyIcon(IconHelper.GetIconByFilename(explorer, size)); return true; });   // the window bar's way, first

            byte[] first = On(ApartmentState.STA, () => Picture(explorer, size));
            Assert.NotNull(first);
            Assert.Equal(first, On(ApartmentState.STA, () => Picture(explorer, size)));
            Assert.Equal(first, On(ApartmentState.MTA, () => Picture(explorer, size)));
            Assert.NotEqual(first, On(ApartmentState.STA, () => Picture(registry, size)));   // not one plain icon for all
        }

        [Fact]
        public void A_shortcut_that_is_gone_has_no_icon_so_its_programs_is_asked_for() =>
            Assert.Equal(IntPtr.Zero, ShellIcons.ForFile(Path.Combine(AppContext.BaseDirectory, "gone.lnk"), IconSize.Large));

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr icon);
    }
}
