// Roda addition (new file, 6 Dec 2026, 2026A 2030A 2031B; reworked 8 Dec 2026, 2370C-2382C). Licensed under the Apache
// License 2.0. Desktop build only.
// At start it asks AppGrabberService for the shared program list (read once in the background, 2370C), and each time
// that list changes (a program installed or removed, 2371A) it sorts with ProgramSorter:
//  - the first run: every installed program into its freedesktop category (2372A), the rest into "Uncategorized";
//  - once, when this version arrives: the existing menu is re-sorted, except groups the user named and hand moves (2382C);
//  - always: a program installed since goes straight into its category with a blue dot, or into "New" (2378B).
// The sorting itself (the exe's version information, the registry, the table) runs on a background thread; only the
// placing runs on the UI thread. The Programs list is then saved, and the icons are fetched ahead of time. Every step is
// written to the log.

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
        private bool _firstFill = true;
        private int _filling;
        private volatile bool _again;

        public ProgramsMenuFillService(IRodaApplication rodaApplication, IAppGrabber appGrabber)
        {
            _rodaApplication = rodaApplication;
            _appGrabber = appGrabber;
            ServiceStartTask = new Task(Start);
        }

        private void Start()
        {
            if (_appGrabber == null) return;
            _appGrabber.InstalledAppsChanged += (s, e) => OnListRead();
            _appGrabber.StartInstalledRead();
        }

        /// <summary>On the reading thread, after each read of the shared list.</summary>
        private void OnListRead()
        {
            if (Interlocked.Exchange(ref _filling, 1) == 1)
            {
                ShellLogger.Debug("Programs menu: a sorting is running; this change is sorted when it has ended");
                _again = true;
                return;
            }

            try
            {
                List<ApplicationInfo> installed = _appGrabber.InstalledApps?.ToList() ?? new List<ApplicationInfo>();
                // the programs already in the menu are sorted too (for the re-sort), from a copy taken on the UI thread
                List<ApplicationInfo> inMenu = null;
                System.Windows.Application.Current?.Dispatcher.Invoke(() => inMenu = _appGrabber.CategoryList.FlatList.ToList());

                var clock = System.Diagnostics.Stopwatch.StartNew();
                WindowsRegistrations regs = WindowsRegistrations.Read();
                ProgramTable table = ProgramTable.Shipped;
                var picks = new Dictionary<string, CategoryPick>(StringComparer.Ordinal);
                var layers = new Dictionary<string, int>();
                foreach (ApplicationInfo app in installed.Where(a => !a.IsHelper).Concat(inMenu ?? new List<ApplicationInfo>()))
                {
                    string key = ProgramSorter.KeyOf(app);
                    if (key.Length == 0 || picks.ContainsKey(key)) continue;
                    CategoryPick pick = null;
                    try { pick = ProgramClassifier.Classify(ProgramFacts.Read(app), regs, table); }
                    catch (Exception ex) { ShellLogger.Debug($"Programs menu: could not sort {app.Name}: {ex.Message}"); }
                    picks[key] = pick;
                    string layer = pick?.Layer ?? "unplaced";
                    layers[layer] = layers.TryGetValue(layer, out int n) ? n + 1 : 1;
                    ShellLogger.Debug($"Programs menu: {app.Name} -> {(pick == null ? "unplaced" : pick.ToString())}");
                }
                ShellLogger.Info($"Programs menu: sorted {picks.Count} programs in {clock.ElapsedMilliseconds} ms " +
                                 $"({string.Join(", ", layers.OrderByDescending(l => l.Value).Select(l => l.Key + " " + l.Value))}); " +
                                 $"{regs.Count} Windows registrations, {table.Count} table lines");

                _rodaApplication.Dispatch(() => Fill(installed, picks));
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Programs menu: could not sort the installed programs: {ex}");
            }
            finally
            {
                Interlocked.Exchange(ref _filling, 0);
            }

            if (_again)
            {
                _again = false;
                OnListRead();
            }
        }

        private void Fill(List<ApplicationInfo> installed, Dictionary<string, CategoryPick> picks)
        {
            try
            {
                CategoryPick PickFor(ApplicationInfo app) => picks.TryGetValue(ProgramSorter.KeyOf(app), out CategoryPick p) ? p : null;

                CategoryList list = _appGrabber.CategoryList;
                bool firstRun = _firstFill && _appGrabber.IsNewList;
                HashSet<string> seen = ProgramSorter.ReadSeen();
                var moves = ProgramSorter.ReadMoves();
                bool changed = false;

                if (firstRun)
                {
                    int added = ProgramSorter.SortAll(list, installed, PickFor, moves);
                    ProgramSorter.MarkResorted();
                    ShellLogger.Info($"Programs menu: first run, sorted {added} of {installed.Count(a => !a.IsHelper)} installed programs into the menu");
                    changed = true;
                }
                else
                {
                    bool resorting = !ProgramSorter.IsResorted();
                    if (resorting)
                    {
                        var helperKeys = new HashSet<string>(installed.Where(a => a.IsHelper).Select(ProgramSorter.KeyOf), StringComparer.Ordinal);
                        bool IsHelper(ApplicationInfo app) =>
                            !app.IsStoreApp && (helperKeys.Contains(ProgramSorter.KeyOf(app)) || ProgramClassifier.IsHelper(app.Name, app.Path, app.Target));
                        int moved = ProgramSorter.ResortOnce(list, PickFor, moves, IsHelper);
                        ProgramSorter.MarkResorted();
                        ShellLogger.Info($"Programs menu: re-sorted the existing menu once into freedesktop's categories ({moved} programs moved; groups you named and hand moves kept)");
                        changed = true;
                    }

                    // Roda (11 Dec 2026): a program earlier versions took for a web link ("WinHTTrack Website Copier") was
                    // noted as seen but never shown; it is placed now, once
                    if (seen != null && resorting)
                        foreach (ApplicationInfo app in installed.Where(ProgramClassifier.WasTakenForLink)) seen.Remove(ProgramSorter.KeyOf(app));

                    // a Spoke's line, removed and later added again, is new again
                    seen?.RemoveWhere(key => ApplicationInfo.SpokePageOf(key) is { } page && !installed.Any(a => a.SpokePage == page));

                    int added = ProgramSorter.PlaceNew(list, installed, seen, PickFor, moves);
                    if (seen == null)
                        ShellLogger.Info($"Programs menu: noted {installed.Count} installed programs; programs installed from now on are placed as they come");
                    else if (added > 0)
                        ShellLogger.Info($"Programs menu: {added} newly installed program(s) placed (blue dot until first opened)");
                    int gone = ProgramSorter.FollowInstalled(list, installed);
                    if (gone > 0) ShellLogger.Info($"Programs menu: {gone} removed program(s) (Linux, Android, Garrio) left the list");
                    changed |= added + gone > 0;
                }
                _firstFill = false;

                if (changed)
                {
                    _appGrabber.Save();
                    ShellLogger.Info("Programs menu: the Programs list was saved");
                }

                // the programs noted before stay noted, so one removed from the menu is never offered again as new
                var keys = installed.Select(ProgramSorter.KeyOf).Where(k => k.Length > 0);
                ProgramSorter.WriteSeen(seen == null ? keys : seen.Concat(keys));

                _appGrabber.PreloadIcons();
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Programs menu: could not fill the menu: {ex}");
            }
        }
    }
}
