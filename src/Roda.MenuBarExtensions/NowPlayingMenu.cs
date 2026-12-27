// Roda addition (new file, 25 Dec 2026, 1927A). Licensed under the Apache License 2.0.
// The Now Playing item: a note sign and the title of what plays or is paused on the screen the item is on, and hidden
// otherwise. On the status panel's rail it is the sign alone. A click opens the flyout with the player's buttons and its
// name (NowPlayingFlyout). The media room's own bar shows its players itself (FeatureBar). The desktop build only.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.MenuBarExtensions
{
    public sealed class NowPlayingMenu : UserControl, IBarTitle
    {
        private const double WidestTitle = 200;

        private readonly MenuItem _item = new MenuItem();
        private readonly TextBlock _title = new TextBlock { MaxWidth = WidestTitle, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly NowPlayingFlyout _flyout = new NowPlayingFlyout();
        private string _appId;
        private bool _titleOnHover;
        private bool _hasRoom = true;

        public NowPlayingMenu()
        {
            Visibility = Visibility.Collapsed;
            var sign = new Path { Data = Geometry.Parse(StatusIcons.NowPlaying), StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round, Width = 24, Height = 24, Stretch = Stretch.None };
            sign.SetResourceReference(Shape.StrokeProperty, "RodaIconInk");
            var header = new StackPanel { Orientation = Orientation.Horizontal };
            header.Children.Add(new Viewbox { Width = 22, Height = 22, Child = sign });
            header.Children.Add(_title);
            _item.Header = new Border { Child = header, Padding = new Thickness(8, 0, 8, 0) };
            _item.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "RodaMenuItemContainerStyle");
            _item.Items.Add(_flyout);
            // the title, here and in the tooltip, is never translated; the flyout's own words are
            AutoTranslate.SetKeep(_item, true);
            AutoTranslate.SetKeep(_flyout, false);
            PanelColumn.Follow(_item);
            _item.SubmenuClosed += (s, e) => { if (e.OriginalSource == _item) ShowPlayer(); };
            _flyout.Pressed += NowPlayingReader.Send;

            var menu = new Menu { Items = { _item } };
            menu.SetResourceReference(StyleProperty, "RodaMenuBarMainContainerStyle");
            Content = menu;

            Loaded += (s, e) =>
            {
                StatusColumn.Changed += OnColumnChanged;
                NowPlayingReader.Follow(this, true);
                ShowPlayer();
            };
            Unloaded += (s, e) =>
            {
                StatusColumn.Changed -= OnColumnChanged;
                NowPlayingReader.Follow(this, false);
            };
        }

        public event Action TitleChanged;

        public double PassingWidth => _title.Visibility == Visibility.Visible ? TitleWidth : 0;

        public double TitleWidth
        {
            get
            {
                if (Visibility != Visibility.Visible || _titleOnHover) return 0;
                Visibility now = _title.Visibility;
                _title.Visibility = Visibility.Visible;   // a collapsed one has no size
                _title.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                double width = _title.DesiredSize.Width;
                _title.Visibility = now;
                return width;
            }
        }

        public bool HasRoom
        {
            set
            {
                _hasRoom = value;
                ShowTitle();
            }
        }

        private void ShowTitle() => _title.Visibility = _titleOnHover || !_hasRoom ? Visibility.Collapsed : Visibility.Visible;

        // the rail may be on another screen now
        private void OnColumnChanged() => Dispatcher.BeginInvoke(new Action(ShowPlayer));

        internal void ShowPlayer()
        {
            if (Window.GetWindow(this) is not Window window) return;   // taken off the bar since this was asked for
            string screen = System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(window).Handle).DeviceName;
            Show(NowPlaying.On(NowPlayingReader.Players, screen, _appId, stay: _item.IsSubmenuOpen),
                titleOnHover: Settings.Instance.NowPlayingTitleOnHover || ReferenceEquals(window, PanelColumn.Rail));
        }

        internal void Show(NowPlaying player, bool titleOnHover)
        {
            Visibility = player == null ? Visibility.Collapsed : Visibility.Visible;
            if (player == null) { _item.IsSubmenuOpen = false; return; }
            _appId = player.Media.AppId;
            _titleOnHover = titleOnHover;
            bool changed = _title.Text != player.Title;
            _title.Text = player.Title;
            _title.FlowDirection = NowPlayingFlyout.DirectionOf(player.Title);
            ShowTitle();
            if (changed) TitleChanged?.Invoke();
            _item.ToolTip = player.Text;
            AutomationProperties.SetName(_item, string.Format(AutoTranslate.Text("Now playing: {0}"), player.Text));
            _flyout.Show(player);
        }
    }

    /// <summary>Reads the players for every Now Playing item on the bars and the rail, as long as there is one.</summary>
    internal static class NowPlayingReader
    {
        private static readonly HashSet<NowPlayingMenu> _items = new HashSet<NowPlayingMenu>();
        private static readonly object _looking = new object();
        private static MediaSessions _sessions;
        private static Timer _windows;

        public static IReadOnlyList<NowPlaying> Players { get; private set; } = Array.Empty<NowPlaying>();

        public static void Send(string appId, MediaCommand what) => _sessions?.Send(appId, what);

        public static void Follow(NowPlayingMenu item, bool on)
        {
            if (on) _items.Add(item); else _items.Remove(item);
            if (_items.Count > 0 && _sessions == null)
            {
                MediaSessions sessions = _sessions = new MediaSessions();
                var ui = item.Dispatcher;
                void Look() => Read(sessions, ui);
                sessions.Changed += _ => Look();
                _windows = new Timer(_ => Look(), null, 1000, 1000);   // the media controls say nothing when a window opens, closes or changes screen
            }
            else if (_items.Count == 0 && _sessions != null)
            {
                _windows.Dispose();
                _sessions.Dispose();
                _sessions = null;
            }
        }

        private static void Read(MediaSessions sessions, System.Windows.Threading.Dispatcher dispatcher)
        {
            if (!Monitor.TryEnter(_looking)) return;
            try
            {
                List<NowPlaying> now = NowPlaying.Find(sessions.Snapshot);
                if (now.SequenceEqual(Players)) return;
                Players = now;
                dispatcher.BeginInvoke(new Action(() => { foreach (NowPlayingMenu item in _items) item.ShowPlayer(); }));
            }
            catch (Exception ex) { ShellLogger.Warning("Now playing: " + ex.Message); }   // on a timer's thread it would end Roda
            finally { Monitor.Exit(_looking); }
        }
    }
}
