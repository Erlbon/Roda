using Roda.Common;
using Microsoft.Win32;
using System;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Roda.Application.Interfaces;
using Roda.Infrastructure.ObjectModel;
using Roda.DynamicDesktop.Services;
using Roda.DynamicDesktop.Wallpaper;
using ManagedShell.AppBar;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using ManagedShell.Interop;
using ManagedShell.ShellFolders;
using ManagedShell.ShellFolders.Enums;
using DataFormats = System.Windows.DataFormats;
using DragDropEffects = System.Windows.DragDropEffects;
using DragEventArgs = System.Windows.DragEventArgs;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.DynamicDesktop
{
    /// <summary>
    /// Interaction logic for Desktop.xaml
    /// </summary>
    public partial class Desktop : Window, INotifyPropertyChanged
    {
        private WindowInteropHelper helper;
        private readonly IRodaApplication _rodaApplication;
        private readonly ICommandService _commandService;
        private readonly DesktopManager _desktopManager;
        private readonly FullScreenHelper _fullScreenHelper;
        private readonly FileOperationWorker _fileWorker;
        private readonly Settings _settings;

        public bool AllowClose;
        public IntPtr Handle;

        private Brush BackgroundBrush { get; set; }
        private Dictionary<uint, string> ContextMenuCommandUIDs = new Dictionary<uint, string>();

        // Roda addition (7 Dec 2026, 2167B): the feature desktop line of the desktop's menu, and where the menu opened.
        // Its id is given out with the Roda commands' ids; this name is not a command of the command service.
        private const string MakeFeatureDesktopCommand = "Roda.FeatureDesktops.Make";
        private System.Drawing.Point _menuPoint;

        public Desktop(DesktopManager desktopManager, IRodaApplication rodaApplication, FullScreenHelper fullScreenHelper, ICommandService commandService, Settings settings)
        {
            InitializeComponent();

            _rodaApplication = rodaApplication;
            _commandService = commandService;
            _desktopManager = desktopManager;
            _fullScreenHelper = fullScreenHelper;
            _fileWorker = new FileOperationWorker();
            _settings = settings;

            if (_desktopManager.ShellWindow != null)
            {
                AllowsTransparency = false;
            }

#if !RODAPE
            // before the first background: which desktop is shown decides its wallpaper (1852A)
            if (_desktopManager.ShellWindow != null) _desktopNow = Roda.VirtualDesktops.DesktopService.Start().Current?.Id;
#endif
            setBackground(waitBriefly: true);

            _settings.PropertyChanged += Settings_PropertyChanged;
            WindowsWallpaper.LookChanged += LookChanged;
#if !RODAPE
            if (_desktopManager.ShellWindow != null)
            {
                Roda.VirtualDesktops.DesktopService.Start().Changed += DesktopChanged;
                DayClock.Shared.ShareChanged += ShareChanged;
            }
#endif
            // Roda change (5 Dec 2026, 1649A, the owner): no video wallpaper, so nothing to pause for full-screen programs
        }

        private void SetupPostInit()
        {
            WindowHelper.HideWindowFromTasks(Handle);

            ResetPosition();
            SendToBottom();

            _desktopManager.ConfigureDesktop();

            // Roda addition (7 Dec 2026, 2192A): the feature wallpaper sits just above this window on a feature screen
            FeatureScreens.DesktopWindow = Handle;

            // 2019A: the info stamp lies in this window's layer under the icons
            InfoStamp.InfoStampService.Current?.AttachDesktop(stampLayer, StampDpiScale);
        }

        private double StampDpiScale() => PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? DpiHelper.DpiScale;

        #region Window events
        public IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == (int)NativeMethods.WM.WINDOWPOSCHANGING)
            {
                if (_desktopManager.ShellWindow == null && !_desktopManager.AllowProgmanChild)
                {
                    // Extract the WINDOWPOS structure corresponding to this message
                    NativeMethods.WINDOWPOS wndPos = NativeMethods.WINDOWPOS.FromMessage(lParam);

                    // Determine if the z-order is changing (absence of SWP_NOZORDER flag)
                    if ((wndPos.flags & NativeMethods.SetWindowPosFlags.SWP_NOZORDER) == 0)
                    {
                        // get the lowest window, we want to insert after it
                        IntPtr lowestHwnd = WindowHelper.GetLowestDesktopParentHwnd();

                        if (lowestHwnd != IntPtr.Zero)
                        {
                            wndPos.hwndInsertAfter = NativeMethods.GetWindow(lowestHwnd, NativeMethods.GetWindow_Cmd.GW_HWNDPREV);
                        }
                        else
                        {
                            // this will bring us lower but not always as low as we want to go; better than nothing
                            wndPos.hwndInsertAfter = (IntPtr)NativeMethods.WindowZOrder.HWND_BOTTOM;
                        }

                        wndPos.UpdateMessage(lParam);
                    }
                }
            }

            return IntPtr.Zero;
        }

        /// <summary>Alt+F4 on the desktop or its overlay asks to shut down. Taken as the key: this window is a child, so Windows
        /// would close the one it is in.</summary>
        internal static IntPtr AltF4(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == (int)NativeMethods.WM.SYSKEYDOWN && (int)wParam == (int)NativeMethods.VK.F4 && Keyboard.Modifiers == ModifierKeys.Alt)
            {
                SystemPower.ShowShutdownConfirmation();
                handled = true;
            }
            return IntPtr.Zero;
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            if (!AllowClose) // Eat it !!!
            {
                e.Cancel = true;
            }
        }

        private void RodaDesktopWindow_Closed(object sender, EventArgs e)
        {
            // unsubscribe from things
            _settings.PropertyChanged -= Settings_PropertyChanged;
            WindowsWallpaper.LookChanged -= LookChanged;
#if !RODAPE
            if (Roda.VirtualDesktops.DesktopService.Instance != null) Roda.VirtualDesktops.DesktopService.Instance.Changed -= DesktopChanged;
            DayClock.Shared.ShareChanged -= ShareChanged;
#endif
            InfoStamp.InfoStampService.Current?.DetachDesktop(stampLayer);
        }

        private void Window_SourceInitialized(object sender, EventArgs e)
        {
            helper = new WindowInteropHelper(this);
            Handle = helper.Handle;
            HwndSource.FromHwnd(Handle).AddHook(new HwndSourceHook(WndProc));
            HwndSource.FromHwnd(Handle).AddHook(AltF4);

            SetupPostInit();
        }

        private void grid_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource.GetType() == typeof(ScrollViewer))
            {
                _desktopManager.IsOverlayOpen = false;
            }
        }

        private void RodaDesktopWindow_LocationChanged(object sender, EventArgs e)
        {
            ResetPosition();
        }

        private void RodaDesktopWindow_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            // handle desktop context menu
            // 2023B: a right-click on the empty desktop over the info stamp opens the stamp's menu (an icon there keeps its own)
            Type src = e.OriginalSource?.GetType();
            bool emptyDesktop = src == typeof(ScrollViewer) || e.Source is Desktop || e.Source is Grid || e.Source is Canvas
                || IsInStamp(e.OriginalSource as DependencyObject);
            if (emptyDesktop && InfoStamp.InfoStampService.Current?.TryOpenMenu(el => e.GetPosition(el)) == true)
            {
                e.Handled = true;
                return;
            }

            // we check source here so that we don't override the rename textbox context menu
            if (_desktopManager.DesktopLocation != null && (e.OriginalSource.GetType() == typeof(ScrollViewer) || e.Source.GetType() == typeof(Desktop) || e.Source.GetType() == typeof(Grid)))
            {
                // Roda addition (7 Dec 2026, 2169A): on a feature desktop's screen only its own menu (the feature
                // wallpaper normally takes the click there; this is for a moment it is not drawn yet)
                System.Drawing.Point at = System.Windows.Forms.Cursor.Position;
                if (FeatureScreens.IsFeatureScreenAt?.Invoke(at.X, at.Y) == true && FeatureScreens.OpenDesktopMenuAt != null)
                {
                    FeatureScreens.OpenDesktopMenuAt(at.X, at.Y);
                    e.Handled = true;
                    return;
                }
                _menuPoint = at;

                ShellFolderContextMenu cm = new ShellFolderContextMenu(_desktopManager.DesktopLocation, HandleFolderAction, GetFolderCommandBuilder());
                e.Handled = true;
            }
        }

        #endregion

        #region Change notifications
        private void Settings_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e != null && !string.IsNullOrWhiteSpace(e.PropertyName))
            {
                switch (e.PropertyName)
                {
                    case "Theme":
                    case "WheelPictures":
                        if (_desktopManager.WallpaperOfThisDesktop?.Kind == DesktopWallpaper.Wheel) ReloadBackground();
                        break;
                    case "DesktopWallpapers":
                    case "DesktopBackgroundType":
                    case "BackgroundImagePath":
                    case "BackgroundImageStyle":
                    case "PictureEach":
                    case "ScreenPictures":
                        EndFade();   // or the wheel's last picture would lie over the new choice for up to a minute
                        ReloadBackground();
                        break;
                }
            }
        }

        private void LookChanged() => Dispatcher.BeginInvoke(new Action(() => ReloadBackground()));

        // 1852A: the desktop of the main screen decides which wallpaper Roda draws, on every screen
        private Guid? _desktopNow;

        private void DesktopChanged(object sender, EventArgs e) => Dispatcher.BeginInvoke(new Action(() =>
        {
            Guid? now = Roda.VirtualDesktops.DesktopService.Instance?.Current?.Id;
            if (now == _desktopNow) return;
            _desktopNow = now;
            _desktopManager.Wheel?.BackgroundChanged();
            EndFade();
            ReloadBackground();
        }));

        private void ShareChanged(object sender, DayShare share)
        {
            if (_desktopManager.WallpaperOfThisDesktop?.Kind == DesktopWallpaper.Wheel) Dispatcher.BeginInvoke(new Action(() => ReloadBackground()));
        }
        #endregion

        #region Size and positioning
        public void SendToBottom()
        {
            if (_desktopManager.ShellWindow == null && !_desktopManager.AllowProgmanChild)
            {
                WindowHelper.ShowWindowDesktop(Handle);
            }
        }

        public void ResetPosition()
        {
            // Roda addition (25 Dec 2026, 4276A): the icons stand on the main screen, so its scale is theirs
            ScreenScale.Follow(Handle, VisualTreeHelper.GetDpi(this).DpiScaleX, AppBarScreen.FromPrimaryScreen());
            setSize();
            setGridPosition();
            InfoStamp.InfoStampService.Current?.Layout();
        }

        private static bool IsInStamp(DependencyObject d)
        {
            while (d != null)
            {
                if (d is InfoStamp.InfoStampView) return true;
                d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            }
            return false;
        }

        private void setSize()
        {
            int width = SystemInformation.VirtualScreen.Width;
            int height = SystemInformation.VirtualScreen.Height - (EnvironmentHelper.IsAppRunningAsShell ? 0 : 1); // making size of screen causes explorer to send ABN_FULLSCREENAPP

            int top = SystemInformation.VirtualScreen.Y;
            int left = SystemInformation.VirtualScreen.X;

            if (_desktopManager.ShellWindow != null || _desktopManager.AllowProgmanChild)
            {
                // We are positioned relative to our owner, which is already in the right place
                top = 0;
                left = 0;
            }

            int swp = (int)NativeMethods.SetWindowPosFlags.SWP_NOZORDER | (int)NativeMethods.SetWindowPosFlags.SWP_NOACTIVATE;
            if (width < 0 || height < 0)
            {
                swp |= (int)NativeMethods.SetWindowPosFlags.SWP_NOSIZE;
            }

            // Windows does not tell a child window that the screens grew, and WPF draws it no larger than the size it last heard
            // (black beyond it): the MINMAXINFO, with this size as its largest
            SendMessage(Handle, (int)NativeMethods.WM.GETMINMAXINFO, IntPtr.Zero, new[] { 0, 0, width, height, 0, 0, 0, 0, width, height });
            NativeMethods.SetWindowPos(Handle, IntPtr.Zero, left, top, width, height, swp);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, int[] lParam);

        private void setGridPosition()
        {
            Rect posRect = _desktopManager.GetUsableDesktopRect();
            // Because the desktop spans monitors, which may each have different DPI, our DPI may not match the primary monitor DPI, so get our DPI.
            double dpiScale = PresentationSource.FromVisual(this)?.CompositionTarget.TransformToDevice.M11 ?? DpiHelper.DpiScale;

            double top = (0 - SystemInformation.VirtualScreen.Top + posRect.Y) / dpiScale;
            double left = (0 - SystemInformation.VirtualScreen.Left + posRect.X) / dpiScale;

            grid.Width = posRect.Width / dpiScale;
            grid.Height = posRect.Height / dpiScale;

            grid.Margin = new Thickness(left, top, 0, 0);
        }
        #endregion

        #region Background
        // 2833 (B7, 12 Dec 2026): the background is made off the UI thread (a wallpaper is read and decoded there, at
        // the size the screen needs, with a time limit), so a huge, broken or unreachable picture can no longer stall
        // the desktop. Each request has a turn number; an answer to an older request is dropped. When it cannot be
        // made, the plain ground (the Windows background colour) is shown, as before for a picture that would not load.
        private int _backgroundTurn;

        /// <summary>At start the desktop waits this long for its background before it shows the plain ground and lets
        /// the picture follow, so an ordinary picture is there from the first frame, as before.</summary>
        private static readonly TimeSpan BackgroundStartWait = TimeSpan.FromSeconds(2);

        private volatile bool _pictureIsSlow;   // it was read once, past the limit, so the next reading has no limit

        private void setBackground(Action applied = null, bool waitBriefly = false)
        {
            if (_desktopManager.ShellWindow == null)
            {
                Background = new SolidColorBrush(Color.FromArgb(0x01, 0, 0, 0));
                applied?.Invoke();
                return;
            }

            if (BackgroundBrush != null)
            {
                ShowBackground();
                applied?.Invoke();
                return;
            }

            int turn = ++_backgroundTurn;
            var area = SystemInformation.VirtualScreen.Size;
            Task<Brush> making = Task.Run(() =>
            {
                try { return GetRodaBackgroundBrush(area); }
                catch (Exception ex)
                {
                    ShellLogger.Error($"Failed setting desktop background: {ex.Message}");
                    return null;
                }
            });

            if (waitBriefly && making.Wait(BackgroundStartWait))
            {
                ApplyBackground(turn, making.Result, applied);
                return;
            }

            making.ContinueWith(done => Dispatcher.BeginInvoke(new Action(() =>
                ApplyBackground(turn, done.Result, applied))), TaskScheduler.Default);
        }

        private void ApplyBackground(int turn, Brush brush, Action applied)
        {
            if (turn != _backgroundTurn) return;   // a newer request took over
            try
            {
                _pictureIsSlow = false;
                brush ??= GetRodaBackgroundBrush_Color();
                BackgroundBrush = brush;
                ShowBackground();
                WallpaperLight.Look(() => brush);   // frozen; the bars over it are firmer when it is light (4338A)
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"Failed setting desktop background: {ex.Message}");
            }
            applied?.Invoke();
        }

        /// <summary>1854A: the colour lies under the picture, and shows at the edges of one that does not fill the screen.</summary>
        private void ShowBackground()
        {
            Background = GetRodaBackgroundBrush_Color();
            pictureLayer.Background = BackgroundBrush;
        }

        /// <summary>1852A: the wallpaper of the desktop shown now, from the desktop's own choice. Null (the main wallpaper then) when
        /// it has none, or its picture cannot be read, or its slideshow has no picture yet.</summary>
        private Brush GetRodaBackgroundBrush_Desktop(System.Drawing.Size area)
        {
            DesktopWallpaper own = _desktopManager.WallpaperOfThisDesktop;
            switch (own?.Kind)
            {
                case DesktopWallpaper.Picture:
                    return GetRodaBackgroundBrush_Filling(own.Value, area);
                case DesktopWallpaper.Colour:
                    if (ColorConverter.ConvertFromString(own.Value ?? "") is not Color colour) return null;
                    var plain = new SolidColorBrush(colour);
                    plain.Freeze();
                    return plain;
                case DesktopWallpaper.Wheel:
                    string wheel = _desktopManager.Wheel?.PicturePath();
                    return wheel == null ? null : GetRodaBackgroundBrush_Filling(wheel, area);
                case DesktopWallpaper.Slideshow:
                    return GetRodaBackgroundBrush_Slides();
                default:
                    return null;
            }
        }

        private Brush GetRodaBackgroundBrush(System.Drawing.Size area)
        {
            Brush mine = GetRodaBackgroundBrush_Desktop(area);
            if (mine != null) return mine;

            if (_settings.DesktopBackgroundType == Settings.SolidColour) return GetRodaBackgroundBrush_Color();

            // 1853A: a picture of its own on each screen, until the first ones are chosen the usual background
            if (_settings.DesktopBackgroundType == Settings.SlideshowType)
            {
                Brush slides = GetRodaBackgroundBrush_Slides();
                if (slides != null) return slides;
            }

            // 1995D 2032: Roda's wheel through the day, while it is on (its picture fills the screen)
            string wheel = _desktopManager.Wheel?.DrawnPicture;
            if (!string.IsNullOrEmpty(wheel))
            {
                Brush brush = GetRodaBackgroundBrush_Filling(wheel, area);
                if (brush != null) return brush;
            }

            switch (_settings.DesktopBackgroundType)
            {
                case "imageWallpaper":
                    return GetRodaBackgroundBrush_Image(area);
                // RodaPE change (5 Dec 2026, the owner): the Bing picture of the day is removed from both builds; a saved
                // "bingWallpaper" falls through to the Windows background.
                // Roda change (5 Dec 2026, 1649A, the owner): Cairo's video wallpaper is removed too; a saved
                // "cairoVideoWallpaper" also falls through to the Windows background.
                case "windowsDefaultBackground":
                default:
                    return GetRodaBackgroundBrush_Windows(area);
            }
        }

        /// <summary>1853A: each screen's picture fills that screen (cropped, not stretched), all in one brush over the whole desktop.
        /// A picture that cannot be read leaves its screen the plain colour.</summary>
        private Brush GetRodaBackgroundBrush_Slides()
        {
            string[] pictures = _desktopManager.Wheel?.SlidePictures;
            if (pictures == null || pictures.All(p => p == null)) return null;
            return SlidesBrush(pictures, System.Windows.Forms.Screen.AllScreens.Select(s => s.Bounds).ToArray(), SystemInformation.VirtualScreen);
        }

        internal static Brush SlidesBrush(string[] pictures, System.Drawing.Rectangle[] screens, System.Drawing.Rectangle all)
        {
            var group = new DrawingGroup();
            for (int i = 0; i < screens.Length; i++)
            {
                string picture = pictures[i % pictures.Length];
                if (picture == null) continue;
                System.Drawing.Rectangle bounds = screens[i];
                try
                {
                    BitmapImage image = DecodeWallpaper(new Uri(picture, UriKind.Absolute), true, bounds.Size);
                    double scale = Math.Max((double)bounds.Width / image.PixelWidth, (double)bounds.Height / image.PixelHeight);
                    double width = image.PixelWidth * scale, height = image.PixelHeight * scale;
                    var screen = new Rect(bounds.X - all.X, bounds.Y - all.Y, bounds.Width, bounds.Height);
                    var one = new DrawingGroup { ClipGeometry = new RectangleGeometry(screen) };
                    one.Children.Add(new ImageDrawing(image, new Rect(screen.X + (screen.Width - width) / 2, screen.Y + (screen.Height - height) / 2, width, height)));
                    group.Children.Add(one);
                }
                catch (Exception ex)
                {
                    ShellLogger.Warning($"Desktop: the slideshow picture {picture} could not be loaded: {ex.Message}");
                }
            }

            return Over(group, all);
        }

        private Brush GetRodaBackgroundBrush_Windows(System.Drawing.Size area)
        {
            string wallpaper = string.Empty;
            RodaWallpaperStyle style = RodaWallpaperStyle.Stretch;

            try
            {
                wallpaper = Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "Wallpaper", "") as string;
                style = WindowsWallpaper.Fit();
            }
            catch (Exception ex)
            {
                ShellLogger.Debug("Problem loading Windows background", ex);
            }

            return GetRodaBackgroundBrush_Screens(wallpaper, style, _settings.PictureEach) ?? GetRodaBackgroundBrush_Image(wallpaper, style, area) ?? GetRodaBackgroundBrush_Color();
        }

        /// <summary>1851C: with two screens or more, Windows' picture is fitted to each screen on its own, as Windows does; with
        /// "a picture for each screen" each screen has its own. Span stays one picture over all. Null when this does not apply.</summary>
        private Brush GetRodaBackgroundBrush_Screens(string wallpaper, RodaWallpaperStyle style, bool each)
        {
            System.Windows.Forms.Screen[] screens = System.Windows.Forms.Screen.AllScreens;
            if (screens.Length < 2 || style == RodaWallpaperStyle.Span) return null;

            System.Drawing.Rectangle all = SystemInformation.VirtualScreen;
            var group = new DrawingGroup();
            foreach (System.Windows.Forms.Screen screen in screens)
            {
                string picture = each ? ScreenPictureChoices.Get(_settings.ScreenPictures, WindowsWallpaper.MonitorOf(screen.DeviceName), screen.DeviceName) ?? wallpaper : wallpaper;
                Brush one = GetRodaBackgroundBrush_Image(picture, style, screen.Bounds.Size);
                if (one == null) continue;
                var part = new DrawingGroup { Transform = new TranslateTransform(screen.Bounds.X - all.X, screen.Bounds.Y - all.Y) };
                part.Children.Add(new GeometryDrawing(one, null, new RectangleGeometry(new Rect(0, 0, screen.Bounds.Width, screen.Bounds.Height))));
                group.Children.Add(part);
            }
            if (group.Children.Count == 0) return null;

            return Over(group, all);
        }

        /// <summary>A desktop's own picture, or the wheel: it fills every screen on its own.</summary>
        private Brush GetRodaBackgroundBrush_Filling(string picture, System.Drawing.Size area) =>
            GetRodaBackgroundBrush_Screens(picture, RodaWallpaperStyle.Fill, each: false) ?? GetRodaBackgroundBrush_Image(picture, RodaWallpaperStyle.Fill, area);

        private Brush GetRodaBackgroundBrush_Image(System.Drawing.Size area)
        {
            string wallpaper = _settings.BackgroundImagePath;

            RodaWallpaperStyle wallpaperStyle = RodaWallpaperStyle.Stretch;
            if (Enum.IsDefined(typeof(RodaWallpaperStyle), _settings.BackgroundImageStyle))
                wallpaperStyle = (RodaWallpaperStyle)_settings.BackgroundImageStyle;

            return GetRodaBackgroundBrush_Image(wallpaper, wallpaperStyle, area) ?? GetRodaBackgroundBrush_Windows(area);
        }

        private Brush GetRodaBackgroundBrush_Color()
        {
            var plain = new SolidColorBrush(WindowsWallpaper.Colour());
            plain.Freeze();   // made off the UI thread (2833)
            return plain;
        }

        private Brush GetRodaBackgroundBrush_Image(string wallpaper, RodaWallpaperStyle wallpaperStyle, System.Drawing.Size area)
        {
            ImageBrush backgroundImageBrush = null;
            if (!string.IsNullOrWhiteSpace(wallpaper) && ShellHelper.Exists(wallpaper))
            {
                try
                {
                    Uri backgroundImageUri = new Uri(wallpaper, UriKind.Absolute);
                    bool scaled = wallpaperStyle != RodaWallpaperStyle.Tile && wallpaperStyle != RodaWallpaperStyle.Center;
                    Task<BitmapImage> decoding = Task.Run(() => DecodeWallpaper(backgroundImageUri, scaled, area));
                    if (!decoding.Wait(_pictureIsSlow ? Timeout.InfiniteTimeSpan : WallpaperDecode.Limit))
                    {
                        ShellLogger.Warning($"Desktop: the wallpaper {wallpaper} did not load in {WallpaperDecode.Limit.TotalSeconds:0} s; the plain ground is shown until it does");
                        decoding.ContinueWith(_ => Dispatcher.BeginInvoke(new Action(() => { _pictureIsSlow = true; ReloadBackground(); })), TaskContinuationOptions.OnlyOnRanToCompletion);
                        return null;
                    }
                    backgroundImageBrush = Fitted(decoding.Result, wallpaperStyle);
                }
                catch (Exception ex)
                {
                    ShellLogger.Warning($"Desktop: the wallpaper {wallpaper} could not be loaded: {(ex as AggregateException)?.InnerException?.Message ?? ex.Message}");
                    backgroundImageBrush = null;
                }
            }
            return backgroundImageBrush;
        }

        private static ImageBrush Fitted(BitmapImage picture, RodaWallpaperStyle style)
        {
            var brush = new ImageBrush(picture);
            switch (style)
            {
                case RodaWallpaperStyle.Tile:
                    brush.AlignmentX = AlignmentX.Left;
                    brush.AlignmentY = AlignmentY.Top;
                    brush.TileMode = TileMode.Tile;
                    brush.Stretch = Stretch.Fill; // stretch to fill viewport, which is pixel size of image, as WPF is DPI-aware
                    brush.Viewport = new Rect(0, 0,
                        (brush.ImageSource as BitmapSource).PixelWidth,
                        (brush.ImageSource as BitmapSource).PixelHeight);
                    brush.ViewportUnits = BrushMappingMode.Absolute;
                    break;
                case RodaWallpaperStyle.Center:
                    // need to find a way to ignore image DPI for this case
                    brush.AlignmentX = AlignmentX.Center;
                    brush.AlignmentY = AlignmentY.Center;
                    brush.TileMode = TileMode.None;
                    brush.Stretch = Stretch.None;
                    break;
                case RodaWallpaperStyle.Fit:
                    brush.AlignmentX = AlignmentX.Center;
                    brush.AlignmentY = AlignmentY.Center;
                    brush.TileMode = TileMode.None;
                    brush.Stretch = Stretch.Uniform;
                    break;
                case RodaWallpaperStyle.Fill:
                case RodaWallpaperStyle.Span: // TODO: Implement multiple monitor backgrounds
                    brush.AlignmentX = AlignmentX.Center;
                    brush.AlignmentY = AlignmentY.Center;
                    brush.TileMode = TileMode.None;
                    brush.Stretch = Stretch.UniformToFill;
                    break;
                case RodaWallpaperStyle.Stretch:
                default:
                    brush.AlignmentX = AlignmentX.Center;
                    brush.AlignmentY = AlignmentY.Center;
                    brush.TileMode = TileMode.None;
                    brush.Stretch = Stretch.Fill;
                    break;
            }
            brush.Freeze();
            return brush;
        }

        /// <summary>4410A: the wallpaper on the screens as they are now, for the curtain while they change. Beside Explorer it is Windows' own.
        /// Null when it could not be read in time. Off the UI thread.</summary>
        /// <param name="drawsItself">Roda's desktop, when it is the one that draws the wallpaper.</param>
        /// <param name="plain">Windows shows its colour, though it still names a picture.</param>
        internal static Brush ForCurtain(Desktop drawsItself, bool plain)
        {
            Task<Brush> making = Task.Run(() => drawsItself?.GetRodaBackgroundBrush(SystemInformation.VirtualScreen.Size) ?? WindowsBrush(plain));
            return making.Wait(CurtainWait) ? making.Result : null;
        }

        private static readonly TimeSpan CurtainWait = TimeSpan.FromSeconds(1);

        private static Brush WindowsBrush(bool plain)
        {
            System.Drawing.Rectangle all = SystemInformation.VirtualScreen;
            RodaWallpaperStyle style = WindowsWallpaper.Fit();
            var places = style == RodaWallpaperStyle.Span ? new[] { all } : System.Windows.Forms.Screen.AllScreens.Select(s => s.Bounds).ToArray();
            var shown = (plain ? null : WindowsWallpaper.ReadScreens()?.Screens) ?? Array.Empty<WindowsWallpaper.Screen>();

            var group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(new SolidColorBrush(WindowsWallpaper.Colour()), null, new RectangleGeometry(new Rect(0, 0, all.Width, all.Height))));
            foreach (System.Drawing.Rectangle place in places)
            {
                string picture = (shown.FirstOrDefault(s => s.Bounds == place) ?? shown.FirstOrDefault())?.Picture;
                if (!File.Exists(picture)) continue;   // the plain colour
                bool scaled = style != RodaWallpaperStyle.Tile && style != RodaWallpaperStyle.Center;
                var part = new DrawingGroup { Transform = new TranslateTransform(place.X - all.X, place.Y - all.Y) };
                BitmapImage image = DecodeWallpaper(new Uri(picture), scaled, place.Size);
                ImageBrush brush = Fitted(image, style).Clone();   // it is frozen
                if (style == RodaWallpaperStyle.Fill)   // Windows cuts a third of what is too high at the top, not half (measured, 28 Dec 2026)
                {
                    double high = Math.Max(place.Height, place.Width * image.Height / image.Width);
                    brush.Viewport = new Rect(0, (place.Height - high) / 3, place.Width, high);
                    brush.ViewportUnits = BrushMappingMode.Absolute;
                }
                part.Children.Add(new GeometryDrawing(brush, null, new RectangleGeometry(new Rect(0, 0, place.Width, place.Height))));
                group.Children.Add(part);
            }
            return Over(group, all);
        }

        /// <summary>One brush over the whole desktop, from a drawing in its pixels.</summary>
        private static Brush Over(DrawingGroup group, System.Drawing.Rectangle all)
        {
            var brush = new DrawingBrush(group) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, all.Width, all.Height), Stretch = Stretch.Fill };
            brush.Freeze();
            return brush;
        }

        /// <summary>2833 (B7): reads the picture once, no larger than the screen area needs in a scaled style (fill,
        /// fit, stretch); centre and tile show it at its own size, so it is decoded whole there.</summary>
        internal static BitmapImage DecodeWallpaper(Uri uri, bool scaled, System.Drawing.Size area)
        {
            int width = 0;
            if (scaled)
            {
                using var file = File.OpenRead(uri.LocalPath);   // given the uri itself, the decoder keeps the file open until it is collected
                var frame = BitmapDecoder.Create(file, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
                width = WallpaperDecode.Width(frame.PixelWidth, frame.PixelHeight, area.Width, area.Height, scaled);
            }

            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;   // read whole now, off the UI thread; the file is let go
            image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;   // the same file name can hold a new picture
            image.UriSource = uri;
            if (width > 0) image.DecodePixelWidth = width;
            image.EndInit();
            image.Freeze();
            return image;
        }

        internal void ReloadBackground(Action applied = null)
        {
            BackgroundBrush = null;
            setBackground(applied);
        }

        /// <summary>
        /// 1998B: as the shell, the wheel's next picture (or the usual background when the wheel goes off) fades in over
        /// about a minute: the old picture lies on top and fades out.
        /// </summary>
        public void ShowWheel()
        {
            if (_desktopManager.ShellWindow == null) return;
            Brush old = pictureLayer.Background;
            ReloadBackground(() => FadeFrom(old, 60));   // 2833: the new picture is made off the UI thread
        }

        /// <summary>1853A: the slideshow's next pictures fade in over two seconds.</summary>
        public void ShowSlides()
        {
            if (_desktopManager.ShellWindow == null) return;
            Brush old = pictureLayer.Background;
            ReloadBackground(() => FadeFrom(old, 2));
        }

        private void FadeFrom(Brush old, int seconds)
        {
            if (old == null || ReferenceEquals(old, pictureLayer.Background)) return;

            fadeLayer.BeginAnimation(OpacityProperty, null);
            fadeLayer.Background = old;
            fadeLayer.Opacity = 1;
            fadeLayer.Visibility = Visibility.Visible;
            var fade = new System.Windows.Media.Animation.DoubleAnimation(1, 0, TimeSpan.FromSeconds(seconds));
            System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(fade, 10);   // a slow fade needs few frames
            fade.Completed += (s, e) =>
            {
                if (fadeLayer.Background != old) return;   // a newer fade took over
                EndFade();
            };
            fadeLayer.BeginAnimation(OpacityProperty, fade);
        }

        private void EndFade()
        {
            fadeLayer.BeginAnimation(OpacityProperty, null);
            fadeLayer.Visibility = Visibility.Collapsed;
            fadeLayer.Background = null;
        }
        #endregion

        #region Desktop context menu
        private ShellMenuCommandBuilder GetFolderCommandBuilder()
        {
            if (_desktopManager.DesktopLocation == null)
            {
                return new ShellMenuCommandBuilder();
            }

            ShellMenuCommandBuilder builder = new ShellMenuCommandBuilder();
            MFT flags = MFT.BYCOMMAND;

            if (!_desktopManager.DesktopLocation.IsFileSystem)
            {
                flags |= MFT.DISABLED;
            }

            var commands = _commandService.Commands.Where(command => command is IRodaShellFolderCommandInfo);
            uint uid = (uint)Enum.GetValues(typeof(CommonContextMenuItem)).Cast<CommonContextMenuItem>().Max();

            ContextMenuCommandUIDs.Clear();

            foreach (var command in commands)
            {
                if (command is IRodaShellFolderCommandInfo fileCommand && fileCommand.IsAvailableForShellFolder(_desktopManager.DesktopLocation))
                {
                    uid++;
                    ContextMenuCommandUIDs.Add(uid, command.Identifier);
                    builder.AddCommand(new ShellMenuCommand
                    {
                        Flags = MFT.BYCOMMAND,
                        Label = fileCommand.LabelForShellFolder(_desktopManager.DesktopLocation),
                        UID = uid
                    });
                }
            }

            builder.AddSeparator();

            builder.AddCommand(new ShellMenuCommand
            {
                Flags = flags,
                Label = Common.Localization.DisplayString.sInterface_Paste,
                UID = (uint)CommonContextMenuItem.Paste
            });
            builder.AddSeparator();

            if (_desktopManager.DesktopLocation.IsFileSystem && _desktopManager.DesktopLocation.IsFolder)
            {
                builder.AddShellNewMenu();
                builder.AddSeparator();
            }

            if (EnvironmentHelper.IsWindows10OrBetter || !_desktopManager.DesktopLocation.IsDesktop)
            {
                // On Windows < 10, this does the same thing as Personalize when on the Desktop folder.
                // Show it only if this isn't the Desktop folder, or if we are on Windows 10 (or later).
                builder.AddCommand(new ShellMenuCommand
                {
                    Flags = flags,
                    Label = Common.Localization.DisplayString.sInterface_Properties,
                    UID = (uint)CommonContextMenuItem.Properties
                });
                builder.AddSeparator();
            }

            // Roda addition (7 Dec 2026, 1960C, 2167B): "Make this screen a feature desktop" at the bottom, beside the
            // screen's own settings; Windows' menu has no submenus of ours, so the kinds open in Roda's menu after the click
            if (FeatureScreens.Available)
            {
                uid++;
                ContextMenuCommandUIDs.Add(uid, MakeFeatureDesktopCommand);
                builder.AddCommand(new ShellMenuCommand
                {
                    Flags = MFT.BYCOMMAND,
                    Label = "Make this screen a room...",
                    UID = uid
                });
            }

            // Roda change (7 Dec 2026, 2295A): the AI desktop's own "AiScreen" line went; AI is a kind under "Make this screen a feature desktop..."
            var desktopCommands = new string[] { "OpenDisplayControlPanel", "OpenPersonalizeControlPanel" };

            foreach (var identifier in desktopCommands)
            {
                var command = _commandService.Commands.FirstOrDefault(cmd => cmd.Identifier == identifier);
                if (command != null && command is IRodaCommandInfo commandInfo && commandInfo.IsAvailable)
                {
                    uid++;
                    ContextMenuCommandUIDs.Add(uid, command.Identifier);
                    builder.AddCommand(new ShellMenuCommand
                    {
                        Flags = MFT.BYCOMMAND,
                        Label = commandInfo.Label,
                        UID = uid
                    });
                }
            }

            return builder;
        }
        
        private void HandleFolderAction(uint action, string path)
        {
            switch (action)
            {
                case (uint)CommonContextMenuItem.Paste:
                    _fileWorker.PasteFromClipboard(path);
                    break;
                case (uint)CommonContextMenuItem.Properties:
                    _desktopManager.IsOverlayOpen = false;
                    _commandService.InvokeCommand("ShowFileProperties", ("Path", path));
                    break;
                default:
                    // handle Roda actions
                    if (ContextMenuCommandUIDs.TryGetValue(action, out string identifier) && identifier == MakeFeatureDesktopCommand)
                    {
                        // Roda addition (7 Dec 2026, 2167B): the kinds, for the screen under the pointer when the menu opened
                        System.Drawing.Point at = _menuPoint;
                        _rodaApplication.Dispatch(() => FeatureScreens.OpenMakeMenuAt?.Invoke(at.X, at.Y));
                        break;
                    }
                    if (identifier != null)
                    {
                        _desktopManager.IsOverlayOpen = false;
                        _commandService.InvokeCommand(identifier, ("Path", path));
                        break;
                    }
                    // must be "New" menu
                    _rodaApplication.Dispatch(() =>
                    {
                        if (_desktopManager.IsOverlayOpen)
                        {
                            _desktopManager.DesktopOverlayWindow.Activate();
                        }
                        else
                        {
                            Activate();
                        }
                    });
                    // watch for new file to be created so we can perform an action
                    _desktopManager.DesktopLocation.Files.CollectionChanged += ShellNew_FileCreated;
                    break;
            }
        }

        private void ShellNew_FileCreated(object sender, NotifyCollectionChangedEventArgs e)
        {
            // file was created due to usage of the shell new menu
            _rodaApplication.Dispatch(() =>
            {
                _desktopManager.DesktopLocation.Files.CollectionChanged -= ShellNew_FileCreated;

                _desktopManager.DesktopIconsControl.RenameNewIcon = true;
            });
        }
        #endregion

        #region Drop
        private bool isDropMove;
        private void RodaDesktopWindow_DragOver(object sender, DragEventArgs e)
        {
            if (_desktopManager.DesktopLocation != null && _desktopManager.DesktopLocation.IsFileSystem && (e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(typeof(ShellItem))))
            {
                if ((e.KeyStates & DragDropKeyStates.RightMouseButton) != 0)
                {
                    e.Effects = DragDropEffects.Copy;
                    isDropMove = false;
                }
                else if ((e.KeyStates & DragDropKeyStates.LeftMouseButton) != 0)
                {
                    if ((e.KeyStates & DragDropKeyStates.ControlKey) != 0)
                    {
                        e.Effects = DragDropEffects.Copy;
                        isDropMove = false;
                    }
                    else
                    {
                        e.Effects = DragDropEffects.Move;
                        isDropMove = true;
                    }
                }
            }
            else
            {
                e.Effects = DragDropEffects.None;
                isDropMove = false;
            }

            e.Handled = true;
        }

        private void RodaDesktopWindow_Drop(object sender, DragEventArgs e)
        {
            string[] fileNames = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (e.Data.GetDataPresent(typeof(ShellItem)) && e.Data.GetData(typeof(ShellItem)) is ShellItem dropData)
            {
                fileNames = new[] { dropData.Path };
            }

            if (fileNames != null && _desktopManager.DesktopLocation != null && _fileWorker != null)
            {
                if (isDropMove) FileInUse.Move(fileNames, _desktopManager.DesktopLocation.Path);
                else _fileWorker.PerformOperation(FileOperation.Copy, fileNames, _desktopManager.DesktopLocation.Path);

                e.Handled = true;
            }
        }
        #endregion

        #region INotifyPropertyChanged
        public event PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string propertyName = "")
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
        #endregion
    }
}