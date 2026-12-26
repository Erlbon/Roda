using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ManagedShell.Common.Helpers;
using Roda.Common;
using Roda.DynamicDesktop.Wallpaper;
using Roda.SupportingClasses;
using Roda.VirtualDesktops;

namespace Roda
{
    // Roda addition (26 Dec 2026, 1852A): "Wallpaper per desktop" on the Wallpaper page, built in code under the wheel's lines. A virtual
    // desktop may have a picture, a solid colour, the wheel or the slideshow of its own; the others use the main wallpaper. Only as
    // the shell: beside Explorer Windows keeps each desktop's picture and Roda cannot set or give it back in a documented way.
    public partial class SettingsUI
    {
        private void loadDesktopWallpapers()
        {
#if !RODAPE
            pnlWheel.Children.Add(new TextBlock { Text = "Wallpaper per desktop", Style = TryFindResource("SettingGroupHeader") as Style });
            if (!EnvironmentHelper.IsAppRunningAsShell)
            {
                pnlWheel.Children.Add(new TextBlock
                {
                    Text = "Beside Explorer, Windows keeps a picture for each desktop: right-click a desktop in Task View and choose its background there. Roda cannot set it and give it back in a way Windows documents.",
                    TextWrapping = TextWrapping.Wrap, MaxWidth = 460, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(5, 4, 5, 8), Opacity = 0.8,
                });
                return;
            }

            DesktopService service = DesktopService.Start();
            var desktopRow = new StackPanel { Orientation = Orientation.Horizontal };
            desktopRow.Children.Add(new TextBlock { Text = "Desktop:" });
            var desktops = new ComboBox { IsEditable = false, MinWidth = 160 };
            desktopRow.Children.Add(desktops);
            pnlWheel.Children.Add(desktopRow);

            var kindRow = new StackPanel { Orientation = Orientation.Horizontal };
            kindRow.Children.Add(new TextBlock { Text = "Wallpaper:" });
            var kinds = new ComboBox { IsEditable = false };
            (string Name, string Kind)[] list =
            {
                ("The main wallpaper", null), ("A picture", DesktopWallpaper.Picture), ("Solid colour", DesktopWallpaper.Colour),
                ("Roda's wheel", DesktopWallpaper.Wheel), ("Slideshow", DesktopWallpaper.Slideshow),
            };
            foreach (var (name, kind) in list) kinds.Items.Add(new ComboBoxItem { Content = name, Tag = kind });
            kindRow.Children.Add(kinds);
            var choose = new Button { Height = 24, Padding = new Thickness(10, 0, 10, 0), Visibility = Visibility.Collapsed };
            kindRow.Children.Add(choose);
            pnlWheel.Children.Add(kindRow);

            var note = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 460, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(5, 4, 5, 2), Opacity = 0.8 };
            pnlWheel.Children.Add(note);
            pnlWheel.Children.Add(new TextBlock
            {
                Text = "A desktop with a wallpaper of its own shows it on all screens. It follows the desktop on the main screen.",
                TextWrapping = TextWrapping.Wrap, MaxWidth = 460, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(5, 0, 5, 8), Opacity = 0.8,
            });

            bool filling = false;   // while the rows follow the settings, showing a choice must not set it
            DesktopInfo selected() => (desktops.SelectedItem as ComboBoxItem)?.Tag as DesktopInfo;

            void fillDesktops()
            {
                Guid? keep = selected()?.Id ?? service.Current?.Id;
                filling = true;
                desktops.Items.Clear();
                foreach (DesktopInfo d in service.Desktops)
                {
                    var item = new ComboBoxItem { Content = d.DisplayName, Tag = d };
                    desktops.Items.Add(item);
                    if (d.Id == keep) desktops.SelectedItem = item;
                }
                if (desktops.SelectedItem == null && desktops.Items.Count > 0) desktops.SelectedIndex = 0;
                filling = false;
            }

            void show()
            {
                DesktopInfo d = selected();
                kinds.IsEnabled = d != null;
                DesktopWallpaper own = d == null ? null : _settings.WallpaperOfDesktop(d.Id);
                filling = true;
                kinds.SelectedItem = kinds.Items.Cast<ComboBoxItem>().First(i => (string)i.Tag == own?.Kind);
                filling = false;
                choose.Visibility = own?.Kind is DesktopWallpaper.Picture or DesktopWallpaper.Colour ? Visibility.Visible : Visibility.Collapsed;
                choose.Content = own?.Kind == DesktopWallpaper.Colour ? "Choose colour..." : "Choose picture...";
                note.Text = own?.Kind switch
                {
                    DesktopWallpaper.Picture => own.Value,
                    DesktopWallpaper.Colour => own.Value,
                    DesktopWallpaper.Wheel => "The wheel's picture for the theme and the time of day.",
                    DesktopWallpaper.Slideshow => "The folder and the timing of the Slideshow above. It begins again each time this desktop is shown.",
                    _ => d == null ? "Windows has no virtual desktops here." : "This desktop shows the main wallpaper.",
                };
            }

            // false when the choice was cancelled: the rows go back to what was kept
            bool set(string kind)
            {
                DesktopInfo d = selected();
                if (d == null) return false;
                DesktopWallpaper own = _settings.WallpaperOfDesktop(d.Id);
                DesktopWallpaper choice = null;
                if (kind == DesktopWallpaper.Picture)
                {
                    using var dialog = new System.Windows.Forms.OpenFileDialog { Filter = GetImageFilter() };
                    if (dialog.SafeShowDialog() != System.Windows.Forms.DialogResult.OK) return false;
                    choice = new DesktopWallpaper(kind, dialog.FileName);
                }
                else if (kind == DesktopWallpaper.Colour)
                {
                    Color was = own?.Kind == DesktopWallpaper.Colour && ColorConverter.ConvertFromString(own.Value) is Color c ? c : WindowsWallpaper.Colour();
                    using var picker = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(was.R, was.G, was.B) };
                    if (picker.ShowDialog() != System.Windows.Forms.DialogResult.OK) return false;
                    choice = new DesktopWallpaper(kind, $"#{picker.Color.R:X2}{picker.Color.G:X2}{picker.Color.B:X2}");
                }
                else if (kind != null)
                {
                    choice = new DesktopWallpaper(kind);
                }
                _settings.DesktopWallpapers = DesktopWallpaperChoices.With(_settings.DesktopWallpapers, d.Id, choice);
                return true;
            }

            desktops.DropDownOpened += (s, e) => fillDesktops();
            desktops.SelectionChanged += (s, e) => { if (!filling) show(); };
            kinds.SelectionChanged += (s, e) =>
            {
                if (filling || kinds.SelectedItem is not ComboBoxItem item) return;
                set((string)item.Tag);
                show();
            };
            choose.Click += (s, e) =>
            {
                set(_settings.WallpaperOfDesktop(selected()?.Id)?.Kind);
                show();
            };

            fillDesktops();
            show();
#endif
        }
    }
}
