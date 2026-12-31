using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.ObjectModel;
using Roda.Infrastructure.Services;
using ManagedShell;
using ManagedShell.AppBar;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.SupportingClasses;
using ManagedShell.ShellFolders;
using Microsoft.Extensions.Logging;
using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Media;
using NativeMethods = ManagedShell.Interop.NativeMethods;

namespace Roda.DynamicDesktop.Services
{
    public class DesktopManager : IDesktopManager, INotifyPropertyChanged, IDisposable
    {
        public bool IsEnabled => _settings.EnableDesktop && !GroupPolicyHelper.NoDesktop;

        public Desktop DesktopWindow { get; private set; }

        public DesktopOverlay DesktopOverlayWindow { get; private set; }

        public ShellWindow ShellWindow { get; private set; }

        private NewWindowsOnTop _newOnTop;

        private bool _isOverlayOpen;
        private bool _isOverlayClosing;
        private int _renderOverlayFrames;
        private HotKey _overlayHotKey;
        private IWindowManager _windowManager;
        private readonly ShellManager _shellManager;
        private readonly IRodaApplication _rodaApplication;
        private readonly ILogger<DesktopManager> _logger;
        private readonly ICommandService _commandService;
        private readonly Settings _settings;

        public DesktopIcons DesktopIconsControl { get; private set; }

        public NavigationManager NavigationManager { get; private set; }

        public bool IsOverlayOpen
        {
            get => _isOverlayOpen;
            set
            {
                if (_isOverlayOpen == value || _isOverlayClosing)
                    return;

                _isOverlayOpen = value;

                if (value)
                {
                    if (!OpenOverlay())
                    {
                        _isOverlayOpen = false;
                        return;
                    }
                }
                else
                {
                    CloseOverlay();
                }

                OnPropertyChanged();
            }
        }

        public bool AllowProgmanChild => ShellWindow == null && EnvironmentHelper.IsWindows8OrBetter; // doesn't work in win7 due to layered child window restrictions

        public ShellFolder DesktopLocation => DesktopIconsControl?.Location;

        public DesktopManager(ILogger<DesktopManager> logger, IRodaApplication rodaApplication, ShellManagerService shellManagerService, ICommandService commandService, IWindowManager windowManager, Settings settings)
        {
            // DesktopManager is always created on startup, regardless of desktop preferences
            // this allows for dynamic creation and destruction of the desktop per user preference
            _rodaApplication = rodaApplication;
            _shellManager = shellManagerService.ShellManager;
            _logger = logger;
            _commandService = commandService;
            _windowManager = windowManager;
            _settings = settings;

            _settings.PropertyChanged += Settings_PropertyChanged;
            _windowManager.DwmChanged += DwmChanged;

            // 2002C: the info stamp, whether or not Roda's desktop is on (without it, the stamp has windows of its own)
            _infoStamp = new InfoStamp.InfoStampService(_settings)
            {
                OpenSettings = () => _commandService.InvokeCommand("OpenRodaSettings", ("TabIdentifier", "infostamp"))   // 3010A: the stamp's card
            };
            _windowManager.ScreensChanged += ScreensChanged;
            _windowManager.TaskbarCreated += TaskbarCreated;
            _windowManager.WorkAreaChanged += WorkAreaChanged;

            // 1995D 1998B 2032: Roda's wheel wallpaper through the day. As the shell Roda's desktop draws it; beside
            // Explorer (or with no shell window) Windows shows it.
            Wheel = new Wallpaper.WheelWallpaperService(_settings, DayClock.Shared, EnvironmentHelper.IsAppRunningAsShell)
            {
                DrawsItself = () => ShellWindow != null,
                BackgroundType = () => WallpaperOfThisDesktop?.Kind ?? _settings.DesktopBackgroundType,
                Draw = path => DesktopWindow?.ShowWheel(),
                DrawSlides = () => DesktopWindow?.ShowSlides(),
                FullScreenApp = () => _shellManager.FullScreenHelper.FullScreenApps.Count > 0,
            };
#if !RODAPE
            // 4410A: from when the start is over; until then the start screen covers it
            if (!SafeMode.On)
                System.Windows.Application.Current.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,
                    new Action(() => Roda.Common.Loading.ScreenCurtain.Start(() => Desktop.ForCurtain(ShellWindow == null ? null : DesktopWindow, _settings.DesktopBackgroundType == Settings.SolidColour))));
#endif
        }

        private readonly InfoStamp.InfoStampService _infoStamp;
        private bool _infoStampStarted;

        /// <summary>Roda's wheel wallpaper (1995D 2032); the desktop window asks it for the picture to draw.</summary>
        public Wallpaper.WheelWallpaperService Wheel { get; }

        /// <summary>1852A: the wallpaper of the desktop Windows shows now, or null when it has none of its own (as the shell only: beside
        /// Explorer Windows keeps each desktop's picture).</summary>
        public DesktopWallpaper WallpaperOfThisDesktop => ShellWindow == null ? null : _settings.WallpaperOfDesktop(Roda.VirtualDesktops.DesktopService.Instance?.Current?.Id);

        // started once Roda's shell window is there (or is known not to come), so it knows who draws the picture
        private void StartWheel()
        {
#if RODAPE
            return;   // RodaPE ships no wheel pictures (1999A is the installer's); Ianitor's wallpaper stays
#endif
            try
            {
                Wheel.Start();
            }
            catch (Exception ex)
            {
                _logger.LogError($"WheelWallpaper: could not start: {ex.Message}");
            }
        }

        public void Initialize()
        {
            if (!_infoStampStarted)
            {
                _infoStampStarted = true;
                try
                {
                    _infoStamp.Start();
                }
                catch (Exception ex)
                {
                    _logger.LogError($"InfoStamp: could not start: {ex.Message}");
                }
            }

            if (!IsEnabled && !EnvironmentHelper.IsAppRunningAsShell)
            {
                StartWheel();
                return;
            }

            ToggleDesktopIcons(false);
            CreateShellWindow();
            try
            {
                CreateDesktopBrowser();
                CreateDesktopWindow();
            }
            catch (Exception ex)
            {
                // 12 Dec 2026, card 2824: a desktop that fails while starting (a broken wallpaper file, say) is taken
                // down again, so nothing half-made stays on the screen, and Explorer's icons come back where Explorer
                // runs. Roda's shell window stays: as the shell, Roda needs it with or without a desktop. The caller
                // (the start's own guard) is told, and carries on without the desktop.
                _logger.LogError(ex, "Desktop: could not start; it is left off for this run: {Message}", ex.Message);
                try
                {
                    DestroyDesktopBrowser();
                    DestroyDesktopWindow();
                    ToggleDesktopIcons(true);
                }
                catch (Exception tidy)
                {
                    _logger.LogError("Desktop: could not tidy up after the failed start: {Message}", tidy.Message);
                }
                StartWheel();
                throw;
            }
            StartWheel();
        }

        private void CreateDesktopBrowser()
        {
            if (!IsEnabled)
                return;

            if (NavigationManager == null)
            {
                NavigationManager = new NavigationManager();
            }

            if (DesktopIconsControl == null)
            {
                DesktopIconsControl = new DesktopIcons(this, _commandService, _settings);
            }

            RegisterHotKey();

            ConfigureDesktopBrowser();
        }

        private void CreateDesktopWindow()
        {
            if (DesktopWindow != null)
                return;

            DesktopWindow = new Desktop(this, _rodaApplication, _shellManager.FullScreenHelper, _commandService, _settings);
            DesktopWindow.Show();
        }

        // Roda change (6 Dec 2026, the owner: "get it the hell out"): Cairo's desktop navigation toolbar (back, up, home,
        // browse, forward over the desktop) is deleted, with its Settings tick. The desktop always shows the Desktop
        // folder; a folder opened on it opens in a window.

        private void DestroyDesktopBrowser()
        {
            DesktopOverlayWindow?.Close();
            DesktopOverlayWindow = null;
            NavigationManager = null;

            // remove desktop icons control
            DesktopWindow?.grid.Children.Clear();

            DesktopIconsControl = null;

            UnregisterHotKey();
        }

        private void DestroyDesktopWindow()
        {
            if (DesktopWindow == null)
                return;

            DesktopWindow.grid.Children.Clear();

            DesktopWindow.AllowClose = true;
            DesktopWindow.Close();

            DesktopWindow = null;
        }

        private void TeardownDesktop()
        {
            DestroyDesktopBrowser();
            DestroyDesktopWindow();
            DestroyShellWindow();
            ShellHelper.ToggleDesktopIcons(true);   // not through ToggleDesktopIcons: the setting is already off here (3499)
        }

        private void ToggleDesktopIcons(bool enable)
        {
            if (IsEnabled)
                ShellHelper.ToggleDesktopIcons(enable);
        }

        private void RegisterHotKey()
        {
            if (IsEnabled && _settings.EnableDesktopOverlayHotKey && _overlayHotKey == null)
            {
                _overlayHotKey = HotKeyManager.RegisterHotKey(_settings.DesktopOverlayHotKey, OnShowDesktop, Roda.Common.Localization.DisplayString.sKeys_DesktopOverlay);
            }
        }

        private void UnregisterHotKey()
        {
            _overlayHotKey?.Unregister();
            _overlayHotKey?.Dispose();
            _overlayHotKey = null;
        }

        public void ConfigureDesktop()
        {
            if (DesktopWindow != null)
            {
                if (ShellWindow != null || AllowProgmanChild)
                {
                    // set the desktop window as a child of the shell window
                    NativeMethods.SetWindowLong(DesktopWindow.Handle, NativeMethods.WindowLongFlags.GWL_STYLE, (NativeMethods.GetWindowLong(DesktopWindow.Handle, NativeMethods.WindowLongFlags.GWL_STYLE) | (int)NativeMethods.WindowStyles.WS_CHILD) & ~unchecked((int)NativeMethods.WindowStyles.WS_OVERLAPPED));
                    NativeMethods.SetParent(DesktopWindow.Handle, ShellWindow?.Handle ?? WindowHelper.GetLowestDesktopChildHwnd());
                }

                ConfigureDesktopBrowser();
            }
            else
            {
                _logger.LogWarning("Attempted to configure desktop with uninitialized values");
            }
        }

        private void ConfigureDesktopBrowser()
        {
            if (DesktopWindow == null)
                return;

            if (DesktopIconsControl != null && DesktopOverlayWindow == null)
            {
                DesktopWindow.grid.Children.Add(DesktopIconsControl);
            }
        }

        public void ResetPosition(bool displayChanged)
        {
            ShellWindow?.SetSize();

            DesktopOverlayWindow?.ResetPosition();

            DesktopWindow?.ResetPosition();
            if (displayChanged) DesktopWindow?.ReloadBackground();   // made for the size and places of the screens
        }

        // a child of Explorer's desktop goes with it
        private void MakeDesktopWindowAgain()
        {
            if (DesktopWindow == null || !AllowProgmanChild) return;
            DestroyDesktopWindow();
            CreateDesktopWindow();
        }

        public Rect GetUsableDesktopRect()
        {
            Rect rect = new Rect();

            int top = SystemInformation.WorkingArea.Top;
            int bottom = SystemInformation.WorkingArea.Bottom;

            if (_settings.TaskbarMode != 0)
            {
                // special case, since work area is not reduced with this setting
                // this keeps the desktop from going beneath the TaskBar
                NativeMethods.Rect betweenBars = _shellManager.AppBarManager.GetWorkArea(AppBarScreen.FromPrimaryScreen(), false, false, IntPtr.Zero);
                top = Math.Max(top, betweenBars.Top);
                bottom = Math.Min(bottom, betweenBars.Bottom);
            }

            rect.X = SystemInformation.WorkingArea.Left;
            rect.Y = top;
            rect.Width = SystemInformation.WorkingArea.Width;
            rect.Height = bottom - top;

            return rect;
        }

        #region Shell window
        private void CreateShellWindow()
        {
            if (!EnvironmentHelper.IsAppRunningAsShell || ShellWindow != null)
                return;

            // create native shell window; we must pass a native window's handle to SetShellWindow
            ShellWindow = new ShellWindow();
            ShellWindow.WallpaperChanged += WallpaperChanged;
            ShellWindow.MessageReceived += AskInsteadOfClosing;
            Roda.Interop.TheDesktop.Own = ShellWindow.Handle;

            if (ShellWindow.IsShellWindow)
            {
                // we did it
                _logger.LogDebug("Successfully set as shell window");
            }
            else
            {
                // Windows keeps its shell window under all others, but its app host (WindowsAppsHost) holds that place
                ShellWindow.MessageReceived += StayAtBottom;
                ToBottom();
                _newOnTop = new NewWindowsOnTop(ToBottom);
            }
        }

        private void ToBottom() => NativeMethods.SetWindowPos(ShellWindow.Handle, (IntPtr)NativeMethods.WindowZOrder.HWND_BOTTOM, 0, 0, 0, 0,
            (int)(NativeMethods.SetWindowPosFlags.SWP_NOMOVE | NativeMethods.SetWindowPosFlags.SWP_NOSIZE | NativeMethods.SetWindowPosFlags.SWP_NOACTIVATE));

        /// <summary>A click brings a window to the front: for the desktop that would be in front of every open program.</summary>
        private static void StayAtBottom(ref Message m, ref bool handled)
        {
            if (m.Msg != (int)NativeMethods.WM.WINDOWPOSCHANGING) return;
            NativeMethods.WINDOWPOS position = NativeMethods.WINDOWPOS.FromMessage(m.LParam);
            if ((position.flags & NativeMethods.SetWindowPosFlags.SWP_NOZORDER) != 0) return;
            position.hwndInsertAfter = (IntPtr)NativeMethods.WindowZOrder.HWND_BOTTOM;
            position.UpdateMessage(m.LParam);
        }

        /// <summary>Alt+F4 with the keyboard on this window or a child of it: closed, it would take the desktop with it.</summary>
        private static void AskInsteadOfClosing(ref Message m, ref bool handled)
        {
            if (m.Msg != (int)NativeMethods.WM.SYSCOMMAND || ((int)m.WParam & 0xFFF0) != NativeMethods.SC_CLOSE) return;
            SystemPower.ShowShutdownConfirmation();
            handled = true;
        }

        private void DestroyShellWindow()
        {
            if (ShellWindow == null)
                return;

            _newOnTop?.Dispose();
            ShellWindow.WallpaperChanged -= WallpaperChanged;
            ShellWindow?.Dispose();
            ShellWindow = null;
            Roda.Interop.TheDesktop.Own = IntPtr.Zero;
        }
        #endregion

        #region Overlay
        private bool OpenOverlay()
        {
            if (DesktopOverlayWindow == null && DesktopWindow != null && DesktopIconsControl != null)
            {
                DesktopOverlayWindow = new DesktopOverlay(this);

                // create mask image to show while the icons control is rendered on the overlay window
                Image maskImage = new Image
                {
                    Source = DesktopIconsControl?.GenerateBitmap(DesktopWindow.grid)
                };

                // add the mask image to and show the overlay
                DesktopOverlayWindow.grid.Children.Add(maskImage);
                DesktopOverlayWindow.Show();
                DesktopOverlayWindow.BringToFront();
                DesktopOverlayWindow.Activate();

                // migrate the desktop icons control
                DesktopWindow.grid.Children.Clear();
                DesktopOverlayWindow.grid.Children.Add(DesktopIconsControl);

                // remove the mask image
                DesktopOverlayWindow.grid.Children.Remove(maskImage);
                return true;
            }

            if (DesktopOverlayWindow != null)
            {
                _logger.LogDebug("Desktop overlay already open, ignoring");
                return true;
            }

            _logger.LogWarning("Attempted to show desktop overlay using uninitialized properties");
            return false;
        }

        private void CloseOverlay()
        {
            if (DesktopOverlayWindow != null && DesktopWindow != null && DesktopIconsControl != null)
            {
                _isOverlayClosing = true;

                // create mask image to show while the icons control is rendered on the desktop window
                Image maskImage = new Image();
                maskImage.Source = DesktopIconsControl?.GenerateBitmap(DesktopOverlayWindow.grid);

                // add the mask image to the desktop
                DesktopWindow.grid.Children.Add(maskImage);

                // setup render callback to hide overlay and continue once image is rendered
                _renderOverlayFrames = 0;
                CompositionTarget.Rendering += CloseOverlay_CompositionTarget_Rendering;
            }
            else if (DesktopOverlayWindow == null)
            {
                _logger.LogDebug("Desktop overlay already closed, ignoring");
            }
            else
            {
                _logger.LogWarning("Attempted to close desktop overlay using uninitialized properties");
            }
        }

        public void ToggleOverlay()
        {
            IsOverlayOpen = !IsOverlayOpen;
        }

        private void CloseOverlay_CompositionTarget_Rendering(object sender, EventArgs e)
        {
            // runs once per frame during overlay close
            if (DesktopOverlayWindow == null || DesktopWindow == null)
            {
                CompositionTarget.Rendering -= CloseOverlay_CompositionTarget_Rendering;
                _isOverlayClosing = false;
                return;
            }

            // it generally takes 2 frames to render the mask image
            const int waitFrames = 2;

            if (_renderOverlayFrames == waitFrames)
            {
                // close the overlay window
                DesktopOverlayWindow.Close();

                // migrate the icons control to the desktop window
                DesktopOverlayWindow.grid.Children.Clear();
                DesktopWindow.grid.Children.Add(DesktopIconsControl);

                // once the control has been migrated, remove the mask image
                DesktopWindow.grid.Children.RemoveAt(0);

                // remove reference to the overlay window to allow GC
                DesktopOverlayWindow = null;

                // we're done here, stop this callback from executing again
                CompositionTarget.Rendering -= CloseOverlay_CompositionTarget_Rendering;

                _isOverlayClosing = false;
            }

            _renderOverlayFrames++;
        }
        #endregion

        #region Event handling
        private void WallpaperChanged(object sender, EventArgs e)
        {
            DesktopWindow?.ReloadBackground();
        }

        private void WorkAreaChanged(object sender, EventArgs e)
        {
            ResetPosition(false);
        }

        private void Settings_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e == null || string.IsNullOrWhiteSpace(e.PropertyName)) return;
            switch (e.PropertyName)
            {
                case "EnableDesktop":
                    if (EnvironmentHelper.IsAppRunningAsShell)
                    {
                        if (_settings.EnableDesktop)
                        {
                            CreateDesktopBrowser();
                        }
                        else
                        {
                            DestroyDesktopBrowser();
                        }
                    }
                    else
                    {
                        if (_settings.EnableDesktop)
                        {
                            Initialize();
                        }
                        else
                        {
                            TeardownDesktop();
                        }
                    }

                    break;
                case "EnableDesktopOverlayHotKey" when IsEnabled:
                    if (_settings.EnableDesktopOverlayHotKey)
                    {
                        RegisterHotKey();
                    }
                    else
                    {
                        UnregisterHotKey();
                    }

                    break;
                case "DesktopOverlayHotKey" when IsEnabled:
                    if (_settings.EnableDesktopOverlayHotKey)
                    {
                        UnregisterHotKey();
                        RegisterHotKey();
                    }

                    break;
            }
        }

        private void ScreensChanged(object sender, WindowManagerEventArgs e)
        {
            Wheel?.ScreensChanged();
            if (e.Reason == WindowManagerEventReason.DpiChange)
            {
                // treat dpi change as display change
                ResetPosition(true);
            }
            else
            {
                ResetPosition(e.DisplaysChanged);
            }
        }

        private void TaskbarCreated(object sender, EventArgs e) => MakeDesktopWindowAgain();

        // When we are a child of progman, we need to handle redrawing when DWM restarts
        private void DwmChanged(object sender, WindowManagerEventArgs e) => MakeDesktopWindowAgain();

        private void OnShowDesktop(HotKey hotKey)
        {
            _commandService.InvokeCommand("ToggleDesktopOverlay");
        }
        #endregion

        #region INotifyPropertyChanged
        public event PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string propertyName = "")
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
        #endregion

        public void Dispose()
        {
            CompositionTarget.Rendering -= CloseOverlay_CompositionTarget_Rendering;
            if (_settings != null)
            {
                _settings.PropertyChanged -= Settings_PropertyChanged;
            }
            if (_windowManager != null)
            {
                _windowManager.DwmChanged -= DwmChanged;
                _windowManager.ScreensChanged -= ScreensChanged;
                _windowManager.TaskbarCreated -= TaskbarCreated;
                _windowManager.WorkAreaChanged -= WorkAreaChanged;
            }

            TeardownDesktop();
            _infoStamp?.Dispose();
            Wheel?.Dispose();
        }
    }
}