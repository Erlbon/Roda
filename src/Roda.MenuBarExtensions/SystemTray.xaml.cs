using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections.Specialized;
using System.ComponentModel;
using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common;
using ManagedShell.Common.Helpers;
using ManagedShell.Interop;
using Roda.ActionCentre;
using ManagedShell.WindowsTray;
using System.Collections.ObjectModel;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    public partial class SystemTray : IPassingWidth
    {
        private bool _isLoaded;
        private readonly NotificationArea _notificationArea;
        private readonly Settings _settings;

        internal IMenuBar Host;
        private IMenuBar _watchedHost;

        public ObservableCollection<NotifyIcon> PromotedIcons { get; private set; }

        /// <summary>One above the other, for the status panel's rail (12 Dec 2026); side by side in the menu bar.</summary>
        private readonly bool _vertical;

        /// <summary>True for the status panel's rail, where only the icons chosen for it show (3707A).</summary>
        internal bool IsRail => _vertical;

        /// <summary>Every icon shown, no fold: the rail always (Erlend, 13 Dec 2026: "remove the fold and show every
        /// icon"; the rail has the height), the menu bar when the setting says so.</summary>
        private bool AlwaysExpanded => _vertical || _settings.SysTrayAlwaysExpanded;

        public SystemTray(IMenuBar host, NotificationArea notificationArea, Settings settings, bool vertical = false)
        {
            PromotedIcons = new ObservableCollection<NotifyIcon>();
            _vertical = vertical;
            _notificationArea = notificationArea;
            _settings = settings;

            InitializeComponent();
            if (vertical) StackVertically();

            DataContext = _notificationArea;
            Host = host;

            ((INotifyCollectionChanged)PinnedItems.Items).CollectionChanged += PinnedItems_CollectionChanged;
            ((INotifyCollectionChanged)UnpinnedItems.Items).CollectionChanged += UnpinnedItems_CollectionChanged;
            // 12 Dec 2026: a tray made when the icons are already there (the menu bar's when it is made again) got
            // their list before it listened: the fold and the gap are set once now
            PinnedItems_CollectionChanged(null, null);
            SetToggleVisibility();

            if (AlwaysExpanded)
            {
                PromotedItems.Visibility = Visibility.Collapsed;
                UnpinnedItems.Visibility = Visibility.Visible;
            }

            if (_settings.EnableSysTray && _notificationArea.Handle == IntPtr.Zero)
            {
                _notificationArea.Initialize();
                TrayText.AllowUntitledBalloons(_notificationArea);
            }
        }

        /// <summary>The rail's program icons (3062, 14 Dec 2026): two side by side in a space that scrolls, in place of the
        /// menu bar's row.</summary>
        private RailIconSpace _space;

        private void StackVertically()
        {
            Height = double.NaN;
            Margin = new Thickness(0);
            _space = new RailIconSpace(_notificationArea, (Style)FindResource("RailChevron"), this);
            _space.ItemsChanged += HideRailColumnWhenEmpty;
            ContextMenu = _space.Menu;   // the panel gives the same menu to the whole rail
            Content = _space;
        }

        /// <summary>3063: on the rail, the point a program's menu opens from is the rail's left edge, level with the icon,
        /// so a menu laid out from that point (on its left, or turned there by Windows at the screen's edge) leaves the
        /// rail free. A program that reads the pointer itself still opens its menu at the pointer.</summary>
        internal uint MouseParam(FrameworkElement icon, bool fromKeyboard = false)
        {
            if (fromKeyboard && !_vertical && icon != null)   // the Apps key: the pointer is wherever it was left, so the icon's lower left corner
            {
                try
                {
                    Point corner = icon.PointToScreen(new Point(0, icon.ActualHeight));
                    return (uint)((((int)corner.Y & 0xFFFF) << 16) | ((int)corner.X & 0xFFFF));
                }
                catch (InvalidOperationException) { return MouseHelper.GetCursorPositionParam(); }
            }
            if (!_vertical || ActionCentreHost.Instance == null || icon == null) return MouseHelper.GetCursorPositionParam();
            try
            {
                System.Drawing.Rectangle rail = ActionCentreHost.Instance.RailBounds;
                int x = Roda.Common.StatusColumn.OnLeft ? rail.Right + 1 : rail.Left - 1;
                int y = (int)icon.PointToScreen(new Point(0, 0)).Y;
                return (uint)(((y & 0xFFFF) << 16) | (x & 0xFFFF));
            }
            catch (InvalidOperationException)
            {
                return MouseHelper.GetCursorPositionParam();   // not on the screen any more
            }
        }

        /// <summary>What balloons take just now: their text beside an icon, and an unpinned icon shown for one. Gone in a
        /// few seconds, so the menu bar leaves it out when it asks what it has room for.</summary>
        public double PassingWidth => PromotedItems.DesiredSize.Width + BalloonsIn(PinnedItems)
                                      + (UnpinnedItems.Visibility == Visibility.Visible ? BalloonsIn(UnpinnedItems) : 0);

        private static double BalloonsIn(ItemsControl list) => Enumerable.Range(0, list.Items.Count)
            .Select(i => list.ItemContainerGenerator.ContainerFromIndex(i))
            .Sum(c => c != null && VisualTreeHelper.GetChildrenCount(c) > 0 && VisualTreeHelper.GetChild(c, 0) is SystemTrayIcon icon
                      && icon.Visibility == Visibility.Visible ? icon.BalloonWidth : 0);

        public void SetTrayHostSizeData()
        {
            if (Host != null)
            {
                // set current menu bar to return placement for ABM_GETTASKBARPOS message
                _notificationArea.SetTrayHostSizeData(GetTrayHostSizeData());
            }
        }

        // one tray tells the notification area where its host is: the main screen's menu bar (each screen's bar has a tray),
        // or the rail, which holds the only tray there is while it has it, on whichever screen
        private void UpdateTrayHostSizeData()
        {
            if (_vertical || Host?.GetIsPrimaryDisplay() == true)
            {
                SetTrayHostSizeData();
            }
        }

        private void Host_PositionChanged(object sender, EventArgs e) => UpdateTrayHostSizeData();

        private void PinnedItems_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            // Roda change (12 Dec 2026, 1761): Windows' doubles of Roda's own items are hidden, so they do not count
            // the rail shows every icon as one column, with no gap between pinned and the rest
            if (!_vertical && PinnedItems.Items.OfType<NotifyIcon>().Any(i => !TrayDoublesNow.IsDouble(i)))
            {
                PinnedItems.Margin = new Thickness(16, 0, 0, 0);
            }
            else
            {
                PinnedItems.Margin = new Thickness(0, 0, 0, 0);
            }
            HideRailColumnWhenEmpty();
        }

        private void UnpinnedItems_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            SetToggleVisibility();
            HideRailColumnWhenEmpty();
        }

        /// <summary>13 Dec 2026: on the rail, no program icons means no column: its empty slot left a gap.</summary>
        private void HideRailColumnWhenEmpty()
        {
            if (!_vertical) return;
            Visibility = _space.HasItems ? Visibility.Visible : Visibility.Collapsed;
        }

        // 12 Dec 2026, card 2833 (B3): a balloon comes from another program, so what it carries may be missing, and an
        // error here costs that balloon, not an error box for the whole of Roda
        private void NotificationArea_NotificationBalloonShown(object sender, NotificationBalloonEventArgs e)
        {
            try
            {
                PromoteForBalloon(e);
            }
            catch (Exception ex)
            {
                ManagedShell.Common.Logging.ShellLogger.Warning($"SystemTray: a balloon could not be shown: {ex.Message}");
            }
        }

        private void PromoteForBalloon(NotificationBalloonEventArgs e)
        {
            // This is used to promote unpinned icons to show when the tray is collapsed.

            if (_notificationArea == null || e?.Balloon?.NotifyIcon == null)
            {
                return;
            }

            NotifyIcon notifyIcon = e.Balloon.NotifyIcon;
            if (_vertical)
            {
                _space.ShowIcon(notifyIcon);   // 3065A: every icon is on the rail already; scroll it into view
                e.Handled = ListBalloon(e.Balloon);
                return;
            }
            int duration = SystemTrayIcon.GetAdjustedBalloonTimeout(e.Balloon);

            if (Host?.GetIsPrimaryDisplay() == true)
            {
                Host.PeekDuringAutoHide(duration);
            }

            if (_notificationArea.PinnedIcons.Contains(notifyIcon))
            {
                // Do not promote pinned icons (they're already there!)
                return;
            }

            if (PromotedIcons.Contains(notifyIcon))
            {
                // Do not duplicate promoted icons
                return;
            }

            PromotedIcons.Add(notifyIcon);

            DispatcherTimer unpromoteTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(duration + 400) // Keep it around a few ms for the animation to complete
            };
            unpromoteTimer.Tick += (object timerSender, EventArgs timerE) =>
            {
                if (PromotedIcons.Contains(notifyIcon))
                {
                    PromotedIcons.Remove(notifyIcon);
                }
                unpromoteTimer.Stop();
            };
            unpromoteTimer.Start();
        }

        // the icon itself, not its program: two icons of one program each have their own dot
        private static string BalloonKeyOf(NotifyIcon icon) => $"balloon:{icon.HWnd}:{icon.UID}:{icon.GUID}\n";

        /// <summary>3880B (Erlend, 20 Dec 2026): on the rail a balloon is one of the status panel's alerts, as the rail has
        /// no room for it beside the icon. True when it was listed, so the icon does not show it too.</summary>
        internal bool ListBalloon(NotificationBalloon balloon)
        {
            AlertCenter center = ActionCentreHost.Instance?.Center;
            if (center == null) return false;

            NotifyIcon icon = balloon.NotifyIcon;
            string name = ProgramNames.Resolve(icon.HWnd, icon.Path) ?? TrayText.Cut((icon.Title ?? "").Split('\n')[0].Trim(), TrayText.BalloonTitleMax);
            string title = TrayText.Cut(balloon.Title?.Trim(), TrayText.BalloonTitleMax);
            string text = TrayText.Cut(balloon.Info, TrayText.BalloonTextMax);
            Alert alert = center.Post(new Alert
            {
                Key = BalloonKeyOf(icon) + title + "\n" + text,   // the same balloon sent again is one alert
                Source = name,
                Group = name,
                Title = string.IsNullOrWhiteSpace(title) ? name : title,
                Message = text,
                Colour = AlertColour.Blue,
                ActionText = "Open",
                Act = () => SystemTrayIcon.Click(balloon),
            });
            SystemTrayIcon.ListedAs(balloon, alert, center);
            if (!alert.Held && (balloon.Flags & NativeMethods.NIIF.NOSOUND) == 0) SoundHelper.PlayNotificationSound();
            return true;
        }

        /// <summary>A balloon from this icon is waiting in the status panel.</summary>
        internal static bool BalloonWaits(AlertCenter center, NotifyIcon icon)
        {
            string key = BalloonKeyOf(icon);
            return center.Visible.Any(a => a.Key?.StartsWith(key, StringComparison.Ordinal) == true);
        }

        private void btnToggle_Click(object sender, RoutedEventArgs e)
        {
            if (UnpinnedItems.Visibility == Visibility.Visible)
            {
                PromotedItems.Visibility = Visibility.Visible;
                UnpinnedItems.Visibility = Visibility.Collapsed;
            }
            else
            {
                PromotedItems.Visibility = Visibility.Collapsed;
                UnpinnedItems.Visibility = Visibility.Visible;
            }
        }

        private void SetToggleVisibility()
        {
            if (AlwaysExpanded)
            {
                return;
            }

            if (UnpinnedItems.Items.OfType<NotifyIcon>().Any(i => !TrayDoublesNow.IsDouble(i)))
            {
                btnToggle.Visibility = Visibility.Visible;
            }
            else
            {
                btnToggle.Visibility = Visibility.Collapsed;
            }
        }

        private TrayHostSizeData GetTrayHostSizeData()
        {
            MenuBarDimensions dimensions = Host.GetDimensions();

            return new TrayHostSizeData
            {
                edge = (NativeMethods.ABEdge)dimensions.ScreenEdge,
                rc = new NativeMethods.Rect
                {
                    Top = (int)(dimensions.Top * dimensions.DpiScale),
                    Left = (int)(dimensions.Left * dimensions.DpiScale),
                    Bottom = (int)((dimensions.Top + dimensions.Height) * dimensions.DpiScale),
                    Right = (int)((dimensions.Left + dimensions.Width) * dimensions.DpiScale)
                }
            };
        }

        private void Settings_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e == null || string.IsNullOrWhiteSpace(e.PropertyName))
            {
                return;
            }

            if (TrayDoubles.Affects(e.PropertyName))
            {
                PinnedItems_CollectionChanged(null, null);
                SetToggleVisibility();
                return;
            }

            if (e.PropertyName != "SysTrayAlwaysExpanded" || _vertical)
            {
                return;
            }

            if (_settings.SysTrayAlwaysExpanded)
            {
                btnToggle.Visibility = Visibility.Collapsed;
                PromotedItems.Visibility = Visibility.Collapsed;
                UnpinnedItems.Visibility = Visibility.Visible;
            }
            else
            {
                btnToggle.IsChecked = false;
                PromotedItems.Visibility = Visibility.Visible;
                UnpinnedItems.Visibility = Visibility.Collapsed;
                SetToggleVisibility();
            }
        }

        private void RodaSystemTray_Loaded(object sender, RoutedEventArgs e)
        {
            if (_isLoaded)
            {
                return;
            }

            _settings.PropertyChanged += Settings_PropertyChanged;
            _notificationArea.NotificationBalloonShown += NotificationArea_NotificationBalloonShown;

            // kept apart from Host, which StopControl sets to null
            _watchedHost = Host;
            if (_watchedHost != null)
            {
                _watchedHost.PositionChanged += Host_PositionChanged;
            }
            UpdateTrayHostSizeData();

            _isLoaded = true;
        }

        private void RodaSystemTray_Unloaded(object sender, RoutedEventArgs e)
        {
            if (!_isLoaded)
            {
                return;
            }

            _settings.PropertyChanged -= Settings_PropertyChanged;
            _notificationArea.NotificationBalloonShown -= NotificationArea_NotificationBalloonShown;

            if (_watchedHost != null)
            {
                _watchedHost.PositionChanged -= Host_PositionChanged;
                _watchedHost = null;
            }

            _isLoaded = false;
        }
    }
}