// Roda addition (26 Dec 2026, card 2596A). Licensed under the Apache License 2.0.
// The Programs room as a launcher, as Android's app drawer: the search bar (the Android room's, moved here), the favourites
// at the top, the folders (the Programs list's groups), then all programs A to Z, as tiles with the name beneath (2662A).
// A folder opens in place under a back line. The open programs are not here: the window bar shows them.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Shapes;
using Roda.Common.Localization;

namespace Roda.ActionCentre
{
    public partial class AppBarPanel
    {
        private string _folder;   // the open folder's name; null = the launcher's top
        private bool _launcherDirty = true;

        /// <summary>The favourites, the programs or the folders changed: drawn again now when shown, else when next opened.</summary>
        public void RefreshPrograms()
        {
            _launcherDirty = true;
            if (IsShown) RebuildLauncher();
        }

        private void MoveSearchTo(Border slot)
        {
            if (SearchPill.Parent == slot) return;
            ((Border)SearchPill.Parent).Child = null;
            slot.Child = SearchPill;
        }

        private void RebuildLauncher()
        {
            if (_room != PanelRooms.Programs || !_launcherDirty || MenuOpen) return;
            _launcherDirty = false;
            Launcher.Children.Clear();
            FolderBack.Children.Clear();
            LauncherEmpty.Visibility = Visibility.Collapsed;

            IReadOnlyList<PinnedProgram> pins = _programs.Pinned;
            string query = SearchBox.Text.Trim();
            if (query.Length > 0)
            {
                IReadOnlyList<PinnedProgram> found = _programs.Find(query);
                Launcher.Children.Add(Tiles(found, pins.Count));
                Empty(found.Count == 0, "No program matches.");
                return;
            }

            ProgramFolder open = _folder == null ? null : _programs.Folders.FirstOrDefault(f => f.Name == _folder);
            if (open != null)
            {
                FolderBack.Children.Add(InfoLine("‹  All programs", null, true, () => { _folder = null; _launcherDirty = true; RebuildLauncher(); }));
                Launcher.Children.Add(GroupHeading(open.Name, keepName: true));
                Launcher.Children.Add(Tiles(open.Programs, pins.Count));
                return;
            }
            _folder = null;

            if (pins.Count > 0)
            {
                Launcher.Children.Add(GroupHeading("Favourites"));
                Launcher.Children.Add(TileGrid(pins.Select((p, i) => ProgramTile(p, i, pins.Count))));
            }
            IReadOnlyList<ProgramFolder> folders = _programs.Folders;
            if (folders.Count > 0)
            {
                Launcher.Children.Add(GroupHeading("Folders"));
                Launcher.Children.Add(TileGrid(folders.Select(FolderTile)));
            }
            IReadOnlyList<PinnedProgram> all = _programs.All;
            if (all.Count > 0)
            {
                Launcher.Children.Add(GroupHeading("All programs"));
                Launcher.Children.Add(Tiles(all, pins.Count));
            }
            Empty(pins.Count + all.Count == 0, "No programs yet. Drop a program or a shortcut here to pin it.");
        }

        private void Empty(bool none, string text)
        {
            LauncherEmpty.Text = text;
            LauncherEmpty.Visibility = none ? Visibility.Visible : Visibility.Collapsed;
        }

        private TextBlock GroupHeading(string text, bool keepName = false)
        {
            TextBlock heading = Muted(text);
            heading.Margin = new Thickness(2, 10, 2, 4);
            if (keepName) AutoTranslate.SetKeep(heading, true);
            return heading;
        }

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

        private Grid Tiles(IReadOnlyList<PinnedProgram> programs, int favourites) => TileGrid(programs.Select(p => ProgramTile(p, -1, favourites)));

        private const int NameLines = 3;

        private Button ProgramTile(PinnedProgram p, int favourite, int favourites)
        {
            var iconBox = new Grid { Width = AndroidDrawer.IconDip, Height = AndroidDrawer.IconDip, HorizontalAlignment = HorizontalAlignment.Center };
            var icon = new ContentControl { Focusable = false, IsTabStop = false };
            // read through a binding: the icon is made in the background and shows when it arrives
            if (p.Source != null) icon.SetBinding(ContentControl.ContentProperty, new Binding("Icon") { Source = p.Source, Mode = BindingMode.OneWay, Converter = new TileIcon(this, p.Name) });
            else icon.Content = IconFor(null, AndroidDrawer.Letter(p.Name), AndroidDrawer.IconDip);
            iconBox.Children.Add(icon);
            if (p.IsAndroid) iconBox.Children.Add(AndroidMark(new Thickness(0)));   // 2650A

            Button b = TileButton(iconBox, p.Name, p.Name, "", p, NameLines);
            b.VerticalAlignment = VerticalAlignment.Top;
            b.Click += (s, e) =>
            {
                // 868: Ctrl+Shift+click starts it as administrator, as on Windows' own taskbar
                if (Roda.Common.RunAsAdministrator.IsRequested(Keyboard.Modifiers) && CanRunElevated(p)) StartAsAdministrator(p);
                else if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) Start(p);   // a new copy, as today
                else GoToOrStart(p);
            };
            b.PreviewMouseUp += (s, e) =>
            {
                if (e.ChangedButton == MouseButton.Middle) { e.Handled = true; Start(p); }
            };
            b.MouseRightButtonUp += (s, e) => { e.Handled = true; ShowMenu(b, ProgramMenu(p, favourite, favourites)); };
            return b;
        }

        private Button FolderTile(ProgramFolder folder)
        {
            var iconBox = new Grid { Width = AndroidDrawer.IconDip, Height = AndroidDrawer.IconDip, HorizontalAlignment = HorizontalAlignment.Center };
            var plate = new Rectangle { RadiusX = 10, RadiusY = 10, StrokeThickness = 1 };
            plate.SetResourceReference(Shape.FillProperty, "RodaBarRise");
            plate.SetResourceReference(Shape.StrokeProperty, "RodaBarLine");
            iconBox.Children.Add(plate);
            Path glyph = Glyph("IconProgramFolder", "RodaBarText");
            glyph.Width = glyph.Height = 24;
            iconBox.Children.Add(glyph);

            Button b = TileButton(iconBox, folder.Name, folder.Name, "", folder, NameLines);
            b.VerticalAlignment = VerticalAlignment.Top;
            b.Click += (s, e) =>
            {
                _folder = folder.Name;
                _launcherDirty = true;
                RebuildLauncher();
            };
            return b;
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
