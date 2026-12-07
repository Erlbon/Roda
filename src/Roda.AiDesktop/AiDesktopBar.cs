// Roda addition (new file, 7 Dec 2026, 2130B+A, 2132B, 2133B, 2142A, 2143D, 2145A, 2148B, 2149A). Licensed under the
// Apache License 2.0.
// The AI screen's secondary bar: a 22 px bar under the menu bar, on that screen only, always there while the AI
// desktop is on, taking its height from the screen (2142A). Left: the AI desktop's own menu "AI" (2145A). Then one
// icon per session, the client's icon with a coloured state dot, waiting first (2130B+A, 2133B), done ones dim after
// ten minutes (2132B); then a plain icon for each AI window with no session (2149A); at most six, the rest behind "+n".
// Right: the layout button, which opens the three layouts with their pictures (2148B). Nothing of it is on the menu
// bar (Erlend's rule, 7 Dec 2026).

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ManagedShell;
using ManagedShell.AppBar;
using Roda.Ai;
using Roda.Application.Interfaces;
using Roda.Infrastructure.ObjectModel;
using Roda.ScreenGrab;

namespace Roda.AiDesktop
{
    public sealed class AiDesktopBar : RodaAppBarWindow
    {
        public const double BarHeight = 22;   // as shown on card 2142

        private readonly AiDesktopHost _host;
        private readonly StackPanel _icons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        private readonly Button _menuButton;
        private readonly Button _layoutButton;

        public AiDesktopBar(IRodaApplication app, ShellManager shell, IWindowManager windowManager, AppBarScreen screen, AiDesktopHost host)
            : base(app, shell, windowManager, screen, AppBarEdge.Top, AppBarMode.Normal, BarHeight)
        {
            _host = host;
            Title = "Roda AI bar";
            DesiredHeight = BarHeight;
            Height = BarHeight;
            ShowInTaskbar = false;
            ProcessScreenChanges = false;   // the menu bar tells the window manager about screen changes
            SetResourceReference(StyleProperty, "MenuBarWindowStyle");

            var dock = new DockPanel { LastChildFill = true };
            dock.SetResourceReference(Panel.BackgroundProperty, "MenuBarBackground");

            _menuButton = BarButton(new TextBlock { Text = "AI ▾", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            _menuButton.ToolTip = "The AI desktop's menu";
            _menuButton.Click += (s, e) => OpenMenu(_menuButton, AiMenu());
            DockPanel.SetDock(_menuButton, Dock.Left);
            dock.Children.Add(_menuButton);

            _layoutButton = BarButton(LayoutPicture(_host.Layout, 14));
            _layoutButton.ToolTip = "Layout: " + Layouts.Name(_host.Layout);
            _layoutButton.Click += (s, e) => OpenMenu(_layoutButton, LayoutMenu());
            DockPanel.SetDock(_layoutButton, Dock.Right);
            dock.Children.Add(_layoutButton);

            dock.Children.Add(_icons);
            Content = dock;

            _host.IconsChanged += OnIconsChanged;
            Current = this;
            Redraw();
        }

        /// <summary>The open bar (there is one AI screen), for the control channel's tests.</summary>
        public static AiDesktopBar Current { get; private set; }

        private void OnIconsChanged() => Dispatcher.BeginInvoke(new Action(Redraw));

        protected override void CustomClosing()
        {
            if (_windowManager?.IsSettingDisplays == true || AllowClose)
            {
                _host.IconsChanged -= OnIconsChanged;
                if (Current == this) Current = null;
            }
        }

        private ContextMenu _testMenu;

        /// <summary>Opens the AI menu or the layout list as a click would ("close" closes it), for screenshots.</summary>
        public void OpenMenuForTest(string which)
        {
            if (_testMenu != null) _testMenu.IsOpen = false;
            _testMenu = null;
            if (which == "close") return;
            _testMenu = which == "layout" ? LayoutMenu() : AiMenu();
            OpenMenu(which == "layout" ? _layoutButton : _menuButton, _testMenu);
        }

        // ---- drawing ----

        private Button BarButton(object content)
        {
            var b = new Button
            {
                Content = content,
                Padding = new Thickness(8, 0, 8, 0),
                Margin = new Thickness(0),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Focusable = false,
                VerticalAlignment = VerticalAlignment.Stretch,
                Cursor = Cursors.Hand,
            };
            b.SetResourceReference(ForegroundProperty, "MenuHeaderForeground");
            b.Template = FlatTemplate();
            return b;
        }

        private static ControlTemplate _flat;

        /// <summary>A button with no chrome, a soft highlight on hover (the menu bar's own hover colour).</summary>
        private static ControlTemplate FlatTemplate()
        {
            if (_flat != null) return _flat;
            var t = new ControlTemplate(typeof(Button));
            var border = new FrameworkElementFactory(typeof(Border), "bd");
            border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(cp);
            t.VisualTree = border;
            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("MenuItemHoverGradient"), "bd"));
            t.Triggers.Add(hover);
            return _flat = t;
        }

        private static readonly Dictionary<string, Color> ClientColours = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase)
        {
            ["claude-code"] = Color.FromRgb(0xD9, 0x77, 0x57),
            ["claude-app"] = Color.FromRgb(0xD9, 0x77, 0x57),
            ["chatgpt"] = Color.FromRgb(0x10, 0xA3, 0x7F),
            ["codex-cli"] = Color.FromRgb(0x10, 0xA3, 0x7F),
            ["copilot"] = Color.FromRgb(0x2F, 0x6F, 0xDF),
            ["gemini"] = Color.FromRgb(0x42, 0x85, 0xF4),
            ["gemini-cli"] = Color.FromRgb(0x42, 0x85, 0xF4),
            ["lm-studio"] = Color.FromRgb(0x6B, 0x5B, 0xD6),
            ["ollama"] = Color.FromRgb(0x55, 0x5E, 0x6E),
        };

        public static Color StateColour(AiState s) => s switch
        {
            AiState.Waiting => Color.FromRgb(0xF2, 0xB8, 0x4B),
            AiState.Working => Color.FromRgb(0x8A, 0xB4, 0xF8),
            _ => Color.FromRgb(0x7B, 0xC4, 0x7F),
        };

        /// <summary>The client's mark: a rounded square in its colour with its first letter (2130B), and a state dot (2130A).</summary>
        public static FrameworkElement ClientIcon(string client, string name, AiState? state, bool dim)
        {
            var g = new Grid { Width = 20, Height = 20, Opacity = dim ? 0.45 : 1 };
            Color c = client != null && ClientColours.TryGetValue(client, out Color k) ? k : Color.FromRgb(0x7A, 0x86, 0xA0);
            g.Children.Add(new Border
            {
                Width = 16, Height = 16, CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(c),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant(),
                    Foreground = Brushes.White, FontSize = 10, FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                },
            });
            if (state != null)
            {
                var dot = new Ellipse
                {
                    Width = 9, Height = 9, Fill = new SolidColorBrush(StateColour(state.Value)),
                    HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 0, 1),
                };
                dot.SetResourceReference(Shape.StrokeProperty, "MenuBarBackground");
                dot.StrokeThickness = 1;
                g.Children.Add(dot);
            }
            return g;
        }

        /// <summary>A small picture of a layout (2148B), drawn in the bar's text colour.</summary>
        public static FrameworkElement LayoutPicture(AiLayout layout, double size)
        {
            var c = new Canvas { Width = size * 1.5, Height = size, VerticalAlignment = VerticalAlignment.Center };
            void Box(double x, double y, double w, double h)
            {
                var r = new Rectangle { Width = w, Height = h, RadiusX = 1, RadiusY = 1, StrokeThickness = 1 };
                r.SetResourceReference(Shape.StrokeProperty, "MenuHeaderForeground");
                Canvas.SetLeft(r, x);
                Canvas.SetTop(r, y);
                c.Children.Add(r);
            }
            double W = c.Width, H = size;
            switch (layout)
            {
                case AiLayout.Front: Box(0, 0, W, H); break;
                case AiLayout.Grid:
                    Box(0, 0, W / 2 - 1, H / 2 - 1); Box(W / 2 + 1, 0, W / 2 - 1, H / 2 - 1);
                    Box(0, H / 2 + 1, W / 2 - 1, H / 2 - 1); Box(W / 2 + 1, H / 2 + 1, W / 2 - 1, H / 2 - 1);
                    break;
                default:
                    Box(0, 0, W * 0.7, H);
                    Box(W * 0.75, 0, W * 0.25, H / 2 - 1); Box(W * 0.75, H / 2 + 1, W * 0.25, H / 2 - 1);
                    break;
            }
            return c;
        }

        private void Redraw()
        {
            _icons.Children.Clear();
            var (shown, more) = BarIcons.Split(_host.Icons());
            foreach (BarIcon icon in shown)
            {
                string name = AiHub.Profiles.Find(icon.Client)?.Name ?? icon.Label;
                var b = BarButton(ClientIcon(icon.Client, name, icon.State, icon.Dim));
                b.Padding = new Thickness(3, 0, 3, 0);
                b.ToolTip = icon.Label;
                long hwnd = icon.Hwnd;
                b.Click += (s, e) => _host.BringForward(hwnd);   // 1977A: a click brings it forward
                _icons.Children.Add(b);
            }
            if (more > 0)
            {
                var plus = BarButton(new TextBlock { Text = "+" + more, VerticalAlignment = VerticalAlignment.Center });
                plus.ToolTip = "All sessions and AI windows";
                plus.Click += (s, e) => OpenMenu(plus, AiMenu());
                _icons.Children.Add(plus);
            }
            _layoutButton.Content = LayoutPicture(_host.Layout, 14);
            _layoutButton.ToolTip = "Layout: " + Layouts.Name(_host.Layout);
        }

        // ---- menus ----

        private void OpenMenu(UIElement at, ContextMenu menu)
        {
            menu.PlacementTarget = at;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        }

        /// <summary>2145A: the sessions, Send to AI, Layout, the AI settings and the way out.</summary>
        private ContextMenu AiMenu()
        {
            var menu = new ContextMenu();
            List<BarIcon> all = _host.Icons();
            menu.Items.Add(new MenuItem { Header = all.Count == 0 ? "No AI windows or sessions yet" : "Sessions and AI windows", IsEnabled = false });
            foreach (BarIcon icon in all)
            {
                string name = AiHub.Profiles.Find(icon.Client)?.Name ?? icon.Label;
                var item = new MenuItem { Header = icon.Label, Icon = ClientIcon(icon.Client, name, icon.State, icon.Dim) };
                long hwnd = icon.Hwnd;
                item.IsEnabled = hwnd != 0;
                item.Click += (s, e) => _host.BringForward(hwnd);
                menu.Items.Add(item);
            }
            menu.Items.Add(new Separator());
            var send = new MenuItem { Header = "Send to AI", IsEnabled = AiDesktopHost.CanSend };
            send.Items.Add(SendItem("Crop an area", GrabKind.Crop));
            send.Items.Add(SendItem("Window in front", GrabKind.Window));
            send.Items.Add(SendItem("Whole screen", GrabKind.Screen));
            menu.Items.Add(send);
            var layout = new MenuItem { Header = "Layout" };
            foreach (object line in LayoutLines()) layout.Items.Add(line);
            menu.Items.Add(layout);
            menu.Items.Add(new Separator());
            var settings = new MenuItem { Header = "AI settings...", IsEnabled = _host.OpenAiSettings != null };
            settings.Click += (s, e) => _host.OpenAiSettings?.Invoke();
            menu.Items.Add(settings);
            var stop = new MenuItem { Header = "Stop using this screen for AI" };
            stop.Click += (s, e) => _host.StopAiScreen();
            menu.Items.Add(stop);
            return menu;
        }

        private static MenuItem SendItem(string header, GrabKind kind)
        {
            var item = new MenuItem { Header = header };
            item.Click += (s, e) => AiDesktopHost.Send(kind);
            return item;
        }

        private ContextMenu LayoutMenu()
        {
            var menu = new ContextMenu();
            foreach (object line in LayoutLines()) menu.Items.Add(line);
            return menu;
        }

        /// <summary>2148B: the three layouts with their pictures, the one in use ticked; then the strip's side (2147C).</summary>
        private IEnumerable<object> LayoutLines()
        {
            foreach (AiLayout l in new[] { AiLayout.Front, AiLayout.Grid, AiLayout.LargeStrip })
            {
                var item = new MenuItem { Header = Layouts.Name(l), IsCheckable = true, IsChecked = _host.Layout == l, Icon = LayoutPicture(l, 12) };
                AiLayout chosen = l;
                item.Click += (s, e) => _host.SetLayout(chosen);
                yield return item;
            }
            yield return new Separator();
            foreach (var (side, words) in new[] { (StripSide.Auto, "Strip by the screen's shape"), (StripSide.Side, "Strip at the side"), (StripSide.Bottom, "Strip at the bottom") })
            {
                var item = new MenuItem { Header = words, IsCheckable = true, IsChecked = _host.Side == side, IsEnabled = _host.Layout == AiLayout.LargeStrip };
                StripSide chosen = side;
                item.Click += (s, e) => _host.SetSide(chosen);
                yield return item;
            }
        }
    }
}
