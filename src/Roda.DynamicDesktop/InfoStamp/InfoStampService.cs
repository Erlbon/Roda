using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Microsoft.Win32;
using Roda.Common;
using Roda.InfoStamp;
using WinForms = System.Windows.Forms;

namespace Roda.DynamicDesktop.InfoStamp
{
    /// <summary>
    /// Roda's info stamp (2002C, cards 2015-2025). Keeps the facts up to date at each row's own pace (2021B), draws one stamp
    /// on each ticked screen (2020C) at the chosen spot (2017D), in Roda's desktop window under the icons when Roda's
    /// desktop is on, else in a small window of its own in Windows' desktop layer (2019A). A row that turns red gives one
    /// action-centre alert (2016B). While it is on, W11PPI's info panel is asked to step aside (2025D, W11ppiHandover).
    /// Everything it changes outside Roda is logged and shown: the file in the user's folder, the clean wallpaper put
    /// back once, the task switched off (only by the user's click, with administrator rights).
    /// 7 Dec 2026 (cards 2325-2339): the CPU, memory and temperatures every 5 seconds (2337A, 2338B); the header with the
    /// user (2339B); and the guard that never lets W11PPI's panel and the stamp show together (2325C, CheckPanel).
    /// </summary>
    public sealed class InfoStampService : IDisposable
    {
#if RODAPE
        private const bool Pe = true;
#else
        private const bool Pe = false;
#endif

        /// <summary>The running service (one per Roda), for the desktop window and the settings page.</summary>
        public static InfoStampService Current { get; private set; }

        /// <summary>
        /// Posts an action-centre alert: key, title, message, red (else blue), button text (or null), button action.
        /// Set by Roda at start (the action centre lives in another part of Roda); null in RodaPE.
        /// </summary>
        public static Func<string, string, string, bool, string, Action, bool> PostAlert { get; set; }

        /// <summary>Opens Roda's settings at the desktop page (set by the desktop manager).</summary>
        public Action OpenSettings { get; set; }

        private readonly Settings _settings;
        private readonly StampReader _reader;
        private readonly StampFacts _facts = new StampFacts();
        private readonly RedWatch _redWatch = new RedWatch();
        private readonly object _readLock = new object();
        private readonly DispatcherTimer _quickTimer;
        private readonly DispatcherTimer _slowTimer;
        private readonly DispatcherTimer _netDebounce;
        private readonly DispatcherTimer _loadTimer;
        private readonly DispatcherTimer _guardTimer;
        private readonly string _markerPath;
        private readonly string _w11ppiCache;
        private DateTime _onSince;
        private bool _steppedBack;   // 2325C: W11PPI's panel is drawing, so the stamp is not shown

        private Canvas _desktopLayer;                     // the layer in Roda's desktop window, when there is one
        private Func<double> _desktopDpi;
        private readonly Dictionary<string, InfoStampView> _layerViews = new Dictionary<string, InfoStampView>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, InfoStampWindow> _ownWindows = new Dictionary<string, InfoStampWindow>(StringComparer.OrdinalIgnoreCase);
        private List<StampRow> _rows = new List<StampRow>();
        private bool _running;
        private bool _haveSlow;
        private bool _disposed;

        public InfoStampService(Settings settings)
        {
            _settings = settings;
            string full = RodaVersionFull();
            _reader = new StampReader(ShortVersion(full), full);
            _markerPath = W11ppiHandover.MarkerPath(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            _w11ppiCache = W11ppiHandover.W11ppiCacheFolder(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            _loadTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _loadTimer.Tick += (s, e) => RefreshLoad();
            _guardTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _guardTimer.Tick += (s, e) => CheckPanel();
            _quickTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            _quickTimer.Tick += (s, e) => Refresh(slow: false);
            _slowTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(10) };
            _slowTimer.Tick += (s, e) => Refresh(slow: true);
            _netDebounce = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _netDebounce.Tick += (s, e) => { _netDebounce.Stop(); Refresh(slow: false); };
            Current = this;
        }

        // ------------------------------------------------------------------ on and off

        /// <summary>At Roda's start: decides the first default once (2022C), then starts if on.</summary>
        public void Start()
        {
            if (_settings.InfoStampOn == null)
            {
                PanelState state = PanelStateNow();
                bool on = W11ppiHandover.DefaultOn(Pe, state);
                ShellLogger.Info($"InfoStamp: first start, W11PPI's panel {state}: the stamp is {(on ? "on" : "off")} (2022C)");
                _settings.InfoStampOn = on;
            }
            _settings.PropertyChanged += Settings_PropertyChanged;
            if (_settings.InfoStampOn == true) Run();
        }

        private void Run()
        {
            if (_running) return;
            _running = true;
            ShellLogger.Info("InfoStamp: on");
            _onSince = DateTime.Now;
            _steppedBack = false;
            StepW11ppiAside();
            SystemLoad.Instance.Acquire();
            _quickTimer.Start();
            _slowTimer.Start();
            _loadTimer.Start();
            if (!Pe) _guardTimer.Start();
            NetworkChange.NetworkAddressChanged += NetworkChanged;
            NetworkChange.NetworkAvailabilityChanged += NetworkChanged;
            SystemEvents.PowerModeChanged += PowerModeChanged;
            Refresh(slow: true);
        }

        private void Stop()
        {
            if (!_running) return;
            _running = false;
            ShellLogger.Info("InfoStamp: off; W11PPI's panel may come back");
            SystemLoad.Instance.Release();
            _quickTimer.Stop();
            _slowTimer.Stop();
            _loadTimer.Stop();
            _guardTimer.Stop();
            _netDebounce.Stop();
            NetworkChange.NetworkAddressChanged -= NetworkChanged;
            NetworkChange.NetworkAvailabilityChanged -= NetworkChanged;
            SystemEvents.PowerModeChanged -= PowerModeChanged;
            W11ppiHandover.RemoveMarker(_markerPath);
            ClearViews();
        }

        private void Settings_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            Dispatcher ui = System.Windows.Application.Current?.Dispatcher;
            if (ui == null) return;
            switch (e?.PropertyName)
            {
                case nameof(Settings.InfoStampOn):
                    ui.BeginInvoke(new Action(() => { if (_settings.InfoStampOn == true) Run(); else Stop(); }));
                    break;
                case nameof(Settings.InfoStampHiddenRows):
                case nameof(Settings.InfoStampScreens):
                case nameof(Settings.InfoStampSpot):
                case nameof(Settings.Theme):
                case nameof(Settings.SeeThroughSteps):
                    // after the theme service has loaded the new theme's colours
                    ui.BeginInvoke(new Action(Render), DispatcherPriority.Background);
                    break;
            }
        }

        // ------------------------------------------------------------------ W11PPI's panel (2025D)

        /// <summary>What W11PPI's panel does on this PC now (reads only).</summary>
        public static PanelState PanelStateNow()
        {
            if (Pe) return PanelState.None;
            TaskInfo task = TaskInfo.Read(W11ppiHandover.TaskName);
            string script = Path.Combine(W11ppiHandover.W11ppiFolder(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)), "Show-Info.ps1");
            string text = null;
            try { if (File.Exists(script)) text = File.ReadAllText(script); } catch (Exception) { }
            return W11ppiHandover.StateOf(task.Exists, task.Enabled, W11ppiHandover.ScriptKnowsRoda(text));
        }

        private void StepW11ppiAside()
        {
            if (Pe) return;
            // C: the file in the user's own folder; a W11PPI that knows it draws nothing while this Roda runs
            if (W11ppiHandover.WriteMarker(_markerPath, Environment.ProcessId, Process.GetCurrentProcess().ProcessName, DateTime.Now))
                ShellLogger.Info($"InfoStamp: wrote {_markerPath} (W11PPI's panel steps aside for this user while Roda runs)");

            Task.Run(PanelStateNow).ContinueWith(t =>
            {
                if (t.IsFaulted || !_running) return;
                StepAsideFor(t.Result);
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void StepAsideFor(PanelState state)
        {
            if (state == PanelState.None) return;

            // the wallpaper Windows shows may be W11PPI's copy with its panel burned in: the clean picture goes back once
            string cache = W11ppiHandover.W11ppiCacheFolder(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            string current = CurrentWallpaper();
            string clean = Path.Combine(cache, "base.jpg");
            if (W11ppiHandover.IsPanelPicture(current, cache) && File.Exists(clean))
            {
                ShellLogger.Info($"InfoStamp: the wallpaper was W11PPI's panel picture {current}; set back to its clean picture {clean}");
                Wallpaper.WindowsWallpaper.SetBack(clean, null, null);
                Alert("stamp:w11ppi-picture", "The info stamp took over from W11PPI's panel",
                    $"The wallpaper was W11PPI's copy with its old panel drawn in; Roda set it back to the clean picture ({clean}).",
                    false, null, null);
            }

            if (state == PanelState.RunsOld)
            {
                // A: this W11PPI was deployed before it knew Roda's file, so it would draw its panel over the wallpaper again
                Alert("stamp:w11ppi-old", "W11PPI's info panel will draw over the wallpaper again",
                    "This PC's W11PPI does not know Roda's info stamp yet. Switching its panel off asks for administrator rights and is for every user on this PC; " +
                    "\"Give the panel back to W11PPI\" in Roda's desktop settings, or removing Roda, switches it on again.",
                    false, "Switch W11PPI's panel off", SwitchOffAndComeBack);   // 8 Dec 2026: was a bare switch with no answer
            }
        }

        /// <summary>
        /// 2325C (7 Dec 2026): never both. Every 30 seconds: if W11PPI has drawn its panel since the stamp came on, it did
        /// not see Roda's file (e.g., when Roda is started from inside a packaged app whose writes to
        /// AppData go to that app's own folder). The stamp then steps back at once, so the two are never shown together, and
        /// one alert says why and offers to switch W11PPI's panel off for the PC; once that is done, the stamp comes back.
        /// It also comes back by itself when W11PPI has stopped drawing (W11ppiHandover.PanelGone). Roda does not touch the
        /// wallpaper here: W11PPI would only draw again, and the two would fight.
        /// </summary>
        private void CheckPanel()
        {
            if (!_running || Pe) return;
            DateTime? newest = W11ppiHandover.NewestPanelPicture(_w11ppiCache);
            if (!_steppedBack && W11ppiHandover.PanelDrawnSince(newest, _onSince))
            {
                _steppedBack = true;
                string why = PackagedProcess()
                    ? $" Roda was started from inside another app, so its note to W11PPI ({_markerPath}) went to that app's own folder, where W11PPI cannot see it."
                    : $" W11PPI did not see Roda's note to it ({_markerPath}).";
                ShellLogger.Warning($"InfoStamp: W11PPI drew its panel at {newest:HH:mm:ss} although the stamp is on; the stamp steps back (2325C).{why}");
                ClearViews();
                string drewAt = newest.Value.ToString("HH:mm");
                Alert("stamp:w11ppi-drawing", "W11PPI's info panel is on the wallpaper, so Roda's stamp has stepped back",
                    $"W11PPI's panel drew over the wallpaper at {drewAt} although Roda's stamp is on.{why}" +
                    " Roda's stamp stays hidden until the panel stops, so that the two do not show together. You can switch W11PPI's panel off for every user on this PC. Windows then asks for administrator rights, " +
                    "and the stamp comes back. To undo it, use \"Give the panel back to W11PPI\" in Roda's desktop settings.",
                    false, "Switch W11PPI's panel off", SwitchOffAndComeBack);
            }
            else if (_steppedBack && W11ppiHandover.PanelGone(newest, DateTime.Now, CurrentWallpaper(), _w11ppiCache))
            {
                ShellLogger.Info("InfoStamp: W11PPI's panel has stopped drawing; the stamp comes back (2325C)");
                ComeBack();
            }
        }

        /// <summary>
        /// Both alerts' "Switch W11PPI's panel off". 8 Dec 2026: off the UI thread, and it always answers: when it did not
        /// work, an alert says why and offers to try again (on a real PC the button seemed to do nothing).
        /// </summary>
        private void SwitchOffAndComeBack()
        {
            string problem = null;
            Task.Run(() => SwitchW11ppiPanel(false, out problem)).ContinueWith(t =>
            {
                if (!_running) return;
                if (!t.Result)
                {
                    if (problem == null) return;   // answered No to Windows' question: nothing to report
                    Alert("stamp:w11ppi-switch", "W11PPI's panel was not switched off", problem, false, "Try again", SwitchOffAndComeBack);
                    return;
                }
                Alert("stamp:w11ppi-switch", "W11PPI's panel is switched off",
                    "For every user on this PC. \"Give the panel back to W11PPI\" in Roda's desktop settings, or removing Roda, switches it on again.",
                    false, null, null);
                // the panel's picture may still be the wallpaper: its clean picture goes back once, as when the stamp came on
                string clean = Path.Combine(_w11ppiCache, "base.jpg");
                string current = CurrentWallpaper();
                if (W11ppiHandover.IsPanelPicture(current, _w11ppiCache) && File.Exists(clean))
                {
                    ShellLogger.Info($"InfoStamp: W11PPI's panel is off; the wallpaper {current} set back to its clean picture {clean}");
                    Wallpaper.WindowsWallpaper.SetBack(clean, null, null);
                }
                ComeBack();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void ComeBack()
        {
            _steppedBack = false;
            _onSince = DateTime.Now;
            Render();
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetCurrentPackageFullName(ref int length, System.Text.StringBuilder name);

        /// <summary>True when this Roda runs inside an app package (started from such an app): its AppData writes are redirected.</summary>
        private static bool PackagedProcess()
        {
            try
            {
                int length = 0;
                const int AppModelErrorNoPackage = 15700;
                return GetCurrentPackageFullName(ref length, null) != AppModelErrorNoPackage;
            }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// A: switches W11PPI's panel task off or on for the whole PC, with administrator rights: runs this Roda.exe with
        /// "/w11ppi-panel off" (or "on"), which Windows asks about first. Returns false when it did not start.
        /// </summary>
        public static bool SwitchW11ppiPanel(bool on) => SwitchW11ppiPanel(on, out _);

        /// <summary>As above; <paramref name="problem"/> says in plain words why it did not work (null when it did, or when
        /// Windows' administrator question was answered No).</summary>
        public static bool SwitchW11ppiPanel(bool on, out string problem)
        {
            problem = null;
            try
            {
                // 3402: an administrator runs only the Roda.exe in %ProgramFiles%\Roda\Roda that only administrators can change
                var copy = ProtectedFolder.EnsureAsync("roda", ProtectedFolder.RunningTag).GetAwaiter().GetResult();
                string exe = ProtectedFolder.ProgramToElevate(copy, "roda", "Roda.exe", Environment.ProcessPath, out problem);
                if (exe == null)
                {
                    if (problem == null) ShellLogger.Info("InfoStamp: W11PPI's panel was not switched: the administrator question was answered No");
                    else
                    {
                        ShellLogger.Warning($"InfoStamp: W11PPI's panel was not switched: no protected copy of Roda: {problem}");
                        problem = "Roda could not make the protected copy that administrator rights need: " + problem;
                    }
                    return false;
                }
                if (copy.Folder == null)
                    ShellLogger.Warning("InfoStamp: this Roda has no release on GitHub to check a protected copy against; the switch runs Roda.exe from Roda's own folder");
                ShellLogger.Info($"InfoStamp: asking for administrator rights to switch W11PPI's panel {(on ? "on" : "off")} ({exe} /w11ppi-panel {(on ? "on" : "off")})");
                using Process p = Process.Start(new ProcessStartInfo(exe, "/w11ppi-panel " + (on ? "on" : "off")) { UseShellExecute = true, Verb = "runas" });
                if (p == null) { problem = "Windows did not start the switch."; return false; }
                if (!p.WaitForExit(30000)) { problem = "The switch did not finish within 30 seconds."; }
                else if (p.ExitCode != 0) { problem = W11ppiHandover.SwitchProblem(p.ExitCode); }
                if (problem != null) ShellLogger.Warning($"InfoStamp: W11PPI's panel was not switched: {problem}");
                return problem == null;
            }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                ShellLogger.Info("InfoStamp: W11PPI's panel was not switched: the administrator question was answered No");
                return false;
            }
            catch (Exception ex)
            {
                problem = "Could not start the switch: " + ex.Message;
                ShellLogger.Warning($"InfoStamp: W11PPI's panel was not switched: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Posts an alert; while the action centre is not there yet (Roda is still starting), tries again every five
        /// seconds for a minute.
        /// </summary>
        private static void Alert(string key, string title, string message, bool red, string actionText, Action act)
        {
            if (PostAlert == null) return;
            AlertRetry.Post(() => PostAlert(key, title, message, red, actionText, act));
        }

        /// <summary>
        /// The picture Windows shows, asked of Windows itself (the day cycle's WindowsWallpaper.Current, IDesktopWallpaper):
        /// Windows 11 does not always write the registry's WallPaper value (e.g., it can still name W11PPI's
        /// clean picture while W11PPI's panel picture was up).
        /// </summary>
        private static string CurrentWallpaper() => Wallpaper.WindowsWallpaper.Current();

        private string _placementWallpaper;
        private DateTime _placementWallpaperAt;

        // The stamp is drawn every 5 seconds and each ask of Windows is a COM activation: once a minute is soon enough
        // for the spot to follow a new picture.
        private string WallpaperForPlacement()
        {
            if (DateTime.UtcNow - _placementWallpaperAt > TimeSpan.FromMinutes(1))
            {
                _placementWallpaper = CurrentWallpaper();
                _placementWallpaperAt = DateTime.UtcNow;
            }
            return _placementWallpaper;
        }

        // ------------------------------------------------------------------ the facts (2021B)

        private void NetworkChanged(object sender, EventArgs e)
        {
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() => { _netDebounce.Stop(); _netDebounce.Start(); }));
        }

        private void PowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume) System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() => Refresh(slow: true)));
        }

        private void Refresh(bool slow)
        {
            if (!_running) return;
            Task.Run(() =>
            {
                lock (_readLock)
                {
                    _reader.ReadQuick(_facts);
                    if (slow || !_haveSlow)
                    {
                        _reader.ReadSlow(_facts);
                        _reader.ReadLoad(_facts);
                        _haveSlow = true;
                    }
                    return StampRows.Build(_facts, DateTime.Now, Pe);
                }
            }).ContinueWith(t =>
            {
                if (t.IsFaulted || !_running) return;
                _rows = t.Result;
                Render();
                AlertNewlyRed();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

#if !RODAPE
        /// <summary>1982C: the readings the stamp has now, for Roda's MCP server; null while the stamp is off or has not
        /// read yet. Nothing is read for the call. Throws TimeoutException when a reading is under way and takes long.</summary>
        public HardwareReading HardwareNow()
        {
            if (!_running || !_haveSlow) return null;
            if (!System.Threading.Monitor.TryEnter(_readLock, 500)) throw new TimeoutException();
            try
            {
                StampFacts f = _facts;
                return new HardwareReading(f.Cpu, f.CpuCores, f.CpuThreads, f.CpuLoad * 100, f.CpuTemperature,
                    f.Graphics, f.GpuTemperature, f.GpuMemoryTotalBytes, f.GpuMemoryUsedBytes,
                    f.MemoryTotalBytes, f.MemoryFreeBytes, f.Uptime?.TotalSeconds,
                    f.Disks.Select(d => new DiskReading(d.Name, d.FreeBytes, d.SizeBytes)).ToList(),
                    f.Drives.Select(d => new DriveReading(d.Name, d.SizeBytes, d.Health, d.Temperature)).ToList());
            }
            finally { System.Threading.Monitor.Exit(_readLock); }
        }
#endif

        /// <summary>2337A, 2338B: every 5 seconds, the CPU's load, the memory and the temperatures, and the stamp redrawn.</summary>
        private void RefreshLoad()
        {
            if (!_running || !_haveSlow) return;
            Task.Run(() =>
            {
                lock (_readLock)
                {
                    _reader.ReadLoad(_facts);
                    return StampRows.Build(_facts, DateTime.Now, Pe);
                }
            }).ContinueWith(t =>
            {
                if (t.IsFaulted || !_running) return;
                _rows = t.Result;
                Render();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private List<StampRow> VisibleRows() => StampRows.Visible(_rows, StampRows.HiddenKinds(_settings.InfoStampHiddenRows));

        private void AlertNewlyRed()
        {
            foreach (StampRow r in _redWatch.NewlyRed(VisibleRows()))
            {
                ShellLogger.Info($"InfoStamp: red row {RedWatch.AlertTitle(r)}");
                Alert(RedWatch.AlertKey(r), RedWatch.AlertTitle(r), "From the info stamp on the desktop.", true, null, null);
            }
        }

        // ------------------------------------------------------------------ drawing (2017D 2019A 2020C)

        /// <summary>Roda's desktop window was made: the stamp moves into its layer.</summary>
        public void AttachDesktop(Canvas layer, Func<double> dpiScale)
        {
            ClearViews();
            _desktopLayer = layer;
            _desktopDpi = dpiScale;
            if (_running) Render();
        }

        /// <summary>Roda's desktop window is going: the stamp gets its own windows (if still on).</summary>
        public void DetachDesktop(Canvas layer)
        {
            if (_desktopLayer != layer) return;
            ClearViews();
            _desktopLayer = null;
            _desktopDpi = null;
            if (_running && !_disposed) Render();
        }

        /// <summary>Screens or work areas changed.</summary>
        public void Layout()
        {
            if (_running) Render();
        }

        private void Render()
        {
            if (!_running || _disposed) return;
            if (_steppedBack)
            {
                ClearViews();   // 2325C: W11PPI's panel is drawing
                return;
            }
            List<StampRow> rows = VisibleRows();
            StampSpot setting = StampPlacement.ParseSpot(_settings.InfoStampSpot);
            StampSpot spot = StampPlacement.Resolve(setting, setting == StampSpot.Auto ? WallpaperForPlacement() : null);
            string title = StampRows.Title(_facts.HostName == null ? null : _facts, StampRows.HiddenKinds(_settings.InfoStampHiddenRows));
            var wanted = WinForms.Screen.AllScreens.Where(s => StampPlacement.ShowOn(s.DeviceName, s.Primary, _settings.InfoStampScreens)).ToList();
            var names = new HashSet<string>(wanted.Select(s => s.DeviceName), StringComparer.OrdinalIgnoreCase);

            if (_desktopLayer != null)
            {
                foreach (string gone in _layerViews.Keys.Where(k => !names.Contains(k)).ToList())
                {
                    _desktopLayer.Children.Remove(_layerViews[gone]);
                    _layerViews.Remove(gone);
                }
                double dpi = _desktopDpi?.Invoke() ?? 1.0;
                foreach (WinForms.Screen s in wanted)
                {
                    if (!_layerViews.TryGetValue(s.DeviceName, out InfoStampView view))
                    {
                        view = new InfoStampView();
                        _layerViews[s.DeviceName] = view;
                        _desktopLayer.Children.Add(view);
                    }
                    view.Show(title, rows);
                    view.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    var vs = WinForms.SystemInformation.VirtualScreen;
                    var wa = s.WorkingArea;
                    var area = new StampRect((wa.X - vs.X) / dpi, (wa.Y - vs.Y) / dpi, wa.Width / dpi, wa.Height / dpi);
                    StampRect at = StampPlacement.Place(spot, area, view.DesiredSize.Width, view.DesiredSize.Height);
                    Canvas.SetLeft(view, at.X);
                    Canvas.SetTop(view, at.Y);
                }
            }
            else
            {
                foreach (string gone in _ownWindows.Keys.Where(k => !names.Contains(k)).ToList())
                {
                    _ownWindows[gone].CloseNow();
                    _ownWindows.Remove(gone);
                }
                foreach (WinForms.Screen s in wanted)
                {
                    if (!_ownWindows.TryGetValue(s.DeviceName, out InfoStampWindow w))
                    {
                        w = new InfoStampWindow(this);
                        _ownWindows[s.DeviceName] = w;
                    }
                    w.ShowStamp(title, rows, s, spot);
                }
            }
        }

        private void ClearViews()
        {
            if (_desktopLayer != null)
            {
                foreach (InfoStampView v in _layerViews.Values) _desktopLayer.Children.Remove(v);
            }
            _layerViews.Clear();
            foreach (InfoStampWindow w in _ownWindows.Values) w.CloseNow();
            _ownWindows.Clear();
        }

        // ------------------------------------------------------------------ the right-click menu (2023B)

        /// <summary>
        /// A right-click on Roda's desktop: when it is on a stamp, the stamp's menu opens and true is returned (the
        /// desktop's own menu does not). <paramref name="positionIn"/> gives the click in an element's coordinates.
        /// </summary>
        public bool TryOpenMenu(Func<IInputElement, Point> positionIn)
        {
            foreach (InfoStampView v in _layerViews.Values)
            {
                Point p = positionIn(v);
                if (p.X >= 0 && p.Y >= 0 && p.X < v.ActualWidth && p.Y < v.ActualHeight)
                {
                    OpenMenu(v, p);
                    return true;
                }
            }
            return false;
        }

        internal void OpenMenu(InfoStampView view, Point at)
        {
            StampRow row = view.RowAt(at);
            var menu = new ContextMenu { PlacementTarget = view };
            menu.Items.Add(Item("Copy all", () => Copy(view.AsText())));
            var copyRow = Item("Copy this row", () => Copy(row?.CopyText ?? ""));
            copyRow.IsEnabled = row != null;
            menu.Items.Add(copyRow);
            menu.Items.Add(new Separator());
            menu.Items.Add(Item("Hide the stamp", () => _settings.InfoStampOn = false));
            menu.Items.Add(Item("Stamp settings...", () => OpenSettings?.Invoke()));
            menu.IsOpen = true;
        }

        private static MenuItem Item(string header, Action act)
        {
            var m = new MenuItem { Header = header };
            m.Click += (s, e) => act();
            return m;
        }

        private static void Copy(string text)
        {
            if (!Roda.Common.ClipboardWrite.TrySetText(text ?? ""))
                ShellLogger.Warning("InfoStamp: copy failed because the clipboard stayed busy.");
        }

        /// <summary>Roda's full version, with the source hash .NET adds ("0.4.605+b12c0edb60"), for Copy (2334A).</summary>
        private static string RodaVersionFull()
        {
            Assembly a = Assembly.GetEntryAssembly();
            string v = a?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? a?.GetName().Version?.ToString();
            return string.IsNullOrEmpty(v) ? null : v;
        }

        /// <summary>The version as the stamp shows it, without the source hash.</summary>
        private static string ShortVersion(string full)
        {
            if (string.IsNullOrEmpty(full)) return null;
            int plus = full.IndexOf('+');
            return plus > 0 ? full.Substring(0, plus) : full;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _settings.PropertyChanged -= Settings_PropertyChanged;
            Stop();
            _reader.Dispose();
            _disposed = true;
            if (Current == this) Current = null;
        }
    }
}
