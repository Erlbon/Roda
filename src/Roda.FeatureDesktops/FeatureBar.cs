// Roda addition (new file, 7 Dec 2026, 2152B and Erlend's ruling of 7 Dec: "a secondary top bar", "one drop-down menu
// per feature desktop"). Licensed under the Apache License 2.0.
// The feature desktop's own bar: 24 px under the menu bar on the feature desktop's screen, a shade darker. Left: the
// desktop's menu ("Media ▾"), what is playing, and each running program with its icon and name (the one in front lit).
// Right: the three layout buttons and the "Hide Roda's bars here" tick. Drawn as in
// C:\Temp\Claude\roda-media-desktop\second-bar.html, which Erlend approved on 7 Dec ("build it like the drawing").

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using ManagedShell.AppBar;

namespace Roda.FeatureDesktops
{
    /// <summary>One running program on the bar.</summary>
    public sealed class BarProgram
    {
        public IntPtr Window { get; set; }
        public string Name { get; set; }
        public ImageSource Icon { get; set; }
        public bool Front { get; set; }

        /// <summary>Not running (a web page that is not open): drawn faint; a click opens it.</summary>
        public bool Dim { get; set; }

        /// <summary>When set, a click does this instead of <see cref="FeatureBar.ProgramPicked"/>.</summary>
        public Action Click { get; set; }

        /// <summary>When set, the hover box's lines come from here instead of <see cref="FeatureBar.HoverLines"/>.</summary>
        public Func<string[]> Hover { get; set; }
    }

    public sealed class FeatureBar : AppBarWindow
    {
        public const double BarHeightDip = 24;

        private readonly TextBlock _playing = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        private readonly TextBlock _note = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
        private readonly StackPanel _programs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        private readonly Dictionary<FeatureLayout, ToggleButton> _layoutButtons = new Dictionary<FeatureLayout, ToggleButton>();
        private readonly CheckBox _hideBars;
        private readonly Button _menuButton;

        public FeatureDesktop Desktop { get; }

        /// <summary>A layout button was clicked.</summary>
        public event Action<FeatureBar, FeatureLayout> LayoutPicked;

        /// <summary>The "Hide Roda's bars here" tick changed.</summary>
        public event Action<FeatureBar, bool> HideBarsChanged;

        /// <summary>A program on the bar was clicked: bring it to the large place.</summary>
        public event Action<FeatureBar, IntPtr> ProgramPicked;

        /// <summary>Called when the desktop's menu opens, to fill it.</summary>
        public event Action<FeatureBar, ContextMenu> MenuOpening;

        /// <summary>2279A: Back and Reload for the page in front (Web page desktops only).</summary>
        public event Action<FeatureBar> BackPicked;
        public event Action<FeatureBar> ReloadPicked;

        private readonly StackPanel _webButtons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), Visibility = Visibility.Collapsed };

        public void ShowWebButtons(bool show) => _webButtons.Visibility = show ? Visibility.Visible : Visibility.Collapsed;

        public FeatureBar(AppBarManager appBarManager, ExplorerHelper explorerHelper, FullScreenHelper fullScreenHelper,
            AppBarScreen screen, FeatureDesktop desktop)
            : base(appBarManager, explorerHelper, fullScreenHelper, screen, AppBarEdge.Top, AppBarMode.Normal, BarHeightDip)
        {
            Desktop = desktop;
            ShowActivated = false;
            ProcessScreenChanges = false;   // the host rebuilds the bars when the screens change
            Title = "Roda " + FeatureKinds.DisplayName(desktop.Kind) + " bar";

            // a shade darker than the menu bar: the bar's own colour with a dark veil, and the thin line under it
            var back = new Border { BorderThickness = new Thickness(0, 0, 0, 1) };
            back.SetResourceReference(Border.BackgroundProperty, "RodaBarBack");
            back.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            var veil = new Border { Background = new SolidColorBrush(Color.FromArgb(0x30, 0, 0, 0)) };
            back.Child = veil;

            var dock = new DockPanel { LastChildFill = true, Margin = new Thickness(6, 0, 6, 0) };
            veil.Child = dock;

            // right side first (DockPanel): layout buttons and the tick
            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(right, Dock.Right);
            foreach (var (layout, glyph, tip) in new[]
            {
                (FeatureLayout.Front, "▭", "The one in front fills it"),
                (FeatureLayout.Grid, "⊞", "Grid"),
                (FeatureLayout.LargeWithStrip, "◧", "One large with a strip"),
            })
            {
                var b = new ToggleButton { Content = glyph, ToolTip = tip, Width = 20, Height = 18, Margin = new Thickness(1, 0, 1, 0), Padding = new Thickness(0), Focusable = false };
                StyleFlat(b);
                FeatureLayout captured = layout;
                b.Click += (s, e) => LayoutPicked?.Invoke(this, captured);
                _layoutButtons[layout] = b;
                right.Children.Add(b);
            }
            _hideBars = new CheckBox { Content = "Hide Roda's bars here", Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Focusable = false };
            _hideBars.SetResourceReference(ForegroundProperty, "RodaBarText");
            _hideBars.Click += (s, e) => HideBarsChanged?.Invoke(this, _hideBars.IsChecked == true);
            right.Children.Add(_hideBars);
            dock.Children.Add(right);

            // left: the desktop's menu, what is playing, the programs
            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _menuButton = new Button
            {
                Content = "▣ " + FeatureKinds.DisplayName(desktop.Kind) + " ▾",
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(4, 0, 4, 0),
                Margin = new Thickness(0, 0, 8, 0),
                Focusable = false,
            };
            StyleFlat(_menuButton);
            _menuButton.Click += (s, e) => OpenMenu();
            left.Children.Add(_menuButton);
            foreach (var (glyph, tip, goesBack) in new[] { ("←", "Back (Alt+Left)", true), ("⟳", "Reload (F5)", false) })
            {
                var b = new Button { Content = glyph, ToolTip = tip, Width = 22, Height = 18, Padding = new Thickness(0), Margin = new Thickness(0, 0, 2, 0), Focusable = false };
                StyleFlat(b);
                bool isBack = goesBack;
                b.Click += (s, e) => { if (isBack) BackPicked?.Invoke(this); else ReloadPicked?.Invoke(this); };
                _webButtons.Children.Add(b);
            }
            left.Children.Add(_webButtons);
            _playing.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            _playing.Opacity = 0.7;
            left.Children.Add(_playing);
            left.Children.Add(_programs);
            _note.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            _note.Opacity = 0.7;
            left.Children.Add(_note);
            dock.Children.Add(left);

            FontSize = 12;
            Content = back;
            ShowLayout(desktop.Layout, desktop.HideBars);
            SetPlaying(null, false);
        }

        private static readonly Brush Lit = Frozen(Color.FromArgb(0x40, 0x6f, 0xb3, 0xff));
        private static readonly Brush Hover = Frozen(Color.FromArgb(0x26, 0xff, 0xff, 0xff));

        private static Brush Frozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        /// <summary>A flat button as in the drawing: no Windows chrome, a faint light on hover, the lit blue when
        /// checked (the layout in use).</summary>
        private static ControlTemplate FlatTemplate(Type type)
        {
            var bd = new FrameworkElementFactory(typeof(Border), "bd");
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            var t = new ControlTemplate(type) { VisualTree = bd };
            t.Triggers.Add(new Trigger { Property = IsMouseOverProperty, Value = true, Setters = { new Setter(Border.BackgroundProperty, Hover, "bd") } });
            if (typeof(ToggleButton).IsAssignableFrom(type))
                t.Triggers.Add(new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true, Setters = { new Setter(Border.BackgroundProperty, Lit, "bd") } });
            return t;
        }

        private static void StyleFlat(Control c)
        {
            c.Template = FlatTemplate(c.GetType());
            c.Background = Brushes.Transparent;
            c.BorderThickness = new Thickness(0);
            c.SetResourceReference(ForegroundProperty, "RodaBarText");
            c.VerticalAlignment = VerticalAlignment.Center;
        }

        private void OpenMenu()
        {
            var menu = new ContextMenu { PlacementTarget = _menuButton, Placement = PlacementMode.Bottom };
            MenuOpening?.Invoke(this, menu);
            if (menu.Items.Count > 0) menu.IsOpen = true;
        }

        /// <summary>Lights the layout in use and sets the tick.</summary>
        public void ShowLayout(FeatureLayout layout, bool hideBars)
        {
            foreach (var pair in _layoutButtons) pair.Value.IsChecked = pair.Key == layout;
            _hideBars.IsChecked = hideBars;
        }

        /// <summary>What is playing (1989A), from Windows' media controls; null hides it.</summary>
        public void SetPlaying(string title, bool playing)
        {
            _playing.Text = string.IsNullOrEmpty(title) ? "" : (playing ? "▶ " : "⏸ ") + title;
            _playing.Visibility = string.IsNullOrEmpty(title) ? Visibility.Collapsed : Visibility.Visible;
        }

        /// <summary>A dim line after the programs, such as a game Steam is updating (2247B); null hides it.</summary>
        public void SetNote(string text)
        {
            _note.Text = text ?? "";
            _note.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        }

        /// <summary>2190B: the lines under a program's name in its hover box (memory and processor, then where it is
        /// and its state), asked for each second while the box is shown.</summary>
        public Func<IntPtr, string[]> HoverLines { get; set; }

        private string _shown;

        /// <summary>The running programs (2152B: running ones only), the one in front lit. Left as they are when
        /// nothing changed, so an open hover box stays open.</summary>
        public void SetPrograms(IReadOnlyList<BarProgram> programs)
        {
            string key = string.Join("|", programs.Select(p => p.Window.ToInt64() + ":" + p.Name + ":" + p.Front + ":" + p.Dim + ":" + (p.Icon?.GetHashCode() ?? 0)));
            if (key == _shown) return;
            _shown = key;
            _programs.Children.Clear();
            foreach (BarProgram p in programs)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                if (p.Icon != null) row.Children.Add(new Image { Source = p.Icon, Width = 16, Height = 16, Margin = new Thickness(0, 0, 5, 0) });
                row.Children.Add(new TextBlock { Text = p.Name, VerticalAlignment = VerticalAlignment.Center });
                var b = new Button { Content = row, Padding = new Thickness(4, 1, 8, 1), Margin = new Thickness(0, 0, 4, 0), Focusable = false, ToolTip = HoverBox(p) };
                ToolTipService.SetShowDuration(b, int.MaxValue);
                StyleFlat(b);
                if (p.Front)
                {
                    b.Background = new SolidColorBrush(Color.FromArgb(0x40, 0x6f, 0xb3, 0xff));
                    b.BorderBrush = new SolidColorBrush(Color.FromRgb(0x6f, 0xb3, 0xff));
                    b.BorderThickness = new Thickness(0, 0, 0, 2);
                }
                if (p.Dim) b.Opacity = 0.5;
                IntPtr hwnd = p.Window;
                Action click = p.Click;
                b.Click += (s, e) => { if (click != null) click(); else ProgramPicked?.Invoke(this, hwnd); };
                _programs.Children.Add(b);
            }
        }

        /// <summary>The hover box of a program: its name, then the lines from <see cref="HoverLines"/>, read again each
        /// second while the box is open and not at all while it is closed.</summary>
        private ToolTip HoverBox(BarProgram p)
        {
            var name = new TextBlock { Text = p.Name, FontWeight = FontWeights.SemiBold };
            var figures = new TextBlock();
            var state = new TextBlock { Opacity = 0.75 };
            var tip = new ToolTip { Content = new StackPanel { Children = { name, figures, state } } };
            if (HoverLines == null && p.Hover == null) return tip;
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            IntPtr hwnd = p.Window;
            Func<string[]> own = p.Hover;
            void Fill()
            {
                string[] lines = (own != null ? own() : HoverLines(hwnd)) ?? Array.Empty<string>();
                figures.Text = lines.Length > 0 ? lines[0] : "";
                state.Text = lines.Length > 1 ? lines[1] : "";
                state.Visibility = string.IsNullOrEmpty(state.Text) ? Visibility.Collapsed : Visibility.Visible;
            }
            timer.Tick += (s, e) => Fill();
            tip.Opened += (s, e) => { Fill(); timer.Start(); };
            tip.Closed += (s, e) => timer.Stop();
            return tip;
        }

        public void CloseBar()
        {
            AllowClose = true;
            Close();
        }

        // the host rebuilds the bars on screen changes; a DPI change only needs the bar's own size redone
        protected override void SetScreenProperties(ScreenSetupReason reason)
        {
            if (reason == ScreenSetupReason.DpiChange) UpdatePosition();
        }
    }
}
