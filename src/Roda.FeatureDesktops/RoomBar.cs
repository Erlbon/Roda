// Roda addition (new file, 7 Dec 2026, 2152B and the owner's ruling of 7 Dec: "a secondary top bar", "one drop-down menu
// per feature desktop"). Licensed under the Apache License 2.0.
// The feature desktop's own bar: 30 px (22 until 11 Dec 2026, the owner: "Hard to click") under the menu bar on the feature desktop's screen, a shade darker. Left: the
// desktop's menu ("Media ▾"), what is playing, and each running program with its icon and name (the one in front lit);
// the AI kind shows one icon per session and AI window instead (2149A). Right: one layout button showing the layout in
// use, which opens the list of the three with their pictures (the AI desktop's 2148B, for every kind: 2299A; the
// "Hide Roda's bars here" tick moved into the desktop's menu, and the bar is 22 px, as on card 2142). First drawn as in
// second-bar.html (the roda-media-desktop scratch folder, outside the repo), which the owner approved on 7 Dec ("build it like the drawing").
// Since 27 Dec 2026 (4386A) this is what the bar holds: FeatureBar docks it on a room's screen, RoomWindow has it as its
// title bar.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using Roda.Common.Localization;

namespace Roda.FeatureDesktops
{
    /// <summary>One running program on the bar.</summary>
    public sealed class BarProgram
    {
        public IntPtr Window { get; set; }

        /// <summary>Shown as it is: a word of Roda's own ("Store") is translated by the one who gives it.</summary>
        public string Name { get; set; }
        public ImageSource Icon { get; set; }
        public bool Front { get; set; }

        /// <summary>Not running (a web page that is not open): drawn faint; a click opens it.</summary>
        public bool Dim { get; set; }

        /// <summary>When set, a click does this instead of <see cref="RoomBar.ProgramPicked"/>.</summary>
        public Action Click { get; set; }

        /// <summary>When set, the hover box's lines come from here instead of <see cref="RoomBar.HoverLines"/>.</summary>
        public Func<string[]> Hover { get; set; }

        /// <summary>When set, drawn instead of the icon and the name (the AI kind's client mark with its state dot,
        /// 2149A); the name is still the hover box's title. Its Tag says what it shows, so the bar knows a change.</summary>
        public FrameworkElement Picture { get; set; }
    }

    /// <summary>One limit on the quota strip: its short name ("5 h", "Week") and the percent used, or null for none.</summary>
    public sealed class BarQuotaWindow
    {
        public string Name { get; set; }
        public double? Percent { get; set; }
        public string Text { get; set; }
    }

    /// <summary>What the Code room's quota strip shows (2751A, answer A of 12 Dec 2026): the windows, how old the
    /// numbers are, and the hover box's lines. <see cref="Unknown"/> set = a dim "Quota unknown" and no windows.</summary>
    public sealed class BarQuota
    {
        public bool Unknown { get; set; }
        public bool Dim { get; set; }

        /// <summary>The quota file it was read from ("claude-code-cli", "agy-gemini", "agy-claude"); the New job form picks its note by it.</summary>
        public string Source { get; set; } = "claude-code-cli";

        /// <summary>The block's name on the strip; null for Claude's own block, which has none (3006A).</summary>
        public string Title { get; set; }

        /// <summary>agy's quotas that have a reading, drawn after this one (3006A).</summary>
        public IReadOnlyList<BarQuota> More { get; set; } = Array.Empty<BarQuota>();

        public IReadOnlyList<BarQuotaWindow> Windows { get; set; } = Array.Empty<BarQuotaWindow>();

        /// <summary>"read 3 h ago", shown to the right of the two rows of a stale reading; null for a fresh one.</summary>
        public string AgeNote { get; set; }

        public IReadOnlyList<string> Lines { get; set; } = Array.Empty<string>();

        /// <summary>What is drawn, so the bar can tell that nothing changed and leave the strip alone.</summary>
        public string Key => (Unknown ? "u" : "k") + "|" + Dim + "|" + Title + "|" + AgeNote + "|"
            + string.Join(";", Windows.Select(w => w.Name + "=" + w.Text + "/" + w.Percent)) + "|" + string.Join("\n", Lines)
            + string.Concat(More.Select(m => "‖" + m.Key));
    }

    public sealed class RoomBar : ContentControl
    {
        public const double HeightDip = 30;

        /// <summary>The quota strip (right side, before the layout button); shown only when a kind sets it.</summary>
        private readonly QuotaStrip _quota = new QuotaStrip();

        /// <summary>The Code room's Jobs button (2754B, left of the quota strip); hidden until the host sets a queue.</summary>
#if !RODAPE   // the AI kind (Roda.Ai) is not in RodaPE
        private readonly JobsButton _jobs = new JobsButton { Visibility = Visibility.Collapsed };
#endif

        private readonly ContentControl _roomTray = new ContentControl { Focusable = false, VerticalAlignment = VerticalAlignment.Center };

        /// <summary>3700A: the program icons that belong to this room (set by the host; none when nothing makes them).</summary>
        public FrameworkElement RoomTray { set => _roomTray.Content = value; }

        private readonly TextBlock _playingTitle = new TextBlock { MaxWidth = 320, TextTrimming = TextTrimming.CharacterEllipsis, Opacity = 0.7 };
        private readonly Button _playing = new Button { Height = 26, Padding = new Thickness(6, 0, 6, 0), Margin = new Thickness(0, 0, 4, 0), Focusable = false, Visibility = Visibility.Collapsed };
        private readonly Popup _player = new Popup { Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true };
        private readonly Roda.Common.NowPlayingFlyout _playerFlyout = new Roda.Common.NowPlayingFlyout();
        private string _playingApp;
        private readonly TextBlock _note = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
        private readonly StackPanel _programs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        private readonly Button _layoutButton;
        private readonly Button _menuButton;

        public FeatureDesktop Desktop { get; }

        /// <summary>Called when the layout button's list opens, to fill it (2299A).</summary>
        public event Action<RoomBar, ContextMenu> LayoutMenuOpening;

        /// <summary>A program on the bar was clicked: bring it to the large place.</summary>
        public event Action<RoomBar, IntPtr> ProgramPicked;

        /// <summary>1927A: a button of the player's flyout was pressed: the player's app id and what it is to do.</summary>
        public event Action<string, Roda.Common.MediaCommand> PlayerPressed { add => _playerFlyout.Pressed += value; remove => _playerFlyout.Pressed -= value; }

        /// <summary>The room's name was clicked: show its launcher page (rooms that have one).</summary>
        public event Action<RoomBar> LauncherPicked;

#if !RODAPE
        /// <summary>4343B: the Media room's button that folds the deck away and back.</summary>
        public event Action<RoomBar> DeckPressed;

        /// <summary>4432B: the Code room's button for Spoke-Compitum, after the room's menu; hidden until the host shows it.</summary>
        public event Action<RoomBar> CompitumPicked;
        private readonly Button _compitum = new Button { Width = 28, Height = 26, Padding = new Thickness(0), Margin = new Thickness(0, 0, 6, 0), Focusable = false, ToolTip = "Compitum", Visibility = Visibility.Collapsed };

        /// <param name="icon">Compitum's own icon; null hides the button (Compitum is not on the PC).</param>
        public void ShowCompitum(ImageSource icon, bool front)
        {
            _compitum.Visibility = icon == null ? Visibility.Collapsed : Visibility.Visible;
            _compitum.Tag = front ? "sel" : null;
            if ((_compitum.Content as Image)?.Source != icon) _compitum.Content = new Image { Source = icon, Width = 16, Height = 16 };
        }

        public void ShowDeckButton()
        {
            var deck = new Button { Content = "Deck", Height = 26, Padding = new Thickness(8, 0, 8, 0), Focusable = false, ToolTip = "Fold the tape and CD deck away or back" };
            StyleFlat(deck);
            deck.Click += (s, e) => DeckPressed?.Invoke(this);
            DockPanel.SetDock(deck, Dock.Right);
            var dock = (DockPanel)_layoutButton.Parent;
            dock.Children.Insert(dock.Children.IndexOf(_layoutButton) + 1, deck);
        }
#endif

        /// <summary>A window on the bar is to be closed: its X, a middle click, or Close on its right-click menu.</summary>
        public event Action<RoomBar, IntPtr> ClosePicked;

        /// <summary>4311A: "Draw its place again" on a program's right-click menu, with the program's name.</summary>
        public event Action<RoomBar, IntPtr, string> DrawAgainPicked;

        /// <summary>Whether that line shows for a window, asked each time the menu opens.</summary>
        public Func<IntPtr, bool> CanDrawAgain { get; set; }

        /// <summary>Called when the desktop's menu opens, to fill it.</summary>
        public event Action<RoomBar, ContextMenu> MenuOpening;

        /// <summary>2279A: Back and Reload for the page in front (Web page desktops only).</summary>
        public event Action<RoomBar> BackPicked;
        public event Action<RoomBar> ReloadPicked;

        private readonly StackPanel _webButtons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), Visibility = Visibility.Collapsed };

        public void ShowWebButtons(bool show) => _webButtons.Visibility = show ? Visibility.Visible : Visibility.Collapsed;

        /// <param name="windowButtons">4386A: what a window has at the right end of its title bar; null on a docked bar.</param>
        public RoomBar(FeatureDesktop desktop, UIElement windowButtons = null)
        {
            Desktop = desktop;
            Focusable = false;
            Height = HeightDip;
            HorizontalContentAlignment = HorizontalAlignment.Stretch;
            VerticalContentAlignment = VerticalAlignment.Stretch;

            // a shade darker than the menu bar: the bar's own colour with a dark veil, and the thin double line under it (2881A)
            var back = new Border { BorderThickness = new Thickness(0, 0, 0, 1) };
            back.SetResourceReference(Border.BackgroundProperty, "RodaBarBack");
            back.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            var veil = new Border { Background = new SolidColorBrush(Color.FromArgb(0x30, 0, 0, 0)), BorderThickness = new Thickness(0, 0, 0, 1), Margin = new Thickness(0, 0, 0, 1) };
            veil.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            back.Child = veil;

            var dock = new DockPanel { LastChildFill = true, Margin = new Thickness(6, 0, 6, 0) };
            veil.Child = dock;

            // right side first (DockPanel): a window's own buttons, then the layout button (2299A)
            if (windowButtons != null)
            {
                DockPanel.SetDock(windowButtons, Dock.Right);
                dock.Children.Add(windowButtons);
            }
            _layoutButton = new Button { Height = 26, Padding = new Thickness(6, 0, 6, 0), Focusable = false };
            StyleFlat(_layoutButton);
            _layoutButton.Click += (s, e) => OpenLayoutMenu();
            DockPanel.SetDock(_layoutButton, Dock.Right);
            dock.Children.Add(_layoutButton);

            // 3700A: the program icons of this room, left of the layout button
            DockPanel.SetDock(_roomTray, Dock.Right);
            dock.Children.Add(_roomTray);

            // the quota strip, left of the room's icons (hidden until the Code room's host sets it)
            DockPanel.SetDock(_quota, Dock.Right);
            dock.Children.Add(_quota);

            // the Jobs button, left of the quota strip
#if !RODAPE
            DockPanel.SetDock(_jobs, Dock.Right);
            dock.Children.Add(_jobs);
            _jobs.Opening += () => JobsOpening?.Invoke(this);
            _jobs.JobAction = (id, allow) => JobPicked?.Invoke(this, id, allow);
#endif

            // left: the desktop's menu, what is playing, the programs
            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            // a room with a launcher page: its name shows the page, and the old menu is "Settings ▾"
            bool hasLauncher = FeatureWallpaper.HasList(desktop.Kind);
            var roomName = new TextBlock { Text = FeatureKinds.DisplayName(desktop.Kind) };
            if (hasLauncher)
            {
                var name = new Button
                {
                    Content = Named(roomName),
                    ToolTip = "Show the launcher",
                    FontWeight = FontWeights.SemiBold,
                    Height = 26,
                    Padding = new Thickness(6, 0, 6, 0),
                    Margin = new Thickness(0, 0, 2, 0),
                    Focusable = false,
                };
                StyleFlat(name);
                Roda.Common.Localization.AccessibleNames.Say(name, null, roomName);
                name.Click += (s, e) => LauncherPicked?.Invoke(this);
                left.Children.Add(name);
            }
            _menuButton = new Button
            {
                Content = hasLauncher ? "Settings ▾" : Named(roomName, " ▾"),
                FontWeight = hasLauncher ? FontWeights.Normal : FontWeights.SemiBold,
                Height = 26,
                Padding = new Thickness(6, 0, 6, 0),
                Margin = new Thickness(0, 0, 8, 0),
                Focusable = false,
            };
            StyleFlat(_menuButton);
            if (!hasLauncher) Roda.Common.Localization.AccessibleNames.Say(_menuButton, null, roomName);
            _menuButton.Click += (s, e) => OpenMenu();
            left.Children.Add(_menuButton);
#if !RODAPE
            StyleFlat(_compitum);
            Roda.Common.Localization.AccessibleNames.Say(_compitum, "Compitum");
            _compitum.Click += (s, e) => CompitumPicked?.Invoke(this);
            left.Children.Add(_compitum);
#endif
            foreach (var (glyph, tip, goesBack) in new[] { ("←", "Back (Alt+Left)", true), ("⟳", "Reload (F5)", false) })
            {
                var b = new Button { Content = glyph, ToolTip = tip, Width = 28, Height = 26, Padding = new Thickness(0), Margin = new Thickness(0, 0, 2, 0), Focusable = false };
                StyleFlat(b);
                bool isBack = goesBack;
                b.Click += (s, e) => { if (isBack) BackPicked?.Invoke(this); else ReloadPicked?.Invoke(this); };
                _webButtons.Children.Add(b);
            }
            left.Children.Add(_webButtons);
            _playingTitle.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            StyleFlat(_playing);
            _playing.Content = _playingTitle;
            Roda.Common.Localization.AutoTranslate.SetKeep(_playing, true);
            _playing.Click += (s, e) => Roda.Common.MenuKeyboard.Toggle(_player);
            left.Children.Add(_playing);
            var box = new Roda.Common.DecoBorder { Width = 300, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(0, 0, 6, 6), RuleEdge = Dock.Top, Child = _playerFlyout };
            box.SetResourceReference(Border.BackgroundProperty, "RodaBarPanel");
            box.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            box.SetResourceReference(Roda.Common.DecoBorder.RuleProperty, "RodaBarLine");
            _player.Child = box;
            _player.PlacementTarget = _playing;
            Roda.Common.MenuKeyboard.Follow(_player);
            left.Children.Add(_player);   // in the tree, so the bar's colours reach it
            left.Children.Add(_programs);
            _note.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            _note.Opacity = 0.7;
            left.Children.Add(_note);
            dock.Children.Add(left);

            StyleFlat(_more);
            _more.Click += (s, e) => OpenMore();
            left.Children.Insert(left.Children.IndexOf(_programs) + 1, _more);
            // a narrow bar shortens the longest names; the tabs that do not fit without one either are behind "+n", the one in front last
            _fitTabs = () =>
            {
                double taken = dock.Children.Cast<UIElement>().Where(x => x != left).Concat(left.Children.Cast<UIElement>().Where(x => x != _programs && x != _more)).Sum(x => x.DesiredSize.Width);
                foreach (TextBlock name in _names) name.MaxWidth = NameWidth;
                foreach (FrameworkElement tab in _programs.Children) tab.Visibility = Visibility.Visible;
                _more.Visibility = Visibility.Collapsed;
                MeasureTabs();
                List<double> widths = _names.Select(n => n.DesiredSize.Width).ToList();
                double most = LongestName(widths, widths.Sum() - (_programs.DesiredSize.Width - (dock.ActualWidth - taken)));
                foreach (TextBlock name in _names) name.MaxWidth = Math.Min(NameWidth, most);
                int hidden = 0;
                foreach (FrameworkElement tab in _programs.Children.Cast<FrameworkElement>().Reverse().OrderBy(x => ((BarProgram)x.Tag).Front))
                {
                    MeasureTabs();
                    _more.Measure(Any);
                    if (_programs.DesiredSize.Width + _more.DesiredSize.Width <= dock.ActualWidth - taken + 0.5) break;
                    tab.Visibility = Visibility.Collapsed;
                    _more.Visibility = Visibility.Visible;
                    _more.Content = $"+{++hidden}";
                }
            };
            dock.SizeChanged += (s, e) => _fitTabs();

            // the rest of the bar is what a window is dragged by
            foreach (UIElement part in dock.Children) WindowChrome.SetIsHitTestVisibleInChrome(part, true);

            FontSize = Roda.Common.RodaFonts.NoteSize;
            Content = back;
            ShowLayout(desktop.Layout, desktop.HideBars);
        }

        internal static Brush Frozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        /// <summary>The room's name between its marks. A text of its own: in one with the marks it would not be translated.</summary>
        private static StackPanel Named(TextBlock roomName, string after = "") => new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { new TextBlock { Text = "▣ " }, roomName, new TextBlock { Text = after } },
        };

        internal static void StyleFlat(Button c)
        {
            c.SetResourceReference(StyleProperty, "RodaSegment");
            c.VerticalAlignment = VerticalAlignment.Center;
        }

        private ContextMenu _openMenu;

        /// <summary>Opens the desktop's menu under its button (also for the "+n" of the AI kind's icons).</summary>
        public void OpenMenu()
        {
            var menu = new ContextMenu { PlacementTarget = _menuButton, Placement = PlacementMode.Bottom };
            MenuOpening?.Invoke(this, menu);
            bool picked = false;
            menu.AddHandler(MenuItem.ClickEvent, new RoutedEventHandler((s, e) => picked = e.OriginalSource is not MenuItem { IsCheckable: true }));
            Open(menu, () => !picked);   // a pick may start a program, whose window is to come to the front; a tick does not
        }

        private void OpenMore()
        {
            var menu = new ContextMenu { PlacementTarget = _more, Placement = PlacementMode.Bottom };
            foreach (FrameworkElement tab in _programs.Children)
            {
                if (tab.IsVisible) continue;
                var p = (BarProgram)tab.Tag;
                var item = new MenuItem { Header = p.Name, Icon = p.Icon == null ? null : new Image { Source = p.Icon, Width = 16, Height = 16 } };
                AutoTranslate.SetKeep(item, true);
                item.Click += (s, e) => Pick(p);
                menu.Items.Add(item);
            }
            Open(menu, () => false);
        }

        private void OpenLayoutMenu()
        {
            var menu = new ContextMenu { PlacementTarget = _layoutButton, Placement = PlacementMode.Bottom };
            LayoutMenuOpening?.Invoke(this, menu);
            Open(menu, () => true);
        }

        /// <summary>A menu of the bar is closed, and no pick of it wants the keyboard.</summary>
        public event Action MenuLeft;

        private void Open(ContextMenu menu, Func<bool> left)
        {
            if (menu.Items.Count == 0) return;
            // not while the press that closed it is down: a change of window calls the click off
            menu.Closed += (s, e) => Dispatcher.BeginInvoke(new Action(() => { if (left() && Mouse.LeftButton == MouseButtonState.Released) MenuLeft?.Invoke(); }), DispatcherPriority.Background);
            Roda.Common.MenuKeyboard.Open(menu);
            _openMenu = menu;
        }

        /// <summary>Opens the desktop's menu or the layout list as a click would ("close" closes it), for the control
        /// channel's screenshots.</summary>
        public void OpenMenuForTest(string which)
        {
            if (_openMenu != null) _openMenu.IsOpen = false;
            _openMenu = null;
            if (which == "layout") OpenLayoutMenu();
            else if (which != "close") OpenMenu();
        }

        /// <summary>Shows the layout in use on the layout button. The hide tick is in the desktop's menu now (2299A).</summary>
        public void ShowLayout(FeatureLayout layout, bool hideBars)
        {
            _layoutButton.Content = LayoutPicture(layout, 14);
            _layoutButton.ToolTip = "Layout: " + Layouts.Name(layout);
        }

        /// <summary>A small picture of a layout (2148B), drawn in the bar's text colour.</summary>
        public static FrameworkElement LayoutPicture(FeatureLayout layout, double size)
        {
            var c = new Canvas { Width = size * 1.5, Height = size, VerticalAlignment = VerticalAlignment.Center };
            void Box(double x, double y, double w, double h)
            {
                var r = new System.Windows.Shapes.Rectangle { Width = w, Height = h, RadiusX = 1, RadiusY = 1, StrokeThickness = 1 };
                r.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "RodaBarText");
                Canvas.SetLeft(r, x);
                Canvas.SetTop(r, y);
                c.Children.Add(r);
            }
            double W = c.Width, H = size;
            switch (layout)
            {
                case FeatureLayout.Front: Box(0, 0, W, H); break;
                case FeatureLayout.Grid:
                    Box(0, 0, W / 2 - 1, H / 2 - 1); Box(W / 2 + 1, 0, W / 2 - 1, H / 2 - 1);
                    Box(0, H / 2 + 1, W / 2 - 1, H / 2 - 1); Box(W / 2 + 1, H / 2 + 1, W / 2 - 1, H / 2 - 1);
                    break;
                case FeatureLayout.ByHand: Box(0, 0, W * 0.6, H * 0.6); Box(W * 0.35, H * 0.4, W * 0.65, H * 0.6); break;
                default:
                    Box(0, 0, W * 0.7, H);
                    Box(W * 0.75, 0, W * 0.25, H / 2 - 1); Box(W * 0.75, H / 2 + 1, W * 0.25, H / 2 - 1);
                    break;
            }
            return c;
        }

        /// <summary>What is playing on this bar's screen (1989A), from Windows' media controls; a click opens the player's
        /// buttons (1927A). Hidden while nothing is.</summary>
        /// <param name="screen">The bar's screen; null when the players given are the room's own.</param>
        public void SetPlaying(IEnumerable<Roda.Common.NowPlaying> players, string screen)
        {
            Roda.Common.NowPlaying now = Roda.Common.NowPlaying.On(players, screen, _playingApp, stay: _player.IsOpen);
            _playing.Visibility = now == null ? Visibility.Collapsed : Visibility.Visible;
            if (now == null) { _player.IsOpen = false; return; }
            _playingApp = now.Media.AppId;
            string sign = now.Media.Playing ? "▶" : "⏸";
            _playingTitle.Text = Roda.Common.Settings.Instance.NowPlayingTitleOnHover ? sign : sign + " " + now.Text;
            _playing.ToolTip = now.Text;
            _playerFlyout.Show(now);
        }

        /// <summary>The Code room's quota strip (2751A, <see cref="QuotaStrip"/>); null hides it.</summary>
        public void SetQuota(BarQuota q)
        {
            _quota.Show(q);
#if !RODAPE
            _jobs.QuotaNotes = q == null ? new Dictionary<string, string>()
                : new[] { q }.Concat(q.More).Where(b => !b.Unknown).ToDictionary(b => b.Source, b => string.Join("  ·  ", b.Windows.Select(w => w.Name + " " + w.Text)));
#endif
        }

        /// <summary>The Code room's Jobs button (2754B, <see cref="JobsButton"/>): the queue to show; null hides the button.</summary>
#if !RODAPE
        public void SetJobs(Roda.Ai.JobQueueSnapshot s) => _jobs.Show(s);

        /// <summary>True while the Jobs list is open.</summary>
        public bool JobsListOpen => _jobs.IsListOpen;

        /// <summary>The Jobs list is about to open: the host reads the queue again.</summary>
        public event Action<RoomBar> JobsOpening;

        /// <summary>Allow (true) or Cancel (false) pressed for a job id in the Jobs list.</summary>
        public event Action<RoomBar, string, bool> JobPicked;

        /// <summary>Set by the host: queues the job the Jobs list's New job form describes; answers with an error or null.</summary>
        public Action<Roda.Ai.NewJob, Action<string>> JobCreate { get => _jobs.JobCreate; set => _jobs.JobCreate = value; }
        public Func<Roda.Ai.JobEntry, string> JobContinue { get => _jobs.JobContinue; set => _jobs.JobContinue = value; }
        public Func<bool> CanContinueJob { get => _jobs.CanContinue; set => _jobs.CanContinue = value; }

        /// <summary>Set by the host: Run again for a lost or failed job (2984C).</summary>
        public Action<string> JobRerun { get => _jobs.JobRerun; set => _jobs.JobRerun = value; }

        /// <summary>Set by the host: registers (true) or removes (false) the dispatcher's scheduled task (2986C); returns an error or null.</summary>
        public Func<bool, System.Threading.Tasks.Task<string>> DispatcherChange { get => _jobs.DispatcherChange; set => _jobs.DispatcherChange = value; }

        /// <summary>Set by the host: installs PowerShell 7, which the jobs run in; false when it was not installed.</summary>
        public Func<System.Threading.Tasks.Task<bool>> InstallPowerShell { get => _jobs.InstallPowerShell; set => _jobs.InstallPowerShell = value; }
#endif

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
            string key = string.Join("|", programs.Select(p => p.Window.ToInt64() + ":" + p.Name + ":" + p.Front + ":" + p.Dim + ":" + (p.Icon?.GetHashCode() ?? 0) + ":" + (p.Picture?.Tag ?? "")));
            if (key == _shown) return;
            _shown = key;
            _programs.Children.Clear();
            _names.Clear();
            foreach (BarProgram p in programs)
            {
                object content;
                if (p.Picture != null) content = p.Picture;
                else
                {
                    var row = new StackPanel { Orientation = Orientation.Horizontal };
                    if (p.Icon != null) row.Children.Add(new Image { Source = p.Icon, Width = 16, Height = 16, Margin = new Thickness(0, 0, 5, 0) });
                    var name = new TextBlock { Text = p.Name, VerticalAlignment = VerticalAlignment.Center, MaxWidth = NameWidth, TextTrimming = TextTrimming.CharacterEllipsis };
                    AutoTranslate.SetKeep(name, true);
                    _names.Add(name);
                    row.Children.Add(name);
                    content = row;
                }
                var b = new Button { Content = content, Height = TabHeight, Padding = p.Picture != null ? new Thickness(5, 0, 5, 0) : new Thickness(8, 0, 8, 0), Focusable = false, ToolTip = HoverBox(p) };
                ToolTipService.SetShowDuration(b, int.MaxValue);
                Roda.Common.Localization.AccessibleNames.Say(b, p.Name);
                StyleFlat(b);
                // the tab: the program, and its X (the owner, 11 Dec 2026: "a way to close windows from the 2nd top bar")
                var parts = new StackPanel { Orientation = Orientation.Horizontal };
                var tab = new Border { Child = parts, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, BorderThickness = new Thickness(0, 0, 0, 2), BorderBrush = Brushes.Transparent, Background = Brushes.Transparent };
                parts.Children.Add(b);
                if (p.Front) b.Tag = "sel";
                if (p.Dim) b.Opacity = 0.5;
                tab.Tag = p;
                b.Click += (s, e) => Pick(p);
                if (p.Window != IntPtr.Zero) AddClose(tab, parts, p.Window, p.Name, p.Picture == null);
                _programs.Children.Add(tab);
            }
            Dispatcher.BeginInvoke(_fitTabs, DispatcherPriority.Loaded);   // once the bar's other parts are measured
        }

        private void Pick(BarProgram p)
        {
            if (p.Click != null) p.Click();
            else ProgramPicked?.Invoke(this, p.Window);
        }

        private const double NameWidth = 220;
        private readonly List<TextBlock> _names = new List<TextBlock>();
        private readonly Button _more = new Button { Height = TabHeight, Padding = new Thickness(6, 0, 6, 0), Focusable = false, ToolTip = "More programs", Visibility = Visibility.Collapsed };
        private readonly Action _fitTabs;
        private static readonly Size Any = new Size(double.PositiveInfinity, double.PositiveInfinity);

        /// <summary>The tabs' width as their names are now: WPF itself would tell what a name stands in of its new width only later.</summary>
        private void MeasureTabs()
        {
            foreach (TextBlock name in _names)
                for (UIElement x = name; x != null && x != _programs; x = VisualTreeHelper.GetParent(x) as UIElement) x.InvalidateMeasure();
            _programs.InvalidateMeasure();
            _programs.Measure(Any);
        }

        /// <summary>The width no name may pass for all of them to fit in <paramref name="room"/>: the short ones stay whole.</summary>
        internal static double LongestName(IReadOnlyList<double> widths, double room)
        {
            if (widths.Sum() <= room) return double.PositiveInfinity;
            int left = widths.Count;
            foreach (double w in widths.OrderBy(w => w))
            {
                if (w * left > room) return Math.Max(0, room / left);
                room -= w;
                left--;
            }
            return double.PositiveInfinity;
        }

        private const double TabHeight = 25, CloseWidth = 30;   // with the tab's 2 px line and the bar's own line: the 30 px

        /// <summary>The ways to close a window from its tab. The X is as high as the tab. The
        /// Code desktop's small marks get no X (one window may hold several sessions, and a slip would end them all):
        /// there it is the right-click menu or a middle click.</summary>
        private void AddClose(Border tab, StackPanel parts, IntPtr hwnd, string name, bool x)
        {
            if (x)
            {
                var close = new Button { Content = Roda.Common.ButtonLook.Cross(11, 2), Width = CloseWidth, Height = TabHeight, Focusable = false, ToolTip = "Close window" };
                close.SetResourceReference(StyleProperty, "RodaIconButton");
                System.Windows.Automation.AutomationProperties.SetName(close, "Close window");
                close.Click += (s, e) => ClosePicked?.Invoke(this, hwnd);
                parts.Children.Add(close);
            }
            var item = new MenuItem { Header = "Close window" };
            item.Click += (s, e) => ClosePicked?.Invoke(this, hwnd);
            var draw = new MenuItem { Header = "Draw its place again" };
            draw.Click += (s, e) => DrawAgainPicked?.Invoke(this, hwnd, name);
            tab.ContextMenu = new ContextMenu { Items = { draw, item } };
            tab.ContextMenuOpening += (s, e) => draw.Visibility = CanDrawAgain(hwnd) ? Visibility.Visible : Visibility.Collapsed;
            tab.MouseUp += (s, e) =>
            {
                if (e.ChangedButton != System.Windows.Input.MouseButton.Middle) return;
                e.Handled = true;
                ClosePicked?.Invoke(this, hwnd);
            };
        }

        /// <summary>The hover box of a program: its name, then the lines from <see cref="HoverLines"/>, read again each
        /// second while the box is open and not at all while it is closed.</summary>
        private ToolTip HoverBox(BarProgram p)
        {
            var name = new TextBlock { Text = p.Name, FontWeight = FontWeights.SemiBold };
            AutoTranslate.SetKeep(name, true);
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
    }
}
