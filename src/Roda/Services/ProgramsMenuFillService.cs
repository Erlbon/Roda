// Roda addition (new file, 6 Dec 2026, 2026A 2030A 2031B). Licensed under the Apache License 2.0. Desktop build only.
// At each start, a moment after the bars are up: reads the installed programs (on an STA thread of its own, as the
// Programs menu's search does) and lets ProgramSorter put them into the Programs menu: all of them sorted by name on the
// first run, afterwards only the programs installed since the last start, into "New". The Programs list is then saved,
// so on the first run the Windows taskbar's pins are copied once (2030A). Every step is written to the log.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Roda.AppGrabber;
using Roda.Application.Interfaces;
using Roda.Infrastructure.DependencyInjection;
using ManagedShell.Common.Logging;

namespace Roda.Services
{
    public sealed class ProgramsMenuFillService : RodaBackgroundService
    {
        private readonly IRodaApplication _rodaApplication;
        private readonly IAppGrabber _appGrabber;

        public ProgramsMenuFillService(IRodaApplication rodaApplication, IAppGrabber appGrabber)
        {
            _rodaApplication = rodaApplication;
            _appGrabber = appGrabber;
            ServiceStartTask = new Task(Start);
        }

        private void Start()
        {
            if (_appGrabber == null) return;

            var thread = new Thread(() =>
            {
                try
                {
                    Thread.Sleep(TimeSpan.FromSeconds(5));   // after the bars, out of the way of the start
                    List<ApplicationInfo> installed = _appGrabber.GetInstalledApps();
                    _rodaApplication.Dispatch(() => Fill(installed));
                }
                catch (Exception ex)
                {
                    ShellLogger.Warning($"Programs menu: could not read the installed programs: {ex}");
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
        }

        private void Fill(List<ApplicationInfo> installed)
        {
            try
            {
                bool firstRun = _appGrabber.IsNewList;
                HashSet<string> seen = ProgramSorter.ReadSeen();
                int added = ProgramSorter.Fill(_appGrabber.CategoryList, installed, seen, firstRun);

                if (firstRun)
                    ShellLogger.Info($"Programs menu: first run, sorted {added} of {installed.Count} installed programs into the menu");
                else if (seen == null)
                    ShellLogger.Info($"Programs menu: noted {installed.Count} installed programs; programs installed from now on go into \"{ProgramSorter.NewGroupName}\"");
                else if (added > 0)
                    ShellLogger.Info($"Programs menu: {added} newly installed program(s) put into \"{ProgramSorter.NewGroupName}\"");

                if (firstRun || added > 0)
                {
                    _appGrabber.Save();
                    ShellLogger.Info("Programs menu: the Programs list was saved");
                }

                // the programs noted before stay noted, so one removed from the menu is never offered again as new
                var keys = installed.Select(ProgramSorter.KeyOf).Where(k => k.Length > 0);
                ProgramSorter.WriteSeen(seen == null ? keys : seen.Concat(keys));
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Programs menu: could not fill the menu: {ex}");
            }
        }
    }
}
