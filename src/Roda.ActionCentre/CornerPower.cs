// Roda addition (15 Dec 2026, 3123B). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Roda.Common;

namespace Roda.ActionCentre
{
    /// <summary>
    /// 3123B (15 Dec 2026): Power stays in the screen's lower-right corner, open or closed, while the rail slides left
    /// under it: a window of its own, as <see cref="CornerClock"/> is. A click gives a popup with Sleep, Sign out, Restart and
    /// Shut down (the commands "Sleep", "LogOff", "Restart" and "ShutDown"), so all four stay reachable while the panel
    /// is folded. The open panel's bottom line shows the same four, the word under the icon (3122D); Lock is Win+L and the Roda menu's This PC box.
    /// </summary>
    internal sealed class CornerPower : Window
    {
        private readonly IntPtr _hwnd;
        private readonly Button _button;
        private readonly Action<string> _run;
        private System.Drawing.Rectangle _screen;
        private double _scale = 1;

        public CornerPower(Window owner, Action<string> run)
        {
            _run = run;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            AllowsTransparency = true;
            Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/Roda.ActionCentre;component/EdgePanelStyles.xaml", UriKind.Relative) });
            SetResourceReference(BackgroundProperty, "RodaSurfaceBack");
            Title = "Roda power";
            SetResourceReference(FontFamilyProperty, "GlobalFontFamily");
            _button = new Button
            {
                ToolTip = "Sleep, sign out, restart or shut down",
                Height = 46,
                Margin = new Thickness(0, 0, 0, 2),
                Content = new StackPanel
                {
                    Children =
                    {
                        new Viewbox { Width = 18, Height = 18, Child = IconSets.Icon(IconSets.ShutDown) },
                        // Never shown: it gives the icon the same place as on the open panel's bottom line, where a word sits under each icon.
                        new TextBlock { Text = "Shut down", FontSize = 12, Margin = new Thickness(0, 2, 0, 0), Visibility = Visibility.Hidden }
                    }
                }
            };
            _button.SetResourceReference(StyleProperty, "StripButton");
            System.Windows.Automation.AutomationProperties.SetName(_button, "Power");
            _button.Click += (s, e) => ShowMenu();
            Content = _button;
            new System.Windows.Interop.WindowInteropHelper(this).Owner = new System.Windows.Interop.WindowInteropHelper(owner).Handle;
            _hwnd = Native.MakeNoActivate(this);
        }

        /// <summary>Puts the button at the lower-right corner of <paramref name="screen"/> (device pixels), as wide as the rail.</summary>
        public void PlaceOn(System.Drawing.Rectangle screen, double scale)
        {
            _screen = screen;
            _scale = scale > 0 ? scale : 1;
            if (!IsVisible) Show();
            int width = (int)Math.Round(StatusColumn.RailWidth * _scale);
            int height = (int)Math.Round(48 * _scale);
            Native.PlaceTopmost(_hwnd, _screen.Right - width, _screen.Bottom - height, width, height);
        }

        private void ShowMenu()
        {
            Native.TakeFocus(_hwnd);   // or a click outside would not close the menu
            var menu = new ContextMenu { PlacementTarget = _button, Placement = PlacementMode.Left };
            foreach ((string tag, string words) in new[] { ("Sleep", "Sleep"), ("LogOff", "Sign out"), ("Restart", "Restart"), ("ShutDown", "Shut down") })
            {
                var item = new MenuItem { Header = words };
                string command = tag;
                item.Click += (s, e) => _run(command);
                menu.Items.Add(item);
            }
            menu.IsOpen = true;
        }
    }
}
