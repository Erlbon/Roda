// Roda addition (26 Dec 2026; the owner: a Linux launcher for the programs installed through WSL). Licensed under the Apache License 2.0.
// The program panel's Linux room: the shortcuts WSLg put in the Start menu (target wslg.exe, microsoft/wslg WSLDVCPlugin), seen
// through the AppGrabber's list, so a program that comes or goes shows at once (InstalledAppsChanged). Nothing here starts a
// distribution to find out what it has; only a click on a tile does (WSLg starts the distribution itself).
// Desktop build only.

#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using ManagedShell.Common.Logging;
using Microsoft.Win32;
using Roda.ActionCentre;
using Roda.AppGrabber;
using Roda.Common;
using Roda.Machines;

namespace Roda.MenuBarExtensions
{
    internal sealed class LinuxRoomService : ILinuxRoom
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };

        private readonly IAppGrabber _appGrabber;
        private IReadOnlyList<LinuxProgram> _programs = Array.Empty<LinuxProgram>();
        private LinuxState _state = LinuxState.NotSetUp;
        private IReadOnlyList<string> _systems = Array.Empty<string>();
        private bool _wslInstalled;
        private bool _installing, _needsRestart;

        public LinuxRoomService(IAppGrabber appGrabber)
        {
            _appGrabber = appGrabber;
            _appGrabber.InstalledAppsChanged += OnInstalledAppsChanged;
            Refresh();
        }

        public void Detach() => _appGrabber.InstalledAppsChanged -= OnInstalledAppsChanged;

        public LinuxState State => _state;
        public DateTime InstallingSince { get; private set; }
        public IReadOnlyList<LinuxProgram> Programs => _programs;
        public IReadOnlyList<string> Systems => _systems;
        public event EventHandler Changed;

        private void OnInstalledAppsChanged(object sender, EventArgs e) => Refresh();

        public void Refresh()
        {
            List<Machine> distributions = Wsl.Distributions().Where(m => !m.Hidden).ToList();
            _wslInstalled = WslFolderExists();
            _programs = (_appGrabber.InstalledApps ?? Array.Empty<ApplicationInfo>())
                .Where(a => a != null && a.IsLinux)
                .Select(a => new LinuxProgram { Name = a.Name, Distribution = a.LinuxDistribution ?? "Linux", Source = a })
                .OrderBy(p => p.Distribution, StringComparer.CurrentCultureIgnoreCase).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            _systems = distributions.Select(m => m.InternalName).ToList();
            _state = _programs.Count > 0 ? LinuxState.Programs
                : _wslInstalled && distributions.Count > 0 ? LinuxState.NoPrograms
                : _installing ? LinuxState.Installing
                : _needsRestart ? LinuxState.NeedsRestart : LinuxState.NotSetUp;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private static bool WslFolderExists()
        {
            using RegistryKey key = Registry.LocalMachine.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Lxss\MSI");
            return key?.GetValue("InstallLocation") is string folder && Directory.Exists(folder);
        }

        public async Task Open(LinuxProgram program)
        {
            _appGrabber.LaunchProgram((ApplicationInfo)program.Source);
            var since = Stopwatch.StartNew();
            while (!LinuxWindows.AnyOpen() && since.Elapsed < TimeSpan.FromMinutes(1)) await Task.Delay(500);
        }

        public void OpenTerminal(string system)
        {
            Machine m = Wsl.Distributions().FirstOrDefault(x => !x.Hidden && x.InternalName == system);
            if (m != null) Wsl.Connect(m);
        }

        /// <summary>Microsoft's own list, the one "wsl --install" reads (see LinuxSetupParse), and the size of the file it points to.
        /// Any step that fails leaves its size null: the question then says the size could not be read.</summary>
        public async Task<LinuxSetupOffer> ReadOffer()
        {
            bool arm64 = RuntimeInformation.OSArchitecture == Architecture.Arm64;
            var offer = new LinuxSetupOffer { WslMissing = !_wslInstalled };
            try
            {
                string list = await Http.GetStringAsync(LinuxSetupParse.DistributionListUrl);
                if (LinuxSetupParse.FileUrl(list, arm64) is string url)
                {
                    using var head = new HttpRequestMessage(HttpMethod.Head, url);
                    using HttpResponseMessage answer = await Http.SendAsync(head);
                    if (answer.IsSuccessStatusCode) offer.DistributionBytes = answer.Content.Headers.ContentLength;
                }
            }
            catch (Exception ex) { ShellLogger.Warning("Linux room: Microsoft's list: " + ex.Message); }

            if (offer.WslMissing)
            {
                try
                {
                    using var request = new HttpRequestMessage(HttpMethod.Get, LinuxSetupParse.WslReleaseUrl);
                    request.Headers.UserAgent.ParseAdd("Roda");
                    using HttpResponseMessage answer = await Http.SendAsync(request);
                    if (answer.IsSuccessStatusCode) offer.WslBytes = LinuxSetupParse.WslMsiBytes(await answer.Content.ReadAsStringAsync(), arm64);
                }
                catch (Exception ex) { ShellLogger.Warning("Linux room: WSL's release: " + ex.Message); }
            }
            return offer;
        }

        /// <summary>Windows' own installer in a console window the user sees; Windows asks (UAC) and may ask to restart.</summary>
        public bool Install()
        {
            Process installer;
            try { installer = Process.Start(new ProcessStartInfo(Wsl.WslPath, "--install -d " + LinuxSetupParse.Distribution) { UseShellExecute = true, Verb = "runas" }); }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223) { return false; }   // the user said no to UAC
            InstallingSince = DateTime.UtcNow;
            _installing = true;
            Refresh();
            Follow(installer);
            return true;
        }

        // The installer stays open as the new system's terminal, so a system that is there ends the wait too. On a PC without WSL it
        // puts WSL in, turns on a part of Windows and ends without the system: that one comes after a restart.
        private async void Follow(Process installer)
        {
            using (installer)
                while (!installer.HasExited && !HasSystem()) await Task.Delay(2000);
            _installing = false;
            _needsRestart = !HasSystem() && WslFolderExists() && Restarts.Pending();   // without the folder the download failed, and the restart is another program's
            ShellLogger.Info($"Linux room: Windows' installer is done; a Linux system: {HasSystem()}, Windows must restart: {_needsRestart}");
            Refresh();
        }

        private static bool HasSystem() => Wsl.Distributions().Any(m => !m.Hidden);
    }
}
#endif
