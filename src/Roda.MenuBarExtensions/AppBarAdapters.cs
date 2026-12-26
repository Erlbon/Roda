// Roda addition (new file, 6 Dec 2026, 1798A-1800A, 1816A-1821A). Licensed under the Apache License 2.0.
// The app bar's links to Roda: its pin in the settings file, and the pinned programs in the Programs list's Quick
// Launch category (the list RodaBar showed until 1621B; it holds the Windows taskbar pins after the first start).
// Desktop build only.

#if !RODAPE
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using Roda.AppGrabber;
using Roda.Common;
using ManagedShell.Common.Logging;
using Roda.ActionCentre;

namespace Roda.MenuBarExtensions
{
    internal sealed class AppBarSettingsAdapter : IAppBarOptions
    {
        private readonly Settings _settings;

        public AppBarSettingsAdapter(Settings settings) => _settings = settings;

        public bool Pinned
        {
            get => _settings.AppBarPinned;
            set => _settings.AppBarPinned = value;
        }

        // Roda addition (10 Dec 2026, 2662A)
        public string Room
        {
            get => _settings.AppBarRoom;
            set => _settings.AppBarRoom = value;
        }
    }

    internal sealed class AppBarProgramsAdapter : IAppBarPrograms
    {
        private readonly IAppGrabber _appGrabber;
        private Category _pins;

        public event EventHandler PinnedChanged;
        public event EventHandler ProgramsChanged;

        public AppBarProgramsAdapter(IAppGrabber appGrabber)
        {
            _appGrabber = appGrabber;
            _pins = appGrabber?.QuickLaunch;
            if (_pins != null) _pins.CollectionChanged += OnPinsChanged;
            if (appGrabber == null) return;
            appGrabber.InstalledAppsChanged += OnProgramsChanged;
            appGrabber.CategoryList.CollectionChanged += OnProgramsChanged;
            appGrabber.CategoryList.CategoryChanged += OnProgramsChanged;
        }

        /// <summary>Stops listening to the Programs list (the app bar was switched off).</summary>
        public void Detach()
        {
            if (_pins != null) _pins.CollectionChanged -= OnPinsChanged;
            _pins = null;
            if (_appGrabber == null) return;
            _appGrabber.InstalledAppsChanged -= OnProgramsChanged;
            _appGrabber.CategoryList.CollectionChanged -= OnProgramsChanged;
            _appGrabber.CategoryList.CategoryChanged -= OnProgramsChanged;
        }

        private void OnPinsChanged(object sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e) =>
            PinnedChanged?.Invoke(this, EventArgs.Empty);

        private void OnProgramsChanged(object sender, EventArgs e) => ProgramsChanged?.Invoke(this, EventArgs.Empty);

        private HashSet<string> PinKeys() =>
            new HashSet<string>((_pins?.ToList() ?? new List<ApplicationInfo>()).Where(a => a != null).Select(ProgramSorter.KeyOf), StringComparer.Ordinal);

        private static PinnedProgram Made(ApplicationInfo a, bool pinned) => new PinnedProgram
        {
            Source = a,
            Name = a.Name,
            Target = a.Target,
            Path = a.Path,
            IsStoreApp = a.IsStoreApp,
            IsAndroid = a.IsAndroid,   // 2650A
            IsPinned = pinned,
        };

        public IReadOnlyList<PinnedProgram> Pinned =>
            (_pins?.ToList() ?? new List<ApplicationInfo>()).Where(a => a != null).Select(a => Made(a, true)).ToList();

        public IReadOnlyList<PinnedProgram> All
        {
            get
            {
                if (_appGrabber == null) return Array.Empty<PinnedProgram>();
                HashSet<string> pins = PinKeys();
                var leftOut = new HashSet<string>(_appGrabber.LeftOut.Keys, StringComparer.Ordinal);
                return ProgramList.Every(_appGrabber.CategoryList, _appGrabber.InstalledApps ?? Array.Empty<ApplicationInfo>(), leftOut)
                    .Where(ProgramList.IsShown)
                    .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
                    .Select(a => Made(a, pins.Contains(ProgramSorter.KeyOf(a)))).ToList();
            }
        }

        public IReadOnlyList<ProgramFolder> Folders
        {
            get
            {
                if (_appGrabber == null) return Array.Empty<ProgramFolder>();
                HashSet<string> pins = PinKeys();
                return _appGrabber.CategoryList
                    .Where(c => c.Type == AppCategoryType.Standard && c.ShowInMenu && !c.IsHidden)
                    .Select(c => new ProgramFolder
                    {
                        Name = c.DisplayName,
                        Programs = c.Where(a => a != null && ProgramList.IsShown(a)).Select(a => Made(a, pins.Contains(ProgramSorter.KeyOf(a)))).ToList(),
                    })
                    .Where(f => f.Programs.Count > 0).ToList();
            }
        }

        public IReadOnlyList<PinnedProgram> Find(string query)
        {
            if (_appGrabber == null) return Array.Empty<PinnedProgram>();
            HashSet<string> pins = PinKeys();
            return ProgramList.Find(_appGrabber.CategoryList, _appGrabber.InstalledApps ?? Array.Empty<ApplicationInfo>(), query, 60)
                .Select(a => Made(a, pins.Contains(ProgramSorter.KeyOf(a)))).ToList();
        }

        private static ApplicationInfo App(PinnedProgram p) => p?.Source as ApplicationInfo;

        /// <summary>The favourite that stands for the program (the panel's entry for a program from the full list is another object).</summary>
        private ApplicationInfo InPins(PinnedProgram p)
        {
            ApplicationInfo app = App(p);
            if (app == null || _pins == null) return null;
            if (_pins.Contains(app)) return app;
            string key = ProgramSorter.KeyOf(app);
            return _pins.ToList().FirstOrDefault(a => a != null && ProgramSorter.KeyOf(a) == key);
        }

        public void Start(PinnedProgram program)
        {
            ApplicationInfo app = App(program);
            if (app != null) _appGrabber.LaunchProgram(app);
        }

        /// <summary>1809C: Windows' own "Run as another user" box asks for the account; Roda never sees the password.
        /// Cancelling the box is not an error.</summary>
        public void StartAsOtherUser(PinnedProgram program)
        {
            ApplicationInfo app = App(program);
            if (app == null || app.IsStoreApp) return;
            string path = !string.IsNullOrEmpty(app.Path) && System.IO.File.Exists(app.Path) ? app.Path : app.Target;
            try
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, Verb = "runasuser" });
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                // ERROR_CANCELLED: the user closed the box
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"App bar: could not run {app.Name} as another user: {ex.Message}");
            }
        }

        /// <summary>868: the same as "Open as administrator" in the Programs menu.</summary>
        public void StartAsAdministrator(PinnedProgram program)
        {
            ApplicationInfo app = App(program);
            if (app == null || app.IsStoreApp) return;
            _appGrabber.LaunchProgramVerb(app, "runas");
        }

        public void Unpin(PinnedProgram program)
        {
            ApplicationInfo app = InPins(program);
            if (app != null && _pins.Remove(app)) _appGrabber.Save();
        }

        public void Move(PinnedProgram program, int step)
        {
            ApplicationInfo app = InPins(program);
            if (app == null) return;
            int i = _pins.IndexOf(app);
            int j = i + step;
            if (i < 0 || j < 0 || j >= _pins.Count) return;
            _pins.Move(i, j);
            _appGrabber.Save();
        }

        public void Pin(string exePath, string appId)
        {
            try
            {
                if (!string.IsNullOrEmpty(appId)) _appGrabber.AddStoreApp(appId, AppCategoryType.QuickLaunch);
                else if (!string.IsNullOrEmpty(exePath)) _appGrabber.AddByPath(exePath, AppCategoryType.QuickLaunch);
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"App bar: could not pin {appId ?? exePath}: {ex.Message}");
            }
        }

        public int PinFiles(string[] paths)
        {
            if (_pins == null || paths == null || paths.Length == 0) return 0;
            int before = _pins.Count;
            // the Programs list takes program files and shortcuts and skips what is already pinned
            _appGrabber.InsertByPath(paths, -1, AppCategoryType.QuickLaunch);
            return _pins.Count - before;
        }
    }
}
#endif
