// Roda addition (25 Dec 2026, 4325A): the power tools menu (MenuBar.PowerTools.cs), filled without a bar on the screen.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Xunit;

namespace Roda.Network.Tests
{
    [Collection(nameof(RailTrayTests))]
    public class PowerToolsIconsTests
    {
        private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;

        private sealed record Command(string Identifier) : IRodaCommandInfo
        {
            public string Description => "";
            public string Label => "";
            public bool IsAvailable => true;
            public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
        }

        private sealed class EveryCommand : ICommandService
        {
            public IReadOnlyCollection<IRodaCommandInfo> Commands { get; } =
                new[] { "StartTaskManager", "CheckThisPc", "OpenStartupList", "OpenPrinters", "OpenFirewall", "OpenQuarantine", "ShowRunDialog" }.Select(id => new Command(id)).ToArray();
            public void Start() { }
            public bool InvokeCommand(string identifier, params (string name, object value)[] parameters) => true;
            public event EventHandler<CommandInvokedEventArgs> CommandInvoked { add { } remove { } }
            public void Dispose() { }
        }

        [Fact]
        public void Every_line_has_an_icon_of_its_own_that_fits_its_square() => RailTrayTests.OnSta(() =>
        {
            Type type = typeof(Roda.MenuBar.MenuBar);
            object bar = RuntimeHelpers.GetUninitializedObject(type);
            var menu = new MenuItem();
            type.GetField("_powerTools", Hidden).SetValue(bar, menu);
            type.GetField("_commandService", Hidden).SetValue(bar, new EveryCommand());
            type.GetMethod("fillPowerTools", Hidden).Invoke(bar, null);

            var lines = menu.Items.OfType<MenuItem>().ToList();
            Assert.Equal(29, lines.Count);
            var pen = new Pen(Brushes.Black, 1.2);
            foreach (MenuItem line in lines)
            {
                var bounds = ((Path)line.Icon).Data.GetRenderBounds(pen);
                Assert.True(bounds.Left >= 0 && bounds.Top >= 0 && bounds.Right <= 16 && bounds.Bottom <= 16, $"{line.Header}: {bounds}");
            }
            Assert.Empty(lines.GroupBy(l => ((Path)l.Icon).Data.ToString()).Where(same => same.Count() > 1).Select(same => string.Join(", ", same.Select(l => l.Header))));
        });

        [Theory]
        [InlineData("/c exit 3", true)]     // it failed: Windows' own tool opens
        [InlineData("/c exit 0", false)]    // a second start that handed its page over
        [InlineData("/c pause", false)]     // still open when the time is up
        public async Task Only_a_program_that_ends_with_an_error_counts_as_failed(string arguments, bool failed)
        {
            using var program = Process.Start(new ProcessStartInfo("cmd.exe", arguments) { CreateNoWindow = true, RedirectStandardInput = true });
            try
            {
                Assert.Equal(failed, await Roda.MenuBar.MenuBar.FailsWithin(program, TimeSpan.FromSeconds(5)));
            }
            finally
            {
                program.Kill();
            }
        }
    }
}
