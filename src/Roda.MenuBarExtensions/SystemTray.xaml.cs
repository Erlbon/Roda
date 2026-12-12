using System;
using System.Linq;
using System.Windows;
using System.Collections.Specialized;
using System.ComponentModel;
using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common;
using ManagedShell.Interop;
using ManagedShell.WindowsTray;
using System.Collections.ObjectModel;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    public partial class SystemTray
    {
        private bool _isLoaded;
        private readonly NotificationArea _notificationArea;
        private readonly Settings _settings;

        internal IMenuBar Host;

        public ObservableCollection<NotifyIcon> PromotedIcons { get; private set; }

        public SystemTray(IMenuBar host, NotificationArea notificationArea, Settings settings)
        {
            PromotedIcons = new ObservableCollection<NotifyIcon>();

            InitializeComponent();
            
            _notificationArea = notificationArea;
            _settings = settings;
            DataContext = _notificationArea;
            Host = host;

            ((INotifyCollectionChanged)PinnedItems.Items).CollectionChanged += PinnedItems_CollectionChanged;
            ((INotifyCollectionChanged)UnpinnedItems.Items).CollectionChanged += UnpinnedItems_CollectionChanged;

            if (_settings.SysTrayAlwaysExpanded)
            {
                PromotedItems.Visibility = Visibility.Collapsed;
                UnpinnedItems.Visibility = Visibility.Visible;
            }

            if (_settings.EnableSysTray && _notificationArea.Handle == IntPtr.Zero)
            {
                _notificationArea.Initialize();
            }
        }

        public void SetTrayHostSizeData()
        {
            if (Host != null)
            {
                // set current menu bar to return placement for ABM_GETTASKBARPOS message
                _notificationArea.SetTrayHostSizeData(GetTrayHostSizeData());
            }
        }

        private void PinnedItems_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            // Roda change (12 Dec 2026, 1761): Windows' doubles of Roda's own items are hidden, so they do not count
            if (PinnedItems.Items.OfType<NotifyIcon>().Any(i => !TrayDoublesNow.IsDouble(i)))
            {
                PinnedItems.Margin = new Thickness(16, 0, 0, 0);
            }
            else
            {
                PinnedItems.Margin = new Thickness(0, 0, 0, 0);
            }
        }

        private void UnpinnedItems_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            SetToggleVisibility();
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
            if (_settings.SysTrayAlwaysExpanded)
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

            if (e.PropertyName != "SysTrayAlwaysExpanded")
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

            _isLoaded = false;
        }
    }
}