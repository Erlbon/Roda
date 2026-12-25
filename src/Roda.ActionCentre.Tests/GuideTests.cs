// Roda addition (25 Dec 2026, 4261A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    public class GuideTests
    {
        private static readonly string Src = SourceFolder();
        private static readonly string Code = string.Join("\n", Directory.EnumerateDirectories(Src)
            .Where(d => !d.EndsWith("Tests"))
            .SelectMany(d => Directory.EnumerateFiles(d, "*.*", SearchOption.AllDirectories))
            .Where(f => (f.EndsWith(".xaml") || f.EndsWith(".cs")) && Path.GetFileName(f) != "Guide.cs").Select(File.ReadAllText));

        public static TheoryData<string> Titles => new TheoryData<string>(Guide.All.Select(g => g.Title));

        // a guide breaks when its button is renamed or goes away, when another element gets the same name (the ring could go
        // round that one), or when the button's words change
        [Theory]
        [MemberData(nameof(Titles))]
        public void Every_guide_names_what_is_in_the_code(string title)
        {
            Guide guide = Guide.All.Single(g => g.Title == title);
            foreach (string name in guide.Steps.SelectMany(s => s.Names))
                Assert.True(Regex.Matches(Code, $"\\bName ?= ?\"{name}\"").Count == 1, name);

            var norwegian = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(
                File.ReadAllText(Path.Combine(Src, "Roda.Common", "Localization", "texts.json")))["nb_NO"];
            foreach (string label in new[] { "Crop an area", "Connect", "Shut down", "Restart" })
                foreach (GuideStep step in guide.Steps.Where(s => s.Text.Contains(label)))
                {
                    Assert.Contains($"\"{label}\"", Code);
                    Assert.Contains(norwegian[label], norwegian[step.Text]);
                }
        }

        [Theory]
        [InlineData("sound", "Turn the sound up or down")]
        [InlineData("lyd", "Turn the sound up or down")]
        [InlineData("wi-fi", "Join a Wi-Fi network")]
        [InlineData("screenshot", "Take a picture of the screen")]
        [InlineData("shut down", "Turn off or restart the PC")]
        [InlineData("start menu", "Start a program")]
        [InlineData("so")]
        [InlineData("invoice")]
        public void What_is_typed_finds_the_guide(string typed, params string[] titles) =>
            Assert.Equal(titles, Guide.Match(typed).Select(g => g.Title));

        [Fact]
        public void The_guide_follows_what_the_person_does()
        {
            bool button = true, menu = false;
            var run = new GuideRun(2);
            void Look() => run.Look(step => step == 0 ? button : menu);

            Look();
            Assert.Equal((0, (int?)0), (run.Step, run.Ringed));
            menu = true;                       // the person clicked: the menu is open
            Look();
            Assert.Equal((1, (int?)1), (run.Step, run.Ringed));
            run.Go(-1);                        // Back, with the menu still open for a moment
            Look();
            Assert.Equal((0, (int?)0), (run.Step, run.Ringed));
            menu = false;
            Look();
            run.Go(1);                         // Next without the click: the ring stays on the button that opens it
            Look();
            Assert.Equal((1, (int?)0), (run.Step, run.Ringed));
            button = false;                    // hidden or switched off: no ring at all
            Look();
            Assert.Null(run.Ringed);
        }

        [Theory]
        [InlineData(1860, 300, 60, 40, true)]     // the rail on the right edge
        [InlineData(1860, 1030, 60, 40, true)]    // power, in the lower corner
        [InlineData(1470, 300, 390, 500, true)]   // a menu open beside it
        [InlineData(0, 30, 1500, 1000, true)]     // a menu over most of the screen
        [InlineData(100, 0, 40, 29, false)]       // the menu bar
        [InlineData(1700, 0, 40, 29, false)]
        [InlineData(1700, 1050, 40, 30, false)]   // the menu bar along the bottom
        public void The_card_stays_on_the_screen_and_off_the_button(int x, int y, int width, int height, bool tall)
        {
            var screen = new Rectangle(-1920, 200, 1920, 1080);   // left of the main screen, and lower
            var button = new Rectangle(screen.X + x, screen.Y + y, width, height);
            Rectangle card = GuidePlace.Card(screen, button, button, new Size(340, 180), tall, 16);
            Assert.True(screen.Contains(card), card.ToString());
            Assert.False(card.IntersectsWith(button), card.ToString());
        }

        // in a window that is never shown
        [Fact]
        public void The_ring_goes_round_the_button_where_it_stands_and_not_one_that_cannot_be_clicked()
        {
            var rings = new Dictionary<string, Rectangle>();
            Exception error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var small = new Viewbox { Width = 40, Height = 40, Child = new Button { Name = "Here", Width = 80, Height = 80 } };
                    Canvas.SetLeft(small, 100);
                    Canvas.SetTop(small, 50);
                    var off = new Button { Name = "Off", Width = 40, Height = 40, IsEnabled = false };
                    var list = new ScrollViewer
                    {
                        Width = 90, Height = 50,
                        Content = new StackPanel { Children = { new Border { Height = 300 }, new Button { Name = "Below", Height = 40 } } }
                    };
                    var root = new Canvas { Width = 400, Height = 300, Children = { small, off, list } };
                    const int WS_POPUP = unchecked((int)0x80000000);
                    using var source = new HwndSource(new HwndSourceParameters("guide test", 400, 300) { PositionX = 20, PositionY = 30, WindowStyle = WS_POPUP });
                    source.RootVisual = root;
                    root.UpdateLayout();
                    double scale = VisualTreeHelper.GetDpi(root).DpiScaleX;
                    var found = new List<GuideOverlay.Spot>();
                    GuideOverlay.Collect(root, root, source.Handle, new HashSet<string> { "Here", "Off", "Below" }, found);
                    foreach (GuideOverlay.Spot spot in found)
                    {
                        Rectangle button = spot.Ring;
                        button.Inflate(-(int)(4 * scale), -(int)(4 * scale));
                        int Dip(double pixels) => (int)Math.Round(pixels / scale);
                        rings[spot.Name] = new Rectangle(Dip(button.X - 20), Dip(button.Y - 30), Dip(button.Width), Dip(button.Height));
                    }
                }
                catch (Exception ex) { error = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.Null(error);
            Assert.Equal(new Dictionary<string, Rectangle> { ["Here"] = new Rectangle(100, 50, 40, 40) }, rings);
        }

        private static string SourceFolder()
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "Roda.sln"))) return d.FullName;
            throw new InvalidOperationException("Roda.sln not found above " + AppContext.BaseDirectory);
        }
    }
}
