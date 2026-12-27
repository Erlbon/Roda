#if !RODAPE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using ManagedShell.Common.Logging;
using Microsoft.Extensions.Hosting;
using Microsoft.Win32;
using Roda.Application.Interfaces;
using Roda.Common;
using Roda.VirtualDesktops;

namespace Roda.Services
{
    /// <summary>
    /// Roda addition (27 Dec 2026, 4279A): swipes with three and four fingers on a touchpad that do a Roda thing. Windows' own swipes run in
    /// Explorer, or in Windows' app host when Roda is the shell, so that one is told to leave Roda's alone (WindowsSwipes) before Roda reads the
    /// fingers.
    /// With no swipe chosen nothing is read and nothing in Windows is changed.
    /// </summary>
    public sealed class TouchpadSwipeService : IHostedService
    {
        private readonly IRodaApplication _app;
        private readonly ICommandService _commands;
        private readonly Settings _settings;
        private TouchpadReader _reader;
        private IReadOnlyDictionary<TouchpadSwipe, SwipeDoes> _taken;

        // one at a time: the settings page, Windows' Settings and Roda's end may all want to write
        private static readonly SemaphoreSlim _writing = new(1);
        private static volatile bool _ended;

        /// <summary>Explorer did not take the change, so the swipes are still Windows' own. For Roda's settings.</summary>
        public static bool WindowsKeeps { get; private set; }
        public static event Action WindowsKeepsChanged;

        public TouchpadSwipeService(IRodaApplication app, ICommandService commands, Settings settings)
        {
            _app = app;
            _commands = commands;
            _settings = settings;
        }

        public Task StartAsync(CancellationToken stop)
        {
            _settings.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(Settings.TouchpadSwipes)) _app.Dispatch(() => Follow()); };
            _app.Dispatch(() => Follow());
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken stop) => Task.Run(End, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(3), stop);

        /// <summary>On the UI thread: does what the settings say now. After a notice from Windows only when one of the swipes was changed there.</summary>
        private async void Follow(bool afterNotice = false)
        {
            try
            {
                var taken = await Task.Run(() => Take(afterNotice));
                if (taken == null) return;
                _taken = taken;
                if (taken.Count == 0)
                {
                    _reader?.Dispose();
                    _reader = null;
                }
                else if (_reader == null)
                {
                    _reader = new TouchpadReader();
                    _reader.Swiped += Do;
                    // Explorer sends this when it has read a swipe again: after Roda's own change, and after one in Windows' Settings
                    _reader.WindowsSettingChanged += what => { if (what == "SettingsCacheChangeMessage") Follow(afterNotice: true); };
                }
                WindowsKeepsChanged?.Invoke();
            }
            catch (Exception e)
            {
                ShellLogger.Error($"Touchpad swipes: {e.Message}");
                await Task.Run(PutBackAfterCrash);   // Roda cannot read the fingers, so the swipes are Windows' again
            }
        }

        private void Do(TouchpadSwipe swipe)
        {
            if (_ended || !_taken.TryGetValue(swipe, out SwipeDoes does)) return;
            switch (does)
            {
                case SwipeDoes.NextDesktop: DesktopService.Instance?.SwitchBy(1); break;
                case SwipeDoes.PreviousDesktop: DesktopService.Instance?.SwitchBy(-1); break;
                case SwipeDoes.WindowList: _commands.InvokeCommand("WindowList"); break;
                case SwipeDoes.ShowDesktop: ShellHotKeyService.ShowDesktop(_commands); break;
                case SwipeDoes.StatusPanel: Roda.ActionCentre.ActionCentreHost.Instance?.Toggle(); break;
            }
        }

        #region Windows' own swipes

        private static readonly WindowsSwipes Values = new(
            name =>
            {
                using RegistryKey key = Registry.CurrentUser.OpenSubKey(WindowsSwipes.KeyPath);
                return key?.GetValue(name) as int?;
            },
            (name, value) =>
            {
                using RegistryKey key = Registry.CurrentUser.CreateSubKey(WindowsSwipes.KeyPath);
                if (value == null) key.DeleteValue(name, false);
                else key.SetValue(name, value.Value, RegistryValueKind.DWord);
            },
            Path.Combine(RodaPaths.DataFolder, "touchpad-swipes-note.txt"));

        /// <summary>Makes Windows leave the chosen swipes to Roda, and do the others as before. Returns the swipes that are Roda's now: none
        /// when Windows does not let go of them. Null: nothing to do.</summary>
        private IReadOnlyDictionary<TouchpadSwipe, SwipeDoes> Take(bool onlyIfChangedByOther)
        {
            _writing.Wait();
            try
            {
                if (_ended || (onlyIfChangedByOther && !Values.ChangedByOther())) return null;
                var chosen = TouchpadSwipes.Read(_settings.TouchpadSwipes);
                bool gaveBack = Values.GiveBack(), taken = false;
                WindowsKeeps = false;
                if (chosen.Count == 0)
                {
                    if (gaveBack) TellExplorer(null);
                    return chosen;
                }
                try
                {
                    var held = Values.Take(chosen.Keys.ToArray());
                    taken = held.Count == chosen.Keys.Select(s => s.Fingers).Distinct().Count() && TellExplorer(held);
                }
                finally { if (!taken) Values.GiveBack(); }
                if (taken)
                {
                    ShellLogger.Info($"Touchpad swipes: Windows leaves {string.Join(", ", chosen.Keys.Select(s => $"{s.Fingers} {s.Direction}"))} to Roda");
                    return chosen;
                }
                TellExplorer(null);
                WindowsKeeps = true;
                ShellLogger.Warning("Touchpad swipes: this Windows did not take the change; its own swipes stay");
                return TouchpadSwipes.Read(null);
            }
            finally { _writing.Release(); }
        }

        /// <summary>Roda ends: Windows has its own swipes again, and nothing more is taken. An Explorer that does not answer can hold a Take
        /// for ever, and then its values go back without telling it.</summary>
        private static void End()
        {
            _ended = true;
            bool free = _writing.Wait(1000);
            if (Values.GiveBack() && free) TellExplorer(null);
        }

        /// <summary>For the watchdog and the uninstaller: a note that is still there means a Roda ended while it held some swipes. A Roda that
        /// starts sees to it by itself (Take).</summary>
        internal static bool PutBackAfterCrash()
        {
            try
            {
                if (!Values.GiveBack()) return false;
                TellExplorer(null);
                return true;
            }
            catch (Exception e)   // the watchdog and the uninstaller must go on
            {
                ShellLogger.Error($"Touchpad swipes: Windows' own could not be put back: {e.Message}");
                return false;
            }
        }

        /// <summary>"/swipes-back" (the uninstaller).</summary>
        internal static bool TryRunFromCommandLine(string[] args)
        {
            if (!args.Any(a => string.Equals(a, "/swipes-back", StringComparison.OrdinalIgnoreCase))) return false;
            PutBackAfterCrash();
            return true;
        }

        // the numbers under which Explorer knows the values, in the order of WindowsSwipes.Names: read from Windows 11 25H2. Windows 10's are
        // six lower (WinRust's finding, for three fingers)
        private static readonly Dictionary<int, uint[]> Numbers = new()
        {
            [3] = new uint[] { 0x11, 0x14, 0x16, 0x18, 0x1A },
            [4] = new uint[] { 0x12, 0x1C, 0x20, 0x1E, 0x22 },
        };

        /// <summary>Has Explorer read the swipes again, as Windows' Settings does, so that a change works at once. True when it then holds
        /// these values, or when no Explorer runs: it reads them when it starts.</summary>
        private static bool TellExplorer(IReadOnlyDictionary<int, int?[]> held)
        {
            object shell = null, found = null;
            try
            {
                try { shell = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2F03A33-21F5-47FA-B4BB-156362A2F239"))); }
                catch (COMException e)
                {
                    ShellLogger.Info($"Touchpad swipes: no Explorer to tell (0x{e.HResult:X8})");
                    return true;
                }
                Guid service = new("53660488-8855-460B-A9AB-5CFC6B5012CA"), wanted = typeof(ISettingsCache).GUID;
                if (((IServiceProvider)shell).QueryService(ref service, ref wanted, out found) < 0) return false;
                var cache = (ISettingsCache)found;

                uint lower = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) ? 0u : 6u;
                foreach (uint number in Numbers.Values.SelectMany(n => n)) cache.Changed(number - lower);
                return held == null || held.All(h => h.Value.Select((value, i) => cache.Value(Numbers[h.Key][i] - lower, out int now) >= 0 && now == value).All(same => same));
            }
            finally
            {
                if (found != null) Marshal.ReleaseComObject(found);
                if (shell != null) Marshal.ReleaseComObject(shell);
            }
        }

        [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IServiceProvider
        {
            [PreserveSig] int QueryService(ref Guid service, ref Guid wanted, [MarshalAs(UnmanagedType.IUnknown)] out object found);
        }

        [ComImport, Guid("4214F6FA-EB36-4E2F-9CA2-23FDC1832DF7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ISettingsCache
        {
            [PreserveSig] int Changed(uint number);
            [PreserveSig] int NotCalled();   // holds the second place
            [PreserveSig] int Value(uint number, out int value);
        }

        #endregion
    }
}
#endif
