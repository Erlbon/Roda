// Roda addition (26 Dec 2026; the owner: a Linux launcher for the programs installed through WSL). Licensed under the Apache License 2.0.
// The Linux room: the Linux programs WSLg put in the Start menu, as tiles with the name beneath (the Android room's look) and
// its search bar; with several distributions a heading for each. Without WSL it offers to set it up (2733A); with a distribution
// and no program it says so and has a button for the distribution's terminal. What there is to show comes from LinuxRooms.Current.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Roda.Common.Loading;
using Roda.Common.Localization;

namespace Roda.ActionCentre
{
    public partial class AppBarPanel
    {
        private ILinuxRoom _linux;
        private bool _linuxDirty = true;
        private LinuxSetupOffer _offer;
        private LinuxStep _step;

        private enum LinuxStep { Offer, Asking, Question }

        private void AttachLinux()
        {
            if (_linux != null) _linux.Changed -= OnLinuxChanged;
            _linux = LinuxRooms.Current;
            if (_linux != null) _linux.Changed += OnLinuxChanged;
            _linuxDirty = true;
            RebuildLinux();
        }

        private void OnLinuxChanged(object sender, EventArgs e) =>
            Dispatcher.BeginInvoke(new Action(() => { _linuxDirty = true; RebuildLinux(); }), System.Windows.Threading.DispatcherPriority.Background);

        private void MoveSearchTo(Border slot)
        {
            if (SearchPill.Parent == slot) return;
            ((Border)SearchPill.Parent).Child = null;
            slot.Child = SearchPill;
        }

        private void RebuildLinux()
        {
            if (_room != PanelRooms.Linux || !_linuxDirty || MenuOpen) return;
            _linuxDirty = false;
            LinuxList.Children.Clear();
            LinuxState state = _linux?.State ?? LinuxState.NotSetUp;
            SearchPill.Visibility = state == LinuxState.Programs ? Visibility.Visible : Visibility.Collapsed;

            if (state == LinuxState.NotSetUp) { DrawOffer(); return; }
            if (state == LinuxState.Installing)
            {
                LinuxList.Children.Add(Wait(Text("Windows' installer is open in its own window. When it is done, the Linux programs you install show here."), _linux.InstallingSince));
                return;
            }
            if (state == LinuxState.NeedsRestart)
            {
                LinuxList.Children.Add(Note("WSL is in place. Windows must restart before the Linux system can be installed. After the restart, press Set up Linux programs here again."));
                LinuxList.Children.Add(AndroidButton("Restart the PC", true, Roda.Common.SystemPower.ShowRebootConfirmation, primary: true));
                return;
            }
            if (state == LinuxState.NoPrograms)
            {
                IReadOnlyList<string> systems = _linux.Systems;
                string names = systems.Count < 2 ? string.Join("", systems)
                    : string.Format(Text("{0} and {1}"), string.Join(", ", systems.Take(systems.Count - 1)), systems.Last());
                TextBlock line = Note(string.Format(Text("No Linux programs yet. The ones you install in {0} show up here."), names));
                AutoTranslate.SetKeep(line, true);
                LinuxList.Children.Add(line);
                foreach (string system in systems)
                {
                    string name = system;
                    Button terminal = AndroidButton(string.Format(Text("Open {0}'s terminal"), name), true, () => _linux.OpenTerminal(name), primary: systems.Count == 1);
                    AutoTranslate.SetKeep(terminal, true);
                    terminal.Margin = new Thickness(0, 0, 0, 6);
                    LinuxList.Children.Add(terminal);
                }
                return;
            }

            List<LinuxProgram> shown = LinuxDrawer.Filter(_linux.Programs, SearchBox.Text);
            if (shown.Count == 0) { LinuxList.Children.Add(Note("No program matches.")); return; }
            bool several = shown.Select(p => p.Distribution).Distinct(StringComparer.OrdinalIgnoreCase).Skip(1).Any();
            foreach (IGrouping<string, LinuxProgram> group in shown.GroupBy(p => p.Distribution, StringComparer.OrdinalIgnoreCase))
            {
                if (several) LinuxList.Children.Add(GroupHeading(group.Key, keepName: true));
                LinuxList.Children.Add(TileGrid(group.Select(LinuxTile)));
            }
        }

        private TextBlock Note(string text)
        {
            TextBlock note = Muted(text, Roda.Common.RodaFonts.MediumSize);
            note.Margin = new Thickness(2, 12, 2, 10);
            return note;
        }

        private WaitLine Wait(string text, DateTime? since = null)
        {
            var wait = new WaitLine { Margin = new Thickness(2, 14, 2, 6) };
            wait.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");   // its texts take it from here: the panel has no colour of its own to give
            wait.Begin(text, since: since);
            return wait;
        }

        private TextBlock GroupHeading(string text, bool keepName = false)
        {
            TextBlock heading = Muted(text);
            heading.Margin = new Thickness(2, 10, 2, 4);
            if (keepName) AutoTranslate.SetKeep(heading, true);
            return heading;
        }

        // ---- The offer (2733A) ----

        private void DrawOffer()
        {
            if (_step == LinuxStep.Asking)
            {
                LinuxList.Children.Add(Wait(Text("Asking Microsoft's list what Windows would download")));
                return;
            }
            if (_step == LinuxStep.Question && _offer != null)
            {
                TextBlock question = Note(QuestionText(_offer));
                AutoTranslate.SetKeep(question, true);
                LinuxList.Children.Add(question);
                Button yes = AndroidButton("Download and set up", true, () => { if (_linux.Install()) _step = LinuxStep.Offer; Redraw(); }, primary: true);
                Button no = AndroidButton("Not now", true, () => { _step = LinuxStep.Offer; Redraw(); });
                no.Margin = new Thickness(0, 6, 0, 0);
                LinuxList.Children.Add(yes);
                LinuxList.Children.Add(no);
                return;
            }
            LinuxList.Children.Add(Note("Linux programs run on Windows through WSL. Set it up, install a Linux program in it, and it shows here with the others."));
            LinuxList.Children.Add(AndroidButton("Set up Linux programs", _linux != null, AskForOffer, primary: true));
        }

        private async void AskForOffer()
        {
            _step = LinuxStep.Asking;
            Redraw();
            _offer = await _linux.ReadOffer();
            _step = LinuxStep.Question;
            Redraw();
        }

        private void Redraw()
        {
            _linuxDirty = true;
            RebuildLinux();
        }

        /// <summary>What the question says: the name and size of the download, from Microsoft's own list, and that Windows may restart.</summary>
        internal static string QuestionText(LinuxSetupOffer offer)
        {
            string sentence = offer.DistributionBytes is long size
                ? string.Format(Text("Windows will download {0}, about {1}, from Microsoft's list."), LinuxSetupParse.Distribution, LinuxDrawer.Size(size))
                : string.Format(Text("Windows will download {0}. The size could not be read."), LinuxSetupParse.Distribution);
            if (offer.WslMissing)
                sentence += " " + (offer.WslBytes is long wsl
                    ? string.Format(Text("WSL itself comes on top, about {0}, from Microsoft's releases on GitHub."), LinuxDrawer.Size(wsl))
                    : Text("WSL itself comes on top. Its size could not be read."));
            return sentence + " " + Text("Windows may ask to restart.");
        }

        // ---- Tiles ----

        private const int NameLines = 3;

        // each row is as high as its longest name needs, so one long name does not spread all the others apart
        private Grid TileGrid(IEnumerable<Button> tiles)
        {
            var grid = new Grid { VerticalAlignment = VerticalAlignment.Top };
            int columns = AndroidDrawer.Columns(RoomWidth() - 24);
            for (int i = 0; i < columns; i++) grid.ColumnDefinitions.Add(new ColumnDefinition());
            foreach (Button tile in tiles)
            {
                int n = grid.Children.Count;
                if (n % columns == 0) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                Grid.SetRow(tile, n / columns);
                Grid.SetColumn(tile, n % columns);
                grid.Children.Add(tile);
            }
            return grid;
        }

        private Button LinuxTile(LinuxProgram p)
        {
            var iconBox = new Grid { Width = AndroidDrawer.IconDip, Height = AndroidDrawer.IconDip, HorizontalAlignment = HorizontalAlignment.Center };
            var icon = new ContentControl { Focusable = false, IsTabStop = false };
            // read through a binding: the icon is made in the background and shows when it arrives
            if (p.Source != null) icon.SetBinding(ContentControl.ContentProperty, new Binding("Icon") { Source = p.Source, Mode = BindingMode.OneWay, Converter = new TileIcon(this, p.Name) });
            else icon.Content = IconFor(null, AndroidDrawer.Letter(p.Name), AndroidDrawer.IconDip);
            iconBox.Children.Add(icon);

            Button b = TileButton(iconBox, p.Name, p.Name, "", p, NameLines);
            b.VerticalAlignment = VerticalAlignment.Top;
            b.Click += (s, e) => OpenLinux(p);
            return b;
        }

        private async void OpenLinux(LinuxProgram p)
        {
            try
            {
                Task open = _linux.Open(p);
                await Task.WhenAny(open, Task.Delay(1500));   // with the Linux system running the window is there before that
                if (!open.IsCompleted)
                {
                    WaitLine wait = Wait(string.Format(Text("Starting {0}"), p.Name));
                    LinuxList.Children.Insert(0, wait);
                    await open;
                    LinuxList.Children.Remove(wait);
                }
                await open;
            }
            catch (Exception ex) { Failed($"Linux room: start {p.Name}", ex, string.Format(Text("Could not start {0}"), p.Name)); }
        }

        /// <summary>The icon the program has now (the real one when it has arrived), or a circle with its first letter.</summary>
        private sealed class TileIcon : IValueConverter
        {
            private readonly AppBarPanel _panel;
            private readonly string _name;

            public TileIcon(AppBarPanel panel, string name)
            {
                _panel = panel;
                _name = name;
            }

            public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
                _panel.IconFor(value, AndroidDrawer.Letter(_name), AndroidDrawer.IconDip);

            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
        }
    }
}
