using System;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Roda.MenuBar;
using Xunit;

namespace Roda.Network.Tests
{
    /// <summary>The Tasks button's load bars.</summary>
    public class LoadBarsTests
    {
        /// <summary>The load is read on a pool thread; a property of the element read there ended Roda at every start (2698A).</summary>
        [Fact]
        public void A_new_reading_may_come_from_another_thread()
        {
            Exception error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var bars = new LoadBars();
                    bars.Measure(new Size(100, 100));
                    bars.Arrange(new Rect(bars.DesiredSize));
                    new RenderTargetBitmap(40, 40, 96, 96, PixelFormats.Pbgra32).Render(bars);   // drawn once, so there are heights to compare with

                    var reader = new Thread(() =>
                    {
                        try { bars.Changed(); }
                        catch (Exception ex) { error = ex; }
                    });
                    reader.Start();
                    reader.Join();
                }
                catch (Exception ex) { error = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.Null(error);
        }
    }
}
