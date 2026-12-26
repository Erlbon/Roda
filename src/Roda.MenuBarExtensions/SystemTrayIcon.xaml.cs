using Roda.ActionCentre;
using Roda.Common;
using ManagedShell.Common.Helpers;
using ManagedShell.Interop;
using ManagedShell.WindowsTray;
using System;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    /// <summary>
    /// Interaction logic for SystemTrayIcon.xaml
    /// </summary>
    public partial class SystemTrayIcon : UserControl
    {
        public static DependencyProperty BalloonProperty = DependencyProperty.Register("Balloon", typeof(NotificationBalloon), typeof(SystemTrayIcon));
        public static DependencyProperty HostProperty = DependencyProperty.Register("Host", typeof(SystemTray), typeof(SystemTrayIcon));

        public NotificationBalloon Balloon
        {
            get { return (NotificationBalloon)GetValue(BalloonProperty); }
            set { SetValue(BalloonProperty, value); }
        }

        public SystemTray Host
        {
            get { return (SystemTray)GetValue(HostProperty); }
            set { SetValue(HostProperty, value); }
        }

        /// <summary>3700A: the room whose bar this icon is in; it shows there only if it belongs to that room.</summary>
        public static DependencyProperty RoomProperty = DependencyProperty.Register("Room", typeof(string), typeof(SystemTrayIcon));

        public string Room
        {
            get { return (string)GetValue(RoomProperty); }
            set { SetValue(RoomProperty, value); }
        }

        /// <summary>3707A: true for an icon in the tray list, which shows every icon; on the rail only the chosen ones show.</summary>
        public static DependencyProperty InListProperty = DependencyProperty.Register("InList", typeof(bool), typeof(SystemTrayIcon));

        public bool InList
        {
            get { return (bool)GetValue(InListProperty); }
            set { SetValue(InListProperty, value); }
        }

        private DispatcherTimer _balloonTimer;
        private bool _isLoaded;
        private NotifyIcon _notifyIcon;
        private AlertCenter _alerts;   // on the rail only, where balloons are listed (3880B)

        /// <summary>The width the balloon beside the icon takes just now.</summary>
        internal double BalloonWidth => BalloonRoom.DesiredSize.Width + AnimatingBorder.DesiredSize.Width;

        public SystemTrayIcon()
        {
            InitializeComponent();
            Roda.Common.IconFrame.SetPlain(IconHit, true);   // Windows' own icons take no theme plate (the owner, 16 Dec 2026)
            Roda.Common.IconFrame.Attach(IconHit, IconHit);
            Roda.Common.IconFrame.MakeFocusable(IconHit, () => ClickFromKeyboard(MouseButton.Left), () => ClickFromKeyboard(MouseButton.Right));
            AllowDrop = true;   // 874: another icon dropped here takes this one's place
            // the panel and the menu bar refuse all but their own objects before an icon is asked, so handledEventsToo
            AddHandler(DragDrop.PreviewDragOverEvent, new DragEventHandler(Icon_DragOver), true);
            Drop += Icon_Drop;
        }

        // Enter or Space on a program's icon is a left click on it; the Apps key or Shift+F10 is a right click, which
        // asks the program for its own menu
        private void ClickFromKeyboard(MouseButton button) => Guarded(nameof(ClickFromKeyboard), () =>
        {
            var trayIcon = IconOf(IconHit);
            Host?.SetTrayHostSizeData();
            trayIcon?.IconMouseDown(button, MouseParam(IconHit, fromKeyboard: true), System.Windows.Forms.SystemInformation.DoubleClickTime);
            trayIcon?.IconMouseUp(button, MouseParam(IconHit, fromKeyboard: true), System.Windows.Forms.SystemInformation.DoubleClickTime);
        });

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (_isLoaded)
            {
                return;
            }

            _notifyIcon = DataContext as NotifyIcon;

            if (_notifyIcon == null)
            {
                return;
            }

            applyEffects();
            hideIfDouble();

            Settings.Instance.PropertyChanged += Settings_PropertyChanged;
            _notifyIcon.NotificationBalloonShown += TrayIcon_NotificationBalloonShown;

            _alerts = Host?.IsRail == true ? ActionCentreHost.Instance?.Center : null;
            if (_alerts != null)
            {
                _alerts.Changed += Alerts_Changed;
                Alerts_Changed(null, null);
            }

            // If a notification was received before we started listening, it will be here. Show the first one that is not expired.
            NotificationBalloon firstUnexpiredNotification = _notifyIcon.MissedNotifications.FirstOrDefault(balloon => balloon.Received.AddMilliseconds(GetAdjustedBalloonTimeout(balloon)) > DateTime.Now);

            if (firstUnexpiredNotification != null)
            {
                if (_alerts == null || !Host.ListBalloon(firstUnexpiredNotification)) showBalloon(firstUnexpiredNotification);
                _notifyIcon.MissedNotifications.Remove(firstUnexpiredNotification);
            }

            _isLoaded = true;
        }

        private void UserControl_Unloaded(object sender, RoutedEventArgs e)
        {
            if (_notifyIcon != null)
            {
                _notifyIcon.NotificationBalloonShown -= TrayIcon_NotificationBalloonShown;
                // the icon is made again elsewhere (on the rail when the bar has no room): a balloon still up goes with it
                if (Balloon != null && !_notifyIcon.MissedNotifications.Contains(Balloon)) _notifyIcon.MissedNotifications.Add(Balloon);
            }
            if (_alerts != null) _alerts.Changed -= Alerts_Changed;
            Settings.Instance.PropertyChanged -= Settings_PropertyChanged;

            _isLoaded = false;
        }

        private void Alerts_Changed(object sender, EventArgs e) =>
            BalloonDot.Visibility = SystemTray.BalloonWaits(_alerts, _notifyIcon) ? Visibility.Visible : Visibility.Collapsed;

        private void Settings_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e == null || string.IsNullOrWhiteSpace(e.PropertyName))
            {
                return;
            }

            if (e.PropertyName == "Theme")
            {
                applyEffects();
            }

            if (TrayDoubles.Affects(e.PropertyName) || e.PropertyName == nameof(Settings.TrayRailOff) || e.PropertyName == nameof(Settings.TrayRoomIcons))
            {
                hideIfDouble();
            }

            if (e.PropertyName == nameof(Settings.GreyTrayIcons))
            {
                NotifyIconImage.GetBindingExpression(System.Windows.Controls.Image.SourceProperty)?.UpdateTarget();
            }
        }

        // Roda addition (12 Dec 2026, 1761): Windows' own volume, network or battery icon is hidden while Roda shows its
        // own (menu bar or status panel), so there are never two volume icons. 3707A, 3700A: where the icon shows is
        // TrayRoomIcons.Visible's rule (the rail: only ticked icons; a room's bar: only that room's; the list: all).
        private void hideIfDouble()
        {
            if (_notifyIcon == null) return;
            string key = TrayRailIcons.KeyOf(_notifyIcon.Path, _notifyIcon.Title);
            bool shown = TrayRoomIcons.Visible(InList, Room, Host?.IsRail == true, TrayList.RoomOf(key),
                                               TrayRailIcons.IsOn(Settings.Instance.TrayRailOff, key));
            Visibility = shown && !TrayDoublesNow.IsDouble(_notifyIcon) ? Visibility.Visible : Visibility.Collapsed;
        }

        private void applyEffects()
        {
            if (!EnvironmentHelper.IsWindows10OrBetter || _notifyIcon == null)
            {
                return;
            }

            string iconGuid = _notifyIcon.GUID.ToString();

            if (!(iconGuid == NotificationArea.HARDWARE_GUID ||
                iconGuid == NotificationArea.UPDATE_GUID ||
                iconGuid == NotificationArea.MICROPHONE_GUID ||
                iconGuid == NotificationArea.LOCATION_GUID ||
                iconGuid == NotificationArea.MEETNOW_GUID ||
                iconGuid == NotificationArea.NETWORK_GUID ||
                iconGuid == NotificationArea.POWER_GUID ||
                iconGuid == NotificationArea.VOLUME_GUID))
            {
                return;
            }

            bool invertByTheme = FindResource("EnableInvertSystemNotifyIcons") as bool? ?? false;

            if (NotifyIconImage.Effect == null != invertByTheme)
            {
                return;
            }

            if (invertByTheme)
            {
                NotifyIconImage.Effect = new InvertEffect();
            }
            else
            {
                NotifyIconImage.Effect = null;
            }
        }

        #region Notify icon image mouse events
        // 12 Dec 2026, card 2833 (B3): each handler passes the mouse on to another program's icon, which may have
        // gone, and the icon's place on the screen is asked of a window that may be closing. An error here costs that
        // one click or move, not an error box for the whole of Roda.
        private static void Guarded(string what, Action handler)
        {
            try
            {
                handler();
            }
            catch (Exception ex)
            {
                ManagedShell.Common.Logging.ShellLogger.Warning($"SystemTrayIcon: {what} failed: {ex.Message}");
            }
        }

        private static NotifyIcon IconOf(object sender) => (sender as FrameworkElement)?.DataContext as NotifyIcon;

        // 874: a left press waits for its release. Moved far enough it drags the icon to another place and the program hears
        // nothing of it; released on the icon it is told as a click, the press and the release together.
        private Point? _pressedAt;

        private void Image_MouseDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            Guarded(nameof(Image_MouseDown), () =>
            {
                var trayIcon = IconOf(sender);

                // set current menu bar to return placement for ABM_GETTASKBARPOS message
                Host?.SetTrayHostSizeData();

                if (e.ChangedButton == MouseButton.Left) _pressedAt = e.GetPosition(IconHit);
                else trayIcon?.IconMouseDown(e.ChangedButton, MouseParam(sender), System.Windows.Forms.SystemInformation.DoubleClickTime);
            });
        }

        private void Image_MouseUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            Guarded(nameof(Image_MouseUp), () =>
            {
                var trayIcon = IconOf(sender);
                if (e.ChangedButton == MouseButton.Left && _pressedAt != null)
                {
                    _pressedAt = null;
                    trayIcon?.IconMouseDown(e.ChangedButton, MouseParam(sender), System.Windows.Forms.SystemInformation.DoubleClickTime);
                }
                trayIcon?.IconMouseUp(e.ChangedButton, MouseParam(sender), System.Windows.Forms.SystemInformation.DoubleClickTime);
            });
        }

        /// <summary>Starts the drag once a held left button has moved the system's drag distance; leaving the icon sooner ends the press.</summary>
        private void DragIfMoved(MouseEventArgs e, bool leaving)
        {
            if (_pressedAt == null) return;
            if (e.LeftButton != MouseButtonState.Pressed) { _pressedAt = null; return; }
            Point at = e.GetPosition(IconHit);
            bool far = Math.Abs(at.X - _pressedAt.Value.X) >= SystemParameters.MinimumHorizontalDragDistance
                       || Math.Abs(at.Y - _pressedAt.Value.Y) >= SystemParameters.MinimumVerticalDragDistance;
            if (!far)
            {
                if (leaving) _pressedAt = null;
                return;
            }
            _pressedAt = null;
            if (IconOf(IconHit) is NotifyIcon icon) DragDrop.DoDragDrop(IconHit, new DataObject(TrayOrder.DragFormat, icon), DragDropEffects.Move);
        }

        private static NotifyIcon Dragged(DragEventArgs e) => e.Data.GetData(TrayOrder.DragFormat) as NotifyIcon;

        private void Icon_DragOver(object sender, DragEventArgs e)
        {
            NotifyIcon moved = Dragged(e);
            if (moved == null) return;   // not one of ours: whatever is dropped on the bar's other parts is theirs
            e.Effects = DataContext is NotifyIcon onto && onto != moved && onto.IsPinned == moved.IsPinned ? DragDropEffects.Move : DragDropEffects.None;
            e.Handled = true;
        }

        private void Icon_Drop(object sender, DragEventArgs e)
        {
            if (Dragged(e) is NotifyIcon moved) TrayOrder.Current?.Drop(moved, DataContext as NotifyIcon);
            e.Handled = true;
        }

        /// <summary>The point a program's menu opens from: on the rail, its left edge (3063); elsewhere the pointer.</summary>
        private uint MouseParam(object sender, bool fromKeyboard = false) => Host?.MouseParam(sender as FrameworkElement, fromKeyboard) ?? MouseHelper.GetCursorPositionParam();

        private void Image_MouseEnter(object sender, MouseEventArgs e)
        {
            Guarded(nameof(Image_MouseEnter), () =>
            {
                var sendingDecorator = sender as FrameworkElement;
                var trayIcon = IconOf(sender);

                if (trayIcon == null)
                {
                    return;
                }

                // update icon position for Shell_NotifyIconGetRect; without a window on the screen (the bar is
                // closing) there is no place to report, and the icon keeps the one it had
                PresentationSource source = PresentationSource.FromVisual(this);
                if (source?.CompositionTarget != null)
                {
                    Point location = sendingDecorator.PointToScreen(new Point(0, 0));
                    double dpiScale = source.CompositionTarget.TransformToDevice.M11;

                    trayIcon.Placement = new NativeMethods.Rect { Top = (int)location.Y, Left = (int)location.X, Bottom = (int)(sendingDecorator.ActualHeight * dpiScale), Right = (int)(sendingDecorator.ActualWidth * dpiScale) };
                }
                trayIcon.IconMouseEnter(MouseHelper.GetCursorPositionParam());
            });
        }

        private void Image_MouseLeave(object sender, MouseEventArgs e)
        {
            Guarded(nameof(Image_MouseLeave), () =>
            {
                IconOf(sender)?.IconMouseLeave(MouseHelper.GetCursorPositionParam());
                DragIfMoved(e, leaving: true);
            });
        }

        private void Image_MouseMove(object sender, MouseEventArgs e)
        {
            Guarded(nameof(Image_MouseMove), () =>
            {
                IconOf(sender)?.IconMouseMove(MouseHelper.GetCursorPositionParam());
                DragIfMoved(e, leaving: false);
            });
        }
        #endregion

        #region Notify icon balloon notifications
        private void TrayIcon_NotificationBalloonShown(object sender, NotificationBalloonEventArgs e)
        {
            Guarded(nameof(TrayIcon_NotificationBalloonShown), () =>
            {
                if (e?.Balloon == null || (Host != null && Host.Host != null && !Host.Host.GetIsPrimaryDisplay()))
                {
                    return;
                }

                showBalloon(e.Balloon);

                if (_notifyIcon?.IsPinned == true || (Host != null && Host.UnpinnedItems.Visibility == Visibility.Visible))
                {
                    e.Handled = true;
                }
            });
        }

        private void showBalloon(NotificationBalloon balloon)
        {
            Balloon = balloon;
            Tell(balloon, BalloonVisibility.Visible);
            playSound(Balloon);

            _balloonTimer?.Stop();

            _balloonTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(GetAdjustedBalloonTimeout(Balloon))
            };

            _balloonTimer.Tick += BalloonTimer_Tick;
            _balloonTimer.Start();
        }

        private void closeBalloon(BalloonVisibility how)
        {
            _balloonTimer?.Stop();
            // one that moved on to the status panel is ended by its alert, not by this icon
            if (Balloon != null && !InPanel.TryGetValue(Balloon, out _)) Tell(Balloon, how);
            Balloon = null;
        }

        // One balloon is shared by every control that shows it (bar, promoted, rail, tray list), so its program is told
        // once that it was shown and once how it ended
        private static readonly ConditionalWeakTable<NotificationBalloon, object> ToldShown = new(), ToldEnd = new(), InPanel = new();
        private static readonly ConditionalWeakTable<Alert, NotificationBalloon> Listed = new();

        private static void Tell(NotificationBalloon balloon, BalloonVisibility visibility)
        {
            var told = visibility == BalloonVisibility.Visible ? ToldShown : ToldEnd;
            if (balloon != null && told.TryAdd(balloon, null)) balloon.SetVisibility(visibility);
        }

        /// <summary>The balloon is this alert in the status panel now.</summary>
        internal static void ListedAs(NotificationBalloon balloon, Alert alert, AlertCenter center)
        {
            InPanel.TryAdd(balloon, null);
            Listed.AddOrUpdate(alert, balloon);
            center.Ended -= Alert_Ended;
            center.Ended += Alert_Ended;
            Tell(balloon, BalloonVisibility.Visible);
        }

        private static void Alert_Ended(Alert alert, AlertEndReason reason)
        {
            if (!Listed.TryGetValue(alert, out NotificationBalloon balloon)) return;
            BalloonVisibility how = reason == AlertEndReason.Expired ? BalloonVisibility.TimedOut : BalloonVisibility.Hidden;
            // the alert's button ends it first and clicks after: the click must get there before "closed"
            Dispatcher.CurrentDispatcher.InvokeAsync(() => Tell(balloon, how));
        }

        internal static void Click(NotificationBalloon balloon)
        {
            balloon.Click();
            ToldEnd.TryAdd(balloon, null);   // a click ends it for the program: nothing follows
        }

        private void playSound(NotificationBalloon balloonInfo)
        {
            if ((balloonInfo.Flags & NativeMethods.NIIF.NOSOUND) != 0)
            {
                return;
            }

            SoundHelper.PlayNotificationSound();
        }

        private void BalloonTimer_Tick(object sender, EventArgs e)
        {
            Guarded(nameof(BalloonTimer_Tick), () => closeBalloon(BalloonVisibility.TimedOut));
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            Guarded(nameof(Button_Click), () => closeBalloon(BalloonVisibility.Hidden));
        }

        private void TextBlock_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            Guarded(nameof(TextBlock_MouseLeftButtonUp), () =>
            {
                if (Balloon != null) Click(Balloon);
            });
        }

        internal static int GetAdjustedBalloonTimeout(NotificationBalloon balloon)
        {
            // valid timeout is 12-30 seconds
            int timeout = balloon.Timeout;
            if (timeout < 12000)
            {
                timeout = 12000;
            }
            else if (timeout > 30000)
            {
                timeout = 30000;
            }

            return timeout;
        }
        #endregion
    }
}
