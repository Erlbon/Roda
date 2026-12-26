#if !RODAPE
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.Common.Localization;
using Roda.Services;

namespace Roda
{
    /// <summary>
    /// Roda addition (11 Dec 2026, mockup A): the General page's "Mouse cursors": one's own and Roda's four sets as
    /// pictures. The mouse shows a set while it rests on its picture; a click takes it (RodaCursorService).
    /// </summary>
    internal sealed class CursorPicker : StackPanel
    {
        private readonly Roda.Common.Settings _settings;
        private readonly WrapPanel _boxes = new WrapPanel { Margin = new Thickness(2, 0, 0, 0) };

        public CursorPicker(Roda.Common.Settings settings)
        {
            _settings = settings;
            var header = new TextBlock { Text = "Mouse cursors" };
            header.SetResourceReference(StyleProperty, "SettingGroupHeader");
            Children.Add(header);
            Children.Add(_boxes);
            var hint = new TextBlock { Text = "Rest the mouse on a set to try it. A click uses it in every program." };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "SettingsMutedText");
            Children.Add(hint);
        }

        /// <summary>Follows the settings (the set, and the theme, which says light or dark) until the window closes.</summary>
        public void Attach(Window window)
        {
            PropertyChangedEventHandler changed = (s, e) =>
            {
                if (e.PropertyName == nameof(Roda.Common.Settings.CursorSet) || e.PropertyName == nameof(Roda.Common.Settings.Theme))
                    Dispatcher.BeginInvoke(new Action(Refresh));   // after the theme service has done its part
            };
            _settings.PropertyChanged += changed;
            window.Closed += (s, e) => _settings.PropertyChanged -= changed;
            Refresh();
        }

        public void Refresh()
        {
            bool dark = TryFindResource("EnableDarkMode") as bool? != false;
            CursorSet current = CursorSets.Find(_settings.CursorSet);
            bool focused = _boxes.IsKeyboardFocusWithin;
            _boxes.Children.Clear();

            (string scheme, string arrow) = RodaCursorService.Own(_settings);
            _boxes.Children.Add(Box(null, current == null, new[] { arrow }, "Your own", scheme, null));
            foreach (CursorSet set in CursorSets.All)
            {
                string File(string name) => CursorSets.FileFor(set, dark, name, RodaCursorService.Folder);
                _boxes.Children.Add(Box(set.Key, set == current, new[] { File("Arrow"), File("AppStarting"), File("Hand") },
                    set.ArrowName, set.ColourName, File("AppStarting")));
            }
            if (focused) _boxes.Children.OfType<Button>().FirstOrDefault(b => (string)b.Tag == current?.Key)?.Focus();
        }

        private Button Box(string key, bool on, IEnumerable<string> pictures, string name, string detail, string cursor)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) };
            foreach (string file in pictures)
                row.Children.Add(new Image { Source = Picture(file), Width = 32, Height = 32, Stretch = System.Windows.Media.Stretch.Uniform });
            var content = new StackPanel();
            content.Children.Add(row);
            foreach (string text in new[] { name, detail })
                content.Children.Add(new TextBlock { Text = text, MinWidth = 0, Margin = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Center });

            var box = new Button { Content = content, Tag = key, Width = 112, Margin = new Thickness(3), Padding = on ? new Thickness(1, 6, 1, 6) : new Thickness(2, 7, 2, 7) };
            AutomationProperties.SetName(box, name);
            AutomationProperties.SetHelpText(box, detail);
            if (on)
            {
                box.BorderThickness = new Thickness(2);
                box.SetResourceReference(Control.BorderBrushProperty, "SettingsTabSelectedMarker");
                AutomationProperties.SetItemStatus(box, AutoTranslate.Text("Selected"));
            }
            box.Cursor = LoadCursor(cursor) ?? Cursors.Arrow;
            box.Click += (s, e) => _settings.CursorSet = key;
            return box;
        }

        private static Cursor LoadCursor(string file)
        {
            try { return file != null && File.Exists(file) ? new Cursor(file, true) : null; }
            catch (Exception e)
            {
                ShellLogger.Warning($"Cursors: {file} could not be shown: {e.Message}");
                return null;
            }
        }

        private static BitmapSource Picture(string file)
        {
            if (string.IsNullOrEmpty(file)) return null;
            IntPtr cursor = LoadImage(IntPtr.Zero, file, IMAGE_CURSOR, 32, 32, LR_LOADFROMFILE);
            if (cursor == IntPtr.Zero) return null;
            try
            {
                BitmapSource picture = Imaging.CreateBitmapSourceFromHIcon(cursor, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                picture.Freeze();
                return picture;
            }
            catch (Exception e)
            {
                ShellLogger.Warning($"Cursors: {file} could not be drawn: {e.Message}");
                return null;
            }
            finally
            {
                DestroyCursor(cursor);
            }
        }

        private const uint IMAGE_CURSOR = 2;
        private const uint LR_LOADFROMFILE = 0x10;

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadImage(IntPtr instance, string name, uint type, int width, int height, uint flags);

        [DllImport("user32.dll")]
        private static extern bool DestroyCursor(IntPtr cursor);
    }
}
#endif
